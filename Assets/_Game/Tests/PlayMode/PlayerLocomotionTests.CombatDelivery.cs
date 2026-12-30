using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator SwitchingLockDuringAttackKeepsStrikeDirectionUntilRecoveryEnds()
        {
            yield return PressLock();
            yield return Frames(30);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            yield return ClickLight();
            var committedRotation = player.rotation;
            yield return Look(new Vector2(80, 0));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetRight")));
            yield return Frames(8);
            Assert.That(Attack.IsAttacking, Is.True);
            Assert.That(Quaternion.Angle(committedRotation, player.rotation), Is.LessThan(0.01f));
            yield return WaitForAttackEnd();
            yield return Frames(20);
            Assert.That(Quaternion.Angle(committedRotation, player.rotation), Is.GreaterThan(10));
        }

        [UnityTest]
        public IEnumerator DisabledReceiverAndDestroyedTargetDoNotProduceHitsOrStuckActions()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var target = Target("TargetCenter");
            var receiver = target.GetComponent<DamageReceiver>();
            receiver.enabled = false;
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.Zero);
            receiver.enabled = true;
            yield return ClickLight();
            Object.Destroy(target.gameObject);
            yield return WaitForAttackEnd();
            Target("TargetLeft").gameObject.SetActive(false);
            Target("TargetRight").gameObject.SetActive(false);
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            yield return WaitForAttackEnd();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.None));
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            yield return ReleaseHeavy();
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator LosingLockedTargetWhileChargingFinishesWithoutRetargeting()
        {
            yield return PressLock();
            var target = Target("TargetCenter");
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            Teleport(new Vector3(0, 0, 3.6f));
            yield return HoldHeavy();
            var direction = player.rotation;
            target.gameObject.SetActive(false);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(Attack.IsCharging, Is.True);
            yield return WaitForFullCharge();
            yield return WaitForAttackEnd();
            Assert.That(Quaternion.Angle(direction, player.rotation), Is.LessThan(0.01f));
            Assert.That(Target("TargetLeft").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Target("TargetRight").GetComponent<DamageReceiver>().HitCount, Is.Zero);
        }
    }
}
