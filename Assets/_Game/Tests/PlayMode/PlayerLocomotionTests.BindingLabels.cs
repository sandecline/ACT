using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private InputActionAsset RuntimeBindings => (InputActionAsset)typeof(PlayerInputReader)
            .GetField("runtimeActions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(reader);

        [UnityTest]
        public IEnumerator RuntimeBindingLabelsFollowActualInputWithoutChangingSharedAsset()
        {
            var source = (InputActionAsset)typeof(PlayerInputReader)
                .GetField("actions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(reader);
            var oldPath = source.FindAction("Gameplay/Dodge").bindings[0].effectivePath;
            RuntimeBindings.FindAction("Gameplay/Dodge").ApplyBindingOverride("<Keyboard>/j");
            yield return Frames(2);
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("J 闪避").And.Not.Contain("Shift 闪避"));
            Assert.That(source.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo(oldPath));
            SetKeys(Key.LeftShift); yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys(); yield return Frames(2);
            SetKeys(Key.J); yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys(); yield return WaitForDodgeEnd();
            RuntimeBindings.FindAction("Gameplay/Dodge").RemoveAllBindingOverrides();
            yield return Frames(2);
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("左 Shift 闪避"));
        }

        [UnityTest]
        public IEnumerator DeathPageIgnoresRuntimeHealingKeyAfterReenable()
        {
            reader.enabled = false;
            RuntimeBindings.FindAction("Gameplay/Heal").ApplyBindingOverride("<Keyboard>/t");
            reader.enabled = true;
            reader.SendMessage("OnApplicationFocus", true); yield return Capture();
            player.GetComponent<DamageReceiver>().TryReceiveDamage(100); yield return Frames(3);
            Assert.That(Pause.IsDeathVisible, Is.True);
            var hint = Pause.GetComponentsInChildren<Text>(true).Single(t => t.name == "DeathHint");
            Assert.That(hint.text, Is.EqualTo("选择菜单项后确认"));
            var old = player;
            SetKeys(Key.R); yield return Frames(3); SetKeys(); yield return Frames(2);
            Assert.That(old != null && player == old, Is.True, "死亡时 R 不重开。");
            SetKeys(Key.T); yield return Frames(2); SetKeys();
            yield return Frames(3);
            Assert.That(old != null && Pause.IsDeathVisible, Is.True);
            yield return UiClick(Pause.transform, "DeathRestart");
            yield return AwaitDeathMenuReload(old);
            Assert.That(reader.GetBindingLabel("Gameplay/Heal"), Is.EqualTo("R"), "未保存的运行时覆盖不污染新场景。");
        }
    }

    public sealed class InputBindingLabelsTests
    {
        [Test]
        public void BindingLabelsIncludeAlternativesAndRespectRemovedBindings()
        {
            using var action = new InputAction("Example", InputActionType.Button);
            action.AddBinding("<Mouse>/leftButton"); action.AddBinding("<Mouse>/rightButton");
            Assert.That(InputBindingLabels.Describe(action, true), Is.EqualTo("左键 / 右键"));
            action.ApplyBindingOverride(0, "<Keyboard>/j");
            Assert.That(InputBindingLabels.Describe(action, true), Is.EqualTo("J / 右键"));
            action.ApplyBindingOverride(0, string.Empty); action.ApplyBindingOverride(1, string.Empty);
            Assert.That(InputBindingLabels.Describe(action), Is.EqualTo("未绑定"));
            Assert.That(InputBindingLabels.Describe(null), Is.EqualTo("未绑定"));
        }

        [Test]
        public void MovementCompositeLabelUsesOverriddenDirectionKeys()
        {
            using var action = new InputAction("Move", InputActionType.Value);
            action.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            action.ApplyBindingOverride(1, "<Keyboard>/i");
            var label = InputBindingLabels.Describe(action);
            Assert.That(label, Does.Contain("I").And.Contain("A").And.Contain("S").And.Contain("D"));
            Assert.That(label, Does.Not.Contain("W").And.Not.Contain("2DVector"));
            for (var i = 1; i < action.bindings.Count; i++) action.ApplyBindingOverride(i, string.Empty);
            Assert.That(InputBindingLabels.Describe(action), Is.EqualTo("未绑定"));
        }
    }
}
