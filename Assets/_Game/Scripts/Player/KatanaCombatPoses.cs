using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Player
{
    // 只生成本地骨骼目标。位移、命中及取消时机仍由战斗层给出。
    internal static class KatanaCombatPoses
    {
        private static KatanaPose Hold(Vector3 hand, Vector3 blade, Vector3 torso, float drop, float step) => new()
        {
            hand = hand,
            angle = Quaternion.Euler(blade),
            torso = torso,
            hip = new Vector3(0, -drop, step * 0.42f),
            leftStep = new Vector3(-0.039f, 0, -0.048f),
            rightStep = new Vector3(0.035f, 0, step),
            leftToe = Mathf.Max(0, step) * 105
        };

        internal static bool TrySpecial(KatanaPose guard, PlayerAttackController attacks, float t, out KatanaPose pose)
        {
            KatanaPose start, contact, finish;
            switch (attacks.CurrentKind)
            {
                case AttackKind.Light when attacks.CurrentAttackIndex == 2:
                    // 第三刀由右胯向左肩撩起，收在高位。
                    start = Hold(new(0.23f, 0.72f, 0.18f), new(17, 68, -38), new(16, 28, 8), 0.09f, -0.02f);
                    contact = Hold(new(0.04f, 0.85f, 0.39f), new(-9, 4, -52), new(13, -4, 2), 0.05f, 0.105f);
                    finish = Hold(new(-0.065f, 1.08f, 0.238f), new(-55, -59, -23), new(-5, -30, -6), 0.015f, 0.095f);
                    break;
                case AttackKind.Light when attacks.CurrentAttackIndex == 3:
                    start = Hold(new(0, 1.27f, 0.176f), new(-109, -6, 3), new(-7, -9, -4), 0.05f, -0.035f);
                    contact = Hold(new(0.016f, 0.99f, 0.405f), new(-11, 3, 0), new(14, 1, 0), 0.089f, 0.145f);
                    finish = Hold(new(0.062f, 0.697f, 0.33f), new(17, 16, 6), new(28, 10, 4), 0.129f, 0.179f);
                    break;
                case AttackKind.Pursuit:
                    start = Hold(new(-0.09f, 0.8f, 0.24f), new(-14, -86, 48), new(19, -30, -8), 0.1f, -0.031f);
                    contact = Hold(new(0.012f, 0.847f, 0.404f), new(-4, 2, 73), new(22, 1, 0), 0.08f, 0.123f);
                    finish = Hold(new(0.273f, 0.907f, 0.207f), new(-12, 81, 56), new(13, 34, 9), 0.064f, 0.155f);
                    break;
                case AttackKind.Breaker:
                    // 断势斩先将刀举至右肩后方，再压低重心向斜下方劈落。
                    start = Hold(new(0.18f, 1.22f, 0.15f), new(-75, 96, -33), new(-4, 33, 5), 0.027f, -0.027f);
                    contact = Hold(new(0.03f, 0.988f, 0.39f), new(-16, 12, -12), new(19, 6, -2), 0.072f, 0.134f);
                    finish = Hold(new(-0.091f, 0.695f, 0.277f), new(16, -52, 38), new(26, -28, -9), 0.122f, 0.161f);
                    break;
                default:
                    pose = default;
                    return false;
            }
            if (attacks.Phase == AttackPhase.Windup)
            {
                pose = KatanaPose.Mix(guard, start, t);
                pose.rightStep.y += Mathf.Sin(t * Mathf.PI) * 0.062f;
            }
            else if (attacks.Phase == AttackPhase.Recovery)
                pose = KatanaPose.Mix(finish, guard, t);
            else
                pose = t < 0.48f ? KatanaPose.Mix(start, contact, t / 0.48f)
                    : KatanaPose.Mix(contact, finish, (t - 0.48f) / 0.52f);
            return true;
        }

        internal static KatanaPose Evade(KatanaPose guard, PlayerDodgeController dodge, Transform actor)
        {
            var axis = actor.InverseTransformDirection(dodge.Direction);
            var travel = Mathf.Clamp01(dodge.Elapsed / Mathf.Max(0.001f, dodge.MoveDuration));
            var recover = Mathf.Clamp01((dodge.Elapsed - dodge.MoveDuration) / Mathf.Max(0.001f, dodge.RecoveryDuration));
            var push = Mathf.Sin(travel * Mathf.PI);
            var weight = Mathf.SmoothStep(0, 1, travel * 4) * (1 - Mathf.SmoothStep(0, 1, recover));
            var lean = Hold(new(0.224f, 0.758f, 0.207f), new(-10, 78, -36),
                new(12 + 17 * axis.z, -14, -20 * axis.x), 0.126f - push * 0.04f, 0.03f);
            lean.hip.x = axis.x * 0.065f;
            lean.support = 1;
            var lead = axis * (0.087f + 0.075f * push) + Vector3.up * 0.106f * push;
            var trail = -axis * 0.118f + Vector3.up * 0.072f * Mathf.Sin(recover * Mathf.PI);
            var right = Mathf.Abs(axis.x) > 0.5f ? axis.x > 0 : axis.z >= 0;
            lean.rightStep = right ? lead : trail;
            lean.leftStep = right ? trail : lead;
            return KatanaPose.Mix(guard, lean, weight);
        }

        internal static KatanaPose Defend(PlayerDefense defense)
        {
            if (defense.ShowSuccess && !defense.IsParrying)
                return Hold(new(0.18f, 1.065f, 0.253f), new(-37, 64, -32), new(-4, 24, 5), 0.044f, 0.107f);
            if (defense.IsParrying)
                return Hold(new(0.069f, 0.99f, 0.333f), new(-29, -72, 30), new(14, -21, -6), 0.079f, 0.121f);
            return Hold(new(0.13f, 0.89f, 0.29f), new(-36, -63, 21), new(8, -9, 3), 0.055f, 0.045f);
        }

        internal static KatanaPose Stagger(KatanaPose guard, PlayerHitReaction reaction)
        {
            var broken = reaction.IsGuardBroken;
            var recoil = broken
                ? Hold(new(0.29f, 1.06f, 0.134f), new(-66, 83, -44), new(-25, 26, 13), 0.122f, -0.083f)
                : Hold(new(0.16f, 0.71f, 0.19f), new(-25, 48, -24), new(-12, 19, 6), 0.054f, -0.04f);
            recoil.support = 1;
            return KatanaPose.Mix(guard, recoil, Mathf.SmoothStep(0, 1, reaction.Remaining / 0.13f));
        }
    }
}
