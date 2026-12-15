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
    public enum BossKind : byte
    {
        /// <summary>A gorda: anda pulando, esmaga na queda, morde com a boca grande e dá botes com as cabeças.</summary>
        Brute = 0,
        /// <summary>A mágica e psiônica: enraizada, lança magia, canta uma onda psíquica, bica quem chega perto e cura a Bruta.</summary>
        Seer = 1,
    }

    /// <summary>Combatente com corpo grande: golpes e projéteis contam a partir da borda, não do centro.</summary>
    public interface IBodyRadius
    {
        float BodyRadius { get; }
    }

    /// <summary>
    /// Chefe duplo As Falsas Hidras (provisório: números a passar pelo game-designer). A IA roda só no servidor;
    /// posição pelo NetworkTransform, vida por SyncVar, animações e avisos de área por ObserversRpc.
    /// A Bruta não anda: se move só pulando. A Vidente fica plantada no lugar.
    /// </summary>
    public class Boss : NetworkBehaviour, ICombatant, IProjectileOwner, IBodyRadius
    {
        [SerializeField] private BossKind _kind;
        [SerializeField] private CombatSettings _combat;

        public static readonly List<Boss> All = new();

        private readonly SyncVar<int> _health = new(1);
        private readonly SyncVar<int> _maxHealth = new(1);
        private readonly SyncVar<bool> _dead = new(false);

        public BossKind Kind => _kind;
        public int Health => _health.Value;
        public int MaxHealth => _maxHealth.Value;
        public bool IsDead => _dead.Value;
        public int Team => Teams.Monsters;
        public bool IsBlocking => false;
        public bool IsAlive => this != null && !IsDead;
        public float BodyRadius => _kind == BossKind.Brute ? 1.3f : 1.0f;
        public string DisplayName => _kind == BossKind.Brute ? "Falsa Hidra, a Bruta" : "Falsa Hidra, a Vidente";
        public string LogName => $"{(_kind == BossKind.Brute ? "hidra_bruta" : "hidra_vidente")}_{ObjectId}";

        /// <summary>Clientes: tocar um clipe (nome do gatilho no Animator).</summary>
        public event Action<string> AnimationRequested;
        /// <summary>Clientes: área de perigo no chão (centro, raio, segundos até o golpe).</summary>
        public event Action<Vector3, float, float> TelegraphRequested;
        public event Action<int, int> HealthChanged;
        /// <summary>Um chefe morreu (só no servidor): loot.</summary>
        public static event Action<Boss> ServerDied;

        // ---------- Números (provisórios) ----------
        private const int BruteHealth = 700, SeerHealth = 500;
        private const float EmergeSeconds = 1.7f;

        // ---------- Só servidor ----------
        private System.Random _rng;
        private float _busyUntil;
        private float _invulnerableUntil;
        private float _nextJump, _nextChant, _nextHeal, _nextCast;
        private PlayerHealth _target;
        private int _strikeIndex;
        private Coroutine _action;

        private static readonly string[] BruteStrikes = { "Strike_neck_L2", "Strike_neck_R2", "Strike_neck_L3", "Strike_neck_R3" };
        private static readonly string[] SeerPecks = { "Peck_neck_L1", "Peck_neck_L2", "Peck_neck_R1", "Peck_neck_R2", "Peck_neck_R3" };

        private void Awake()
        {
            _health.OnChange += (prev, next, asServer) => { if (!asServer || !IsClientStarted) HealthChanged?.Invoke(prev, next); };
            _dead.OnChange += (_, next, _) =>
            {
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = !next;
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
            int hp = _kind == BossKind.Brute ? BruteHealth : SeerHealth;
            _maxHealth.Value = hp;
            _health.Value = hp;
            _rng = new System.Random(ObjectId * 31 + 7);
            float now = Time.time;
            _invulnerableUntil = now + EmergeSeconds;
            _busyUntil = now + EmergeSeconds + 0.3f;
            _nextJump = now + EmergeSeconds + 1f;
            _nextChant = now + 8f;
            _nextHeal = now + 14f;
            _nextCast = now + EmergeSeconds + 0.8f;
            Debug.Log($"[Chefe] surgiu {LogName} vida={hp}");
        }

        private void Update()
        {
            if (!IsServerStarted || _dead.Value) return;
            float now = Time.time;
            PickTarget();
            if (_target == null || now < _busyUntil) return;
            FaceTarget(_kind == BossKind.Brute ? 360f : 120f);
            if (_kind == BossKind.Brute) ThinkBrute(now);
            else ThinkSeer(now);
        }

        // ---------- Bruta ----------

        private void ThinkBrute(float now)
        {
            float dist = Distance(_target.transform.position);
            if (dist <= 3.4f)
            {
                // Perto: mordida grande ou bote de uma das cabeças pequenas.
                if (_rng.NextDouble() < 0.45)
                    Run(Melee("Bite", 0.42f, 1.07f, 3.6f, 80f, 30));
                else
                {
                    string strike = BruteStrikes[_strikeIndex++ % BruteStrikes.Length];
                    Run(Melee(strike, 0.35f, 0.8f, 3.9f, 130f, 12));
                }
                return;
            }
            if (now >= _nextJump)
            {
                _nextJump = now + 2.6f;
                Run(JumpSlam(_target.transform.position));
            }
        }

        /// <summary>Pula até perto do alvo (no máximo 8 m), esmaga na queda: 3 m de raio. Aviso no chão antes.</summary>
        private IEnumerator JumpSlam(Vector3 aim)
        {
            Vector3 start = Flat(transform.position);
            Vector3 to = Flat(aim) - start;
            float reach = Mathf.Min(to.magnitude, 8f);
            Vector3 land = start + (to.sqrMagnitude > 0.01f ? to.normalized * reach : Vector3.zero);
            if (NavMesh.Raycast(start, land, out NavMeshHit wall, NavMesh.AllAreas)) land = Flat(wall.position) - to.normalized * 0.5f;
            if (NavMesh.SamplePosition(land, out NavMeshHit onFloor, 2f, NavMesh.AllAreas)) land = Flat(onFloor.position);

            const float takeoff = 0.4f, impact = 1.0f, total = 1.55f;
            ObserversAnimate("Jump_Slam");
            ObserversTelegraph(land, 3f, impact);
            yield return new WaitForSeconds(takeoff);
            float air = impact - takeoff;
            for (float t = 0f; t < air; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, land, Mathf.SmoothStep(0f, 1f, t / air));
                yield return null;
            }
            transform.position = land;
            HitArea(land, 3f, 35, "salto_da_hidra");
            yield return new WaitForSeconds(total - impact);
        }

        // ---------- Vidente ----------

        private void ThinkSeer(float now)
        {
            float dist = Distance(_target.transform.position);
            if (dist <= 3.8f)
            {
                Run(Melee(SeerPecks[_strikeIndex++ % SeerPecks.Length], 0.33f, 0.75f, 4.2f, 150f, 15));
                return;
            }
            Boss brute = Partner();
            if (now >= _nextHeal && brute != null && brute.Health < brute.MaxHealth * 0.6f)
            {
                _nextHeal = now + 16f;
                Run(Channel(brute));
                return;
            }
            if (now >= _nextChant && dist <= 9f)
            {
                _nextChant = now + 10f;
                Run(Chant());
                return;
            }
            if (now >= _nextCast)
            {
                _nextCast = now + 2.4f;
                Run(Cast());
            }
        }

        /// <summary>Lança três raios em leque na direção do alvo.</summary>
        private IEnumerator Cast()
        {
            ObserversAnimate("Cast");
            yield return new WaitForSeconds(0.57f);
            if (_target != null)
            {
                Vector3 dir = Flat(_target.transform.position - transform.position).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Flat(transform.forward).normalized;
                foreach (float a in new[] { -14f, 0f, 14f })
                {
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * dir;
                    Vector3 start = transform.position + Vector3.up * 1.4f + d * 1.2f;
                    int id = ServerProjectiles.Spawn(this, this, ProjectileKind.Staff, start, d, 10f, 18f, 0.35f, 14, 0f, "raio_da_vidente");
                    ObserversProjectileFired(id, ProjectileKind.Staff, start, d, 10f, 18f);
                }
            }
            yield return new WaitForSeconds(0.7f);
        }

        /// <summary>Canto psíquico: 1,8 s de aviso, depois fere todos a até 8 m dela.</summary>
        private IEnumerator Chant()
        {
            const float warn = 1.8f;
            ObserversAnimate("Chant");
            ObserversTelegraph(Flat(transform.position), 8f, warn);
            yield return new WaitForSeconds(warn);
            HitArea(Flat(transform.position), 8f, 22, "grito_psiquico");
            ObserversAnimate("Idle");
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>Canaliza 3 s curando a Bruta (60 de vida no total).</summary>
        private IEnumerator Channel(Boss brute)
        {
            ObserversAnimate("Channel");
            for (int i = 0; i < 6 && brute != null && !brute.IsDead && !_dead.Value; i++)
            {
                yield return new WaitForSeconds(0.5f);
                if (brute != null && !brute.IsDead) brute.ServerHeal(10);
            }
            ObserversAnimate("Idle");
            yield return new WaitForSeconds(0.3f);
        }

        // ---------- Comum ----------

        private IEnumerator Melee(string clip, float hitAt, float total, float range, float arc, int damage)
        {
            ObserversAnimate(clip);
            yield return new WaitForSeconds(hitAt);
            Vector3 origin = transform.position;
            Vector3 forward = Flat(transform.forward).normalized;
            foreach (ICombatant t in Combatants.Snapshot())
            {
                if (t == null || t.IsDead || !Teams.CanHurt(Team, t.Team)) continue;
                if (!CombatRules.IsInSwingArea(origin, forward, t.transform.position, range, arc)) continue;
                ApplyDamage(t, damage, origin, clip);
            }
            yield return new WaitForSeconds(Mathf.Max(0f, total - hitAt));
        }

        private void HitArea(Vector3 center, float radius, int damage, string source)
        {
            foreach (ICombatant t in Combatants.Snapshot())
            {
                if (t == null || t.IsDead || !Teams.CanHurt(Team, t.Team)) continue;
                if (Flat(t.transform.position - center).magnitude > radius + CombatRules.TargetRadius) continue;
                ApplyDamage(t, damage, center, source);
            }
        }

        private void ApplyDamage(ICombatant target, int damage, Vector3 sourcePos, string source)
        {
            CombatSettings c = _combat != null ? _combat : CombatSettings.Defaults;
            int final = CombatRules.DamageAfterBlock(damage, target.IsBlocking, target.transform.position,
                target.transform.forward, sourcePos, c.BlockFrontalAngle, c.BlockReduction);
            target.ServerTakeDamage(final, this, source);
        }

        /// <summary>Roda uma ação (ocupa o chefe até ela acabar).</summary>
        private void Run(IEnumerator action)
        {
            _busyUntil = float.MaxValue;
            _action = StartCoroutine(Wrap(action));
        }

        private IEnumerator Wrap(IEnumerator action)
        {
            yield return action;
            _busyUntil = Time.time + (_kind == BossKind.Brute ? 0.35f : 0.5f);
            _action = null;
        }

        private void PickTarget()
        {
            PlayerHealth best = null;
            float bestD = float.MaxValue;
            foreach (PlayerHealth p in PlayerHealth.All)
            {
                if (p == null || p.IsOut || p.Motor.IsHidden) continue;
                float d = Distance(p.transform.position);
                if (d < bestD)
                {
                    bestD = d;
                    best = p;
                }
            }
            _target = best;
        }

        private Boss Partner()
        {
            foreach (Boss b in All)
                if (b != null && b != this && !b.IsDead && b.Kind != _kind) return b;
            return null;
        }

        private void FaceTarget(float degreesPerSecond)
        {
            Vector3 to = Flat(_target.transform.position - transform.position);
            if (to.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degreesPerSecond * Time.deltaTime);
        }

        private float Distance(Vector3 p) => Flat(p - transform.position).magnitude - BodyRadius;

        [Server]
        public void ServerHeal(int amount)
        {
            if (_dead.Value) return;
            _health.Value = Mathf.Min(_maxHealth.Value, _health.Value + amount);
        }

        [Server]
        public void ServerTakeDamage(int damage, ICombatant attacker, string source)
        {
            if (_dead.Value || damage <= 0 || Time.time < _invulnerableUntil) return;
            _health.Value = CombatRules.ApplyDamage(_health.Value, damage);
            Debug.Log($"[Combate] dano atacante={Combatants.Name(attacker)} vitima={LogName} arma={source} dano={damage} vida={_health.Value}");
            TelemetryLog.Write("boss_damage", "chefe", LogName, "atacante", Combatants.Name(attacker), "arma", source, "dano", damage, "vida", _health.Value);
            if (_health.Value > 0) return;
            _dead.Value = true;
            if (_action != null) StopCoroutine(_action);
            _busyUntil = float.MaxValue;
            ObserversAnimate("Death");
            Debug.Log($"[Combate] morte atacante={Combatants.Name(attacker)} vitima={LogName} arma={source}");
            TelemetryLog.Write("boss_kill", "chefe", LogName, "assassino", Combatants.Name(attacker), "arma", source);
            ServerDied?.Invoke(this);
            StartCoroutine(DespawnLater());
        }

        [Server]
        public void ServerApplySlow(float seconds) { } // chefes não ficam lentos

        public void ServerProjectileFinished(int id, ProjectileKind kind, Vector3 point, Vector3 direction, int damage,
            float explosionRadius, ICombatant directHit, string source)
        {
            if (directHit != null && !directHit.IsDead) ApplyDamage(directHit, damage, point - direction, source);
            ObserversProjectileEnded(id, kind, point, 0f);
        }

        private IEnumerator DespawnLater()
        {
            yield return new WaitForSeconds(8f);
            if (IsServerStarted && NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        /// <summary>Faz nascer as duas Falsas Hidras em volta do altar (só no servidor).</summary>
        public static void ServerSummon(Boss brutePrefab, Boss seerPrefab, Vector3 altar, Vector3 summoner)
        {
            Vector3 away = Flat(altar - summoner);
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Spawn(brutePrefab, altar + away * 3.5f + side * 2.5f, summoner);
            Spawn(seerPrefab, altar + away * 4f - side * 3f, summoner);
        }

        private static void Spawn(Boss prefab, Vector3 pos, Vector3 lookAt)
        {
            if (prefab == null)
            {
                Debug.LogError("[Chefe] Sem prefab do chefe.");
                return;
            }
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            Vector3 to = Flat(lookAt - pos);
            Boss b = Instantiate(prefab, Flat(pos), to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : Quaternion.identity);
            FishNet.InstanceFinder.ServerManager.Spawn(b.gameObject);
        }

        // ---------- Rede ----------

        [ObserversRpc(RunLocally = false)]
        private void ObserversAnimate(string clip) => AnimationRequested?.Invoke(clip);

        [ObserversRpc(RunLocally = false)]
        private void ObserversTelegraph(Vector3 center, float radius, float seconds) => TelegraphRequested?.Invoke(center, radius, seconds);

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
