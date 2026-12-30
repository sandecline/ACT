using System;
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        // 只记录入口调用，测试不授予战意、不模拟尚未接入的派生动作。
        private sealed class ChordProbe : IAttackChordHandler
        {
            public bool IsWindowOpen { get; set; } = true;
            public int Count { get; private set; }
            public void OnAttackChord() => Count++;
        }

        private static MouseState BothAttacks() =>
            new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right);

        [UnityTest]
        public IEnumerator AttackChordUsesEventTimeForBothOrdersIncludingExactBoundary()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            Assert.That(Attack.ChordWindowMs, Is.EqualTo(70));
            var count = 0;
            foreach (var button in new[] { MouseButton.Left, MouseButton.Right })
            foreach (var gap in new[] { 0.0, 0.069, 0.070, 0.071 })
            {
                // 故意让同一输入更新包含多个事件，间隔不取决于批处理的实际帧率。
                var time = Math.Max(InputState.currentTime, mouse.lastUpdateTime) + 0.001;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button), time);
                InputSystem.QueueStateEvent(mouse, BothAttacks(), time + gap);
                yield return null;
                if (gap <= 0.070)
                {
                    count++;
                    Assert.That(Attack.IsAttacking || Attack.HasPendingChord, Is.False);
                    Assert.That(reader.LightAttackPressed || reader.HeavyAttackPressed || reader.HeavyAttackHeld, Is.False);
                }
                else
                {
                    Assert.That(Attack.CurrentKind, Is.EqualTo(button == MouseButton.Left ? AttackKind.Light : AttackKind.Heavy));
                }
                Assert.That(probe.Count, Is.EqualTo(count), $"{button} 首键，间隔 {gap}");
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState(), time + gap + 0.01);
                yield return null;
                if (gap <= 0.070)
                {
                    Assert.That(reader.LightAttackReleased || reader.HeavyAttackReleased, Is.False);
                    Assert.That(Attack.IsAttacking, Is.False);
                }
                Assert.That(probe.Count, Is.EqualTo(count));
                Attack.CancelAttack();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AttackChordDistinguishesTwoTapsAndClosedWindowDoesNotDelaySingles()
        {
            var probe = new ChordProbe { IsWindowOpen = false };
            Attack.ChordHandler = probe;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            Assert.That(Attack.HasPendingChord, Is.False);
            Attack.CancelAttack();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            probe.IsWindowOpen = true;
            var time = InputState.currentTime;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left), time);
            InputSystem.QueueStateEvent(mouse, new MouseState(), time + 0.01);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right), time + 0.02);
            yield return null;
            Assert.That(probe.Count, Is.Zero);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Light));
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Heavy));
            InputSystem.QueueStateEvent(mouse, new MouseState(), time + 0.03);
            yield return WaitForAttackEnd();
            Assert.That(Attack.IsCharging, Is.False);
        }

        [UnityTest]
        public IEnumerator AttackChordRemappedButtonsConsumeOnceAndCancelOldBuffer()
        {
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "轻击", "<Keyboard>/j");
            SetDraft(draft, "重击", "<Keyboard>/g");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            yield return Frames(2);
            SetKeys(Key.J);
            yield return Frames(2);
            SetKeys();
            yield return WaitForRecoveryTail(0.18f);
            SetKeys(Key.J);
            yield return null;
            SetKeys();
            yield return null;
            Assert.That(Attack.HasBufferedLight, Is.True);
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            var time = InputState.currentTime;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G), time);
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J, Key.G), time + 0.04);
            yield return null;
            Assert.That(Attack.HasBufferedLight || Attack.IsCharging || Attack.HasPendingChord, Is.False);
            Assert.That(probe.Count, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            yield return Frames(5);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(), Math.Max(time + 0.06, InputState.currentTime));
            yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(probe.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AttackChordReleaseAndFreshHeavyInOneUpdateStaySeparate()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            InputSystem.QueueStateEvent(mouse, BothAttacks());
            yield return null;
            Assert.That(probe.Count, Is.EqualTo(1));
            probe.IsWindowOpen = false;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            Assert.That(reader.HeavyAttackPressed && reader.HeavyAttackHeld, Is.True);
            Assert.That(reader.LightAttackReleased || reader.HeavyAttackReleased, Is.False);
            Assert.That(Attack.IsCharging, Is.True);
            yield return Frames(2);
            Assert.That(Attack.IsCharging, Is.True);
            yield return ReleaseHeavy();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(probe.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AttackChordBindingChangeDropsOldFirstButton()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "轻击", "<Keyboard>/j");
            SetDraft(draft, "重击", "<Keyboard>/g");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.HasPendingChord || Attack.IsAttacking, Is.False);
            SetKeys(Key.G);
            yield return null;
            Assert.That(Attack.HasPendingChord, Is.True);
            SetKeys();
            yield return Frames(2);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(probe.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator AttackChordPreservesHeldChargeAndEarlyReleaseWhenNoPartnerArrives()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            Assert.That(Attack.HasPendingChord && !Attack.IsAttacking, Is.True);
            var start = Time.timeAsDouble;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(Attack.ReleasedChargeProgress, Is.EqualTo((Time.timeAsDouble - start) / Attack.FullChargeDuration).Within(0.001));
            yield return WaitForAttackEnd();

            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            start = Time.timeAsDouble;
            for (var frame = 0; frame < 60 && Attack.HasPendingChord; frame++) yield return null;
            Assert.That(Attack.IsCharging, Is.True);
            Assert.That(Attack.ChargeElapsed, Is.EqualTo(Time.timeAsDouble - start).Within(0.001));
            yield return WaitForFullCharge();
            Assert.That(Time.timeAsDouble - start, Is.InRange(0.749, 0.77));
            yield return ReleaseHeavy();
            yield return WaitForAttackEnd();
            Assert.That(probe.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator AttackChordTimeoutUsesGameTimeAtThreeSteps()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return null;
                var start = Time.timeAsDouble;
                var ticks = Mathf.CeilToInt(0.07f * fps);
                for (var frame = 0; frame < ticks; frame++)
                {
                    Assert.That(Attack.HasPendingChord && !Attack.IsAttacking, Is.True, $"步长 1/{fps}，等待第 {frame} 帧");
                    yield return null;
                }
                Assert.That(Attack.IsCharging && !Attack.HasPendingChord, Is.True, $"步长 1/{fps}，首个到期帧应回到蓄力");
                Assert.That(Attack.ChargeElapsed, Is.EqualTo(Time.timeAsDouble - start).Within(0.0001));
                yield return ReleaseHeavy();
                Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
                Attack.CancelAttack();
            }
            Assert.That(probe.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator AttackChordDiscardsCandidateOnHitFocusPauseAndDodge()
        {
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            foreach (var reason in new[] { "hit", "focus", "pause", "dodge" })
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return null;
                Assert.That(Attack.HasPendingChord, Is.True, reason);
                switch (reason)
                {
                    case "hit":
                        Assert.That(PlayerReceiver.TryReceiveDamage(1), Is.True);
                        break;
                    case "focus":
                        reader.SendMessage("OnApplicationFocus", false);
                        break;
                    case "pause":
                        yield return TogglePause();
                        break;
                    case "dodge":
                        SetKeys(Key.LeftShift);
                        InputSystem.QueueStateEvent(mouse, BothAttacks());
                        yield return null;
                        Assert.That(Dodge.IsDodging, Is.True);
                        SetKeys();
                        break;
                }
                Assert.That(Attack.HasPendingChord || Attack.IsAttacking, Is.False, reason);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(2);
                if (reason == "focus") yield return ResumeAfterFocus();
                if (reason == "pause") yield return TogglePause();
                yield return Frames(36);
                Assert.That(probe.Count, Is.Zero);
                Assert.That(Attack.IsAttacking || Attack.HasPendingChord, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator AttackChordConfigurationReloadsAndRejectsInvalidMilliseconds()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.Write(@"{""chordWindowMs"":35}");
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ChordWindowMs, Is.EqualTo(35));
            var probe = new ChordProbe();
            Attack.ChordHandler = probe;
            var time = InputState.currentTime;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left), time);
            InputSystem.QueueStateEvent(mouse, BothAttacks(), time + 0.036);
            yield return null;
            Assert.That(probe.Count, Is.Zero, "改为 35 毫秒后，36 毫秒间隔应回退到首键。");
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Light));
            InputSystem.QueueStateEvent(mouse, new MouseState(), time + 0.037);
            yield return WaitForAttackEnd();
            var version = Attack.ConfigVersion;
            file.Write(@"{""chordWindowMs"":-1}");
            LogAssert.Expect(LogType.Warning, new Regex("上一次有效配置.*chordWindowMs"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            Assert.That(Attack.UsedConfigFallback, Is.True);
            file.Write(@"{""chordWindowMs"":null}");
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ChordWindowMs, Is.EqualTo(70));
        }
    }
}
