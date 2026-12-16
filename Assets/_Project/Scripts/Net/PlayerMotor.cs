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
            /// <summary>Botão direito segurado: habilidade da arma (espada: bloqueio; cajado: Barreira provisória).</summary>
            public bool Block;
            /// <summary>Q neste tick: habilidade da armadura.</summary>
            public bool Armor;
            /// <summary>E neste tick: Relíquia.</summary>
            public bool Relic;
            /// <summary>Tecla 1–5 neste tick (0 = nenhuma): consumível da bolsa.</summary>
            public byte UseSlot;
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
            public int StaffCooldownTicks;
            public int SlowTicksLeft;
            public int ArmorCooldownTicks;
            public int ArmorActiveTicks;
            public int RelicCooldownTicks;
            public int RelicActiveTicks;
            public int ItemCooldownTicks;
            public EquipStats Stats;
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
        private int _staffCooldownTicks;
        private int _slowTicksLeft;
        private int _armorCooldownTicks;
        private int _armorActiveTicks;
        private int _relicCooldownTicks;
        private int _relicActiveTicks;
        private int _itemCooldownTicks;
        private EquipStats _stats = EquipStats.Default;
        private PlayerEquipment _equipment;
        private PlayerMagic _magic;
        private MoveInput _lastTickedInput;
        private readonly System.Collections.Generic.List<Vector3> _bodies = new();

        // Só no dono: mira mantida quando o mouse não dá um ponto válido, e cliques/teclas acumulados entre ticks.
        private Vector2 _ownerAim;
        private float _ownerAimDistance = 12f;
        private bool _dodgeQueued;
        private bool _attackQueued;
        private bool _armorQueued;
        private bool _relicQueued;
        private byte _slotQueued;

        /// <summary>Uma janela (inventário, saque) está usando o mouse: sem ataque, habilidades nem esquiva (andar continua).</summary>
        public static bool InputBlocked;

        public CombatSettings Combat => _combat != null ? _combat : CombatSettings.Defaults;
        public Weapon CurrentWeapon => _stats.Weapon;
        public EquipStats Stats => _stats;
        public bool IsSlowed => _slowTicksLeft > 0;

        /// <summary>Passos de Sombra ativo: monstros não escolhem este jogador como alvo.</summary>
        public bool IsHidden => _armorActiveTicks > 0 && _stats.ArmorAbility == ArmorAbility.PassosDeSombra && !_dead;
        /// <summary>Pele de Pedra ativa: recebe metade do dano.</summary>
        public float DamageTakenMultiplier =>
            _armorActiveTicks > 0 && _stats.ArmorAbility == ArmorAbility.PeleDePedra ? AbilityRules.StoneSkinDamageTaken : 1f;
        public bool ArmorActive => _armorActiveTicks > 0;
        public bool RelicActive => _relicActiveTicks > 0;
        public float ArmorCooldownSeconds => TicksToSeconds(_armorCooldownTicks);
        public float RelicCooldownSeconds => TicksToSeconds(_relicCooldownTicks);
        public float ItemCooldownSeconds => TicksToSeconds(_itemCooldownTicks);

        private float TicksToSeconds(int ticks) => TimeManager != null ? ticks * (float)TimeManager.TickDelta : 0f;
        /// <summary>Escudo erguido (vale em todos os clientes, pois o input é encaminhado).</summary>
        public bool IsBlocking => _blocking && !_dead;
        public bool IsDead => _dead;
        /// <summary>Esquivando agora (animação).</summary>
        public bool IsDodging => _dodgeTicksLeft > 0;
        /// <summary>Recarga restante da esquiva, em segundos (para HUD no futuro).</summary>
        public float DodgeCooldownSeconds => TicksToSeconds(_dodgeCooldownTicks);

        /// <summary>Um golpe começou (índice do combo). No dono vem da predição; nos outros, do servidor.</summary>
        public event Action<int> Swung;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<PlayerHealth>();
            _magic = GetComponent<PlayerMagic>();
            _equipment = GetComponent<PlayerEquipment>();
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
            if (!IsOwner || InputBlocked) return;
            // Um toque rápido pode cair entre dois ticks: guarda até o próximo tick.
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) _dodgeQueued = true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) _attackQueued = true;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.qKey.wasPressedThisFrame) _armorQueued = true;
            if (kb.eKey.wasPressedThisFrame) _relicQueued = true;
            if (kb.digit1Key.wasPressedThisFrame) _slotQueued = 1;
            if (kb.digit2Key.wasPressedThisFrame) _slotQueued = 2;
            if (kb.digit3Key.wasPressedThisFrame) _slotQueued = 3;
            if (kb.digit4Key.wasPressedThisFrame) _slotQueued = 4;
            if (kb.digit5Key.wasPressedThisFrame) _slotQueued = 5;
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
                Dodge = _dodgeQueued, Attack = _attackQueued, Armor = _armorQueued, Relic = _relicQueued, UseSlot = _slotQueued,
            };
            _dodgeQueued = false;
            _attackQueued = false;
            _armorQueued = false;
            _relicQueued = false;
            _slotQueued = 0;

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
            input.Block = !InputBlocked && Mouse.current != null && Mouse.current.rightButton.isPressed;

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

        // Teste automático (-botmove): o PlayerBot joga uma partida inteira gerando input como um jogador.
        private static readonly bool BotMove = HasArg("-botmove");
        private static readonly bool LogPositions = BotMove || HasArg("-logpos");

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private PlayerBot _bot;

        private MoveInput BotInput()
        {
            _bot ??= new PlayerBot(this);
            return _bot.Next(TimeManager.Tick);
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
                StaffCooldownTicks = _staffCooldownTicks,
                SlowTicksLeft = _slowTicksLeft,
                ArmorCooldownTicks = _armorCooldownTicks,
                ArmorActiveTicks = _armorActiveTicks,
                RelicCooldownTicks = _relicCooldownTicks,
                RelicActiveTicks = _relicActiveTicks,
                ItemCooldownTicks = _itemCooldownTicks,
                Stats = _stats,
            });
        }

        /// <summary>Equipamento mudou (servidor). Vai a todos pelo reconcile.</summary>
        [Server]
        internal void ServerSetEquipStats(EquipStats stats) => _stats = stats;

        /// <summary>Partida nova: zera recargas e efeitos das habilidades.</summary>
        [Server]
        internal void ServerResetAbilities()
        {
            _armorCooldownTicks = _armorActiveTicks = _relicCooldownTicks = _relicActiveTicks = _itemCooldownTicks = 0;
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
                    input.Armor = false;
                    input.Relic = false;
                    input.UseSlot = 0;
                }
            }

            // Contadores em ticks: fazem parte do estado reconciliado.
            if (_dodgeCooldownTicks > 0) _dodgeCooldownTicks--;
            if (_attackCooldownTicks > 0) _attackCooldownTicks--;
            if (_ticksSinceAttack < int.MaxValue / 2) _ticksSinceAttack++;
            if (_staffCooldownTicks > 0) _staffCooldownTicks--;
            if (_slowTicksLeft > 0) _slowTicksLeft--;
            if (_armorCooldownTicks > 0) _armorCooldownTicks--;
            if (_armorActiveTicks > 0) _armorActiveTicks--;
            if (_relicCooldownTicks > 0) _relicCooldownTicks--;
            if (_relicActiveTicks > 0) _relicActiveTicks--;
            if (_itemCooldownTicks > 0) _itemCooldownTicks--;

            if (_dead)
            {
                _blocking = false;
                _dodgeTicksLeft = 0;
                _armorActiveTicks = 0;
                return; // morto: sem controle e sem colisão até renascer
            }

            MagicSettings magic = _magic != null ? _magic.Settings : MagicSettings.Defaults;
            Weapon weapon = _stats.Weapon;
            bool authoritative = IsServerStarted && !state.ContainsReplayed();

            // Mira: gira na hora para a direção pedida; inválida ou zero mantém a atual.
            Vector3 facing = transform.forward;
            Vector2 aim = DodgeRules.SanitizeAim(input.Aim, new Vector2(facing.x, facing.z));
            if (aim.sqrMagnitude > 0.5f)
                transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.y), Vector3.up);

            bool dodging = _dodgeTicksLeft > 0;
            // Direito: habilidade da arma. Espada: bloqueio. Cajado: Barreira (provisória, mesmo efeito frontal).
            _blocking = input.Block && !dodging && !_stats.Unarmed; // de mão vazia não bloqueia

            // Espaço: esquiva das botas (sem botas, sem esquiva). Botas melhores recarregam mais rápido.
            if (input.Dodge && _stats.HasBoots && !_blocking && DodgeRules.CanStart(_dodgeTicksLeft, _dodgeCooldownTicks))
            {
                _dodgeDirection = DodgeRules.Direction(input.Move, transform.forward);
                _dodgeTicksLeft = DodgeRules.DurationTicks(delta);
                _dodgeCooldownTicks = AbilityRules.DodgeCooldownTicks(DodgeRules.CooldownTicks(delta), _stats.BootsMultiplier);
                dodging = true;
            }

            if (input.Armor) TryArmor(delta, authoritative);
            if (input.Relic) TryRelic(delta);
            if (input.UseSlot >= 1 && input.UseSlot <= 5 && _itemCooldownTicks <= 0 && !dodging)
            {
                _itemCooldownTicks = DodgeRules.SecondsToTicks(AbilityRules.ItemCooldown, delta);
                // Quem tem o item é o servidor: se não tinha, a recarga volta a zero no próximo reconcile.
                if (authoritative && (_equipment == null || !_equipment.ServerUseBag(input.UseSlot - 1, input.AimDistance)))
                    _itemCooldownTicks = 0;
            }

            if (input.Attack)
            {
                if (weapon == Weapon.SwordAndShield)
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
                horizontal *= _stats.MoveMultiplier > 0f ? _stats.MoveMultiplier : 1f;
                if (IsHidden) horizontal *= AbilityRules.ShadowStepsSpeed;
                horizontal *= MagicRules.SlowMultiplier(_slowTicksLeft, magic.FrostSlow);
            }

            _verticalVelocity = PlayerMovement.NextVerticalVelocity(
                _verticalVelocity, _controller.isGrounded, Physics.gravity.y, delta);

            Vector3 velocity = horizontal;
            velocity.y = _verticalVelocity;
            Vector3 step = velocity * delta;
            // Esqueletos vivos são sólidos para o jogador (sem colisor físico, ver BodyRules).
            _bodies.Clear();
            foreach (Monster m in Monster.All)
                if (m != null && !m.IsDead) _bodies.Add(m.transform.position);
            if (_bodies.Count > 0) step = BodyRules.Clip(transform.position, step, _bodies, BodyRules.ContactDistance);
            _controller.Move(step);
        }

        /// <summary>Q: habilidade da armadura (recarga prevista; o efeito no mundo, como o Grito, só no servidor).</summary>
        private void TryArmor(float delta, bool authoritative)
        {
            ArmorAbility a = _stats.ArmorAbility;
            if (a == ArmorAbility.Nenhuma || _armorCooldownTicks > 0) return;
            _armorCooldownTicks = DodgeRules.SecondsToTicks(AbilityRules.ArmorCooldown(a), delta);
            _armorActiveTicks = DodgeRules.SecondsToTicks(AbilityRules.ArmorDuration(a, _stats.ArmorMultiplier), delta);
            if (!authoritative) return;
            if (a == ArmorAbility.Grito)
            {
                float slow = AbilityRules.ShoutSlowSeconds * _stats.ArmorMultiplier;
                foreach (ICombatant target in Combatants.Snapshot())
                {
                    if (target == null || target.IsDead || target.Team == Teams.Players) continue;
                    if ((target.transform.position - transform.position).sqrMagnitude > AbilityRules.ShoutRadius * AbilityRules.ShoutRadius) continue;
                    target.ServerApplySlow(slow);
                }
            }
            Debug.Log($"[Habilidade] armadura={a} jogador={OwnerId}");
            TelemetryLog.Write("ability", "jogador", OwnerId, "tecla", "Q", "habilidade", a.ToString());
            ObserversAbility(0, (byte)a);
        }

        /// <summary>E: Relíquia. Efeito visual no cliente (lanterna, sino); a duração vai no estado.</summary>
        private void TryRelic(float delta)
        {
            RelicAbility r = _stats.RelicAbility;
            if (r == RelicAbility.Nenhuma || _relicCooldownTicks > 0) return;
            _relicCooldownTicks = DodgeRules.SecondsToTicks(AbilityRules.RelicCooldown(r), delta);
            _relicActiveTicks = DodgeRules.SecondsToTicks(AbilityRules.RelicDuration(r, _stats.RelicMultiplier), delta);
            if (IsServerStarted)
            {
                TelemetryLog.Write("ability", "jogador", OwnerId, "tecla", "E", "habilidade", r.ToString());
                if (LogPositions) Debug.Log($"[Habilidade] reliquia={r} jogador={OwnerId}");
            }
        }

        /// <summary>Habilidade usada (0 = armadura, 1 = relíquia): efeito na tela de todos.</summary>
        public event Action<int, byte> AbilityUsed;

        [ObserversRpc(RunLocally = true)]
        private void ObserversAbility(int kind, byte ability) => AbilityUsed?.Invoke(kind, ability);

        private void UnusedTryCast(Spell spell, float aimDistance, bool busy, MagicSettings magic, float delta, ReplicateState state)
        {
            ref int cooldown = ref SpellCooldown(spell);
            float mana = _magic != null ? _magic.Mana : 0f;
            CastResult result = MagicRules.CanCast(spell, _stats.Weapon, _dead, busy, cooldown, mana, magic.ManaCost(spell));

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
                if (!CombatRules.IsInSwingArea(origin, forward, targetPos, combat.SwordRange, combat.SwordArcDegrees, Combatants.RadiusOf(target)))
                    continue;

                int baseDamage = Mathf.RoundToInt(combat.SwordDamage * (_stats.WeaponMultiplier > 0f ? _stats.WeaponMultiplier : 1f));
                int damage = CombatRules.DamageAfterBlock(baseDamage, target.IsBlocking,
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
            _staffCooldownTicks = state.StaffCooldownTicks;
            _slowTicksLeft = state.SlowTicksLeft;
            _armorCooldownTicks = state.ArmorCooldownTicks;
            _armorActiveTicks = state.ArmorActiveTicks;
            _relicCooldownTicks = state.RelicCooldownTicks;
            _relicActiveTicks = state.RelicActiveTicks;
            _itemCooldownTicks = state.ItemCooldownTicks;
            _stats = state.Stats;

            // O CharacterController guarda a posição física à parte: desligar antes de mover o Transform.
            _controller.enabled = false;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            _controller.enabled = true;
        }
    }
}
