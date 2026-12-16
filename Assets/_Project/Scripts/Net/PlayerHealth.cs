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
    public class PlayerHealth : NetworkBehaviour, ICombatant
    {
        /// <summary>Todos os jogadores vivos ou mortos nesta cena (servidor e clientes).</summary>
        public static readonly List<PlayerHealth> All = new();

        private readonly SyncVar<int> _health = new(100);
        private readonly SyncVar<bool> _dead = new(false);
        /// <summary>Vida extra da armadura (Etapa A).</summary>
        private readonly SyncVar<int> _bonusHealth = new(0);

        private PlayerMotor _motor;
        private PlayerRun _run;

        public int Health => _health.Value;
        public int MaxHealth => _motor.Combat.MaxHealth + _bonusHealth.Value;
        public bool IsDead => _dead.Value;
        /// <summary>Morto, extraído ou esperando o recomeço: não é alvo, não leva dano, não anda.</summary>
        public bool IsOut => _dead.Value || (_run != null && _run.IsOut);
        bool ICombatant.IsDead => IsOut;
        public PlayerRun Run => _run;
        public PlayerMotor Motor => _motor;
        public int Team => Teams.Players;
        public bool IsBlocking => _motor.IsBlocking;
        public string LogName => OwnerId.ToString();
        public void ServerApplySlow(float seconds) => _motor.ServerApplySlow(seconds);

        /// <summary>(vida anterior, vida nova). Dispara no cliente quando a vida muda.</summary>
        public event Action<int, int> HealthChanged;
        public event Action Died;
        public event Action Respawned;
        /// <summary>Qualquer jogador morreu (cliente): vítima e dono do atacante (-1 = monstro ou armadilha). Kill feed.</summary>
        public static event Action<PlayerHealth, int> AnyDied;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _run = GetComponent<PlayerRun>();
            _health.OnChange += (prev, next, asServer) =>
            {
                if (!asServer || !IsClientStarted) HealthChanged?.Invoke(prev, next);
                if (!asServer && LogHealth) Debug.Log($"[Hp] dono={OwnerId} vida={next}");
            };
            // Morto: o motor ignora input e desliga a colisão (servidor e clientes).
            _dead.OnChange += (prev, next, asServer) => RefreshMotor();
        }

        private void OnEnable()
        {
            All.Add(this);
            Combatants.All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            Combatants.All.Remove(this);
        }

        // Cura ao longo do tempo (só servidor), aplicada um pouco a cada tick.
        private int _healTotal;
        private int _healTicks;
        private int _healIndex;
        private int _healApplied;
        private string _healSource;

        public override void OnStartNetwork() => TimeManager.OnTick += OnTick;

        public override void OnStopNetwork()
        {
            if (TimeManager != null) TimeManager.OnTick -= OnTick;
        }

        /// <summary>Começa uma cura de <paramref name="total"/> ao longo de <paramref name="seconds"/>. Só no servidor.</summary>
        [Server]
        public void ServerStartHeal(int total, float seconds, string source)
        {
            if (IsDead || total <= 0) return;
            _healTotal = total;
            _healTicks = DodgeRules.SecondsToTicks(seconds, (float)TimeManager.TickDelta);
            _healIndex = 0;
            _healApplied = 0;
            _healSource = source;
            Debug.Log($"[Combate] cura_inicio fonte={source} alvo={OwnerId} total={total} segundos={seconds:F1} vida={_health.Value}");
        }

        private void OnTick()
        {
            if (!IsServerStarted || _healIndex >= _healTicks) return;
            if (IsDead)
            {
                _healIndex = _healTicks; // morrer cancela a cura
                return;
            }

            int amount = MagicRules.HealForTick(_healTotal, _healTicks, _healIndex++);
            int before = _health.Value;
            _health.Value = Mathf.Min(MaxHealth, before + amount);
            _healApplied += _health.Value - before;

            if (_healIndex >= _healTicks)
                Debug.Log($"[Combate] cura fonte={_healSource} alvo={OwnerId} curado={_healApplied} vida={_health.Value}");
        }

        public override void OnStartServer()
        {
            _health.Value = MaxHealth;
            _dead.Value = false;
        }

        /// <summary>Morto ou fora da partida: o motor ignora input e desliga a colisão.</summary>
        internal void RefreshMotor() => _motor.SetDead(IsOut);

        /// <summary>Troca de armadura: muda a vida máxima (ganha a diferença; se diminuir, corta o excesso).</summary>
        [Server]
        public void ServerSetBonusHealth(int bonus)
        {
            if (bonus == _bonusHealth.Value) return;
            int diff = bonus - _bonusHealth.Value;
            _bonusHealth.Value = bonus;
            if (IsDead) return;
            _health.Value = Mathf.Clamp(_health.Value + Mathf.Max(0, diff), 1, MaxHealth);
        }

        /// <summary>Aplica dano já calculado (escudo incluído). Só no servidor.</summary>
        [Server]
        public void ServerTakeDamage(int damage, ICombatant attacker, string weapon)
        {
            if (IsOut || damage <= 0) return;
            // Pele de Pedra (Q da armadura média): metade do dano enquanto ativa.
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * _motor.DamageTakenMultiplier));
            if (_run != null) _run.ServerOnDamaged();
            LootDrop.ServerInterruptLooter(OwnerId); // dano interrompe o saque

            _health.Value = CombatRules.ApplyDamage(_health.Value, damage);
            Debug.Log($"[Combate] dano atacante={Id(attacker)} vitima={OwnerId} arma={weapon} dano={damage} vida={_health.Value}");
            TelemetryLog.Write("player_damage", "vitima", OwnerId, "atacante", Id(attacker), "atacante_tipo", TelemetryLog.Kind(attacker),
                "arma", weapon, "familia", TelemetryJson.WeaponFamily(weapon), "dano", damage, "vida", _health.Value);

            if (_health.Value > 0) return;

            _dead.Value = true;
            Debug.Log($"[Combate] morte atacante={Id(attacker)} vitima={OwnerId} arma={weapon}");
            ObserversDied(attacker is PlayerHealth p ? p.OwnerId : -1);
            if (RunDirector.Instance != null && _run != null) RunDirector.Instance.ServerOnPlayerDeath(_run, attacker, weapon);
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

        /// <summary>Partida nova: volta à Entrada com vida cheia (cancela renascimento e cura pendentes).</summary>
        [Server]
        public void ServerRevive()
        {
            StopAllCoroutines();
            _healIndex = _healTicks;
            _motor.ServerTeleport(PickSpawnPoint());
            _health.Value = MaxHealth;
            _dead.Value = false;
            RefreshMotor();
            ObserversRespawned();
        }

        internal Vector3 PickSpawnPoint()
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
            AnyDied?.Invoke(this, attackerOwnerId);
        }

        [ObserversRpc(RunLocally = false)]
        private void ObserversRespawned()
        {
            Respawned?.Invoke();
        }

        private static string Id(ICombatant c) => Combatants.Name(c);

        private static readonly bool LogHealth =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-logpos") >= 0 ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-botmove") >= 0;
    }
}
