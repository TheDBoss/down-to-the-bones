using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Anima o modelo KayKit (Rig_Medium) a partir do que já chega pela rede: posição (velocidade), golpe,
    /// magia, esquiva, dano e morte. Nenhum dado extra é enviado. Serve para jogador e esqueleto.
    /// Parâmetros do AnimatorController (gerado no editor): Speed, Dead, Attack, Cast, Hit, Dodge.
    /// </summary>
    public class CharacterAnimation : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private PlayerMotor _motor;
        [SerializeField] private PlayerHealth _health;
        [SerializeField] private Monster _monster;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int DeadId = Animator.StringToHash("Dead");
        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int CastId = Animator.StringToHash("Cast");
        private static readonly int HitId = Animator.StringToHash("Hit");
        private static readonly int DodgeId = Animator.StringToHash("Dodge");

        private Vector3 _lastPosition;
        private float _speed;
        private bool _wasDodging;
        private bool _serverOnly;

        public Animator Animator => _animator;

        private void Start()
        {
            _lastPosition = transform.position;
            // Servidor dedicado não desenha nada: animação desligada.
            _serverOnly = (_motor != null && _motor.IsServerOnlyStarted) || (_monster != null && _monster.IsServerOnlyStarted);
            if (_serverOnly && _animator != null) _animator.enabled = false;
        }

        private void OnEnable()
        {
            if (_motor != null) _motor.Swung += OnSwung;
            if (_health != null) _health.HealthChanged += OnHealthChanged;
            if (_monster != null)
            {
                _monster.HealthChanged += OnHealthChanged;
                _monster.WindupChanged += OnWindup;
            }
            MagicEvents.ProjectileFired += OnProjectile;
            MagicEvents.FrostCast += OnFrost;
            MagicEvents.HealStarted += OnHeal;
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Swung -= OnSwung;
            if (_health != null) _health.HealthChanged -= OnHealthChanged;
            if (_monster != null)
            {
                _monster.HealthChanged -= OnHealthChanged;
                _monster.WindupChanged -= OnWindup;
            }
            MagicEvents.ProjectileFired -= OnProjectile;
            MagicEvents.FrostCast -= OnFrost;
            MagicEvents.HealStarted -= OnHeal;
        }

        private void Trigger(int id)
        {
            if (_animator != null && _animator.isActiveAndEnabled && !IsDead) _animator.SetTrigger(id);
        }

        private bool IsDead => (_health != null && _health.IsDead) || (_monster != null && _monster.IsDead);

        private void OnSwung(int combo) => Trigger(AttackId);

        private void OnWindup(bool on)
        {
            if (!on) return;
            // Guerreiro: golpe. Arqueiro: arremesso (o tiro sai no fim da preparação).
            Trigger(_monster != null && _monster.Kind == Game.Shared.MonsterKind.Archer ? CastId : AttackId);
        }

        private void OnHealthChanged(int previous, int current)
        {
            if (current < previous && current > 0) Trigger(HitId);
        }

        private bool Near(Vector3 origin) => (origin - transform.position).sqrMagnitude < 2.5f * 2.5f;

        private void OnProjectile(int id, ProjectileKind kind, Vector3 origin, Vector3 dir, float speed, float max)
        {
            if (_motor != null && kind != ProjectileKind.Arrow && Near(origin)) Trigger(CastId);
        }

        private void OnFrost(Vector3 origin, Vector3 forward, float range, float angle)
        {
            if (_motor != null && Near(origin)) Trigger(CastId);
        }

        private void OnHeal(PlayerHealth target, float seconds)
        {
            if (_health != null && target == _health) Trigger(CastId);
        }

        private void LateUpdate()
        {
            if (_animator == null || _serverOnly) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            delta.y = 0f;
            // Teleporte (renascimento) não vira corrida.
            float instant = delta.magnitude > 3f ? 0f : delta.magnitude / dt;
            _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-12f * dt));
            _animator.SetFloat(SpeedId, _speed);
            _animator.SetBool(DeadId, IsDead);

            bool dodging = _motor != null && _motor.IsDodging;
            if (dodging && !_wasDodging) Trigger(DodgeId);
            _wasDodging = dodging;
        }
    }
}
