using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Mana (SyncVar), disparos do cajado e efeitos das magias. Tudo que causa dano ou cura roda só no servidor.
    /// Quem decide QUANDO lançar (cadência, recarga, arma, input) é o <see cref="PlayerMotor"/>, na predição;
    /// aqui o servidor confere a mana de novo e executa.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerHealth))]
    public class PlayerMagic : NetworkBehaviour, IProjectileOwner
    {
        [SerializeField] private MagicSettings _settings;

        private readonly SyncVar<float> _mana = new(100f);

        private PlayerMotor _motor;
        private PlayerHealth _health;

        public MagicSettings Settings => _settings != null ? _settings : MagicSettings.Defaults;
        public float Mana => _mana.Value;
        public float MaxMana => Settings.MaxMana;
        public PlayerHealth Health => _health;
        public bool IsAlive => this != null && isActiveAndEnabled;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
        }

        public override void OnStartServer() => _mana.Value = Settings.MaxMana;

        public override void OnStartNetwork() => TimeManager.OnTick += OnTick;

        public override void OnStopNetwork()
        {
            if (TimeManager != null) TimeManager.OnTick -= OnTick;
        }

        /// <summary>Regeneração de mana no servidor, por tick.</summary>
        private void OnTick()
        {
            if (!IsServerStarted || _health.IsDead) return;
            float next = MagicRules.Regenerate(_mana.Value, Settings.ManaRegenPerSecond, (float)TimeManager.TickDelta, Settings.MaxMana);
            if (!Mathf.Approximately(next, _mana.Value)) _mana.Value = next;
        }

        private Vector3 CastOrigin => transform.position + Vector3.up * 1.1f + transform.forward * 0.6f;

        /// <summary>Disparo básico do cajado. Só no servidor.</summary>
        [Server]
        internal void ServerFireStaff()
        {
            MagicSettings s = Settings;
            Vector3 origin = CastOrigin;
            Vector3 dir = Flat(transform.forward);
            int id = ServerProjectiles.Spawn(this, _health, ProjectileKind.Staff, origin, dir, s.ProjectileSpeed, s.StaffRange,
                s.ProjectileRadius, Mathf.RoundToInt(s.StaffDamage * _motor.Stats.WeaponMultiplier), 0f, "cajado");
            ObserversProjectileFired(id, ProjectileKind.Staff, origin, dir, s.ProjectileSpeed, s.StaffRange);
        }

        /// <summary>
        /// Executa uma magia já aprovada pelo motor. Confere e gasta a mana aqui, no servidor.
        /// Devolve false se faltou mana (o motor então desfaz a recarga).
        /// </summary>
        [Server]
        internal bool ServerCast(Spell spell, float aimDistance)
        {
            MagicSettings s = Settings;
            float cost = s.ManaCost(spell);
            if (_mana.Value + 1e-4f < cost) return false;
            _mana.Value = MagicRules.Spend(_mana.Value, cost);

            Vector3 forward = Flat(transform.forward);
            switch (spell)
            {
                case Spell.Fireball:
                {
                    Vector3 origin = CastOrigin;
                    float distance = MagicRules.ClampTargetDistance(aimDistance, s.FireballMaxRange);
                    int id = ServerProjectiles.Spawn(this, _health, ProjectileKind.Fireball, origin, forward, s.ProjectileSpeed, distance,
                        s.ProjectileRadius, s.FireballDamage, s.FireballRadius, "bola_de_fogo");
                    ObserversProjectileFired(id, ProjectileKind.Fireball, origin, forward, s.ProjectileSpeed, distance);
                    break;
                }
                case Spell.Frost:
                    ServerFrost(s, forward);
                    break;
                case Spell.Heal:
                    _health.ServerStartHeal(s.HealAmount, s.HealSeconds, "cura");
                    ObserversHeal(s.HealSeconds);
                    break;
            }
            Debug.Log($"[Magia] lancada magia={spell} jogador={OwnerId} mana={_mana.Value:F0}");
            return true;
        }

        /// <summary>Pergaminho de bola de fogo (consumível, Etapa A): sem mana, dano pela raridade do pergaminho.</summary>
        [Server]
        internal void ServerCastFireballScroll(int damage, float aimDistance)
        {
            MagicSettings s = Settings;
            Vector3 origin = CastOrigin;
            Vector3 forward = Flat(transform.forward);
            float distance = MagicRules.ClampTargetDistance(aimDistance, s.FireballMaxRange);
            int id = ServerProjectiles.Spawn(this, _health, ProjectileKind.Fireball, origin, forward, s.ProjectileSpeed, distance,
                s.ProjectileRadius, damage, s.FireballRadius, "pergaminho_fogo");
            ObserversProjectileFired(id, ProjectileKind.Fireball, origin, forward, s.ProjectileSpeed, distance);
        }

        /// <summary>Efeito visual de cura (poção).</summary>
        [Server]
        internal void ServerHealEffect(float seconds) => ObserversHeal(seconds);

        private void ServerFrost(MagicSettings s, Vector3 forward)
        {
            Vector3 origin = transform.position;
            foreach (ICombatant target in Combatants.Snapshot())
            {
                if (target == null || ReferenceEquals(target, _health) || target.IsDead) continue;
                Vector3 targetPos = target.transform.position;
                if (!CombatRules.IsInSwingArea(origin, forward, targetPos, s.FrostRange, s.FrostAngleDegrees)) continue;

                target.ServerApplySlow(s.FrostSlowSeconds);
                ApplyDamage(target, s.FrostDamage, origin, "rajada_de_gelo");
            }
            ObserversFrost(origin, forward, s.FrostRange, s.FrostAngleDegrees);
        }

        /// <summary>Chamado pelo simulador de projéteis quando um projétil acaba (acerto, parede ou alcance).</summary>
        [Server]
        public void ServerProjectileFinished(int id, ProjectileKind kind, Vector3 point, Vector3 direction, int damage,
            float explosionRadius, ICombatant directHit, string source)
        {
            // O escudo protege se o defensor estiver virado para de onde o projétil veio.
            Vector3 cameFrom = point - direction;
            if (explosionRadius > 0f)
            {
                foreach (ICombatant target in Combatants.Snapshot())
                {
                    if (target == null || ReferenceEquals(target, _health) || target.IsDead) continue;
                    if (MagicRules.IsInExplosion(point, target.transform.position, explosionRadius))
                        ApplyDamage(target, damage, cameFrom, source);
                }
            }
            else if (directHit != null)
            {
                ApplyDamage(directHit, damage, cameFrom, source);
            }
            ObserversProjectileEnded(id, kind, point, explosionRadius);
        }

        private void ApplyDamage(ICombatant target, int damage, Vector3 sourcePos, string source)
        {
            CombatSettings combat = _motor.Combat;
            int final = CombatRules.DamageAfterBlock(damage, target.IsBlocking, target.transform.position,
                target.transform.forward, sourcePos, combat.BlockFrontalAngle, combat.BlockReduction);
            target.ServerTakeDamage(final, _health, source);
        }

        [ObserversRpc(RunLocally = false)]
        private void ObserversProjectileFired(int id, ProjectileKind kind, Vector3 origin, Vector3 dir, float speed, float maxDistance) =>
            MagicEvents.RaiseProjectileFired(id, kind, origin, dir, speed, maxDistance);

        [ObserversRpc(RunLocally = false)]
        private void ObserversProjectileEnded(int id, ProjectileKind kind, Vector3 point, float radius) =>
            MagicEvents.RaiseProjectileEnded(id, kind, point, radius);

        [ObserversRpc(RunLocally = false)]
        private void ObserversFrost(Vector3 origin, Vector3 forward, float range, float angle) =>
            MagicEvents.RaiseFrostCast(origin, forward, range, angle);

        [ObserversRpc(RunLocally = false)]
        private void ObserversHeal(float seconds) => MagicEvents.RaiseHealStarted(_health, seconds);

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
