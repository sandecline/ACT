using System.Collections;
using UnityARPG.Enemy;
using UnityARPG.Player;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 死亡时仅保留无碰撞的外观。原 Visual 和所有战斗组件仍按生命规则立即停用。
    internal sealed class DefeatMotion
    {
        internal const float Duration = 0.9f;
        private readonly Transform root, parent;
        private readonly Vector3 localPosition, scale;
        private readonly Quaternion localRotation;
        private readonly KatanaRig hero;
        private readonly BossRig boss;
        private readonly KatanaPose start;
        private readonly Vector3 swordStart;
        private readonly Quaternion swordRotation;
        private readonly bool grounded;

        internal static DefeatMotion Begin(Transform actor, GameObject visual)
        {
            var player = visual.GetComponentInChildren<PlayerAttackPresentation>();
            if (player && player.RigVisible) return new DefeatMotion(actor, player.Rig, null);
            var enemy = visual.GetComponentInChildren<EnemyAttackPresentation>();
            if (enemy && enemy.RigVisible && enemy.Rig.Collapse) return new DefeatMotion(actor, null, enemy.Rig);
            return null;
        }

        private DefeatMotion(Transform actor, KatanaRig fighter, BossRig knight)
        {
            hero = fighter;
            boss = knight;
            root = hero?.Root ?? boss.Root;
            parent = root.parent;
            localPosition = root.localPosition;
            localRotation = root.localRotation;
            scale = root.localScale;
            root.SetParent(actor, true);
            if (hero != null)
            {
                start = hero.CurrentPose;
                // 被摔落致死时沿用贴地姿态，避免先站起来再倒下。
                grounded = Vector3.Dot(root.up, actor.up) < 0.65f;
            }
            else
            {
                boss.BeginCollapse();
                swordStart = boss.Sword.localPosition;
                swordRotation = boss.Sword.localRotation;
            }
        }

        internal IEnumerator Play()
        {
            var elapsed = 0f;
            while (root && elapsed < Duration)
            {
                yield return null;
                if (!root) yield break;
                elapsed += Time.deltaTime;
                if (hero != null) Fall(elapsed / Duration);
                else DropSword(elapsed);
            }
        }

        private void Fall(float time)
        {
            var sink = Mathf.SmoothStep(0, 1, time / 0.28f);
            var tip = grounded ? 1 : Mathf.SmoothStep(0, 1, (time - 0.19f) / 0.68f);
            var settle = Mathf.Sin(Mathf.Clamp01((time - 0.78f) / 0.22f) * Mathf.PI);
            var recoil = new KatanaPose
            {
                hand = new Vector3(0.28f, 0.76f, 0.2f), angle = Quaternion.Euler(-11, 72, -24),
                torso = new Vector3(-18, 18, 6), hip = new Vector3(0, -0.15f, -0.07f),
                leftStep = new Vector3(-0.033f, 0, 0.08f), rightStep = new Vector3(0.032f, 0, -0.05f),
                support = 1
            };
            var down = new KatanaPose
            {
                hand = new Vector3(0.44f, 0.64f, -0.135f), angle = Quaternion.Euler(49, 84, -69),
                torso = new Vector3(3, 4, -4), hip = new Vector3(0, -0.04f, -0.043f),
                leftStep = new Vector3(-0.13f, 0.086f, -0.18f), rightStep = new Vector3(0.04f, 0.03f, -0.22f),
                leftToe = 32, rightToe = 51, support = 1
            };
            var pose = KatanaPose.Mix(KatanaPose.Mix(start, recoil, sink), down, tip);
            if (start.seat > 0.99f) pose.seat = 1;
            root.SetLocalPositionAndRotation(Vector3.up * (0.31f * tip + 0.033f * settle),
                Quaternion.Euler(-88 * tip + 3 * settle, 0, -5 * tip));
            hero.Apply(pose);
        }

        private void DropSword(float elapsed)
        {
            boss.CollapseAt(Mathf.Clamp01(elapsed / boss.Collapse.length));
            var t = Mathf.Clamp01((elapsed - 0.06f) / 0.46f);
            var landing = new Vector3(0.66f, 0.066f, 0.15f);
            var p = Vector3.Lerp(swordStart, landing, t);
            p.y = Mathf.Lerp(swordStart.y, landing.y, t * t)
                + 0.065f * Mathf.Sin(Mathf.Clamp01((elapsed - 0.52f) / 0.17f) * Mathf.PI);
            var angle = Quaternion.Euler(90, 21, 0);
            boss.Sword.SetLocalPositionAndRotation(p, Quaternion.Slerp(swordRotation, angle, Mathf.Sqrt(t)));
        }

        internal void Restore()
        {
            if (!root || !parent) return;
            root.SetParent(parent, false);
            root.SetLocalPositionAndRotation(localPosition, localRotation);
            root.localScale = scale;
            if (hero != null) hero.Apply(KatanaPose.Guard);
            else boss.Reset();
        }
    }
}
