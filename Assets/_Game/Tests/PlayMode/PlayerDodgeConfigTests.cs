using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator DodgeConfigControlsMovementImmunityRecoveryAndCooldown()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDodgeController));
            file.Write(@"{""distance"":1.5,""moveDuration"":0.25,""recoveryDuration"":0.125,""cooldown"":0.5,
                ""invulnerabilityStart"":0.0625,""invulnerabilityEnd"":0.1875}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            var origin = player.position;
            SetKeys(Key.LeftShift);
            for (var tick = 1; tick <= 24; tick++)
            {
                yield return null;
                if (tick == 2) SetKeys();
                Assert.That(Dodge.Elapsed, Is.EqualTo(tick / 64f));
                Assert.That(Dodge.Phase, Is.EqualTo(tick < 16 ? DodgePhase.Moving : DodgePhase.Recovery));
                Assert.That(PlayerReceiver.IsInvulnerable, Is.EqualTo(tick >= 4 && tick < 12));
                if (tick == 4)
                    Assert.That(PlayerReceiver.TryReceiveDamage(9), Is.False);
                if (tick >= 16)
                    Assert.That(HorizontalDistance(origin, player.position), Is.EqualTo(1.5f).Within(0.02f));
            }
            yield return null;
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(Dodge.CooldownRemaining, Is.EqualTo(0.5f - 1f / 64).Within(0.001f));
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys();
            yield return Frames(32);
            Assert.That(Dodge.CanStartDodge, Is.True);
        }

        [UnityTest]
        public IEnumerator DodgeConfigSetsBothWindowsWithoutRenewingTheSecondDodge()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDodgeController));
            file.Write(@"{""comboContinuationWindow"":0.625,""dodgeContinuationWindow"":1.5,""cooldown"":0}");
            yield return ReloadForAttackConfig();
            file.Write(@"{""comboContinuationWindow"":0,""dodgeContinuationWindow"":0}");
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.Remaining, Is.InRange(0.58f, 0.625f));
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Attack.Combo.Remaining, Is.InRange(1.45f, 1.5f));
            var deadline = Attack.Combo.ExpiresAt;
            SetKeys();
            yield return WaitForDodgeEnd();
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();

            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.DodgeContinuationWindow, Is.Zero);
            Assert.That(Dodge.Cooldown, Is.EqualTo(0.35f));
        }

        [UnityTest]
        public IEnumerator DodgeConfigRejectsConflictsAndRecoversOnReload()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDodgeController));
            file.Write(@"{""distance"":2,""moveDuration"":0.1}");
            LogAssert.Expect(LogType.Warning, new Regex("玩家闪避配置读取失败.*默认值.*invulnerabilityEnd"));
            yield return ReloadForAttackConfig();
            Assert.That(Dodge.Distance, Is.EqualTo(3));
            file.Write(@"{""distance"":2,""invulnerabilityStart"":0,""invulnerabilityEnd"":0,""dodgeContinuationWindow"":2}");
            yield return ReloadForAttackConfig();
            Assert.That(Dodge.InvulnerabilityEnd, Is.Zero);
            file.Write(@"{""distance"":4,""comboContinuationWindow"":-1}");
            LogAssert.Expect(LogType.Warning, new Regex("玩家闪避配置读取失败.*上一次有效配置.*comboContinuationWindow"));
            yield return ReloadForAttackConfig();
            Assert.That(Dodge.Distance, Is.EqualTo(2));
            Assert.That(Attack.DodgeContinuationWindow, Is.EqualTo(2));
            file.Write(@"{""distance"":null,""recoveryDuration"":0}");
            yield return ReloadForAttackConfig();
            Assert.That(Dodge.Distance, Is.EqualTo(3));
            Assert.That(Dodge.RecoveryDuration, Is.Zero);
            Assert.That(Attack.DodgeContinuationWindow, Is.EqualTo(1));
        }
    }
}
