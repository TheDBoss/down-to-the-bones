using System;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using Game.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Net
{
    /// <summary>
    /// Movimento, mira, esquiva, espada e escudo com predição no cliente e reconciliação pelo servidor
    /// (tarefas 4, 5 e 6). O dono simula o próprio input na hora e manda o input ao servidor.
    /// O servidor roda o mesmo cálculo, que é a verdade, e devolve o estado (reconcile).
    /// Acerto e dano são calculados só no servidor, uma vez por golpe.
    /// As regras ficam em Game.Shared (<see cref="PlayerMovement"/>, <see cref="DodgeRules"/>, <see cref="CombatRules"/>).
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
            /// <summary>Botão esquerdo apertado neste tick.</summary>
            public bool Attack;
            /// <summary>Botão direito segurado.</summary>
            public bool Block;
            private uint _tick;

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
            public int AttackCooldownTicks;
            public int ComboIndex;
            public int TicksSinceAttack;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Quantos ticks no futuro os outros clientes repetem o último input conhecido de um jogador.</summary>
        private const uint MaxFuturePredictedTicks = 1;
        private const string SwordName = "espada";

        [SerializeField] private CombatSettings _combat;

        private CharacterController _controller;
        private PlayerHealth _health;
        private float _verticalVelocity;
        private Vector3 _dodgeDirection;
        private int _dodgeTicksLeft;
        private int _dodgeCooldownTicks;
        private int _attackCooldownTicks;
        private int _comboIndex = -1;
        private int _ticksSinceAttack = int.MaxValue / 2;
        private bool _blocking;
        private bool _dead;
        private MoveInput _lastTickedInput;

        // Só no dono: mira mantida quando o mouse não dá um ponto válido, e cliques acumulados entre ticks.
        private Vector2 _ownerAim;
        private bool _dodgeQueued;
        private bool _attackQueued;

        public CombatSettings Combat => _combat != null ? _combat : CombatSettings.Defaults;
        /// <summary>Escudo erguido (vale em todos os clientes, pois o input é encaminhado).</summary>
        public bool IsBlocking => _blocking && !_dead;
        public bool IsDead => _dead;
        /// <summary>Recarga restante da esquiva, em segundos (para HUD no futuro).</summary>
        public float DodgeCooldownSeconds => _dodgeCooldownTicks * (float)TimeManager.TickDelta;

        /// <summary>Um golpe começou (índice do combo). No dono vem da predição; nos outros, do servidor.</summary>
        public event Action<int> Swung;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<PlayerHealth>();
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
            if (!IsOwner) return;
            // Um toque rápido pode cair entre dois ticks: guarda até o próximo tick.
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) _dodgeQueued = true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) _attackQueued = true;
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

        /// <summary>Morte e renascimento, vindos da vida (SyncVar). Morto não anda, não ataca e não colide.</summary>
        internal void SetDead(bool dead)
        {
            _dead = dead;
            if (_controller != null) _controller.detectCollisions = !dead;
        }

        /// <summary>Teleporte feito pelo servidor (renascimento). O próximo reconcile leva a posição aos clientes.</summary>
        [Server]
        internal void ServerTeleport(Vector3 position)
        {
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
            _verticalVelocity = 0f;
            _dodgeTicksLeft = 0;
        }

        /// <summary>Só o dono lê teclado e mouse; para os demais o FishNet preenche o input recebido.</summary>
        private MoveInput BuildInput()
        {
            if (!IsOwner) return default;
            if (BotMove) return BotInput();

            var input = new MoveInput { Dodge = _dodgeQueued, Attack = _attackQueued };
            _dodgeQueued = false;
            _attackQueued = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                input.Move.x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                input.Move.y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            }
            input.Block = Mouse.current != null && Mouse.current.rightButton.isPressed;

            if (TryGetMouseAim(out Vector2 aim)) _ownerAim = aim;
            input.Aim = _ownerAim;
            return input;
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

        // Teste automático (-botmove), por 30 s depois de abrir; depois para, para comparar posições finais nos logs.
        // Dono 0 persegue e ataca; os outros miram nele e erguem o escudo em janelas de 2 s.
        private static readonly bool BotMove = HasArg("-botmove");
        private static readonly bool LogPositions = BotMove || HasArg("-logpos");
        private const float BotSeconds = 30f;

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private MoveInput BotInput()
        {
            var input = new MoveInput { Aim = _ownerAim };
            if (Time.realtimeSinceStartup > BotSeconds) return input;

            uint tick = TimeManager.Tick;
            PlayerHealth other = null;
            foreach (PlayerHealth p in PlayerHealth.All)
                if (p != null && p.gameObject != gameObject) { other = p; break; }

            if (other != null)
            {
                Vector3 to = other.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) _ownerAim = new Vector2(to.x, to.z).normalized;
                input.Aim = _ownerAim;

                if (OwnerId % 2 == 0)
                {
                    // Atacante: chega perto e golpeia sempre que pode (o servidor recusa o que vier fora da cadência).
                    if (to.magnitude > 1.5f)
                    {
                        Vector3 local = Quaternion.Euler(0f, -IsoMath.CameraYaw, 0f) * to.normalized;
                        input.Move = new Vector2(local.x, local.z);
                    }
                    input.Attack = tick % 3 == 0;
                    input.Dodge = tick % 97 == 0;
                }
                else
                {
                    input.Block = (tick / 60) % 2 == 0;
                }
            }
            return input;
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
                AttackCooldownTicks = _attackCooldownTicks,
                ComboIndex = _comboIndex,
                TicksSinceAttack = _ticksSinceAttack,
            });
        }

        [Replicate]
        private void SimulateMove(MoveInput input, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            float delta = (float)TimeManager.TickDelta;
            CombatSettings combat = Combat;

            // Em outro cliente (nem dono nem servidor), o input dos próximos ticks ainda não chegou.
            // Repete movimento, mira e escudo por até 1 tick; esquiva e golpe nunca são adivinhados.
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
                    input.Block = recent && _lastTickedInput.Block;
                    input.Dodge = false;
                    input.Attack = false;
                }
            }

            // Contadores em ticks: fazem parte do estado reconciliado.
            if (_dodgeCooldownTicks > 0) _dodgeCooldownTicks--;
            if (_attackCooldownTicks > 0) _attackCooldownTicks--;
            if (_ticksSinceAttack < int.MaxValue / 2) _ticksSinceAttack++;

            if (_dead)
            {
                _blocking = false;
                _dodgeTicksLeft = 0;
                return; // morto: sem controle e sem colisão até renascer
            }

            // Mira: gira na hora para a direção pedida; inválida ou zero mantém a atual.
            Vector3 facing = transform.forward;
            Vector2 aim = DodgeRules.SanitizeAim(input.Aim, new Vector2(facing.x, facing.z));
            if (aim.sqrMagnitude > 0.5f)
                transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.y), Vector3.up);

            bool dodging = _dodgeTicksLeft > 0;
            _blocking = input.Block && !dodging;

            if (input.Dodge && !_blocking && DodgeRules.CanStart(_dodgeTicksLeft, _dodgeCooldownTicks))
            {
                _dodgeDirection = DodgeRules.Direction(input.Move, transform.forward);
                _dodgeTicksLeft = DodgeRules.DurationTicks(delta);
                _dodgeCooldownTicks = DodgeRules.CooldownTicks(delta);
                dodging = true;
            }

            if (input.Attack && CombatRules.CanAttack(_attackCooldownTicks, _blocking, dodging, _dead))
                StartSwing(combat, delta, state);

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
                if (_blocking) horizontal *= combat.BlockSpeedMultiplier;
            }

            _verticalVelocity = PlayerMovement.NextVerticalVelocity(
                _verticalVelocity, _controller.isGrounded, Physics.gravity.y, delta);

            Vector3 velocity = horizontal;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * delta);
        }

        private void StartSwing(CombatSettings combat, float delta, ReplicateState state)
        {
            int resetTicks = DodgeRules.SecondsToTicks(combat.ComboResetSeconds, delta);
            _comboIndex = CombatRules.NextComboIndex(_comboIndex, _ticksSinceAttack, resetTicks, combat.ComboLength);
            _attackCooldownTicks = DodgeRules.SecondsToTicks(combat.SwingIntervalSeconds, delta);
            _ticksSinceAttack = 0;

            // Replays de reconciliação refazem o golpe só para acertar a cadência: nada de efeito nem dano de novo.
            if (state.ContainsReplayed()) return;

            if (IsServerStarted)
            {
                ServerResolveHit(combat);
                ObserversSwung(_comboIndex);
            }
            else if (IsOwner)
            {
                Swung?.Invoke(_comboIndex); // efeito na hora para quem golpeou
            }
        }

        /// <summary>Acerto calculado só no servidor, pela área do golpe (nunca pela malha do modelo).</summary>
        [Server]
        private void ServerResolveHit(CombatSettings combat)
        {
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            foreach (PlayerHealth target in PlayerHealth.All.ToArray())
            {
                if (target == null || target.gameObject == gameObject || target.IsDead) continue;
                Vector3 targetPos = target.transform.position;
                if (!CombatRules.IsInSwingArea(origin, forward, targetPos, combat.SwordRange, combat.SwordArcDegrees))
                    continue;

                int damage = CombatRules.DamageAfterBlock(combat.SwordDamage, target.Motor.IsBlocking,
                    targetPos, target.transform.forward, origin, combat.BlockFrontalAngle, combat.BlockReduction);
                target.ServerTakeDamage(damage, _health, SwordName);
            }
        }

        [ObserversRpc(ExcludeOwner = true, RunLocally = true)]
        private void ObserversSwung(int comboIndex) => Swung?.Invoke(comboIndex);

        [Reconcile]
        private void ApplyServerState(MoveState state, Channel channel = Channel.Unreliable)
        {
            _verticalVelocity = state.VerticalVelocity;
            _dodgeDirection = state.DodgeDirection;
            _dodgeTicksLeft = state.DodgeTicksLeft;
            _dodgeCooldownTicks = state.DodgeCooldownTicks;
            _attackCooldownTicks = state.AttackCooldownTicks;
            _comboIndex = state.ComboIndex;
            _ticksSinceAttack = state.TicksSinceAttack;

            // O CharacterController guarda a posição física à parte: desligar antes de mover o Transform.
            _controller.enabled = false;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            _controller.enabled = true;
        }
    }
}
