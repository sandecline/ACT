#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        private bool measureSustained;

        [Serializable]
        private sealed class SustainedRun
        {
            public int frames, over33, over50, collections, playerHits, bossHits, parries;
            public long playerAttacks, bossAttacks;
            public double seconds, gameSeconds, averageFps, p50Ms, p95Ms, p99Ms, maximumMs, secondAt;
            public float healthAdded, bossHealthAdded, transitionDamage;
            public string mode = "普通挑战，模拟轻击和弹反，低生命补满，中段补足转阶段伤害。只用于运行观察。";
        }

        // 仅供独立开发版按显式参数运行。三分钟记录结束后再排序、写盘，测量段不截屏。
        private IEnumerator MeasureSustainedCombat()
        {
            Check(Application.isBatchMode && BattleJournal.Mode == "Validation", "持续采样限定批处理验证目录");
            BattleJournal.UseValidationFolder(outputDirectory);
            SetupValidationInput();
            yield return FocusMain();
            yield return UiClick("OpenChallenge");
            yield return UiClick("ChallengeNormal");
            yield return WaitScene("CombatSandbox");
            BindPlayer();
            input.SendMessage("OnApplicationFocus", true);
            yield return Capture();

            var hero = PlayerReceiver;
            var enemy = Enemy;
            var boss = enemy.GetComponent<DamageReceiver>();
            var actions = Attacks;
            Check(enemy.Tactics?.Difficulty == BossDifficulty.Normal && enemy.BattlePhase != null &&
                actions.GetComponentInChildren<PlayerAttackPresentation>().RigVisible &&
                enemy.GetComponentInChildren<EnemyAttackPresentation>().RigVisible, "双骨架普通挑战");
            Check(Screen.width == 1920 && Screen.height == 1080, "测量窗口 1920 × 1080");
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 0;
            Application.targetFrameRate = 60;
            SetKeys(Key.W);
            yield return CombatWait(() => enemy.Approach.HasStarted, "进入警戒范围");
            SetKeys();
            yield return MiddleClick();
            Check(targetLock.IsLocked, "锁定首领");
            yield return new WaitForSecondsRealtime(3);

            var run = evidence.sustained = new SustainedRun();
            var deltas = new List<double>(12500);
            var startHits = hero.HitCount;
            var startBossHits = boss.HitCount;
            var heroSequence = actions.AttackSequence;
            var bossSequence = enemy.AttackSequence;
            var collections = GC.CollectionCount(0);
            var game = Time.timeAsDouble;
            var previous = Time.realtimeSinceStartupAsDouble;
            var start = previous;
            var nextAttack = 0.4;
            var leftHeld = false;
            var guarding = false;
            var previousParry = ulong.MaxValue;
            while (previous - start < 180)
            {
                var t = previous - start;
                if (!hero.Health.IsAlive || !boss.Health.IsAlive || !input.IsGameplayActive) break;
                if (hero.Health.Current < 60)
                    run.healthAdded += hero.Health.Restore(hero.Health.Maximum);
                if (enemy.BattlePhase.Second && run.secondAt == 0) run.secondAt = t;
                if (enemy.BattlePhase.Second && boss.Health.Current < 450)
                    run.bossHealthAdded += boss.Health.Restore(boss.Health.Maximum);
                // 用一次显式干预保证两阶段均覆盖。交互保护会拒绝扣血，等恢复后重试。
                if (t >= 90 && enemy.BattlePhase.State == BossPhaseState.First && run.transitionDamage == 0)
                {
                    var amount = boss.Health.Current - boss.Health.Maximum * 0.49f;
                    if (amount > 0 && boss.TryReceiveDamage(amount)) run.transitionDamage = amount;
                }

                var parry = enemy.Phase == AttackPhase.Windup && enemy.AttackSequence != previousParry &&
                    enemy.Timing.Windup - enemy.Elapsed < 0.105f;
                if (parry)
                {
                    previousParry = enemy.AttackSequence;
                    SetKeys(Key.F);
                }
                else if (guarding) SetKeys();
                guarding = parry;

                var attack = !leftHeld && !parry && t >= nextAttack;
                if (attack)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    nextAttack = t + 2.1;
                }
                else if (leftHeld) InputSystem.QueueStateEvent(mouse, new MouseState());
                leftHeld = attack;
                yield return null;
                var now = Time.realtimeSinceStartupAsDouble;
                deltas.Add((now - previous) * 1000);
                previous = now;
            }

            run.seconds = previous - start;
            run.gameSeconds = Time.timeAsDouble - game;
            run.collections = GC.CollectionCount(0) - collections;
            run.frames = deltas.Count;
            run.playerAttacks = (long)(actions.AttackSequence - heroSequence);
            run.bossAttacks = (long)(enemy.AttackSequence - bossSequence);
            run.playerHits = hero.HitCount - startHits;
            run.bossHits = boss.HitCount - startBossHits;
            run.parries = actions.Defense.SuccessfulParries;
            Check(run.seconds >= 180 && run.frames > 0 && hero.Health.IsAlive && boss.Health.IsAlive,
                "180 秒连续运行未中断");
            WriteIntervals(run, deltas);
            Check(run.secondAt > 0 && run.playerAttacks > 0 && run.bossAttacks > 0,
                "双方有出刀，实测经过第二阶段");
            Finish(true);
        }

        private void WriteIntervals(SustainedRun run, List<double> deltas)
        {
            var path = Path.Combine(outputDirectory, "FrameIntervals.csv");
            using (var file = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                file.WriteLine("frame,intervalMs");
                for (var i = 0; i < deltas.Count; i++)
                {
                    if (deltas[i] > 1000.0 / 30) run.over33++;
                    if (deltas[i] > 50) run.over50++;
                    file.WriteLine((i + 1) + "," + deltas[i].ToString("F6", CultureInfo.InvariantCulture));
                }
            }
            deltas.Sort();
            run.averageFps = run.frames / run.seconds;
            run.p50Ms = deltas[(run.frames - 1) / 2];
            run.p95Ms = deltas[(int)Math.Ceiling(run.frames * 0.95) - 1];
            run.p99Ms = deltas[(int)Math.Ceiling(run.frames * 0.99) - 1];
            run.maximumMs = deltas[run.frames - 1];
        }
    }
}
#endif
