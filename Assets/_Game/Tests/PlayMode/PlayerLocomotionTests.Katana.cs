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
        public IEnumerator KatanaFourStepsUseActiveTimeAtThreeFrameRates()
        {
            var distances = new[] { 0.25f, 0.2f, 0.4f, 0.5f };
            var costs = new[] { 10, 20, 34, 54 };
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
                    yield return ClickLight();
                    Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
                    Assert.That(Attack.Stamina.Current, Is.EqualTo(100 - costs[index]).Within(0.01f));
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
                Assert.That(player.position.z, Is.EqualTo(-2.65f).Within(0.005f));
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
            yield return WaitForCancelElapsed(Attack.Timing.Windup + 0.04f);
            var contact = player.position;
            Assert.That(contact.z - start.z, Is.InRange(0.05f, 0.19f));
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            yield return Frames(50);
            Assert.That(Attack.IsAttacking || HitReaction.IsStunned, Is.False);
            Assert.That(HorizontalDistance(contact, player.position), Is.LessThan(0.001f));
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(HorizontalDistance(contact, player.position), Is.LessThan(0.001f));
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
