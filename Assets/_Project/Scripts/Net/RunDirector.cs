using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using FishNet;
using FishNet.Managing.Timing;
using Game.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Net
{
    /// <summary>
    /// Só no servidor: a partida. Loot (baús, monstros, chave), itens pegos ao passar, F (baú, porta, mochila),
    /// espinhos, morte com mochila, extração, fim da partida e recomeço num andar novo.
    /// </summary>
    public class RunDirector : MonoBehaviour
    {
        public static RunDirector Instance { get; private set; }

        private LootSettings _loot;
        private MatchSettings _match;
        private LootDrop _dropPrefab;
        private ItemCatalog _catalog;
        private RunState _statePrefab;
        private DungeonNetwork _dungeon;
        private TimeManager _time;

        private System.Random _rng = new(1);
        private float _matchStart;
        private bool _keyDropped;
        private bool _sigilDropped;
        private Boss _brutePrefab, _seerPrefab;

        /// <summary>Prefabs das Falsas Hidras (vêm do DungeonNetwork).</summary>
        public void SetBossPrefabs(Boss brute, Boss seer)
        {
            _brutePrefab = brute;
            _seerPrefab = seer;
        }
        private float _restartAt = -1f;
        private float _nextEndCheck;
        private float _limitSeconds;

        public LootSettings Loot => _loot;
        public MatchSettings Match => _match;
        private bool _resetting;

        public bool Playing => !_resetting && _restartAt < 0f && RunState.Instance != null && RunState.Instance.Phase == MatchPhase.Playing;

        public static RunDirector Create(GameObject host, DungeonNetwork dungeon, LootSettings loot, MatchSettings match,
            LootDrop dropPrefab, RunState statePrefab, ItemCatalog catalog = null)
        {
            var director = host.AddComponent<RunDirector>();
            director._catalog = catalog;
            director._dungeon = dungeon;
            director._loot = loot != null ? loot : LootSettings.Defaults;
            director._match = match != null ? match : MatchSettings.Defaults;
            director._dropPrefab = dropPrefab;
            director._statePrefab = statePrefab;
            director._limitSeconds = director._match.MatchLimitSeconds;
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-matchlimit");
            if (i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out float limit)) director._limitSeconds = limit;
            Instance = director;
            return director;
        }

        private void OnEnable()
        {
            Monster.ServerDied += OnMonsterDied;
            Boss.ServerDied += OnBossDied;
            _time = InstanceFinder.TimeManager;
            if (_time != null) _time.OnTick += OnTick;
        }

        private void OnDisable()
        {
            Monster.ServerDied -= OnMonsterDied;
            Boss.ServerDied -= OnBossDied;
            if (_time != null) _time.OnTick -= OnTick;
            if (Instance == this) Instance = null;
        }

        public static void Telemetry(string line) => Debug.Log("[Telemetria] " + line);

        /// <summary>Andar novo montado no servidor (primeiro ou recomeço).</summary>
        public void BeginFloor(int seed)
        {
            _rng = new System.Random(seed ^ 0x5bd1e995);
            _matchStart = Time.time;
            _keyDropped = false;
            _sigilDropped = false;
            if (RunState.Instance == null && _statePrefab != null)
            {
                RunState state = Instantiate(_statePrefab);
                state.name = "RunState";
                InstanceFinder.ServerManager.Spawn(state.gameObject);
            }
            int match = RunState.Instance != null ? RunState.Instance.Match : 1;
            TelemetryLog.BeginMatch(match, seed);
            TelemetryLog.Write("match_start", "partida", match, "seed", seed, "evento", FloorEvents.For(seed).ToString(), "jogadores", PlayerRun.All.Count, "baus", RunFloor.Chests.Count,
                "limite_s", _limitSeconds);
            // Teste: -summon invoca as Falsas Hidras no altar 5 s depois do andar montado (sem precisar do Olho).
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-summon") >= 0) StartCoroutine(SummonForTest());
            Debug.Log($"[Partida] inicio partida={match} seed={seed} baus={RunFloor.Chests.Count} espinhos={RunFloor.Plates.Count} " +
                      $"porta={RunFloor.HasDoor} portal={RunFloor.HasPortal} limite={_limitSeconds:F0}s");
        }

        private IEnumerator SummonForTest()
        {
            yield return new WaitForSeconds(5f);
            if (!RunFloor.HasAltar || RunFloor.AltarUsed || RunState.Instance == null) yield break;
            Vector3 from = RunFloor.AltarPosition + Vector3.back * 4f;
            foreach (PlayerRun run in PlayerRun.All)
                if (run != null) { from = run.transform.position; break; }
            RunState.Instance.ServerUseAltar();
            Boss.ServerSummon(_brutePrefab, _seerPrefab, RunFloor.AltarPosition, from);
            Debug.Log($"[Chefe] invocadas para teste no altar {RunFloor.AltarPosition}");
        }

        // ---------- Espinhos ----------

        private void OnTick()
        {
            // Hora em que o andar fecha, para o cartão do portal no HUD (só muda quando o andar muda).
            if (RunState.Instance != null && _time != null)
            {
                float left = Mathf.Max(0f, _limitSeconds - (Time.time - _matchStart));
                uint end = _time.Tick + (uint)Mathf.RoundToInt(left / (float)_time.TickDelta);
                RunState.Instance.ServerSetDeadline(end);
            }
            if (Playing)
                foreach (LootDrop drop in LootDrop.All.ToArray())
                    if (drop != null) drop.ServerTick(LootRange);
            if (!Playing || RunFloor.Plates.Count == 0) return;
            long tick = _time.Tick;
            for (int i = 0; i < RunFloor.Plates.Count; i++)
            {
                SpikePlate plate = RunFloor.Plates[i];
                if (plate == null) continue;
                if (!SpikeRules.RisesAt(tick, plate.Offset, SpikePlate.DownTicks, SpikePlate.WarnTicks, SpikePlate.UpTicks)) continue;
                // Os espinhos ferem só quem está em cima no instante em que sobem (monstros não: a sala é deles).
                foreach (PlayerHealth p in PlayerHealth.All.ToArray())
                {
                    if (p == null || p.IsOut) continue;
                    if (!SpikeRules.IsOnPlate(plate.transform.position, p.transform.position, RoomCatalog.CellSize * 0.9f)) continue;
                    p.ServerTakeDamage(_match.SpikeDamage, null, "espinhos");
                }
            }
        }

        // ---------- Itens, baús, monstros ----------

        private void Update()
        {
            if (_restartAt >= 0f)
            {
                if (Time.time >= _restartAt) Restart();
                return;
            }
            if (!Playing) return;

            if (Time.time >= _nextEndCheck)
            {
                _nextEndCheck = Time.time + 0.25f;
                CheckEnd();
            }
        }

        private void OnMonsterDied(Monster monster)
        {
            if (!Playing) return;
            Vector3 pos = monster.transform.position;
            LootSource source = monster.Kind == MonsterKind.Archer ? LootSource.Archer : LootSource.Warrior;
            List<LootEntry> entries = Roll(source);

            // A chave sai do último esqueleto da onda 2 da sala de Combate (dentro dos restos dele).
            MonsterDirector waves = MonsterDirector.Instance;
            if (!_keyDropped && waves != null && waves.Wave2Cleared)
            {
                _keyDropped = true;
                entries.Add(LootEntry.OfResource(ItemId.Key, 1));
                ContainerRules.Shuffle(entries, _rng);
                Telemetry($"key_drop monstro={monster.LogName} pos={pos.x:F1},{pos.z:F1}");
                TelemetryLog.Write("key_drop", "monstro", monster.LogName);
            }
            // Provisório para teste: o primeiro esqueleto morto no andar leva o Olho da Hidra (invoca o chefe no altar).
            if (!_sigilDropped)
            {
                _sigilDropped = true;
                entries.Add(LootEntry.OfResource(ItemId.Sigil, 1));
                ContainerRules.Shuffle(entries, _rng);
                TelemetryLog.Write("sigil_drop", "monstro", monster.LogName);
            }
            SpawnLoot(entries, Scatter(pos, 0.3f), ContainerKind.Restos, "restos do esqueleto", monster.LogName);
        }

        /// <summary>Cada Falsa Hidra deixa um contêiner com o sorteio do baú do tesouro.</summary>
        private void OnBossDied(Boss boss)
        {
            if (!Playing) return;
            List<LootEntry> entries = Roll(LootSource.TreasureChest);
            entries.AddRange(Roll(LootSource.TreasureChest));
            SpawnLoot(entries, Scatter(boss.transform.position, 0.5f), ContainerKind.Restos, $"restos da {boss.DisplayName}", boss.LogName);
        }

        /// <summary>Sorteia o conteúdo de um contêiner: recursos da tabela + itens com raridade, em ordem embaralhada.</summary>
        private List<LootEntry> Roll(LootSource source)
        {
            LootSettings.Table table = _loot.For(source);
            var entries = new List<LootEntry>();
            int rolls = FloorEvents.LootRolls(FloorEvents.For(DungeonNetwork.CurrentSeed)); // "Andar abençoado" sorteia 2x
            for (int r = 0; r < rolls; r++)
            {
                foreach ((ItemId item, int count) in LootRules.Roll(table, _rng)) entries.Add(LootEntry.OfResource(item, count));
                foreach (ItemStack s in ContainerRules.RollItems(Catalog, source, _rng)) entries.Add(LootEntry.OfItem(s));
            }
            ContainerRules.Shuffle(entries, _rng);
            return entries;
        }

        private ItemCatalog Catalog => _catalog != null ? _catalog : ItemCatalog.Defaults;

        private LootDrop SpawnLoot(List<LootEntry> entries, Vector3 pos, ContainerKind kind, string label, string source)
        {
            string text = Describe(entries);
            Telemetry($"loot_drop fonte={source} itens={text}");
            TelemetryLog.Write("loot_drop", "fonte", source, "itens", text, "conteiner", kind.ToString());
            if (entries.Count == 0) return null;
            return LootDrop.SpawnContainer(_dropPrefab, pos, kind, entries, label);
        }

        /// <summary>Contêiner novo (itens largados, o que não coube). Usado pelo equipamento.</summary>
        public void ServerSpawnContainer(Vector3 near, ContainerKind kind, List<LootEntry> entries, string label)
        {
            Vector3 pos = RunFloor.Flat(near);
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = RunFloor.Flat(hit.position);
            SpawnLoot(entries, pos, kind, label, label);
        }

        public string Describe(List<LootEntry> entries)
        {
            if (entries.Count == 0) return "nada";
            var parts = new List<string>();
            foreach (LootEntry e in entries)
                parts.Add(e.IsResource ? $"{LootSettings.Name((ItemId)e.Resource)}x{e.Amount}" : $"{Catalog.Get(e.Item.Def)?.Id ?? "?"}:{e.Item.Rarity}x{e.Amount}");
            return string.Join(",", parts);
        }

        /// <summary>Range de saque do servidor (com a folga do lag).</summary>
        public float LootRange => _match.InteractRange + _match.InteractTolerance + 0.6f;

        /// <summary>Pegar uma linha revelada (index) ou todas as reveladas (index = -1). (x, y): casa pedida na mochila.</summary>
        public void ServerTake(PlayerRun run, LootDrop drop, int index, int x = -1, int y = -1, bool equip = false)
        {
            if (!CanUseContainer(run, drop)) return;
            int from = index < 0 ? 0 : index, to = index < 0 ? drop.RevealedCount - 1 : index;
            PlayerEquipment equipment = run.GetComponent<PlayerEquipment>();
            bool full = false;
            for (int i = from; i <= to && i < drop.RevealedCount; i++)
            {
                LootEntry e = drop.Revealed[i];
                if (e.Taken) continue;
                int amount = e.Amount;
                if (e.IsResource)
                {
                    // Recurso ocupa casa no armazenamento: pega o que couber, o resto fica no contêiner.
                    amount = run.ServerAdd((ItemId)e.Resource, e.Amount, index >= 0 ? x : -1, index >= 0 ? y : -1);
                    if (amount <= 0) { full = true; continue; }
                    if (e.Resource == (byte)ItemId.Key) run.ServerNotice("Você pegou a chave do Tesouro");
                }
                else if (equip && equipment != null)
                {
                    if (!equipment.ServerEquipDirect(e.Item, out ItemStack displaced)) continue;
                    // O que saiu do espaço e não coube volta para o contêiner (antes de tirar a linha, para ele não sumir).
                    if (!displaced.IsEmpty) drop.ServerAddEntry(equipment.ToEntry(displaced));
                }
                else if (equipment == null || !equipment.ServerAddFound(e.Item, index >= 0 ? x : -1, index >= 0 ? y : -1))
                {
                    full = true;
                    continue;
                }
                string name = e.IsResource ? LootSettings.Name((ItemId)e.Resource) : Catalog.Get(e.Item.Def)?.Id ?? "?";
                int value = e.IsResource ? amount * _loot.Value((ItemId)e.Resource) : 0;
                Telemetry($"loot_pickup jogador={run.OwnerId} item={name} raridade={e.Rarity} qtd={amount} valor={value} mochila={run.ServerBag.Value(_loot)}");
                TelemetryLog.Write("loot_pickup", "jogador", run.OwnerId, "item", name, "raridade", e.Rarity.ToString(), "qtd", amount,
                    "valor", value, "mochila", run.ServerBag.Value(_loot));
                if (amount < e.Amount)
                {
                    drop.ServerSetEntryAmount(i, e.Amount - amount);
                    full = true;
                    continue;
                }
                drop.ServerTakeEntry(i, out _);
                if (drop.Taken) break;
            }
            if (full) run.ServerNotice("Armazenamento cheio");
        }

        /// <summary>Shift+clique no armazenamento com saque aberto: o item vai para dentro do contêiner.</summary>
        public void ServerPutInContainer(PlayerRun run, LootDrop drop, int backpackIndex)
        {
            if (!CanUseContainer(run, drop)) return;
            PlayerEquipment equipment = run.GetComponent<PlayerEquipment>();
            if (equipment == null || !equipment.ServerTakeForContainer(backpackIndex, out LootEntry entry)) return;
            drop.ServerAddEntry(entry);
            TelemetryLog.Write("loot_put", "jogador", run.OwnerId, "conteiner", drop.Label);
        }

        private bool CanUseContainer(PlayerRun run, LootDrop drop)
        {
            if (run == null || drop == null || drop.Taken || !Playing || run.Health.IsOut) return false;
            if (drop.Looter != run.OwnerId) return false;
            return (RunFloor.Flat(run.transform.position) - RunFloor.Flat(drop.transform.position)).magnitude <= LootRange;
        }

        /// <summary>Ponto no chão perto de <paramref name="center"/> (no NavMesh, para não cair dentro de parede).</summary>
        private Vector3 Scatter(Vector3 center, float radius)
        {
            double angle = _rng.NextDouble() * Math.PI * 2.0;
            float r = radius * (0.4f + 0.6f * (float)_rng.NextDouble());
            Vector3 p = RunFloor.Flat(center) + new Vector3(Mathf.Cos((float)angle) * r, 0f, Mathf.Sin((float)angle) * r);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) p = hit.position;
            p.y = 0f;
            return p;
        }

        // ---------- F ----------

        public void ServerInteract(PlayerRun run)
        {
            if (run == null || !Playing || run.Health.IsOut) return;
            float range = _match.InteractRange + _match.InteractTolerance;
            if (!PlayerRun.FindTarget(run.transform.position, run.ServerBag.Has(ItemId.Key), range, out InteractTarget target, run.ServerBag.Has(ItemId.Sigil))) return;

            switch (target.Kind)
            {
                case InteractKind.Chest:
                {
                    RunFloor.Chest chest = RunFloor.Chests[target.Index];
                    RunState.Instance.ServerOpenChest(target.Index);
                    string name = chest.Treasure ? "bau_tesouro" : "bau_comum";
                    Telemetry($"chest_open jogador={run.OwnerId} bau={target.Index} tipo={name}");
                    TelemetryLog.Write("chest_open", "jogador", run.OwnerId, "bau", target.Index, "tipo", name);
                    // O baú vira o contêiner (no lugar dele) e a revelação começa na hora.
                    LootDrop box = SpawnLoot(Roll(chest.Treasure ? LootSource.TreasureChest : LootSource.CommonChest),
                        RunFloor.Flat(chest.Position), ContainerKind.Bau, chest.Treasure ? "baú do tesouro" : "baú", name);
                    if (box != null) box.ServerStartLoot(run);
                    else run.ServerNotice("O baú estava vazio");
                    break;
                }
                case InteractKind.Door:
                    if (!run.ServerRemove(ItemId.Key))
                    {
                        run.ServerNotice("Porta trancada: precisa da chave");
                        return;
                    }
                    RunState.Instance.ServerOpenDoor();
                    if (MonsterDirector.Instance != null) MonsterDirector.Instance.Rebake(); // monstros passam a usar a porta
                    Telemetry($"door_open jogador={run.OwnerId}");
                    TelemetryLog.Write("door_open", "jogador", run.OwnerId);
                    break;
                case InteractKind.Altar:
                    if (!run.ServerRemove(ItemId.Sigil))
                    {
                        run.ServerNotice("O altar pede o Olho da Hidra");
                        return;
                    }
                    RunState.Instance.ServerUseAltar();
                    Boss.ServerSummon(_brutePrefab, _seerPrefab, RunFloor.AltarPosition, run.transform.position);
                    run.ServerNotice("As Falsas Hidras despertaram");
                    Telemetry($"boss_summon jogador={run.OwnerId}");
                    TelemetryLog.Write("boss_summon", "jogador", run.OwnerId);
                    break;
                case InteractKind.Loot:
                    target.Drop.ServerStartLoot(run);
                    Telemetry($"loot_open jogador={run.OwnerId} conteiner=\"{target.Drop.Label}\" revelados={target.Drop.RevealedCount}/{target.Drop.Total}");
                    TelemetryLog.Write("loot_open", "jogador", run.OwnerId, "conteiner", target.Drop.Label, "tipo", target.Drop.Kind.ToString());
                    break;
            }
        }

        // ---------- Morte e extração ----------

        public void ServerOnPlayerDeath(PlayerRun run, ICombatant attacker, string weapon)
        {
            string cause = Combatants.Name(attacker);
            int[] contents = run.ServerTakeAll();
            int value = LootRules.Value(contents, _loot);
            PlayerEquipment equipment = run.GetComponent<PlayerEquipment>();
            // Morreu, perdeu tudo: equipamento, bolsa de utilidades e armazenamento viram o contêiner do corpo.
            // Só o bolso mágico (e o que está nele) fica. Renasce com o kit inicial.
            List<ItemStack> items = equipment != null ? equipment.ServerTakeEverything() : new List<ItemStack>();
            TelemetryLog.Write("player_death", "vitima", run.OwnerId, "assassino", cause, "assassino_tipo", TelemetryLog.Kind(attacker),
                "arma", weapon, "familia", TelemetryJson.WeaponFamily(weapon), "valor_perdido", value, "itens", contents);
            Telemetry($"player_death jogador={run.OwnerId} causa={cause} arma={weapon} valor_perdido={value} itens=\"{LootRules.Describe(contents)}\"");
            var entries = new List<LootEntry>();
            for (int i = 0; i < contents.Length; i++)
                if (contents[i] > 0) entries.Add(LootEntry.OfResource((ItemId)i, contents[i]));
            foreach (ItemStack s in items) entries.Add(equipment.ToEntry(s));
            if (entries.Count == 0) return;
            ContainerRules.Shuffle(entries, _rng);
            ServerSpawnContainer(run.transform.position, ContainerKind.Mochila, entries, $"mochila de {run.PlayerName}");
        }

        public void ServerExtract(PlayerRun run)
        {
            int value = run.ServerBag.Value(_loot);
            run.ServerSetStatus(RunStatus.Extracted, value);
            Telemetry($"extract jogador={run.OwnerId} valor={value} itens=\"{LootRules.Describe(run.ServerBag.Counts)}\" " +
                      $"tempo={Time.time - _matchStart:F0}s");
            TelemetryLog.Write("extract", "jogador", run.OwnerId, "valor", value, "itens", (int[])run.ServerBag.Counts.Clone(),
                "tempo_s", Time.time - _matchStart);
            run.ServerNotice($"Você extraiu com {value} de ouro");
            CheckEnd();
        }

        private void CheckEnd()
        {
            if (!Playing) return;
            int players = 0, extracted = 0;
            foreach (PlayerRun run in PlayerRun.All)
            {
                if (run == null) continue;
                players++;
                if (run.IsExtracted) extracted++;
            }
            float elapsed = Time.time - _matchStart;
            if (MatchRules.ShouldEnd(players, extracted, elapsed, _limitSeconds))
                EndMatch(extracted >= players ? "todos_extrairam" : "tempo_esgotado", elapsed);
        }

        private void EndMatch(string reason, float elapsed)
        {
            int match = RunState.Instance.Match;
            var text = new StringBuilder();
            text.Append($"Partida {match} terminou ({(reason == "todos_extrairam" ? "todos extraíram" : "tempo esgotado")}) em {Clock(elapsed)}\n");
            var results = new List<string>();
            foreach (PlayerRun run in PlayerRun.All.ToArray())
            {
                if (run == null) continue;
                if (run.IsExtracted)
                {
                    text.Append($"Jogador {run.OwnerId}: extraiu com {run.ExtractedValue} de ouro ({LootRules.Describe(run.ServerBag.Counts)})\n");
                    results.Add($"{run.OwnerId}:extraiu:{run.ExtractedValue}");
                    TelemetryLog.Write("player_result", "jogador", run.OwnerId, "resultado", "extraiu", "valor", run.ExtractedValue);
                }
                else
                {
                    // Quem não saiu pelo portal perde o que carregava.
                    int[] lost = run.ServerTakeAll();
                    int value = LootRules.Value(lost, _loot);
                    run.ServerSetStatus(RunStatus.Waiting);
                    text.Append($"Jogador {run.OwnerId}: não extraiu, perdeu {value} de ouro\n");
                    results.Add($"{run.OwnerId}:nao_extraiu:{value}");
                    TelemetryLog.Write("player_result", "jogador", run.OwnerId, "resultado", "nao_extraiu", "valor_perdido", value);
                }
            }
            Telemetry($"match_end partida={match} motivo={reason} duracao={elapsed:F0}s resultado={string.Join(";", results)}");
            TelemetryLog.Write("match_end", "partida", match, "motivo", reason, "duracao_s", elapsed, "resultado", string.Join(";", results));
            float delay = _match.RestartDelaySeconds;
            text.Append($"Andar novo em {delay:F0} s...");
            RunState.Instance.ServerEndMatch(text.ToString(), delay);
            _restartAt = Time.time + delay;
        }

        private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        /// <summary>
        /// Andar novo (seed nova): limpa itens e monstros, monta, e põe todos na Entrada. Quem extraiu desce com
        /// tudo o que carregava; quem não extraiu recebe o kit inicial.
        /// </summary>
        private void Restart()
        {
            _restartAt = -1f;
            _resetting = true;
            foreach (LootDrop drop in LootDrop.All.ToArray())
                if (drop != null) drop.ServerMarkTaken();
            if (MonsterDirector.Instance != null) MonsterDirector.Instance.Shutdown();

            int seed = new System.Random(DungeonNetwork.CurrentSeed).Next(0, int.MaxValue);
            RunState.Instance.ServerNewMatch();
            _dungeon.ServerStartFloor(seed);
            StartCoroutine(ResetPlayers());
        }

        /// <summary>Espera os clientes montarem o andar novo antes de pôr os jogadores nele.</summary>
        private IEnumerator ResetPlayers()
        {
            yield return new WaitForSeconds(1f);
            foreach (PlayerRun run in PlayerRun.All.ToArray())
            {
                if (run == null) continue;
                bool keeps = run.IsExtracted;
                run.ServerReset();
                PlayerEquipment equipment = run.GetComponent<PlayerEquipment>();
                if (equipment != null && !keeps) equipment.ServerGiveStartingKit(keepPocket: true);
                run.Health.Motor.ServerResetAbilities();
                run.Health.ServerRevive();
                Debug.Log($"[Partida] jogador={run.OwnerId} na Entrada, {(keeps ? "manteve o que extraiu" : "kit inicial")}");
            }
            _matchStart = Time.time;
            _resetting = false;
        }
    }
}
