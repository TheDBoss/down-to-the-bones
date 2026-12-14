using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Net
{
    /// <summary>
    /// Movimento, mira e esquiva com predição no cliente e reconciliação pelo servidor (tarefas 4 e 5).
    /// O dono simula o próprio input na hora (sem atraso) e manda o input ao servidor.
    /// O servidor roda o mesmo cálculo, que é a verdade, e devolve o estado (reconcile).
    /// Se o cliente tiver divergido, ele volta ao estado do servidor e refaz os inputs seguintes.
    /// As regras ficam em <see cref="PlayerMovement"/> e <see cref="DodgeRules"/> (Game.Shared).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : TickNetworkBehaviour
    {
        /// <summary>Input de um tick.</summary>
        public struct MoveInput : IReplicateData
        {
            /// <summary>WASD na tela, módulo até 1.</summary>
            public Vector2 Move;
            /// <summary>Direção da mira no plano XZ do mundo (x = X, y = Z). Zero mantém a mira atual.</summary>
            public Vector2 Aim;
            /// <summary>Espaço apertado neste tick.</summary>
            public bool Dodge;
            private uint _tick;

            public MoveInput(Vector2 move, Vector2 aim, bool dodge)
            {
                Move = move;
                Aim = aim;
                Dodge = dodge;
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
            public Vector3 DodgeDirection;
            public int DodgeTicksLeft;
            public int DodgeCooldownTicks;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Quantos ticks no futuro os outros clientes repetem o último input conhecido de um jogador.</summary>
        private const uint MaxFuturePredictedTicks = 1;

        private CharacterController _controller;
        private float _verticalVelocity;
        private Vector3 _dodgeDirection;
        private int _dodgeTicksLeft;
        private int _dodgeCooldownTicks;
        private MoveInput _lastTickedInput;

        // Só no dono: mira mantida quando o mouse não dá um ponto válido, e Espaço acumulado entre ticks.
        private Vector2 _ownerAim;
        private bool _dodgeQueued;

        /// <summary>Recarga restante da esquiva, em segundos (para HUD no futuro).</summary>
        public float DodgeCooldownSeconds => _dodgeCooldownTicks * (float)TimeManager.TickDelta;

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

        private void Update()
        {
            // Um toque rápido no Espaço pode cair entre dois ticks: guarda até o próximo tick.
            if (IsOwner && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                _dodgeQueued = true;
        }

        protected override void TimeManager_OnTick() => SimulateMove(BuildInput());

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
            if (LogPositions && TimeManager.Tick % 30 == 0)
            {
                Vector3 p = transform.position;
                Debug.Log($"[Pos] dono={OwnerId} pos={p.x:F2},{p.z:F2} giro={transform.eulerAngles.y:F0} servidor={IsServerStarted}");
            }
        }

        /// <summary>Só o dono lê teclado e mouse; para os demais o FishNet preenche o input recebido.</summary>
        private MoveInput BuildInput()
        {
            if (!IsOwner) return default;
            if (BotMove) return BotInput();

            bool dodge = _dodgeQueued;
            _dodgeQueued = false;

            Vector2 move = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                move.x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                move.y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            }

            if (TryGetMouseAim(out Vector2 aim)) _ownerAim = aim;
            return new MoveInput(move, _ownerAim, dodge);
        }

        /// <summary>Direção do personagem até o ponto do chão sob o cursor (plano na altura dos pés).</summary>
        private bool TryGetMouseAim(out Vector2 aim)
        {
            aim = default;
            Camera cam = Camera.main;
            Mouse mouse = Mouse.current;
            if (cam == null || mouse == null) return false;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (!ground.Raycast(ray, out float distance)) return false;

            Vector3 toPoint = ray.GetPoint(distance) - transform.position;
            aim = new Vector2(toPoint.x, toPoint.z);
            if (aim.sqrMagnitude < 0.01f) return false; // cursor em cima do personagem: mantém a mira
            aim.Normalize();
            return true;
        }

        // Teste automático (-botmove): anda em quadrado, gira a mira e esquiva a cada 1,5 s,
        // até 20 s depois de abrir; depois para, para comparar posições finais nos logs.
        private static readonly bool BotMove = HasArg("-botmove");
        private static readonly bool LogPositions = BotMove || HasArg("-logpos");

        private static bool HasArg(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        private MoveInput BotInput()
        {
            if (Time.realtimeSinceStartup > 20f) return new MoveInput(Vector2.zero, _ownerAim, false);
            uint tick = TimeManager.Tick;
            Vector2 move = ((tick / 20) % 4) switch { 0 => Vector2.up, 1 => Vector2.right, 2 => Vector2.down, _ => Vector2.left };
            float angle = tick * 0.05f;
            _ownerAim = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            // Tenta esquivar a cada 25 ticks, mais rápido que a recarga: o servidor deve recusar parte delas.
            bool dodge = tick % 25 == 0;
            return new MoveInput(move, _ownerAim, dodge);
        }

        public override void CreateReconcile()
        {
            // Servidor e cliente montam o estado; o cliente só usa o seu se não chegar o do servidor.
            ApplyServerState(new MoveState
            {
                Position = transform.position,
                Rotation = transform.rotation,
                VerticalVelocity = _verticalVelocity,
                DodgeDirection = _dodgeDirection,
                DodgeTicksLeft = _dodgeTicksLeft,
                DodgeCooldownTicks = _dodgeCooldownTicks,
            });
        }

        [Replicate]
        private void SimulateMove(MoveInput input, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            float delta = (float)TimeManager.TickDelta;

            // Em outro cliente (nem dono nem servidor), o input dos próximos ticks ainda não chegou.
            // Repete o último movimento e mira por até 1 tick; esquiva nunca é adivinhada.
            if (!IsServerStarted && !IsOwner)
            {
                if (state.ContainsTicked())
                {
                    _lastTickedInput = input;
                }
                else if (state.IsFuture())
                {
                    bool recent = input.GetTick() - _lastTickedInput.GetTick() <= MaxFuturePredictedTicks;
                    input.Move = recent ? _lastTickedInput.Move : Vector2.zero;
                    input.Aim = recent ? _lastTickedInput.Aim : Vector2.zero;
                    input.Dodge = false;
                }
            }

            // Mira: gira na hora para a direção pedida; inválida ou zero mantém a atual.
            Vector3 facing = transform.forward;
            Vector2 aim = DodgeRules.SanitizeAim(input.Aim, new Vector2(facing.x, facing.z));
            if (aim.sqrMagnitude > 0.5f)
                transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.y), Vector3.up);

            // Recarga em ticks: é estado reconciliado, então o servidor recusa esquiva em recarga.
            if (_dodgeCooldownTicks > 0) _dodgeCooldownTicks--;
            if (input.Dodge && DodgeRules.CanStart(_dodgeTicksLeft, _dodgeCooldownTicks))
            {
                _dodgeDirection = DodgeRules.Direction(input.Move, transform.forward);
                _dodgeTicksLeft = DodgeRules.DurationTicks(delta);
                _dodgeCooldownTicks = DodgeRules.CooldownTicks(delta);
            }

            Vector3 horizontal;
            if (_dodgeTicksLeft > 0)
            {
                horizontal = DodgeRules.Velocity(_dodgeDirection, delta);
                _dodgeTicksLeft--;
            }
            else
            {
                // Nunca confiar no cliente: módulo limitado a 1 e NaN descartado.
                horizontal = PlayerMovement.HorizontalVelocity(input.Move);
            }

            _verticalVelocity = PlayerMovement.NextVerticalVelocity(
                _verticalVelocity, _controller.isGrounded, Physics.gravity.y, delta);

            Vector3 velocity = horizontal;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * delta);
        }

        [Reconcile]
        private void ApplyServerState(MoveState state, Channel channel = Channel.Unreliable)
        {
            _verticalVelocity = state.VerticalVelocity;
            _dodgeDirection = state.DodgeDirection;
            _dodgeTicksLeft = state.DodgeTicksLeft;
            _dodgeCooldownTicks = state.DodgeCooldownTicks;

            // O CharacterController guarda a posição física à parte: desligar antes de mover o Transform.
            _controller.enabled = false;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            _controller.enabled = true;
        }
    }
}
