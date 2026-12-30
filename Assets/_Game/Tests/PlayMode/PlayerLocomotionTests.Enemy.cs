using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private EnemyAttackController EnemyAttack => Target("TargetCenter").GetComponent<EnemyAttackController>();
        private DamageReceiver PlayerReceiver => player.GetComponent<DamageReceiver>();

        [UnityTest]
        public IEnumerator EnemyAttackHasVisiblePhasesSinglePlayerHitAndCooldown()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            motor.enabled = false;
            var extra = player.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            extra.size = new Vector3(0.3f, 1, 0.3f);
            Target("TargetLeft").transform.position = new Vector3(0.5f, 0, 4);
            Physics.SyncTransforms();
            var enemy = EnemyAttack;
            var origin = enemy.transform.position;
            var blade = enemy.transform.Find("Visual/AttackPivot/Blade");
            var rest = blade.localPosition;
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return Frames(12);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100), "前摇不扣血。");
            Assert.That(Vector3.Distance(rest, blade.localPosition), Is.GreaterThan(0.1f));
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1), "多碰撞体和多个生效帧只扣一次血。");
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            Assert.That(Target("TargetCenter").GetComponent<ActorHealth>().Current, Is.EqualTo(100));
            Assert.That(Target("TargetLeft").GetComponent<ActorHealth>().Current, Is.EqualTo(100), "攻击不伤害旁边的靶子。");
            Assert.That(enemy.transform.position, Is.EqualTo(origin));
            yield return Frames(2);
            Assert.That(Vector3.Distance(rest, blade.localPosition), Is.LessThan(0.001f));
            yield return Frames(20);
            Assert.That(enemy.IsAttacking, Is.False, "收招后必须经过独立攻击间隔。");
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(80));
        }

        [UnityTest]
        public IEnumerator MovingOutOfEnemyStrikeAvoidsDamageAndAttackDoesNotTrack()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var enemy = EnemyAttack;
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var committed = enemy.transform.rotation;
            var origin = enemy.transform.position;
            SetKeys(Key.D);
            yield return Frames(52);
            SetKeys();
            Assert.That(enemy.IsAttacking, Is.True);
            Assert.That(Quaternion.Angle(committed, enemy.transform.rotation), Is.LessThan(0.01f));
            Assert.That(player.position.x, Is.GreaterThan(1.5f));
            yield return WaitForEnemyEnd();
            yield return Frames(90);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(enemy.IsAttacking, Is.False, "玩家在侦测距离外不继续攻击。");
            Assert.That(enemy.transform.position, Is.EqualTo(origin));
        }

        [UnityTest]
        public IEnumerator WallBlocksEnemyActiveHitAndFurtherAttackStarts()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = new Vector3(0, 1, 4.35f);
                wall.transform.localScale = new Vector3(2, 2, 0.15f);
                Physics.SyncTransforms();
                yield return WaitForEnemyEnd();
                yield return Frames(100);
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(EnemyAttack.IsAttacking, Is.False);
                Object.Destroy(wall);
                yield return null;
                Physics.SyncTransforms();
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                yield return WaitForEnemyEnd();
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            }
            finally
            {
                if (wall != null) Object.Destroy(wall);
            }
        }

        [UnityTest]
        public IEnumerator KillingEnemyDuringWindupCancelsStrikeAndDisableRestoresWeapon()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var enemy = EnemyAttack;
            var receiver = enemy.GetComponent<DamageReceiver>();
            receiver.TryReceiveDamage(90);
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return Frames(60);
            Assert.That(receiver.Health.IsAlive, Is.False);
            Assert.That(enemy.IsAttacking, Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(enemy.transform.Find("Visual").gameObject.activeSelf, Is.False);
            receiver.Health.ResetForEncounter();
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return Frames(10);
            enemy.enabled = false;
            yield return Frames(90);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(Vector3.Distance(enemy.transform.Find("Visual/AttackPivot/Blade").localPosition,
                new Vector3(0.45f, 0, 0.6f)), Is.LessThan(0.001f));
            enemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EnemyFatalHitCancelsPlayerChargeAndResetRestoresBothActors()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            PlayerReceiver.TryReceiveDamage(90);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return HoldHeavy();
            for (var frame = 0; frame < 90 && PlayerReceiver.Health.IsAlive; frame++)
                yield return null;
            Assert.That(PlayerReceiver.Health.Current, Is.Zero, "实际敌人判定应造成致命伤害。");
            Assert.That(Attack.IsAttacking || EnemyAttack.IsAttacking || reader.IsGameplayActive, Is.False);
            var hits = PlayerReceiver.HitCount;
            yield return Frames(120);
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(hits));
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(EnemyAttack.enabled, Is.True, "正式场景的敌人默认启用。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Teleport(new Vector3(0, 0, 3.6f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator FocusPreservesEnemyWindupAndActiveHitDeduplication()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            foreach (var phase in new[] { AttackPhase.Windup, AttackPhase.Active })
            {
                yield return WaitForEnemyPhase(phase);
                reader.SendMessage("OnApplicationFocus", false);
                var hits = PlayerReceiver.HitCount;
                var elapsed = EnemyAttack.Elapsed;
                yield return Frames(100);
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(hits));
                reader.SendMessage("OnApplicationFocus", true);
                yield return Frames(60);
                Assert.That(EnemyAttack.Phase, Is.EqualTo(phase));
                Assert.That(EnemyAttack.Elapsed, Is.EqualTo(elapsed));
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(hits));
                yield return ResumeAfterFocus();
            }
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ResetDuringEnemyWindupDiscardsPendingHitAndRestoresScene()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var oldEnemy = EnemyAttack;
            oldEnemy.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return Frames(24);
            yield return ReloadEncounterForTest();
            Assert.That(oldEnemy == null, Is.True);
            AssertRestoredEncounter();
            yield return Frames(90);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(EnemyAttack.enabled && !EnemyAttack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator EnemyHitIsSingleAtThirtyAndOneTwentyAndAcrossLargeTimeStep()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            foreach (var step in new[] { 1f / 30, 1f / 120, 1f })
            {
                Time.captureDeltaTime = step;
                PlayerReceiver.Health.ResetForEncounter();
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                if (step > EnemyAttack.Definition.Active)
                {
                    // 大步长下空闲帧可能被下一次 Update 直接消费，观察实际扣血后停用避免开启下一轮。
                    for (var frame = 0; frame < 10 && PlayerReceiver.HitCount == 0; frame++)
                        yield return null;
                    Assert.That(EnemyAttack.Phase, Is.Not.EqualTo(AttackPhase.Active));
                }
                else
                    yield return WaitForEnemyEnd();
                EnemyAttack.enabled = false;
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1), $"模拟步长 {step} 单次命中");
                Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
                yield return null;
            }
        }

        private IEnumerator WaitForEnemyPhase(AttackPhase phase)
        {
            for (var frame = 0; frame < 240 && EnemyAttack.Phase != phase; frame++)
                yield return null;
            Assert.That(EnemyAttack.Phase, Is.EqualTo(phase));
        }

        private IEnumerator WaitForEnemyEnd()
        {
            for (var frame = 0; frame < 240 && EnemyAttack.IsAttacking; frame++)
                yield return null;
            Assert.That(EnemyAttack.IsAttacking, Is.False);
        }
    }
}
