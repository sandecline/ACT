using System.Collections;
using System.Linq;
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
        // 敌人先起手一帧。以 1/64 秒精确设置先后，随后一帧跨过双方生效点。
        private IEnumerator PrepareExchange(AttackConfigFile file, string lightWindup, bool lowPlayer, bool lowEnemy)
        {
            file.UseForReloads();
            file.WriteGroup("{\"light1\":{\"windup\":" + lightWindup + "}}", "{}", @"{""windup"":0.25}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            if (lowPlayer) PlayerReceiver.TryReceiveDamage(90);
            if (lowEnemy) EnemyAttack.GetComponent<DamageReceiver>().TryReceiveDamage(90);
            yield return Frames(24);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(EnemyAttack.Elapsed, Is.Zero);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Assert.That(Attack.Elapsed, Is.Zero);
            Assert.That(EnemyAttack.Elapsed, Is.EqualTo(1f / 64));
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
        }

        private IEnumerator CrossExchange()
        {
            Time.captureDeltaTime = 0.375f;
            yield return null;
            Time.captureDeltaTime = 1f / 64;
            yield return Frames(4);
        }

        [UnityTest]
        public IEnumerator MeleeExchangeEarlierEnemyHitInterruptsLaterLethalLight()
        {
            using var file = new AttackConfigFile();
            yield return PrepareExchange(file, "0.25", false, true);
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            yield return CrossExchange();
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(enemy.Health.Current, Is.EqualTo(10));
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Ongoing));
            Assert.That(double.IsNegativeInfinity(Attack.LastHitTime), Is.True);
        }

        [UnityTest]
        public IEnumerator MeleeExchangeEarlierPlayerLethalHitWinsOnlyOnce()
        {
            using var file = new AttackConfigFile();
            yield return PrepareExchange(file, "0.21875", true, true);
            var exchange = Attack.Exchange;
            var decisions = 0;
            exchange.Decided += _ => decisions++;
            yield return CrossExchange();
            Assert.That(exchange.Outcome, Is.EqualTo(DuelOutcome.Victory));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(10));
            Assert.That(EnemyAttack.GetComponent<ActorHealth>().Current, Is.Zero);
            Assert.That(Pause.IsDeathVisible, Is.False);
            yield return Frames(15);
            Assert.That(decisions, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MeleeExchangeSameInstantDamagePrecedesEitherNotification()
        {
            using var file = new AttackConfigFile();
            yield return PrepareExchange(file, "0.234375", false, false);
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            var playerAtEnemyHit = -1f;
            var enemyAtPlayerHit = -1f;
            enemy.HitReceived += () => playerAtEnemyHit = PlayerReceiver.Health.Current;
            PlayerReceiver.HitReceived += () => enemyAtPlayerHit = enemy.Health.Current;
            yield return CrossExchange();
            Assert.That(playerAtEnemyHit, Is.EqualTo(90));
            Assert.That(enemyAtPlayerHit, Is.EqualTo(90));
            Assert.That(Attack.LastHitTime, Is.EqualTo(EnemyAttack.LastHitTime).Within(0.000001));
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Ongoing));
        }

        [UnityTest]
        public IEnumerator MeleeExchangeMutualDefeatPublishesOnceAndRestartsCleanly()
        {
            using var file = new AttackConfigFile();
            yield return PrepareExchange(file, "0.234375", true, true);
            var exchange = Attack.Exchange;
            var decisions = 0;
            var deaths = 0;
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            var hero = PlayerReceiver;
            var bothDead = true;
            void OnDeath()
            {
                deaths++;
                bothDead &= !hero.Health.IsAlive && !enemy.Health.IsAlive;
            }
            hero.Health.Died += OnDeath;
            enemy.Health.Died += OnDeath;
            exchange.Decided += _ => decisions++;
            yield return CrossExchange();
            Assert.That(deaths, Is.EqualTo(2));
            Assert.That(bothDead, Is.True);
            Assert.That(exchange.Outcome, Is.EqualTo(DuelOutcome.MutualDefeat));
            Assert.That(decisions, Is.EqualTo(1));
            Assert.That(hero.TotalDamage, Is.EqualTo(100));
            Assert.That(enemy.TotalDamage, Is.EqualTo(100));
            Assert.That(Pause.IsDeathVisible, Is.True);
            Assert.That(Pause.GetComponentsInChildren<Text>(true).Single(t => t.name == "DeathTitle").text, Is.EqualTo("同归于尽"));
            UiEvidenceCapture.Save("Combat/MutualDefeat.png");
            var old = player;
            yield return Frames(4);
            yield return UiClick(Pause.transform, "DeathRestart");
            yield return AwaitDeathMenuReload(old);
            SetKeys();
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Ongoing));
            Assert.That(decisions, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MeleeExchangeEarlierLethalEnemyHitPreventsPlayerTrade()
        {
            using var file = new AttackConfigFile();
            yield return PrepareExchange(file, "0.25", true, true);
            var exchange = Attack.Exchange;
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            yield return CrossExchange();
            Assert.That(exchange.Outcome, Is.EqualTo(DuelOutcome.Defeat));
            Assert.That(enemy.Health.Current, Is.EqualTo(10));
            Assert.That(PlayerReceiver.Health.Current, Is.Zero);
            Assert.That(Pause.IsDeathVisible, Is.True);
        }
    }
}
