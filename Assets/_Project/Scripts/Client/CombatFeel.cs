using System.Collections.Generic;
using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>Preferências da "sensação" de combate (só visual, por jogador; salvas no PlayerPrefs).</summary>
    public static class FeelSettings
    {
        public static bool DamageNumbers = Get("feel_numbers", 1) == 1;
        public static bool Particles = Get("feel_particles", 1) == 1;
        public static bool Sounds = Get("feel_sounds", 1) == 1;
        /// <summary>Força do tremor de câmera (0 desliga).</summary>
        public static float Shake = PlayerPrefs.GetFloat("feel_shake", 1f);
        /// <summary>Pausa curta da animação ao acertar, em segundos (0 desliga).</summary>
        public static float HitStop = PlayerPrefs.GetFloat("feel_hitstop", 0.07f);

        private static int Get(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        public static void Save()
        {
            PlayerPrefs.SetInt("feel_numbers", DamageNumbers ? 1 : 0);
            PlayerPrefs.SetInt("feel_particles", Particles ? 1 : 0);
            PlayerPrefs.SetInt("feel_sounds", Sounds ? 1 : 0);
            PlayerPrefs.SetFloat("feel_shake", Shake);
            PlayerPrefs.SetFloat("feel_hitstop", HitStop);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Sensação de combate, toda no cliente e sem rede extra (lê a vida que já é replicada):
    /// números de dano subindo, tremor de câmera, pausa curta da animação (hit-stop) e faíscas no acerto.
    /// Ajustes no painel F1.
    /// </summary>
    public class CombatFeel : MonoBehaviour
    {
        [SerializeField] private Material _particleMaterial;

        private struct Number
        {
            public Vector3 Position;
            public string Text;
            public Color Color;
            public float Start;
        }

        private readonly Dictionary<Object, int> _lastHealth = new();
        private readonly List<Number> _numbers = new();
        private readonly List<Object> _gone = new();
        private ParticleSystem _particles;
        private GUIStyle _style;
        private float _trauma;
        private float _lastLocalSwing = -10f;
        private PlayerMotor _localMotor;

        private const float NumberSeconds = 0.9f;

        private AudioSource _audio;
        private AudioClip _hitClip;
        private AudioClip _hurtClip;

        private void Start()
        {
            BuildParticles();
            // Sons gerados em código (sem arquivo de áudio): estalo de osso e baque grave.
            _hitClip = Synth("acerto", 0.12f, 1800f, 0.75f, 11);
            _hurtClip = Synth("dano", 0.2f, 140f, 0.35f, 23);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }

        /// <summary>Ruído filtrado com tom e decaimento rápido: um "tec" (agudo) ou um "tum" (grave).</summary>
        private static AudioClip Synth(string name, float seconds, float tone, float noise, int seed)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(seed);
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 30f / seconds * 0.25f) * Mathf.Clamp01(t * 2000f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.35f;
                float sine = Mathf.Sin(2f * Mathf.PI * tone * t * (1f - t * 1.5f));
                data[i] = (low * noise + sine * (1f - noise)) * env * 0.6f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void PlaySound(AudioClip clip, float volume)
        {
            if (!FeelSettings.Sounds || _audio == null || clip == null) return;
            _audio.pitch = Random.Range(0.9f, 1.12f);
            _audio.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            TrackLocalSwing();
            foreach (Monster m in Monster.All)
                if (m != null) Check(m, m.Health, m.transform, false, m.GetComponent<CharacterAnimation>());
            foreach (PlayerHealth p in PlayerHealth.All)
                if (p != null) Check(p, p.Health, p.transform, true, p.GetComponent<CharacterAnimation>());

            // Esquece quem saiu da cena.
            _gone.Clear();
            foreach (Object key in _lastHealth.Keys)
                if (key == null) _gone.Add(key);
            foreach (Object key in _gone) _lastHealth.Remove(key);

            _numbers.RemoveAll(n => Time.time - n.Start > NumberSeconds);
            _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 2.5f);
            float amount = _trauma * _trauma * FeelSettings.Shake;
            DungeonCamera.ShakeOffset = amount <= 0f ? Vector3.zero : new Vector3(
                (Mathf.PerlinNoise(Time.time * 30f, 0.1f) - 0.5f) * 0.6f * amount,
                (Mathf.PerlinNoise(0.3f, Time.time * 30f) - 0.5f) * 0.6f * amount,
                0f);
        }

        private void TrackLocalSwing()
        {
            Transform local = LocalPlayer.Current;
            PlayerMotor motor = local != null ? local.GetComponent<PlayerMotor>() : null;
            if (motor == _localMotor) return;
            if (_localMotor != null) _localMotor.Swung -= OnLocalSwing;
            _localMotor = motor;
            if (_localMotor != null) _localMotor.Swung += OnLocalSwing;
        }

        private void OnLocalSwing(int combo) => _lastLocalSwing = Time.time;

        private void Check(Object key, int health, Transform target, bool isPlayer, CharacterAnimation anim)
        {
            if (!_lastHealth.TryGetValue(key, out int last))
            {
                _lastHealth[key] = health;
                return;
            }
            if (health == last) return;
            _lastHealth[key] = health;
            int delta = last - health;
            if (delta <= 0) return; // cura ou renascimento

            bool local = isPlayer && LocalPlayer.Current == target;
            Color color = local ? new Color(1f, 0.3f, 0.25f) : isPlayer ? new Color(1f, 0.65f, 0.3f) : Color.white;
            if (FeelSettings.DamageNumbers)
            {
                _numbers.Add(new Number
                {
                    Position = target.position + Vector3.up * 2.1f + new Vector3(Random.Range(-0.3f, 0.3f), 0f, 0f),
                    Text = delta.ToString(), Color = color, Start = Time.time,
                });
            }
            if (FeelSettings.Particles) Burst(target.position + Vector3.up * 1.1f, isPlayer ? new Color(0.8f, 0.1f, 0.1f) : new Color(0.95f, 0.92f, 0.8f), delta);

            // Tremor: forte quando o jogador local apanha; leve quando ele acerta alguém perto logo depois de golpear.
            bool localHit = !local && LocalPlayer.Current != null && Time.time - _lastLocalSwing < 0.35f &&
                            (target.position - LocalPlayer.Current.position).sqrMagnitude < 3.5f * 3.5f;
            if (local) PlaySound(_hurtClip, 0.9f);
            else if (localHit) PlaySound(_hitClip, 0.7f);
            else if (LocalPlayer.Current != null && (target.position - LocalPlayer.Current.position).sqrMagnitude < 12f * 12f)
                PlaySound(_hitClip, 0.25f);

            if (local) _trauma = Mathf.Min(1f, _trauma + 0.55f);
            else if (localHit) _trauma = Mathf.Min(1f, _trauma + 0.3f);

            if (FeelSettings.HitStop > 0f && (local || localHit))
            {
                Freeze(anim);
                if (localHit && LocalPlayer.Current != null) Freeze(LocalPlayer.Current.GetComponent<CharacterAnimation>());
            }
        }

        private void Freeze(CharacterAnimation anim)
        {
            if (anim == null || anim.Animator == null) return;
            StartCoroutine(FreezeRoutine(anim.Animator));
        }

        private static System.Collections.IEnumerator FreezeRoutine(Animator animator)
        {
            animator.speed = 0f;
            yield return new WaitForSecondsRealtime(FeelSettings.HitStop);
            if (animator != null) animator.speed = 1f;
        }

        private void BuildParticles()
        {
            var go = new GameObject("Faiscas de acerto");
            go.transform.SetParent(transform, false);
            _particles = go.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = 1.2f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (_particleMaterial != null) renderer.sharedMaterial = _particleMaterial;
        }

        private void Burst(Vector3 position, Color color, int damage)
        {
            if (_particles == null) return;
            var p = new ParticleSystem.EmitParams { position = position, startColor = color, applyShapeToPosition = true };
            _particles.Emit(p, Mathf.Clamp(4 + damage / 3, 5, 18));
        }

        private void OnGUI()
        {
            if (_numbers.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Color previous = GUI.color;
            foreach (Number n in _numbers)
            {
                float t = (Time.time - n.Start) / NumberSeconds;
                Vector3 screen = cam.WorldToScreenPoint(n.Position + Vector3.up * t * 1.2f);
                if (screen.z <= 0f) continue;
                var rect = new Rect(screen.x - 40f, Screen.height - screen.y - 15f, 80f, 30f);
                float alpha = 1f - t * t;
                GUI.color = new Color(0f, 0f, 0f, alpha * 0.8f);
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), n.Text, _style);
                GUI.color = new Color(n.Color.r, n.Color.g, n.Color.b, alpha);
                GUI.Label(rect, n.Text, _style);
            }
            GUI.color = previous;
        }
    }
}
