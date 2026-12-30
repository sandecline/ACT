#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        [Serializable]
        private sealed class EncounterSample
        {
            public int requestedFps, frames, playerHits, enemyHits;
            public double realSeconds, measuredFps;
            public float playerHealth, enemyDamage, retreatDistance, maximumFrameMilliseconds;
        }

        private EncounterSample activeEncounterSample;
        private PlayerDodgeController Dodge => player.GetComponent<PlayerDodgeController>();
        private PlayerHitReaction HitReaction => player.GetComponent<PlayerHitReaction>();
        private DamageReceiver PlayerReceiver => player.GetComponent<DamageReceiver>();
        private EnemyAttackController Enemy => GameObject.Find("TargetCenter").GetComponent<EnemyAttackController>();

        private void BindPlayer()
        {
            player = GameObject.Find("Player").transform;
            input = player.GetComponent<PlayerInputReader>();
            motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            targetLock = player.GetComponent<TargetLockController>();
        }

        private IEnumerator ReloadEncounter()
        {
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            var oldPlayer = player;
            if (Pause != null)
            {
                if (!Pause.IsDeathVisible && !Pause.IsPaused) yield return KeyTap(Key.Escape);
                yield return UiFrames(3);
                yield return UiClick(Pause.IsDeathVisible ? "DeathRestart" : "RestartPractice");
            }
            else FindFirstObjectByType<CombatSandboxReset>().RestartEncounter();
            yield return CombatWait(() => oldPlayer == null && GameObject.Find("Player") != null, "菜单重开卸载旧玩家并创建新实例");
            BindPlayer();
            yield return null;
            yield return null;
            input.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            evidence.encounterResets++;
            Check(PlayerReceiver.Health.Current == 100 && PlayerReceiver.HitCount == 0
                && !Dodge.IsDodging && !Dodge.IsInvulnerable && Dodge.CooldownRemaining == 0
                && !HitReaction.IsStunned && !targetLock.IsLocked, "重载后生命、计数、闪避、硬直和锁定恢复");
            var opponent = Enemy.GetComponent<ActorHealth>();
            Check(Vector3.Distance(player.position, new Vector3(0, 0, -5)) < 0.08f
                && Enemy.enabled && opponent.Current == opponent.Maximum
                && (Enemy.BattlePhase == null ? opponent.Maximum == 100 : Enemy.BattlePhase.State == BossPhaseState.First),
                "重载恢复出生位置、敌人满血和首领初始阶段");
        }

        private IEnumerator ValidateEncounter()
        {
            foreach (var rate in new[] { 30, 60, 120 })
            {
                yield return ReloadEncounter();
                Application.targetFrameRate = rate;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return MiddleClick();
                Check(targetLock.IsLocked && targetLock.CurrentTarget.name == "TargetCenter", "攻防前锁定中央敌人");
                Teleport(new Vector3(0, 0, 3.6f));
                yield return new WaitForSecondsRealtime(0.2f);
                var enemy = Enemy;
                var receiver = enemy.GetComponent<DamageReceiver>();
                var attacks = player.GetComponent<PlayerAttackController>();
                var sample = new EncounterSample { requestedFps = rate };
                activeEncounterSample = sample;
                var startTime = Time.realtimeSinceStartupAsDouble;
                yield return CombatWait(() => enemy.Phase == AttackPhase.Windup, "真实敌人进入前摇");
                yield return CombatWait(() => enemy.Elapsed >= enemy.Timing.Windup - 0.075f, "敌人前摇末准备闪避");
                SetKeys(Key.W, Key.LeftShift);
                yield return null;
                yield return null;
                Check(Dodge.IsDodging, "真实时间下方向闪避发动");
                SetKeys();
                yield return CombatWait(() => enemy.Phase == AttackPhase.Active, "敌人进入生效窗口");
                Check(Dodge.IsInvulnerable && PlayerReceiver.HitCount == 0, "实际敌人判定进入闪避免伤窗口");
                yield return CombatWait(() => !Dodge.IsDodging, "闪避移动与恢复完整结束");
                Check(PlayerReceiver.Health.Current == 100 && player.position.z > 4.1f && player.position.z < 4.5f,
                    "碰撞保持在敌人攻击范围内，整击免伤且不穿透");
                yield return AttackClick(MouseButton.Left);
                yield return CombatWait(() => !attacks.IsAttacking, "闪避后轻击反击结束");
                Check(receiver.HitCount == 1 && receiver.TotalDamage == 10 && PlayerReceiver.HitCount == 0,
                    "独立程序闪避后反击只扣敌人 10 点");
                var start = player.position;
                SetKeys(Key.LeftShift);
                yield return null;
                yield return null;
                Check(Dodge.IsDodging, "反击后无方向后撤发动");
                SetKeys();
                yield return CombatWait(() => !Dodge.IsDodging, "无方向后撤结束");
                sample.retreatDistance = Vector3.ProjectOnPlane(player.position - start, Vector3.up).magnitude;
                yield return new WaitForSecondsRealtime(1);
                sample.playerHealth = PlayerReceiver.Health.Current;
                sample.playerHits = PlayerReceiver.HitCount;
                sample.enemyHits = receiver.HitCount;
                sample.enemyDamage = receiver.TotalDamage;
                sample.realSeconds = Time.realtimeSinceStartupAsDouble - startTime;
                sample.measuredFps = sample.frames / sample.realSeconds;
                activeEncounterSample = null;
                evidence.encounterSamples.Add(sample);
                Check(Mathf.Abs(sample.retreatDistance - 3) < 0.03f && sample.playerHealth == 100
                    && sample.playerHits == 0 && !enemy.IsAttacking && targetLock.IsLocked,
                    $"{rate} FPS 请求下闪避反击后撤离：玩家满血、后撤 3 米、保持锁定");
            }

            Application.targetFrameRate = 60;
            yield return ReloadEncounter();
            yield return MiddleClick();
            Teleport(new Vector3(0, 0, 3.6f));
            var liveEnemy = Enemy;
            var playerAttacks = player.GetComponent<PlayerAttackController>();
            yield return CombatWait(() => liveEnemy.Phase == AttackPhase.Windup, "受击联测前敌人开始前摇");
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return CombatWait(() => playerAttacks.IsCharging, "受击联测中玩家开始蓄力");
            yield return CombatWait(() => PlayerReceiver.HitCount == 1, "真实敌人首次命中玩家");
            Check(PlayerReceiver.Health.Current == 90 && HitReaction.IsStunned && !playerAttacks.IsAttacking
                && targetLock.IsLocked && liveEnemy.IsAttacking, "真实命中扣血、闪红硬直并打断蓄力，保留锁定和敌人行动");
            CaptureImage("PlayerHit.png");
            input.SendMessage("OnApplicationFocus", false);
            Check(HitReaction.IsStunned && liveEnemy.IsAttacking && !targetLock.IsLocked
                && Pause.IsPaused, "独立程序失焦冻结敌人攻击与玩家硬直，清除锁定");
            yield return new WaitForSecondsRealtime(0.4f);
            input.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSecondsRealtime(0.3f);
            Check(!input.IsGameplayActive && PlayerReceiver.HitCount == 1, "回焦但未捕获时敌人不追加伤害");
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return null;
            yield return null;
            Check(!input.IsGameplayActive && !playerAttacks.IsAttacking && HitReaction.IsStunned,
                "回焦双键不恢复战斗，硬直仍保留");
            yield return ResumeAfterFocus();
            // 连续实际命中直到死亡，不用诊断脚本直接扣生命冒充敌人攻击。
            for (var hits = 2; hits <= 10; hits++)
            {
                var expected = hits;
                yield return CombatWait(() => PlayerReceiver.HitCount == expected, $"真实敌人累计命中 {expected} 次");
            }
            Check(!PlayerReceiver.Health.IsAlive && PlayerReceiver.TotalDamage == 100 && !motor.enabled
                && !controller.enabled && !input.IsGameplayActive && !liveEnemy.IsAttacking
                && !Dodge.IsInvulnerable, "十次实际命中导致玩家死亡，操作、碰撞和敌人攻击停止");
            CaptureImage("PlayerDeath.png");
            yield return ReloadEncounter();
            Teleport(new Vector3(-4, 0, 1.6f));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return MiddleClick();
            var left = GameObject.Find("TargetLeft").GetComponent<DamageReceiver>();
            Check(targetLock.IsLocked && targetLock.CurrentTarget.gameObject == left.gameObject, "目标死亡联测锁定左侧静止靶");
            playerAttacks = player.GetComponent<PlayerAttackController>();
            for (var strike = 0; strike < 3; strike++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return CombatWait(() => playerAttacks.IsCharging, "目标死亡联测开始新蓄力");
                yield return CombatWait(() => playerAttacks.CurrentKind == AttackKind.ChargedHeavy, "目标死亡联测自动强化");
                yield return CombatWait(() => !playerAttacks.IsAttacking, "目标死亡联测强化出招结束");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                yield return null;
            }
            Check(!left.Health.IsAlive && left.HitCount == 3 && left.TotalDamage == 100
                && !targetLock.IsLocked && !left.GetComponent<Collider>().enabled,
                "三次真实强化击杀靶子，过量伤害封顶并解除锁定和碰撞");
            yield return ReloadEncounter();
            Check(GameObject.Find("TargetLeft").GetComponent<ActorHealth>().Current == 100,
                "死亡后 R 恢复靶子、玩家和中央敌人");
            CaptureImage("RestoredEncounter.png");
            evidence.encounterValidated = true;
        }
    }
}
#endif
