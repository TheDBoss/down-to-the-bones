using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    public enum MatchPhase : byte
    {
        Playing = 0,
        Summary = 1,
    }

    /// <summary>
    /// Estado da partida que todos precisam ver: baús abertos, porta do Tesouro, fase e número da partida.
    /// Um só por servidor (nasce com o servidor e atravessa os recomeços). O servidor escreve; clientes aplicam
    /// ao andar local (<see cref="RunFloor"/>).
    /// </summary>
    public class RunState : NetworkBehaviour
    {
        public static RunState Instance { get; private set; }

        private readonly SyncVar<int> _chestMask = new(0);
        private readonly SyncVar<bool> _doorOpen = new(false);
        private readonly SyncVar<bool> _altarUsed = new(false);
        private readonly SyncVar<MatchPhase> _phase = new(MatchPhase.Playing);
        private readonly SyncVar<int> _match = new(1);
        private readonly SyncVar<uint> _endTick = new(0);

        public MatchPhase Phase => _phase.Value;
        public int Match => _match.Value;
        public bool DoorOpen => _doorOpen.Value;
        public int ChestMask => _chestMask.Value;

        /// <summary>Segundos até o andar fechar (0 se ainda não chegou do servidor).</summary>
        public float SecondsLeft => _endTick.Value == 0 || TimeManager == null ? 0f :
            Mathf.Max(0f, ((long)_endTick.Value - (long)TimeManager.Tick) * (float)TimeManager.TickDelta);

        /// <summary>Texto do resumo da partida, segundos até recomeçar.</summary>
        public static event Action<string, float> SummaryReceived;

        private void Awake()
        {
            _phase.OnChange += (_, next, asServer) =>
            {
                if (next == MatchPhase.Summary && LogSync && (asServer || !IsServerStarted)) StartCoroutine(LogSyncLater(_match.Value));
            };
            _chestMask.OnChange += (_, _, _) => ApplyToFloor();
            _doorOpen.OnChange += (_, _, _) => ApplyToFloor();
            _altarUsed.OnChange += (_, _, _) => ApplyToFloor();
        }

        public override void OnStartNetwork()
        {
            Instance = this;
            RunFloor.Changed += OnFloorChanged;
            ApplyToFloor();
        }

        public override void OnStopNetwork()
        {
            RunFloor.Changed -= OnFloorChanged;
            if (Instance == this) Instance = null;
        }

        private bool _applying;

        /// <summary>Andar novo montado neste processo: reaplica o estado atual.</summary>
        private void OnFloorChanged()
        {
            if (_applying) return;
            if (RunFloor.ChestMask != _chestMask.Value || RunFloor.DoorOpen != _doorOpen.Value || RunFloor.AltarUsed != _altarUsed.Value) ApplyToFloor();
        }

        private void ApplyToFloor()
        {
            _applying = true;
            RunFloor.Apply(_chestMask.Value, _doorOpen.Value, _altarUsed.Value);
            _applying = false;
        }

        private static readonly bool LogSync =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-logpos") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-botmove") >= 0;

        /// <summary>
        /// Teste: 3 s depois do fim da partida (todos parados), cada processo registra posição, vida e mochila de
        /// todos. Servidor e clientes têm de bater.
        /// </summary>
        private System.Collections.IEnumerator LogSyncLater(int match)
        {
            yield return new WaitForSeconds(3f);
            foreach (PlayerRun run in PlayerRun.All)
            {
                if (run == null) continue;
                Vector3 p = run.transform.position;
                Debug.Log($"[Sync] partida={match} jogador={run.OwnerId} pos={p.x:F2},{p.z:F2} vida={run.Health.Health} " +
                          $"situacao={run.Status} mochila={LootRules.Describe(run.Counts())} servidor={IsServerStarted}");
            }
            Debug.Log($"[Sync] partida={match} baus={_chestMask.Value} porta={_doorOpen.Value} andar={DungeonRuntime.Current?.Hash():X8} servidor={IsServerStarted}");
        }

        /// <summary>
        /// Tick em que o andar fecha. O servidor recalcula todo tick; só sincroniza quando muda mais de 1 s
        /// (arredondamento não gera tráfego).
        /// </summary>
        [Server]
        public void ServerSetDeadline(uint endTick)
        {
            long diff = (long)endTick - _endTick.Value;
            if (diff > 30 || diff < -30) _endTick.Value = endTick;
        }

        [Server]
        public void ServerOpenChest(int index)
        {
            _chestMask.Value |= 1 << index;
            ApplyToFloor();
        }

        [Server]
        public void ServerOpenDoor()
        {
            _doorOpen.Value = true;
            ApplyToFloor();
        }

        [Server]
        public void ServerUseAltar()
        {
            _altarUsed.Value = true;
            ApplyToFloor();
        }

        [Server]
        public void ServerEndMatch(string summary, float restartSeconds)
        {
            _phase.Value = MatchPhase.Summary;
            ObserversSummary(summary, restartSeconds);
        }

        [Server]
        public void ServerNewMatch()
        {
            _chestMask.Value = 0;
            _doorOpen.Value = false;
            _altarUsed.Value = false;
            _phase.Value = MatchPhase.Playing;
            _match.Value++;
            ApplyToFloor();
        }

        [ObserversRpc(RunLocally = true)]
        private void ObserversSummary(string summary, float restartSeconds) => SummaryReceived?.Invoke(summary, restartSeconds);
    }
}
