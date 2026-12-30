using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [Test]
        public void SpiritBlockedAndDirectContactShareOneRewardRegardlessOfOrder()
        {
            var reward = new SpiritReward(15, 0.5);
            Assert.That(reward.Claim(DefenseResult.Parried), Is.Zero);
            Assert.That(reward.Claim(DefenseResult.Blocked), Is.EqualTo(7.5));
            Assert.That(reward.Claim(DefenseResult.Blocked), Is.Zero);
            Assert.That(reward.Claim(DefenseResult.Unprotected), Is.EqualTo(7.5));
            Assert.That(reward.Claim(DefenseResult.GuardBroken), Is.Zero);
            reward = new SpiritReward(15, 0.5);
            Assert.That(reward.Claim(DefenseResult.Unprotected), Is.EqualTo(15));
            Assert.That(reward.Claim(DefenseResult.Blocked), Is.Zero);
        }

        [UnityTest]
        public IEnumerator SpiritFourLightHitsPayBaseOnlyEvenWithMultipleTargets()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var side = Target("TargetRight").transform;
            side.position = Target("TargetCenter").transform.position + Vector3.right * 0.95f;
            Physics.SyncTransforms();
            var expected = new[] { 10, 20, 35, 60 };
            foreach (var amount in expected)
            {
                yield return ClickLight();
                yield return WaitForAttackEnd();
                Assert.That(Attack.Spirit.Current, Is.EqualTo(amount));
            }
            Assert.That(side.GetComponent<DamageReceiver>().HitCount, Is.GreaterThan(0));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(4));
            Assert.That(Attack.Spirit.Gained, Is.EqualTo(60));
            Assert.That(Attack.Spirit.TrySpendLevel(), Is.False);
            Assert.That(Attack.Spirit.Spent, Is.Zero);
            Assert.That(HudFill("SpiritFill1"), Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(HudFill("SpiritFill2"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator SpiritWhiffAndChargeStartEarnNothingBothThrustsEarnOnHit()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(20));
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(20));
            yield return ReleaseHeavy();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(55));
        }

        [UnityTest]
        public IEnumerator SpiritParryRefreshAndDodgePayOneContinuationBonus()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressContinuationDodge(Key.W);
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            for (var i = 0; i < 2; i++)
            {
                yield return TapParry();
                Assert.That(StrikeFrom(0), Is.True);
            }
            Assert.That(Attack.Spirit.Current, Is.EqualTo(70));
            Assert.That(Attack.Combo.ParryContinuation, Is.True);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(90));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(105));
        }

        [UnityTest]
        public IEnumerator SpiritWhiffAfterDodgeCannotCarryBonusToThirdStrike()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressContinuationDodge();
            yield return WaitForDodgeEnd();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(10));
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(2));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(25));
        }

        [UnityTest]
        public IEnumerator SpiritSpendingCapsOverflowAndHudShowsPartialLevels()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""parry"":125.5}");
            yield return ReloadForAttackConfig();
            var spirit = Attack.Spirit;
            for (var i = 0; i < 2; i++)
            {
                yield return TapParry();
                Assert.That(StrikeFrom(0), Is.True);
            }
            yield return Frames(2);
            Assert.That(spirit.Levels, Is.EqualTo(2));
            Assert.That(HudPart<Text>("SpiritValue").text, Is.EqualTo("251 / 300"));
            Assert.That(HudFill("SpiritFill1"), Is.EqualTo(1));
            Assert.That(HudFill("SpiritFill2"), Is.EqualTo(1));
            Assert.That(HudFill("SpiritFill3"), Is.EqualTo(0.51f).Within(0.001f));
            UiEvidenceCapture.Save("Combat/SpiritLevels.png");
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(spirit.Levels, Is.EqualTo(3));
            Assert.That(spirit.Gained, Is.EqualTo(300));
            Assert.That(spirit.Overflow, Is.EqualTo(76.5));
            Assert.That(spirit.TrySpendLevel(), Is.True);
            Assert.That(spirit.Current, Is.EqualTo(200));
            Assert.That(spirit.Spent, Is.EqualTo(100));
            yield return Frames(2);
            Assert.That(HudFill("SpiritFill3"), Is.Zero);
            PlayerReceiver.Health.ResetForEncounter();
            Assert.That(spirit.Gained + spirit.Spent + spirit.Overflow + spirit.Current, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SpiritPersistsThroughGuardBreakAndDamageUntilDeath()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDefense));
            file.Write(@"{""guardCost"":150}");
            yield return ReloadForAttackConfig();
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            yield return HoldGuard();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(HitReaction.IsGuardBroken, Is.True);
            SetKeys();
            yield return Frames(120);
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(30));
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Assert.That(Attack.Spirit.Gained, Is.EqualTo(30));
        }

        [UnityTest]
        public IEnumerator SpiritInvalidFieldAndRevisionKeepWholePriorGroup()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""pointsPerLevel"":40,""light1"":45}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            foreach (var invalid in new[] { @"{""blockedRatio"":1.1}", @"{""revision"":2}", @"{""pointsPerLevel"":0}" })
            {
                file.WriteGroup(@"{""light1"":{""damage"":50}}", "{}", "{}", spirit: invalid);
                LogAssert.Expect(LogType.Warning, new Regex("配置读取失败.*上一次有效配置.*" + version));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.Spirit.Current, Is.Zero);
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                yield return ClickLight();
                yield return WaitForAttackEnd();
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(10));
                Assert.That(Attack.Spirit.Current, Is.EqualTo(45));
                Assert.That(Attack.Spirit.TrySpendLevel(), Is.True);
                Assert.That(Attack.Spirit.Current, Is.EqualTo(5));
            }
        }
    }
}
