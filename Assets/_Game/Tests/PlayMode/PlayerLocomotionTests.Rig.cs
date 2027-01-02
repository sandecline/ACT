#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private PlayerAttackPresentation Fighter => player.Find("Visual").GetComponent<PlayerAttackPresentation>();

        private void SelectAppearance(bool rig)
        {
            var profile = Resources.Load<KatanaRigProfile>(KatanaRigProfile.Resource);
            if (!profile || !profile.actor) Assert.Ignore("本机未安装 G4a 角色。");
            var view = Fighter;
            Assert.That(view.RigVisible, Is.True);
            view.SetRigVisible(rig);
            Assert.That(view.RigVisible, Is.EqualTo(rig));
            Assert.That(view.transform.Find("WeaponPivot/Blade").GetComponent<Renderer>().forceRenderingOff, Is.EqualTo(rig));
            Assert.That(view.Rig.Body.gameObject.activeInHierarchy, Is.EqualTo(rig));
        }

        // 只在渲染取证时隔离角色，避免正面机位被敌人遮住。立即恢复所有图层。
        private void CaptureFighter(string label)
        {
            var rig = Fighter.Rig;
            var parts = rig.Root.GetComponentsInChildren<Renderer>(true);
            var layers = System.Array.ConvertAll(parts, r => r.gameObject.layer);
            var camera = new GameObject("Pose view").AddComponent<Camera>();
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 1.03f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 8;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
                camera.cullingMask = 1 << 30;
                foreach (var r in parts) r.gameObject.layer = 30;
                using var view = new UiEvidenceCapture.View(960, 800, camera);
                foreach (var side in new[] { false, true })
                {
                    camera.transform.position = player.TransformPoint(side ? new Vector3(-4, 1.1f, 0.8f) : new Vector3(0.8f, 1.1f, 4));
                    camera.transform.LookAt(player.position + Vector3.up * 0.78f);
                    view.Save($"Character/{label}{(side ? "Side" : "Front")}.png");
                }
            }
            finally
            {
                for (var i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
                Object.Destroy(camera.gameObject);
            }
            Debug.Log($"[G4c] {label} 右 {rig.GripError:F4} 左 {rig.SupportError:F4} 入鞘 {rig.Docked}");
            Assert.That(rig.SupportError, Is.LessThan(0.025f), label);
            Assert.That(rig.GripError, Is.LessThan(0.025f), label);
            Assert.That(rig.Root.localPosition.sqrMagnitude, Is.LessThan(0.000001f));
        }

        private void RecordFighter(List<double> points, string label, bool rig)
        {
            var target = EnemyAttack.GetComponent<DamageReceiver>();
            var p = player.position;
            points.AddRange(new double[] { p.x, p.y, p.z, Attack.Elapsed, (int)Attack.Phase, target.HitCount,
                target.TotalDamage, EnemyAttack.Posture.Current, Attack.Stamina.Current, Attack.Spirit.Current,
                PlayerReceiver.HitCount, PlayerReceiver.TotalDamage, Attack.Stance.Active ? 1 : 0,
                Attack.Iai.Succeeded ? 1 : 0, HitReaction.IsStunned ? 1 : 0 });
            // 侧面机位销毁要等到帧末。直接指定游戏相机，避免误选临时机位拍到空背景。
            var camera = UnityEngine.Camera.main;
            Assert.That(camera, Is.Not.Null);
            using (var game = new UiEvidenceCapture.View(1920, 1080, camera))
                game.Save($"Character/{label}{(rig ? "Combat" : "Gray")}.png");
            if (rig) CaptureFighter(label);
        }

        [UnityTest]
        public IEnumerator RigMotionFirstCutStanceDrawAndInterruptMatchGraybox()
        {
            Time.captureDeltaTime = 1f / 60;
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup("{}", "{}", "{}", spirit: "{\"light1\":100}");
            var baseline = new List<double>();
            foreach (var rig in new[] { false, true })
            {
                var samples = rig ? new List<double>() : baseline;
                yield return ReloadForAttackConfig();
                SelectAppearance(rig);
                yield return Frames(2);
                var start = Time.frameCount;
                yield return ClickLight();
                float maxGap = 0;
                for (var i = 0; i < 90 && Attack.Elapsed < Attack.Timing.Windup + Attack.Timing.Active * 0.55f; i++)
                {
                    yield return null;
                    if (rig) maxGap = Mathf.Max(maxGap, Fighter.Rig.SupportError);
                }
                if (rig)
                {
                    Debug.Log($"[G4c] 第一刀至有效段中部最大左手偏差 {maxGap:F4}");
                    Assert.That(maxGap, Is.LessThan(0.025f));
                }
                Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Active));
                RecordFighter(samples, "Cut", rig);
                yield return WaitForAttackEnd();
                samples.Add(Time.frameCount - start);
                yield return PressTechnique();
                for (var i = 0; i < 90 && Attack.Stance.Progress < 0.54f; i++) yield return null;
                RecordFighter(samples, "Sheathe", rig);
                yield return WaitForSheathed();
                yield return Frames(2);
                RecordFighter(samples, "Ready", rig);
                if (rig) Assert.That(Fighter.Rig.Docked, Is.True);
                Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
                yield return ClickLight();
                Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.DrawSlash));
                yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.68f);
                RecordFighter(samples, "Draw", rig);
                yield return WaitForAttackEnd();
                yield return Frames(2);
                samples.Add(Time.frameCount - start);
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(2));
                Assert.That(Attack.Spirit.Current, Is.EqualTo(115));
                if (rig) Assert.That(Fighter.Rig.Blade.parent, Is.SameAs(Fighter.Rig.Grip));
                yield return ClickLight();
                Assert.That(StrikeFrom(0), Is.True);
                yield return Frames(2);
                Assert.That(HitReaction.IsStunned && !Attack.IsAttacking, Is.True);
                RecordFighter(samples, "Hit", rig);
                if (rig) Assert.That(samples, Is.EqualTo(baseline).Within(0.001));
            }
        }

        [UnityTest]
        public IEnumerator RigMotionLightFinishersAndThrustKeepBothGrips()
        {
            Time.captureDeltaTime = 1f / 60;
            SelectAppearance(true);
            for (var index = 0; index < 5; index++)
            {
                if (index == 4) yield return ClickHeavy();
                else
                {
                    yield return ClickLight();
                    Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
                }
                if (index >= 2)
                {
                    var label = index == 4 ? "Thrust" : "Light" + (index + 1);
                    yield return WaitForCancelElapsed(Attack.Timing.Windup * 0.86f);
                    CaptureFighter(label + "Windup");
                    yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.52f);
                    CaptureFighter(label + "Contact");
                }
                yield return WaitForAttackEnd();
            }
        }

        [UnityTest]
        public IEnumerator RigMotionIaiAndStanceBreakMatchGraybox()
        {
            Time.captureDeltaTime = 1f / 60;
            using var file = new AttackConfigFile();
            file.UseForReloads();
            var baseline = new List<double>();
            foreach (var rig in new[] { false, true })
            {
                var samples = rig ? new List<double>() : baseline;
                yield return PrepareIai(file, 100);
                SelectAppearance(rig);
                yield return Frames(2);
                yield return ChargeIai(1);
                var start = Time.frameCount;
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                for (var i = 0; i < 180 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.095f; i++)
                    yield return null;
                yield return ReleaseIai();
                yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.7f);
                Assert.That(Attack.Iai.Succeeded && Attack.Iai.Protected, Is.True);
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(40));
                RecordFighter(samples, "Flash", rig);
                yield return WaitForAttackEnd();
                samples.Add(Time.frameCount - start);
                yield return PrepareIai(file, 100);
                SelectAppearance(rig);
                yield return Frames(2);
                if (rig) Assert.That(Fighter.Rig.Docked, Is.True);
                Assert.That(StrikeFrom(0), Is.True);
                yield return Frames(2);
                Assert.That(HitReaction.IsStunned && !Attack.Stance.Active, Is.True);
                RecordFighter(samples, "Break", rig);
                yield return Frames(50);
                Assert.That(HitReaction.IsStunned, Is.False);
                if (rig)
                {
                    Assert.That(Fighter.Rig.Blade.parent, Is.SameAs(Fighter.Rig.Grip));
                    Assert.That(Fighter.Rig.SupportError, Is.LessThan(0.025f));
                    Assert.That(samples, Is.EqualTo(baseline).Within(0.001));
                }
            }
        }

        [UnityTest]
        public IEnumerator RigMotionFeetWalkRunDodgeAndReturnMatchGraybox()
        {
            Time.captureDeltaTime = 1f / 60;
            var baseline = new List<double>();
            foreach (var rig in new[] { false, true })
            {
                var samples = rig ? new List<double>() : baseline;
                yield return ReloadForAttackConfig();
                SelectAppearance(rig);
                Teleport(new Vector3(-4, 0, -6));
                yield return Frames(8);
                RecordFighter(samples, "Stand", rig);
                var actor = Fighter.Rig;
                var foot = actor.Root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightFoot);
                var rest = player.InverseTransformPoint(foot.position);
                SetKeys(Key.W);
                yield return Frames(14);
                RecordFighter(samples, "Walk", rig);
                if (rig) Assert.That(Vector3.Distance(rest, player.InverseTransformPoint(foot.position)), Is.GreaterThan(0.04f));
                SetKeys(Key.W, Key.LeftCtrl);
                yield return Frames(16);
                RecordFighter(samples, "Run", rig);
                if (rig) Assert.That(actor.Blade.gameObject.activeInHierarchy, Is.True);
                SetKeys(Key.W, Key.LeftShift);
                yield return Frames(4);
                Assert.That(Dodge.IsDodging, Is.True);
                RecordFighter(samples, "Dodge", rig);
                SetKeys();
                yield return Frames(60);
                RecordFighter(samples, "Return", rig);
                Assert.That(Dodge.IsDodging, Is.False);
                if (rig)
                {
                    Assert.That(actor.Blade.parent, Is.SameAs(actor.Grip));
                    Assert.That(samples, Is.EqualTo(baseline).Within(0.001));
                }
            }
        }
    }
}
#endif
