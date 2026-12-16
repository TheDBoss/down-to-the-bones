using Game.Net;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    /// <summary>
    /// Câmera em perspectiva, de cima e inclinada, que segue o jogador local. A rodinha do mouse aproxima e afasta.
    /// Inclinação, giro, distância e FOV vêm de <see cref="CameraSettings"/> (ajustáveis ao vivo no painel F1).
    /// Também aplica a luz ambiente do clima.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class DungeonCamera : MonoBehaviour
    {
        /// <summary>Ambiente frio azul-arroxeado: a masmorra é escura, mas nunca preta (Docs/arte/guia-de-estilo.md).</summary>
        public static readonly Color AmbientColor = new Color(0.62f, 0.64f, 1f);

        [SerializeField] private CameraSettings _settings;

        public CameraSettings Asset => _settings;

        private Camera _camera;
        private Transform _target;
        private Vector3 _velocity;
        private Vector3 _smoothed;
        /// <summary>Tremor de câmera (CombatFeel), somado depois da suavização.</summary>
        public static Vector3 ShakeOffset;
        private float _distance;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = false;
            CameraSettings s = CameraSettings.Load(_settings);
            _distance = s.Distance;
            Apply(s);
        }

        private void OnEnable()
        {
            LocalPlayer.Changed += SetTarget;
            SetTarget(LocalPlayer.Current);
        }

        private void OnDisable() => LocalPlayer.Changed -= SetTarget;

        private void SetTarget(Transform target)
        {
            _target = target;
            if (_target != null) transform.position = _smoothed = DesiredPosition(CameraSettings.Active);
        }

        /// <summary>Distância atual (com o zoom da rodinha). O painel F1 pode mudar.</summary>
        public float CurrentDistance
        {
            get => _distance;
            set => _distance = value;
        }

        private void LateUpdate()
        {
            CameraSettings s = CameraSettings.Active;
            if (s == null) return;

            Mouse mouse = Mouse.current;
            if (mouse != null && !TuningPanel.IsOpen)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) _distance -= Mathf.Sign(scroll) * s.ZoomStep;
            }
            _distance = Mathf.Clamp(_distance, s.DistanceMin, s.DistanceMax);

            Apply(s);
            if (_target == null) return;
            if (_smoothed == Vector3.zero) _smoothed = transform.position;
            _smoothed = Vector3.SmoothDamp(_smoothed, DesiredPosition(s), ref _velocity, s.SmoothTime);
            transform.position = _smoothed + transform.rotation * ShakeOffset;
            _target = Follow();
        }

        private void Apply(CameraSettings s)
        {
            transform.rotation = Quaternion.Euler(s.Pitch, s.Yaw, 0f);
            _camera.fieldOfView = s.FieldOfView;
            _camera.nearClipPlane = 0.3f;
            _camera.farClipPlane = s.DistanceMax + 60f;
            // WASD segue a tela: o input é convertido com este giro antes de ir para o servidor.
            IsoMath.ViewYaw = s.Yaw;
            RenderSettings.ambientLight = AmbientColor * s.Ambient;
        }

        /// <summary>
        /// Espectador: quem extraiu passa a seguir um jogador que ainda está no andar. Sem ninguém, fica no portal.
        /// </summary>
        private Transform Follow()
        {
            Transform local = LocalPlayer.Current;
            PlayerRun mine = PlayerRun.Local;
            if (local == null || mine == null || !mine.IsExtracted) return local;
            foreach (PlayerRun other in PlayerRun.All)
                if (other != null && other != mine && !other.IsOut) return other.transform;
            return local;
        }

        /// <summary>Mira um pouco acima dos pés (altura do peito), para o personagem ficar no centro da tela.</summary>
        private Vector3 DesiredPosition(CameraSettings s) =>
            _target.position + Vector3.up * 1f - Quaternion.Euler(s.Pitch, s.Yaw, 0f) * Vector3.forward * _distance;
    }
}
