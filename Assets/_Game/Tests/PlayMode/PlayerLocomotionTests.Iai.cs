using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator PrepareIai(AttackConfigFile file, int points, string enemy = "{}", string iai = "{}")
        {
            file.WriteGroup("{}", "{}", enemy, spirit: "{\"light1\":" + points + ",\"iai\":" + iai + "}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressTechnique();
            yield return WaitForSheathed();
            EnemyAttack.GetComponent<ActorHealth>().ResetForEncounter();
        }

        private IEnumerator TapIai()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Iai));
            Assert.That(Attack.Iai.Active && !Attack.Stance.Active && !Attack.IsCharging, Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState());
        }

        [UnityTest]
        public IEnumerator IaiThreeTiersCounterRealAttackAtDifferentFrameRatesAndOnlyHitOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            var states = new[] { "IaiFlash", "IaiCross", "IaiTrace" };
            var damage = new[] { 40f, 85f, 150f };
            var posture = new[] { 30f, 65f, 100f };
            for (var i = 0; i < 3; i++)
            {
                Time.captureDeltaTime = 1f / (30 << i);
                var points = (i + 1) * 100;
                yield return PrepareIai(file, points);
                var target = EnemyAttack.GetComponent<DamageReceiver>();
#if UNITY_EDITOR
                // 只提高测试场景内敌人的生命上限，以便观察三级完整伤害和架势扣除。
                var health = new UnityEditor.SerializedObject(target.Health);
                health.FindProperty("maximum").floatValue = 300;
                health.ApplyModifiedPropertiesWithoutUndo();
                health.Dispose();
                target.Health.ResetForEncounter();
#endif
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                for (var j = 0; j < 180 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.095f; j++)
                    yield return null;
                yield return TapIai();
                Assert.That(Attack.Spirit.Current, Is.Zero);
                Assert.That(Attack.Spirit.Spent, Is.EqualTo(points));
                Assert.That(Attack.Iai.Level, Is.EqualTo(i + 1));
                yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.7f);
                Assert.That(Attack.Iai.Succeeded && Attack.Iai.Protected, Is.True);
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(target.TotalDamage, Is.EqualTo(damage[i]));
                Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(EnemyAttack.Posture.Maximum - posture[i]));
                var visual = player.Find("Visual");
                Assert.That(visual.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName(states[i]), Is.True);
                Assert.That(HudPart<Text>("SpiritTitle").text, Does.Contain("识破"));
                var trails = visual.Find("WeaponPivot").GetComponentsInChildren<LineRenderer>();
                Assert.That(System.Array.FindAll(trails, t => t.enabled && t.positionCount >= 2
                    && t.bounds.size.magnitude > 0.5f).Length, Is.EqualTo(i + 1));
                UiEvidenceCapture.Save($"Combat/IaiLevel{i + 1}.png");
                yield return WaitForAttackEnd();
                yield return null;
                Assert.That(target.HitCount, Is.EqualTo(1));
                Assert.That(Attack.Iai.Active || Attack.Iai.Protected, Is.False);
                Assert.That(System.Array.Exists(trails, t => t.enabled), Is.False);
                Assert.That(Attack.Spirit.Current, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator IaiLongFrameTurnsAndStepsTowardsRealContactBeforeApplyingSlash()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 250);
            var start = player.position;
            EnemyAttack.transform.position = start + Vector3.right * 1.7f;
            Physics.SyncTransforms();
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.09f; i++)
                yield return null;
            yield return TapIai();
            Time.captureDeltaTime = 0.25f;
            yield return null;
            Assert.That(Attack.Iai.Succeeded, Is.True);
            Assert.That(Attack.Elapsed, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(player.position.x - start.x, Is.EqualTo(0.3f).Within(0.003f));
            Assert.That(player.position.z, Is.EqualTo(start.z).Within(0.003f));
            yield return null;
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(95.625f));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiHeavyDuringPreparationRequiresNewPressAndMissSpendsRemainder()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file, spiritConfig: @"{""light1"":250}");
            yield return PressTechnique();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return WaitForSheathed();
            yield return Frames(3);
            Assert.That(Attack.IsAttacking || Attack.IsCharging, Is.False);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(250));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            var target = EnemyAttack.GetComponent<DamageReceiver>();
            target.Health.ResetForEncounter();
            var posture = EnemyAttack.Posture.Current;
            yield return TapIai();
            Assert.That(Attack.Iai.Level, Is.EqualTo(2));
            Assert.That(Attack.Iai.Spent, Is.EqualTo(250));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Iai.Succeeded || PlayerReceiver.IsInvulnerable, Is.False);
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(target.TotalDamage, Is.EqualTo(38.25f).Within(0.001));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(posture - 29.25f).Within(0.001));
            Assert.That(Attack.Spirit.Current, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiUncounterableEnemyInterruptsInsideWindowWithoutRefund()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100, @"{""canIaiCounter"":false}");
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.09f; i++)
                yield return null;
            yield return TapIai();
            yield return Frames(7);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(EnemyAttack.Damage));
            Assert.That(Attack.Iai.Succeeded || Attack.IsAttacking, Is.False);
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiWindowExcludesExactEndAndRejectsLongerThanWindupOnReload()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            Time.captureDeltaTime = 1f / 64;
            yield return PrepareIai(file, 100, iai: @"{""counterWindow"":0.125}");
            yield return TapIai();
            yield return WaitForCancelElapsed(0.125f);
            Assert.That(Attack.Elapsed, Is.EqualTo(0.125f));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Assert.That(Attack.IsAttacking, Is.False);
            file.WriteGroup("{}", "{}", "{}", spirit: @"{""light1"":200,""iai"":{""counterWindow"":0.3}}");
            LogAssert.Expect(LogType.Warning, new Regex("配置读取失败.*上一次有效配置.*counterWindow"));
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator IaiProtectionStopsFollowUpButExpiresDuringRecovery()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100);
            yield return TapIai();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.IsInvulnerable, Is.True);
            yield return WaitForCancelElapsed(0.3f);
            Assert.That(StrikeFrom(180), Is.True);
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            yield return WaitForCancelElapsed(0.38f);
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.Spirit.Current, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiCounterDashObeysWallAndCannotHitThroughIt()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 300);
            var start = player.position;
            var wall = new GameObject("IaiObstacle") { layer = LayerMask.NameToLayer("CameraObstacle") };
            try
            {
                wall.transform.position = start + Vector3.forward * 0.65f + Vector3.up;
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 2, 0.1f);
                Physics.SyncTransforms();
                yield return TapIai();
                Assert.That(PlayerReceiver.TryReceiveMeleeDamage(10, start + Vector3.forward * 4), Is.True);
                Assert.That(Attack.Iai.StepDistance, Is.EqualTo(2.1f));
                yield return WaitForAttackEnd();
                Assert.That(HorizontalDistance(start, player.position), Is.InRange(0.01f, 0.55f));
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
            }
            finally { Object.Destroy(wall); }
        }
    }
}
