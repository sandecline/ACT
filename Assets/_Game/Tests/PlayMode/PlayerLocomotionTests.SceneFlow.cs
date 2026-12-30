using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Core;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator FailedPausedRestartAndReturnKeepClockAndInputRecoverable()
        {
            Time.timeScale = 0.5f;
            yield return TogglePause();
            var originalPlayer = player;
            foreach (var mode in new[] { "missing", "null", "throw" })
                using (var scope = new SceneLoadScope(mode))
                {
                    yield return UiClick(Pause.transform, "RestartPractice");
                    Assert.That(Pause.IsPaused, Is.True); Assert.That(Time.timeScale, Is.Zero);
                    Assert.That(reader.enabled, Is.True); Assert.That(reader.IsGameplayActive, Is.False);
                    Assert.That(Object.FindFirstObjectByType<CombatSandboxReset>().IsReloading || Pause.IsTransitioning, Is.False);
                    yield return UiClick(Pause.transform, "ReturnMainMenu");
                    Assert.That(Pause.IsPaused, Is.True); Assert.That(Time.timeScale, Is.Zero);
                    Assert.That(originalPlayer != null && player == originalPlayer, Is.True);
                }
            UiEvidenceCapture.Save("SceneFlow/PauseFailure.png"); yield return Frames(2);
            yield return UiClick(Pause.transform, "ResumePractice");
            Assert.That(Time.timeScale, Is.EqualTo(0.5f)); Assert.That(reader.IsGameplayActive, Is.True);
        }

        [UnityTest]
        public IEnumerator FailedRestartRequestOpensRecoverablePauseAndSuccessfulRetryReloads()
        {
            var originalPlayer = player;
            using (var scope = new SceneLoadScope("null"))
            {
                Object.FindFirstObjectByType<CombatSandboxReset>().RestartEncounter(); yield return Frames(5);
                Assert.That(Pause.IsPaused, Is.True); Assert.That(Time.timeScale, Is.Zero);
                Assert.That(reader.enabled, Is.True);
                Assert.That(Object.FindFirstObjectByType<CombatSandboxReset>().IsReloading, Is.False);
            }
            yield return UiClick(Pause.transform, "RestartPractice");
            yield return AwaitDeathMenuReload(originalPlayer);
            Assert.That(SceneTransition.IsLoading, Is.False);
        }

        [UnityTest]
        public IEnumerator FailedDeathRestartKeepsDeathPageAndCanReturnToMain()
        {
            yield return KillForDeathMenu();
            using (var scope = new SceneLoadScope("throw"))
            {
                yield return UiClick(Pause.transform, "DeathRestart");
                Assert.That(Pause.IsDeathVisible, Is.True); Assert.That(Pause.IsTransitioning, Is.False);
                Assert.That(reader.enabled, Is.True); Assert.That(reader.IsGameplayActive, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1));
                Assert.That(Pause.GetComponentsInChildren<Text>(true).Single(t => t.name == "DeathStatus").text, Does.Contain("失败"));
                UiEvidenceCapture.Save("SceneFlow/DeathFailure.png"); yield return Frames(2);
            }
            yield return UiClick(Pause.transform, "DeathReturnMain");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            Assert.That(SceneTransition.IsLoading, Is.False);
        }

        [UnityTest]
        public IEnumerator MenuRestartLoadingShowsStatusAndCoalescesRepeatedRestart()
        {
            using var scope = new SceneLoadScope("hold");
            var originalPlayer = player;
            Object.FindFirstObjectByType<CombatSandboxReset>().RestartEncounter(); yield return Frames(5);
            Assert.That(Pause.IsTransitioning && SceneTransition.IsLoading, Is.True);
            Assert.That(reader.enabled, Is.False); Assert.That(Time.timeScale, Is.EqualTo(1));
            var reset = Object.FindFirstObjectByType<CombatSandboxReset>();
            Assert.That(reset.IsReloading, Is.True); reset.RestartEncounter(); reset.RestartEncounter();
            Assert.That(scope.Requests, Is.EqualTo(1));
            var visible = Pause.GetComponentsInChildren<Button>().ToArray();
            Assert.That(visible.Length, Is.GreaterThan(0)); Assert.That(visible.All(b => !b.interactable), Is.True);
            Assert.That(Pause.GetComponentsInChildren<Text>().Any(t => t.text.Contains("正在重新开始")), Is.True);
            UiEvidenceCapture.Save("SceneFlow/RestartLoading.png"); yield return Frames(2);
            scope.Pending.allowSceneActivation = true;
            yield return AwaitDeathMenuReload(originalPlayer);
            Assert.That(SceneTransition.IsLoading, Is.False);
        }
    }
}
