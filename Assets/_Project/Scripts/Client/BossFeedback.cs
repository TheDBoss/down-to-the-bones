using System.Collections;
using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Lado do cliente de uma Falsa Hidra: toca os clipes pedidos pelo servidor, desenha a área de perigo no chão
    /// (pulo, canto psíquico) e a barra de vida no alto da tela.
    /// </summary>
    public class BossFeedback : MonoBehaviour
    {
        [SerializeField] private Boss _boss;
        [SerializeField] private Material _telegraphMaterial;

        private Animator _animator;
        private float _flashUntil;
        private static GUIStyle _label;

        private void Awake()
        {
            if (_boss == null) _boss = GetComponent<Boss>();
            _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            _boss.AnimationRequested += Play;
            _boss.TelegraphRequested += Telegraph;
            _boss.HealthChanged += OnHealth;
        }

        private void OnDisable()
        {
            _boss.AnimationRequested -= Play;
            _boss.TelegraphRequested -= Telegraph;
            _boss.HealthChanged -= OnHealth;
        }

        private void Start() => Play("Emerge"); // sai do chão ao nascer

        private void Play(string clip)
        {
            if (_animator == null) return;
            foreach (AnimatorControllerParameter p in _animator.parameters)
                if (p.name == clip)
                {
                    _animator.SetTrigger(clip);
                    return;
                }
        }

        private void OnHealth(int before, int after)
        {
            if (after < before) _flashUntil = Time.time + 0.12f;
        }

        private void Telegraph(Vector3 center, float radius, float seconds) => StartCoroutine(TelegraphRoutine(center, radius, seconds));

        private IEnumerator TelegraphRoutine(Vector3 center, float radius, float seconds)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "Aviso do chefe";
            disc.transform.position = center + Vector3.up * 0.03f;
            var r = disc.GetComponent<MeshRenderer>();
            if (_telegraphMaterial != null) r.sharedMaterial = _telegraphMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Cresce até o tamanho do golpe: quando fecha, acerta.
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.Lerp(0.25f, 1f, t / seconds);
                disc.transform.localScale = new Vector3(radius * 2f * k, 0.01f, radius * 2f * k);
                yield return null;
            }
            disc.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            yield return new WaitForSeconds(0.15f);
            Destroy(disc);
        }

        private void OnGUI()
        {
            if (_boss == null || _boss.MaxHealth <= 1) return;
            int index = Boss.All.IndexOf(_boss);
            if (index < 0) return;
            _label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float w = Mathf.Min(520f, Screen.width * 0.5f), h = 14f;
            float x = (Screen.width - w) / 2f, y = 34f + index * 40f;
            GUI.Label(new Rect(x, y - 20f, w, 20f), _boss.IsDead ? $"{_boss.DisplayName} (morta)" : _boss.DisplayName, _label);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            float frac = Mathf.Clamp01(_boss.Health / (float)_boss.MaxHealth);
            GUI.color = Time.time < _flashUntil ? Color.white : new Color(0.65f, 0.08f, 0.08f);
            GUI.DrawTexture(new Rect(x, y, w * frac, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
