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
        private IEnumerator LoadBoss(AttackConfigFile file, string fields = "", string extra = "")
        {
            file.Write(@"{""bossApproach"":{""enabled"":true" + fields + "}" + extra + "}");
            yield return ReloadEncounterForTest();
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Assert.That(EnemyAttack.Approach, Is.Not.Null);
            Assert.That(Attack.UsedConfigFallback, Is.False);
        }

        private IEnumerator WaitForBoss(BossApproachState state, int limit = 300)
        {
            var boss = EnemyAttack.Approach;
            for (var i = 0; i < limit && boss.State != state; i++) yield return null;
            Assert.That(boss.State, Is.EqualTo(state));
        }

        [UnityTest]
        public IEnumerator BossApproachLeavesStationaryPracticeUnchanged()
        {
            Assert.That(EnemyAttack.Approach, Is.Null);
            EnemyAttack.enabled = true;
            var spawn = EnemyAttack.transform.position;
            Teleport(Vector3.zero);
            yield return Frames(150);
            Assert.That(EnemyAttack.transform.position, Is.EqualTo(spawn));
            Assert.That(EnemyAttack.AttackSequence, Is.Zero);
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(EnemyAttack.transform.position, Is.EqualTo(spawn));
        }

        [UnityTest]
        public IEnumerator BossApproachStartsOnceAndChasesBeyondAlertWithoutHealing()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file);
            var enemy = EnemyAttack;
            var boss = enemy.Approach;
            var spawn = enemy.transform.position;
            var health = enemy.GetComponent<DamageReceiver>();
            Teleport(new Vector3(0, 0, -2.05f));
            yield return Frames(80);
            Assert.That(boss.HasStarted || enemy.IsAttacking, Is.False);
            Assert.That(boss.Elapsed, Is.Zero);
            Assert.That(enemy.transform.position, Is.EqualTo(spawn));
            Teleport(new Vector3(0, 0, -1.99f));
            yield return null;
            Assert.That(boss.State, Is.EqualTo(BossApproachState.Turning));
            Assert.That(Quaternion.Angle(Quaternion.identity, enemy.transform.rotation), Is.InRange(0.01f, 4.6f));
            var start = boss.StartedAt;
            Assert.That(health.TryReceiveDamage(17), Is.True);
            Teleport(new Vector3(0, 0, -5));
            yield return WaitForBoss(BossApproachState.Approaching);
            yield return Frames(30);
            Assert.That(spawn.z - enemy.transform.position.z, Is.InRange(1.18f, 1.32f));
            Assert.That(health.Health.Current, Is.EqualTo(83));
            Assert.That(boss.StartedAt, Is.EqualTo(start));
            Assert.That(boss.Elapsed, Is.GreaterThan(1));
            Teleport(new Vector3(0, 0, -1));
            yield return Frames(5);
            Assert.That(boss.StartedAt, Is.EqualTo(start));
            Assert.That(health.Health.Current, Is.EqualTo(83));
        }

        [UnityTest]
        public IEnumerator BossApproachStopsAndLandsOneHitAtThreeTimeSteps()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var hz in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / hz;
                yield return LoadBoss(file);
                var enemy = EnemyAttack;
                Teleport(Vector3.zero);
                yield return WaitForBoss(BossApproachState.Approaching);
                if (hz == 60) UiEvidenceCapture.Save("Boss/Approach.png");
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                var stop = enemy.transform.position;
                Assert.That(HorizontalDistance(stop, player.position), Is.EqualTo(1.65f).Within(0.002f));
                Assert.That(enemy.Approach.Elapsed, Is.InRange(1.98, 2.14));
                Assert.That(enemy.Approach.State, Is.EqualTo(BossApproachState.Committed));
                if (hz == 60) UiEvidenceCapture.Save("Boss/FirstStrike.png");
                yield return WaitForEnemyEnd();
                Assert.That(enemy.transform.position, Is.EqualTo(stop));
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            }
        }

        [UnityTest]
        public IEnumerator BossApproachHonorsStopBandAndLocksMissedAttackUntilRecovery()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file);
            var enemy = EnemyAttack;
            Teleport(Vector3.zero);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var stop = enemy.transform.position;
            var facing = enemy.transform.rotation;
            Teleport(stop + Vector3.right * 4);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(enemy.transform.position, Is.EqualTo(stop));
            Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Teleport(stop + Vector3.back * 1.82f);
            yield return WaitForEnemyEnd();
            yield return Frames(5);
            Assert.That(enemy.Approach.State, Is.EqualTo(BossApproachState.Holding));
            Assert.That(enemy.transform.position, Is.EqualTo(stop));
            Teleport(stop + Vector3.back * 2.05f);
            yield return Frames(4);
            Assert.That(enemy.transform.position.z, Is.LessThan(stop.z - 0.08f));
            Assert.That(enemy.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator BossApproachChecksSightAndBodyBeforeMoving()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file);
            Teleport(Vector3.zero);
            var enemy = EnemyAttack;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = new Vector3(0, 1, 3);
                wall.transform.localScale = new Vector3(2, 2, 0.2f);
                Physics.SyncTransforms();
                yield return Frames(60);
                Assert.That(enemy.Approach.HasStarted, Is.False);
                // 降到视线以下，仍要被胶囊扫掠挡住。
                wall.transform.position = new Vector3(0, 0.2f, 3);
                wall.transform.localScale = new Vector3(2, 0.4f, 0.2f);
                Physics.SyncTransforms();
                yield return WaitForBoss(BossApproachState.Blocked);
                var stopped = enemy.transform.position;
                Assert.That(stopped.z, Is.InRange(3.44f, 3.5f));
                yield return Frames(30);
                Assert.That(enemy.transform.position, Is.EqualTo(stopped));
                Assert.That(enemy.AttackSequence, Is.Zero);
                wall.transform.position = new Vector3(0, 1, 2);
                wall.transform.localScale = new Vector3(2, 2, 0.2f);
                Physics.SyncTransforms();
                yield return Frames(10);
                Assert.That(enemy.transform.position, Is.EqualTo(stopped));
                wall.SetActive(false);
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                Assert.That(enemy.transform.position.z, Is.EqualTo(1.65f).Within(0.002f));
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator BossApproachFreezesOnFocusAndStopsOnImpactDeathAndReset()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file);
            var enemy = EnemyAttack;
            var boss = enemy.Approach;
            var receiver = enemy.GetComponent<DamageReceiver>();
            Teleport(Vector3.zero);
            yield return WaitForBoss(BossApproachState.Approaching);
            var position = enemy.transform.position;
            var elapsed = boss.Elapsed;
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(45);
            Assert.That(boss.Elapsed, Is.EqualTo(elapsed));
            Assert.That(enemy.transform.position, Is.EqualTo(position));
            yield return ResumeAfterFocus();
            Assert.That(receiver.TryReceiveMeleeDamage(5, player.position), Is.True);
            position = enemy.transform.position;
            yield return Frames(10);
            Assert.That(enemy.IsStunned, Is.True);
            Assert.That(enemy.transform.position, Is.EqualTo(position));
            yield return WaitForBoss(BossApproachState.Approaching);
            Assert.That(receiver.TryReceiveDamage(100), Is.True);
            elapsed = boss.Elapsed;
            position = enemy.transform.position;
            yield return Frames(50);
            Assert.That(boss.State, Is.EqualTo(BossApproachState.Finished));
            Assert.That(boss.Elapsed, Is.EqualTo(elapsed));
            Assert.That(enemy.transform.position, Is.EqualTo(position));
            Teleport(new Vector3(0, 0, -5));
            receiver.Health.ResetForEncounter();
            yield return Frames(5);
            Assert.That(boss.HasStarted, Is.False);
            Assert.That(enemy.transform.position, Is.EqualTo(Vector3.forward * 5));
            Teleport(Vector3.zero);
            yield return WaitForBoss(BossApproachState.Approaching);
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            Assert.That(boss.State, Is.EqualTo(BossApproachState.Finished));
            yield return ReloadEncounterForTest();
            Assert.That(EnemyAttack.Approach.HasStarted, Is.False);
            Assert.That(EnemyAttack.Approach.Elapsed, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BossApproachBreakCancelsStrikeThenResumesSameEncounter()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file, extra: @",""posture"":{""maximum"":5,""staggerTime"":0.125,""vulnerableTime"":0.25,""riseTime"":0.125}");
            var enemy = EnemyAttack;
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var start = enemy.Approach.StartedAt;
            yield return ClickLight();
            yield return WaitForBoss(BossApproachState.Interrupted, 35);
            Assert.That(enemy.Posture.IsBroken && !enemy.IsAttacking, Is.True);
            var position = enemy.transform.position;
            Teleport(Vector3.zero);
            yield return Frames(20);
            Assert.That(enemy.transform.position, Is.EqualTo(position));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            yield return WaitForBoss(BossApproachState.Approaching);
            Assert.That(enemy.Posture.IsBroken, Is.False);
            Assert.That(enemy.Approach.StartedAt, Is.EqualTo(start));
        }

        [UnityTest]
        public IEnumerator BossApproachRefusesMissingGroundAndClampsLongStep()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file, @",""speed"":30");
            var enemy = EnemyAttack;
            var spawn = enemy.transform.position;
            var floor = GameObject.Find("Ground");
            var original = floor.layer;
            try
            {
                // 只让地面离开落点检测层，玩家胶囊仍有实体支撑。
                floor.layer = 0;
                Teleport(Vector3.zero);
                yield return WaitForBoss(BossApproachState.Blocked);
                Assert.That(enemy.transform.position, Is.EqualTo(spawn));
                Assert.That(enemy.IsAttacking, Is.False);
            }
            finally { floor.layer = original; }
            Time.captureDeltaTime = 0.25f;
            yield return null;
            Assert.That(HorizontalDistance(player.position, enemy.transform.position), Is.EqualTo(1.65f).Within(0.002f));
        }

        [UnityTest]
        public IEnumerator BossApproachConfigOverridesAndRejectsBrokenGroup()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return LoadBoss(file, @",""alertRadius"":4,""speed"":3,""turnSpeed"":360,""stopDistance"":1.3,""resumeDistance"":1.7");
            var version = Attack.ConfigVersion;
            Teleport(Vector3.zero);
            yield return Frames(45);
            Assert.That(EnemyAttack.Approach.HasStarted, Is.False);
            Teleport(Vector3.forward * 1.1f);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(HorizontalDistance(EnemyAttack.transform.position, player.position), Is.EqualTo(1.3f).Within(0.002f));
            foreach (var broken in new[] { @"{""enabled"":1}", @"{""speed"":0}", @"{""stopDistance"":2}",
                @"{""resumeDistance"":8}", @"{""turnSpeeed"":90}", @"{""enabled"":true,""resumeDistance"":3}" })
            {
                file.Write(@"{""damage"":42,""detectionRange"":2.2,""bossApproach"":" + broken + "}");
                LogAssert.Expect(LogType.Warning, new Regex(@"EnemyAttack\.json.*上一次有效配置.*bossApproach"));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.UsedConfigFallback, Is.True);
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                Assert.That(EnemyAttack.Approach, Is.Not.Null);
                Assert.That(EnemyAttack.Damage, Is.EqualTo(10));
            }
            file.Write("{}");
            yield return ReloadForAttackConfig();
            Assert.That(Attack.UsedConfigFallback, Is.False);
            Assert.That(EnemyAttack.Approach, Is.Null);
        }
    }
}
