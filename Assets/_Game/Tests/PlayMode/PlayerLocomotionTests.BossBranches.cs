using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator StartBranchRound(AttackConfigFile file, string fields = "")
        {
            yield return BeginBossCombo(file, extra: @",""bossBranches"":{""enabled"":true" + fields + "}");
            yield return WaitForReturnCut();
        }

        private IEnumerator WaitForBossStrike(BossStrike strike)
        {
            var enemy = EnemyAttack;
            for (var i = 0; i < 360 && enemy.CurrentStrike != strike; i++) yield return null;
            Assert.That(enemy.CurrentStrike, Is.EqualTo(strike));
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Windup));
        }

        private IEnumerator ForceThird(AttackConfigFile file, BossStrike strike, Vector3 offset, string fields = "")
        {
            yield return StartBranchRound(file, @",""stopWeight"":0" + fields);
            Teleport(EnemyAttack.transform.position + offset);
            yield return WaitForBossStrike(strike);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator BossBranchesSeedReplaysCleaveThenStopAtThreeRates()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var rate in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / rate;
                yield return StartBranchRound(file);
                var enemy = EnemyAttack;
                yield return WaitForBossStrike(BossStrike.Cleave);
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(22));
                Assert.That(enemy.AttackSequence, Is.EqualTo(3));
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(40));
                yield return Frames(rate / 2);
                Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
                yield return WaitForEnemyEnd();
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
                yield return WaitForBossStrike(BossStrike.Sweep);
                yield return WaitForBossStrike(BossStrike.ReturnCut);
                yield return WaitForEnemyEnd();
                Assert.That(enemy.AttackSequence, Is.EqualTo(5));
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(62));
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesDelayedCutHoldsThenAllowsParry()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return ForceThird(file, BossStrike.DelayedCleave, Vector3.back * 1.65f, @",""cleave"":{""weight"":0}");
            var enemy = EnemyAttack;
            var blade = enemy.transform.Find("Visual/AttackPivot/Blade");
            yield return Frames(31);
            var pose = blade.localRotation;
            yield return Frames(11);
            Assert.That(Quaternion.Angle(pose, blade.localRotation), Is.LessThan(0.01f));
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            yield return ParryCurrentBossCut();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(30));
            Assert.That(enemy.Posture.Current, Is.EqualTo(230));
            yield return WaitForEnemyEnd();
            Assert.That(enemy.AttackSequence, Is.EqualTo(3));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BossBranchesSpinCoversRearButCannotTrackBeyondRange()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var escape in new[] { false, true })
            {
                yield return ForceThird(file, BossStrike.Spin, (escape ? Vector3.right : Vector3.forward) * 1.55f);
                var facing = EnemyAttack.transform.rotation;
                if (escape) Teleport(EnemyAttack.transform.position + new Vector3(1.8f, 0, 1.8f));
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                Assert.That(Quaternion.Angle(facing, EnemyAttack.transform.rotation), Is.LessThan(0.01f));
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(escape ? 10 : 25));
                yield return WaitForEnemyEnd();
                Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(3));
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesThrustLocksStepAndStopsAtNewWall()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var mode in new[] { "hit", "sidestep", "wall" })
            {
                yield return ForceThird(file, BossStrike.Thrust, Vector3.back * 3.6f);
                var enemy = EnemyAttack;
                var start = enemy.transform.position;
                var facing = enemy.transform.rotation;
                GameObject wall = null;
                try
                {
                    if (mode == "sidestep") Teleport(player.position + Vector3.right * 2);
                    if (mode == "wall")
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.layer = LayerMask.NameToLayer("CameraObstacle");
                        wall.transform.position = start + new Vector3(0, 1, -1.3f);
                        wall.transform.localScale = new Vector3(2, 2, 0.1f);
                        Physics.SyncTransforms();
                    }
                    yield return WaitForEnemyPhase(AttackPhase.Recovery);
                    Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
                    Assert.That(enemy.transform.position.x, Is.EqualTo(start.x).Within(0.001f));
                    var travel = start.z - enemy.transform.position.z;
                    if (wall != null) Assert.That(travel, Is.InRange(0.2f, 1f));
                    else Assert.That(travel, Is.EqualTo(2.15f).Within(0.01f));
                    Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(mode == "hit" ? 26 : 10));
                }
                finally { if (wall != null) Object.Destroy(wall); }
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesLeapLandsBeforeDamageAndCanBeInterruptedInAir()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var interrupt in new[] { false, true })
            {
                yield return ForceThird(file, BossStrike.Leap, Vector3.back * 5);
                var enemy = EnemyAttack;
                var ground = enemy.transform.position;
                yield return Frames(44);
                Assert.That(enemy.transform.position.y - ground.y, Is.GreaterThan(0.75f));
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
                if (interrupt)
                {
                    var receiver = enemy.GetComponent<DamageReceiver>();
                    Assert.That(receiver.TryReceiveDamage(100), Is.True);
                    yield return Frames(40);
                    Assert.That(enemy.Approach.State, Is.EqualTo(BossApproachState.Finished));
                    Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
                }
                else
                {
                    var raised = enemy.transform.position;
                    reader.SendMessage("OnApplicationFocus", false);
                    yield return Frames(22);
                    Assert.That(enemy.transform.position, Is.EqualTo(raised));
                    yield return ResumeAfterFocus();
                    yield return WaitForEnemyPhase(AttackPhase.Recovery);
                    Assert.That(ground.z - enemy.transform.position.z, Is.EqualTo(3.55f).Within(0.01f));
                    Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(36));
                    yield return Frames(60);
                    Assert.That(enemy.IsAttacking, Is.True);
                }
                Assert.That(enemy.transform.position.y, Is.EqualTo(ground.y).Within(0.001f));
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesShoulderCanBlockButNotParryOrIai()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var held in new[] { true, false })
            {
                yield return ForceThird(file, BossStrike.Shoulder, Vector3.back * 1.25f);
                var enemy = EnemyAttack;
                Assert.That(enemy.CanIaiCounter, Is.False);
                var start = player.position;
                for (var i = 0; i < 60 && enemy.Elapsed < enemy.Timing.Windup - 0.08f; i++) yield return null;
                if (held) SetKeys(Key.F);
                else yield return TapParry();
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                SetKeys();
                Assert.That(Attack.Defense.SuccessfulParries, Is.Zero);
                Assert.That(Attack.Spirit.Current, Is.Zero);
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(held ? 22 : 31));
                yield return Frames(20);
                Assert.That(start.z - player.position.z, Is.EqualTo(held ? 0 : 0.8f).Within(0.025f));
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesStopAfterLimitWallOrNoLegalChoice()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var mode in new[] { "limit", "empty", "wall", "far" })
            {
                var fields = mode == "limit" ? @",""maxChain"":2" :
                    mode == "empty" ? @",""cleave"":{""weight"":0},""delayed"":{""weight"":0}" : "";
                yield return StartBranchRound(file, @",""stopWeight"":0" + fields);
                var origin = player.position;
                var enemy = EnemyAttack;
                GameObject wall = null;
                try
                {
                    if (mode == "far") Teleport(enemy.transform.position + Vector3.back * 6.5f);
                    if (mode == "wall")
                    {
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.layer = LayerMask.NameToLayer("CameraObstacle");
                        wall.transform.position = new Vector3(0, 1, 4.2f);
                        wall.transform.localScale = new Vector3(2, 2, 0.1f);
                        Physics.SyncTransforms();
                    }
                    yield return WaitForEnemyPhase(AttackPhase.Recovery);
                    yield return Frames(14);
                    if (wall != null) wall.SetActive(false);
                    Teleport(origin);
                    yield return WaitForEnemyEnd();
                    Assert.That(enemy.AttackSequence, Is.EqualTo(2), mode);
                }
                finally { if (wall != null) Object.Destroy(wall); }
            }
        }

        [UnityTest]
        public IEnumerator BossBranchesRangedOpeningHasCooldownAndReloadRestoresFirstSweep()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return StartBranchRound(file, @",""maxChain"":2,""thrust"":{""cooldown"":15}");
            yield return WaitForEnemyEnd();
            var enemy = EnemyAttack;
            Teleport(enemy.transform.position + Vector3.back * 5.2f);
            yield return WaitForBossStrike(BossStrike.Thrust);
            Assert.That(enemy.AttackSequence, Is.EqualTo(3));
            yield return WaitForEnemyEnd();
            Teleport(enemy.transform.position + Vector3.back * 5.2f);
            yield return WaitForBossStrike(BossStrike.Sweep);
            Assert.That(enemy.AttackSequence, Is.EqualTo(4));
            yield return StartBranchRound(file);
            yield return WaitForBossStrike(BossStrike.Cleave);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator BossBranchesBreakOnReturnPreventsAnyFinisher()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file, extra: @",""posture"":{""maximum"":20},
                ""bossBranches"":{""enabled"":true,""stopWeight"":0}");
            yield return WaitForReturnCut();
            yield return ParryCurrentBossCut();
            yield return Frames(45);
            Assert.That(EnemyAttack.Posture.IsBroken, Is.True);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.None));
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(2));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator BossBranchesLeapCannotCrossWallOrFollowMovedTarget()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return ForceThird(file, BossStrike.Leap, Vector3.back * 5);
            var enemy = EnemyAttack;
            var start = enemy.transform.position;
            var facing = enemy.transform.rotation;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = start + new Vector3(0, 0.4f, -2);
                wall.transform.localScale = new Vector3(2, 0.8f, 0.1f);
                Physics.SyncTransforms();
                Teleport(player.position + Vector3.right * 2);
                Time.captureDeltaTime = 0.25f;
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                yield return null;
                Assert.That(start.z - enemy.transform.position.z, Is.InRange(1f, 1.7f));
                Assert.That(enemy.transform.position.y, Is.EqualTo(start.y).Within(0.001f));
                Assert.That(Quaternion.Angle(facing, enemy.transform.rotation), Is.LessThan(0.01f));
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator BossBranchesRejectInvalidGroupAndAllowDisabledBaseline()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return StartBranchRound(file, @",""cleave"":{""attack"":{""damage"":7}}");
            yield return WaitForBossStrike(BossStrike.Cleave);
            Assert.That(EnemyAttack.Damage, Is.EqualTo(7));
            var version = Attack.ConfigVersion;
            foreach (var invalid in new[] { "1", @"{""seed"":0.5}", @"{""maxChain"":4}", @"{""linkDelay"":0.75}",
                @"{""mid"":6}", @"{""repeatScale"":2}", @"{""leap"":{""weight"":-1}}",
                @"{""spin"":{""attack"":{""damge"":10}}}", @"{""thrust"":{""cooldown"":-1}}" })
            {
                file.Write(@"{""damage"":50,""bossBranches"":" + invalid + "}");
                LogAssert.Expect(LogType.Warning, new Regex(@"EnemyAttack\.json.*上一次有效配置.*bossBranches"));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.UsedConfigFallback, Is.True);
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                Assert.That(EnemyAttack.Damage, Is.EqualTo(10));
            }
            yield return BeginBossCombo(file, extra: @",""bossBranches"":{""enabled"":false}");
            yield return WaitForEnemyEnd();
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(2));
        }
    }
}
