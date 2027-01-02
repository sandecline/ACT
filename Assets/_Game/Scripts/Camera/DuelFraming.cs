using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Cameras
{
    // 只给近身对决让出视线。普通训练靶、自由转向和锁定方向仍由原控制器决定。
    internal sealed class DuelFraming
    {
        private float close, sideAngle, interaction, endingBlend;
        private float side = -1;

        internal void Apply(Transform pivot, Vector3 origin, Quaternion basis, float yaw, float pitch,
            PlayerAttackController attacks, TargetLockController targetLock, bool ending)
        {
            var opponent = attacks && attacks.Exchange ? attacks.Exchange.Opponent : null;
            var locked = targetLock && targetLock.IsLocked;
            var paired = attacks && (attacks.IsGrabbed || attacks.IsExecuting);
            var finish = ending && EncounterSelection.IsChallenge;
            var gap = opponent ? Vector3.ProjectOnPlane(opponent.transform.position - attacks.transform.position, Vector3.up)
                : Vector3.zero;
            var distance = gap.magnitude;
            var direction = distance > 0.01f ? gap / distance : Vector3.zero;
            var facing = Quaternion.Euler(0, yaw, 0);
            var weight = 0f;
            if (opponent && opponent.isActiveAndEnabled && opponent.IsAlive && attacks.isActiveAndEnabled &&
                (!locked || targetLock.CurrentTarget.transform == opponent.transform))
            {
                var alignment = Vector3.Dot(facing * Vector3.forward, direction);
                weight = Mathf.InverseLerp(4.1f, 1.7f, distance) * Mathf.InverseLerp(0.72f, 0.98f, alignment);
            }
            var delta = Time.deltaTime;
            endingBlend = Mathf.MoveTowards(endingBlend, finish ? 1 : 0, delta * 2.8f);
            var finishNearby = finish && distance > 0.01f && distance < 3;
            if (finishNearby) weight = 1;
            close = Mathf.MoveTowards(close, weight, delta * 3.4f);
            // 进入双人动作时选较近的侧面，抓取偏向持剑手的另一侧。
            if (paired && interaction <= 0)
            {
                var angle = Vector3.Dot(facing * Vector3.right, direction);
                side = Mathf.Abs(angle) < 0.24f ? -1 : Mathf.Sign(angle);
            }
            interaction = Mathf.MoveTowards(interaction, paired ? 1 : 0, delta * 3.7f);
            // 近身时把武士放在左侧，露出敌人的双手。侧向看或转身时逐渐交还自由视角。
            var offset = (locked ? -48 : -41) * close;
            if (finishNearby)
                offset = Mathf.DeltaAngle(yaw, Quaternion.LookRotation(direction).eulerAngles.y + side * 53);
            else if (paired && distance > 0.01f)
                offset = Mathf.DeltaAngle(yaw, Quaternion.LookRotation(direction).eulerAngles.y + side * 76);
            sideAngle = Mathf.MoveTowardsAngle(sideAngle, offset, delta * (paired ? 270 : 155));
            if (Mathf.Abs(Mathf.DeltaAngle(0, sideAngle)) < 0.001f) sideAngle = 0;

            var view = Quaternion.Euler(0, yaw + sideAngle, 0);
            var framing = close * (1 - interaction);
            var shoulder = view * Vector3.right * (framing * (locked ? 0.83f : 0.8f));
            // 近战举剑时给延长后的剑尖留出上沿空间，抓投和处决继续用各自的双人构图。
            var center = direction * (Mathf.Min(distance, 1.3f) * interaction * 0.44f)
                         - view * Vector3.forward * (framing * 0.84f);
            var height = 0.5f * framing - 0.36f * interaction;
            var viewPitch = Mathf.Lerp(pitch + framing * (locked ? 7 : 11), 12, interaction);
            // 倒地后把镜头落点降到两人膝部，远距离落败时单独照顾武士身后的落点。
            if (endingBlend > 0)
            {
                var point = finishNearby ? direction * ((distance - 0.45f) * 0.42f)
                    : -(basis * Vector3.forward) * 0.54f;
                point.y = 0;
                center = Vector3.Lerp(center + shoulder, point, endingBlend);
                shoulder = Vector3.zero;
                height = Mathf.Lerp(height, -0.77f, endingBlend);
                viewPitch = Mathf.Lerp(viewPitch, 26, endingBlend);
            }
            pivot.SetPositionAndRotation(origin + shoulder + center + Vector3.up * height,
                sideAngle == 0 && framing == 0 && interaction == 0 && endingBlend == 0 ? basis : Quaternion.Euler(viewPitch, yaw + sideAngle, 0));
        }
    }
}
