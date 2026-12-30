using System.Collections;
using System.Text.RegularExpressions;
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
        private IEnumerator PressTechnique(MouseButton first = MouseButton.Left)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(first));
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return null;
            Assert.That(Attack.HasPendingChord || reader.HeavyAttackHeld || reader.LightAttackHeld, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private IEnumerator EarnTechniqueParry()
        {
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Breaker));
        }

        [UnityTest]
        public IEnumerator TechniquePursuitAfterThirdDodgeRestoresFourthOnlyOnHit()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""light3"":100}");
            yield return ReloadForAttackConfig();
            for (var index = 0; index < 3; index++)
            {
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
                if (index < 2) yield return WaitForAttackEnd();
            }
            yield return WaitForCancelElapsed(Attack.Timing.DodgeCancelStartTime);
            yield return PressContinuationDodge();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(120));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(3));
            var stamina = Attack.Stamina.Current;
            yield return PressTechnique(MouseButton.Right);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Pursuit));
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(20));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(stamina - 10).Within(0.001f));
#if UNITY_EDITOR
            yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.55f);
            if (Fighter.RigVisible) CaptureFighter("Pursuit");
#endif
            yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd);
            Assert.That(player.Find("Visual").GetComponent<Animator>().GetCurrentAnimatorStateInfo(0)
                .IsName("PursuitSlash"), Is.True);
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.PursuitUsed && Attack.Combo.DodgePreservationUsed, Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(3));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(20), "追风斩本身不回充。");
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(56));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(3));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(55));
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TechniqueBreakerUsesLatestParryAndEndsCombo()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""parry"":100}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressContinuationDodge(Key.W);
            yield return WaitForDodgeEnd();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Pursuit));
            yield return EarnTechniqueParry();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            var stamina = Attack.Stamina.Current;
            yield return PressTechnique();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Breaker));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(10));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(stamina - 12).Within(0.001f));
            AssertContinuationCleared();
            yield return WaitForCancelElapsed(Attack.Timing.Windup + 0.05f);
#if UNITY_EDITOR
            if (Fighter.RigVisible) CaptureFighter("Breaker");
#endif
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.IsAttacking && !HitReaction.IsStunned, Is.True);
            Assert.That(player.Find("Visual").GetComponent<Animator>().GetCurrentAnimatorStateInfo(0)
                .IsName("BreakerSlash"), Is.True);
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(205));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(34));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(10));
            UiEvidenceCapture.Save("Combat/BreakerSlash.png");
            yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd + 0.03f);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(!Attack.IsAttacking && HitReaction.IsStunned, Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(20));
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator TechniquePursuitWhiffOrInterruptSpendsAndLosesProgress()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""parry"":100}");
            foreach (var interrupt in new[] { false, true })
            {
                yield return ReloadForAttackConfig();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(3);
                yield return ClickLight();
                yield return WaitForAttackEnd();
                yield return EarnTechniqueParry();
                yield return PressContinuationDodge();
                yield return WaitForDodgeEnd();
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
                var start = player.position;
                yield return PressTechnique();
                Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Pursuit));
                if (interrupt) Assert.That(StrikeFrom(0), Is.True);
                yield return WaitForAttackEnd();
                Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(interrupt ? 0 : 2.1f).Within(0.003f));
                Assert.That(Attack.Spirit.Current, Is.Zero);
                Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
                AssertContinuationCleared();
            }
        }

        [UnityTest]
        public IEnumerator TechniqueInsufficientResourcesConsumeChordWithoutLeakingSingles()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            foreach (var enoughSpirit in new[] { false, true })
            {
                file.WriteGroup("{}", "{}", "{}", enoughSpirit ? @"{""staminaMaximum"":11}" : "{}",
                    spirit: enoughSpirit ? @"{""parry"":100}" : "{}");
                yield return ReloadForAttackConfig();
                yield return EarnTechniqueParry();
                var before = Attack.Spirit.Current;
                var stamina = Attack.Stamina.Current;
                yield return PressTechnique();
                yield return Frames(12);
                Assert.That(Attack.IsAttacking || Attack.HasPendingChord, Is.False);
                Assert.That(Attack.Spirit.Current, Is.EqualTo(before));
                Assert.That(Attack.Spirit.Spent, Is.Zero);
                Assert.That(Attack.Stamina.Current, Is.EqualTo(stamina));
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator TechniqueWindowExpiresOnTimeOrHitButFreezesOnFocusLoss()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return PressContinuationDodge();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Pursuit));
            yield return Frames(24);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return EarnTechniqueParry();
            yield return Frames(30);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return EarnTechniqueParry();
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return Frames(24);
            yield return EarnTechniqueParry();
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(45);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Breaker));
            yield return ResumeAfterFocus();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Breaker));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator TechniquePursuitWindowAndDodgeCooldownUseIdenticalDeadlines()
        {
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                Teleport(new Vector3(-4, 0, 0));
                yield return Frames(2);
                yield return PressContinuationDodge();
                yield return WaitForDodgeEnd();
                for (var i = 0; i < fps && Dodge.CooldownRemaining > 0; i++)
                {
                    Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Pursuit), $"步长 1/{fps}");
                    yield return null;
                }
                Assert.That(Dodge.CooldownRemaining, Is.Zero);
                Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            }
        }

        [UnityTest]
        public IEnumerator TechniquePendingSingleYieldsToReadyDodgeWithoutReplay()
        {
            Teleport(new Vector3(-4, 0, 0));
            yield return Frames(2);
            yield return PressContinuationDodge();
            yield return WaitForDodgeEnd();
            for (var i = 0; i < 30 && Dodge.CooldownRemaining > 0.08f; i++) yield return null;
            SetKeys(Key.LeftShift);
            yield return null;
            Assert.That(Dodge.HasBufferedDodge, Is.True);
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            yield return Frames(5);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Attack.HasPendingChord || Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return WaitForDodgeEnd();
            yield return Frames(8);
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator TechniqueCustomWindowCostsAndInvalidTimingUseAtomicSnapshot()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup(@"{""breaker"":{""damage"":33,""postureDamage"":55}}", "{}", "{}",
                @"{""breakerCost"":100}", spirit: @"{""parry"":125,""breakerWindow"":0.75}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            yield return EarnTechniqueParry();
            yield return Frames(31);
            yield return PressTechnique();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Breaker));
            Assert.That(Attack.Stamina.Current, Is.Zero);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(25));
            yield return WaitForAttackEnd();
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(195));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(33));
            file.WriteGroup("{}", "{}", "{}", spirit: @"{""pursuitWindow"":-0.2}");
            LogAssert.Expect(LogType.Warning, new Regex(@"上一次有效配置.*pursuitWindow"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
        }
    }
}
