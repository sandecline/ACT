using System;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace UnityARPG.Tests
{
    // 原有输入回归也要求默认键位；每次用例结束恢复本机原值，不清理其他偏好。
    internal sealed class BindingPreferenceScope : IDisposable
    {
        private readonly bool existed = PlayerPrefs.HasKey(BindingPreferences.StorageKey);
        private readonly string stored = PlayerPrefs.GetString(BindingPreferences.StorageKey);

        public BindingPreferenceScope()
        {
            PlayerPrefs.DeleteKey(BindingPreferences.StorageKey);
            BindingPreferences.Reload();
        }

        public void Dispose()
        {
            if (existed) PlayerPrefs.SetString(BindingPreferences.StorageKey, stored);
            else PlayerPrefs.DeleteKey(BindingPreferences.StorageKey);
            PlayerPrefs.Save();
            BindingPreferences.Reload();
        }
    }

    public sealed class BindingPreferencesTests
    {
        private InputActionAsset template;
        private BindingPreferenceScope preferences;

        [SetUp]
        public void SetUp()
        {
            preferences = new BindingPreferenceScope();
#if UNITY_EDITOR
            template = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Input/PlayerControls.inputactions");
#else
            Assert.Ignore("改键数据回归在 Editor 中读取项目输入资产。");
#endif
        }

        [TearDown]
        public void TearDown() => preferences?.Dispose();

        internal static int Index(BindingSettingsDraft draft, string label) =>
            draft.Entries.Select((entry, index) => (entry, index)).Single(v => v.entry.Label == label).index;

        [Test]
        public void DraftEditAndDiscardLeaveInputAndDiskUnchanged()
        {
            var draft = new BindingSettingsDraft(template);
            Assert.That(draft.Entries.Count, Is.EqualTo(13));
            Assert.That(draft.TrySetBinding(Index(draft, "闪避"), "<Keyboard>/j", out var error), Is.True, error);
            Assert.That(template.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/leftShift"));
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
            Assert.That(new BindingSettingsDraft(template).Entries[Index(draft, "闪避")].Path, Is.EqualTo("<Keyboard>/leftShift"));
        }

        [TestCase("<Keyboard>/w")]
        [TestCase("<Keyboard>/f")]
        [TestCase("<keyboard>/LEFTCONTROL")]
        [TestCase("<Keyboard>/escape")]
        [TestCase("<Keyboard>/anyKey")]
        [TestCase("<Keyboard>/madeUpKey")]
        [TestCase("<Keyboard>/*")]
        [TestCase("<Mouse>/scroll/y")]
        [TestCase("<Mouse>/delta")]
        [TestCase("<Gamepad>/buttonSouth")]
        [TestCase("")]
        public void InvalidOrConflictingPathsKeepDraft(string candidate)
        {
            var draft = new BindingSettingsDraft(template);
            var index = Index(draft, "闪避");
            Assert.That(draft.TrySetBinding(index, candidate, out var error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(draft.Entries[index].Path, Is.EqualTo("<Keyboard>/leftShift"));
        }

        [Test]
        public void DefenseMigrationPreservesOldFBindingUntilRepaired()
        {
            var defaults = new BindingSettingsDraft(template);
            var dodge = Index(defaults, "闪避");
            var defense = Index(defaults, "防御");
            var json = "{\"version\":1,\"bindings\":[{\"id\":\"" + defaults.Entries[dodge].Id
                + "\",\"path\":\"<Keyboard>/f\"}]}";
            PlayerPrefs.SetString(BindingPreferences.StorageKey, json);
            var copy = Object.Instantiate(template);
            try
            {
                Assert.That(BindingPreferences.ApplySaved(copy), Does.Contain("防御"));
                Assert.That(copy.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/f"));
                Assert.That(InputBindingLabels.Describe(copy.FindAction("Gameplay/Defense")), Is.EqualTo("未绑定"));
                Assert.That(PlayerPrefs.GetString(BindingPreferences.StorageKey), Is.EqualTo(json));
                var migrated = new BindingSettingsDraft(template);
                Assert.That(migrated.TrySetBinding(defense, "<Keyboard>/k", out var error), Is.True, error);
                Assert.That(migrated.TrySave(out error), Is.True, error);
                Assert.That(BindingPreferences.ApplySaved(copy), Is.Null);
                Assert.That(copy.FindAction("Gameplay/Defense").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/k"));
                Assert.That(copy.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/f"));
            }
            finally { Object.Destroy(copy); }
        }

        [Test]
        public void CanonicalPathsAndDirectionConflictsUseTheActualControls()
        {
            var draft = new BindingSettingsDraft(template);
            Assert.That(draft.TrySetBinding(Index(draft, "奔跑"), "<Keyboard>/AltGr", out var error), Is.True, error);
            Assert.That(draft.Entries[Index(draft, "奔跑")].Path, Is.EqualTo("<Keyboard>/rightAlt"));
            Assert.That(draft.TrySetBinding(Index(draft, "闪避"), "<keyboard>/RIGHTALT", out error), Is.False);
            Assert.That(draft.TrySetBinding(Index(draft, "向前"), "<Keyboard>/i", out error), Is.True, error);
            Assert.That(draft.TrySetBinding(Index(draft, "向后"), "<Keyboard>/i", out error), Is.False);
            Assert.That(draft.TrySetBinding(Index(draft, "向前"), "<Mouse>/backButton", out error), Is.False);
            Assert.That(draft.TrySetBinding(Index(draft, "喝药"), "<Mouse>/leftButton", out error), Is.False);
            Assert.That(draft.TrySetBinding(Index(draft, "闪避"), "<mouse>/BACKBUTTON", out error), Is.True, error);
            Assert.That(draft.Entries[Index(draft, "闪避")].Path, Is.EqualTo("<Mouse>/backButton"));
        }

        [Test]
        public void SaveReloadAndDefaultsOnlyChangeBindingPreference()
        {
            var otherExisted = PlayerPrefs.HasKey(GamePreferences.StorageKey);
            var other = PlayerPrefs.GetString(GamePreferences.StorageKey);
            var draft = new BindingSettingsDraft(template);
            var index = Index(draft, "闪避");
            Assert.That(draft.TrySetBinding(index, "<Keyboard>/j", out var error), Is.True, error);
            Assert.That(draft.TrySave(out error), Is.True, error);
            var saved = PlayerPrefs.GetString(BindingPreferences.StorageKey);
            Assert.That(saved, Does.Contain(draft.Entries[index].Id));
            BindingPreferences.Reload();
            var loaded = new BindingSettingsDraft(template);
            Assert.That(loaded.LoadError, Is.Null);
            Assert.That(loaded.Entries[index].Path, Is.EqualTo("<Keyboard>/j"));
            loaded.RestoreDefaults();
            Assert.That(PlayerPrefs.GetString(BindingPreferences.StorageKey), Is.EqualTo(saved));
            Assert.That(loaded.TrySave(out error), Is.True, error);
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
            Assert.That(new BindingSettingsDraft(template).Entries[index].Path, Is.EqualTo("<Keyboard>/leftShift"));
            Assert.That(PlayerPrefs.HasKey(GamePreferences.StorageKey), Is.EqualTo(otherExisted));
            Assert.That(PlayerPrefs.GetString(GamePreferences.StorageKey), Is.EqualTo(other));
        }

        [TestCase("syntax")]
        [TestCase("version")]
        [TestCase("unknown")]
        [TestCase("duplicate")]
        [TestCase("conflict")]
        [TestCase("reserved")]
        [TestCase("empty")]
        [TestCase("oversize")]
        public void CorruptSaveFallsBackCompletelyWithoutOverwritingDisk(string problem)
        {
            var defaults = new BindingSettingsDraft(template);
            var dodge = defaults.Entries[Index(defaults, "闪避")].Id;
            var sprint = defaults.Entries[Index(defaults, "奔跑")].Id;
            var first = "{\"id\":\"" + dodge + "\",\"path\":\"<Keyboard>/f\"}";
            var secondId = problem == "unknown" ? Guid.NewGuid().ToString() : problem == "duplicate" ? dodge : sprint;
            var secondPath = problem == "conflict" ? "<Keyboard>/f" : problem == "reserved" ? "<Keyboard>/escape" : "<Keyboard>/g";
            var json = "{\"version\":" + (problem == "version" ? 99 : 1) + ",\"bindings\":[" + first +
                ",{\"id\":\"" + secondId + "\",\"path\":\"" + secondPath + "\"}]}";
            if (problem == "syntax") json = "invalid json";
            if (problem == "empty") json = "{}";
            if (problem == "oversize") json = new string(' ', 16385);
            PlayerPrefs.SetString(BindingPreferences.StorageKey, json);
            var loaded = new BindingSettingsDraft(template);
            Assert.That(loaded.LoadError, Is.Not.Empty);
            Assert.That(loaded.Entries.Select(e => e.Path), Is.EqualTo(defaults.Entries.Select(e => e.Path)));
            Assert.That(PlayerPrefs.GetString(BindingPreferences.StorageKey), Is.EqualTo(json));
        }

        [Test]
        public void ApplyingSavePreservesActionEnablementAndFixedControls()
        {
            var draft = new BindingSettingsDraft(template);
            Assert.That(draft.TrySetBinding(Index(draft, "闪避"), "<Keyboard>/j", out var error), Is.True, error);
            Assert.That(draft.TrySave(out error), Is.True, error);
            var copy = Object.Instantiate(template);
            try
            {
                copy.FindAction("Gameplay/Move").Enable(); copy.FindAction("Control/Capture").Enable();
                Assert.That(BindingPreferences.ApplySaved(copy), Is.Null);
                Assert.That(copy.Where(a => a.enabled).Select(a => a.name), Is.EquivalentTo(new[] { "Move", "Capture" }));
                Assert.That(copy.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/j"));
                Assert.That(copy.FindAction("Gameplay/Menu").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/escape"));
                Assert.That(copy.FindAction("Gameplay/Look").bindings[0].effectivePath, Is.EqualTo("<Mouse>/delta"));
                Assert.That(copy.FindAction("Control/Capture").bindings[0].effectivePath, Is.EqualTo("<Mouse>/leftButton"));
                Assert.That(template.FindAction("Gameplay/Dodge").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/leftShift"));
            }
            finally { copy.Disable(); Object.Destroy(copy); }
        }

        [Test]
        public void StaleDraftCannotOverwriteNewerSave()
        {
            var first = new BindingSettingsDraft(template);
            var stale = new BindingSettingsDraft(template);
            Assert.That(first.TrySetBinding(Index(first, "闪避"), "<Keyboard>/j", out var error), Is.True, error);
            Assert.That(first.TrySave(out error), Is.True, error);
            Assert.That(stale.TrySave(out error), Is.False);
            Assert.That(error, Does.Contain("重新打开"));
            Assert.That(new BindingSettingsDraft(template).Entries[Index(first, "闪避")].Path, Is.EqualTo("<Keyboard>/j"));
        }
    }
}
