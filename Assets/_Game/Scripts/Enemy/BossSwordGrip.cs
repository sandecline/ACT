using UnityEngine;

namespace UnityARPG.Enemy
{
    // 用原动画给出的肘部弯曲方向求两段旋转，手腕和握点之间保留原骨骼关系。
    internal sealed class BossSwordGrip
    {
        private sealed class Arm
        {
            private readonly Transform shoulder, elbow;
            internal readonly Transform Slot;
            private float upper, lower;

            internal Arm(Transform chest, string path)
            {
                Slot = chest.Find(path);
                var parts = path.Split('/');
                shoulder = chest.Find(parts[0]);
                elbow = shoulder.Find(parts[1]);
            }

            internal void Measure()
            {
                upper = Vector3.Distance(shoulder.position, elbow.position);
                lower = Vector3.Distance(elbow.position, Slot.position);
            }

            internal Vector3 Limit(Vector3 target)
            {
                var delta = target - shoulder.position;
                var distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + 0.002f, upper + lower - 0.002f);
                return shoulder.position + delta.normalized * distance;
            }

            internal void Reach(Vector3 goal)
            {
                var origin = shoulder.position;
                var axis = (goal - origin).normalized;
                var distance = Vector3.Distance(origin, goal);
                if (distance < 0.001f) return;
                var along = (upper * upper + distance * distance - lower * lower) / (2 * distance);
                var bend = Vector3.ProjectOnPlane(elbow.position - origin, axis);
                if (bend.sqrMagnitude < 0.00001f) bend = Vector3.ProjectOnPlane(Vector3.down, axis);
                var joint = origin + axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
                shoulder.rotation = Quaternion.FromToRotation(elbow.position - origin, joint - origin) * shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(Slot.position - elbow.position, goal - elbow.position) * elbow.rotation;
            }
        }

        private readonly Arm right, left;
        private readonly Transform sword;
        private readonly BossRigProfile settings;
        private readonly float back, front;
        internal Vector3 FreeHand => left.Slot.position;

        internal BossSwordGrip(BossRigProfile profile, Transform chest, Transform weapon)
        {
            settings = profile;
            sword = weapon;
            right = new Arm(chest, profile.rightArm);
            left = new Arm(chest, profile.leftArm);
            back = profile.rightGrip * profile.swordScale;
            front = profile.leftGrip * profile.swordScale;
        }

