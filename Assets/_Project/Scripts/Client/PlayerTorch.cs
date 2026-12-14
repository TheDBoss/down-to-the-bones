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

        private Light _light;
        private float _seed;

        private void Awake()
        {
            var go = new GameObject("Tocha");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = LocalOffset;
            _light = go.AddComponent<Light>();
            Configure(_light, CameraSettings.Active, false);
            _seed = Random.value * 100f;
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

        private void Update()
        {
            CameraSettings s = CameraSettings.Active;
            if (s == null) return;
            bool local = LocalPlayer.Current == transform;
            // Quem extraiu sai do andar: a tocha apaga.
            if (_health == null) _health = GetComponent<PlayerHealth>();
            bool on = _health == null || _health.Run == null || !_health.Run.IsOut;
            if (_light.enabled != on) _light.enabled = on;
            LightShadows shadows = local ? LightShadows.Soft : LightShadows.None;
            if (_light.shadows != shadows) _light.shadows = shadows;

            float noise = Mathf.PerlinNoise(_seed, Time.time * 6f) - 0.5f; // -0,5..0,5
            _light.intensity = s.TorchIntensity * (1f + noise * 2f * s.TorchFlicker);
            _light.range = s.TorchRange;
        }
    }
}
