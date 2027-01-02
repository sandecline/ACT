using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Cameras;
using UnityARPG.Combat;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private CombatHudController Hud => Object.FindFirstObjectByType<CombatHudController>();
        private T HudPart<T>(string name) where T : Component => Hud.GetComponentsInChildren<Transform>(true)
            .Single(t => t.name == name).GetComponent<T>();
        private bool HudPanelVisible(string name) => HudPart<Transform>(name).gameObject.activeSelf;
        private float HudFill(string name) => HudPart<RectTransform>(name).anchorMax.x;

        [UnityTest]
        public IEnumerator HudHealthTracksDamageResetAndPlayerDeath()
        {
            yield return Frames(2);
            Assert.That(HudPart<Text>("PlayerValue").text, Is.EqualTo("100 / 100"));
            Assert.That(HudPanelVisible("TargetHealth"), Is.False);
            var receiver = player.GetComponent<DamageReceiver>();
            receiver.TryReceiveDamage(23); yield return Frames(2);
            Assert.That(HudPart<Text>("PlayerValue").text, Is.EqualTo("77 / 100"));
            Assert.That(HudFill("PlayerFill"), Is.EqualTo(0.77f).Within(0.001f));
            Assert.That(HudFill("PlayerFillLoss"), Is.GreaterThan(0.77f), "受击时应短暂显示损失量");
            UiEvidenceCapture.Save("CombatHUD-UI4-Editor-2026-11-17/HealthLoss.png");
            yield return Frames(30);
            Assert.That(HudFill("PlayerFillLoss"), Is.EqualTo(0.77f).Within(0.001f));
            receiver.Health.ResetForEncounter(); yield return Frames(2);
            Assert.That(HudFill("PlayerFill"), Is.EqualTo(1));
            Assert.That(HudFill("PlayerFillLoss"), Is.EqualTo(1), "生命恢复后应立即清除残影");
            receiver.TryReceiveDamage(999); yield return Frames(2);
            Assert.That(HudPart<Text>("PlayerValue").text, Is.EqualTo("0 / 100"));
            Assert.That(HudFill("PlayerFill"), Is.Zero);
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.Zero, "UI5 死亡页覆盖 HUD，生命数据仍更新为 0。");
            Assert.That(HudPanelVisible("ChargePanel") || HudPanelVisible("ContinuationPanel"), Is.False);
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("Esc").And.Contain("R"));
        }

        [UnityTest]
        public IEnumerator HudLockSwitchChangesHealthNameAndMarker()
        {
            yield return PressLock(); yield return Frames(3);
            var center = Lock.CurrentTarget;
            Assert.That(HudPanelVisible("TargetHealth"), Is.True);
            Assert.That(HudPart<Text>("TargetName").text, Is.EqualTo("中央对手"));
            center.GetComponent<DamageReceiver>().TryReceiveDamage(13); yield return Frames(2);
            Assert.That(HudPart<Text>("TargetValue").text, Is.EqualTo("87 / 100"));
            Assert.That(HudFill("TargetFill"), Is.EqualTo(0.87f).Within(0.001f));
            center.GetComponent<ActorHealth>().ResetForEncounter(); yield return Frames(2);
            Assert.That(HudFill("TargetFill"), Is.EqualTo(1));
            yield return Look(new Vector2(100, 0)); yield return Frames(3);
            Assert.That(Lock.CurrentTarget, Is.Not.EqualTo(center));
            Assert.That(HudPart<Text>("TargetName").text, Is.EqualTo(Lock.CurrentTarget.DisplayName));
            Assert.That(HudPart<Text>("TargetValue").text, Is.EqualTo("100 / 100"));
            Assert.That(HudFill("TargetFillLoss"), Is.EqualTo(HudFill("TargetFill")), "切换锁定时不应沿用上一个目标的残影");
            var point = Camera.main.WorldToViewportPoint(Lock.CurrentTarget.AimPosition);
            var marker = HudPart<RectTransform>("LockMarker");
            Assert.That(HudPanelVisible("LockMarker"), Is.True);
            Assert.That(Vector2.Distance(marker.anchorMin, new Vector2(point.x, point.y)), Is.LessThan(0.002f));
            UiEvidenceCapture.Save("CombatHUD-UI4-Editor-2026-11-17/HealthAndLock.png"); yield return Frames(2);
            yield return PressLock(); yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth") || HudPanelVisible("LockMarker"), Is.False);
        }

        [UnityTest]
        public IEnumerator HudClearsDeadDisabledDestroyedAndDistantTargets()
        {
            Target("TargetLeft").enabled = false; Target("TargetRight").enabled = false;
            var center = Target("TargetCenter");
            yield return PressLock(); center.GetComponent<DamageReceiver>().TryReceiveDamage(100); yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth") || HudPanelVisible("LockMarker"), Is.False);
            center.GetComponent<ActorHealth>().ResetForEncounter(); yield return PressLock(); yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth"), Is.True);
            center.enabled = false; yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth"), Is.False);
            center.enabled = true; yield return PressLock(); yield return Frames(2);
            center.transform.position += Vector3.forward * 30; yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth"), Is.False);
            center.transform.position = new Vector3(0, 0, 5); Physics.SyncTransforms();
            yield return PressLock(); yield return Frames(2);
            Assert.That(HudPanelVisible("TargetHealth"), Is.True);
            Object.Destroy(center.gameObject); yield return Frames(3);
            Assert.That(HudPanelVisible("TargetHealth") || HudPanelVisible("LockMarker"), Is.False);
        }

        [UnityTest]
        public IEnumerator HudHidesOffscreenMarkerWhileKeepingValidLock()
        {
            yield return PressLock(); yield return Frames(3);
            Object.FindFirstObjectByType<PlayerCameraController>().enabled = false;
            Lock.CurrentTarget.transform.position = Camera.main.transform.position - Camera.main.transform.forward * 2;
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.True);
            Assert.That(HudPanelVisible("TargetHealth"), Is.True);
            Assert.That(HudPanelVisible("LockMarker"), Is.False);
        }

        [UnityTest]
        public IEnumerator HudChargeTracksHoldReleaseAndAutomaticFullAttack()
        {
            yield return HoldHeavy(); yield return Frames(12);
            Assert.That(HudPanelVisible("ChargePanel"), Is.True);
            Assert.That(HudFill("ChargeFill"), Is.EqualTo(Attack.ChargeProgress).Within(0.03f));
            UiEvidenceCapture.Save("CombatHUD-UI4-Editor-2026-11-17/Charge.png"); yield return Frames(2);
            yield return ReleaseHeavy(); yield return Frames(2);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(HudPanelVisible("ChargePanel"), Is.False);
            yield return WaitForAttackEnd();
            yield return HoldHeavy(); yield return WaitForFullCharge(); yield return Frames(2);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.ChargedHeavy));
            Assert.That(HudPanelVisible("ChargePanel"), Is.False);
            yield return ReleaseHeavy();
        }

        [UnityTest]
        public IEnumerator HudContinuationReadsFixedDeadlineWithoutExtendingIt()
        {
            SetContinuationFloat(Dodge, "cooldown", 0);
            Teleport(new Vector3(-4, 0, -4)); yield return Frames(2);
            yield return ClickLight(); yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge(Key.D); yield return Frames(2);
            var deadline = Attack.Combo.ExpiresAt;
            var fill = HudFill("ContinuationFill");
            Assert.That(HudPanelVisible("ContinuationPanel"), Is.True);
            Assert.That(HudPart<Text>("ContinuationValue").text, Does.StartWith("轻击 2"));
            UiEvidenceCapture.Save("CombatHUD-UI4-Editor-2026-11-17/Continuation.png"); yield return Frames(2);
            Hud.enabled = false; yield return Frames(2); Hud.enabled = true;
            yield return WaitForDodgeEnd(); yield return PressContinuationDodge(Key.A); yield return Frames(2);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Assert.That(HudFill("ContinuationFill"), Is.LessThan(fill));
            yield return WaitForDodgeEnd(); yield return WaitForContinuationExpiry(); yield return Frames(2);
            Assert.That(HudPanelVisible("ContinuationPanel"), Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator HudPauseSettingsAndFocusRespectCombatState()
        {
            Teleport(new Vector3(-4, 0, -4)); yield return Frames(2);
            yield return ClickLight(); yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge(Key.D);
            var deadline = Attack.Combo.ExpiresAt;
            yield return TogglePause();
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.Zero);
            var remaining = Attack.Combo.Remaining;
            yield return UiClick(Pause.transform, "OpenSettings");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Assert.That(Attack.Combo.Remaining, Is.EqualTo(remaining));
            yield return UiClick(Pause.transform, "BackFromSettings");
            yield return UiClick(Pause.transform, "ResumePractice"); yield return Frames(2);
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1));
            Assert.That(HudPanelVisible("ContinuationPanel"), Is.True);
            reader.SendMessage("OnApplicationFocus", false); yield return Frames(2);
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Assert.That(Hud.GetComponent<GraphicRaycaster>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator HudReloadRestoresHealthAndLeavesOneHud()
        {
            var oldHud = Hud;
            player.GetComponent<DamageReceiver>().TryReceiveDamage(30); yield return Frames(2);
            yield return ReloadEncounterForTest();
            for (var i = 0; i < 180 && oldHud != null; i++) yield return null;
            Assert.That(oldHud == null, Is.True); yield return Frames(3);
            Assert.That(Object.FindObjectsByType<CombatHudController>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(HudPart<Text>("PlayerValue").text, Is.EqualTo("100 / 100"));
            Assert.That(HudPanelVisible("TargetHealth") || HudPanelVisible("ChargePanel") || HudPanelVisible("ContinuationPanel"), Is.False);
        }
    }
}
