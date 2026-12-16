using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Tocha presa ao personagem: luz pontual quente com leve tremulação. É só visual, sem rede.
    /// Só a tocha do jogador local projeta sombras (as sombras de luz pontual custam 6 renderizações por luz).
    /// </summary>
    public class PlayerTorch : MonoBehaviour
    {
        public static readonly Color TorchColor = new Color(1f, 0.68f, 0.38f);
        public static readonly Vector3 LocalOffset = new Vector3(0.35f, 2.3f, 0.3f);

        /// <summary>Luz de contorno: fica entre o personagem e a câmera (no mundo, não gira com ele) e só alcança o corpo.</summary>
        public static readonly Vector3 FillOffset = new Vector3(0f, 1.5f, -1.3f);

        private Light _light;
        private Light _fill;
        private float _seed;

        private void Awake()
        {
            var go = new GameObject("Tocha");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = LocalOffset;
            _light = go.AddComponent<Light>();
            Configure(_light, CameraSettings.Active, false);
            _fill = CreateFill(transform);
            _seed = Random.value * 100f;
        }

        /// <summary>
        /// Luz curta só no jogador local, do lado da câmera: a frente do personagem nunca fica no escuro e ele é
        /// a primeira coisa que o olho acha (Docs/arte/guia-de-estilo.md). Sem sombra; alcance de 3,2 m.
        /// </summary>
        public static Light CreateFill(Transform owner)
        {
            var go = new GameObject("Luz de contorno");
            go.transform.SetParent(owner, false);
            go.transform.position = owner.position + FillOffset;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.86f, 0.72f);
            l.intensity = 4f;
            l.range = 3.2f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        /// <summary>Mesma configuração usada no jogo e na captura de tela.</summary>
        public static void Configure(Light light, CameraSettings s, bool castShadows)
        {
            light.type = LightType.Point;
            light.color = TorchColor;
            light.intensity = s != null ? s.TorchIntensity : 3.2f;
            light.range = s != null ? s.TorchRange : 10f;
            light.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.85f;
            light.shadowNearPlane = 0.2f;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        private PlayerHealth _health;
        private PlayerMotor _motor;

        private void Update()
        {
            CameraSettings s = CameraSettings.Active;
            if (s == null) return;
            bool local = LocalPlayer.Current == transform;
            // Quem extraiu sai do andar: a tocha apaga.
            if (_health == null) _health = GetComponent<PlayerHealth>();
            bool on = _health == null || _health.Run == null || !_health.Run.IsOut;
            if (_light.enabled != on) _light.enabled = on;
            if (_fill.enabled != (on && local)) _fill.enabled = on && local;
            _fill.transform.position = transform.position + FillOffset;
            LightShadows shadows = local ? LightShadows.Soft : LightShadows.None;
            if (_light.shadows != shadows) _light.shadows = shadows;

            float noise = Mathf.PerlinNoise(_seed, Time.time * 6f) - 0.5f; // -0,5..0,5
            // Relíquia Lanterna (E): a tocha alcança bem mais longe enquanto dura.
            if (_motor == null) _motor = GetComponent<PlayerMotor>();
            bool lantern = _motor != null && _motor.RelicActive && _motor.Stats.RelicAbility == Game.Shared.RelicAbility.Lanterna;
            float target = s.TorchRange * (lantern ? Game.Shared.AbilityRules.LanternRangeMultiplier : 1f);
            _light.intensity = s.TorchIntensity * (lantern ? 1.4f : 1f) * (1f + noise * 2f * s.TorchFlicker);
            _light.range = Mathf.MoveTowards(_light.range, target, Time.deltaTime * 25f);
        }
    }
}
