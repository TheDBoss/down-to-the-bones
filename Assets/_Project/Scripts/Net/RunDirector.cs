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
        private RunState _statePrefab;
        private DungeonNetwork _dungeon;
        private TimeManager _time;

        private System.Random _rng = new(1);
        private float _matchStart;
        private bool _keyDropped;
        private float _restartAt = -1f;
        private float _nextPickup;
        private float _nextEndCheck;
        private float _limitSeconds;

        public LootSettings Loot => _loot;
        public MatchSettings Match => _match;
        private bool _resetting;

        public bool Playing => !_resetting && _restartAt < 0f && RunState.Instance != null && RunState.Instance.Phase == MatchPhase.Playing;

        public static RunDirector Create(GameObject host, DungeonNetwork dungeon, LootSettings loot, MatchSettings match,
            LootDrop dropPrefab, RunState statePrefab)
        {
            var director = host.AddComponent<RunDirector>();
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
            _time = InstanceFinder.TimeManager;
            if (_time != null) _time.OnTick += OnTick;
        }

        private void OnDisable()
        {
            Monster.ServerDied -= OnMonsterDied;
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
            Debug.Log($"[Partida] inicio partida={match} seed={seed} baus={RunFloor.Chests.Count} espinhos={RunFloor.Plates.Count} " +
                      $"porta={RunFloor.HasDoor} portal={RunFloor.HasPortal} limite={_limitSeconds:F0}s");
        }

        // ---------- Espinhos ----------

        private void OnTick()
        {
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

            if (Time.time >= _nextPickup)
            {
                _nextPickup = Time.time + 0.1f;
                AutoPickup();
            }
            if (Time.time >= _nextEndCheck)
            {
                _nextEndCheck = Time.time + 0.25f;
                CheckEnd();
            }
        }

        /// <summary>Itens soltos (não a mochila) vão para quem passar perto.</summary>
        private void AutoPickup()
        {
            foreach (LootDrop drop in LootDrop.All.ToArray())
            {
                if (drop == null || drop.Taken || drop.IsBackpack) continue;
                if (Time.time - drop.SpawnTime < 0.4f) continue; // deixa ver o item cair
                PlayerRun nearest = null;
                float best = _match.PickupRadius;
                foreach (PlayerRun run in PlayerRun.All)
                {
                    if (run == null || run.Health.IsOut) continue;
                    float d = (RunFloor.Flat(run.transform.position) - RunFloor.Flat(drop.transform.position)).magnitude;
                    if (d <= best)
                    {
                        best = d;
                        nearest = run;
                    }
                }
                if (nearest == null) continue;
                nearest.ServerAdd(drop.Item, drop.Count);
                Telemetry($"loot_pickup jogador={nearest.OwnerId} item={LootSettings.Name(drop.Item)} qtd={drop.Count} " +
                          $"valor={drop.Count * _loot.Value(drop.Item)} mochila={nearest.ServerBag.Value(_loot)}");
                TelemetryLog.Write("loot_pickup", "jogador", nearest.OwnerId, "item", LootSettings.Name(drop.Item), "qtd", drop.Count,
                    "valor", drop.Count * _loot.Value(drop.Item), "mochila", nearest.ServerBag.Value(_loot));
                if (drop.Item == ItemId.Key) nearest.ServerNotice("Você pegou a chave do Tesouro");
                drop.ServerMarkTaken();
            }
        }

        private void OnMonsterDied(Monster monster)
        {
            if (!Playing) return;
            Vector3 pos = monster.transform.position;
            Drop(_loot.For(monster.Kind == MonsterKind.Archer ? LootSource.Archer : LootSource.Warrior), pos, monster.LogName);

            // A chave sai do último esqueleto da onda 2 da sala de Combate.
            MonsterDirector waves = MonsterDirector.Instance;
            if (!_keyDropped && waves != null && waves.Wave2Cleared)
            {
                _keyDropped = true;
                LootDrop.SpawnItem(_dropPrefab, Scatter(pos, 0.3f), ItemId.Key, 1);
                Telemetry($"key_drop monstro={monster.LogName} pos={pos.x:F1},{pos.z:F1}");
                TelemetryLog.Write("key_drop", "monstro", monster.LogName);
            }
        }

        private void Drop(LootSettings.Table table, Vector3 center, string source)
        {
            List<(ItemId Item, int Count)> rolled = LootRules.Roll(table, _rng);
            for (int extra = 1; extra < FloorEvents.LootRolls(FloorEvents.For(DungeonNetwork.CurrentSeed)); extra++)
                rolled.AddRange(LootRules.Roll(table, _rng)); // evento "Andar abençoado"
            var parts = new List<string>();
            foreach ((ItemId item, int count) in rolled)
            {
                LootDrop.SpawnItem(_dropPrefab, Scatter(center, 1f), item, count);
                parts.Add($"{LootSettings.Name(item)}x{count}");
            }
            Telemetry($"loot_drop fonte={source} itens={(parts.Count > 0 ? string.Join(",", parts) : "nada")}");
            TelemetryLog.Write("loot_drop", "fonte", source, "itens", parts.Count > 0 ? string.Join(",", parts) : "nada");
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
            if (!PlayerRun.FindTarget(run.transform.position, run.ServerBag.Has(ItemId.Key), range, out InteractTarget target)) return;

            switch (target.Kind)
            {
                case InteractKind.Chest:
                {
                    RunFloor.Chest chest = RunFloor.Chests[target.Index];
                    RunState.Instance.ServerOpenChest(target.Index);
                    Vector3 toPlayer = RunFloor.Flat(run.transform.position - chest.Position);
                    Vector3 front = RunFloor.Flat(chest.Position) + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector3.forward) * 1.5f;
                    string name = chest.Treasure ? "bau_tesouro" : "bau_comum";
                    Telemetry($"chest_open jogador={run.OwnerId} bau={target.Index} tipo={name}");
                    TelemetryLog.Write("chest_open", "jogador", run.OwnerId, "bau", target.Index, "tipo", name);
                    Drop(_loot.For(chest.Treasure ? LootSource.TreasureChest : LootSource.CommonChest), front, name);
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
                case InteractKind.Backpack:
                {
                    LootDrop bag = target.Drop;
                    int[] contents = bag.Contents ?? new int[LootSettings.ItemCount];
                    run.ServerAddAll(contents);
                    Telemetry($"backpack_pickup jogador={run.OwnerId} mochila=\"{bag.Label}\" valor={LootRules.Value(contents, _loot)} " +
                              $"itens=\"{LootRules.Describe(contents)}\"");
                    TelemetryLog.Write("backpack_pickup", "jogador", run.OwnerId, "mochila", bag.Label, "valor", LootRules.Value(contents, _loot),
                        "itens", contents);
                    run.ServerNotice($"Pegou a {bag.Label}: {LootRules.Describe(contents)}");
                    bag.ServerMarkTaken();
                    break;
                }
            }
        }

        // ---------- Morte e extração ----------

        public void ServerOnPlayerDeath(PlayerRun run, ICombatant attacker, string weapon)
        {
            string cause = Combatants.Name(attacker);
            int[] contents = run.ServerTakeAll();
            int value = LootRules.Value(contents, _loot);
            TelemetryLog.Write("player_death", "vitima", run.OwnerId, "assassino", cause, "assassino_tipo", TelemetryLog.Kind(attacker),
                "arma", weapon, "familia", TelemetryJson.WeaponFamily(weapon), "valor_perdido", value, "itens", contents);
            Telemetry($"player_death jogador={run.OwnerId} causa={cause} arma={weapon} valor_perdido={value} itens=\"{LootRules.Describe(contents)}\"");
            bool any = false;
            foreach (int c in contents) any |= c > 0;
            if (!any) return;
            Vector3 pos = RunFloor.Flat(run.transform.position);
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas)) pos = RunFloor.Flat(hit.position);
            LootDrop.SpawnBackpack(_dropPrefab, pos, contents, $"mochila do jogador {run.OwnerId}");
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

        /// <summary>Andar novo (seed nova): limpa itens e monstros, monta, e põe todos na Entrada de mochila vazia.</summary>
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
                run.ServerReset();
                run.Health.ServerRevive();
                Debug.Log($"[Partida] jogador={run.OwnerId} na Entrada, mochila vazia");
            }
            _matchStart = Time.time;
            _resetting = false;
        }
    }
}
