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
            hip = new Vector3(0, -drop, step * 0.64f),
            leftStep = new Vector3(-0.053f, 0, -0.072f),
            rightStep = new Vector3(0.049f, 0, step * 1.22f),
            leftToe = Mathf.Max(0, step) * 124
        };

        internal static bool TrySpecial(KatanaPose guard, PlayerAttackController attacks, AttackPhase phase, float t, out KatanaPose pose)
        {
            KatanaPose start, contact, finish;
            switch (attacks.CurrentKind)
            {
                case AttackKind.Light when attacks.CurrentAttackIndex == 2:
                    // 第三刀由右胯向左肩撩起，收在高位。
                    start = Hold(new(0.3f, 0.64f, 0.18f), new(17, 106, -42), new(34, 56, 13), 0.183f, -0.083f);
                    contact = Hold(new(0.04f, 0.84f, 0.49f), new(-5, 4, -50), new(20, -4, 2), 0.105f, 0.145f);
                    finish = Hold(new(-0.095f, 1.25f, 0.235f), new(-68, -94, -23), new(-14, -51, -10), 0.014f, 0.14f);
                    start.leftStep.x -= 0.1f;
                    finish.leftToe = 24;
                    break;
                case AttackKind.Light when attacks.CurrentAttackIndex == 3:
                    // 终段高举，先沉腰再向前压下，刃尖停在地面上方。
                    start = Hold(new(0, 1.44f, 0.2f), new(-114, -9, 4), new(-18, -16, -4), 0.035f, -0.095f);
                    contact = Hold(new(0.014f, 1.04f, 0.5f), new(-6, 3, 0), new(28, 2, 0), 0.126f, 0.17f);
                    finish = Hold(new(0.064f, 0.695f, 0.39f), new(15, 12, 4), new(46, 12, 4), 0.201f, 0.212f);
                    finish.leftStep.z -= 0.096f;
                    finish.rightStep.x += 0.061f;
                    break;
                case AttackKind.Pursuit:
                    start = Hold(new(-0.09f, 0.8f, 0.24f), new(-14, -99, 48), new(19, -41, -10), 0.1f, -0.031f);
                    contact = Hold(new(0.012f, 0.847f, 0.477f), new(-4, 2, 73), new(22, 1, 0), 0.08f, 0.123f);
                    finish = Hold(new(0.273f, 0.907f, 0.207f), new(-12, 94, 56), new(18, 44, 11), 0.064f, 0.155f);
                    break;
                case AttackKind.Breaker:
                    // 断势斩先将刀举至右肩后方，再压低重心向斜下方劈落。
                    start = Hold(new(0.18f, 1.22f, 0.15f), new(-84, 109, -33), new(-10, 43, 5), 0.027f, -0.027f);
                    contact = Hold(new(0.03f, 0.988f, 0.462f), new(-16, 12, -12), new(19, 6, -2), 0.072f, 0.134f);
                    finish = Hold(new(-0.091f, 0.695f, 0.277f), new(16, -72, 38), new(33, -39, -9), 0.122f, 0.161f);
                    break;
                default:
                    pose = default;
                    return false;
            }
            var light = attacks.CurrentKind == AttackKind.Light;
            if (phase == AttackPhase.Windup)
            {
                var load = light ? Mathf.SmoothStep(0, 1, t * 1.24f) : t;
                pose = KatanaPose.Mix(guard, start, load);
                pose.rightStep.y += Mathf.Sin(t * Mathf.PI) * (light ? 0.11f : 0.062f);
            }
            else if (phase == AttackPhase.Recovery)
                pose = KatanaPose.Mix(finish, guard, light ? Mathf.InverseLerp(0.21f, 1, t) : t);
            else
                pose = t < 0.5f ? KatanaPose.Mix(start, contact, t * 2)
                    : KatanaPose.Mix(contact, finish, (t - 0.5f) * 2);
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
                : Hold(new(0.23f, 0.76f, 0.12f), new(-37, 65, -31), new(-21, 28, 10), 0.087f, -0.063f);
            recoil.support = 1;
            return KatanaPose.Mix(guard, recoil, Mathf.SmoothStep(0, 1, reaction.Remaining / 0.13f));
        }
    }
}
