using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Core;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public sealed partial class MainMenuTests
    {
        [UnityTest]
        public IEnumerator StartFailureKeepsMenuUsableAndAllowsRetry()
        {
            foreach (var mode in new[] { "missing", "null", "throw" })
            {
                using (var scope = new SceneLoadScope(mode))
                {
                    yield return Click("StartPractice");
                    Assert.That(menu.IsLoading || SceneTransition.IsLoading, Is.False);
                    Assert.That(menu.GetComponentsInChildren<Text>(true).Single(t => t.name == "Status").text, Does.Contain("场景"));
                    Assert.That(menu.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy).All(b => b.interactable), Is.True);
                    yield return Click("OpenHelp"); Assert.That(menu.HelpVisible, Is.True);
                    yield return Click("BackToMain");
                }
            }
            UiEvidenceCapture.Save("SceneFlow/MainFailure.png"); yield return Frames(2);
            yield return Click("StartPractice");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
            yield return Frames(2); Assert.That(SceneTransition.IsLoading, Is.False);
        }

        [UnityTest]
        public IEnumerator LoadingBlocksRepeatRequestsAndFocusCannotReenableMenu()
        {
            using var scope = new SceneLoadScope("hold");
            yield return Click("StartPractice");
            Assert.That(menu.IsLoading && SceneTransition.IsLoading, Is.True);
            Assert.That(menu.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy).All(b => !b.interactable), Is.True);
            menu.GetComponentsInChildren<Button>(true).Single(b => b.name == "StartPractice").onClick.Invoke();
            Assert.That(SceneTransition.TryLoad(MenuPath, out _), Is.False);
            menu.SendMessage("OnApplicationFocus", false); menu.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            Assert.That(Object.FindFirstObjectByType<InputSystemUIInputModule>().enabled, Is.False);
            Assert.That(scope.Requests, Is.EqualTo(1));
            UiEvidenceCapture.Save("SceneFlow/MainLoading.png"); yield return Frames(2);
            scope.Pending.allowSceneActivation = true;
            for (var i = 0; i < 180 && !scope.Pending.isDone; i++) yield return null;
            Assert.That(scope.Pending.isDone, Is.True); Assert.That(SceneTransition.IsLoading, Is.False);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
        }
    }
}
