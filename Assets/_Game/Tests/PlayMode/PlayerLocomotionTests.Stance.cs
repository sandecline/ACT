using System.Collections;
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
        private IEnumerator SetUpSheathe(AttackConfigFile file, string playerConfig = "{}",
            string spiritConfig = @"{""light1"":100}")
        {
            file.UseForReloads();
            file.WriteGroup("{}", "{}", "{}", playerConfig, spirit: spiritConfig);
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
        }

        private IEnumerator WaitForSheathed()
        {
            for (var i = 0; i < 100 && !Attack.Stance.Ready; i++) yield return null;
            Assert.That(Attack.Stance.Active && Attack.Stance.Ready, Is.True);
        }

        [UnityTest]
        public IEnumerator StanceQueuesAfterAnyLightIncludingFourthAndIgnoresHeldButtons()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""light1"":100}");
            for (var last = 0; last < 4; last++)
            {
                yield return ReloadForAttackConfig();
                for (var i = 0; i <= last; i++)
                {
                    yield return ClickLight();
                    Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(i));
                    if (i < last) yield return WaitForAttackEnd();
                }
                yield return WaitForRecoveryTail();
                var before = Attack.Stamina.Current;
                var spirit = Attack.Spirit.Current;
                InputSystem.QueueStateEvent(mouse, BothAttacks());
                yield return Frames(2);
                Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
                Assert.That(Attack.Stance.Active, Is.False);
                Assert.That(Attack.Stamina.Current, Is.EqualTo(before));
                yield return WaitForAttackEnd();
                Assert.That(Attack.Stance.Active && !Attack.Stance.Ready, Is.True);
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(last == 3 ? 0 : last + 1));
                Assert.That(Attack.Stamina.Current, Is.EqualTo(before - 5).Within(0.001f));
                yield return WaitForSheathed();
                yield return Frames(4);
                Assert.That(Attack.Combo.NextIndex, Is.Zero);
                Assert.That(Attack.IsAttacking || Attack.IsCharging, Is.False);
                Assert.That(Attack.Spirit.Current, Is.EqualTo(spirit));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(2);
                Assert.That(Attack.Stance.Ready && !Attack.IsAttacking, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator StanceWhiffAllowsSheathingThenDrawPreservesSpiritAndRestoresWeapon()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""parry"":125}");
            yield return ReloadForAttackConfig();
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(3);
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            yield return EarnTechniqueParry();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Sheathe));
            var deadline = Attack.Combo.ExpiresAt;
            yield return PressTechnique(MouseButton.Right);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
            yield return WaitForSheathed();
            yield return Frames(2);
            Assert.That(pivot.localPosition.x, Is.EqualTo(-0.38f).Within(0.002f));
            Assert.That(HudPart<Text>("SpiritTitle").text, Does.Contain("已收刀"));
            UiEvidenceCapture.Save("Combat/Sheathed.png");
            var stamina = Attack.Stamina.Current;
            var start = player.position;
            yield return ClickLight();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.DrawSlash));
            Assert.That(Attack.Stance.Active, Is.False);
            Assert.That(stamina - Attack.Stamina.Current, Is.InRange(12f, 12.2f));
            AssertContinuationCleared();
            yield return WaitForAttackEnd();
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(0.75f).Within(0.003f));
            Assert.That(Vector3.Distance(pivot.localPosition, rest), Is.LessThan(0.001f));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(125));
        }

        [UnityTest]
        public IEnumerator StancePreparationBlocksActionsAndReadyMovementCostsStamina()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file);
            yield return PressTechnique();
            var start = player.position;
            SetKeys(Key.F, Key.LeftShift, Key.LeftCtrl, Key.A);
            yield return ClickLight();
            yield return Frames(7);
            Assert.That(Attack.IsAttacking || Dodge.IsDodging || Attack.Defense.IsGuarding || Attack.Defense.IsParrying,
                Is.False);
            Assert.That(HorizontalDistance(start, player.position), Is.LessThan(0.001f));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(85).Within(0.001f));
            SetKeys(Key.A, Key.LeftCtrl, Key.F);
            yield return WaitForSheathed();
            var before = Attack.Stamina.Current;
            yield return Frames(30);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(before - 5).Within(0.02f));
            Assert.That(Attack.Stamina.IsSprinting || Attack.Defense.IsGuarding, Is.False);
            Assert.That(HorizontalDistance(start, player.position), Is.InRange(0.5f, 0.7f));
            SetKeys();
            yield return Frames(2);
            yield return PressContinuationDodge();
            Assert.That(Attack.Stance.Active, Is.False);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            yield return WaitForDodgeEnd();
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Pursuit));
        }

        [UnityTest]
        public IEnumerator StanceDrainExitsAtZeroWithoutOverdraftOrFreeDraw()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file, @"{""staminaMaximum"":20,""sheathedCostPerSecond"":20}");
            yield return PressTechnique();
            yield return WaitForSheathed();
            yield return ClickLight();
            Assert.That(Attack.Stance.Active && !Attack.IsAttacking, Is.True);
            yield return Frames(18);
            Assert.That(Attack.Stance.Active || Attack.IsAttacking, Is.False);
            Assert.That(Attack.Stamina.Current, Is.Zero);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator StanceAttackDuringPreparationInterruptsWithoutTakingSpirit()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file);
            yield return PressTechnique();
            Assert.That(Attack.Stance.Active, Is.True);
            SetKeys(Key.F);
            yield return Frames(2);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Stance.Active, Is.False);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            AssertContinuationCleared();
            SetKeys();
            yield return Frames(30);
            Assert.That(Attack.IsAttacking || Attack.Stance.Active, Is.False);
        }

        [UnityTest]
        public IEnumerator StanceDrawHitsOnceWithSpiritRewardAndLateChordIsRejected()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file);
            yield return PressTechnique();
            yield return WaitForSheathed();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            var target = EnemyAttack.GetComponent<DamageReceiver>();
            Assert.That(target.TotalDamage, Is.EqualTo(30));
            Assert.That(target.HitCount, Is.EqualTo(2));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(233));
            Assert.That(Attack.Spirit.Gained, Is.EqualTo(115));
            Assert.That(Attack.Spirit.Spent, Is.Zero);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return Frames(46);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return Frames(2);
            Assert.That(Attack.IsCharging && !Attack.Stance.Active, Is.True);
        }

        [UnityTest]
        public IEnumerator StanceEarlyChordUsesSpiritEarnedByThisSwingAndWaitsForRecovery()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""light1"":100}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.Stance.Queued, Is.True);
            UiEvidenceCapture.Save("Readability/Queued.png");
            Assert.That(Attack.Stance.Active, Is.False);
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            Assert.That(Attack.Stance.Active && !Attack.IsCharging, Is.True);
        }

        [UnityTest]
        public IEnumerator StanceHeldLightThenHeavyDuringRecoveryCountsOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""light1"":100}");
            yield return ReloadForAttackConfig();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(2);
            yield return WaitForRecoveryTail();
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return Frames(20);
            Assert.That(Attack.Stance.Active && !Attack.IsAttacking, Is.True);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return WaitForSheathed();
            yield return null;
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("拔刀斩").And.Contain("居合"));
            UiEvidenceCapture.Save("Readability/Ready.png");
        }

        [UnityTest]
        public IEnumerator StanceDelayedChordOutsideComboUsesOwnTolerance()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file);
            yield return Frames(26);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            UiEvidenceCapture.Save("Readability/Available.png");
            var time = System.Math.Max(InputState.currentTime, mouse.lastUpdateTime) + 0.001;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right), time);
            InputSystem.QueueStateEvent(mouse, BothAttacks(), time + 0.12);
            yield return Frames(2);
            Assert.That(Attack.Stance.Active && !Attack.IsCharging, Is.True);
        }

        [UnityTest]
        public IEnumerator StanceChordCanStraddleEndOfLightWithoutDoubleAction()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(FightingSpirit));
            file.Write(@"{""light1"":100}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            for (var i = 0; i < 10 && Attack.Elapsed + Time.deltaTime < Attack.Timing.Duration; i++)
                yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return Frames(2);
            Assert.That(Attack.Stance.Active, Is.True);
            Assert.That(Attack.IsAttacking || Attack.HasPendingChord, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(85).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator StanceAllowsEmptySpiritButRequiresSufficientEntryStamina()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file, spiritConfig: @"{""light1"":0}");
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.Sheathe));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return WaitForSheathed();
            Assert.That(Attack.Spirit.Current, Is.Zero);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            file.WriteGroup("{}", "{}", "{}", @"{""staminaMaximum"":14}", spirit: @"{""light1"":100}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressTechnique();
            Assert.That(Attack.IsAttacking || Attack.Stance.Active, Is.False);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(4));
            Assert.That(HudPart<Text>("SpiritTitle").text, Is.EqualTo("体力不足"));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
        }
    }
}
