using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator BeginBossCombo(AttackConfigFile file, string overrides = "", string extra = "")
        {
            yield return LoadBoss(file, extra: @",""bossCombo"":{""enabled"":true" + overrides + "}" + extra);
            Teleport(new Vector3(0, 0, 3.35f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
        }

        private IEnumerator WaitForReturnCut()
        {
            var enemy = EnemyAttack;
            for (var i = 0; i < 180 && enemy.CurrentStrike == BossStrike.Sweep; i++) yield return null;
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.ReturnCut));
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(enemy.AttackSequence, Is.EqualTo(2));
        }

        private IEnumerator ParryCurrentBossCut()
        {
            var enemy = EnemyAttack;
            for (var i = 0; i < 120 && enemy.Elapsed < enemy.Timing.Windup - 0.09f; i++) yield return null;
            yield return TapParry();
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BossComboTwoHitsAndCommittedRecoveryAtThreeRates()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var rate in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / rate;
                yield return BeginBossCombo(file);
                var enemy = EnemyAttack;
                var stop = enemy.transform.position;
                var rotation = enemy.transform.rotation;
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
                var first = enemy.LastHitTime;
                yield return WaitForReturnCut();
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                Assert.That(enemy.LastHitTime - first, Is.InRange(0.55, 0.61));
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(78));
                Teleport(stop + Vector3.right * 4);
                yield return Frames(rate / 2);
                Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
                Assert.That(enemy.transform.position, Is.EqualTo(stop));
                Assert.That(Quaternion.Angle(rotation, enemy.transform.rotation), Is.LessThan(0.01f));
                yield return WaitForEnemyEnd();
                Assert.That(enemy.AttackSequence, Is.EqualTo(2));
                Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.None));
                yield return WaitForBoss(BossApproachState.Approaching);
            }
        }

        [UnityTest]
        public IEnumerator BossComboTwoFreshParriesAwardSpiritAndPostureTwice()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            yield return ParryCurrentBossCut();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            yield return WaitForReturnCut();
            yield return ParryCurrentBossCut();
            yield return WaitForEnemyEnd();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(2));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(60));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(210));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BossComboIaiCountersSweepAndInterruptsReturnBeforeCommit()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100, @"{""bossApproach"":{""enabled"":true},""bossCombo"":{""enabled"":true}}");
            yield return ChargeIai(1);
            var enemy = EnemyAttack;
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
            for (var i = 0; i < 100 && enemy.Elapsed < enemy.Timing.Windup - 0.09f; i++) yield return null;
            yield return ReleaseIai();
            yield return WaitForCancelElapsed(Attack.Timing.Windup + 0.06f);
            Assert.That(Attack.Iai.Succeeded, Is.True);
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
            Assert.That(enemy.IsStunned, Is.True);
            Assert.That(enemy.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(40));
            yield return WaitForAttackEnd();
            Assert.That(enemy.AttackSequence, Is.EqualTo(1));
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.None));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BossComboHoldingGuardPaysOnceForEachStrike()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            yield return HoldGuard();
            yield return WaitForReturnCut();
            Assert.That(Attack.Stamina.Current, Is.EqualTo(80));
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(60));
            Assert.That(Attack.Defense.SuccessfulParries, Is.Zero);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            SetKeys();
        }

        [UnityTest]
        public IEnumerator BossComboRefusesDistanceFlankOrWallOnlyOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var reason in new[] { "far", "side", "wall" })
            {
                yield return BeginBossCombo(file);
                var enemy = EnemyAttack;
                var stop = enemy.transform.position;
                var facing = enemy.transform.rotation;
                var original = player.position;
                GameObject wall = null;
                try
                {
                    if (reason == "far") Teleport(stop + Vector3.back * 3);
                    if (reason == "side") Teleport(stop + Vector3.right * 1.65f);
                    if (reason == "wall")
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.layer = LayerMask.NameToLayer("CameraObstacle");
                        wall.transform.position = new Vector3(0, 1, 4.2f);
                        wall.transform.localScale = new Vector3(2, 2, 0.1f);
                        Physics.SyncTransforms();
                    }
                    yield return WaitForEnemyPhase(AttackPhase.Recovery);
                    yield return Frames(12);
                    Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep), reason);
                    if (wall != null) wall.SetActive(false);
                    Teleport(original);
                    yield return Frames(8);
                    Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
                    Assert.That(enemy.transform.position, Is.EqualTo(stop));
                    Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
                    yield return WaitForEnemyEnd();
                    Assert.That(enemy.AttackSequence, Is.EqualTo(1), reason);
                    Assert.That(PlayerReceiver.HitCount, Is.Zero);
                    yield return WaitForEnemyPhase(AttackPhase.Windup);
                    Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
                }
                finally { if (wall != null) Object.Destroy(wall); }
            }
        }

        [UnityTest]
        public IEnumerator BossComboMissedSweepCanLinkButCommittedReturnCannotTurn()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            var enemy = EnemyAttack;
            var original = player.position;
            var facing = enemy.transform.rotation;
            Teleport(Vector3.zero);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            // 越过生效段末尾的这一帧仍在 LateUpdate 采集，结算完再进入正面。
            yield return null;
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Teleport(original);
            yield return WaitForReturnCut();
            Teleport(enemy.transform.position + Vector3.right * 1.6f);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(enemy.AttackSequence, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BossComboBreakAndInterruptionDiscardPendingReturn()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file, extra: @",""posture"":{""maximum"":20}");
            yield return ParryCurrentBossCut();
            Assert.That(EnemyAttack.Posture.IsBroken, Is.True);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.None));
            yield return Frames(60);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(1));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);

            yield return BeginBossCombo(file);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            var receiver = EnemyAttack.GetComponent<DamageReceiver>();
            Assert.That(receiver.TryReceiveMeleeDamage(5, player.position), Is.True);
            Assert.That(EnemyAttack.IsStunned && !EnemyAttack.IsAttacking, Is.True);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BossComboFocusPausesLinkAndBladeReturnsToRestOnDisable()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            var enemy = EnemyAttack;
            var blade = enemy.transform.Find("Visual/AttackPivot/Blade");
            yield return Frames(23);
            Assert.That(blade.localPosition.x, Is.GreaterThan(0.7f));
            UiEvidenceCapture.Save("Boss/Sweep.png");
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            reader.SendMessage("OnApplicationFocus", false);
            var elapsed = enemy.Elapsed;
            yield return Frames(40);
            Assert.That(enemy.Elapsed, Is.EqualTo(elapsed));
            Assert.That(enemy.AttackSequence, Is.EqualTo(1));
            yield return ResumeAfterFocus();
            yield return WaitForReturnCut();
            yield return Frames(6);
            Assert.That(blade.localPosition.x, Is.LessThan(-0.4f));
            UiEvidenceCapture.Save("Boss/ReturnCut.png");
            enemy.enabled = false;
            yield return Frames(30);
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.None));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(Quaternion.Angle(blade.localRotation, Quaternion.identity), Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(blade.localPosition, new Vector3(0.45f, 0, 0.6f)), Is.LessThan(0.001f));
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
        }

        [UnityTest]
        public IEnumerator BossComboDeathAndReloadClearCommittedStrike()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            yield return WaitForReturnCut();
            var enemy = EnemyAttack;
            Assert.That(enemy.GetComponent<DamageReceiver>().TryReceiveDamage(100), Is.True);
            yield return Frames(55);
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.None));
            Assert.That(enemy.Approach.State, Is.EqualTo(BossApproachState.Finished));
            yield return BeginBossCombo(file);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            yield return Frames(35);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(1));
            Assert.That(EnemyAttack.IsAttacking, Is.False);
            yield return ReloadEncounterForTest();
            Assert.That(EnemyAttack.AttackSequence, Is.Zero);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.None));
            Assert.That(EnemyAttack.Approach.HasStarted, Is.False);
        }

        [UnityTest]
        public IEnumerator BossComboCustomTimingSurvivesFramesCrossingBothActiveWindows()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file, @",""linkDelay"":0.05,
                ""sweep"":{""windup"":0.1,""active"":0.05,""damage"":4},
                ""returnCut"":{""windup"":0.1,""active"":0.05,""damage"":7,""recovery"":0.6}");
            var enemy = EnemyAttack;
            Assert.That(enemy.Damage, Is.EqualTo(4));
            Time.captureDeltaTime = 0.25f;
            // 这一帧跨完整个横断生效段，下一帧同样跨过回锋的前摇和生效段。
            yield return null;
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
            yield return null;
            Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.ReturnCut));
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(enemy.Damage, Is.EqualTo(7));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(4));
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(11));
            Assert.That(enemy.AttackSequence, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BossComboRejectsInvalidGroupAndCanRevertToSingleAttack()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file, @",""linkRange"":1.4,""sweep"":{""damage"":9}");
            var version = Attack.ConfigVersion;
            yield return WaitForEnemyEnd();
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(1));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(9));
            foreach (var invalid in new[] { "1", @"{""enabled"":1}", @"{""linkHalfAngle"":100}",
                @"{""linkDelay"":0.58}", @"{""sweep"":{""active"":0}}",
                @"{""returnCut"":{""hitHalfExtents"":{""x"":0.9}}}", @"{""returnCut"":{""damge"":40}}" })
            {
                file.Write(@"{""damage"":50,""bossCombo"":" + invalid + "}");
                LogAssert.Expect(LogType.Warning, new Regex(@"EnemyAttack\.json.*上一次有效配置.*bossCombo"));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.UsedConfigFallback, Is.True);
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                Assert.That(EnemyAttack.Approach, Is.Not.Null);
                Assert.That(EnemyAttack.Damage, Is.EqualTo(10));
            }
            yield return LoadBoss(file, extra: @",""bossCombo"":{""enabled"":false}");
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.None));
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(1));
        }
    }
}
