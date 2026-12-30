using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator MeleeContactUsesIndependentSequencePerCommittedAttack()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var sequence = Attack.AttackSequence;
            yield return HoldHeavy();
            Assert.That(Attack.AttackSequence, Is.EqualTo(sequence));
            Attack.CancelAttack();
            yield return ReleaseHeavy();
            Assert.That(Attack.AttackSequence, Is.EqualTo(sequence));
            yield return ClickLight();
            Assert.That(Attack.AttackSequence, Is.EqualTo(sequence + 1));
            Assert.That(double.IsNegativeInfinity(Attack.LastHitTime), Is.True);
            yield return WaitForRecoveryTail();
            var firstTime = Attack.LastHitTime;
            Assert.That(firstTime, Is.GreaterThan(0));
            yield return ClickLight();
            Assert.That(Attack.AttackSequence, Is.EqualTo(sequence + 1));
            yield return WaitForAttackIndex(1);
            Assert.That(Attack.AttackSequence, Is.EqualTo(sequence + 2));
            Assert.That(double.IsNegativeInfinity(Attack.LastHitTime), Is.True);
            yield return WaitForAttackEnd();
            Assert.That(Attack.LastHitTime, Is.GreaterThan(firstTime));
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator MeleeContactDeduplicatesChildCollidersAndStillHitsAnotherReceiver()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var center = Target("TargetCenter").GetComponent<DamageReceiver>();
            var side = Target("TargetLeft").GetComponent<DamageReceiver>();
            side.transform.position = center.transform.position + Vector3.left * 0.72f;
            var child = new GameObject("AdditionalHurtBox");
            child.layer = center.gameObject.layer;
            child.transform.SetParent(center.transform, false);
            child.transform.localPosition = Vector3.up;
            child.AddComponent<BoxCollider>().size = Vector3.one * 0.6f;
            Physics.SyncTransforms();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(center.TotalDamage, Is.EqualTo(10));
            Assert.That(side.TotalDamage, Is.EqualTo(10));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(center.TotalDamage, Is.EqualTo(22));
            Assert.That(side.TotalDamage, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator MeleeContactTimestampsDistinguishTwoStartsWithinOneFrame()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ClickLight();
            var playerStart = Time.timeAsDouble + Attack.Timing.Windup - Attack.Elapsed;
            var enemyStart = Time.timeAsDouble + EnemyAttack.Timing.Windup - EnemyAttack.Elapsed;
            Assert.That(playerStart, Is.LessThan(enemyStart));
            Time.captureDeltaTime = 0.7f;
            yield return null;
            Time.captureDeltaTime = 1f / 60;
            yield return Frames(2);
            Assert.That(Attack.LastHitTime, Is.EqualTo(playerStart).Within(0.00001));
            Assert.That(EnemyAttack.LastHitTime, Is.EqualTo(enemyStart).Within(0.00001));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MeleeContactParryConsumesAllCollidersOfOneEnemySequence()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var extra = player.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            extra.size = new Vector3(0.5f, 1, 0.5f);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var sequence = EnemyAttack.AttackSequence;
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.08f; i++)
                yield return null;
            yield return TapParry();
            yield return WaitForEnemyEnd();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(EnemyAttack.LastHitTime, Is.GreaterThan(0));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.AttackSequence, Is.EqualTo(sequence + 1));
            Assert.That(double.IsNegativeInfinity(EnemyAttack.LastHitTime), Is.True);
            SetKeys();
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
        }
    }
}
