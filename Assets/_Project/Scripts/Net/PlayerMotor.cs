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
            /// <summary>Direção de movimento no plano XZ do mundo (x = X, y = Z), módulo até 1. O cliente converte o WASD.</summary>
            public Vector2 Move;
            /// <summary>Direção da mira no plano XZ do mundo (x = X, y = Z). Zero mantém a mira atual.</summary>
            public Vector2 Aim;
            /// <summary>Espaço apertado neste tick.</summary>
            public bool Dodge;
            /// <summary>Botão esquerdo apertado neste tick.</summary>
            public bool Attack;
            /// <summary>Botão direito segurado.</summary>
            public bool Block;
            /// <summary>Troca de arma pedida neste tick: 0 = nenhuma, 1 = espada e escudo, 2 = cajado.</summary>
            public byte WeaponRequest;
            /// <summary>Magia pedida neste tick (Q/E/R).</summary>
            public Spell Spell;
            /// <summary>Distância até o ponto do chão sob o cursor (alvo da bola de fogo).</summary>
            public float AimDistance;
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
            public Weapon Weapon;
            public int SwitchTicksLeft;
            public int StaffCooldownTicks;
            public int FireballCooldownTicks;
            public int FrostCooldownTicks;
            public int HealCooldownTicks;
            public int SlowTicksLeft;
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
        private Weapon _weapon = Weapon.SwordAndShield;
        private int _switchTicksLeft;
        private int _staffCooldownTicks;
        private int _fireballCooldownTicks;
        private int _frostCooldownTicks;
        private int _healCooldownTicks;
        private int _slowTicksLeft;
        private PlayerMagic _magic;
        private MoveInput _lastTickedInput;

        // Só no dono: mira mantida quando o mouse não dá um ponto válido, e cliques/teclas acumulados entre ticks.
        private Vector2 _ownerAim;
        private float _ownerAimDistance = 12f;
        private bool _dodgeQueued;
        private bool _attackQueued;
        private byte _weaponQueued;
        private Spell _spellQueued;

        public CombatSettings Combat => _combat != null ? _combat : CombatSettings.Defaults;
        public Weapon CurrentWeapon => _weapon;
        public bool IsSwitchingWeapon => _switchTicksLeft > 0;
        public bool IsSlowed => _slowTicksLeft > 0;

        /// <summary>Recarga restante de uma magia, em segundos (HUD).</summary>
        public float SpellCooldownSeconds(Spell spell) => TicksToSeconds(spell switch
        {
            Spell.Fireball => _fireballCooldownTicks,
            Spell.Frost => _frostCooldownTicks,
            Spell.Heal => _healCooldownTicks,
            _ => 0,
        });

        private float TicksToSeconds(int ticks) => TimeManager != null ? ticks * (float)TimeManager.TickDelta : 0f;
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
            _magic = GetComponent<PlayerMagic>();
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

            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) _weaponQueued = 1;
            if (kb.digit2Key.wasPressedThisFrame) _weaponQueued = 2;
            if (kb.qKey.wasPressedThisFrame) _spellQueued = Spell.Fireball;
            if (kb.eKey.wasPressedThisFrame) _spellQueued = Spell.Frost;
            if (kb.rKey.wasPressedThisFrame) _spellQueued = Spell.Heal;
        }

        protected override void TimeManager_OnTick() => SimulateMove(BuildInput());

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
            if (LogPositions && TimeManager.Tick % 30 == 0)
            {
                Vector3 p = transform.position;
                string floor = DungeonRuntime.Current == null ? "-" : DungeonRuntime.Current.IsWalkable(p) ? "ok" : "FORA";
                Debug.Log($"[Pos] dono={OwnerId} pos={p.x:F2},{p.z:F2} giro={transform.eulerAngles.y:F0} servidor={IsServerStarted} andar={floor}");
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

            var input = new MoveInput
            {
                Dodge = _dodgeQueued, Attack = _attackQueued, WeaponRequest = _weaponQueued, Spell = _spellQueued,
            };
            _dodgeQueued = false;
            _attackQueued = false;
            _weaponQueued = 0;
            _spellQueued = Spell.None;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                var screen = new Vector2(
                    (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                    (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
                // WASD relativo à tela, convertido com o giro atual da câmera; o servidor recebe a direção no mundo.
                Vector3 world = IsoMath.ScreenToWorld(screen, IsoMath.ViewYaw);
                input.Move = new Vector2(world.x, world.z);
            }
            input.Block = Mouse.current != null && Mouse.current.rightButton.isPressed;

            if (TryGetMouseAim(out Vector2 aim, out float aimDistance))
            {
                _ownerAim = aim;
                _ownerAimDistance = aimDistance;
            }
            input.Aim = _ownerAim;
            input.AimDistance = _ownerAimDistance;
            return input;
        }

        /// <summary>Direção do personagem até o ponto do chão sob o cursor (plano na altura dos pés).</summary>
        private bool TryGetMouseAim(out Vector2 aim, out float distanceToPoint)
        {
            aim = default;
            distanceToPoint = 0f;
            Camera cam = Camera.main;
            Mouse mouse = Mouse.current;
            if (cam == null || mouse == null) return false;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (!ground.Raycast(ray, out float distance)) return false;

            Vector3 toPoint = ray.GetPoint(distance) - transform.position;
            aim = new Vector2(toPoint.x, toPoint.z);
            if (aim.sqrMagnitude < 0.01f) return false; // cursor em cima do personagem: mantém a mira
            distanceToPoint = aim.magnitude;
            aim.Normalize();
            return true;
        }

        // Teste automático (-botmove), por 80 s depois de abrir; depois para, para comparar posições finais nos logs.
        // Os dois bots andam da Entrada até a sala de Combate pelo corredor (caminho tirado do layout) e lutam com o
        // esqueleto mais próximo. Dono par: cajado, fica a 4,5–7 m, atira e tenta Q/E/R a cada 20 ticks.
        // Dono ímpar: espada, chega perto, golpeia e levanta o escudo quando o esqueleto prepara o golpe.
        private static readonly bool BotMove = HasArg("-botmove");
        private static readonly bool LogPositions = BotMove || HasArg("-logpos");
        private const float BotSeconds = 80f;

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private readonly System.Collections.Generic.List<Vector3> _botPath = new();
        private int _botWaypoint;

        private MoveInput BotInput()
        {
            var input = new MoveInput { Aim = _ownerAim };
            if (Time.realtimeSinceStartup > BotSeconds) return input;

            uint tick = TimeManager.Tick;
            bool staff = OwnerId % 2 == 0;
            input.WeaponRequest = (byte)(tick % 150 == 0 ? (staff ? 2 : 1) : 0);
            if (_dead)
            {
                _botWaypoint = 0; // renasce na Entrada e refaz o caminho
                return input;
            }

            DungeonLayout layout = DungeonRuntime.Current;
            if (layout == null) return input;
            int combat = layout.IndexOf(RoomType.Combat);
            if (_botPath.Count == 0) BuildBotPath(layout, combat);

            Vector3 pos = transform.position;
            bool inCombat = layout.Rooms[combat].Rect.Contains(RoomCatalog.WorldToCell(pos));
            Monster target = NearestMonster(pos);
            float distance = target != null ? Flat(target.transform.position - pos).magnitude : float.MaxValue;

            if (target == null || (!inCombat && distance > 8f))
            {
                // Segue o caminho até a sala de Combate (e espera lá dentro).
                if (_botWaypoint < _botPath.Count && Flat(_botPath[_botWaypoint] - pos).magnitude < 0.6f) _botWaypoint++;
                Vector3 goal = _botPath[Mathf.Min(_botWaypoint, _botPath.Count - 1)];
                Vector3 to = Flat(goal - pos);
                if (to.magnitude > 0.3f)
                {
                    Vector3 dir = to.normalized;
                    input.Move = new Vector2(dir.x, dir.z);
                    _ownerAim = input.Move;
                }
                input.Aim = _ownerAim;
                return input;
            }

            Vector3 toTarget = Flat(target.transform.position - pos);
            Vector3 aim = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : transform.forward;
            _ownerAim = new Vector2(aim.x, aim.z);
            input.Aim = _ownerAim;
            input.AimDistance = distance;

            if (staff)
            {
                if (distance > 7f) input.Move = _ownerAim;
                else if (distance < 4.5f) input.Move = -_ownerAim;
                input.Attack = tick % 3 == 0;
                if (tick % 20 == 0) input.Spell = (Spell)(1 + (tick / 20) % 3);
            }
            else
            {
                input.Block = target.IsWindingUp && distance < 3.5f;
                if (distance > 1.4f && !input.Block) input.Move = _ownerAim;
                input.Attack = !input.Block && distance < 2.2f && tick % 5 == 0;
            }
            return input;
        }

        /// <summary>Caminho da Entrada até dentro da sala de Combate: porta, corredor, porta, uma célula para dentro.</summary>
        private void BuildBotPath(DungeonLayout layout, int combat)
        {
            _botPath.Clear();
            foreach (Corridor c in layout.Corridors)
            {
                if (c.To != combat) continue;
                PlacedRoom from = layout.Rooms[c.From];
                PlacedRoom to = layout.Rooms[c.To];
                Vector2Int door = from.SocketCell(c.FromSocket);
                _botPath.Add(RoomCatalog.CellCenter(door.x, door.y));
                foreach (Vector2Int cell in c.Cells) _botPath.Add(RoomCatalog.CellCenter(cell.x, cell.y));
                Vector2Int inDoor = to.SocketCell(c.ToSocket);
                Vector2Int step = c.Direction.Offset();
                _botPath.Add(RoomCatalog.CellCenter(inDoor.x, inDoor.y));
                _botPath.Add(RoomCatalog.CellCenter(inDoor.x + step.x, inDoor.y + step.y));
                break;
            }
            if (_botPath.Count == 0) _botPath.Add(transform.position);
        }

        private static Monster NearestMonster(Vector3 pos)
        {
            Monster best = null;
            float bestSqr = 14f * 14f;
            foreach (Monster m in Monster.All)
            {
                if (m == null || m.IsDead) continue;
                float sqr = Flat(m.transform.position - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = m;
                }
            }
            return best;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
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
                Weapon = _weapon,
                SwitchTicksLeft = _switchTicksLeft,
                StaffCooldownTicks = _staffCooldownTicks,
                FireballCooldownTicks = _fireballCooldownTicks,
                FrostCooldownTicks = _frostCooldownTicks,
                HealCooldownTicks = _healCooldownTicks,
                SlowTicksLeft = _slowTicksLeft,
            });
        }

        /// <summary>Lentidão da rajada de gelo, aplicada pelo servidor. Vai ao dono pelo reconcile.</summary>
        [Server]
        internal void ServerApplySlow(float seconds)
        {
            int ticks = DodgeRules.SecondsToTicks(seconds, (float)TimeManager.TickDelta);
            if (ticks > _slowTicksLeft) _slowTicksLeft = ticks;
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
                    input.Spell = Spell.None;
                    input.WeaponRequest = 0;
                }
            }

            // Contadores em ticks: fazem parte do estado reconciliado.
            if (_dodgeCooldownTicks > 0) _dodgeCooldownTicks--;
            if (_attackCooldownTicks > 0) _attackCooldownTicks--;
            if (_ticksSinceAttack < int.MaxValue / 2) _ticksSinceAttack++;
            if (_switchTicksLeft > 0) _switchTicksLeft--;
            if (_staffCooldownTicks > 0) _staffCooldownTicks--;
            if (_fireballCooldownTicks > 0) _fireballCooldownTicks--;
            if (_frostCooldownTicks > 0) _frostCooldownTicks--;
            if (_healCooldownTicks > 0) _healCooldownTicks--;
            if (_slowTicksLeft > 0) _slowTicksLeft--;

            if (_dead)
            {
                _blocking = false;
                _dodgeTicksLeft = 0;
                return; // morto: sem controle e sem colisão até renascer
            }

            MagicSettings magic = _magic != null ? _magic.Settings : MagicSettings.Defaults;

            // Troca de arma: leva um tempo, durante o qual não golpeia, não bloqueia e não lança magia.
            if (input.WeaponRequest == 1 || input.WeaponRequest == 2)
            {
                var requested = (Weapon)(input.WeaponRequest - 1);
                if (requested != _weapon)
                {
                    _weapon = requested;
                    _switchTicksLeft = DodgeRules.SecondsToTicks(magic.WeaponSwitchSeconds, delta);
                }
            }
            bool switching = _switchTicksLeft > 0;

            // Mira: gira na hora para a direção pedida; inválida ou zero mantém a atual.
            Vector3 facing = transform.forward;
            Vector2 aim = DodgeRules.SanitizeAim(input.Aim, new Vector2(facing.x, facing.z));
            if (aim.sqrMagnitude > 0.5f)
                transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.y), Vector3.up);

            bool dodging = _dodgeTicksLeft > 0;
            _blocking = input.Block && !dodging && !switching && _weapon == Weapon.SwordAndShield;

            if (input.Dodge && !_blocking && DodgeRules.CanStart(_dodgeTicksLeft, _dodgeCooldownTicks))
            {
                _dodgeDirection = DodgeRules.Direction(input.Move, transform.forward);
                _dodgeTicksLeft = DodgeRules.DurationTicks(delta);
                _dodgeCooldownTicks = DodgeRules.CooldownTicks(delta);
                dodging = true;
            }

            if (input.Attack && !switching)
            {
                if (_weapon == Weapon.SwordAndShield)
                {
                    if (CombatRules.CanAttack(_attackCooldownTicks, _blocking, dodging, _dead))
                        StartSwing(combat, delta, state);
                }
                else if (_staffCooldownTicks <= 0 && !dodging)
                {
                    _staffCooldownTicks = DodgeRules.SecondsToTicks(magic.StaffIntervalSeconds, delta);
                    if (IsServerStarted && !state.ContainsReplayed() && _magic != null) _magic.ServerFireStaff();
                }
            }

            if (input.Spell != Spell.None)
                TryCast(input.Spell, input.AimDistance, switching || dodging, magic, delta, state);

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
                horizontal *= MagicRules.SlowMultiplier(_slowTicksLeft, magic.FrostSlow);
            }

            _verticalVelocity = PlayerMovement.NextVerticalVelocity(
                _verticalVelocity, _controller.isGrounded, Physics.gravity.y, delta);

            Vector3 velocity = horizontal;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * delta);
        }

        /// <summary>
        /// Magia: a recarga é prevista aqui (estado reconciliado). A mana é do servidor: o cliente usa o valor
        /// sincronizado para prever, e o servidor confere de novo; se recusar, o reconcile desfaz a recarga.
        /// </summary>
        private void TryCast(Spell spell, float aimDistance, bool busy, MagicSettings magic, float delta, ReplicateState state)
        {
            ref int cooldown = ref SpellCooldown(spell);
            float mana = _magic != null ? _magic.Mana : 0f;
            CastResult result = MagicRules.CanCast(spell, _weapon, _dead, busy, cooldown, mana, magic.ManaCost(spell));

            bool authoritative = IsServerStarted && !state.ContainsReplayed();
            if (result == CastResult.Ok)
            {
                cooldown = DodgeRules.SecondsToTicks(magic.CooldownSeconds(spell), delta);
                if (authoritative && (_magic == null || !_magic.ServerCast(spell, aimDistance)))
                {
                    cooldown = 0;
                    result = CastResult.NoMana;
                }
            }

            if (authoritative && result != CastResult.Ok && LogPositions)
                Debug.Log($"[Magia] recusada magia={spell} jogador={OwnerId} motivo={result}");
        }

        private int _noSpellCooldown;

        private ref int SpellCooldown(Spell spell)
        {
            switch (spell)
            {
                case Spell.Fireball: return ref _fireballCooldownTicks;
                case Spell.Frost: return ref _frostCooldownTicks;
                case Spell.Heal: return ref _healCooldownTicks;
                default:
                    _noSpellCooldown = 0;
                    return ref _noSpellCooldown;
            }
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
            foreach (ICombatant target in Combatants.Snapshot())
            {
                if (target == null || ReferenceEquals(target, _health) || target.IsDead) continue;
                Vector3 targetPos = target.transform.position;
                if (!CombatRules.IsInSwingArea(origin, forward, targetPos, combat.SwordRange, combat.SwordArcDegrees))
                    continue;

                int damage = CombatRules.DamageAfterBlock(combat.SwordDamage, target.IsBlocking,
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
            _weapon = state.Weapon;
            _switchTicksLeft = state.SwitchTicksLeft;
            _staffCooldownTicks = state.StaffCooldownTicks;
            _fireballCooldownTicks = state.FireballCooldownTicks;
            _frostCooldownTicks = state.FrostCooldownTicks;
            _healCooldownTicks = state.HealCooldownTicks;
            _slowTicksLeft = state.SlowTicksLeft;

            // O CharacterController guarda a posição física à parte: desligar antes de mover o Transform.
            _controller.enabled = false;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            _controller.enabled = true;
        }
    }
}
