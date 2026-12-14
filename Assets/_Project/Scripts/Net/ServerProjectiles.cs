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
    internal class ServerProjectiles : MonoBehaviour
    {
        private struct Projectile
        {
            public int Id;
            public ProjectileKind Kind;
            public PlayerMagic Caster;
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
        public static int Spawn(PlayerMagic caster, ProjectileKind kind, Vector3 origin, Vector3 direction, float speed,
            float maxDistance, float radius, int damage, float explosionRadius, string source)
        {
            EnsureInstance();
            int id = ++_nextId;
            _instance._active.Add(new Projectile
            {
                Id = id, Kind = kind, Caster = caster, Position = origin, Direction = direction.normalized,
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
                if (p.Caster == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                float step = Mathf.Min(p.Speed * delta, p.Remaining);
                Vector3 next = p.Position + p.Direction * step;

                // Jogadores: teste no chão contra a cápsula (o atirador nunca é atingido pelo próprio projétil).
                PlayerHealth hitPlayer = null;
                foreach (PlayerHealth target in PlayerHealth.All)
                {
                    if (target == null || target.IsDead || target == p.Caster.Health) continue;
                    if (MagicRules.SegmentHitsTarget(p.Position, next, target.transform.position, p.Radius))
                    {
                        hitPlayer = target;
                        break;
                    }
                }

                // Paredes: qualquer colisor que não seja de jogador.
                bool hitWall = false;
                float wallDistance = float.MaxValue;
                int count = Physics.SphereCastNonAlloc(p.Position, p.Radius, p.Direction, _hits, step, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                {
                    if (_hits[h].collider.GetComponentInParent<PlayerHealth>() != null) continue;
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

        private static void Finish(Projectile p, Vector3 point, PlayerHealth directHit)
        {
            p.Caster.ServerProjectileFinished(p.Id, p.Kind, point, p.Direction, p.Damage, p.ExplosionRadius, directHit, p.Source);
        }
    }
}
