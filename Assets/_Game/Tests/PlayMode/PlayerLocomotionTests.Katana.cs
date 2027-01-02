#if UNITY_EDITOR
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator KatanaReachConnectsAfterStepButMissesBeyondTipAndStopsClose()
        {
            var target = Target("TargetCenter").GetComponent<DamageReceiver>();
            Teleport(target.transform.position + Vector3.back * 3.25f);
            yield return Frames(3);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(target.HitCount, Is.Zero);
            yield return Frames(40);
            Teleport(target.transform.position + Vector3.back * 2.72f);
            yield return Frames(3);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Timing.Windup * 0.68f);
            UiEvidenceCapture.Save("Reach/Load.png");
            Assert.That(target.HitCount, Is.Zero);
            for (var i = 0; i < 40 && target.HitCount == 0; i++) yield return null;
            Assert.That(target.HitCount, Is.EqualTo(1));
            UiEvidenceCapture.Save("Reach/Contact.png");
            yield return WaitForAttackEnd();
            Teleport(target.transform.position + Vector3.back * 1.19f);
            yield return Frames(3);
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(HorizontalDistance(player.position, target.transform.position), Is.EqualTo(1.12f).Within(0.006f));
            Assert.That(target.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator KatanaEnemyStepLocksDirectionAndRestoresSpawn()
        {
            var enemy = EnemyAttack;
            var spawn = enemy.transform.position;
            enemy.enabled = true;
            Teleport(spawn + Vector3.back * 2.77f);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var rotation = enemy.transform.rotation;
            Assert.That(enemy.transform.position, Is.EqualTo(spawn));
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return Frames(2);
            Assert.That(HorizontalDistance(spawn, enemy.transform.position), Is.EqualTo(0.36f).Within(0.005f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            yield return WaitForEnemyEnd();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Teleport(player.position + Vector3.right * 2.1f);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(Quaternion.Angle(enemy.transform.rotation, rotation), Is.LessThan(0.1f));
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            enemy.GetComponent<ActorHealth>().ResetForEncounter();
            Assert.That(enemy.transform.position, Is.EqualTo(spawn));
        }

        [UnityTest]
        public IEnumerator KatanaFourStepsUseActiveTimeAtThreeFrameRates()
        {
            var distances = new[] { 0.5f, 0.42f, 0.64f, 0.8f };
            var costs = new[] { 8, 8, 11, 15 };
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                PlayerReceiver.Health.ResetForEncounter();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(3);
                var duration = 0f;
                for (var index = 0; index < 4; index++)
                {
                    var start = player.position;
                    // 自然收招与下一次点按之间可以回体，单次费用只比较本次输入前后。
                    var before = Attack.Stamina.Current;
                    yield return ClickLight();
                    Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
                    Assert.That(Attack.Stamina.Current, Is.EqualTo(before - costs[index]).Within(0.01f));
                    Assert.That(HorizontalDistance(start, player.position), Is.LessThan(0.001f));
                    duration += Attack.Timing.Duration;
                    yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd);
                    var end = player.position;
                    Assert.That(end.z - start.z, Is.EqualTo(distances[index]).Within(0.003f), $"{fps} FPS 第 {index + 1} 刀");
                    Assert.That(end.x, Is.EqualTo(start.x).Within(0.001f));
                    yield return WaitForAttackEnd();
                    Assert.That(HorizontalDistance(end, player.position), Is.LessThan(0.001f));
                }
                Assert.That(duration, Is.EqualTo(3).Within(0.0001f));
                Assert.That(Attack.Combo.NextIndex, Is.Zero);
                Assert.That(player.position.z, Is.EqualTo(-1.64f).Within(0.005f));
            }
        }

        [UnityTest]
        public IEnumerator KatanaStepCannotPassWallOrMakeUpBlockedDistance()
        {
            Teleport(new Vector3(-4, 0, -4));
            var wall = new GameObject("KatanaStepObstacle");
            try
            {
                wall.transform.position = player.position + new Vector3(0, 1, controller.radius + 0.12f);
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 2, 0.1f);
                Physics.SyncTransforms();
                yield return Frames(3);
                var start = player.position;
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd);
                var blocked = player.position;
                Assert.That(blocked.z - start.z, Is.InRange(0.01f, 0.17f));
                wall.SetActive(false);
                yield return WaitForAttackEnd();
                Assert.That(HorizontalDistance(blocked, player.position), Is.LessThan(0.001f));
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator KatanaStepStopsOnHitAndNeverCarriesIntoAnotherAction()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(3);
            var start = player.position;
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Timing.Windup);
            var contact = player.position;
            Assert.That(contact.z - start.z, Is.InRange(0.15f, 0.35f));
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            yield return Frames(50);
            Assert.That(Attack.IsAttacking || HitReaction.IsStunned, Is.False);
            Assert.That(HorizontalDistance(contact, player.position), Is.LessThan(0.001f));
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(HorizontalDistance(contact, player.position), Is.EqualTo(0.88f).Within(0.003f));
        }

        [UnityTest]
        public IEnumerator KatanaConfiguredStepSurvivesLargeFrameAndRejectsInvalidDistance()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.Write(@"{""light1"":{""stepDistance"":0.65,""windup"":0.125,""active"":0.0625}}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            var start = player.position;
            Time.captureDeltaTime = 0.25f;
            yield return Frames(3);
            Assert.That(player.position.z - start.z, Is.EqualTo(0.65f).Within(0.003f));
            Time.captureDeltaTime = 1f / 60;
            file.Write(@"{""light4"":{""stepDistance"":-1}}");
            LogAssert.Expect(LogType.Warning, new Regex(@"上一次有效配置.*light4.stepDistance"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            Assert.That(Attack.UsedConfigFallback, Is.True);
        }

        [UnityTest]
        public IEnumerator KatanaFinisherResistsOnlyDuringStrike()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            for (var index = 0; index < 3; index++)
            {
                yield return ClickLight();
                yield return WaitForAttackEnd();
            }
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(3));
            yield return WaitForCancelElapsed(Attack.Timing.Windup + 0.04f);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.IsAttacking && !HitReaction.IsStunned, Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            UiEvidenceCapture.Save("Combat/KatanaFinisher.png");
            yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd + 0.05f);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(!Attack.IsAttacking && HitReaction.IsStunned, Is.True);
        }
    }
}
#endif
