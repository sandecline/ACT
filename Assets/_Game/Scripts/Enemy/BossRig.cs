using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Enemy
{
    // 只对外观子树采样。追击、攻击位移和命中时机都来自现有战斗系统。
    public sealed class BossRig
    {
        private readonly BossRigProfile profile;
        private readonly GameObject model;
        private readonly BossSwordGrip grip;
        private readonly Transform[] bones, upperBody;
        private readonly Quaternion[] ready;
        private readonly Quaternion[] rotations;
        private readonly Vector3[] positions;
        private AnimationClip previous;
        private BossStrike previousStrike;
        private readonly MaterialPropertyBlock swordColor = new();
        private readonly MeshRenderer swordMesh;
        private float tint;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private float clock, blend, referenceWeight;
        public Transform Root { get; }
        public Transform Sword { get; }
        public Renderer Body { get; }
        internal AnimationClip Collapse => profile.collapse;

        internal BossRig(BossRigProfile settings, Transform pivot, Transform actor)
        {
            profile = settings;
            Root = new GameObject("BossRig").transform;
            Root.SetParent(pivot.parent, false);
            Root.localScale = pivot.localScale;
            Root.SetPositionAndRotation(actor.position, actor.rotation);
            model = Object.Instantiate(profile.model, Root, false);
            model.transform.localScale *= profile.bodyScale;
            // 独立版对非 Legacy 片段采样需要 Animator，即使 FBX 本身没有控制器。
            if (!model.TryGetComponent<Animator>(out var animator)) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            Body = model.transform.Find(profile.torso).GetComponent<SkinnedMeshRenderer>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.sharedMaterial = profile.armor;
            Sword = Object.Instantiate(profile.sword, Root, false).transform;
            Sword.localScale *= profile.swordScale;
            swordMesh = Sword.GetComponentInChildren<MeshRenderer>();
            foreach (var mesh in Sword.GetComponentsInChildren<MeshRenderer>())
                mesh.sharedMaterial = profile.steel;
            var chest = model.transform.Find(profile.chest);
            grip = new BossSwordGrip(profile, chest, Sword);
            profile.idle.SampleAnimation(model, 0);
            upperBody = chest.GetComponentsInChildren<Transform>();
            ready = new Quaternion[upperBody.Length];
            for (var i = 0; i < upperBody.Length; i++) ready[i] = upperBody[i].localRotation;
            bones = model.GetComponentsInChildren<Transform>();
            rotations = new Quaternion[bones.Length];
            positions = new Vector3[bones.Length];
        }

        internal void Reset()
        {
            previous = null;
            clock = blend = referenceWeight = 0;
        }

        internal void BeginCollapse()
        {
            SavePose();
            // 取景中的剑保留朝向，由倒地表现单独释放。
            previous = null;
        }

        internal void CollapseAt(float progress)
        {
            var clip = profile.collapse;
            clip.SampleAnimation(model, Mathf.Min(progress, 0.9999f) * clip.length);
            BlendPose(1 - Mathf.SmoothStep(0, 1, progress / 0.18f));
        }

        private void SavePose()
        {
            for (var i = 0; i < bones.Length; i++)
            {
                rotations[i] = bones[i].localRotation;
                positions[i] = bones[i].localPosition;
            }
        }

        private void BlendPose(float weight)
        {
            if (weight <= 0) return;
            for (var i = 0; i < bones.Length; i++)
                bones[i].SetLocalPositionAndRotation(Vector3.Lerp(bones[i].localPosition, positions[i], weight),
                    Quaternion.Slerp(bones[i].localRotation, rotations[i], weight));
        }

        internal void Sample(EnemyAttackController action, Transform blade, float delta)
        {
            if (previous && (delta <= 0 || Time.timeScale <= 0)) return;
            clock += delta;
            var clip = SelectClip(action, out var time);
            var guide = action.Defense?.Busy == true || action.CurrentStrike == BossStrike.Shoulder;
            if (clip != previous || previousStrike != action.CurrentStrike)
            {
                if (previous)
                {
                    SavePose();
                    blend = 1;
                }
                else referenceWeight = guide ? 1 : 0;
                previous = clip;
                previousStrike = action.CurrentStrike;
                clock = 0;
                if (clip == profile.hit || clip == profile.idle || clip == profile.walk) time = 0;
            }
            clip.SampleAnimation(model, time * clip.length);
            UpdateSwordColor(action.BattlePhase);
            // 步行片段原本空手摆臂，保留步法和腰部运动，胸部以上保持持剑姿态。
            if (clip == profile.walk)
                for (var i = 0; i < upperBody.Length; i++) upperBody[i].localRotation = ready[i];
            if (blend > 0)
            {
                blend = Mathf.Max(0, blend - delta / 0.085f);
                BlendPose(blend);
            }
            referenceWeight = Mathf.MoveTowards(referenceWeight, guide ? 1 : 0, delta / 0.1f);
            if (action.CurrentStrike == BossStrike.Grab)
                grip.ReachForPlayer(blade, action);
            else
                grip.Apply(blade, referenceWeight, clip == profile.chop ? time : 0);
        }

        private void UpdateSwordColor(BossPhase phase)
        {
            if (phase == null) return;
            var value = phase.State == BossPhaseState.Changing ? phase.Progress : phase.Second ? 1f : 0f;
            if (Mathf.Approximately(value, tint)) return;
            tint = value;
            swordMesh.GetPropertyBlock(swordColor);
            swordColor.SetColor(BaseColor, Color.Lerp(profile.steel.GetColor(BaseColor), new Color(0.64f, 0.32f, 1f), value));
            swordMesh.SetPropertyBlock(swordColor);
        }

        private AnimationClip SelectClip(EnemyAttackController action, out float time)
        {
            if (action.Execution?.Active == true)
            {
                var execution = action.Execution;
                time = execution.Landed ? Mathf.Lerp(0.12f, 0.7f, execution.Withdraw) : 0.38f;
                return profile.hit;
            }
            if (!action.Posture.IsBroken && action.BattlePhase?.State == BossPhaseState.Changing)
            {
                var progress = action.BattlePhase.Progress;
                time = Mathf.SmoothStep(0, 0.34f, Mathf.Min(progress / 0.36f, (1 - progress) / 0.24f));
                return profile.chop;
            }
            if (action.Posture.IsBroken || action.IsStunned)
            {
                time = Mathf.Min(0.38f, clock / profile.hit.length);
                return profile.hit;
            }
            var defense = action.Defense;
            if (defense?.Busy == true)
            {
                time = defense.Progress;
                switch (defense.State)
                {
                    case BossDefenseState.Guard: return profile.guard;
                    case BossDefenseState.Recoil: return profile.brace;
                    case BossDefenseState.Retreat: return profile.retreat;
                    default: time = 1 - time; return profile.guard;
                }
            }
            if (action.IsAttacking) return Attack(action, out time);
            var loop = action.Approach.State == BossApproachState.Approaching ? profile.walk : profile.idle;
            time = Mathf.Repeat(clock / loop.length, 1);
            return loop;
        }

        private AnimationClip Attack(EnemyAttackController action, out float time)
        {
            var t = action.PhaseProgress;
            var windup = action.Phase == AttackPhase.Windup;
            var active = action.Phase == AttackPhase.Active;
            float Segment(float start, float contact, float follow, float end) =>
                windup ? Mathf.Lerp(start, contact, t) : active ? Mathf.Lerp(contact, follow, t) : Mathf.Lerp(follow, end, t);

            switch (action.CurrentStrike)
            {
                case BossStrike.FrenzyReturn:
                case BossStrike.ReturnCut:
                case BossStrike.Counter:
                    time = Segment(0.29f, 0.37f, 0.5f, 1);
                    return profile.slice;
                case BossStrike.Thrust:
                    time = Segment(0, 0.31f, 0.54f, 1);
                    return profile.thrust;
                case BossStrike.Spin:
                    // 使用循环片段的一整圈，避免成品多圈斩在单次判定内反复扫过。
                    time = Segment(1, 1, 0, 0);
                    return profile.spin;
                case BossStrike.Grab:
                    var grab = action.Grab;
                    time = grab.Active ? Mathf.Lerp(0.32f, 0.65f, grab.Slam) + 0.35f * grab.Rise
                        : Segment(0, 0.33f, 0.44f, 1);
                    return profile.shoulder;
                case BossStrike.Shoulder:
                    time = Segment(0, 0.24f, 0.45f, 1);
                    return profile.shoulder;
                case BossStrike.Burst:
                    time = action.Phase == AttackPhase.Recovery ? Mathf.Lerp(0.6f, 1, t) : 0.6f;
                    return profile.chop;
                case BossStrike.FrenzyFinish:
                case BossStrike.Rift:
                case BossStrike.Meteor:
                case BossStrike.Cleave:
                case BossStrike.DelayedCleave:
                case BossStrike.Leap:
                    time = Segment(0, 0.47f, 0.6f, 1);
                    if (windup && action.CurrentStrike == BossStrike.DelayedCleave)
                        time = t < 0.78f ? Mathf.Lerp(0, 0.33f, t / 0.42f) : Mathf.Lerp(0.33f, 0.47f, (t - 0.78f) / 0.22f);
                    return profile.chop;
                default:
                    // 横断从右向左，回锋沿相反方向切回。
                    time = Segment(1, 0.44f, 0.35f, 0);
                    return profile.slice;
            }
        }
    }
}
