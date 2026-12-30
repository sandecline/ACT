using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator JointSameFrameNonfatalStrikesBothLandThenPlayerIsInterrupted()
        {
            yield return CheckJointFrame(false, false);
        }

        [UnityTest]
        public IEnumerator JointSameFrameKillingEnemyPreventsItsPendingFatalStrike()
        {
            yield return CheckJointFrame(true, true);
        }

        [UnityTest]
        public IEnumerator JointSameFramePlayerDeathKeepsEarlierEnemyDamageAndStopsBothActors()
        {
            yield return CheckJointFrame(false, true);
        }

        private IEnumerator CheckJointFrame(bool enemyWouldDie, bool playerWouldDie)
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            var enemy = EnemyAttack;
            var enemyReceiver = enemy.GetComponent<DamageReceiver>();
            if (enemyWouldDie) enemyReceiver.TryReceiveDamage(90);
            if (playerWouldDie) PlayerReceiver.TryReceiveDamage(90);
            var enemyHitsBefore = enemyReceiver.HitCount;
            var playerHitsBefore = PlayerReceiver.HitCount;
            var events = new List<string>();
            var enemyHitFrame = -1;
            var playerHitFrame = -1;
            System.Action onEnemyHit = () => { enemyHitFrame = Time.frameCount; events.Add("enemy damaged"); };
            System.Action onPlayerHit = () => { playerHitFrame = Time.frameCount; events.Add("player damaged"); };
            enemyReceiver.HitReceived += onEnemyHit;
            PlayerReceiver.HitReceived += onPlayerHit;
            try
            {
                enemy.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                yield return ClickLight();
                Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
                Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Windup));
                // 使用一次大游戏步长让双方越过生效起点；不改攻击资产，不直接调用待验证的伤害。
                Time.captureDeltaTime = 0.7f;
                yield return null;
                Assert.That(Time.deltaTime, Is.GreaterThan(0.6f));
                Time.captureDeltaTime = 1f / 60;
                yield return Frames(3);
                Assert.That(enemyReceiver.HitCount - enemyHitsBefore, Is.EqualTo(1));
                Assert.That(enemyReceiver.Health.Current, Is.EqualTo(enemyWouldDie ? 0 : 90));
                if (enemyWouldDie)
                {
                    CollectionAssert.AreEqual(new[] { "enemy damaged" }, events);
                    Assert.That(PlayerReceiver.HitCount, Is.EqualTo(playerHitsBefore));
                    Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(10));
                    Assert.That(reader.IsGameplayActive, Is.True);
                    Assert.That(Lock.IsLocked, Is.False);
                }
                else
                {
                    CollectionAssert.AreEqual(new[] { "enemy damaged", "player damaged" }, events);
                    Assert.That(playerHitFrame, Is.EqualTo(enemyHitFrame), "双方实际命中必须在同一个渲染帧发生。");
                    Assert.That(PlayerReceiver.HitCount - playerHitsBefore, Is.EqualTo(1));
                    Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(playerWouldDie ? 0 : 90));
                    Assert.That(HitReaction.IsStunned, Is.EqualTo(!playerWouldDie));
                    Assert.That(reader.IsGameplayActive, Is.EqualTo(!playerWouldDie));
                    Assert.That(Lock.IsLocked, Is.EqualTo(!playerWouldDie));
                }
                Assert.That(Attack.IsAttacking, Is.False);
                Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
                if (enemyWouldDie || playerWouldDie)
                    Assert.That(enemy.IsAttacking, Is.False);
                TestContext.WriteLine($"Joint frame: enemyFatal={enemyWouldDie}, playerFatal={playerWouldDie}, enemyFrame={enemyHitFrame}, playerFrame={playerHitFrame}, events={string.Join(",", events)}");
                yield return Frames(40);
                Assert.That(enemyReceiver.HitCount - enemyHitsBefore, Is.EqualTo(1));
                Assert.That(PlayerReceiver.HitCount - playerHitsBefore, Is.EqualTo(enemyWouldDie ? 0 : 1));
                if (playerWouldDie && !enemyWouldDie)
                    Assert.That(motor.enabled || controller.enabled || Attack.enabled, Is.False);
            }
            finally
            {
                enemyReceiver.HitReceived -= onEnemyHit;
                PlayerReceiver.HitReceived -= onPlayerHit;
                Time.captureDeltaTime = 1f / 60;
            }
        }

        [UnityTest]
        public IEnumerator LiveEnemyCancelsLightNormalAndChargedWindupsBeforePlayerDamage()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var enemyReceiver = EnemyAttack.GetComponent<DamageReceiver>();
            foreach (var kind in new[] { AttackKind.Light, AttackKind.Heavy, AttackKind.ChargedHeavy })
            {
                EnemyAttack.enabled = false;
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                enemyReceiver.Health.ResetForEncounter();
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(3);
                EnemyAttack.enabled = true;
                if (kind == AttackKind.ChargedHeavy)
                {
                    // 利用敌人的既有 0.8 秒间隔安排时序，让满蓄前摇与敌人生效窗口交错。
                    yield return Frames(33);
                    yield return HoldHeavy();
                    yield return WaitForFullCharge();
                }
                else
                {
                    yield return WaitForEnemyPhase(AttackPhase.Windup);
                    var threshold = kind == AttackKind.Light ? 0.55f : 0.45f;
                    for (var frame = 0; frame < 60 && EnemyAttack.Elapsed < threshold; frame++)
                        yield return null;
                    if (kind == AttackKind.Light) yield return ClickLight();
                    else yield return ClickHeavy();
                }
                Assert.That(Attack.CurrentKind, Is.EqualTo(kind));
                Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
                yield return WaitForLivePlayerHits(1);
                Assert.That(Attack.IsAttacking, Is.False);
                Assert.That(HitReaction.IsStunned, Is.True);
                Assert.That(enemyReceiver.HitCount, Is.Zero, $"{kind} 被打断后不补判伤害");
                EnemyAttack.enabled = false;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(30);
                Assert.That(Attack.IsAttacking, Is.False);
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.Zero);
                yield return WaitForAttackEnd();
                Assert.That(enemyReceiver.TotalDamage, Is.EqualTo(10));
            }
        }

        [UnityTest]
        public IEnumerator TwoLiveEnemyHitsAllowRecoveryCounterattackAndRetreat()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForLivePlayerHits(1);
            for (var frame = 0; frame < 60 && HitReaction.IsStunned; frame++)
                yield return null;
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(10));
            yield return WaitForLivePlayerHits(2);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(80));
            Assert.That(HitReaction.IsStunned && EnemyAttack.IsAttacking, Is.True);
            SetKeys(Key.S, Key.LeftCtrl);
            yield return Frames(100);
            SetKeys();
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(Vector3.Distance(player.position, EnemyAttack.transform.position), Is.GreaterThan(2.2f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            Assert.That(EnemyAttack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator FocusRecaptureWithBothButtonsCannotResumeLiveEnemyOrPlayerAttack()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForLivePlayerHits(1);
            Assert.That(HitReaction.IsStunned, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            var elapsed = EnemyAttack.Elapsed;
            yield return Frames(60);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(60);
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(3);
            Assert.That(reader.IsGameplayActive || Attack.IsAttacking, Is.False);
            Assert.That(HitReaction.IsStunned && EnemyAttack.IsAttacking, Is.True);
            Assert.That(EnemyAttack.Elapsed, Is.EqualTo(elapsed));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return ResumeAfterFocus();
            yield return WaitForEnemyEnd();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.Elapsed, Is.LessThan(0.05f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            yield return WaitForLivePlayerHits(2);
            Assert.That(HitReaction.IsStunned, Is.True);
        }

        [UnityTest]
        public IEnumerator RepeatedResetDuringChargeAndStunRebindsLiveEncounter()
        {
            for (var round = 0; round < 2; round++)
            {
                Teleport(new Vector3(0, 0, 3.6f));
                var oldEnemy = EnemyAttack;
                oldEnemy.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                if (round == 0)
                {
                    yield return HoldHeavy();
                    yield return Frames(10);
                    Assert.That(Attack.IsCharging, Is.True);
                }
                else
                {
                    yield return WaitForLivePlayerHits(1);
                    Assert.That(HitReaction.IsStunned, Is.True);
                }
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return ReloadEncounterForTest();
                Assert.That(oldEnemy == null, Is.True);
                AssertRestoredEncounter();
                Assert.That(HitReaction.IsStunned, Is.False);
                Assert.That(GameObject.Find("Targets").GetComponentsInChildren<EnemyAttackController>().Length, Is.EqualTo(1));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                reader.SendMessage("OnApplicationFocus", true);
                yield return Capture();
                Assert.That(Attack.IsAttacking, Is.False);
            }
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForLivePlayerHits(1);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator DestroyingEnemyDuringPlayerStunUnlocksAndResetRestoresCombat()
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForLivePlayerHits(1);
            Object.Destroy(EnemyAttack.gameObject);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(HitReaction.IsStunned, Is.True);
            yield return Frames(30);
            Assert.That(HitReaction.IsStunned, Is.False);
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(Target("TargetLeft").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(EnemyAttack.enabled, Is.True);
        }

        private IEnumerator WaitForLivePlayerHits(int count)
        {
            for (var frame = 0; frame < 400 && PlayerReceiver.HitCount < count; frame++)
                yield return null;
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(count));
        }
    }
}
