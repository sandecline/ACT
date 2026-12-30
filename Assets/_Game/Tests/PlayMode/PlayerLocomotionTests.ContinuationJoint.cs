#if UNITY_EDITOR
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
        public IEnumerator LiveThreeLightsWithCancelDodgesAndRetreatWorkAtThreeSteps()
        {
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                yield return PrepareContinuationJointEncounter();
                yield return BeginLiveContinuationCancel();
                var firstDeadline = Attack.Combo.ExpiresAt;
                yield return WaitForDodgeEnd();
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
                Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge(Key.W);
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(2));
                Assert.That(Attack.Combo.ExpiresAt, Is.GreaterThan(firstDeadline));
                yield return WaitForDodgeEnd();
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(2));
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                var start = player.position;
                yield return PressContinuationDodge();
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(3));
                Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
                yield return WaitForDodgeEnd();
                var retreat = HorizontalDistance(start, player.position);
                Assert.That(retreat, Is.EqualTo(3).Within(0.02f));
                yield return Frames(Mathf.CeilToInt(1.5f / step));
                AssertContinuationCleared();
                var enemyReceiver = EnemyAttack.GetComponent<DamageReceiver>();
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(enemyReceiver.HitCount, Is.EqualTo(3));
                Assert.That(enemyReceiver.TotalDamage, Is.EqualTo(38));
                Assert.That(Attack.Spirit.Current, Is.EqualTo(55), "两次真实闪避续接各加 10 点战意。");
                Assert.That(EnemyAttack.IsAttacking, Is.False);
                Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
                AssertFacingTarget();
                Debug.Log($"[ContinuationJoint] simulated step={step:F6}s; playerHP=100; enemyHits=3; enemyDamage=38; retreat={retreat:F6}m");
            }
        }

        [UnityTest]
        public IEnumerator LiveHitAfterCancelProtectionClearsContinuationAndHeldRequests()
        {
            yield return PrepareContinuationJointEncounter();
            yield return BeginLiveContinuationCancel(false);
            yield return WaitForEnemyPhase(AttackPhase.Active);
            Assert.That(Dodge.IsInvulnerable, Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            yield return WaitForLivePlayerHits(1);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False);
            AssertContinuationCleared();
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(25);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False, "硬直期间请求不能在恢复后重放。");
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(20));
        }

        [UnityTest]
        public IEnumerator FatalLiveHitClearsPreservedComboUntilEncounterReset()
        {
            yield return PrepareContinuationJointEncounter();
            // 直接伤害仅准备低血量；最终致命一击仍由场景敌人的判定产生。
            Assert.That(PlayerReceiver.TryReceiveDamage(90), Is.True);
            yield return Frames(25);
            yield return BeginLiveContinuationCancel(false);
            var oldCombo = Attack.Combo;
            yield return WaitForEnemyPhase(AttackPhase.Active);
            Assert.That(Dodge.IsInvulnerable, Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(10));
            yield return WaitForLivePlayerHits(2);
            Assert.That(PlayerReceiver.Health.IsAlive, Is.False);
            AssertContinuationCleared();
            Assert.That(EnemyAttack.IsAttacking || Attack.IsAttacking || Dodge.IsInvulnerable || Lock.IsLocked, Is.False);
            Assert.That(reader.IsGameplayActive || motor.enabled || controller.enabled, Is.False);
            var stopped = player.position;
            SetKeys(Key.W, Key.LeftShift);
            yield return Frames(30);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            AssertContinuationCleared();
            Assert.That(oldCombo.NextIndex, Is.Zero);
            Assert.That(Attack.Combo, Is.Not.SameAs(oldCombo));
        }

        [UnityTest]
        public IEnumerator LiveContinuationSurvivesFocusAndRejectsStaleMixedInput()
        {
            yield return PrepareContinuationJointEncounter();
            yield return BeginLiveContinuationCancel();
            for (var frame = 0; frame < 20 && !Dodge.IsInvulnerable; frame++)
                yield return null;
            Assert.That(Dodge.IsInvulnerable && Attack.Combo.DodgePreservationUsed, Is.True);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            reader.SendMessage("OnApplicationFocus", false);
            var stopped = player.position;
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            Assert.That(EnemyAttack.IsAttacking && Dodge.IsDodging && !Lock.IsLocked, Is.True);
            yield return Frames(60);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(30);
            Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(20);
            Assert.That(reader.IsGameplayActive || Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return ResumeAfterFocus();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RepeatedResetDuringPreservedDodgeAndResumedAttackLeavesNoContext()
        {
            for (var round = 0; round < 2; round++)
            {
                yield return PrepareContinuationJointEncounter();
                yield return BeginLiveContinuationCancel();
                if (round == 0)
                {
                    for (var frame = 0; frame < 20 && !Dodge.IsInvulnerable; frame++)
                        yield return null;
                    Assert.That(Dodge.IsInvulnerable && Attack.Combo.DodgePreservationUsed, Is.True);
                }
                else
                {
                    yield return WaitForDodgeEnd();
                    yield return ClickLight();
                    Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
                }
                var oldPlayer = player;
                var oldEnemy = EnemyAttack;
                var oldCombo = Attack.Combo;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return ReloadEncounterForTest();
                Assert.That(oldPlayer == null && oldEnemy == null, Is.True);
                Assert.That(oldCombo.NextIndex, Is.Zero);
                Assert.That(oldCombo.DodgePreservationUsed, Is.False);
                AssertRestoredEncounter();
                AssertContinuationCleared();
                Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable || HitReaction.IsStunned, Is.False);
                Assert.That(Dodge.CooldownRemaining, Is.Zero);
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
        public IEnumerator LiveCancelContinuationSurvivesLockSwitchAndTargetDestruction()
        {
            yield return PrepareContinuationJointEncounter();
            yield return BeginLiveContinuationCancel(backstep: true);
            var deadline = Attack.Combo.ExpiresAt;
            yield return WaitForDodgeEnd();
            // 首刀向前踏步后视野会改变，将切换靶布置在相机右半屏内。
            var right = Target("TargetRight");
            right.transform.position = Target("TargetCenter").transform.position + Vector3.right * 2;
            Physics.SyncTransforms();
            var viewport = UnityEngine.Camera.main.WorldToViewportPoint(right.AimPosition);
            Assert.That(viewport.x, Is.InRange(0.5f, 1f));
            Assert.That(viewport.y, Is.InRange(0f, 1f));
            yield return Look(new Vector2(100, 0));
            yield return Frames(2);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetRight")));
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Object.Destroy(Lock.CurrentTarget.gameObject);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1), "下一段不绑定于旧锁定目标。");
            yield return WaitForAttackEnd();
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LargeStepExpiresLiveContinuationBeforeFreshDodgeAndAttack()
        {
            yield return PrepareContinuationJointEncounter();
            yield return BeginLiveContinuationCancel();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            Assert.That(Attack.Combo.Remaining, Is.LessThan(1));
            var previousStep = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1;
                SetKeys(Key.W, Key.LeftShift);
                yield return null;
                AssertContinuationCleared();
            }
            finally { Time.captureDeltaTime = previousStep; }
            SetKeys();
            yield return Frames(2);
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable || Attack.IsAttacking, Is.False);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(20));
        }

        [UnityTest]
        public IEnumerator ResumedSecondLightKillsLiveEnemyWithoutClearingPlayerNextProgress()
        {
            yield return PrepareContinuationJointEncounter();
            var receiver = EnemyAttack.GetComponent<DamageReceiver>();
            // 仅准备 22 点剩余生命，随后 10+12 的击杀必须由玩家实际轻击完成。
            Assert.That(receiver.TryReceiveDamage(78), Is.True);
            var preparedHits = receiver.HitCount;
            yield return BeginLiveContinuationCancel();
            yield return WaitForDodgeEnd();
            Assert.That(receiver.Health.Current, Is.EqualTo(12));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            Assert.That(receiver.Health.IsAlive, Is.False);
            Assert.That(receiver.HitCount - preparedHits, Is.EqualTo(2));
            Assert.That(receiver.TotalDamage, Is.EqualTo(100));
            Assert.That(EnemyAttack.IsAttacking || Lock.IsLocked, Is.False);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(2));
            yield return PressContinuationDodge();
            yield return WaitForDodgeEnd();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(2));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(3));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(3));
            yield return WaitForAttackEnd();
            AssertContinuationCleared();
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        private IEnumerator PrepareContinuationJointEncounter()
        {
            EnemyAttack.enabled = false;
            Attack.CancelAttack();
            PlayerReceiver.Health.ResetForEncounter();
            EnemyAttack.GetComponent<DamageReceiver>().Health.ResetForEncounter();
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(3);
            if (!Lock.IsLocked)
                yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
        }

        // 通过真实敌人前摇与玩家输入对齐取消时机，不改共享参数或直接触发动作。
        private IEnumerator BeginLiveContinuationCancel(bool coverWholeHit = true, bool backstep = false)
        {
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var delay = coverWholeHit ? 0.1f : 0;
            for (var frame = 0; frame < 180 && EnemyAttack.Elapsed < delay; frame++)
                yield return null;
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            var targetElapsed = EnemyAttack.Definition.Windup - (coverWholeHit ? 0.075f : 0.2f);
            for (var frame = 0; frame < 180 && (EnemyAttack.Elapsed < targetElapsed
                || Attack.Elapsed < Attack.Definition.DodgeCancelStartTime); frame++)
            {
                Assert.That(Attack.IsAttacking && EnemyAttack.Phase == AttackPhase.Windup, Is.True);
                yield return null;
            }
            Assert.That(EnemyAttack.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(Attack.Elapsed, Is.GreaterThanOrEqualTo(Attack.Definition.DodgeCancelStartTime));
            SetKeys(backstep ? new[] { Key.LeftShift } : new[] { Key.W, Key.LeftShift });
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            SetKeys();
        }
    }
}
#endif
