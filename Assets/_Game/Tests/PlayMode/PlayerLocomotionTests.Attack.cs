using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private PlayerAttackController Attack => player.GetComponent<PlayerAttackController>();

        [UnityTest]
        public IEnumerator LightAttackUsesContactFeedbackOnceAndMissHasNone()
        {
            var spark = player.Find("CombatFeedback/Spark0").GetComponent<LineRenderer>();
            var stroke = player.Find("CombatFeedback/CutStroke").GetComponent<LineRenderer>();
            Teleport(new Vector3(-4, 0, -4));
            yield return ClickLight();
            for (var i = 0; i < 60 && Attack.IsAttacking; i++)
            {
                Assert.That(spark.enabled || stroke.enabled, Is.False);
                yield return null;
            }
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(4);
            yield return ClickLight();
            for (var i = 0; i < 35 && !spark.enabled; i++) yield return null;
            Assert.That(spark.enabled && stroke.enabled, Is.True);
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
            UiEvidenceCapture.Save("Readability/LightHit.png");
            yield return WaitForAttackEnd();
            Assert.That(spark.enabled || stroke.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator LightAttackFourStagesShowCurrentSwingAndActualContact()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(3);
            var label = HudPart<UnityEngine.UI.Text>("CurrentLight");
            var trail = player.Find("CombatFeedback/LightBladeTrail").GetComponent<MeshRenderer>();
            var target = EnemyAttack.GetComponent<DamageReceiver>();
            var capture = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-captureLight") >= 0;
            using var view = capture ? new UiEvidenceCapture.View(960, 540) : null;
            var actor = Fighter;
            var recording = capture ? actor.StartCoroutine(CaptureLightFrames(view)) : null;
            try
            {
                for (var index = 0; index < 4; index++)
                {
                    yield return ClickLight();
                    yield return Frames(2);
                    Assert.That(label.gameObject.activeInHierarchy, Is.True);
                    Assert.That(label.text, Does.StartWith($"{index + 1} / 4"));
                    Assert.That(label.color, Is.EqualTo(Color.white));
                    yield return WaitForCancelElapsed(Attack.Timing.Windup * 0.65f);
                    UiEvidenceCapture.Save($"Light/Load{index + 1}.png");
                    for (var i = 0; i < 50 && target.HitCount <= index; i++) yield return null;
                    yield return Frames(2);
                    Assert.That(target.HitCount, Is.EqualTo(index + 1));
                    Assert.That(label.color, Is.Not.EqualTo(Color.white));
                    if (Fighter.RigVisible) Assert.That(trail.enabled, Is.True);
                    UiEvidenceCapture.Save($"Light/Hit{index + 1}.png");
                    yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd + 0.045f);
                    UiEvidenceCapture.Save($"Light/Follow{index + 1}.png");
                    yield return WaitForAttackEnd();
                }
                yield return Frames(2);
            }
            finally
            {
                if (actor && recording != null) actor.StopCoroutine(recording);
            }
            Assert.That(label.gameObject.activeInHierarchy || trail.enabled, Is.False);
            Assert.That(target.TotalDamage, Is.EqualTo(66));
        }

        private static IEnumerator CaptureLightFrames(UiEvidenceCapture.View view)
        {
            // 和居合对照沿用固定 60 Hz，只在显式要求时保存连续画面。
            for (var frame = 0; frame < 300; frame++)
            {
                view.Save($"Light/Frames/{frame:D3}.png");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator LightAttackHasPhasesAnimationAndOneHitPerReceiver()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var extra = receiver.gameObject.AddComponent<BoxCollider>();
            extra.center = new Vector3(0, 1, 0);
            extra.size = new Vector3(0.5f, 1, 0.5f);
            Physics.SyncTransforms();
            var blade = player.Find("Visual/WeaponPivot");
            var idle = blade.localRotation;
            yield return ClickLight();
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(receiver.HitCount, Is.Zero);
            yield return Frames(5);
            Assert.That(Quaternion.Angle(idle, blade.localRotation), Is.GreaterThan(5));
            var sawActive = false;
            var sawRecovery = false;
            for (var frame = 0; frame < 45; frame++)
            {
                yield return null;
                sawActive |= Attack.Phase == AttackPhase.Active;
                sawRecovery |= Attack.Phase == AttackPhase.Recovery;
            }
            Assert.That(sawActive && sawRecovery, Is.True);
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Idle));
            Assert.That(receiver.HitCount, Is.EqualTo(1), "多个碰撞体和多个生效帧只能结算一次。");
            Assert.That(receiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Quaternion.Angle(idle, blade.localRotation), Is.LessThan(0.1f));
            yield return ClickLight();
            yield return Frames(45);
            Assert.That(receiver.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator HoldingOrClickingTooEarlyDoesNotQueueAnotherAttack()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(90);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            yield return ClickLight();
            yield return ClickLight();
            yield return Frames(70);
            Assert.That(receiver.HitCount, Is.EqualTo(2), "按住不连发；过早输入在收招前过期，不自动接下一击。");
        }

        [UnityTest]
        public IEnumerator AttackStopsHorizontalMovementButKeepsGravityAndRecovers()
        {
            Teleport(new Vector3(-6, 2, -6));
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(4);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.True);
            var position = player.position;
            var rotation = player.rotation;
            yield return Frames(12);
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            Assert.That(player.position.y, Is.LessThan(position.y));
            Assert.That(Quaternion.Angle(rotation, player.rotation), Is.LessThan(0.01f));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(50);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(1));
        }

        [UnityTest]
        public IEnumerator LightAttackRejectsBehindOutOfRangeAndBlockedTargets()
        {
            Teleport(Vector3.zero);
            var left = Target("TargetLeft");
            var center = Target("TargetCenter");
            var right = Target("TargetRight");
            left.transform.position = new Vector3(0, 0, -1);
            center.transform.position = new Vector3(0, 0, 3);
            right.transform.position = new Vector3(0, 0, 1.4f);
            var wall = new GameObject("AttackOcclusionTest");
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = new Vector3(0, 1, 0.7f);
                wall.AddComponent<BoxCollider>().size = new Vector3(2, 2, 0.1f);
                Physics.SyncTransforms();
                yield return ClickLight();
                yield return Frames(45);
                foreach (var target in new[] { left, center, right })
                    Assert.That(target.GetComponent<DamageReceiver>().HitCount, Is.Zero);
                wall.SetActive(false);
                Physics.SyncTransforms();
                yield return ClickLight();
                yield return Frames(45);
                Assert.That(right.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator FocusFreezesAttackWhileDisableCancelsIt()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            reader.SendMessage("OnApplicationFocus", false);
            var elapsed = Attack.Elapsed;
            yield return Frames(45);
            Assert.That(Attack.IsAttacking, Is.True);
            Assert.That(Attack.Elapsed, Is.EqualTo(elapsed));
            Assert.That(receiver.HitCount, Is.Zero);
            yield return ResumeAfterFocus();
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            yield return ClickLight();
            Attack.enabled = false;
            yield return Frames(45);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Attack.enabled = true;
            yield return ClickLight();
            yield return Frames(45);
            Assert.That(receiver.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FrameCrossingTheEntireActiveWindowStillHitsOnce()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            Time.captureDeltaTime = 0.32f;
            yield return Frames(3);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator HitFeedbackUsesPropertyBlockAndRestoresSharedMaterialColor()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var target = Target("TargetCenter");
            var receiver = target.GetComponent<DamageReceiver>();
            var visual = target.transform.Find("Visual").GetComponent<Renderer>();
            var normal = visual.sharedMaterial.GetColor("_BaseColor");
            yield return ClickLight();
            for (var i = 0; i < 25 && receiver.HitCount == 0; i++)
                yield return null;
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            var properties = new MaterialPropertyBlock();
            visual.GetPropertyBlock(properties);
            Assert.That(properties.GetColor("_BaseColor"), Is.Not.EqualTo(normal));
            Assert.That(visual.sharedMaterial.GetColor("_BaseColor"), Is.EqualTo(normal));
            yield return Frames(20);
            visual.GetPropertyBlock(properties);
            var restored = properties.GetColor("_BaseColor");
            var difference = Vector4.Distance(restored, normal);
            TestContext.WriteLine($"Hit feedback color difference={difference:R}; normal={normal.ToString("F9")}; restored={restored.ToString("F9")}");
            // 属性块读写允许浮点舍入；共享材质本身仍在上方检查完全不变。
            Assert.That(difference, Is.LessThan(0.000001f));
        }

        private IEnumerator ClickLight()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }
    }
}
