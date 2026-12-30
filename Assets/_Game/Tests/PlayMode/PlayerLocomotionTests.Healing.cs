using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator InjureAndRecover(float damage)
        {
            Assert.That(PlayerReceiver.TryReceiveDamage(damage), Is.True);
            yield return Frames(24);
            Assert.That(HitReaction.IsStunned, Is.False);
        }

        private IEnumerator StartDrinking(Key key = Key.R)
        {
            SetKeys(key);
            yield return null;
            Assert.That(Attack.Healing.Active, Is.True);
            SetKeys();
        }

        [UnityTest]
        public IEnumerator HealingFiveUsesActualAmountAndReset()
        {
            var original = player;
            var healing = Attack.Healing;
            SetKeys(Key.R);
            yield return Frames(3);
            Assert.That(original != null && !healing.Active && healing.Remaining == 5, Is.True);
            SetKeys();
            for (var i = 0; i < 5; i++)
            {
                yield return InjureAndRecover(12);
                yield return StartDrinking();
                yield return Frames(53);
                Assert.That(healing.Remaining, Is.EqualTo(5 - i));
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(88));
                yield return Frames(2);
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
                Assert.That(healing.Applied && healing.Active, Is.True);
                Assert.That(healing.TotalRestored, Is.EqualTo((i + 1) * 12));
                Assert.That(healing.Remaining, Is.EqualTo(4 - i));
                yield return Frames(36);
                Assert.That(healing.Active, Is.False);
            }
            yield return InjureAndRecover(60);
            SetKeys(Key.R);
            yield return Frames(96);
            Assert.That(original != null && !healing.Active && healing.Remaining == 0, Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(40));
            SetKeys();
            Assert.That(HudPart<Text>("HealingCount").text, Is.EqualTo("0 / 5"));
            yield return TogglePause();
            yield return UiClick(Pause.transform, "RestartPractice");
            yield return AwaitDeathMenuReload(original);
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(5));
            Assert.That(Attack.Healing.TotalRestored, Is.Zero);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator HealingBeforeAtAndAfterContactAcrossOneLongFrame()
        {
            // 敌人早起手 1/64 秒。用一次大帧同时跨过生效点和真实接触，不能按帧末时刻回血。
            using var file = new AttackConfigFile();
            file.UseForReloads();
            foreach (var windup in new[] { "0.90625", "0.915625", "0.9375" })
            {
                file.WriteGroup("{}", "{}", "{\"windup\":" + windup + "}");
                yield return ReloadForAttackConfig();
                Time.captureDeltaTime = 1f / 64;
                yield return InjureAndRecover(60);
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                yield return StartDrinking();
                Assert.That(EnemyAttack.Elapsed, Is.EqualTo(1f / 64));
                yield return Frames(50);
                Assert.That(Attack.Healing.Applied, Is.False);
                Time.captureDeltaTime = 0.25f;
                yield return null;
                Time.captureDeltaTime = 1f / 64;
                yield return Frames(2);
                var early = windup == "0.90625";
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(early ? 30 : 65), windup);
                Assert.That(Attack.Healing.Remaining, Is.EqualTo(early ? 5 : 4), windup);
                Assert.That(Attack.Healing.TotalRestored, Is.EqualTo(early ? 0 : 35));
                Assert.That(Attack.Healing.Active, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator HealingBusySlowWalkFreezeAndDodgeAfterCommit()
        {
            yield return InjureAndRecover(60);
            yield return StartDrinking();
            SetKeys(Key.W, Key.LeftCtrl, Key.F, Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(14);
            Assert.That(motor.PlanarVelocity.magnitude, Is.EqualTo(1.4f).Within(0.01f));
            Assert.That(Attack.Defense.IsGuarding || Attack.IsAttacking || Dodge.IsDodging || Dodge.HasBufferedDodge, Is.False);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(100));
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return TogglePause();
            var progress = Attack.Healing.Elapsed;
            yield return Frames(70);
            Assert.That(Attack.Healing.Elapsed, Is.EqualTo(progress));
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(5));
            yield return TogglePause();
            for (var i = 0; i < 80 && Attack.Healing.Elapsed < 0.78f; i++) yield return null;
            Assert.That(Attack.Healing.Active, Is.True);
            Assert.That(HudPart<Text>("HealingTitle").text, Does.Contain("R"));
            Assert.That(HudFill("HealingFill"), Is.InRange(0.8f, 1f));
            UiEvidenceCapture.Save("Healing/Drink.png");
#if UNITY_EDITOR
            if (Fighter.RigVisible)
            {
                CaptureFighter("Drink");
                Assert.That(Fighter.Rig.Root.Find("HealingFlask").gameObject.activeSelf, Is.True);
            }
#endif
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            SetKeys();
            yield return Frames(9);
            Assert.That(!Dodge.IsDodging && Attack.Healing.Applied, Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(75));
            SetKeys(Key.LeftShift);
            yield return Frames(3);
            Assert.That(Dodge.IsDodging && !Attack.Healing.Active, Is.True);
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(4));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(75));
            SetKeys();
#if UNITY_EDITOR
            if (Fighter.RigVisible) Assert.That(Fighter.Rig.Root.Find("HealingFlask").gameObject.activeSelf, Is.False);
