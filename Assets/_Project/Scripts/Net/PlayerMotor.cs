using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Net
{
    /// <summary>
    /// Movimento com predição no cliente e reconciliação pelo servidor (tarefa 4).
    /// O dono simula o próprio input na hora (sem atraso) e manda o input ao servidor.
    /// O servidor roda o mesmo cálculo, que é a verdade, e devolve o estado (reconcile).
    /// Se o cliente tiver divergido, ele volta ao estado do servidor e refaz os inputs seguintes.
    /// As regras de movimento ficam em <see cref="PlayerMovement"/> (Game.Shared).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : TickNetworkBehaviour
    {
        /// <summary>Input de um tick. A esquiva entra aqui na tarefa 5.</summary>
        public struct MoveInput : IReplicateData
        {
            public Vector2 Move;
            private uint _tick;

            public MoveInput(Vector2 move)
            {
                Move = move;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Estado autoritativo que o servidor manda de volta.</summary>
        public struct MoveState : IReconcileData
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float VerticalVelocity;
            private uint _tick;

            public MoveState(Vector3 position, Quaternion rotation, float verticalVelocity)
            {
                Position = position;
                Rotation = rotation;
                VerticalVelocity = verticalVelocity;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Quantos ticks no futuro os outros clientes repetem o último input conhecido de um jogador.</summary>
        private const uint MaxFuturePredictedTicks = 1;

        private CharacterController _controller;
        private float _verticalVelocity;
        private MoveInput _lastTickedInput;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner) LocalPlayer.Set(transform);
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (IsOwner && LocalPlayer.Current == transform) LocalPlayer.Set(null);
        }

        protected override void TimeManager_OnTick() => SimulateMove(BuildInput());

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
            if (LogPositions && TimeManager.Tick % 30 == 0)
                Debug.Log($"[Pos] dono={OwnerId} pos={transform.position.x:F2},{transform.position.z:F2} servidor={IsServerStarted}");
        }

        /// <summary>Só o dono lê o teclado; para os demais o FishNet preenche o input recebido.</summary>
        private MoveInput BuildInput()
        {
            if (!IsOwner) return default;
            if (BotMove) return new MoveInput(BotInput());

            Keyboard kb = Keyboard.current;
            if (kb == null) return default;
            float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            return new MoveInput(new Vector2(x, y));
        }

        // Teste automático (-botmove): anda em quadrado até 20 s depois de abrir e para, para comparar posições finais nos logs.
        private static readonly bool BotMove = HasArg("-botmove");
        private static readonly bool LogPositions = BotMove || HasArg("-logpos");

        private static bool HasArg(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        private Vector2 BotInput()
        {
            if (Time.realtimeSinceStartup > 20f) return Vector2.zero;
            uint side = (TimeManager.Tick / 20) % 4;
            return side switch { 0 => Vector2.up, 1 => Vector2.right, 2 => Vector2.down, _ => Vector2.left };
        }

        public override void CreateReconcile()
        {
            // Servidor e cliente montam o estado; o cliente só usa o seu se não chegar o do servidor.
            ApplyServerState(new MoveState(transform.position, transform.rotation, _verticalVelocity));
        }

        [Replicate]
        private void SimulateMove(MoveInput input, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            float delta = (float)TimeManager.TickDelta;

            // Em outro cliente (nem dono nem servidor), o input dos próximos ticks ainda não chegou.
            // Repete o último input conhecido por até 1 tick para o personagem não "travar" e depois corrigir.
            if (!IsServerStarted && !IsOwner)
            {
                if (state.ContainsTicked())
                {
                    _lastTickedInput = input;
                }
                else if (state.IsFuture())
                {
                    if (input.GetTick() - _lastTickedInput.GetTick() <= MaxFuturePredictedTicks)
                        input.Move = _lastTickedInput.Move;
                    else
                        input.Move = Vector2.zero;
                }
            }

            // Nunca confiar no cliente: módulo limitado a 1 e NaN descartado.
            Vector3 horizontal = PlayerMovement.HorizontalVelocity(input.Move);
            _verticalVelocity = PlayerMovement.NextVerticalVelocity(
                _verticalVelocity, _controller.isGrounded, Physics.gravity.y, delta);

            Vector3 velocity = horizontal;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * delta);

            if (horizontal.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(horizontal, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, PlayerMovement.TurnSpeed * delta);
            }
        }

        [Reconcile]
        private void ApplyServerState(MoveState state, Channel channel = Channel.Unreliable)
        {
            _verticalVelocity = state.VerticalVelocity;

            // O CharacterController guarda a posição física à parte: desligar antes de mover o Transform.
            _controller.enabled = false;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            _controller.enabled = true;
        }
    }
}
