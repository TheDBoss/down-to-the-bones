using FishNet.Object;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Net
{
    /// <summary>
    /// Movimento autoritativo simples (tarefa 3): o dono manda o input, o servidor move e o
    /// NetworkTransform replica a posição. Na tarefa 4 isto vira movimento com predição.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : NetworkBehaviour
    {
        [SerializeField] private float _moveSpeed = 5f;
        [SerializeField] private float _turnSpeed = 720f;

        private CharacterController _controller;
        private Vector2 _serverInput;
        private Vector2 _lastSentInput;

        private void Awake() => _controller = GetComponent<CharacterController>();

        public override void OnStartNetwork() => TimeManager.OnTick += OnTick;

        public override void OnStopNetwork()
        {
            if (TimeManager != null) TimeManager.OnTick -= OnTick;
        }

        public override void OnStartClient()
        {
            if (IsOwner) LocalPlayer.Set(transform);
        }

        public override void OnStopClient()
        {
            if (IsOwner && LocalPlayer.Current == transform) LocalPlayer.Set(null);
        }

        private void OnTick()
        {
            if (IsOwner) SendInputIfChanged();
            if (IsServerInitialized) Simulate((float)TimeManager.TickDelta);
        }

        private void SendInputIfChanged()
        {
            Vector2 input = ReadInput();
            if (input == _lastSentInput) return;
            _lastSentInput = input;
            SubmitInput(input);
        }

        private static Vector2 ReadInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }

        [ServerRpc]
        private void SubmitInput(Vector2 input)
        {
            // Nunca confiar no cliente: limita o módulo para impedir velocidade acima do permitido.
            _serverInput = Vector2.ClampMagnitude(input, 1f);
        }

        private void Simulate(float delta)
        {
            Vector3 dir = IsoMath.ScreenToWorld(_serverInput);
            Vector3 velocity = dir * _moveSpeed;
            velocity.y = _controller.isGrounded ? -1f : Physics.gravity.y;
            _controller.Move(velocity * delta);

            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _turnSpeed * delta);
            }
        }
    }
}
