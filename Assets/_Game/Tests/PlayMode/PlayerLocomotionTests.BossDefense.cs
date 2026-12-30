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
        private IEnumerator BeginBossDefense(AttackConfigFile file, string fields = "", string extra = "",
            bool waitForGuard = true)
        {
            yield return BeginBossCombo(file, extra: @",""bossDefense"":{""enabled"":true" + fields + "}" + extra);
            yield return WaitForDefenseState(BossDefenseState.Guard);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(2));
            Assert.That(EnemyAttack.IsAttacking || EnemyAttack.Defense.IsGuarding, Is.False);
            if (!waitForGuard) yield break;
            for (var i = 0; i < 100 && !EnemyAttack.Defense.IsGuarding; i++) yield return null;
            Assert.That(EnemyAttack.Defense.IsGuarding, Is.True);
        }

        private IEnumerator WaitForDefenseState(BossDefenseState state)
        {
            var defense = EnemyAttack.Defense;
            Assert.That(defense, Is.Not.Null);
            for (var i = 0; i < 360 && defense.State != state; i++) yield return null;
            Assert.That(defense.State, Is.EqualTo(state));
        }

        [UnityTest]
        public IEnumerator BossDefenseGuardRewardsHalfAndCountersOnlyOnceAtThreeRates()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var rate in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / rate;
                yield return BeginBossDefense(file);
                var enemy = EnemyAttack;
                var receiver = enemy.GetComponent<DamageReceiver>();
                yield return ClickLight();
                yield return WaitForDefenseState(BossDefenseState.Recoil);
                Assert.That(Attack.Spirit.Current, Is.EqualTo(5));
                Assert.That(enemy.Posture.Current, Is.EqualTo(245));
                Assert.That(receiver.HitCount, Is.Zero);
                Assert.That(enemy.AttackSequence, Is.EqualTo(2));
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Counter));
                Assert.That(enemy.Timing.Windup, Is.EqualTo(0.42f));
                yield return WaitForEnemyEnd();
                Assert.That(enemy.Defense.State, Is.EqualTo(BossDefenseState.None));
                Assert.That(enemy.AttackSequence, Is.EqualTo(3));
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(34));
                Assert.That(Attack.Spirit.Current, Is.EqualTo(5));
                Assert.That(receiver.TotalDamage, Is.Zero);
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
            }
        }

        [UnityTest]
        public IEnumerator BossDefenseCounterCanBeParriedOrDodgedByMovingAway()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossDefense(file);
            yield return ClickLight();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.Counter));
            yield return ParryCurrentBossCut();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(35));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(225));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));

            yield return BeginBossDefense(file);
            yield return ClickLight();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var stop = EnemyAttack.transform.position;
            var facing = EnemyAttack.transform.rotation;
            Teleport(stop + Vector3.right * 3);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(EnemyAttack.transform.position, Is.EqualTo(stop));
            Assert.That(Quaternion.Angle(facing, EnemyAttack.transform.rotation), Is.LessThan(0.01f));
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator BossDefenseUsesContactTimeAcrossGuardExpiry()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var expired in new[] { false, true })
            {
                Time.captureDeltaTime = 1f / 60;
                yield return BeginBossDefense(file, expired ? @",""hold"":0.14" : @",""hold"":0.34");
                yield return ClickLight();
                for (var i = 0; i < 10 && !Attack.IsAttacking; i++) yield return null;
                Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
                Assert.That(EnemyAttack.Defense.IsGuarding, Is.True);
                // 同一帧跨过生效起点和举剑终点，只有先接触的一组能挡住。
                Time.captureDeltaTime = 0.3f;
                yield return null;
                Time.captureDeltaTime = 1f / 60;
                yield return null;
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(expired ? 1 : 0));
                Assert.That(Attack.Spirit.Current, Is.EqualTo(expired ? 10 : 5));
                Assert.That(EnemyAttack.Defense.State, Is.EqualTo(expired ? BossDefenseState.None : BossDefenseState.Recoil));
            }
        }

        [UnityTest]
        public IEnumerator BossDefenseBrokenPostureCancelsCounterOnRealContact()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossDefense(file, extra: @",""posture"":{""maximum"":5}");
            var enemy = EnemyAttack;
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(enemy.Posture.IsBroken, Is.True);
            Assert.That(enemy.Defense.State, Is.EqualTo(BossDefenseState.None));
            Assert.That(enemy.GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(5));
            yield return Frames(50);
            Assert.That(enemy.AttackSequence, Is.EqualTo(2));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BossDefenseStartupFlankAndRetreatAreVulnerable()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var reason in new[] { "raise", "side", "rear", "retreat" })
            {
                yield return BeginBossDefense(file, waitForGuard: reason != "raise");
                var enemy = EnemyAttack;
                var origin = player.position;
                if (reason == "side") origin = enemy.transform.position + Vector3.right;
                if (reason == "rear") origin = enemy.transform.position - enemy.transform.forward;
                if (reason == "retreat") yield return WaitForDefenseState(BossDefenseState.Retreat);
                var receiver = enemy.GetComponent<DamageReceiver>();
                var position = enemy.transform.position;
                Assert.That(receiver.TryReceiveMeleeDamage(6, origin), Is.True);
                Assert.That(receiver.TotalDamage, Is.EqualTo(6), reason);
                Assert.That(enemy.IsStunned, Is.True);
                Assert.That(enemy.Defense.State, Is.EqualTo(BossDefenseState.None));
                yield return Frames(8);
                Assert.That(enemy.transform.position, Is.EqualTo(position));
                Assert.That(enemy.AttackSequence, Is.EqualTo(2));
            }
        }

        [UnityTest]
        public IEnumerator BossDefenseRetreatStopsAtWallAndResumesAttack()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var blocked in new[] { false, true })
            {
                yield return BeginBossDefense(file);
                var enemy = EnemyAttack;
                var stop = enemy.transform.position;
                var facing = enemy.transform.rotation;
                GameObject wall = null;
                try
                {
                    if (blocked)
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.layer = LayerMask.NameToLayer("CameraObstacle");
                        var bounds = enemy.GetComponent<CapsuleCollider>().bounds;
                        wall.transform.position = bounds.center + Vector3.forward * (bounds.extents.z + 0.45f);
                        wall.transform.localScale = new Vector3(2, 2, 0.1f);
                        Physics.SyncTransforms();
                    }
                    yield return WaitForDefenseState(BossDefenseState.Retreat);
                    yield return WaitForDefenseState(BossDefenseState.Settle);
                    var delta = enemy.transform.position - stop;
                    Assert.That(delta.z, Is.EqualTo(blocked ? 0.38f : 0.9f).Within(0.01f));
                    Assert.That(Mathf.Abs(delta.x) + Mathf.Abs(delta.y), Is.LessThan(0.001f));
                    Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
                    Assert.That(enemy.AttackSequence, Is.EqualTo(2));
                    yield return WaitForBoss(BossApproachState.Approaching);
                    yield return WaitForEnemyPhase(AttackPhase.Windup);
                    Assert.That(enemy.CurrentStrike, Is.EqualTo(BossStrike.Sweep));
                    Assert.That(Vector3.Distance(stop, enemy.transform.position), Is.LessThan(0.005f));
                }
                finally { if (wall != null) Object.Destroy(wall); }
            }
        }

        [UnityTest]
        public IEnumerator BossDefenseRechecksRangeAngleAndSightAfterBlock()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var reason in new[] { "distance", "angle", "wall" })
            {
                yield return BeginBossDefense(file);
                var enemy = EnemyAttack;
                yield return ClickLight();
                yield return WaitForDefenseState(BossDefenseState.Recoil);
                GameObject wall = null;
                try
                {
                    if (reason == "distance") Teleport(Vector3.zero);
                    if (reason == "angle") Teleport(enemy.transform.position + Vector3.right * 1.6f);
                    if (reason == "wall")
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.layer = LayerMask.NameToLayer("CameraObstacle");
                        wall.transform.position = new Vector3(0, 1, 4.2f);
                        wall.transform.localScale = new Vector3(2, 2, 0.1f);
                        Physics.SyncTransforms();
                    }
                    yield return WaitForDefenseState(BossDefenseState.Retreat);
                    yield return WaitForDefenseState(BossDefenseState.Settle);
                    Assert.That(enemy.AttackSequence, Is.EqualTo(2), reason);
                    Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
                }
                finally { if (wall != null) Object.Destroy(wall); }
            }
        }

        [UnityTest]
        public IEnumerator BossDefensePauseDisableDeathAndReloadClearPendingAction()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossDefense(file);
            var enemy = EnemyAttack;
            var blade = enemy.transform.Find("Visual/AttackPivot/Blade");
            Assert.That(Vector3.Angle(blade.forward, enemy.transform.forward), Is.GreaterThan(80));
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(65);
            Assert.That(enemy.Defense.IsGuarding, Is.True);
            yield return ResumeAfterFocus();
            yield return ClickLight();
            yield return WaitForDefenseState(BossDefenseState.Recoil);
            enemy.enabled = false;
            yield return Frames(30);
            Assert.That(enemy.Defense.State, Is.EqualTo(BossDefenseState.None));
            Assert.That(enemy.AttackSequence, Is.EqualTo(2));
            Assert.That(Quaternion.Angle(blade.localRotation, Quaternion.identity), Is.LessThan(0.01f));
            yield return BeginBossDefense(file);
            yield return WaitForDefenseState(BossDefenseState.Retreat);
            enemy = EnemyAttack;
            var stop = enemy.transform.position;
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            yield return Frames(30);
            Assert.That(enemy.transform.position, Is.EqualTo(stop));
            Assert.That(enemy.Defense.State, Is.EqualTo(BossDefenseState.None));
            Assert.That(enemy.Approach.State, Is.EqualTo(BossApproachState.Finished));
            yield return ReloadEncounterForTest();
            Assert.That(EnemyAttack.AttackSequence, Is.Zero);
            Assert.That(EnemyAttack.Defense.State, Is.EqualTo(BossDefenseState.None));
        }

        [UnityTest]
        public IEnumerator BossDefenseRejectsInvalidGroupAndAllowsComboOnly()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossDefense(file, @",""counter"":{""damage"":7,""windup"":0.5}");
            yield return ClickLight();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.Damage, Is.EqualTo(7));
            Assert.That(EnemyAttack.Timing.Windup, Is.EqualTo(0.5f));
            var version = Attack.ConfigVersion;
            foreach (var invalid in new[] { "1", @"{""enabled"":1}", @"{""hold"":0}",
                @"{""counterHalfAngle"":75}", @"{""retreatDistance"":-1}", @"{""counter"":{""damage"":-2}}",
                @"{""counter"":{""damge"":10}}" })
            {
                file.Write(@"{""damage"":50,""bossDefense"":" + invalid + "}");
                LogAssert.Expect(LogType.Warning, new Regex(@"EnemyAttack\.json.*上一次有效配置.*bossDefense"));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.UsedConfigFallback, Is.True);
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                Assert.That(EnemyAttack.Defense, Is.Not.Null);
                Assert.That(EnemyAttack.Damage, Is.EqualTo(10));
            }
            yield return BeginBossCombo(file, extra: @",""bossDefense"":{""enabled"":false}");
            Assert.That(EnemyAttack.Defense, Is.Null);
            yield return WaitForEnemyEnd();
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(2));
        }
    }
}
