using System.Collections.Generic;
using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Feedback visual provisório de combate (sem animação): barra de vida acima da cabeça,
    /// arco translúcido no golpe, personagem vermelho ao levar dano, escudo erguido visível
    /// e modelo escondido enquanto morto.
    /// </summary>
    public class PlayerFeedback : MonoBehaviour
    {
        [SerializeField] private PlayerMotor _motor;
        [SerializeField] private PlayerHealth _health;
        [SerializeField] private PlayerMagic _magic;
        [Tooltip("Objeto com o modelo (filho Visual), suavizado pela predição.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private GameObject _shieldIndicator;
        [SerializeField] private Material _swingMaterial;

        [SerializeField] private float _swingFlashSeconds = 0.15f;
        [SerializeField] private float _hurtFlashSeconds = 0.2f;
        [SerializeField] private float _barHeight = 2.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly List<Renderer> _modelRenderers = new();
        private MaterialPropertyBlock _block;
        private GameObject _swingArc;
        private float _swingUntil;
        private float _hurtUntil;
        private float _healUntil;
        private Color? _tint;
        private Animator _animator;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (_visual != null)
            {
                foreach (Renderer r in _visual.GetComponentsInChildren<Renderer>(true))
                    if (_shieldIndicator == null || !r.transform.IsChildOf(_shieldIndicator.transform))
                        _modelRenderers.Add(r);
            }
            BuildSwingArc();
            if (_shieldIndicator != null) _shieldIndicator.SetActive(false);
        }

        private void OnEnable()
        {
            if (_motor != null) _motor.Swung += OnSwung;
            if (_health != null) _health.HealthChanged += OnHealthChanged;
            MagicEvents.HealStarted += OnHealStarted;
        }

        private void OnHealStarted(PlayerHealth target, float seconds)
        {
            if (target == _health) _healUntil = Time.time + seconds;
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Swung -= OnSwung;
            if (_health != null) _health.HealthChanged -= OnHealthChanged;
            MagicEvents.HealStarted -= OnHealStarted;
        }

        private void OnSwung(int comboIndex) => _swingUntil = Time.time + _swingFlashSeconds;

        private void OnHealthChanged(int previous, int current)
        {
            if (current < previous) _hurtUntil = Time.time + _hurtFlashSeconds;
        }

        private void LateUpdate()
        {
            // Fora da partida (extraiu) some. Morto: com animação, fica caído (clipe Death); sem, some.
            bool outOfMatch = _health != null && _health.Run != null && _health.Run.IsOut;
            bool dead = _health != null && _health.IsDead;
            if (_animator == null && _visual != null) _animator = _visual.GetComponent<Animator>();
            bool animated = _animator != null && _animator.runtimeAnimatorController != null && _animator.enabled;
            bool hidden = outOfMatch || (dead && !animated);
            foreach (Renderer r in _modelRenderers)
                if (r != null) r.enabled = !hidden;
            dead = dead || outOfMatch;

            if (_swingArc != null) _swingArc.SetActive(!dead && Time.time < _swingUntil);
            if (_shieldIndicator != null) _shieldIndicator.SetActive(!dead && _motor != null && _motor.IsBlocking);

            // Prioridade: vermelho (dano) > verde (cura) > azul-claro (lentidão do gelo).
            Color? tint = null;
            if (!dead)
            {
                if (Time.time < _hurtUntil) tint = new Color(1f, 0.25f, 0.25f);
                else if (Time.time < _healUntil) tint = new Color(0.4f, 1f, 0.4f);
                else if (_motor != null && _motor.IsSlowed) tint = new Color(0.55f, 0.8f, 1f);
            }
            if (tint != _tint) SetTint(tint);
        }

        private void SetTint(Color? tint)
        {
            _tint = tint;
            foreach (Renderer r in _modelRenderers)
            {
                if (r == null) continue;
                if (tint.HasValue)
                {
                    r.GetPropertyBlock(_block);
                    _block.SetColor(BaseColorId, tint.Value);
                    _block.SetColor(ColorId, tint.Value);
                    r.SetPropertyBlock(_block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        /// <summary>Setor no chão com o alcance e a abertura do golpe (os mesmos números do servidor).</summary>
        private void BuildSwingArc()
        {
            if (_visual == null || _swingMaterial == null) return;
            CombatSettings combat = _motor != null ? _motor.Combat : CombatSettings.Defaults;

            const int segments = 16;
            float radius = combat.SwordRange + CombatRules.TargetRadius;
            float half = combat.SwordArcDegrees * 0.5f;
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Deg2Rad * Mathf.Lerp(-half, half, i / (float)segments);
                vertices[i + 1] = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }

            var mesh = new Mesh { name = "SwingArc", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            _swingArc = new GameObject("SwingArc");
            _swingArc.transform.SetParent(_visual, false);
            _swingArc.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            _swingArc.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = _swingArc.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _swingMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _swingArc.SetActive(false);
        }

        private void OnGUI()
        {
            if (_health == null || !_health.IsSpawned) return;
            if (_health.Run != null && _health.Run.IsOut) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * _barHeight);
            if (screen.z <= 0f) return;

            const float width = 60f, height = 8f;
            float x = screen.x - width * 0.5f;
            float y = Screen.height - screen.y;
            float fill = _health.MaxHealth > 0 ? Mathf.Clamp01(_health.Health / (float)_health.MaxHealth) : 0f;

            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, width + 2f, height + 2f), Texture2D.whiteTexture);
            GUI.color = _health.IsDead ? Color.gray : Color.Lerp(Color.red, Color.green, fill);
            GUI.DrawTexture(new Rect(x, y, width * fill, height), Texture2D.whiteTexture);

            if (_magic != null && !_health.IsDead)
            {
                float mana = _magic.MaxMana > 0f ? Mathf.Clamp01(_magic.Mana / _magic.MaxMana) : 0f;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(x - 1f, y + height + 1f, width + 2f, 6f), Texture2D.whiteTexture);
                GUI.color = new Color(0.25f, 0.45f, 1f);
                GUI.DrawTexture(new Rect(x, y + height + 2f, width * mana, 4f), Texture2D.whiteTexture);
            }
            GUI.color = previous;

            if (_health.IsDead)
                GUI.Label(new Rect(x, y + height + 2f, 120f, 20f), "Morto");
        }
    }
}
