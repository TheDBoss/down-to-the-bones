using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Net
{
    public enum RunStatus : byte
    {
        /// <summary>Jogando no andar.</summary>
        Playing = 0,
        /// <summary>Saiu pelo portal com o loot; assiste os outros.</summary>
        Extracted = 1,
        /// <summary>Partida acabou sem ele extrair; espera o recomeço.</summary>
        Waiting = 2,
    }

    public enum InteractKind
    {
        None,
        Chest,
        Door,
        /// <summary>Contêiner de loot: baú aberto, restos, mochila.</summary>
        Loot,
        /// <summary>Altar da sala de Combate: com o Olho da Hidra, invoca as Falsas Hidras.</summary>
        Altar,
    }

    public struct InteractTarget
    {
        public InteractKind Kind;
        public int Index;
        public LootDrop Drop;
        public Vector3 Position;
        public string Label;
        /// <summary>Perto, mas sem poder usar (porta sem chave).</summary>
        public bool Blocked;
    }

    /// <summary>
    /// A parte "partida" do jogador: mochila (replicada), interação com F, canalização no portal e situação
    /// (jogando, extraiu, esperando). O servidor decide tudo; o dono só pede para interagir.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerRun : NetworkBehaviour
    {
        public static readonly List<PlayerRun> All = new();
        public static PlayerRun Local { get; private set; }

        public static PlayerRun Find(int ownerId)
        {
            foreach (PlayerRun r in All)
                if (r != null && r.OwnerId == ownerId) return r;
            return null;
        }

        private readonly SyncList<int> _bag = new();
        private readonly SyncVar<RunStatus> _status = new(RunStatus.Playing);
        private readonly SyncVar<float> _progress = new(0f);
        private readonly SyncVar<int> _extractedValue = new(0);
        private readonly SyncVar<string> _playerName = new("");

        /// <summary>Nome escolhido no menu (ou -name). Vazio até o dono mandar.</summary>
        public string PlayerName => string.IsNullOrEmpty(_playerName.Value) ? $"Jogador {OwnerId + 1}" : _playerName.Value;

        /// <summary>Nome que este cliente vai mandar ao entrar (menu, PlayerPrefs ou -name).</summary>
        public static string ChosenName;

        private PlayerHealth _health;
        private readonly Inventory _inventory = new();
        private bool _damaged;
        private float _nextInteract;

        public PlayerHealth Health => _health;
        public RunStatus Status => _status.Value;
        public bool IsExtracted => _status.Value == RunStatus.Extracted;
        /// <summary>Fora do jogo (extraiu ou esperando o recomeço): não anda, não apanha, não é alvo.</summary>
        public bool IsOut => _status.Value != RunStatus.Playing;
        /// <summary>Progresso da extração, 0..1.</summary>
        public float ExtractProgress => _progress.Value;
        public int ExtractedValue => _extractedValue.Value;
        /// <summary>Mochila no servidor.</summary>
        public Inventory ServerBag => _inventory;

        public int Count(ItemId item) => (int)item < _bag.Count ? _bag[(int)item] : 0;
        public bool HasKey => Count(ItemId.Key) > 0;
        public bool HasSigil => Count(ItemId.Sigil) > 0;

        public int[] Counts()
        {
            var counts = new int[LootSettings.ItemCount];
            for (int i = 0; i < counts.Length && i < _bag.Count; i++) counts[i] = _bag[i];
            return counts;
        }

        /// <summary>Mensagem curta para o dono ("Precisa da chave", "Pegou a mochila").</summary>
        public static event Action<string> Notice;
        /// <summary>Situação mudou (extraiu, recomeçou). Dispara em todos.</summary>
        public event Action StatusChanged;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _status.OnChange += (_, _, _) =>
            {
                _health.RefreshMotor();
                StatusChanged?.Invoke();
            };
        }

        public override void OnStartNetwork()
        {
            All.Add(this);
            TimeManager.OnTick += OnTick;
        }

        public override void OnStopNetwork()
        {
            All.Remove(this);
            if (TimeManager != null) TimeManager.OnTick -= OnTick;
            if (Local == this) Local = null;
        }

        public override void OnStartServer()
        {
            _bag.Clear();
            for (int i = 0; i < LootSettings.ItemCount; i++) _bag.Add(0);
        }

        public override void OnStartClient()
        {
            if (IsOwner)
            {
                Local = this;
                string chosen = ChosenName;
                if (string.IsNullOrWhiteSpace(chosen)) chosen = BotMode ? $"Bot {OwnerId + 1}" : null;
                if (!string.IsNullOrWhiteSpace(chosen)) ServerSetName(chosen);
            }
        }

        [ServerRpc]
        private void ServerSetName(string name) => _playerName.Value = Game.Shared.NameRules.Clean(name);

        private void Update()
        {
            if (!IsOwner || BotMode) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame) RequestInteract();
        }

        private static readonly bool BotMode = Array.IndexOf(Environment.GetCommandLineArgs(), "-botmove") >= 0;

        /// <summary>F: o dono pede, o servidor confere distância e estado.</summary>
        public void RequestInteract()
        {
            if (!IsOwner || Time.time < _nextInteract) return;
            _nextInteract = Time.time + 0.3f;
            ServerInteract();
        }

        [ServerRpc]
        private void ServerInteract()
        {
            if (RunDirector.Instance != null) RunDirector.Instance.ServerInteract(this);
        }

        /// <summary>
        /// Pegar um item revelado do contêiner (index) ou todos os revelados (-1). Com (x, y) o item vai para essa
        /// casa da mochila, se couber (arrastar e soltar); senão para a primeira livre.
        /// </summary>
        public void RequestTake(LootDrop drop, int index, int x = -1, int y = -1)
        {
            if (!IsOwner || drop == null) return;
            ServerTakeLoot(drop, index, (sbyte)x, (sbyte)y);
        }

        /// <summary>Cliente: Ctrl+clique numa linha do saque (equipa direto, o que saiu vai para o armazenamento).</summary>
        public void RequestTakeAndEquip(LootDrop drop, int index)
        {
            if (!IsOwner || drop == null || index < 0) return;
            ServerTakeAndEquip(drop, index);
        }

        /// <summary>Cliente: Shift+clique num item do armazenamento com saque aberto (guarda no contêiner).</summary>
        public void RequestPut(LootDrop drop, int backpackIndex)
        {
            if (!IsOwner || drop == null) return;
            ServerPut(drop, backpackIndex);
        }

        [ServerRpc]
        private void ServerTakeAndEquip(LootDrop drop, int index)
        {
            if (RunDirector.Instance != null) RunDirector.Instance.ServerTake(this, drop, index, -1, -1, equip: true);
        }

        [ServerRpc]
        private void ServerPut(LootDrop drop, int backpackIndex)
        {
            if (RunDirector.Instance != null) RunDirector.Instance.ServerPutInContainer(this, drop, backpackIndex);
        }

        /// <summary>Fechar a janela de saque (a revelação para; continua de onde parou ao reabrir).</summary>
        public void RequestStopLoot(LootDrop drop)
        {
            if (!IsOwner || drop == null) return;
            ServerStopLoot(drop);
        }

        [ServerRpc]
        private void ServerTakeLoot(LootDrop drop, int index, sbyte x, sbyte y)
        {
            if (RunDirector.Instance != null) RunDirector.Instance.ServerTake(this, drop, index, x, y);
        }

        [ServerRpc]
        private void ServerStopLoot(LootDrop drop)
        {
            if (drop != null && drop.Looter == OwnerId) drop.ServerStopLoot("fechou");
        }

        private void OnTick()
        {
            // O relógio dos espinhos (visual) anda com o tick da rede, em servidor e clientes.
            SpikePlate.Tick = TimeManager.Tick;
            SpikePlate.ClockRunning = true;
            if (IsServerStarted) ServerExtractionTick();
        }

        /// <summary>Canalização no portal: 5 s parado dentro, sem levar dano.</summary>
        private void ServerExtractionTick()
        {
            RunDirector director = RunDirector.Instance;
            if (director == null) return;
            bool can = _status.Value == RunStatus.Playing && !_health.IsDead && director.Playing && RunFloor.HasPortal;
            Vector3 flat = RunFloor.Flat(transform.position);
            bool inside = can && (flat - RunFloor.Portal).magnitude <= director.Match.PortalRadius;
            float next = ExtractionRules.Step(_progress.Value, inside, _damaged, (float)TimeManager.TickDelta,
                director.Match.ExtractSeconds, out ExtractEvent ev);
            _damaged = false;
            if (!Mathf.Approximately(next, _progress.Value)) _progress.Value = next;

            switch (ev)
            {
                case ExtractEvent.Started:
                    RunDirector.Telemetry($"extract_start jogador={OwnerId} valor={_inventory.Value(director.Loot)}");
                    TelemetryLog.Write("extract_start", "jogador", OwnerId, "valor", _inventory.Value(director.Loot));
                    break;
                case ExtractEvent.InterruptedDamage:
                    RunDirector.Telemetry($"extract_interrupt jogador={OwnerId} motivo=dano");
                    TelemetryLog.Write("extract_interrupt", "jogador", OwnerId, "motivo", "dano");
                    ServerNotice("Extração interrompida: você levou dano");
                    break;
                case ExtractEvent.InterruptedLeft:
                    RunDirector.Telemetry($"extract_interrupt jogador={OwnerId} motivo=saiu");
                    TelemetryLog.Write("extract_interrupt", "jogador", OwnerId, "motivo", "saiu");
                    break;
                case ExtractEvent.Completed:
                    director.ServerExtract(this);
                    break;
            }
        }

        [Server]
        public void ServerOnDamaged() => _damaged = true;

        // Recursos moram no armazenamento (PlayerEquipment), como itens da grade. Aqui fica só o espelho em
        // contagens (_inventory e _bag), usado no HUD, no valor de extração e na telemetria.
        private PlayerEquipment Equipment => _equipment != null ? _equipment : _equipment = GetComponent<PlayerEquipment>();
        private PlayerEquipment _equipment;

        /// <summary>Guarda o recurso no armazenamento (na casa x,y se dada; -1 = primeira que couber). Devolve quanto coube.</summary>
        [Server]
        public int ServerAdd(ItemId item, int count, int x = -1, int y = -1)
        {
            if (Equipment != null) return Equipment.ServerAddResource(item, count, x, y);
            _inventory.Add(item, count);
            Sync();
            return count;
        }

        [Server]
        public void ServerAddAll(int[] counts)
        {
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0) ServerAdd((ItemId)i, counts[i]);
        }

        [Server]
        public bool ServerRemove(ItemId item)
        {
            if (Equipment != null) return Equipment.ServerRemoveResource(item, 1);
            bool ok = _inventory.Remove(item);
            if (ok) Sync();
            return ok;
        }

        /// <summary>Tira todos os recursos do armazenamento (os do bolso mágico ficam).</summary>
        [Server]
        public int[] ServerTakeAll()
        {
            if (Equipment != null) return Equipment.ServerTakeResources();
            int[] all = _inventory.TakeAll();
            Sync();
            return all;
        }

        /// <summary>Chamado pelo PlayerEquipment a cada mudança: atualiza o espelho das contagens.</summary>
        [Server]
        public void ServerSyncResources(int[] counts)
        {
            for (int i = 0; i < _inventory.Counts.Length; i++) _inventory.Counts[i] = i < counts.Length ? counts[i] : 0;
            Sync();
        }

        [Server]
        public void ServerSetStatus(RunStatus status, int extractedValue = 0)
        {
            _status.Value = status;
            _extractedValue.Value = extractedValue;
            _progress.Value = 0f;
            _health.RefreshMotor();
        }

        /// <summary>Andar novo: volta a jogar. O que carrega é decidido pelo RunDirector (quem extraiu mantém).</summary>
        [Server]
        public void ServerReset()
        {
            ServerSetStatus(RunStatus.Playing);
        }

        private void Sync()
        {
            for (int i = 0; i < _inventory.Counts.Length; i++)
            {
                if (i >= _bag.Count) _bag.Add(_inventory.Counts[i]);
                else if (_bag[i] != _inventory.Counts[i]) _bag[i] = _inventory.Counts[i];
            }
        }

        [Server]
        public void ServerNotice(string text)
        {
            if (Owner != null && Owner.IsActive) TargetNotice(Owner, text);
        }

        [TargetRpc]
        private void TargetNotice(NetworkConnection conn, string text) => Notice?.Invoke(text);

        /// <summary>
        /// O que dá para usar com F a partir de <paramref name="position"/>: baú fechado, porta trancada ou mochila.
        /// Mesmo cálculo no cliente (aviso na tela) e no servidor (com uma folga para o lag).
        /// </summary>
        public static bool FindTarget(Vector3 position, bool hasKey, float range, out InteractTarget target, bool hasSigil = false)
        {
            target = default;
            float best = float.MaxValue;
            Vector3 pos = RunFloor.Flat(position);

            for (int i = 0; i < RunFloor.Chests.Count; i++)
            {
                if (RunFloor.IsChestOpened(i)) continue;
                RunFloor.Chest chest = RunFloor.Chests[i];
                float d = (RunFloor.Flat(chest.Position) - pos).magnitude - 0.9f; // borda do baú
                if (d > range || d >= best) continue;
                best = d;
                target = new InteractTarget
                {
                    Kind = InteractKind.Chest, Index = i, Position = chest.Position,
                    Label = chest.Treasure ? "F: abrir o baú do tesouro" : "F: abrir o baú",
                };
            }

            if (RunFloor.HasDoor && !RunFloor.DoorOpen)
            {
                float d = (RunFloor.DoorPosition - pos).magnitude - 0.6f;
                if (d <= range && d < best)
                {
                    best = d;
                    target = new InteractTarget
                    {
                        Kind = InteractKind.Door, Position = RunFloor.DoorPosition, Blocked = !hasKey,
                        Label = hasKey ? "F: destrancar a porta (usa a chave)" : "Porta trancada: precisa da chave",
                    };
                }
            }

            if (RunFloor.HasAltar && !RunFloor.AltarUsed)
            {
                float d = (RunFloor.AltarPosition - pos).magnitude - 0.8f;
                if (d <= range && d < best)
                {
                    best = d;
                    target = new InteractTarget
                    {
                        Kind = InteractKind.Altar, Position = RunFloor.AltarPosition, Blocked = !hasSigil,
                        Label = hasSigil ? "F: pôr o Olho da Hidra no altar (invoca o chefe)" : "Altar vazio: precisa do Olho da Hidra",
                    };
                }
            }

            foreach (LootDrop drop in LootDrop.All)
            {
                if (drop == null || drop.Taken || !drop.HasLoot) continue;
                float d = (RunFloor.Flat(drop.transform.position) - pos).magnitude - (drop.Kind == ContainerKind.Bau ? 0.9f : 0f);
                if (d > range || d >= best) continue;
                best = d;
                target = new InteractTarget
                {
                    Kind = InteractKind.Loot, Drop = drop, Position = drop.transform.position,
                    Label = $"F: saquear {(string.IsNullOrEmpty(drop.Label) ? "o contêiner" : drop.Label)}",
                };
            }
            return target.Kind != InteractKind.None;
        }
    }
}
