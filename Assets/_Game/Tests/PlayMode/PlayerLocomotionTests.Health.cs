using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator DamageClampsHealthRejectsInvalidValuesAndKillsOnce()
        {
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var health = receiver.Health;
            var deaths = 0;
            health.Died += () => deaths++;
            Assert.That(health.Current, Is.EqualTo(100));
            foreach (var value in new[] { 0, -1, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                Assert.That(receiver.TryReceiveDamage(value), Is.False);
            Assert.That(receiver.HitCount, Is.Zero);
            Assert.That(receiver.TryReceiveDamage(30), Is.True);
            Assert.That(health.Current, Is.EqualTo(70));
            Assert.That(receiver.TryReceiveDamage(999), Is.True);
            Assert.That(health.Current, Is.Zero);
            Assert.That(receiver.TotalDamage, Is.EqualTo(100));
            Assert.That(receiver.HitCount, Is.EqualTo(2));
            Assert.That(receiver.TryReceiveDamage(10), Is.False);
            Assert.That(deaths, Is.EqualTo(1));
            yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator FatalLightAttackRemovesCollisionAndLockWithoutRetargeting()
        {
            yield return PressLock();
            var target = Target("TargetCenter");
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            var receiver = target.GetComponent<DamageReceiver>();
            receiver.TryReceiveDamage(90);
            var extra = target.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(receiver.Health.Current, Is.Zero);
            Assert.That(receiver.HitCount, Is.EqualTo(2), "多碰撞体和多个生效帧只能产生一次致命命中。");
            Assert.That(target.IsValid, Is.False);
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(target.transform.Find("Visual").gameObject.activeSelf, Is.False);
            foreach (var collider in target.GetComponentsInChildren<Collider>(true))
                Assert.That(collider.enabled, Is.False);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(100));
            Assert.That(Target("TargetLeft").GetComponent<ActorHealth>().Current, Is.EqualTo(100));
            Assert.That(Target("TargetRight").GetComponent<ActorHealth>().Current, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator IndividualHealthResetClearsStatisticsFlashAndRestoresLivingTarget()
        {
            var target = Target("TargetCenter");
            var receiver = target.GetComponent<DamageReceiver>();
            var renderer = target.transform.Find("Visual").GetComponent<Renderer>();
            var colorId = Shader.PropertyToID("_BaseColor");
            var properties = new MaterialPropertyBlock();
            receiver.TryReceiveDamage(10);
            receiver.Health.ResetForEncounter();
            renderer.GetPropertyBlock(properties);
            Assert.That(Vector4.Distance(properties.GetColor(colorId), renderer.sharedMaterial.GetColor(colorId)),
                Is.LessThan(0.00001f), "材质属性块颜色经引擎转换后允许浮点舍入误差。");
            receiver.TryReceiveDamage(100);
            Assert.That(target.IsValid, Is.False);
            receiver.Health.ResetForEncounter();
            yield return Frames(2);
            Assert.That(receiver.Health.Current, Is.EqualTo(100));
            Assert.That(receiver.TotalDamage, Is.Zero);
            Assert.That(receiver.HitCount, Is.Zero);
            Assert.That(target.IsValid, Is.True);
            Assert.That(renderer.gameObject.activeSelf, Is.True);
            Assert.That(target.GetComponent<Collider>().enabled, Is.True);
            Assert.That(target.GetComponent<TargetHitFeedback>().enabled, Is.True);
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
        }

        [UnityTest]
        public IEnumerator IndividualResetPreservesPreviouslyDisabledComponents()
        {
            var target = Target("TargetCenter");
            var extra = target.gameObject.AddComponent<BoxCollider>();
            extra.enabled = false;
            var feedback = target.GetComponent<TargetHitFeedback>();
            feedback.enabled = false;
            var visual = target.transform.Find("Visual").gameObject;
            visual.SetActive(false);
            var receiver = target.GetComponent<DamageReceiver>();
            receiver.TryReceiveDamage(100);
            receiver.Health.ResetForEncounter();
            yield return Frames(2);
            Assert.That(extra.enabled, Is.False);
            Assert.That(feedback.enabled, Is.False);
            Assert.That(visual.activeSelf, Is.False);
            Assert.That(target.GetComponent<CapsuleCollider>().enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator DisabledHealthOrReceiverRejectsDamageWithoutChangingCounters()
        {
            var receiver = player.GetComponent<DamageReceiver>();
            receiver.enabled = false;
            Assert.That(receiver.TryReceiveDamage(10), Is.False);
            receiver.enabled = true;
            receiver.Health.enabled = false;
            Assert.That(receiver.TryReceiveDamage(10), Is.False);
            receiver.Health.enabled = true;
            Assert.That(receiver.Health.Current, Is.EqualTo(100));
            Assert.That(receiver.HitCount, Is.Zero);
            Assert.That(receiver.TryReceiveDamage(10), Is.True);
            Assert.That(receiver.Health.Current, Is.EqualTo(90));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerDeathCancelsChargeMovementAndLockUntilReset()
        {
            yield return PressLock();
            yield return HoldHeavy();
            var receiver = player.GetComponent<DamageReceiver>();
            receiver.TryReceiveDamage(100);
            var stopped = player.position;
            var rig = GameObject.Find("PlayerCameraRig").transform;
            yield return Frames(2);
            var cameraAngle = rig.rotation;
            SetKeys(Key.W, Key.LeftCtrl);
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(500, 0));
            yield return Frames(70);
            Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(reader.Move, Is.EqualTo(Vector2.zero));
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(motor.enabled, Is.False);
            Assert.That(controller.enabled, Is.False);
            Assert.That(player.Find("Visual").gameObject.activeSelf, Is.False);
            Assert.That(Vector3.Distance(stopped, player.position), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(cameraAngle, rig.rotation), Is.LessThan(0.01f));
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            receiver.Health.ResetForEncounter();
            yield return Frames(3);
            Assert.That(reader.IsGameplayActive, Is.True);
            Assert.That(motor.enabled && controller.enabled && Attack.enabled && Lock.enabled, Is.True);
            Assert.That(Attack.IsAttacking, Is.False, "复活不能重放死亡前的蓄力或松开输入。");
            yield return ClickLight();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Light));
        }

        [UnityTest]
        public IEnumerator PlayerDeathDiscardsBufferedAttackAndCombo()
        {
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Light));
            player.GetComponent<DamageReceiver>().TryReceiveDamage(100);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            player.GetComponent<ActorHealth>().ResetForEncounter();
            yield return Frames(30);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator MenuRestartReloadsFullEncounterAndConsumesConcurrentAttack()
        {
            Teleport(new Vector3(2, 0, 0));
            var target = Target("TargetCenter");
            target.GetComponent<DamageReceiver>().TryReceiveDamage(100);
            Target("TargetLeft").transform.position += Vector3.right;
            player.GetComponent<DamageReceiver>().TryReceiveDamage(30);
            yield return Look(new Vector2(120, 0));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            yield return Frames(60);
            Assert.That(Attack.IsAttacking, Is.False, "重置同帧的攻击不能带入新场景。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")), "重载后目标注册表应可正常锁定。");
        }

        [UnityTest]
        public IEnumerator MenuRestartWorksAfterPlayerDeathAndHoldingDoesNotReloadAgain()
        {
            yield return HoldHeavy();
            player.GetComponent<DamageReceiver>().TryReceiveDamage(100);
            Assert.That(reader.IsGameplayActive, Is.False);
            yield return ReloadEncounterForTest(false);
            AssertRestoredEncounter();
            var restoredPlayer = player;
            reader.SendMessage("OnApplicationFocus", true);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Capture();
            yield return Frames(70);
            Assert.That(restoredPlayer != null && GameObject.Find("Player").transform == restoredPlayer, Is.True);
            Assert.That(Attack.IsAttacking, Is.False);
            SetKeys();
            yield return Frames(2);
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
        }

        [UnityTest]
        public IEnumerator HealingIsIgnoredUntilExplicitFocusResume()
        {
            var original = player;
            reader.SendMessage("OnApplicationFocus", false);
            SetKeys(Key.R);
            yield return Frames(5);
            Assert.That(original != null && !reader.HealPressed, Is.True);
            SetKeys();
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
            SetKeys(Key.R);
            yield return Frames(5);
            Assert.That(original != null && !reader.HealPressed, Is.True);
            SetKeys();
            yield return ResumeAfterFocus();
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
        }

        private IEnumerator ReloadEncounterForTest(bool release = true)
        {
            var previousPlayer = player;
            Object.FindFirstObjectByType<CombatSandboxReset>().RestartEncounter();
            if (!release) SetKeys(Key.R);
            for (var frame = 0; frame < 120 && previousPlayer != null; frame++)
                yield return null;
            Assert.That(previousPlayer == null, Is.True, "菜单重开应卸载旧场景。");
            for (var frame = 0; frame < 120 && GameObject.Find("Player") == null; frame++)
                yield return null;
            player = GameObject.Find("Player").transform;
            reader = player.GetComponent<PlayerInputReader>();
            motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            if (release) SetKeys();
            yield return Frames(3);
        }

        private void AssertRestoredEncounter()
        {
            Assert.That(player.GetComponent<ActorHealth>().Current, Is.EqualTo(100));
            Assert.That(player.GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Vector3.Distance(player.position, new Vector3(0, 0, -5)), Is.LessThan(0.08f));
            Assert.That(player.Find("Visual").gameObject.activeSelf, Is.True);
            Assert.That(motor.enabled && controller.enabled && Attack.enabled && Lock.enabled, Is.True);
            Assert.That(Attack.IsAttacking || Lock.IsLocked, Is.False);
            foreach (var name in new[] { "TargetLeft", "TargetCenter", "TargetRight" })
            {
                var target = Target(name);
                Assert.That(target.GetComponent<ActorHealth>().Current, Is.EqualTo(100));
                Assert.That(target.GetComponent<DamageReceiver>().HitCount, Is.Zero);
                Assert.That(target.GetComponent<DamageReceiver>().TotalDamage, Is.Zero);
                Assert.That(target.IsValid && target.transform.Find("Visual").gameObject.activeSelf, Is.True);
            }
            Assert.That(Target("TargetLeft").transform.position, Is.EqualTo(new Vector3(-4, 0, 3)));
            Assert.That(Mathf.DeltaAngle(0, GameObject.Find("PlayerCameraRig").transform.eulerAngles.y), Is.EqualTo(0).Within(0.1f));
        }
    }
}
