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
        private readonly SyncVar<MatchPhase> _phase = new(MatchPhase.Playing);
        private readonly SyncVar<int> _match = new(1);

        public MatchPhase Phase => _phase.Value;
        public int Match => _match.Value;
        public bool DoorOpen => _doorOpen.Value;
        public int ChestMask => _chestMask.Value;

        /// <summary>Texto do resumo da partida, segundos até recomeçar.</summary>
        public static event Action<string, float> SummaryReceived;

        private void Awake()
        {
            _chestMask.OnChange += (_, _, _) => ApplyToFloor();
            _doorOpen.OnChange += (_, _, _) => ApplyToFloor();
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
            if (RunFloor.ChestMask != _chestMask.Value || RunFloor.DoorOpen != _doorOpen.Value) ApplyToFloor();
        }

        private void ApplyToFloor()
        {
            _applying = true;
            RunFloor.Apply(_chestMask.Value, _doorOpen.Value);
            _applying = false;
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
            _phase.Value = MatchPhase.Playing;
            _match.Value++;
            ApplyToFloor();
        }

        [ObserversRpc(RunLocally = true)]
        private void ObserversSummary(string summary, float restartSeconds) => SummaryReceived?.Invoke(summary, restartSeconds);
    }
}
