using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Contêiner de loot no chão: baú aberto, restos de esqueleto ou mochila de quem morreu (decidido em 14/12:
    /// nenhum item fica solto). Com F, o jogador saqueia: o servidor revela o conteúdo um item por vez
    /// (estilo jackpot, mais demorado para raridade alta). Só o que já foi revelado pode ser pego.
    /// O conteúdo ainda escondido fica só no servidor; os clientes recebem apenas o revelado.
    /// </summary>
    public class LootDrop : NetworkBehaviour
    {
        public static readonly List<LootDrop> All = new();

        [Tooltip("Um filho por item (Ouro, Osso, Ferro, Cristal, Chave). Os restos de esqueleto usam o Osso.")]
        [SerializeField] private GameObject[] _visuals = new GameObject[0];
        [SerializeField] private GameObject _backpackVisual;

        private readonly SyncVar<ContainerKind> _kind = new(ContainerKind.Restos);
        private readonly SyncVar<string> _label = new(string.Empty);
        private readonly SyncVar<int> _total = new(0);
        /// <summary>Quem está saqueando (OwnerId) ou -1.</summary>
        private readonly SyncVar<int> _looter = new(-1);
        /// <summary>Tick em que começou a revelação do próximo item, e quantos ticks ela dura.</summary>
        private readonly SyncVar<uint> _revealStart = new(0);
        private readonly SyncVar<int> _revealTicks = new(0);
        private readonly SyncList<LootEntry> _revealed = new();

        // Só no servidor.
        private readonly List<LootEntry> _hidden = new();
        private Vector3 _looterAnchor;

        public ContainerKind Kind => _kind.Value;
        public bool IsBackpack => _kind.Value == ContainerKind.Mochila;
        public string Label => _label.Value;
        public int Total => _total.Value;
        public int RevealedCount => _revealed.Count;
        public IReadOnlyList<LootEntry> Revealed => _revealed;
        public int Looter => _looter.Value;
        public bool IsRevealing => _looter.Value >= 0 && _revealed.Count < _total.Value;
        public bool FullyRevealed => _revealed.Count >= _total.Value;
        /// <summary>Já esvaziado (o servidor está tirando da rede).</summary>
        public bool Taken { get; private set; }
        public float SpawnTime { get; private set; }

        /// <summary>Ainda tem algo para pegar (revelado ou não).</summary>
        public bool HasLoot
        {
            get
            {
                if (_revealed.Count < _total.Value) return true;
                foreach (LootEntry e in _revealed)
                    if (!e.Taken) return true;
                return false;
            }
        }

        /// <summary>Progresso 0..1 da revelação do item atual (para a animação no cliente).</summary>
        public float RevealProgress(uint tick)
        {
            if (!IsRevealing || _revealTicks.Value <= 0) return 0f;
            return Mathf.Clamp01((tick - _revealStart.Value) / (float)_revealTicks.Value);
        }

        /// <summary>Um item acabou de aparecer (cliente: cor e som).</summary>
        public static event System.Action<LootDrop, LootEntry> EntryRevealed;

        private float _bobSeed;

        private void Awake()
        {
            _kind.OnChange += (_, _, _) => RefreshVisual();
            _revealed.OnChange += (op, index, oldItem, newItem, asServer) =>
            {
                if (asServer && IsClientStarted) return;
                if (op == SyncListOperation.Add) EntryRevealed?.Invoke(this, newItem);
            };
            _bobSeed = Random.value * 10f;
        }

        public override void OnStartNetwork()
        {
            All.Add(this);
            SpawnTime = Time.time;
            RefreshVisual();
        }

        public override void OnStopNetwork() => All.Remove(this);

        private void RefreshVisual()
        {
            ContainerKind kind = _kind.Value;
            for (int i = 0; i < _visuals.Length; i++)
                if (_visuals[i] != null) _visuals[i].SetActive(kind == ContainerKind.Restos && i == (int)ItemId.Bone);
            if (_backpackVisual != null) _backpackVisual.SetActive(kind == ContainerKind.Mochila);
        }

        private void Update()
        {
            // Os restos giram devagar e brilham enquanto houver algo; baú e mochila ficam parados.
            if (_kind.Value != ContainerKind.Restos || IsServerOnlyStarted) return;
            for (int i = 0; i < _visuals.Length; i++)
            {
                GameObject v = _visuals[i];
                if (v == null || !v.activeSelf) continue;
                v.transform.localRotation = Quaternion.Euler(0f, Time.time * 40f + _bobSeed * 36f, 0f);
            }
        }

        // ---------- Servidor ----------

        /// <summary>Cria um contêiner com o conteúdo (já embaralhado pelo chamador). Só no servidor.</summary>
        public static LootDrop SpawnContainer(LootDrop prefab, Vector3 position, ContainerKind kind, List<LootEntry> contents, string label)
        {
            if (prefab == null) return null;
            LootDrop drop = Instantiate(prefab, position, Quaternion.identity);
            drop._hidden.AddRange(contents);
            InstanceFinder.ServerManager.Spawn(drop.gameObject);
            drop._kind.Value = kind;
            drop._label.Value = label;
            drop._total.Value = contents.Count;
            return drop;
        }

        /// <summary>Começa (ou continua) a revelação para este jogador.</summary>
        [Server]
        public void ServerStartLoot(PlayerRun run)
        {
            if (Taken || run == null) return;
            if (_looter.Value >= 0 && _looter.Value != run.OwnerId && !LooterGone()) return; // outro está saqueando
            _looter.Value = run.OwnerId;
            _looterAnchor = RunFloor.Flat(run.transform.position);
            if (!FullyRevealed) BeginNext();
        }

        [Server]
        public void ServerStopLoot(string reason)
        {
            if (_looter.Value < 0) return;
            _looter.Value = -1;
            _revealTicks.Value = 0;
            if (LogLoot) Debug.Log($"[Saque] parou conteiner={NetworkObject.ObjectId} motivo={reason} revelados={_revealed.Count}/{_total.Value}");
        }

        private bool LooterGone()
        {
            PlayerRun run = PlayerRun.Find(_looter.Value);
            return run == null || run.Health.IsOut;
        }

        private void BeginNext()
        {
            int index = _revealed.Count;
            if (index >= _hidden.Count) return;
            _revealStart.Value = TimeManager.Tick;
            _revealTicks.Value = ContainerRules.RevealTicks(_hidden[index].Rarity, (float)TimeManager.TickDelta);
        }

        /// <summary>Chamado pelo RunDirector a cada tick no servidor.</summary>
        [Server]
        public void ServerTick(float range)
        {
            if (Taken || _looter.Value < 0) return;
            PlayerRun run = PlayerRun.Find(_looter.Value);
            if (run == null || run.Health.IsOut)
            {
                ServerStopLoot("saiu");
                return;
            }
            Vector3 p = RunFloor.Flat(run.transform.position);
            if ((p - _looterAnchor).magnitude > ContainerRules.CancelMoveDistance || (p - RunFloor.Flat(transform.position)).magnitude > range)
            {
                ServerStopLoot("andou");
                return;
            }
            if (FullyRevealed) return;
            if (TimeManager.Tick - _revealStart.Value < (uint)_revealTicks.Value) return;
            _revealed.Add(_hidden[_revealed.Count]);
            if (LogLoot) Debug.Log($"[Saque] revelado conteiner={NetworkObject.ObjectId} n={_revealed.Count}/{_total.Value} raridade={_revealed[^1].Rarity}");
            if (!FullyRevealed) BeginNext();
            else _revealTicks.Value = 0;
        }

        /// <summary>Dano interrompe a revelação de quem está saqueando (continua de onde parou ao reabrir).</summary>
        [Server]
        public static void ServerInterruptLooter(int ownerId)
        {
            foreach (LootDrop d in All)
                if (d != null && d._looter.Value == ownerId) d.ServerStopLoot("dano");
        }

        /// <summary>Tira uma linha já revelada. Devolve false se não existe ou já foi pega.</summary>
        [Server]
        public bool ServerTakeEntry(int index, out LootEntry entry)
        {
            entry = default;
            if (Taken || index < 0 || index >= _revealed.Count) return false;
            entry = _revealed[index];
            if (entry.Taken) return false;
            _revealed[index] = entry.AsTaken();
            if (!HasLoot) ServerMarkTaken();
            return true;
        }

        /// <summary>Pegou só parte de uma pilha (armazenamento sem espaço para tudo): sobra <paramref name="amount"/>.</summary>
        [Server]
        public void ServerSetEntryAmount(int index, int amount)
        {
            if (Taken || index < 0 || index >= _revealed.Count || _revealed[index].Taken) return;
            if (amount <= 0) { ServerTakeEntry(index, out _); return; }
            LootEntry e = _revealed[index];
            e.Amount = amount;
            if (!e.IsResource) e.Item.Count = (byte)Mathf.Clamp(amount, 1, 255);
            _revealed[index] = e;
        }

        /// <summary>
        /// Jogador guardou algo aqui (Shift+clique no armazenamento): entra já revelado, no fim do que já foi
        /// revelado. _hidden e _revealed andam juntos pelo índice, então entra nos dois na mesma posição.
        /// </summary>
        [Server]
        public bool ServerAddEntry(LootEntry entry)
        {
            if (Taken || entry.Taken) return false;
            int at = _revealed.Count;
            _hidden.Insert(at, entry);
            _revealed.Add(entry);
            _total.Value = _hidden.Count;
            return true;
        }

        /// <summary>Tudo o que ainda está dentro (revelado e não), para limpar ou para testes.</summary>
        [Server]
        public List<LootEntry> ServerRemaining()
        {
            var list = new List<LootEntry>();
            for (int i = 0; i < _hidden.Count; i++)
            {
                LootEntry e = i < _revealed.Count ? _revealed[i] : _hidden[i];
                if (!e.Taken) list.Add(e);
            }
            return list;
        }

        [Server]
        public void ServerMarkTaken()
        {
            if (Taken) return;
            Taken = true;
            if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        private static readonly bool LogLoot =
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-logpos") >= 0 ||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-botmove") >= 0;
    }
}
