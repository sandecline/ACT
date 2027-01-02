using System.Collections;
using System.Text.RegularExpressions;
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
        private IEnumerator PrepareIai(AttackConfigFile file, int points, string enemy = "{}", string iai = "{}")
        {
            file.WriteGroup("{}", "{}", enemy, spirit: "{\"light1\":" + points + ",\"iai\":" + iai + "}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressTechnique();
            yield return WaitForSheathed();
            EnemyAttack.GetComponent<ActorHealth>().ResetForEncounter();
        }

        private IEnumerator TapIai()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            yield return ReleaseIai();
        }

        private IEnumerator ChargeIai(int level)
        {
            var spirit = Attack.Spirit.Current;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            for (var i = 0; i < 200 && Attack.Iai.ChargeLevel < level; i++) yield return null;
            Assert.That(Attack.Iai.Charging && Attack.Stance.Ready, Is.True);
            Assert.That(Attack.Iai.ChargeLevel, Is.EqualTo(level));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(spirit));
        }

        private IEnumerator ReleaseIai()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Iai));
            Assert.That(Attack.Iai.Active && !Attack.Stance.Active && !Attack.IsCharging, Is.True);
        }

        [UnityTest]
        public IEnumerator IaiThreeTiersCounterRealAttackAtDifferentFrameRatesAndOnlyHitOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            var states = new[] { "IaiFlash", "IaiCross", "IaiTrace" };
            var damage = new[] { 40f, 85f, 150f };
            var posture = new[] { 30f, 65f, 100f };
            for (var i = 0; i < 3; i++)
            {
                Time.captureDeltaTime = 1f / (30 << i);
                var points = (i + 1) * 100;
                yield return PrepareIai(file, points);
                var target = EnemyAttack.GetComponent<DamageReceiver>();
#if UNITY_EDITOR
                // 只提高测试场景内敌人的生命上限，以便观察三级完整伤害和架势扣除。
                var health = new UnityEditor.SerializedObject(target.Health);
                health.FindProperty("maximum").floatValue = 300;
                health.ApplyModifiedPropertiesWithoutUndo();
                health.Dispose();
                target.Health.ResetForEncounter();
#endif
                yield return ChargeIai(i + 1);
                yield return Frames(2);
                UiEvidenceCapture.Save($"Iai/Charge{i + 1}.png");
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                for (var j = 0; j < 180 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.095f; j++)
                    yield return null;
                yield return ReleaseIai();
                Assert.That(Attack.Spirit.Current, Is.Zero);
                Assert.That(Attack.Spirit.Spent, Is.EqualTo(points));
                Assert.That(Attack.Iai.Level, Is.EqualTo(i + 1));
                yield return WaitForCancelElapsed(Attack.Timing.Windup + Attack.Timing.Active * 0.7f);
                Assert.That(Attack.Iai.Succeeded && Attack.Iai.Protected, Is.True);
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(target.TotalDamage, Is.EqualTo(damage[i]));
                Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(EnemyAttack.Posture.Maximum - posture[i]));
                var visual = player.Find("Visual");
                Assert.That(visual.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName(states[i]), Is.True);
                Assert.That(HudPart<Text>("SpiritTitle").text, Does.Contain("识破"));
                var trails = visual.Find("WeaponPivot").GetComponentsInChildren<LineRenderer>();
                Assert.That(System.Array.FindAll(trails, t => t.enabled && t.positionCount >= 2
                    && t.bounds.size.magnitude > 0.5f).Length, Is.EqualTo(i + 1));
                UiEvidenceCapture.Save($"Combat/IaiLevel{i + 1}.png");
                if (i == 2)
                {
                    yield return WaitForCancelElapsed(Attack.Timing.ActiveEnd + Attack.Timing.Recovery * 0.67f);
                    if (Fighter.RigVisible) Assert.That(Fighter.Rig.Docked, Is.True);
                    Assert.That(Attack.Stance.Active, Is.False);
                    UiEvidenceCapture.Save("Iai/Reset.png");
                }
                yield return WaitForAttackEnd();
                yield return null;
                Assert.That(target.HitCount, Is.EqualTo(1));
                Assert.That(Attack.Iai.Active || Attack.Iai.Protected, Is.False);
                Assert.That(System.Array.Exists(trails, t => t.enabled), Is.False);
                Assert.That(Attack.Spirit.Current, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator IaiLongFrameTurnsAndStepsTowardsRealContactBeforeApplyingSlash()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 250);
            var start = player.position;
            EnemyAttack.transform.position = start + Vector3.right * 1.7f;
            Physics.SyncTransforms();
            yield return ChargeIai(2);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.09f; i++)
                yield return null;
            yield return ReleaseIai();
            Time.captureDeltaTime = 0.25f;
            yield return null;
            Assert.That(Attack.Iai.Succeeded, Is.True);
            Assert.That(Attack.Elapsed, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(player.position.x - start.x, Is.EqualTo(0.3f).Within(0.003f));
            Assert.That(player.position.z, Is.EqualTo(start.z).Within(0.003f));
            yield return null;
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(85f));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiHeavyDuringPreparationRequiresNewPressAndMissKeepsRemainder()
        {
            using var file = new AttackConfigFile();
            yield return SetUpSheathe(file, spiritConfig: @"{""light1"":250}");
            yield return PressTechnique();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return WaitForSheathed();
            yield return Frames(3);
            Assert.That(Attack.IsAttacking || Attack.IsCharging, Is.False);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(250));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            var target = EnemyAttack.GetComponent<DamageReceiver>();
            target.Health.ResetForEncounter();
            var posture = EnemyAttack.Posture.Current;
            yield return ChargeIai(2);
            yield return ReleaseIai();
            Assert.That(Attack.Iai.Level, Is.EqualTo(2));
            Assert.That(Attack.Iai.Spent, Is.EqualTo(200));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Iai.Succeeded || PlayerReceiver.IsInvulnerable, Is.False);
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(target.TotalDamage, Is.EqualTo(34f).Within(0.001));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(posture - 26f).Within(0.001));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(50));
        }

        [UnityTest]
        public IEnumerator IaiUncounterableEnemyInterruptsInsideWindowWithoutRefund()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100, @"{""canIaiCounter"":false}");
            yield return ChargeIai(1);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.09f; i++)
                yield return null;
            yield return ReleaseIai();
            yield return Frames(7);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(EnemyAttack.Damage));
            Assert.That(Attack.Iai.Succeeded || Attack.IsAttacking, Is.False);
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiWindowExcludesExactEndAndRejectsLongerThanWindupOnReload()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            Time.captureDeltaTime = 1f / 64;
            yield return PrepareIai(file, 100, iai: @"{""counterWindow"":0.125}");
            yield return TapIai();
            yield return WaitForCancelElapsed(0.125f);
            Assert.That(Attack.Elapsed, Is.EqualTo(0.125f));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
            Assert.That(Attack.IsAttacking, Is.False);
            file.WriteGroup("{}", "{}", "{}", spirit: @"{""light1"":200,""iai"":{""counterWindow"":0.3}}");
            LogAssert.Expect(LogType.Warning, new Regex("配置读取失败.*上一次有效配置.*counterWindow"));
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator IaiProtectionStopsFollowUpButExpiresDuringRecovery()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100);
            yield return ChargeIai(1);
            yield return ReleaseIai();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.IsInvulnerable, Is.True);
            yield return WaitForCancelElapsed(0.3f);
            Assert.That(StrikeFrom(180), Is.True);
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            yield return WaitForCancelElapsed(0.38f);
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.Spirit.Current, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IaiCounterDashObeysWallAndCannotHitThroughIt()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 300);
            var start = player.position;
            var wall = new GameObject("IaiObstacle") { layer = LayerMask.NameToLayer("CameraObstacle") };
            try
            {
                wall.transform.position = start + Vector3.forward * 0.65f + Vector3.up;
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 2, 0.1f);
                Physics.SyncTransforms();
                yield return ChargeIai(3);
                yield return ReleaseIai();
                Assert.That(PlayerReceiver.TryReceiveMeleeDamage(10, start + Vector3.forward * 4), Is.True);
                Assert.That(Attack.Iai.StepDistance, Is.EqualTo(2.1f));
                yield return WaitForAttackEnd();
                Assert.That(HorizontalDistance(start, player.position), Is.InRange(0.01f, 0.55f));
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.Zero);
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator IaiZeroSpiritAndHeldCounterAwardOnlyOnceWithoutAutomaticResheathe()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            foreach (var points in new[] { 0, 250 })
            {
                yield return PrepareIai(file, points);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return null;
                Assert.That(StrikeFrom(0), Is.True);
                Assert.That(Attack.Iai.Succeeded && !Attack.Stance.Active, Is.True);
                Assert.That(Attack.Iai.Level, Is.Zero);
                Assert.That(StrikeFrom(0), Is.True);
                yield return Frames(16);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return WaitForAttackEnd();
                Assert.That(Attack.Spirit.Current, Is.EqualTo(points + 50));
                Assert.That(Attack.Spirit.Spent, Is.Zero);
                Assert.That(Attack.AvailableTechnique, Is.EqualTo(AttackKind.None));
                Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(18));
            }
        }

        [UnityTest]
        public IEnumerator IaiPartialHoldHasNoSecondWindowAndInterruptDoesNotSpend()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 250);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(13);
            Assert.That(Attack.Iai.Charging, Is.True);
            yield return ReleaseIai();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(250));
            yield return PrepareIai(file, 250);
            yield return ChargeIai(1);
            Assert.That(StrikeFrom(0), Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(40);
            Assert.That(Attack.Iai.Preparing || Attack.IsAttacking, Is.False);
            Assert.That(Attack.Spirit.Current, Is.EqualTo(250));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator IaiOneTierFromTwoAndAHalfSpendsOnlyTheChosenTier()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 250);
            yield return ChargeIai(1);
            yield return ReleaseIai();
            Assert.That(Attack.Iai.Level, Is.EqualTo(1));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(150));
            Assert.That(Attack.Spirit.Spent, Is.EqualTo(100));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.EqualTo(150));
        }

        [UnityTest]
        public IEnumerator IaiRigSamplesThreeDistinctBladePathsAndReturnsToGuard()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            var capture = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-captureIai") >= 0;
            Time.captureDeltaTime = 1f / 60;
            for (var level = 1; level <= 3; level++)
            {
                file.WriteGroup(@"{""bladeExtension"":0.36}", "{}", "{}", spirit: @"{""light1"":300}");
                yield return ReloadForAttackConfig();
                SelectAppearance(true);
                yield return ClickLight();
                yield return WaitForAttackEnd();
                yield return PressTechnique();
                yield return WaitForSheathed();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(3);
                yield return ChargeIai(level);
                var rig = Fighter.Rig;
                Assert.That(rig.Docked, Is.True);
                var start = player.position;
                var parts = rig.Root.GetComponentsInChildren<Renderer>(true);
                var layers = System.Array.ConvertAll(parts, r => r.gameObject.layer);
                var echoes = System.Array.FindAll(parts, r => r.name.StartsWith("IaiEcho"));
                var peakEchoes = 0;
                var camera = new GameObject("Iai motion study").AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 1.7f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.07f, 0.105f, 0.145f);
                camera.cullingMask = 1 << 30;
                camera.transform.position = start + new Vector3(3, 2.2f, 5);
                camera.transform.LookAt(start + new Vector3(0, 0.84f, 1.15f));
                try
                {
                    foreach (var part in parts) part.gameObject.layer = 30;
                    using var view = capture ? new UiEvidenceCapture.View(800, 480, camera) : null;
                    yield return ReleaseIai();
                    Assert.That(PlayerReceiver.TryReceiveMeleeDamage(10, start + Vector3.forward * 3), Is.True);
                    var right = false;
                    var returnedLeft = false;
                    var docked = false;
                    for (var i = 0; i < 90 && Attack.IsAttacking; i++)
                    {
                        // 渲染在 LateUpdate 写入这一帧的姿势，下一次协程恢复时逻辑可能已转入后摇。
                        var phase = Attack.Phase;
                        yield return null;
                        view?.Save($"Iai/Level{level}/{i:D3}.png");
                        var visible = 0;
                        foreach (var echo in echoes)
                            if (echo.enabled && echo.bounds.size.y > 0.5f) visible++;
                        peakEchoes = Mathf.Max(peakEchoes, visible);
                        if (phase == AttackPhase.Recovery && rig.Docked) docked = true;
                        if (phase != AttackPhase.Active || rig.Docked) continue;
                        var side = Vector3.Dot(rig.Blade.forward, player.right);
                        if (side > 0.65f) right = true;
                        if (right && side < -0.55f) returnedLeft = true;
                    }
                    Assert.That(right, Is.True, "刀尖应越过中线");
                    Assert.That(returnedLeft, Is.EqualTo(level == 2), "只有断月翻腕再斩回左侧");
                    Assert.That(docked, Is.EqualTo(level == 3), "只有无痕收势回鞘");
                    Assert.That(peakEchoes, Is.EqualTo(level == 3 ? 2 : 0), "仅无痕记录两帧全身残影");
                    Assert.That(System.Array.Exists(echoes, r => r.enabled), Is.False);
                    Assert.That(Attack.Stance.Active || Attack.IsAttacking, Is.False);
                    Assert.That(Attack.Spirit.Current, Is.EqualTo(300 - level * 100));
                }
                finally
                {
                    for (var i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
                    Object.Destroy(camera.gameObject);
                }
            }
        }
    }
}
