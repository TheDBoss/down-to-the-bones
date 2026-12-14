using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    /// <summary>
    /// Painel de ajuste de câmera e clima (tecla F1), só no cliente. Mexe ao vivo em <see cref="CameraSettings.Active"/>
    /// e salva em JSON com "Salvar como padrão".
    /// </summary>
    public class TuningPanel : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private DungeonCamera _camera;
        private string _status;
        private Vector2 _scroll;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) IsOpen = !IsOpen;
        }

        private void OnDisable() => IsOpen = false;

        private void OnGUI()
        {
            CameraSettings s = CameraSettings.Active;
            if (!IsOpen)
            {
                GUI.Label(new Rect(Screen.width - 190, 8, 180, 22), "F1: câmera e clima");
                return;
            }
            if (s == null) return;
            if (_camera == null) _camera = FindAnyObjectByType<DungeonCamera>();

            const float w = 360f;
            var area = new Rect(Screen.width - w - 10f, 10f, w, Mathf.Min(Screen.height - 20f, 600f));
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, area.width - 20f, area.height - 16f));
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label("<b>Câmera e clima</b> (F1 fecha)", Rich());
            GUILayout.Label("Câmera");
            s.Pitch = Slider("Inclinação", s.Pitch, 20f, 89f, "0°");
            s.Yaw = Slider("Giro", s.Yaw, 0f, 360f, "0°");
            s.FieldOfView = Slider("Campo de visão (FOV)", s.FieldOfView, 15f, 75f, "0°");
            if (_camera != null)
                _camera.CurrentDistance = Slider("Distância atual (rodinha)", _camera.CurrentDistance, s.DistanceMin, s.DistanceMax, "0.0 m");
            s.Distance = Slider("Distância inicial", s.Distance, s.DistanceMin, s.DistanceMax, "0.0 m");
            s.DistanceMin = Slider("Zoom mínimo", s.DistanceMin, 3f, 30f, "0.0 m");
            s.DistanceMax = Slider("Zoom máximo", s.DistanceMax, s.DistanceMin, 50f, "0.0 m");
            s.SmoothTime = Slider("Suavização", s.SmoothTime, 0f, 0.5f, "0.00 s");

            GUILayout.Space(6f);
            GUILayout.Label("Tocha do jogador");
            s.TorchIntensity = Slider("Intensidade", s.TorchIntensity, 0f, 10f, "0.0");
            s.TorchRange = Slider("Alcance", s.TorchRange, 2f, 25f, "0.0 m");
            s.TorchFlicker = Slider("Tremulação", s.TorchFlicker, 0f, 0.5f, "0.00");

            GUILayout.Space(6f);
            GUILayout.Label("Ambiente");
            s.Ambient = Slider("Luz ambiente", s.Ambient, 0f, 0.5f, "0.00");
            s.Validate();

            GUILayout.Space(6f);
            GUILayout.Label("Sensação de combate (salva sozinha)");
            FeelSettings.DamageNumbers = GUILayout.Toggle(FeelSettings.DamageNumbers, " Números de dano");
            FeelSettings.Particles = GUILayout.Toggle(FeelSettings.Particles, " Faíscas ao acertar");
            FeelSettings.Sounds = GUILayout.Toggle(FeelSettings.Sounds, " Sons de acerto");
            FeelSettings.Shake = Slider("Tremor de câmera", FeelSettings.Shake, 0f, 2f, "0.0");
            FeelSettings.HitStop = Slider("Pausa no acerto", FeelSettings.HitStop, 0f, 0.15f, "0.00 s");
            if (GUI.changed) FeelSettings.Save();

            GUILayout.Space(8f);
            if (GUILayout.Button("Salvar como padrão"))
            {
                if (_camera != null) s.Distance = _camera.CurrentDistance;
                string path = CameraSettings.SaveActive(_camera != null ? _camera.Asset : null);
                _status = path != null ? "Salvo em:" : "Nada para salvar.";
            }
            GUILayout.Label(_status ?? "Arquivo salvo:");
            GUILayout.TextField(CameraSettings.SavePath);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static float Slider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(150f));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(120f));
            GUILayout.Label(value.ToString(format), GUILayout.Width(55f));
            GUILayout.EndHorizontal();
            return value;
        }

        private static GUIStyle Rich() => new GUIStyle(GUI.skin.label) { richText = true };
    }
}
