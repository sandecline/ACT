using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Combat
{
    // 只消费已提交的动作和接触，不回写战斗状态。切换模型后仍使用同一组反馈。
    [DefaultExecutionOrder(110)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        private readonly LineRenderer[] sparks = new LineRenderer[12];
        private MaterialPropertyBlock tint;
        private PlayerAttackController player;
        private Material stroke;
        private LightBladeTrail lightTrail;
        private LineRenderer slash;
        private Vector3 slashAxis;
        private float heldProgress, resumeProgress;
        private bool cutting;
        internal bool LightConnected => player && player.CurrentKind == AttackKind.Light
            && player.AttackSequence == heldSequence && heldSequence != 0;
        private EnemyAttackController enemy;
        private PlayerInputReader input;
        private AudioSource source;
        private Transform view;
        private ActorHealth opponent;
        private int brokenFrame = -1;
        private Vector3 center, right, forward;
        private double started, lastParry = double.NegativeInfinity;
        private float lifetime, radius;
        private int count, streak;
        private ulong heroSwing, enemySwing, windupSequence;
        private bool suspended;
        private int contactFrame;
        private ulong heldSequence;
        private double holdUntil;
        private Vector3 impulse;
        internal bool HoldSwing => player.Phase == AttackPhase.Active && player.AttackSequence == heldSequence
            && player.CurrentKind is not (AttackKind.Light or AttackKind.DrawSlash or AttackKind.Iai)
            && Time.frameCount != contactFrame && Time.timeAsDouble < holdUntil;

        // 命中时停住切入角度，再用剩下的生效时间挥完。没有接触时保持连续挥刀。
        internal float LightFollowThrough(float progress)
        {
            if (!LightConnected) return progress;
            if (progress <= resumeProgress) return heldProgress;
            return Mathf.Lerp(heldProgress, 1, Mathf.InverseLerp(resumeProgress, 1, progress));
        }

        internal Vector3 CameraOffset
        {
            get
            {
                if (count == 0) return Vector3.zero;
                var t = Mathf.Clamp01((float)(Time.timeAsDouble - started) / (cutting ? 0.19f : 0.145f));
                var kick = cutting ? Mathf.Cos(t * 10.5f) * (1 - t) : Mathf.Cos(t * 7) * (1 - t) * (1 - t);
                return impulse * kick;
            }
        }

        internal void Initialize(PlayerAttackController hero, Material material, PlayerAttackPresentation appearance)
        {
            player = hero;
            var camera = Camera.main;
            if (camera) view = camera.transform;
            tint = new MaterialPropertyBlock();
            opponent = hero.Exchange.Opponent;
            enemy = opponent.GetComponent<EnemyAttackController>();
            input = player.GetComponent<PlayerInputReader>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0.68f;
            var shader = Resources.Load<Shader>("CombatStroke");
            if (shader)
            {
                stroke = new Material(shader);
                material = stroke;
                lightTrail = new LightBladeTrail(transform, stroke, appearance);
            }
            var cut = new GameObject("CutStroke");
            cut.transform.SetParent(transform, false);
            slash = cut.AddComponent<LineRenderer>();
            slash.enabled = false;
            slash.positionCount = 3;
            slash.useWorldSpace = true;
            slash.sharedMaterial = material;
            slash.shadowCastingMode = ShadowCastingMode.Off;
            slash.receiveShadows = false;
            slash.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.52f, 1), new Keyframe(1, 0));
            for (var i = 0; i < sparks.Length; i++)
            {
                var node = new GameObject("Spark" + i);
                node.transform.SetParent(transform, false);
                var line = sparks[i] = node.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.enabled = false;
                line.positionCount = 2;
                line.receiveShadows = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.generateLightingData = true;
                line.sharedMaterial = material;
                line.endWidth = 0;
            }
            enemy.Strikes.Resolved += Receive;
            player.Strikes.Resolved += Deal;
            enemy.Posture.Broken += BreakPosture;
            hero.Exchange.InteractionLanded += Impact;
            opponent.Reset += ResetFeedback;
        }

        private void Play(ContactCue sound, float scale = 1)
        {
            if (source && isActiveAndEnabled && input.IsGameplayActive && !input.IsMenuPaused)
                source.PlayOneShot(CombatSounds.Get(sound), scale);
        }

        private void Receive(DefenseResult result, float damage)
        {
            if (result == DefenseResult.GuardBroken)
                Burst(ContactCue.GuardBreak, player.transform, new Color(1.8f, 0.41f, 0.14f), 8, 0.54f);
            else if (result == DefenseResult.Parried)
            {
                streak = Time.timeAsDouble - lastParry < 1.15 ? Mathf.Min(streak + 1, 3) : 1;
                lastParry = Time.timeAsDouble;
                Burst(ContactCue.Parry, player.transform, new Color(1.75f, 1.64f, 0.64f), 6 + 2 * streak, 0.72f + streak * 0.095f);
            }
            else if (result == DefenseResult.Countered)
                Burst(ContactCue.Counter, player.transform, new Color(0.57f, 1.53f, 2.4f), 12, 1.04f);
            else if (result == DefenseResult.Blocked) Block(player.transform);
            else if (damage > 0)
                Burst(ContactCue.Hurt, player.transform, new Color(3.8f, 0.5f, 0.14f), 11, 0.77f);
        }

        private void Deal(DefenseResult result, float damage)
        {
            var target = player.Strikes.LastTarget;
            if (!target) return;
            if (result == DefenseResult.Blocked) Block(target.transform);
            else if (damage > 0)
            {
                var heavy = player.Strikes.Impact.Level >= 2;
                var last = player.CurrentKind == AttackKind.Light && player.CurrentAttackIndex == 3;
                if (heldSequence != player.AttackSequence)
                {
                    heldSequence = player.AttackSequence;
                    contactFrame = Time.frameCount;
                    var hold = last ? 0.095f : heavy ? 0.078f : 0.056f;
                    holdUntil = Time.timeAsDouble + hold;
                    heldProgress = player.PhaseProgress;
                    resumeProgress = Mathf.Min(0.82f, heldProgress + hold / player.Timing.Active);
                }
                Burst(heavy ? ContactCue.HeavyCut : ContactCue.Cut, target.transform,
                    new Color(3.6f, 1.25f, 0.23f), heavy ? 12 : 10, last ? 1.28f : heavy ? 1.12f : 0.96f);
            }
        }

        private void Block(Transform defender) =>
            Burst(ContactCue.Guard, defender, new Color(1.18f, 0.78f, 0.35f), 5, 0.47f);

        private void BreakPosture()
        {
            brokenFrame = Time.frameCount;
            Burst(ContactCue.PostureBreak, enemy.transform, new Color(1.9f, 1.04f, 0.32f), 12, 0.98f);
        }

        private void Impact(bool execution)
        {
            if (execution) Burst(ContactCue.HeavyCut, enemy.transform, new Color(3.6f, 1.8f, 0.65f), 12, 1.1f);
            else Burst(ContactCue.Slam, player.transform, new Color(3.2f, 0.62f, 0.25f), 12, 0.92f);
        }

        private void Burst(ContactCue cue, Transform defender, Color color, int amount, float size)
        {
            if (!isActiveAndEnabled || !input.IsGameplayActive) return;
            Play(cue, cue is ContactCue.Cut or ContactCue.HeavyCut ? 1.18f : 1);
            // 最后一次格挡或弹反可能同时引发破势，保留破势的视觉提示。
            if (cue != ContactCue.PostureBreak && brokenFrame == Time.frameCount) return;
            cutting = cue is ContactCue.Cut or ContactCue.HeavyCut;
            var incoming = defender == player.transform;
            var attacker = incoming ? enemy.transform : player.transform;
            forward = Vector3.ProjectOnPlane(attacker.position - defender.position, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = defender.forward;
            center = defender.position + forward * 0.39f + Vector3.up * (cue == ContactCue.Slam ? 0.38f : 1.05f);
            // 从角色表面朝镜头挪出少许，防止火花被大体型目标和护甲完全遮住。
            if (view)
            {
                forward = (view.position - center).normalized;
                center += forward * 0.28f;
            }
            right = Vector3.Cross(Vector3.up, forward).normalized;
            // 切口随四刀分别斜落、横切、上撩、下斩，稍抬高避免贴身时被主角挡住。
            slash.enabled = cutting;
            var stage = player.CurrentKind == AttackKind.Light ? player.CurrentAttackIndex : -1;
            if (cutting)
            {
                center += Vector3.up * (stage == 3 ? 0.27f : 0.18f);
                var horizontal = view ? view.right : right;
                slashAxis = stage switch
                {
                    0 => (horizontal + Vector3.up * 0.82f).normalized,
                    1 => horizontal,
                    2 => (Vector3.up - horizontal * 0.94f).normalized,
                    3 => Vector3.up,
                    _ => (horizontal + Vector3.up * 0.52f).normalized
                };
            }
            impulse = cue switch
            {
                ContactCue.Hurt or ContactCue.Slam or ContactCue.GuardBreak => new Vector3(-0.046f, 0.062f, -0.105f),
                ContactCue.Guard => new Vector3(0, 0.014f, -0.02f),
                ContactCue.Cut => new Vector3(stage == 1 ? 0.044f : -0.04f, -0.021f, 0.072f),
                ContactCue.HeavyCut => stage == 3 ? new Vector3(0, -0.076f, 0.123f) : new Vector3(-0.043f, 0.04f, 0.098f),
                _ => new Vector3(0.038f, -0.035f, 0.078f)
            };
            radius = size;
            count = amount;
            lifetime = cue == ContactCue.Guard ? 0.115f : cutting ? cue == ContactCue.Cut ? 0.2f : 0.25f : 0.205f;
            started = Time.timeAsDouble;
            tint.SetColor("_BaseColor", color);
            for (var i = 0; i < sparks.Length; i++)
            {
                sparks[i].enabled = i < count;
                if (i >= count) continue;
                tint.SetColor("_BaseColor", !cutting ? color : i % 3 == 0
                    ? new Color(2.8f, 2.3f, 1.28f) : new Color(2.2f, 0.37f, 0.024f));
                sparks[i].SetPropertyBlock(tint);
            }
        }

        private void LateUpdate()
        {
            if (!player || !enemy) return;
            if (!input.IsGameplayActive || Time.timeScale <= 0)
            {
                if (!suspended) Clear();
                return;
            }
            suspended = false;
            lightTrail?.Sample(player);
            if (player.Phase == AttackPhase.Active && heroSwing != player.AttackSequence)
            {
                heroSwing = player.AttackSequence;
                if (heldSequence != heroSwing) Play(ContactCue.Swing, 0.6f);
            }
            if (enemy.Phase == AttackPhase.Windup && windupSequence != enemy.AttackSequence
                && enemy.Timing.Windup - enemy.Elapsed <= 0.18f)
            {
                windupSequence = enemy.AttackSequence;
                Play(ContactCue.Swing, 0.96f);
            }
            if (enemy.Phase == AttackPhase.Active && enemySwing != enemy.AttackSequence)
            {
                enemySwing = enemy.AttackSequence;
                Play(ContactCue.Swing, 0.76f);
            }
            if (count == 0) return;
            var t = (float)(Time.timeAsDouble - started) / lifetime;
            if (t >= 1) { ClearSparks(); return; }
            if (cutting)
            {
                var flash = Mathf.Clamp01(t * 1.9f);
                var span = slashAxis * (radius * (0.69f + 0.36f * flash));
                slash.SetPosition(0, center - span);
                slash.SetPosition(1, center);
                slash.SetPosition(2, center + span);
                slash.widthMultiplier = (0.056f + 0.059f * radius) * (1 - flash);
                slash.startColor = slash.endColor = new Color(2.9f, 2.2f, 1.45f, 1 - flash);
            }
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2.4f + 0.4f;
                var direction = right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) + forward * (i % 3 - 1) * 0.28f;
                var distance = radius * (1 - i % 4 * 0.12f);
                var origin = center + Vector3.down * (0.17f * t * t);
                var line = sparks[i];
                var width = i % 3 == 0 ? 0.075f : 0.045f;
                line.startWidth = (1 - t) * width * (cutting ? 1.28f : 1);
                var travel = cutting ? 1 - (1 - t) * (1 - t) : t;
                line.SetPosition(0, origin + direction * (distance * travel));
                line.SetPosition(1, origin + direction * (distance * (0.67f + 0.33f * travel)));
            }
        }

        private void ClearSparks()
        {
            for (var i = 0; i < count; i++)
                if (sparks[i]) sparks[i].enabled = false;
            count = 0;
            if (slash) slash.enabled = false;
            cutting = false;
        }

        private void Clear()
        {
            suspended = true;
            holdUntil = 0;
            lightTrail?.Clear();
            if (source) source.Stop();
            ClearSparks();
        }

        private void ResetFeedback()
        {
            Clear();
            lastParry = double.NegativeInfinity;
            brokenFrame = -1;
            heldSequence = heroSwing = enemySwing = 0;
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            lightTrail?.Dispose();
            if (stroke) Destroy(stroke);
            if (opponent) opponent.Reset -= ResetFeedback;
            if (enemy)
            {
                enemy.Strikes.Resolved -= Receive;
                enemy.Posture.Broken -= BreakPosture;
            }
            if (!player) return;
            player.Strikes.Resolved -= Deal;
            if (player.Exchange) player.Exchange.InteractionLanded -= Impact;
        }
    }
}
