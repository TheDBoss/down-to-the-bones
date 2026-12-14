using System.Collections.Generic;
using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Visual provisório dos esqueletos (sem animação): barrinha de vida acima da cabeça, vermelho ao levar dano,
    /// azul-claro quando lento, aviso vermelho no chão durante a preparação do golpe e corpo caído ao morrer.
    /// Nada de luz própria: eles aparecem saindo do escuro.
    /// </summary>
    public class MonsterFeedback : MonoBehaviour
    {
        [SerializeField] private Monster _monster;
        [SerializeField] private Transform _visual;
        [SerializeField] private Material _telegraphMaterial;
        [SerializeField] private float _barHeight = 2.3f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly List<Renderer> _renderers = new();
        private MaterialPropertyBlock _block;
        private GameObject _telegraph;
        private float _hurtUntil;
        private Color? _tint;
        private bool _fallen;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (_visual != null) _renderers.AddRange(_visual.GetComponentsInChildren<Renderer>(true));
            BuildTelegraph();
        }

        private void OnEnable()
        {
            if (_monster == null) return;
            _monster.HealthChanged += OnHealthChanged;
            _monster.WindupChanged += OnWindup;
        }

        private void OnDisable()
        {
            if (_monster == null) return;
            _monster.HealthChanged -= OnHealthChanged;
            _monster.WindupChanged -= OnWindup;
        }

        private void OnHealthChanged(int previous, int current)
        {
            if (current < previous) _hurtUntil = Time.time + 0.2f;
        }

        private void OnWindup(bool on)
        {
            if (_telegraph != null) _telegraph.SetActive(on && !_monster.IsDead);
        }

        /// <summary>
        /// Guerreiro: setor do tamanho do golpe à frente. Arqueiro: faixa estreita na direção do tiro.
        /// Usa material sem luz, então aparece mesmo no escuro.
        /// </summary>
        private void BuildTelegraph()
        {
            if (_monster == null || _telegraphMaterial == null) return;
            MonsterSettings.Stats s = _monster.Stats;
            bool archer = _monster.Kind == MonsterKind.Archer;
            _telegraph = new GameObject("Aviso de golpe");
            _telegraph.transform.SetParent(transform, false);
            _telegraph.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            _telegraph.AddComponent<MeshFilter>().sharedMesh = archer
                ? MeshUtil.Sector(Mathf.Min(s.AttackRange, 10f), 6f, 4)
                : MeshUtil.Sector(s.AttackRange + 0.3f, s.AttackArcDegrees, 24);
            _telegraph.AddComponent<MeshRenderer>().sharedMaterial = _telegraphMaterial;
            _telegraph.SetActive(false);
        }

        /// <summary>Com animação, a morte é o clipe Death; sem ela, o corpo tomba.</summary>
        private bool Animated
        {
            get
            {
                if (_animatorChecked) return _animated;
                _animatorChecked = true;
                Animator a = _visual != null ? _visual.GetComponent<Animator>() : null;
                _animated = a != null && a.runtimeAnimatorController != null && a.enabled;
                return _animated;
            }
        }

        private bool _animatorChecked;
        private bool _animated;

        private void LateUpdate()
        {
            if (_monster == null) return;
            bool dead = _monster.IsDead;

            if (dead && !_fallen && _visual != null && !Animated)
            {
                // Sem animação: o corpo tomba para trás.
                _fallen = true;
                _visual.localRotation = Quaternion.Euler(-80f, 0f, 0f);
                _visual.localPosition = new Vector3(0f, 0.3f, 0f);
                if (_telegraph != null) _telegraph.SetActive(false);
            }
            if (_telegraph != null && _telegraph.activeSelf != (_monster.IsWindingUp && !dead))
                _telegraph.SetActive(_monster.IsWindingUp && !dead);

            Color? tint = null;
            if (!dead)
            {
                if (Time.time < _hurtUntil) tint = new Color(1f, 0.25f, 0.25f);
                else if (_monster.IsSlowed) tint = new Color(0.55f, 0.8f, 1f);
            }
            if (tint != _tint) SetTint(tint);
        }

        private void SetTint(Color? tint)
        {
            _tint = tint;
            foreach (Renderer r in _renderers)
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

        private void OnGUI()
        {
            if (_monster == null || _monster.IsDead || _monster.MaxHealth <= 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * _barHeight);
            if (screen.z <= 0f) return;

            const float width = 40f, height = 4f;
            float x = screen.x - width / 2f;
            float y = Screen.height - screen.y;
            float fill = Mathf.Clamp01(_monster.Health / (float)_monster.MaxHealth);

            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, width + 2f, height + 2f), Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.2f, 0.15f);
            GUI.DrawTexture(new Rect(x, y, width * fill, height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
