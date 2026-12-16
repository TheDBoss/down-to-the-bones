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

        /// <summary>Vida do chefe no alto: nome em versalete sobre uma tira de papel com sangue hachurado.</summary>
        private void OnGUI()
        {
            if (_boss == null || _boss.MaxHealth <= 1) return;
            int index = Boss.All.IndexOf(_boss);
            if (index < 0) return;
            InkUi.Begin();
            float w = Mathf.Min(560f, InkUi.W * 0.4f);
            float x = (InkUi.W - w) / 2f, y = 54f + index * 66f;
            InkUi.Text(new Rect(x, y - 28f, w, 26f), _boss.IsDead ? $"{_boss.DisplayName} (morta)" : _boss.DisplayName, InkUi.CapsM, InkUi.Bone, TextAnchor.MiddleCenter, true);
            float frac = Mathf.Clamp01(_boss.Health / (float)_boss.MaxHealth);
            InkUi.Bar(new Rect(x, y, w, 26f), frac, Time.time < _flashUntil ? InkUi.Bone : InkUi.Blood);
            InkUi.End();
        }
    }
}