        // 投技期间右手独自垂剑。左手先张臂，再向已锁定玩家的上身伸出。
        internal void ReachForPlayer(Transform blade, EnemyAttackController action)
        {
            var grab = action.Grab;
            var root = sword.parent;
            var t = action.PhaseProgress;
            var reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.54f, 1, t));
            var open = root.TransformPoint(-0.7f, 1.27f, 0.36f);
            var contact = root.TransformPoint(-0.12f, 1, 0.85f);
            var target = grab.Active ? grab.GripPoint : action.Phase == Combat.AttackPhase.Windup
                ? Vector3.Lerp(open, contact, reach) : contact;
            var weight = grab.Active ? 1 - grab.Rise : action.Phase switch
            {
                Combat.AttackPhase.Windup => Mathf.SmoothStep(0, 1, t * 3),
                Combat.AttackPhase.Active => 1,
                _ => Mathf.SmoothStep(1, 0, t)
            };
            var rest = (right.Slot.position + left.Slot.position) * 0.5f;
            var grip = blade.position - blade.forward * (blade.lossyScale.z * 0.5f);
            var rotation = Quaternion.Slerp(right.Slot.rotation,
                blade.rotation * Quaternion.Euler(90, 0, 0), weight);
            right.Measure();
            left.Measure();
            var hand = right.Limit(Vector3.Lerp(rest, grip, weight));
            sword.SetPositionAndRotation(hand - rotation * Vector3.up * back, rotation);
            right.Reach(hand);
            var support = hand + rotation * Vector3.up * (front - back);
            left.Reach(left.Limit(Vector3.Lerp(support, target, weight)));
        }

        internal void Apply(Transform reference, EnemyAttackController action, float weight, float chopTime)
        {
            var rotation = right.Slot.rotation;
            var center = (right.Slot.position + left.Slot.position) * 0.5f;
            // 格挡和肩撞原片段持盾，借用既有灰盒剑的方向与握点，防止武器朝向盾外。
            if (weight > 0)
            {
                var grip = reference.position - reference.forward * (reference.lossyScale.z * 0.5f);
                var root = sword.parent;
                var guard = Mathf.Clamp01(-Vector3.Dot(reference.forward, root.right) * 1.5f);
                grip = Vector3.Lerp(grip, root.TransformPoint(settings.guardCenter), guard);
                center = Vector3.Lerp(center, grip, weight);
                var target = reference.rotation * Quaternion.Euler(90, 0, 0);
                target = Quaternion.AngleAxis(guard * 70, reference.forward) * target;
                rotation = Quaternion.Slerp(rotation, target, weight);
            }
            // 大头盔会遮住原片段的蓄力。抬至头侧，保持沉锋停剑期间的姿态不变。
            var lift = Mathf.SmoothStep(0, 1, chopTime / 0.27f) * Mathf.SmoothStep(1, 0, (chopTime - 0.41f) / 0.12f);
            if (lift > 0)
            {
                var root = sword.parent;
                center = Vector3.Lerp(center, root.TransformPoint(settings.raisedCenter), lift);
                var high = root.TransformDirection(settings.raisedDirection).normalized;
                rotation = Quaternion.Slerp(rotation, Quaternion.FromToRotation(rotation * Vector3.up, high) * rotation, lift);
            }
            // 在实际发力点前送剑柄，并把剑锋带向已锁定的攻击轴。双臂的可达范围在下方统一约束。
            if (action.IsAttacking && action.CurrentStrike is BossStrike.Sweep or BossStrike.ReturnCut
                or BossStrike.Frenzy or BossStrike.FrenzyReturn or BossStrike.Counter or BossStrike.Thrust
                or BossStrike.Cleave or BossStrike.DelayedCleave or BossStrike.Leap or BossStrike.FrenzyFinish or BossStrike.Rift)
            {
                var root = sword.parent;
                var start = action.CurrentStrike == BossStrike.DelayedCleave ? 0.78f : 0.68f;
                var t = action.PhaseProgress;
                var thrust = action.CurrentStrike == BossStrike.Thrust;
                var force = action.Phase switch
                {
                    Combat.AttackPhase.Windup => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, 1, t)),
                    Combat.AttackPhase.Active => thrust ? 1 : Mathf.SmoothStep(1, 0, t / 0.82f),
                    _ => thrust ? Mathf.SmoothStep(1, 0, t / 0.45f) : 0
                };
                var high = chopTime > 0;
                var hand = root.TransformPoint(0, high ? 1.23f : 1.06f, thrust ? 0.99f : 0.88f);
                center = Vector3.Lerp(center, hand, force * 0.83f);
                var aim = root.forward - root.up * (high ? 0.17f : 0.025f);
                var aligned = Quaternion.FromToRotation(rotation * Vector3.up, aim) * rotation;
                rotation = Quaternion.Slerp(rotation, aligned, force * (thrust ? 1 : 0.87f));
            }
            var axis = rotation * Vector3.up;
            var offset = axis * (front - back);
            var rear = center - offset * 0.5f;
            right.Measure();
            left.Measure();
            // 只平移剑柄进入两臂都能达到的区域，不改变剑长或角色位置。
            for (var i = 0; i < 5; i++)
                rear = left.Limit(right.Limit(rear) + offset) - offset;
            sword.SetPositionAndRotation(rear - axis * back, rotation);
            right.Reach(rear);
            left.Reach(rear + offset);
        }
    }
}
