using System.IO;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;

namespace UnityARPG.Combat
{
    public enum AttackPhase { Idle, Windup, Active, Recovery, Charging }
    public enum AttackKind { None, Light, Heavy, ChargedHeavy, Pursuit, Breaker, Sheathe, DrawSlash, Iai }

    [DefaultExecutionOrder(-60)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader))]
    public sealed class PlayerAttackController : MonoBehaviour
    {
        [SerializeField] private AttackDefinition lightAttack;
        [SerializeField] private AttackDefinition secondLightAttack;
        [SerializeField] private AttackDefinition thirdLightAttack;
        [SerializeField] private AttackDefinition fourthLightAttack;
        [SerializeField] private AttackDefinition heavyAttack;
        [SerializeField] private AttackDefinition chargedHeavyAttack;
        [SerializeField] private AttackDefinition pursuitAttack;
        [SerializeField] private AttackDefinition breakerAttack;
        [SerializeField] private AttackDefinition drawSlash;
        [SerializeField] private AttackDefinition iaiSlash;
        [SerializeField, Min(0.01f)] private float fullChargeDuration = 0.75f;
        [SerializeField, Min(0.01f)] private float inputBufferDuration = 0.2f;
        [SerializeField, Min(0)] private float comboContinuationWindow = 0.35f;
        [SerializeField, Min(0)] private float dodgeContinuationWindow = 1;
        [SerializeField, HideInInspector] private bool dodgeContinuationConfigured;
        [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask obstructionMask;
        private readonly MeleeHitCollector hits = new();
        public ulong AttackSequence => hits.Sequence;
        public double LastHitTime => hits.LastHitTime;
        private PlayerInputReader input;
        private PlayerMotor motor;
        private CharacterController body;
        private PlayerHitReaction hitReaction;
        private DamageReceiver receiver;
        private PlayerDodgeController dodge;
        private float elapsed;
        private AttackKind bufferedAttack;
        private float bufferedUntil;
        private float chargeElapsed;
        private int dodgeCancelFrame = -1;
        private int defenseRevision;
        private readonly AttackChordResolver chords = new();
        private TechniqueWindow techniques;
        public AttackKind AvailableTechnique => techniques?.Available ?? AttackKind.None;
        internal bool SheatheInput => chordHandler == techniques && techniques?.Available == AttackKind.Sheathe;
        internal float SheatheChordMs => Snapshot.Spirit.SheatheChordMs;
        public float CurrentChordWindowMs => SheatheInput ? SheatheChordMs : ChordWindowMs;
        private double lightStartedAt;
        private int lightBindingRevision;
        internal bool OriginalLightHeld => input.LightAttackHeld && lightBindingRevision == input.BindingRevision
            && input.LightPressedAt == lightStartedAt;
        private IAttackChordHandler chordHandler;
        private static CombatConfigLoader configLoader;
        internal CombatConfigSnapshot Snapshot { get; private set; }
        public string ConfigVersion => Snapshot.Version;
        public PlayerHealing Healing { get; private set; }
        public PlayerStamina Stamina { get; private set; }
        public FightingSpirit Spirit { get; private set; }
        public KatanaStance Stance { get; private set; }
        public IaiCounter Iai { get; private set; }
        private bool GroundControl => body != null && body.enabled && body.isGrounded && motor != null && motor.enabled;
        private bool CanOfferSheathe => CurrentKind == AttackKind.Light && drawSlash != null;
        public PlayerDefense Defense { get; private set; }
        public MeleeExchange Exchange { get; private set; }
        internal MeleeHitCollector Strikes => hits;
        public ExecutionAction Execution => Exchange ? Exchange.Execution : null;
        public bool IsExecuting => Execution?.Active == true;
        internal Enemy.BossGrab Grab => Exchange ? Exchange.Grab : null;
        public bool IsGrabbed => Grab?.Active == true;
        public bool CanExecute => isActiveAndEnabled && Exchange && Exchange.isActiveAndEnabled
            && Execution != null && !IsExecuting && !IsGrabbed && !IsAttacking && !Healing.Active && !Stance.Active
            && !Defense.IsGuarding && !Defense.IsParrying && (!dodge || !dodge.IsDodging)
            && GroundControl && PlayerActionRules.ControlBlock(input, hitReaction) == ActionBlockReason.None
            && Execution.CanBegin();
        public bool UsedConfigFallback { get; private set; }
        public int ChordWindowMs => Snapshot.Attacks.ChordWindowMs;
        public bool HasPendingChord => chords.IsPending;
        public IAttackChordHandler ChordHandler
        {
            get => chordHandler;
            set
            {
                if (!ReferenceEquals(chordHandler, value)) chords.Clear();
                chordHandler = value;
            }
        }

        public AttackPhase Phase { get; private set; }
        public AttackKind CurrentKind { get; private set; }
        public bool IsAttacking => isActiveAndEnabled && Phase != AttackPhase.Idle;
        public int CurrentAttackIndex { get; private set; } = -1;
        public ComboContext Combo { get; } = new();
        public bool HasLightCombo => secondLightAttack != null && thirdLightAttack != null;
        public int LightAttackCount => fourthLightAttack != null ? 4 : HasLightCombo ? 3 : 1;
        public bool HasBufferedLight => bufferedAttack == AttackKind.Light;
        public AttackKind BufferedAttack => bufferedAttack;
        public AttackDefinition HeavyDefinition => heavyAttack;
        public AttackDefinition ChargedHeavyDefinition => chargedHeavyAttack;
        public bool IsCharging => Phase == AttackPhase.Charging;
        public float FullChargeDuration => fullChargeDuration;
        private float DefaultDodgeContinuation => Mathf.Max(0, float.IsFinite(dodgeContinuationWindow)
            ? dodgeContinuationWindow : 1);
        public float ComboContinuationWindow => Snapshot?.Dodge?.ComboContinuationWindow ?? comboContinuationWindow;
        public float DodgeContinuationWindow => Snapshot?.Dodge?.DodgeContinuationWindow ?? DefaultDodgeContinuation;
        public float ChargeElapsed => chargeElapsed;
        public float ChargeProgress => Mathf.Clamp01(chargeElapsed / fullChargeDuration);
        public float ReleasedChargeProgress { get; private set; }
        public float Elapsed => elapsed;
        internal float WindupStep { get; private set; }
        private float stepFraction;
        internal float ForwardStep => stepFraction <= 0 ? 0 : stepFraction *
            (Iai.Active ? Iai.StepDistance : Snapshot.Attacks.ResolveStep(CurrentKind, CurrentAttackIndex));

        // 前摇末尾蹬地，生效段内收步。按曲线差分积分，大帧跨段不会重复补位。
        private float StepProgress(float time)
        {
            if (Iai.Active)
            {
                var run = Mathf.Clamp01((time - Timing.Windup) / Timing.Active);
                return Iai.Level == 3 ? 1 - (1 - run) * (1 - run) : run;
            }
            var thrust = CurrentKind is AttackKind.Heavy or AttackKind.ChargedHeavy;
            var lead = Mathf.Min(Timing.Windup * 0.32f, thrust ? 0.105f : 0.055f);
            var finish = CurrentKind == AttackKind.Pursuit ? Timing.ActiveEnd : Timing.Windup + Timing.Active * 0.6f;
            var t = Mathf.InverseLerp(Timing.Windup - lead, finish, time);
            return Mathf.SmoothStep(0, 1, t);
        }
        public AttackTiming Timing { get; private set; }
        public bool CanCancelIntoDodge => IsAttacking && Phase == AttackPhase.Recovery
            && dodgeCancelFrame == Time.frameCount && Timing.IsDodgeCancelWindow(elapsed);
        public AttackDefinition Definition => CurrentKind switch
        {
            AttackKind.ChargedHeavy => chargedHeavyAttack,
            AttackKind.Heavy => heavyAttack,
            AttackKind.Pursuit => pursuitAttack,
            AttackKind.Breaker => breakerAttack,
            AttackKind.DrawSlash => drawSlash,
            AttackKind.Iai => iaiSlash,
            _ => CurrentAttackIndex < 0 ? lightAttack : GetLightAttack(CurrentAttackIndex)
        };
        public float PhaseProgress => Phase switch
        {
            AttackPhase.Windup => Mathf.Clamp01(elapsed / Timing.Windup),
            AttackPhase.Active => Mathf.Clamp01((elapsed - Timing.Windup) / Timing.Active),
            AttackPhase.Recovery => Mathf.Clamp01((elapsed - Timing.ActiveEnd) / Timing.Recovery),
            _ => 0
        };

        public AttackDefinition GetLightAttack(int index) => index switch
        {
            0 => lightAttack,
            1 => secondLightAttack,
            2 => thirdLightAttack,
            3 => fourthLightAttack,
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetConfigLoader() => configLoader = null;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            motor = GetComponent<PlayerMotor>();
            body = GetComponent<CharacterController>();
            hitReaction = GetComponent<PlayerHitReaction>();
            receiver = GetComponent<DamageReceiver>();
            dodge = GetComponent<PlayerDodgeController>();
            // 当前单玩家场景在闪避和敌人 Awake 前建立本局快照。
            configLoader ??= new CombatConfigLoader(Path.Combine(Application.streamingAssetsPath, "Config"));
            Snapshot = configLoader.Load(dodge, out var fallback);
            Healing = new PlayerHealing(receiver != null ? receiver.Health : null, Snapshot.Healing);
            Stamina = new PlayerStamina(Snapshot.Player);
            Spirit = new FightingSpirit(Snapshot.Spirit);
            Stance = new KatanaStance(Snapshot.Spirit, Stamina);
            Iai = new IaiCounter(Snapshot.Spirit.Iai);
            hits.ContactAccepted += Spirit.OnContact;
            hits.ContactAccepted += Combo.ConfirmPursuit;
            techniques = new TechniqueWindow(Snapshot.Spirit);
            if (pursuitAttack != null && breakerAttack != null) ChordHandler = techniques;
            Defense = new PlayerDefense(Snapshot.Defense, Stamina, Combo, Spirit, techniques);
            Exchange = GetComponent<MeleeExchange>();
            if (Exchange == null) Exchange = gameObject.AddComponent<MeleeExchange>();
            if (receiver != null)
            {
                receiver.Health.Reset += Stamina.Reset;
                receiver.Health.Reset += Healing.Reset;
                receiver.Health.Died += Healing.Cancel;
                receiver.Health.Reset += Spirit.Reset;
                receiver.Health.Died += Spirit.OnDeath;
                receiver.Health.Reset += techniques.Clear;
                receiver.Health.Died += techniques.Clear;
                receiver.Health.Reset += Stance.Exit;
                receiver.Health.Died += Stance.Exit;
                receiver.Health.Reset += ResetIai;
                receiver.Health.Died += ResetIai;
            }
            UsedConfigFallback = fallback;
            if (lightAttack == null || (secondLightAttack == null) != (thirdLightAttack == null)
                || (fourthLightAttack != null && !HasLightCombo))
            {
                Debug.LogError("玩家轻击配置缺失或连段仅配置了一部分。", this);
                enabled = false;
            }
            if (chargedHeavyAttack != null && heavyAttack == null)
            {
                Debug.LogError("蓄力重击需要同时配置普通重击。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            input.GameplayDeactivated += CancelAttack;
            if (receiver != null) receiver.Health.Reset += Defense.Reset;
            if (receiver != null)
                receiver.Interrupted += OnHit;
        }

        private void OnHit()
        {
            // 延续旧场景语义，只有启用受击反应的角色会因硬直打断攻击。
            if (hitReaction != null && hitReaction.CanReact)
                CancelAttack();
        }

        private void Update()
        {
            stepFraction = 0;
            WindupStep = 0;
            dodgeCancelFrame = -1;
            if (IsExecuting || IsGrabbed) return;
            if (Time.deltaTime <= 0 || PlayerActionRules.ControlBlock(input, hitReaction) != ActionBlockReason.None)
                return;
            if (Healing.Active)
            {
                if (Healing.CanDodge) PlayerActionRules.TryStartDodge(dodge);
                return;
            }
            // 只接受本帧推进前已经打开的窗口，跨过生效段的帧仍须先完成命中结算。
            if (Phase == AttackPhase.Recovery && Timing.IsDodgeCancelWindow(elapsed))
                dodgeCancelFrame = Time.frameCount;
            if (!IsAttacking)
                Combo.Tick(Time.timeAsDouble);
            if (Stance.Active)
            {
                UpdateStance();
                return;
            }
            // 先收意图，等这一刀实际结算后再核对战意，不缩短攻击或延长普通连段。
            if (CanOfferSheathe && !Stance.Queued)
                techniques.AfterLight(Timing.Duration - elapsed + Snapshot.Spirit.SheatheWindow);
            var request = PlayerActionRules.ResolveAttackOrStartDodge(input, this, dodge, chords);
            if (dodge != null && dodge.IsDodging)
                return;
            if (IsCharging)
            {
                UpdateCharge();
                return;
            }
            var technique = techniques.TakeRequest();
            if (technique == AttackKind.Sheathe)
            {
                // 组合键可以提前输入，但轻击必须完整收招，期间受击、闪避或防御会丢弃排队请求。
                if (IsAttacking) Stance.Queued = true;
                else if (GroundControl) Stance.TryEnter(Time.timeAsDouble);
            }
            if (!IsAttacking)
            {
                if (technique != AttackKind.None)
                {
                    if (technique != AttackKind.Sheathe && GroundControl) BeginAttack(technique);
                    return;
                }
                if (request.Kind != AttackKind.None)
                {
                    // 已通过闪避、防御和组合键优先级。只让空闲状态的新轻击触发交互。
                    if (request.Kind == AttackKind.Light && CanExecute)
                    {
                        CancelAttack();
                        motor.StopPlanarMotion();
                        Execution.Begin();
                    Exchange.Statistics?.BeginExecution();
                        return;
                    }
                    if (BeginRequest(request.Kind, request.Delay) && !IsCharging)
                        BufferAttack(request.FollowUp, 0);
                }
                else if (input.HealPressed && GroundControl && !chords.IsPending
                    && !Defense.IsGuarding && !Defense.IsParrying && Healing.TryStart(Time.timeAsDouble))
                {
                    Combo.Reset();
                    techniques.Clear();
                    dodge?.ClearDodgeBuffer();
                    motor.StopPlanarMotion();
                }
                return;
            }

            var previous = elapsed;
            elapsed += Time.deltaTime;
            // 大帧跨入生效段时只允许用前摇剩下的时间修正，随后按最终朝向判定。
            WindupStep = Mathf.Max(0, Mathf.Min(elapsed, Timing.Windup) - previous);
            stepFraction = StepProgress(elapsed) - StepProgress(previous);
            BufferAttack(request.Kind, request.Delay);
            BufferAttack(request.FollowUp, 0);
            // 跨越结束时刻的大帧按完成点检查有效性，不能先按帧末时间过期。
            if (bufferedAttack != AttackKind.None && Mathf.Min(elapsed, Timing.Duration) > bufferedUntil)
                bufferedAttack = AttackKind.None;
            // 检查整个帧区间，低帧率跨过生效窗口时仍结算一次。
            hits.Advance(previous, elapsed, Timing);
            Phase = elapsed < Timing.Windup ? AttackPhase.Windup
                : elapsed < Timing.ActiveEnd ? AttackPhase.Active : AttackPhase.Recovery;
        }

        private void UpdateStance()
        {
            var now = Time.timeAsDouble;
            if (GroundControl) Stance.Advance(now, Time.deltaTime);
            else Stance.Exit();
            if (!Stance.Ready)
            {
                if (Iai.Preparing) Iai.Reset();
                return;
            }

            if (PlayerActionRules.TryStartDodge(dodge)) return;
            if (!Iai.Preparing)
            {
                if (input.HeavyAttackPressed && iaiSlash != null) Iai.Prepare(now);
                else if (input.LightAttackPressed) BeginAttack(AttackKind.DrawSlash);
            }
            if (Iai.Preparing && Iai.ShouldRelease(now, input.HeavyAttackHeld && !input.HeavyAttackReleased, Spirit.Levels))
                BeginAttack(AttackKind.Iai, iaiLevel: Iai.ChargeLevel);
        }

        // 仍按着重击时若先接到来击，立即确定普通居合。等实际出招才登记一次攻击与费用。
        internal bool TryIaiCounter(double time, Vector3 origin)
        {
            if (!Iai.InWindow(time)) return false;
            if (Iai.Preparing && !BeginAttack(AttackKind.Iai)) return false;
            if (!Iai.TryCounter(time, origin, transform.position)) return false;
            if (Iai.Level == 0) Spirit.OnIaiCounter();
            return true;
        }

        private void ResetIai()
        {
            if (Iai.Active || IsExecuting || IsGrabbed) CancelAttack();
            else Iai.Reset();
        }

        internal int ResistanceAt(double time)
        {
            if (!IsAttacking || IsCharging) return 0;
            var progress = elapsed - (Time.timeAsDouble - time);
            return progress >= Timing.Windup - 0.000001 && progress < Timing.ActiveEnd - 0.000001
                ? hits.Impact.ActiveResistance : 0;
        }

        internal MeleeHitCollector CollectMelee()
        {
            if (input.IsMenuPaused || !IsAttacking || IsCharging || !hits.HasActiveStep) return null;
            if (Iai.Active && Iai.Level == 0 && !Iai.Succeeded) return null;
            var definition = Definition;
            var damage = Iai.Active ? Iai.Damage : Snapshot.Attacks.ResolveDamage(CurrentKind, CurrentAttackIndex, definition);
            if (Iai.Active) hits.SetImpact(Iai.Impact);
            Snapshot.Attacks.ResolveVolume(CurrentKind, CurrentAttackIndex, definition, out var center, out var half);
            hits.Collect(transform, center, half, hitMask, obstructionMask, damage);
            return hits.HasContacts ? hits : null;
        }

        private void LateUpdate()
        {
            if (input.IsMenuPaused) return;
            // 先让 MeleeExchange 按接触时刻分发来击，再结算帧末。跨过生效点的闪避不会回滚已恢复的生命。
            if (Healing.Active)
            {
                Healing.Advance(Time.timeAsDouble);
                if (dodge != null && dodge.IsDodging) Healing.Cancel();
            }
            if (!IsAttacking || IsCharging)
                return;
            // 生效判定结束后才释放移动约束，避免跨帧时先移动再补判攻击。
            if (elapsed < Timing.Duration)
                return;
            if (bufferedAttack == AttackKind.None || !BeginRequest(bufferedAttack))
            {
                var offer = CanOfferSheathe;
                var queued = Stance.Queued;
                EndAttack();
                Combo.OpenContinuation(ComboContinuationWindow, Time.timeAsDouble);
                if (queued && GroundControl) Stance.TryEnter(Time.timeAsDouble);
                else if (offer) techniques.AfterLight(Snapshot.Spirit.SheatheWindow);
            }
        }

        internal bool UpdateDefense(bool allowed)
        {
            if (defenseRevision != input.BindingRevision)
            {
                Defense.Lower();
                defenseRevision = input.BindingRevision;
            }
            if (!allowed || !GroundControl || (IsAttacking && !CanCancelIntoDodge))
            {
                Defense.Lower();
                return false;
            }
            if (!Defense.UpdateRequest(input.DefensePressed, input.DefenseHeld)) return false;
            if (IsAttacking)
            {
                EndAttack();
                Combo.OpenContinuation(ComboContinuationWindow, Time.timeAsDouble);
            }
            dodge?.ClearDodgeBuffer();
            return true;
        }

        internal void CommitChord(IAttackChordHandler handler)
        {
            dodge?.ClearDodgeBuffer();
            ClearBufferedAttack();
            handler.OnAttackChord();
        }

        private void BufferAttack(AttackKind kind, float delay)
        {
            // 轻重共用单槽，识别组合的等待时间不能延长原缓存。
            if (!Stamina.CanAct || !PlayerActionRules.CanBuffer(kind, this)) return;
            bufferedAttack = kind;
            bufferedUntil = elapsed + inputBufferDuration - delay;
        }

        private bool BeginRequest(AttackKind kind, float delay = 0)
        {
            if (!Stamina.CanAct) return false;
            if (kind != AttackKind.Heavy || chargedHeavyAttack == null)
                return BeginAttack(kind);
            // 仅空闲时等待组合的时间可计入蓄力，攻击后摇内的缓存仍从衔接时起算。
            var progress = Mathf.Clamp01(delay / fullChargeDuration);
            if (!input.HeavyAttackHeld || progress >= 1)
                return BeginAttack(progress >= 1 ? AttackKind.ChargedHeavy : AttackKind.Heavy, progress);
            // 按住时只进入蓄力，松开或蓄满再为最终招式付费。
            BeginAttack(AttackKind.Heavy, charging: true);
            chargeElapsed = delay;
            return true;
        }

        private void UpdateCharge()
        {
            // 只累计实际蓄力阶段的游戏时间；蓄满自动出招，持续按住不产生新的按下请求。
            chargeElapsed = Mathf.Min(fullChargeDuration, chargeElapsed + Time.deltaTime);
            if ((ChargeProgress >= 1 || input.HeavyAttackReleased || !input.HeavyAttackHeld)
                && !BeginAttack(ChargeProgress >= 1 ? AttackKind.ChargedHeavy : AttackKind.Heavy, ChargeProgress))
                CancelAttack();
        }

        private bool BeginAttack(AttackKind kind, float releasedChargeProgress = 0, bool charging = false,
            int iaiLevel = 0)
        {
            // 费用确认早于连段推进，透支后的被拒请求不会清空已有进度。
            if (kind == AttackKind.Iai)
            {
                if (!Stance.Ready || iaiSlash == null || !Iai.Begin(Spirit, Time.timeAsDouble, iaiLevel)) return false;
                Stance.Exit();
            }
            else if (kind == AttackKind.DrawSlash)
            {
                if (!Stance.Ready || !Stamina.TryDraw(Time.timeAsDouble)) return false;
                Stance.Exit();
            }
            else if (kind is AttackKind.Pursuit or AttackKind.Breaker)
            {
                if (kind == AttackKind.Pursuit && Combo.PursuitUsed) return false;
                if (!Stamina.TryTechnique(kind, Spirit, Time.timeAsDouble)) return false;
            }
            else if (!charging && !Stamina.TryAttack(kind, Combo.NextIndex, Time.timeAsDouble)) return false;
            techniques.Clear();
            // 必须在 BeginNext 消费保留标记前记录续接，普通连按没有额外收益。
            var continued = Combo.NextIndex > 0 && (Combo.DodgePreservationUsed || Combo.ParryContinuation);
            dodge?.ClearDodgeBuffer();
            if (CurrentKind == AttackKind.Iai) Iai.Finish();
            CurrentKind = kind;
            if (kind != AttackKind.Light)
            {
                if (kind == AttackKind.Pursuit) Combo.BeginPursuit();
                else Combo.Reset();
                CurrentAttackIndex = -1;
            }
            else
            {
                CurrentAttackIndex = Combo.BeginNext(LightAttackCount);
                lightStartedAt = input.LightPressedAt;
                lightBindingRevision = input.BindingRevision;
            }
            Timing = Iai.Active ? Iai.Timing : Snapshot.Attacks.ResolveTiming(CurrentKind, CurrentAttackIndex, Definition);
            WindupStep = 0;
            motor?.BeginWindup(Iai.Active ? 0 : Snapshot.Attacks.ResolveTurnLimit(CurrentKind, CurrentAttackIndex));
            elapsed = Iai.Active ? Iai.StartOffset : 0;
            chargeElapsed = 0;
            ReleasedChargeProgress = releasedChargeProgress;
            dodgeCancelFrame = -1;
            ClearBufferedAttack();
            if (charging) hits.End();
            else
            {
                Spirit.BeginStrike(kind, CurrentAttackIndex, continued);
                hits.Begin(Iai.Active ? Iai.Impact : Snapshot.Attacks.ResolveImpact(kind, CurrentAttackIndex));
            }
            Phase = charging ? AttackPhase.Charging : AttackPhase.Windup;
            return true;
        }

        public bool TryCancelIntoDodge()
        {
            if (!CanCancelIntoDodge || dodge == null || !dodge.CanStartDodge)
                return false;
            EndAttack();
            Combo.OpenContinuation(ComboContinuationWindow, Time.timeAsDouble, DodgeContinuationWindow);
            return true;
        }

        public void PreserveComboForDodge()
        {
            techniques?.Clear();
            if (Stance != null && Stance.Active)
            {
                Stance.Exit();
                if (Iai.Preparing) Iai.Reset();
                return;
            }
            if (isActiveAndEnabled && !IsAttacking)
                Combo.TryPreserveThroughDodge(DodgeContinuationWindow, Time.timeAsDouble);
        }

        internal void DodgeCompleted()
        {
            if (isActiveAndEnabled && !IsAttacking && pursuitAttack != null)
                techniques.AfterDodge();
        }

        internal void InterruptDodge() => dodge?.CancelDodge();

        public void CancelAttack()
        {
            Execution?.Cancel();
            Grab?.Cancel();
            Healing?.Cancel();
            Iai?.Reset();
            techniques?.Clear();
            Stance?.Exit();
            Defense?.Lower();
            dodge?.ClearDodgeBuffer();
            chords.Clear();
            EndAttack();
            Combo.Reset();
        }

        private void ClearBufferedAttack()
        {
            bufferedAttack = AttackKind.None;
            bufferedUntil = 0;
        }

        public void PrepareForMenuPause()
        {
            techniques.DiscardRequest();
            Stance.Queued = false;
            Defense.Lower();
            dodge?.ClearDodgeBuffer();
            chords.Clear();
            ClearBufferedAttack();
            if (IsCharging) CancelAttack();
            if (Iai.Preparing) Iai.Reset();
        }

        private void EndAttack()
        {
            if (CurrentKind == AttackKind.Iai) Iai.Finish();
            if (Stance != null) Stance.Queued = false;
            techniques?.Clear();
            stepFraction = 0;
            Phase = AttackPhase.Idle;
            CurrentKind = AttackKind.None;
            CurrentAttackIndex = -1;
            Timing = default;
            elapsed = 0;
            chargeElapsed = 0;
            ReleasedChargeProgress = 0;
            dodgeCancelFrame = -1;
            ClearBufferedAttack();
            hits.End();
        }

        private void OnDisable()
        {
            if (receiver != null && Defense != null) receiver.Health.Reset -= Defense.Reset;
            if (input != null)
                input.GameplayDeactivated -= CancelAttack;
            if (receiver != null)
                receiver.Interrupted -= OnHit;
            CancelAttack();
        }

        private void OnDestroy()
        {
            if (receiver != null && receiver.Health != null && Stamina != null)
            {
                receiver.Health.Reset -= Stamina.Reset;
                receiver.Health.Reset -= Healing.Reset;
                receiver.Health.Died -= Healing.Cancel;
                receiver.Health.Reset -= Spirit.Reset;
                receiver.Health.Died -= Spirit.OnDeath;
                receiver.Health.Reset -= techniques.Clear;
                receiver.Health.Died -= techniques.Clear;
                receiver.Health.Reset -= Stance.Exit;
                receiver.Health.Died -= Stance.Exit;
                receiver.Health.Reset -= ResetIai;
                receiver.Health.Died -= ResetIai;
            }
        }

        private void OnValidate()
        {
            fullChargeDuration = Mathf.Max(0.01f, fullChargeDuration);
            dodgeContinuationWindow = DefaultDodgeContinuation;
        }

        private void OnDrawGizmosSelected()
        {
            var definition = Definition;
            if (definition == null)
                return;
            var matrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = Phase == AttackPhase.Active ? Color.green : Color.gray;
            var center = definition.HitCenter;
            var half = definition.HitHalfExtents;
            if (Snapshot != null) Snapshot.Attacks.ResolveVolume(CurrentKind, CurrentAttackIndex, definition, out center, out half);
            Gizmos.DrawWireCube(center, half * 2);
            Gizmos.matrix = matrix;
        }
    }
}
