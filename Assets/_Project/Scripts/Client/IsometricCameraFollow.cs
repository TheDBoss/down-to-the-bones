using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>Câmera ortográfica isométrica (30° de inclinação, 45° de giro) que segue o jogador local.</summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraFollow : MonoBehaviour
    {
        [SerializeField] private float _pitch = 30f;
        [SerializeField] private float _distance = 30f;
        [SerializeField] private float _orthoSize = 8f;
        [SerializeField] private float _smoothTime = 0.12f;

        private Transform _target;
        private Vector3 _velocity;

        private void Awake()
        {
            Camera cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = _orthoSize;
            transform.rotation = Quaternion.Euler(_pitch, IsoMath.CameraYaw, 0f);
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
            if (_target != null) transform.position = DesiredPosition();
        }

        private void LateUpdate()
        {
            if (_target == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(), ref _velocity, _smoothTime);
        }

        private Vector3 DesiredPosition() => _target.position - transform.forward * _distance;
    }
}
