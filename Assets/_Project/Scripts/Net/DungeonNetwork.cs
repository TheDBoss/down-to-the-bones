using System;
using FishNet;
using FishNet.Broadcast;
using FishNet.Component.Spawning;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>Seed do andar, enviada a cada cliente quando ele entra.</summary>
    public struct DungeonSeedBroadcast : IBroadcast
    {
        public int Seed;
    }

    /// <summary>
    /// O servidor escolhe a seed ao iniciar (ou usa -seed N), monta o andar e põe os nascimentos na Entrada.
    /// Cada cliente recebe a seed ao autenticar (antes do seu personagem nascer) e monta o mesmo andar localmente.
    /// </summary>
    public class DungeonNetwork : MonoBehaviour
    {
        [SerializeField] private RoomLibrary _library;
        [Header("Esqueletos (tarefa 9)")]
        [SerializeField] private Monster _warriorPrefab;
        [SerializeField] private Monster _archerPrefab;
        [SerializeField] private MonsterSettings _monsterSettings;
        [Header("Partida (tarefa 10)")]
        [SerializeField] private LootSettings _lootSettings;
        [SerializeField] private MatchSettings _matchSettings;
        [SerializeField] private LootDrop _lootDropPrefab;
        [SerializeField] private RunState _runStatePrefab;
        [Header("Itens (Etapa A)")]
        [SerializeField] private ItemCatalog _itemCatalog;
        [Tooltip("Porta trancada do Tesouro (visual e colisor, sem rede: o estado vem do RunState).")]
        [SerializeField] private GameObject _doorPrefab;
        [Header("Chefe duplo As Falsas Hidras")]
        [SerializeField] private Boss _brutePrefab;
        [SerializeField] private Boss _seerPrefab;
        [Tooltip("Altar da sala de Combate (só visual).")]
        [SerializeField] private GameObject _altarPrefab;

        /// <summary>Seed em uso neste processo (-1 antes de montar).</summary>
        public static int CurrentSeed { get; private set; } = -1;

        private NetworkManager _nm;

        private void Awake()
        {
            _nm = GetComponent<NetworkManager>() ?? InstanceFinder.NetworkManager;
            _nm.ServerManager.OnServerConnectionState += OnServerState;
            _nm.ServerManager.OnAuthenticationResult += OnClientAuthenticated;
            _nm.ClientManager.RegisterBroadcast<DungeonSeedBroadcast>(OnSeedReceived);
        }

        private void OnDestroy()
        {
            if (_nm == null) return;
            _nm.ServerManager.OnServerConnectionState -= OnServerState;
            _nm.ServerManager.OnAuthenticationResult -= OnClientAuthenticated;
            _nm.ClientManager.UnregisterBroadcast<DungeonSeedBroadcast>(OnSeedReceived);
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started || CurrentSeed >= 0) return;

            string[] cmd = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(cmd, "-seed");
            int seed = i >= 0 && i + 1 < cmd.Length && int.TryParse(cmd[i + 1], out int forced)
                ? forced
                : new System.Random().Next(0, int.MaxValue);

            RunDirector.Create(gameObject, this, _lootSettings, _matchSettings, _lootDropPrefab, _runStatePrefab, _itemCatalog)
                .SetBossPrefabs(_brutePrefab, _seerPrefab);
            ServerStartFloor(seed);
        }

        /// <summary>
        /// Servidor: monta o andar da seed, põe os nascimentos na Entrada, avisa os clientes já conectados,
        /// e começa monstros e partida. Usado no início e a cada recomeço.
        /// </summary>
        public void ServerStartFloor(int seed)
        {
            Build(seed, true);
            if (_nm.ServerManager.Clients.Count > 0)
                _nm.ServerManager.Broadcast(new DungeonSeedBroadcast { Seed = seed });

            var spawner = _nm.GetComponent<PlayerSpawner>();
            var spawns = DungeonAssembler.Markers(DungeonRuntime.Root, MarkerKind.PlayerSpawn);
            if (spawner != null && spawns.Count > 0)
                spawner.Spawns = spawns.ConvertAll(m => m.transform).ToArray();

            MonsterDirector.Create(gameObject, _warriorPrefab, _archerPrefab, _monsterSettings)
                .Begin(DungeonRuntime.Current, DungeonRuntime.Root);
            if (RunDirector.Instance != null) RunDirector.Instance.BeginFloor(seed);
        }

        /// <summary>Andar montado neste processo (cliente de teste com -botmove usa para andar sozinho).</summary>
        public static event Action<GameObject> FloorBuilt;

        private void OnClientAuthenticated(NetworkConnection conn, bool authenticated)
        {
            if (authenticated && CurrentSeed >= 0)
                conn.Broadcast(new DungeonSeedBroadcast { Seed = CurrentSeed });
        }

        private void OnSeedReceived(DungeonSeedBroadcast msg, Channel channel)
        {
            // No modo host o servidor já montou o andar neste processo.
            if (_nm.IsServerStarted || CurrentSeed == msg.Seed) return;
            Build(msg.Seed, false);
        }

        private void Build(int seed, bool asServer)
        {
            if (_library == null)
            {
                Debug.LogError("[Andar] DungeonNetwork sem RoomLibrary.");
                return;
            }
            DungeonRuntime.Build(seed, _library);
            CurrentSeed = seed;
            float tickDelta = _nm.TimeManager != null ? (float)_nm.TimeManager.TickDelta : 1f / 30f;
            RunFloor.Setup(DungeonRuntime.Root, _doorPrefab, _matchSettings, tickDelta, _altarPrefab);
            FloorBuilt?.Invoke(DungeonRuntime.Root);
            DungeonLayout layout = DungeonRuntime.Current;
            Debug.Log($"[Andar] seed={seed} hash={layout.Hash():X8} tentativas={layout.Attempts} servidor={asServer} salas={DungeonRuntime.Describe(layout)}");
        }
    }
}
