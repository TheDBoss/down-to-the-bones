using System;
using System.Collections;
using System.Collections.Generic;
using FishNet.Component.Spawning;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Vida, morte e renascimento. Só o servidor muda a vida; ela é replicada por SyncVar.
    /// Morte e renascimento também vão por RPC, para efeitos e telemetria.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerHealth : NetworkBehaviour
    {
        /// <summary>Todos os jogadores vivos ou mortos nesta cena (servidor e clientes).</summary>
        public static readonly List<PlayerHealth> All = new();

        private readonly SyncVar<int> _health = new(100);
        private readonly SyncVar<bool> _dead = new(false);

        private PlayerMotor _motor;

        public int Health => _health.Value;
        public int MaxHealth => _motor.Combat.MaxHealth;
        public bool IsDead => _dead.Value;
        public PlayerMotor Motor => _motor;

        /// <summary>(vida anterior, vida nova). Dispara no cliente quando a vida muda.</summary>
        public event Action<int, int> HealthChanged;
        public event Action Died;
        public event Action Respawned;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _health.OnChange += (prev, next, asServer) =>
            {
                if (!asServer || !IsClientStarted) HealthChanged?.Invoke(prev, next);
                if (!asServer && LogHealth) Debug.Log($"[Hp] dono={OwnerId} vida={next}");
            };
            // Morto: o motor ignora input e desliga a colisão (servidor e clientes).
            _dead.OnChange += (prev, next, asServer) => _motor.SetDead(next);
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public override void OnStartServer()
        {
            _health.Value = MaxHealth;
            _dead.Value = false;
        }

        /// <summary>Aplica dano já calculado (escudo incluído). Só no servidor.</summary>
        [Server]
        public void ServerTakeDamage(int damage, PlayerHealth attacker, string weapon)
        {
            if (IsDead || damage <= 0) return;

            _health.Value = CombatRules.ApplyDamage(_health.Value, damage);
            Debug.Log($"[Combate] dano atacante={Id(attacker)} vitima={OwnerId} arma={weapon} dano={damage} vida={_health.Value}");

            if (_health.Value > 0) return;

            _dead.Value = true;
            Debug.Log($"[Combate] morte atacante={Id(attacker)} vitima={OwnerId} arma={weapon}");
            ObserversDied(attacker != null ? attacker.OwnerId : -1);
            StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(_motor.Combat.RespawnSeconds);
            if (!IsServerStarted) yield break;

            _motor.ServerTeleport(PickSpawnPoint());
            _health.Value = MaxHealth;
            _dead.Value = false;
            Debug.Log($"[Combate] renascimento vitima={OwnerId} vida={MaxHealth}");
            ObserversRespawned();
        }

        private Vector3 PickSpawnPoint()
        {
            var spawner = FindAnyObjectByType<PlayerSpawner>();
            if (spawner != null && spawner.Spawns != null && spawner.Spawns.Length > 0)
            {
                Transform t = spawner.Spawns[Mathf.Abs(OwnerId) % spawner.Spawns.Length];
                if (t != null) return t.position;
            }
            return new Vector3(0f, 0.1f, 0f);
        }

        [ObserversRpc(RunLocally = false)]
        private void ObserversDied(int attackerOwnerId)
        {
            Died?.Invoke();
        }

        [ObserversRpc(RunLocally = false)]
        private void ObserversRespawned()
        {
            Respawned?.Invoke();
        }

        private static string Id(PlayerHealth p) => p != null ? p.OwnerId.ToString() : "?";

        private static readonly bool LogHealth =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-logpos") >= 0 ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-botmove") >= 0;
    }
}
