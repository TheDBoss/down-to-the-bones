using UnityEngine;

namespace Game.Shared
{
    /// <summary>Faz uma luz fixa (tocha de parede, portal) tremular ou pulsar. Só visual.</summary>
    [RequireComponent(typeof(Light))]
    public class TorchFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float Amount = 0.15f;
        public float Speed = 6f;

        private Light _light;
        private float _base;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _base = _light.intensity;
            _seed = (transform.position.x * 13.1f + transform.position.z * 7.3f) % 100f;
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(_seed, Time.time * Speed) - 0.5f;
            _light.intensity = _base * (1f + noise * 2f * Amount);
        }
    }
}
