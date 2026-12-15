using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Timing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Projéteis simulados só no servidor, por tick, sem NetworkObject.
    /// Os clientes recebem um RPC no disparo e outro no fim, e desenham só o visual.
    /// </summary>
    /// <summary>Quem disparou um projétil e trata o resultado (dano, explosão, RPC do visual).</summary>
    public interface IProjectileOwner
    {
        bool IsAlive { get; }
        void ServerProjectileFinished(int id, ProjectileKind kind, Vector3 point, Vector3 direction, int damage,
            float explosionRadius, ICombatant directHit, string source);
    }

    internal class ServerProjectiles : MonoBehaviour
    {
        private struct Projectile
        {
            public int Id;
            public ProjectileKind Kind;
            public IProjectileOwner Owner;
            public ICombatant Shooter;
            public Vector3 Position;
            public Vector3 Direction;
            public float Speed;
            public float Remaining;
            public float Radius;
            public int Damage;
            public float ExplosionRadius;
            public string Source;
        }

        private static ServerProjectiles _instance;
        private static int _nextId;

        private readonly List<Projectile> _active = new();
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private TimeManager _timeManager;

        /// <summary>Dispara um projétil. Raio de explosão 0 = acerta um alvo só.</summary>
        public static int Spawn(IProjectileOwner owner, ICombatant shooter, ProjectileKind kind, Vector3 origin, Vector3 direction, float speed,
            float maxDistance, float radius, int damage, float explosionRadius, string source)
        {
            EnsureInstance();
            int id = ++_nextId;
            _instance._active.Add(new Projectile
            {
                Id = id, Kind = kind, Owner = owner, Shooter = shooter, Position = origin, Direction = direction.normalized,
                Speed = speed, Remaining = maxDistance, Radius = radius, Damage = damage,
                ExplosionRadius = explosionRadius, Source = source,
            });
            return id;
        }

        private static void EnsureInstance()
        {
            if (_instance != null) return;
            _instance = new GameObject("[ServerProjectiles]").AddComponent<ServerProjectiles>();
        }

        private void OnEnable()
        {
            _timeManager = InstanceFinder.TimeManager;
            if (_timeManager != null) _timeManager.OnTick += OnTick;
        }

        private void OnDisable()
        {
            if (_timeManager != null) _timeManager.OnTick -= OnTick;
            if (_instance == this) _instance = null;
        }

        private void OnTick()
        {
            float delta = (float)_timeManager.TickDelta;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Projectile p = _active[i];
                if (p.Owner == null || !p.Owner.IsAlive)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                float step = Mathf.Min(p.Speed * delta, p.Remaining);
                Vector3 next = p.Position + p.Direction * step;

                // Combatentes: teste no chão contra a cápsula. O atirador nunca é atingido pelo próprio projétil,
                // e flecha de monstro não fere monstro.
                ICombatant hitPlayer = null;
                foreach (ICombatant target in Combatants.All)
                {
                    if (target == null || target.IsDead || ReferenceEquals(target, p.Shooter)) continue;
                    if (p.Shooter != null && !Teams.CanHurt(p.Shooter.Team, target.Team)) continue;
                    if (MagicRules.SegmentHitsTarget(p.Position, next, target.transform.position, p.Radius + Combatants.RadiusOf(target) - CombatRules.TargetRadius))
                    {
                        hitPlayer = target;
                        break;
                    }
                }

                // Paredes: qualquer colisor que não seja de combatente.
                bool hitWall = false;
                float wallDistance = float.MaxValue;
                int count = Physics.SphereCastNonAlloc(p.Position, p.Radius, p.Direction, _hits, step, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                {
                    if (_hits[h].collider.GetComponentInParent<ICombatant>() != null) continue;
                    if (_hits[h].distance < wallDistance)
                    {
                        wallDistance = _hits[h].distance;
                        hitWall = true;
                    }
                }

                if (hitPlayer != null)
                {
                    Finish(p, hitPlayer.transform.position + Vector3.up * (p.Position.y - hitPlayer.transform.position.y), hitPlayer);
                    _active.RemoveAt(i);
                }
                else if (hitWall)
                {
                    Finish(p, p.Position + p.Direction * wallDistance, null);
                    _active.RemoveAt(i);
                }
                else
                {
                    p.Position = next;
                    p.Remaining -= step;
                    if (p.Remaining <= 1e-4f)
                    {
                        Finish(p, p.Position, null);
                        _active.RemoveAt(i);
                    }
                    else
                    {
                        _active[i] = p;
                    }
                }
            }
        }

        private static void Finish(Projectile p, Vector3 point, ICombatant directHit)
        {
            p.Owner.ServerProjectileFinished(p.Id, p.Kind, point, p.Direction, p.Damage, p.ExplosionRadius, directHit, p.Source);
        }
    }
}
