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
        [UnityTest]
        public IEnumerator LockedDodgeCounterattackAndRetreatWorkAtThreeTimeSteps()
        {
            yield return PressLock();
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                EnemyAttack.enabled = false;
                PlayerReceiver.Health.ResetForEncounter();
                EnemyAttack.GetComponent<DamageReceiver>().Health.ResetForEncounter();
                SetKeys();
                Teleport(new Vector3(0, 0, 3.6f));
                yield return Frames(3);
                yield return BeginDodgeAgainstLiveEnemy(0.075f);
                yield return WaitForDodgeEnd();
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.Zero);
                yield return WaitForAttackEnd();
                var target = EnemyAttack.GetComponent<DamageReceiver>();
                Assert.That(target.TotalDamage, Is.EqualTo(10));
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(Dodge.CooldownRemaining, Is.Zero);
                var start = player.position;
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                Assert.That(Dodge.IsDodging, Is.True);
                SetKeys();
                yield return WaitForDodgeEnd();
                var retreat = HorizontalDistance(start, player.position);
                Assert.That(retreat, Is.EqualTo(3).Within(0.02f));
                AssertFacingTarget();
                yield return Frames(Mathf.CeilToInt(1.5f / step));
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
                Assert.That(target.HitCount, Is.EqualTo(1));
                Assert.That(EnemyAttack.IsAttacking, Is.False);
                Debug.Log($"[DefenseJoint] simulated step={step:F6}s, playerHP={PlayerReceiver.Health.Current}, enemyDamage={target.TotalDamage}, retreat={retreat:F6}m");
            }
        }

        [UnityTest]
        public IEnumerator SwitchingAndDestroyingLockTargetDuringDodgePreservesCommittedMotion()
        {
            yield return PressLock();
            var start = player.position;
            SetKeys(Key.D, Key.LeftShift);
            yield return Frames(2);
            SetKeys();
            var direction = Dodge.Direction;
            yield return Look(new Vector2(100, 0));
            yield return Frames(2);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetRight")));
            Assert.That(Vector3.Distance(Dodge.Direction, direction), Is.LessThan(0.0001f));
            Object.Destroy(Lock.CurrentTarget.gameObject);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Vector3.Distance(Dodge.Direction, direction), Is.LessThan(0.0001f));
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var yaw = rig.eulerAngles.y;
            yield return Look(new Vector2(100, 0));
            yield return Frames(2);
            Assert.That(Mathf.DeltaAngle(yaw, rig.eulerAngles.y), Is.EqualTo(12).Within(0.1f));
            yield return WaitForDodgeEnd();
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3).Within(0.02f));
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable, Is.False);
        }

        [UnityTest]
        public IEnumerator LiveHitDuringDodgeDiscardsHeldRetryThenFreshBackstepEscapes()
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(3);
            yield return BeginDodgeAgainstLiveEnemy(0.2f);
            yield return WaitForLivePlayerHits(1);
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable, Is.False);
            var stopped = player.position;
            SetKeys(Key.LeftShift);
            yield return Frames(50);
            Assert.That(HitReaction.IsStunned || Dodge.IsDodging, Is.False);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return Frames(90);
            Assert.That(HorizontalDistance(stopped, player.position), Is.EqualTo(3).Within(0.02f));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            Assert.That(EnemyAttack.IsAttacking, Is.False);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            AssertFacingTarget();
        }

        [UnityTest]
        public IEnumerator FocusLossDuringLiveProtectedDodgeConsumesMixedRecaptureInputs()
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(3);
            yield return BeginDodgeAgainstLiveEnemy(0.075f);
            for (var frame = 0; frame < 30 && !Dodge.IsInvulnerable; frame++)
                yield return null;
            Assert.That(Dodge.IsInvulnerable, Is.True);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            reader.SendMessage("OnApplicationFocus", false);
            var stopped = player.position;
            Assert.That(Dodge.IsDodging && EnemyAttack.IsAttacking && !Lock.IsLocked, Is.True);
            var elapsed = Dodge.Elapsed;
            yield return Frames(90);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(60);
            Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(20);
            Assert.That(reader.IsGameplayActive || Attack.IsAttacking, Is.False);
            Assert.That(Dodge.Elapsed, Is.EqualTo(elapsed));
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return ResumeAfterFocus();
            Assert.That(Dodge.IsInvulnerable, Is.True);
            yield return WaitForDodgeEnd();
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            // 正向闪避会抵住目标，验证保护、收招和下一次有效反击。
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator RepeatedResetDuringLiveDodgeProtectionAndRecoveryClearsMixedRequests()
        {
            for (var round = 0; round < 2; round++)
            {
                yield return PressLock();
                Teleport(new Vector3(0, 0, 3.6f));
                yield return Frames(3);
                yield return BeginDodgeAgainstLiveEnemy(0.075f);
                for (var frame = 0; frame < 40 && (round == 0 ? !Dodge.IsInvulnerable : Dodge.Phase != DodgePhase.Recovery); frame++)
                    yield return null;
                Assert.That(round == 0 ? Dodge.IsInvulnerable : Dodge.Phase == DodgePhase.Recovery, Is.True);
                var oldPlayer = player;
                var oldEnemy = EnemyAttack;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return ReloadEncounterForTest();
                Assert.That(oldPlayer == null && oldEnemy == null, Is.True);
                AssertRestoredEncounter();
                Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable || HitReaction.IsStunned, Is.False);
                Assert.That(Dodge.CooldownRemaining, Is.Zero);
                Assert.That(GameObject.Find("Player").GetComponents<PlayerDodgeController>().Length, Is.EqualTo(1));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                reader.SendMessage("OnApplicationFocus", true);
                yield return Capture();
                Assert.That(Attack.IsAttacking || Dodge.IsDodging, Is.False);
            }
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForLivePlayerHits(1);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator FatalLiveHitAfterProtectionEndsStopsEncounterUntilReset()
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            // 仅用直接伤害准备低血量；最终致命命中必须来自场景敌人的攻击。
            Assert.That(PlayerReceiver.TryReceiveDamage(90), Is.True);
            yield return Frames(25);
            yield return BeginDodgeAgainstLiveEnemy(0.2f);
            yield return WaitForEnemyPhase(AttackPhase.Active);
            Assert.That(Dodge.IsInvulnerable, Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(10));
            yield return WaitForLivePlayerHits(2);
            Assert.That(PlayerReceiver.Health.IsAlive, Is.False);
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable || Attack.IsAttacking || EnemyAttack.IsAttacking, Is.False);
            Assert.That(reader.IsGameplayActive || Lock.IsLocked || motor.enabled || controller.enabled, Is.False);
            var stopped = player.position;
            SetKeys(Key.W, Key.LeftShift);
            yield return Frames(50);
            Assert.That(PlayerReceiver.Health.IsAlive || Dodge.IsInvulnerable, Is.False);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable, Is.False);
        }

        private IEnumerator BeginDodgeAgainstLiveEnemy(float leadTime)
        {
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var frame = 0; frame < 180 && EnemyAttack.Elapsed < EnemyAttack.Definition.Windup - leadTime; frame++)
                yield return null;
            Assert.That(EnemyAttack.Phase, Is.EqualTo(AttackPhase.Windup));
            SetKeys(Key.W, Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
        }
    }
}
