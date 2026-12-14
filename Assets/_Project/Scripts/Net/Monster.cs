using System;
using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Net
{
    /// <summary>
    /// Esqueleto. A IA roda só no servidor (máquina de estados de <see cref="MonsterRules"/>), andando pelo NavMesh
    /// montado depois que o andar é gerado. A posição vai aos clientes pelo NetworkTransform; vida, morte,
    /// preparação de golpe e lentidão vão por SyncVar.
    /// </summary>
    public class Monster : NetworkBehaviour, ICombatant, IProjectileOwner
    {
        [SerializeField] private MonsterKind _kind;
        [SerializeField] private MonsterSettings _settings;
        [SerializeField] private CombatSettings _combat;
        [SerializeField] private MagicSettings _magic;

        /// <summary>Todos os monstros da cena (servidor e clientes).</summary>
        public static readonly List<Monster> All = new();

        private readonly SyncVar<int> _health = new(60);
        private readonly SyncVar<bool> _dead = new(false);
        private readonly SyncVar<bool> _windup = new(false);
        private readonly SyncVar<bool> _slowed = new(false);

        public MonsterKind Kind => _kind;
        public MonsterSettings Settings => _settings != null ? _settings : MonsterSettings.Defaults;
        public MonsterSettings.Stats Stats => Settings.For(_kind);
        public int Health => _health.Value;
        public int MaxHealth => Stats.MaxHealth;
        public bool IsDead => _dead.Value;
        public bool IsWindingUp => _windup.Value;
        public bool IsSlowed => _slowed.Value;
        public int Team => Teams.Monsters;
        public bool IsBlocking => false;
        public bool IsAlive => this != null && !IsDead;
        public string LogName => $"{KindName}_{ObjectId}";
        public string KindName => _kind == MonsterKind.Archer ? "arqueiro" : "guerreiro";
        public string SourceName => _kind == MonsterKind.Archer ? "esqueleto_arqueiro" : "esqueleto_guerreiro";

        /// <summary>(vida anterior, vida nova), nos clientes.</summary>
        public event Action<int, int> HealthChanged;
        public event Action<bool> WindupChanged;
        public event Action Died;
        /// <summary>Um monstro morreu (só no servidor): loot e chave.</summary>
        public static event Action<Monster> ServerDied;

        // ---------- Só servidor ----------
        private NavMeshAgent _agent;
        private MonsterState _state = MonsterState.Idle;
        private Vector3 _home;
        private PlayerHealth _target;
        private float _lastSeen = -999f;
        private float _cooldownUntil;
        private float _windupEnd;
        private float _slowUntil;
        private float _nextThink;
        private float _nextPatrol;
        private float _nextLog;
        private System.Random _random;
        private readonly RaycastHit[] _losHits = new RaycastHit[8];

        private static readonly bool LogMobs =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-logpos") >= 0 ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-botmove") >= 0;

        private void Awake()
        {
            _health.OnChange += (prev, next, asServer) => { if (!asServer) HealthChanged?.Invoke(prev, next); };
            _windup.OnChange += (prev, next, asServer) => { if (!asServer) WindupChanged?.Invoke(next); };
            _dead.OnChange += (prev, next, asServer) =>
            {
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = !next;
                if (!asServer && next) Died?.Invoke();
            };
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

        public override void OnStartServer()
        {
            _health.Value = Stats.MaxHealth;
            _home = transform.position;
            _random = new System.Random(ObjectId * 7919 + 17);
            _nextThink = Time.time + (float)_random.NextDouble() * Settings.ThinkIntervalSeconds; // espalha as decisões
            _nextPatrol = Time.time + 1f + (float)_random.NextDouble() * Settings.PatrolIntervalSeconds;

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.radius = 0.4f;
            _agent.height = 2f;
            _agent.speed = Stats.MoveSpeed;
            _agent.acceleration = 24f;
            _agent.angularSpeed = 540f;
            _agent.stoppingDistance = 0.1f;
            _agent.autoBraking = true;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                _agent.Warp(hit.position);
                _home = hit.position;
            }
            Debug.Log($"[Monstro] surgiu {LogName} pos={_home.x:F1},{_home.z:F1} vida={_health.Value}");
        }

        private void Update()
        {
            if (IsServerStarted) ServerUpdate();
            if (LogMobs && Time.time >= _nextLog && IsSpawned)
            {
                _nextLog = Time.time + 2f;
                Vector3 p = transform.position;
                string floor = DungeonRuntime.Current == null ? "-" : DungeonRuntime.Current.IsWalkable(p) ? "ok" : "FORA";
                string state = IsServerStarted ? $" estado={_state}" : "";
                Debug.Log($"[Mob] {LogName} pos={p.x:F1},{p.z:F1} vida={_health.Value}{state} andar={floor} servidor={IsServerStarted}");
            }
        }

        private void ServerUpdate()
        {
            if (_dead.Value || _agent == null || !_agent.isOnNavMesh) return;
            float now = Time.time;

            bool slowed = now < _slowUntil;
            if (slowed != _slowed.Value) _slowed.Value = slowed;
            _agent.speed = MonsterRules.Speed(Stats, slowed, MagicSettingsOrDefault.FrostSlow);

            // Não fica em cima de jogador: é empurrado para fora (o agente respeita o NavMesh).
            foreach (PlayerHealth p in PlayerHealth.All)
            {
                if (p == null || p.IsOut) continue;
                Vector3 push = BodyRules.Separation(transform.position, p.transform.position, BodyRules.ContactDistance);
                if (push != Vector3.zero) _agent.Move(push);
            }

            if (_state == MonsterState.Windup)
            {
                FaceTarget();
                if (now >= _windupEnd)
                {
                    Strike();
                    _windup.Value = false;
                    _state = MonsterState.Chase;
                }
                return;
            }

            if (now < _nextThink) return;
            _nextThink = now + Settings.ThinkIntervalSeconds;
            Think(now);
        }

        private MagicSettings MagicSettingsOrDefault => _magic != null ? _magic : MagicSettings.Defaults;

        private void Think(float now)
        {
            PickTarget();
            var p = new MonsterPerception
            {
                HasTarget = _target != null,
                DistanceFromHome = Flat(transform.position - _home).magnitude,
                CooldownLeft = Mathf.Max(0f, _cooldownUntil - now),
            };
            if (_target != null && _target.Motor.IsHidden) _target = null;
            if (_target != null)
            {
                p.TargetDistance = Flat(_target.transform.position - transform.position).magnitude;
                p.TargetVisible = p.TargetDistance <= Settings.AggroRadius + 6f && CanSee(_target);
                if (p.TargetVisible && (_state != MonsterState.Idle || p.TargetDistance <= Settings.AggroRadius)) _lastSeen = now;
                p.SecondsSinceSeen = now - _lastSeen;
            }

            MonsterState before = _state;
            MonsterDecision d = MonsterRules.Decide(_kind, _state, p, Stats, Settings);
            _state = d.State;
            if (before != _state && LogMobs)
                Debug.Log($"[Monstro] {LogName} {before}->{_state} alvo={(_target != null ? _target.LogName : "-")} dist={p.TargetDistance:F1}");

            if (d.StartAttack)
            {
                _agent.ResetPath();
                _windup.Value = true;
                _windupEnd = now + Stats.WindupSeconds;
                _cooldownUntil = now + Stats.AttackIntervalSeconds;
                return;
            }

            // Indo atrás do jogador, para encostado nele (não tenta entrar no mesmo lugar).
            _agent.stoppingDistance = d.Move == MonsterMove.TowardTarget ? BodyRules.ContactDistance + 0.1f : 0.1f;
            switch (d.Move)
            {
                case MonsterMove.TowardTarget:
                    SetDestination(_target.transform.position);
                    break;
                case MonsterMove.AwayFromTarget:
                {
                    Vector3 away = Flat(transform.position - _target.transform.position).normalized;
                    SetDestination(transform.position + away * 4f);
                    break;
                }
                case MonsterMove.Home:
                    SetDestination(_home);
                    break;
                default:
                    if (_state == MonsterState.Idle) Patrol(now);
                    else _agent.ResetPath();
                    break;
            }
        }

        /// <summary>Jogador vivo mais próximo.</summary>
        private void PickTarget()
        {
            var alive = new List<PlayerHealth>();
            var points = new List<Vector3>();
            foreach (PlayerHealth p in PlayerHealth.All)
            {
                if (p == null || p.IsOut || p.Motor.IsHidden) continue; // Passos de Sombra: some da vista
                alive.Add(p);
                points.Add(p.transform.position);
            }
            int i = MonsterRules.Nearest(transform.position, points);
            _target = i >= 0 ? alive[i] : null;
        }

        /// <summary>Linha de visão na altura do peito: o primeiro obstáculo sólido no caminho precisa ser o alvo.</summary>
        private bool CanSee(PlayerHealth target)
        {
            Vector3 from = transform.position + Vector3.up * 1.2f;
            Vector3 to = target.transform.position + Vector3.up * 1.2f;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;
            int count = Physics.RaycastNonAlloc(from, dir / dist, _losHits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (_losHits[i].collider.GetComponentInParent<ICombatant>() == null) return false; // parede ou obstáculo
            return true;
        }

        private void Patrol(float now)
        {
            if (now < _nextPatrol) return;
            _nextPatrol = now + Settings.PatrolIntervalSeconds;
            double angle = _random.NextDouble() * Math.PI * 2.0;
            float r = (float)_random.NextDouble() * Settings.PatrolRadius;
            SetDestination(_home + new Vector3(Mathf.Cos((float)angle) * r, 0f, Mathf.Sin((float)angle) * r));
        }

        private void SetDestination(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }

        private void FaceTarget()
        {
            if (_target == null) return;
            Vector3 to = Flat(_target.transform.position - transform.position);
            if (to.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * Time.deltaTime);
        }

        /// <summary>Fim da preparação: golpe (guerreiro) ou flecha (arqueiro) na direção em que está virado.</summary>
        private void Strike()
        {
            MonsterSettings.Stats s = Stats;
            Vector3 origin = transform.position;
            Vector3 forward = Flat(transform.forward).normalized;

            if (_kind == MonsterKind.Archer)
            {
                Vector3 start = origin + Vector3.up * 1.2f + forward * 0.5f;
                if (_target != null)
                {
                    Vector3 to = Flat(_target.transform.position - origin);
                    if (to.sqrMagnitude > 1e-4f) forward = to.normalized;
                }
                int id = ServerProjectiles.Spawn(this, this, ProjectileKind.Arrow, start, forward, s.ProjectileSpeed, s.AttackRange,
                    0.2f, s.Damage, 0f, SourceName);
                ObserversProjectileFired(id, ProjectileKind.Arrow, start, forward, s.ProjectileSpeed, s.AttackRange);
                return;
            }

            // Guerreiro: acerta quem estiver na área do golpe neste instante (dá para esquivar durante a preparação).
            foreach (ICombatant target in Combatants.Snapshot())
            {
                if (target == null || ReferenceEquals(target, this) || target.IsDead) continue;
                if (!Teams.CanHurt(Team, target.Team)) continue;
                if (!CombatRules.IsInSwingArea(origin, forward, target.transform.position, s.AttackRange + 0.3f, s.AttackArcDegrees))
                    continue;
                ApplyDamage(target, s.Damage, origin);
            }
        }

        private void ApplyDamage(ICombatant target, int damage, Vector3 sourcePos)
        {
            CombatSettings c = _combat != null ? _combat : CombatSettings.Defaults;
            int final = CombatRules.DamageAfterBlock(damage, target.IsBlocking, target.transform.position,
                target.transform.forward, sourcePos, c.BlockFrontalAngle, c.BlockReduction);
            target.ServerTakeDamage(final, this, SourceName);
        }

        public void ServerProjectileFinished(int id, ProjectileKind kind, Vector3 point, Vector3 direction, int damage,
            float explosionRadius, ICombatant directHit, string source)
        {
            if (directHit != null && !directHit.IsDead) ApplyDamage(directHit, damage, point - direction);
            ObserversProjectileEnded(id, kind, point, 0f);
        }

        /// <summary>Dano já calculado. Quem bate vira o alvo (percebe o jogador mesmo sem vê-lo).</summary>
        [Server]
        public void ServerTakeDamage(int damage, ICombatant attacker, string source)
        {
            if (_dead.Value || damage <= 0) return;
            _health.Value = CombatRules.ApplyDamage(_health.Value, damage);
            Debug.Log($"[Combate] dano atacante={Combatants.Name(attacker)} vitima={LogName} arma={source} dano={damage} vida={_health.Value}");
            TelemetryLog.Write("monster_damage", "monstro", LogName, "tipo", KindName, "atacante", Combatants.Name(attacker),
                "arma", source, "familia", TelemetryJson.WeaponFamily(source), "dano", damage, "vida", _health.Value);

            if (attacker is PlayerHealth player && !player.IsOut)
            {
                _target = player;
                _lastSeen = Time.time;
                if (_state == MonsterState.Idle || _state == MonsterState.Return) _state = MonsterState.Chase;
            }

            if (_health.Value > 0) return;
            _dead.Value = true;
            _windup.Value = false;
            _state = MonsterState.Dead;
            if (_agent != null) _agent.enabled = false;
            Debug.Log($"[Combate] morte atacante={Combatants.Name(attacker)} vitima={LogName} arma={source}");
            TelemetryLog.Write("monster_kill", "monstro", LogName, "tipo", KindName, "assassino", Combatants.Name(attacker),
                "assassino_tipo", TelemetryLog.Kind(attacker), "arma", source, "familia", TelemetryJson.WeaponFamily(source));
            ServerDied?.Invoke(this);
            StartCoroutine(DespawnLater());
        }

        [Server]
        public void ServerApplySlow(float seconds) => _slowUntil = Mathf.Max(_slowUntil, Time.time + seconds);

        private IEnumerator DespawnLater()
        {
            yield return new WaitForSeconds(Settings.CorpseSeconds);
            if (IsServerStarted && NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        [ObserversRpc(RunLocally = false)]
        private void ObserversProjectileFired(int id, ProjectileKind kind, Vector3 origin, Vector3 dir, float speed, float maxDistance) =>
            MagicEvents.RaiseProjectileFired(id, kind, origin, dir, speed, maxDistance);

        [ObserversRpc(RunLocally = false)]
        private void ObserversProjectileEnded(int id, ProjectileKind kind, Vector3 point, float radius) =>
            MagicEvents.RaiseProjectileEnded(id, kind, point, radius);

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