#endif
        }

        [UnityTest]
        public IEnumerator HealingRespectsAttackDefenseAndDodgePriorityKeepsSpiritAtZeroStamina()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup("{}", "{}", "{}", @"{""staminaMaximum"":30,""staminaRecovery"":0}", spirit: @"{""light1"":100}");
            yield return ReloadForAttackConfig();
            yield return InjureAndRecover(60);
            SetKeys(Key.R, Key.F);
            yield return Frames(2);
            Assert.That(Attack.Defense.IsGuarding && !Attack.Healing.Active, Is.True);
            SetKeys(); yield return Frames(15);
            SetKeys(Key.R);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking && !Attack.Healing.Active, Is.True);
            SetKeys();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            SetKeys(Key.R, Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.Healing.Active, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Stamina.Current, Is.Zero);
            yield return StartDrinking();
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
            yield return Frames(96);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            Assert.That(Attack.Healing.Used, Is.EqualTo(1));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(75));
        }

        [UnityTest]
        public IEnumerator HealingRejectsStunAndStanceAndClearsOnDeath()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100);
            Assert.That(StrikeFrom(0), Is.True);
            SetKeys(Key.R);
            yield return Frames(28);
            Assert.That(Attack.Healing.Active, Is.False);
            SetKeys(); yield return Frames(2);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressTechnique();
            yield return WaitForSheathed();
            SetKeys(Key.R); yield return Frames(2);
            Assert.That(Attack.Stance.Ready && !Attack.Healing.Active, Is.True);
            SetKeys(); yield return InjureAndRecover(10);
            yield return StartDrinking();
            yield return Frames(20);
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            yield return Frames(6);
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(5));
            Assert.That(Attack.Healing.Active, Is.False);
            var original = player;
            SetKeys(Key.R); yield return Frames(90);
            Assert.That(original != null && Pause.IsDeathVisible && !PlayerReceiver.Health.IsAlive, Is.True);
            SetKeys();
        }

        [UnityTest]
        public IEnumerator HealingConfigFallbackAndRepairedValuesTakeEffectOnlyOnReload()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerHealing));
            file.Write(@"{""uses"":2,""amount"":13,""applyAt"":0.2,""duration"":0.4,""walkRatio"":0.25}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(2));
            foreach (var bad in new[] { @"{""uses"":1.5}", @"{""amount"":0}", @"{""duration"":0.4}", @"{""walkRatio"":1.1}", @"{""revision"":2}" })
            {
                file.Write(bad);
                LogAssert.Expect(LogType.Warning, new Regex("配置读取失败.*整组使用上一次有效配置"));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.UsedConfigFallback && Attack.ConfigVersion == version, Is.True);
            }
            file.Write("{}");
            yield return InjureAndRecover(40);
            yield return StartDrinking();
            yield return Frames(14);
            Assert.That(Attack.Healing.TotalRestored, Is.EqualTo(13));
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(1));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.Healing.Capacity, Is.EqualTo(5));
            Assert.That(Attack.UsedConfigFallback, Is.False);
        }

        [UnityTest]
        public IEnumerator HealingBindingRepairsLegacyRAndFWithoutReusingOldRestart()
        {
            var draft = new BindingSettingsDraft(RuntimeBindings);
            string Entry(string label, string key) => "{\"id\":\"" + draft.Entries[BindingPreferencesTests.Index(draft, label)].Id
                + "\",\"path\":\"<Keyboard>/" + key + "\"}";
            var old = "{\"id\":\"0e2e3b0d-9b78-4d74-be04-d873f514804b\",\"path\":\"<Keyboard>/t\"}";
            PlayerPrefs.SetString(BindingPreferences.StorageKey, "{\"version\":1,\"bindings\":[" + old + ","
                + Entry("闪避", "r") + "," + Entry("奔跑", "f") + "]}");
            BindingPreferences.Reload();
            yield return Frames(3);
            draft = new BindingSettingsDraft(RuntimeBindings);
            Assert.That(draft.LoadError, Does.Contain("喝药").And.Contain("防御"));
            Assert.That(reader.GetBindingLabel("Gameplay/Heal"), Is.EqualTo("未绑定"));
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("R"));
            Assert.That(reader.GetBindingLabel("Gameplay/Sprint"), Is.EqualTo("F"));
            SetDraft(draft, "防御", "<Keyboard>/k");
            Assert.That(draft.TrySave(out _), Is.False);
            SetDraft(draft, "喝药", "<Keyboard>/j");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            Assert.That(PlayerPrefs.GetString(BindingPreferences.StorageKey), Does.Not.Contain("0e2e3b0d"));
            yield return ReloadForAttackConfig();
            yield return InjureAndRecover(15);
            SetKeys(Key.T); yield return Frames(3); SetKeys(); yield return Frames(2);
            Assert.That(Attack.Healing.Active, Is.False);
            yield return StartDrinking(Key.J);
            yield return Frames(56);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            Assert.That(HudPart<Text>("HealingTitle").text, Does.Contain("J"));
            UiEvidenceCapture.Save("Healing/Rebound.png");
        }
    }
}
