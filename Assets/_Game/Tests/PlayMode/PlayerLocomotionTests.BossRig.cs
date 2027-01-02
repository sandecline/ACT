using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator BossRigWindupAndImpactStayVisibleWithAndWithoutLock()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file);
            var enemy = EnemyAttack;
            var view = enemy.GetComponentInChildren<EnemyAttackPresentation>();
            var edge = view.transform.Find("WindupEdge").GetComponent<LineRenderer>();
            var trail = view.transform.Find("SwingTrail").GetComponent<LineRenderer>();
            var screen = HudPart<CanvasRenderer>("DamageVignette");
            var sparks = player.Find("CombatFeedback/Spark0").GetComponent<LineRenderer>();
            for (var i = 0; i < 90 && enemy.PhaseProgress < 0.78f; i++) yield return null;
            Assert.That(edge.enabled && !sparks.enabled && screen.GetAlpha() == 0, Is.True);
            UiEvidenceCapture.Save("Readability/Windup.png");
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return Frames(2);
            Assert.That(trail.enabled && sparks.enabled, Is.True);
            Assert.That(screen.GetAlpha(), Is.GreaterThan(0.2f));
            UiEvidenceCapture.Save("Readability/Impact.png");
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            yield return Frames(2);
            Assert.That(edge.enabled || trail.enabled, Is.False);
            yield return PressLock();
            yield return WaitForReturnCut();
            for (var i = 0; i < 90 && enemy.PhaseProgress < 0.76f; i++) yield return null;
            Assert.That(Lock.IsLocked && edge.enabled, Is.True);
            Assert.That(sparks.enabled || screen.GetAlpha() > 0, Is.False);
            UiEvidenceCapture.Save("Readability/Locked.png");
        }

        [UnityTest]
        public IEnumerator BossRigTracksBothHandsAcrossThreeCutsWithoutChangingDamage()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            Time.captureDeltaTime = 1f / 60;
            yield return BeginBossCombo(file, extra: @",""bossBranches"":{""enabled"":true}");
            var enemy = EnemyAttack;
            var view = enemy.GetComponentInChildren<EnemyAttackPresentation>();
            Assert.That(view.RigVisible, Is.True);
            var rig = view.Rig;
            var profile = Resources.Load<BossRigProfile>(BossRigProfile.Resource);
            var animator = rig.Body.GetComponentInParent<Animator>();
            Assert.That(animator && !animator.applyRootMotion && !animator.runtimeAnimatorController, Is.True);
            var chest = rig.Body.transform.parent.Find(profile.chest);
            var right = chest.Find(profile.rightArm);
            var left = chest.Find(profile.leftArm);
            Assert.That(rig.Root.GetComponentInChildren<Collider>(), Is.Null);
            Assert.That(rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(9));
            Assert.That(rig.Body.sharedMaterial, Is.SameAs(profile.armor));
            var start = right.position;
            var maxLift = 0f;
            var gap = 0f;
            var captured = BossStrike.None;
            for (var i = 0; i < 360 && enemy.IsAttacking; i++)
            {
                var sword = rig.Sword;
                gap = Mathf.Max(gap, Vector3.Distance(right.position, sword.TransformPoint(Vector3.up * profile.rightGrip)));
                gap = Mathf.Max(gap, Vector3.Distance(left.position, sword.TransformPoint(Vector3.up * profile.leftGrip)));
                maxLift = Mathf.Max(maxLift, right.position.y - start.y);
                Assert.That(Vector3.Distance(rig.Root.position, enemy.transform.position), Is.LessThan(0.001f));
                if (enemy.CurrentStrike != captured && enemy.Phase == AttackPhase.Windup && enemy.PhaseProgress > 0.6f)
                {
                    captured = enemy.CurrentStrike;
                    UiEvidenceCapture.Save("Boss/Rig" + captured + ".png");
                }
                yield return null;
            }
            Debug.Log($"[G4e] lift {maxLift:F3} grip error {gap:F5}");
            Assert.That(captured, Is.EqualTo(BossStrike.Cleave));
            Assert.That(maxLift, Is.GreaterThan(0.28f));
            Assert.That(gap, Is.LessThan(0.005f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(40));
        }

        [UnityTest]
        public IEnumerator BossRigDelayedCutHoldsSwordUntilRelease()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            Time.captureDeltaTime = 1f / 60;
            yield return ForceThird(file, BossStrike.DelayedCleave, Vector3.back * 1.65f, @",""cleave"":{""weight"":0}");
            var enemy = EnemyAttack;
            var sword = enemy.GetComponentInChildren<EnemyAttackPresentation>().Rig.Sword;
            yield return Frames(31);
            var position = sword.position;
            var rotation = sword.rotation;
            yield return Frames(11);
            Assert.That(Vector3.Distance(sword.position, position), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(sword.rotation, rotation), Is.LessThan(0.1f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return Frames(2);
            Assert.That(Quaternion.Angle(sword.rotation, rotation), Is.GreaterThan(30));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator BossRigSwitchKeepsGuardAndRestoresAfterDeath()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossDefense(file);
            var enemy = EnemyAttack;
            var view = enemy.GetComponentInChildren<EnemyAttackPresentation>();
            var rig = view.Rig;
            var gray = enemy.transform.Find("Visual").GetComponent<Renderer>();
            Assert.That(gray.forceRenderingOff, Is.True);
            var sword = rig.Sword.position;
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(20);
            Assert.That(rig.Sword.position, Is.EqualTo(sword));
            yield return ResumeAfterFocus();
            view.SetRigVisible(false);
            Assert.That(gray.forceRenderingOff || rig.Root.gameObject.activeSelf, Is.False);
            view.SetRigVisible(true);
            yield return Frames(2);
            Assert.That(view.Rig, Is.SameAs(rig));
            Assert.That(enemy.Defense.IsGuarding, Is.True);
            Assert.That(rig.Root.InverseTransformPoint(rig.Sword.position).z, Is.GreaterThan(0.6f));
            UiEvidenceCapture.Save("Boss/RigGuard.png");
            yield return Frames(2);
            var receiver = enemy.GetComponent<DamageReceiver>();
            Assert.That(receiver.TryReceiveDamage(1), Is.True);
            var block = new MaterialPropertyBlock();
            rig.Body.GetPropertyBlock(block);
            Assert.That(block.GetColor("_BaseColor").b, Is.LessThan(0.5f));
            Assert.That(receiver.TryReceiveDamage(1000), Is.True);
            yield return Frames(3);
            Assert.That(enemy.transform.Find("Visual").gameObject.activeSelf, Is.False);
            Assert.That(enemy.GetComponent<Collider>().enabled, Is.False);
            Assert.That(rig.Root.gameObject.activeInHierarchy, Is.True);
            Assert.That(rig.Root.parent, Is.SameAs(enemy.transform));
            yield return Frames(55);
            Assert.That(rig.Sword.localPosition.y, Is.LessThan(0.16f));
            receiver.Health.ResetForEncounter();
            yield return Frames(3);
            Assert.That(rig.Root.parent, Is.SameAs(enemy.transform.Find("Visual")));
            Assert.That(enemy.GetComponent<Collider>().enabled, Is.True);
            Assert.That(rig.Root.gameObject.activeInHierarchy, Is.True);
            yield return ReloadEncounterForTest();
            var fresh = EnemyAttack.GetComponentInChildren<EnemyAttackPresentation>();
            Assert.That(fresh.RigVisible, Is.True);
            Assert.That(fresh.Rig, Is.Not.SameAs(rig));
            Assert.That(EnemyAttack.AttackSequence, Is.Zero);
        }
    }
}
