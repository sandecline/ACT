#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        private bool validateConfig;

        private IEnumerator ValidateConfig()
        {
            // 仅独立副本回归固定步长，两次执行的画面读取耗时不参与战斗推进。
            Time.captureDeltaTime = 1f / 60;
            Check(evidence.scene == "MainMenu", "配置验证从主菜单启动");
            BattleJournal.UseValidationFolder(outputDirectory);
            evidence.checks.Add($"菜单窗口 {Screen.width} × {Screen.height}");
            SetupValidationInput();
            yield return FocusMain();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-heal-relaunch") >= 0)
                yield return VerifyChallengeMenu();
            CaptureImage("Modes.png");
            yield return UiClick("StartPractice");
            yield return WaitScene("CombatSandbox");
            BindPlayer();
            input.SendMessage("OnApplicationFocus", true);
            yield return Capture();

            Check(BindingPreferences.StorageKey.Contains(".Probe."), "独立副本使用隔离的按键存档");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-heal-relaunch") >= 0)
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-boss") >= 0)
                    yield return VerifyBossApproach();
                yield return VerifyHealingRelaunch();
                evidence.configValidated = true;
                Finish(true);
                yield break;
            }
            Check(Enemy.Approach == null, "默认练习保留原地敌人");
            yield return KeyTap(Key.Escape);
            yield return UiClick("CycleDrill");
            CaptureImage("Training.png");
            yield return KeyTap(Key.Escape);
            Check(EncounterSelection.Drill == BossStrike.None && input.IsGameplayActive,
                "预选训练招式未提交时保持原地练习");
            var original = Attacks.ConfigVersion;
            yield return CheckConfigRound(10, 3, 10, false, 10);
            yield return ValidateIaiRound(0);
            for (var step = 1; step <= 4; step++)
            {
                // 仅通过证据目录同步，独立程序不改写自身 StreamingAssets。
                var previous = Attacks.ConfigVersion;
                var signal = Path.Combine(outputDirectory, $"step-{step}");
                File.WriteAllText(signal + ".ready", previous, new UTF8Encoding(false));
                var deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (!File.Exists(signal + ".written") && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Check(File.Exists(signal + ".written"), $"第 {step} 轮外部文件已写入");
                Check(Attacks.ConfigVersion == previous, "改文件未改变本局版本");
                yield return ReloadEncounter();
                var current = Attacks.ConfigVersion;
                Check((current == previous) == (step == 2), "只有冲突版本沿用上局摘要");
                if (step <= 2)
                {
                    yield return CheckConfigRound(17, 2, 7, step == 2, 100);
                    if (step == 1) yield return ValidateDrawRound();
                    else yield return ValidateIaiRound(1);
                }
                else if (step == 3)
                {
                    yield return CheckConfigRound(23, 4, 11, false, 250);
                    yield return ValidateIaiRound(2);
                }
                else
                {
                    Check(current == original, "恢复原文件后版本摘要一致");
                    yield return CheckConfigRound(10, 3, 10, false, 10);
                    yield return FinishDefaultKatanaCombo();
                    // 只在验证副本用练习补满战意并提高靶子生命，避免截断无痕的实际伤害。
                    Attacks.Spirit.RefillForPractice();
                    Enemy.GetComponent<ActorHealth>().ConfigureEncounter(300);
                    Teleport(new Vector3(0, 0, 2.9f));
                    yield return ValidateIaiRound(3);
                    PlayerReceiver.Health.ResetForEncounter();
                    yield return ValidateRigMovement();
                    yield return SaveHealingBinding();
                }
            }
            evidence.configValidated = true;
            Finish(true);
        }

        private IEnumerator VerifyChallengeMenu()
        {
            yield return UiClick("OpenHelp");
            var guide = FindFirstObjectByType<UI.MainMenuController>().transform.Find("HelpPanel/IaiInstructions");
            Check(guide && guide.gameObject.activeInHierarchy, "操作说明显示居合与战意条件");
            CaptureImage("Controls.png");
            yield return UiClick("BackToMain");
            yield return UiClick("OpenChallenge");
            CaptureImage("Difficulty.png");
            yield return UiClick("ChallengeHard");
            yield return WaitScene("CombatSandbox");
            BindPlayer();
            input.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Check(Enemy.Tactics?.Difficulty == BossDifficulty.Hard && !Enemy.Approach.HasStarted
                && FindObjectsByType<LockableTarget>(FindObjectsSortMode.None).Length == 1,
                "困难挑战开局只有一名首领，等待警戒触发");
            SetKeys(Key.W);
            yield return CombatWait(() => Enemy.Approach.HasStarted, "进入警戒范围开始计时");
            SetKeys();
            yield return UiFrames(15);
            Check(!targetLock.IsLocked && GameObject.Find("TargetHealth") != null, "未锁定仍显示首领双条");
            CaptureImage("Challenge.png");
            yield return MeasureChallengeFrames();
            var receiver = Enemy.GetComponent<DamageReceiver>();
            Check(receiver.Health.Current == 3200 && receiver.TryReceiveDamage(3200), "困难档生命并结算最后一击");
            yield return UiFrames(6);
            Check(Pause.IsDeathVisible && PlayerReceiver.Health.IsAlive, "挑战胜利进入结算页");
            yield return UiFrames(36);
            CaptureImage("KnightFall.png");
            yield return CombatWait(() => Pause.ResultsRevealed, "死亡动作结束后显示挑战统计");
            yield return UiFrames(5);
            CaptureImage("Victory.png");
            yield return UiClick("DeathReturnMain");
            yield return WaitScene("MainMenu");
            yield return FocusMain();
            Check(!EncounterSelection.IsChallenge, "返回主菜单清空挑战难度");
            yield return UiClick("OpenChallenge");
            var history = BattleJournal.Current.ReadHistory();
            var hard = history.For(BossDifficulty.Hard);
            Check(history.Count == 1 && history.Invalid.Count == 0 && hard.Attempts == 1
                && hard.Victories == 1 && hard.BestSeconds > 0, "验证目录仅一份困难胜局，时长有效");
            yield return UiClick("ExportRecords");
            Check(Directory.GetFiles(BattleJournal.Current.Folder, "*.csv").Length == 1, "通过战绩页导出逐局 CSV");
            CaptureImage("History.png");
            yield return UiClick("BackFromDifficulty");
        }

        private IEnumerator SaveHealingBinding()
        {
            var current = player;
            Check(input.GetBindingLabel("Gameplay/Heal") == "R", "默认喝药键为 R");
            Check(PlayerReceiver.TryReceiveDamage(60), "模拟损失 60 点生命");
            yield return CombatWait(() => !HitReaction.IsStunned, "受击后恢复行动");
            yield return KeyTap(Key.R);
            var potion = Attacks.Healing;
            yield return CombatWait(() => potion.Active && potion.Elapsed >= 0.77f, "抬手喝药");
            Check(current == player && potion.Remaining == 5 && PlayerReceiver.Health.Current == 40, "生效前未重开、未扣药");
            CaptureImage("Drink.png");
            var elapsed = potion.Elapsed;
            input.SendMessage("OnApplicationFocus", false);
            input.SendMessage("OnApplicationFocus", false);
            Check(Pause.IsPaused && !input.IsGameplayActive && Time.timeScale == 0, "失焦自动暂停并释放操作");
            SetKeys(Key.Escape, Key.Enter);
            yield return UiFrames(12);
            input.SendMessage("OnApplicationFocus", true);
            yield return UiFrames(12);
            SetKeys();
            yield return UiFrames(5);
            Check(Pause.IsPaused && potion.Elapsed == elapsed && potion.Remaining == 5
                && PlayerReceiver.Health.Current == 40, "回焦与旧按键均不恢复，喝药进度冻结");
            CaptureImage("FocusPaused.png");
            yield return UiClick("ResumePractice");
            Check(!Pause.IsPaused && input.IsGameplayActive && Time.timeScale == 1 && !Attacks.IsAttacking,
                "手动继续后恢复原倍率，未误发轻击");
            yield return CombatWait(() => potion.Applied, "药剂生效");
            Check(potion.Used == 1 && potion.TotalRestored == 35 && PlayerReceiver.Health.Current == 75,
                "生效扣一瓶并实际恢复 35 点");
            yield return CombatWait(() => !potion.Active, "喝药完整结束");
            CaptureImage("Healed.png");
            yield return KeyTap(Key.Escape);
            yield return UiClick("OpenSettings");
            yield return UiClick("OpenBindings");
            yield return UiClick("Binding11");
            yield return UiFrames(4);
            yield return KeyTap(Key.J);
            yield return UiClick("ApplyBindings");
            Check(input.GetBindingLabel("Gameplay/Heal") == "J" && PlayerPrefs.HasKey(BindingPreferences.StorageKey),
                "通过暂停设置将喝药改为 J 并保存");
            CaptureImage("Binding.png");
        }

        private IEnumerator VerifyBossApproach()
        {
            var enemy = Enemy;
            var boss = enemy.Approach;
            Check(boss != null && !boss.HasStarted && boss.Elapsed == 0, "首领在出生点等待接战");
            var spawn = enemy.transform.position;
            yield return UiFrames(20);
            Check(enemy.transform.position == spawn && !enemy.IsAttacking && !boss.HasStarted, "警戒圈外不计时、不追击");
            var presentation = enemy.GetComponentInChildren<EnemyAttackPresentation>();
            var graybox = Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-graybox") >= 0;
            Check(presentation && presentation.RigVisible == !graybox,
                graybox ? "首领灰盒对照启用" : "首领全身骨架与双手剑启用");
            Transform hand = null;
            if (!graybox)
            {
                var profile = Resources.Load<BossRigProfile>(BossRigProfile.Resource);
                hand = presentation.Rig.Body.transform.parent.Find(profile.chest + "/" + profile.rightArm);
            }
            var initial = hand ? enemy.transform.InverseTransformPoint(hand.position) : Vector3.zero;
            CaptureImage("BossWaiting.png");

            SetKeys(Key.W);
            yield return CombatWait(() => boss.HasStarted, "实际步行进入首领警戒圈");
            SetKeys();
            var start = boss.StartedAt;
            yield return CombatWait(() => enemy.transform.position.z < spawn.z - 2, "首领转向并接近两米");
            var position = enemy.transform.position;
            CaptureImage("BossApproach.png");
            input.SendMessage("OnApplicationFocus", false);
            var elapsed = boss.Elapsed;
            yield return UiFrames(20);
            Check(Pause.IsPaused && boss.Elapsed == elapsed && enemy.transform.position == position, "失焦冻结接战计时和接近");
            yield return ResumeAfterFocus();
            yield return CombatWait(() => enemy.Phase == AttackPhase.Windup, "到达停步距离后交给近战前摇");
            var stop = enemy.transform.position;
            var gap = Vector3.ProjectOnPlane(stop - player.position, Vector3.up).magnitude;
            Check(Mathf.Abs(gap - 2.24f) < 0.005f && start == boss.StartedAt, "停在内圈，暂停未重启接战");
            yield return VerifyBossCombo(enemy, gap, hand, initial);
            var target = enemy.GetComponent<DamageReceiver>();
            Check(enemy.Tactics?.Difficulty == BossDifficulty.Normal && target.Health.Maximum == 2500,
                "首领试玩采用普通难度和独立生命上限");
            Check(target.TryReceiveDamage(target.Health.Current - 1249), "结算跨越半血的伤害");
            yield return CombatWait(() => enemy.BattlePhase.State == BossPhaseState.Changing
                && enemy.BattlePhase.Progress >= 0.5f, "半血进入觉醒");
            CaptureImage("BossAwakening.png");
            yield return CombatWait(() => enemy.BattlePhase.Second, "觉醒完成");
            Check(target.Health.Current == 1249 && enemy.Posture.Current == enemy.Posture.Maximum,
                "觉醒只恢复架势，跨阈值伤害保留");
            CaptureImage("BossSecond.png");
            yield return ReloadEncounter();
            Check(!Enemy.Approach.HasStarted && Enemy.Approach.Elapsed == 0 && Enemy.transform.position == spawn
                && Enemy.Defense.State == BossDefenseState.None,
                "重开后首领重新待机，计时和位置归零");
        }

        private IEnumerator VerifyBossCombo(EnemyAttackController enemy, float gap, Transform hand, Vector3 initial)
        {
            var stop = enemy.transform.position;
            var facing = enemy.transform.rotation;
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.Sweep && enemy.PhaseProgress >= 0.65f,
                "横断完成侧拉");
            if (enemy.GetComponentInChildren<EnemyAttackPresentation>().RigVisible)
                Check(hand && Vector3.Distance(initial, enemy.transform.InverseTransformPoint(hand.position)) > 0.08f,
                    "横断前摇已驱动右手骨骼");
            else
            {
                var blade = enemy.transform.Find("Visual/AttackPivot/Blade").GetComponent<Renderer>();
                Check(!hand && blade.enabled && !blade.forceRenderingOff && blade.gameObject.activeInHierarchy
                    && Vector3.Angle(blade.transform.forward, enemy.transform.forward) > 60, "横断前摇已侧拉灰盒剑");
            }
            var cue = enemy.GetComponentInChildren<EnemyAttackPresentation>().transform.Find("WindupEdge");
            Check(cue && cue.GetComponent<LineRenderer>().enabled, "横断前摇可见剑锋蓄力");
            CaptureImage("BossStrike.png");
            yield return CombatWait(() => PlayerReceiver.HitCount == 1, "横断实际命中");
            Check(Mathf.Abs(Vector3.Distance(stop, enemy.transform.position) - 0.38f) < 0.005f, "横断跟步 0.38 米");
            var first = enemy.LastHitTime;
            Check(PlayerReceiver.Health.Current == 90, "横断只扣 10 生命");
            yield return null;
            Check(player.Find("CombatFeedback/Spark0").GetComponent<LineRenderer>().enabled, "横断命中后产生接触火花");
            CaptureImage("BossImpact.png");
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.ReturnCut && enemy.Elapsed >= 0.10f,
                "横断接入回锋前摇");
            CaptureImage("BossReturn.png");
            yield return CombatWait(() => PlayerReceiver.HitCount == 2, "回锋独立命中");
            Check(Mathf.Abs(Vector3.Distance(stop, enemy.transform.position) - 0.60f) < 0.005f, "回锋再跟步 0.22 米");
            var interval = enemy.LastHitTime - first;
            Check(PlayerReceiver.Health.Current == 78 && enemy.AttackSequence == 2
                && interval > 0.55 && interval < 0.60, "横断和回锋先扣除 22 生命");
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.Cleave
                && enemy.Phase == AttackPhase.Windup && enemy.PhaseProgress >= 0.65f, "回锋后接裂地");
            CheckRaisedTip(enemy, "裂地");
            CaptureImage("BossCleave.png");
            Check(enemy.AttackSequence == 3 && PlayerReceiver.HitCount == 2, "第三击独立前摇，无提前伤害");
            yield return CombatWait(() => enemy.Phase == AttackPhase.Recovery && enemy.PhaseProgress >= 0.22f,
                "裂地劈下后进入收招");
            CaptureImage("BossRecovery.png");
            yield return CombatWait(() => !enemy.IsAttacking, "三刀完成收招");
            Check(PlayerReceiver.Health.Current == 60 && enemy.AttackSequence == 3
                && Mathf.Abs(Vector3.Distance(stop, enemy.transform.position) - 0.84f) < 0.005f
                && Quaternion.Angle(facing, enemy.transform.rotation) < 0.01f && PlayerReceiver.HitCount == 3,
                "三刀均锁向并停在 1.4 米，合计扣除 40 生命");
            stop = enemy.transform.position;
            var duration = enemy.Approach.Elapsed;
            yield return CombatWait(() => enemy.Defense.IsGuarding, "首组收招后才举剑格挡");
            CaptureImage("BossGuard.png");
            yield return CombatWait(() => enemy.Defense.State == BossDefenseState.Retreat
                && Vector3.Distance(stop, enemy.transform.position) >= 0.75f, "未挡到攻击，沿原方向后撤");
            CaptureImage("BossRetreat.png");
            yield return CombatWait(() => enemy.Defense.State == BossDefenseState.Settle, "后撤停步");
            var retreat = Vector3.Distance(stop, enemy.transform.position);
            Check(Mathf.Abs(retreat - 0.9f) < 0.005f && Quaternion.Angle(facing, enemy.transform.rotation) < 0.01f
                && enemy.AttackSequence == 3, "后撤 0.9 米，未转向或出刀");

            foreach (var strike in new[] { BossStrike.Sweep, BossStrike.ReturnCut })
            {
                yield return CombatWait(() => enemy.CurrentStrike == strike && enemy.Elapsed >= enemy.Timing.Windup - 0.09f,
                    "等待下次弹反窗口 " + strike);
                yield return KeyTap(Key.F);
            }
            yield return CombatWait(() => Attacks.Defense.SuccessfulParries == 2, "两次点按分别弹反横断和回锋");
            CaptureImage("BossParry.png");
            Check(Attacks.Spirit.Current == 60 && enemy.Posture.Current == 210 && PlayerReceiver.HitCount == 3,
                "连续弹反增加 60 战意，削减 40 架势");
            // 紧接连续弹反测试格挡，避免等待下一轮时架势已开始自然恢复。
            yield return VerifyBossCounter(enemy);
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.Sweep, "反击完整收招后重新横断");
            // 收招在 LateUpdate 结束，下一次 Update 已允许接近。只在出刀期间测量锁向和位移。
            stop = enemy.transform.position;
            facing = enemy.transform.rotation;
            var committed = Mathf.Clamp(Vector3.Dot(player.position - stop, enemy.transform.forward) - 1.4f, 0, 0.38f);
            var maxTravel = 0f;
            var maxTurn = 0f;
            var recovery = 0f;
            SetKeys(Key.S);
            for (var frame = 0; frame < 150 && enemy.IsAttacking; frame++)
            {
                if (frame == 32) SetKeys();
                maxTravel = Mathf.Max(maxTravel, Vector3.Distance(enemy.transform.position, stop));
                maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(enemy.transform.rotation, facing));
                if (enemy.Phase == AttackPhase.Recovery) recovery = enemy.PhaseProgress;
                yield return null;
            }
            SetKeys();
            Check(!enemy.IsAttacking && recovery > 0.98f && Mathf.Abs(maxTravel - committed) < 0.005f && maxTurn < 0.01f,
                $"横断落空收招 {recovery:F3}，出刀位移 {maxTravel:F4} 米，转向 {maxTurn:F3} 度");
            Check(enemy.AttackSequence == 7 && PlayerReceiver.HitCount == 4,
                $"退远后累计出刀 {enemy.AttackSequence} 次、命中 {PlayerReceiver.HitCount} 次，未接回锋");
            stop = enemy.transform.position;
            yield return CombatWait(() => enemy.Approach.State == BossApproachState.Approaching
                && Vector3.Distance(enemy.transform.position, stop) > 0.01f, "横断收招后重新接近");
            evidence.checks.Add($"C16c Boss 距离 {gap:F4} 首组收招 {duration:F4} 秒 间隔 {interval:F4} 秒 " +
                $"命中 {PlayerReceiver.HitCount} 弹反 {Attacks.Defense.SuccessfulParries} 后撤 {retreat:F4} 米");
            // 自由移动按 S 会背对敌人。用实际锁定输入重新转身，再验证正面弹反。
            yield return MiddleClick();
            yield return CombatWait(() => targetLock.IsLocked && targetLock.CurrentTarget.gameObject == enemy.gameObject
                && Vector3.Dot(player.forward, (enemy.transform.position - player.position).normalized) > 0.99f,
                "退远后重新锁定并面向首领");
            yield return VerifyBossDelay(enemy);
        }

        private void CheckRaisedTip(EnemyAttackController enemy, string strike)
        {
            var view = enemy.GetComponentInChildren<EnemyAttackPresentation>();
            var edge = view.transform.Find("WindupEdge").GetComponent<LineRenderer>();
            var tip = UnityEngine.Camera.main.WorldToViewportPoint(edge.GetPosition(1));
            Check(edge.enabled && tip.z > 0 && tip.x > 0 && tip.x < 1 && tip.y > 0 && tip.y < 1,
                $"{strike}蓄力时剑尖在画面内，坐标 {tip.x:F3}, {tip.y:F3}");
        }

        private IEnumerator VerifyBossDelay(EnemyAttackController enemy)
        {
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.DelayedCleave
                && enemy.Elapsed >= 0.55f, "重新接近并接入沉锋停剑");
            var hits = PlayerReceiver.HitCount;
            CheckRaisedTip(enemy, "沉锋");
            CaptureImage("BossDelayed.png");
            Check(hits == 6 && enemy.AttackSequence == 10 && enemy.Phase == AttackPhase.Windup,
                "沉锋停剑期间未提前扣血");
            yield return CombatWait(() => enemy.Elapsed >= enemy.Timing.Windup - 0.09f, "沉锋发力前点按防御");
            yield return KeyTap(Key.F);
            yield return CombatWait(() => Attacks.Defense.SuccessfulParries == 3, "沉锋可以弹反");
            yield return CombatWait(() => !enemy.IsAttacking, "沉锋完成长收招");
            Check(PlayerReceiver.HitCount == hits && enemy.AttackSequence == 10 && PlayerReceiver.Health.Current == 26,
                "三段封顶，弹反沉锋保留生命");
            evidence.checks.Add($"C16c Branch 裂地 18 沉锋弹反 总出刀 {enemy.AttackSequence} 命中 {hits} " +
                $"生命 {PlayerReceiver.Health.Current:F1} 战意 {Attacks.Spirit.Current:F1}");
        }

        private IEnumerator VerifyBossCounter(EnemyAttackController enemy)
        {
            yield return CombatWait(() => enemy.Defense.IsGuarding, "双弹反后首领完整收招并进入格挡窗口");
            var receiver = enemy.GetComponent<DamageReceiver>();
            var posture = enemy.Posture.Current;
            var spirit = Attacks.Spirit.Current;
            var hp = PlayerReceiver.Health.Current;
            var sequence = enemy.AttackSequence;
            yield return AttackClick(MouseButton.Left);
            yield return CombatWait(() => enemy.Defense.State == BossDefenseState.Recoil, "轻一撞上正面格挡，首领受力");
            var gain = Attacks.Spirit.Current - spirit;
            var loss = posture - enemy.Posture.Current;
            Check(gain == 5 && loss == 5 && receiver.HitCount == 0 && enemy.AttackSequence == sequence,
                "格挡只给半额战意和一次削势，双方尚未扣血");
            yield return CombatWait(() => enemy.CurrentStrike == BossStrike.Counter && enemy.Elapsed >= 0.20f,
                "受力后反击有独立前摇");
            CaptureImage("BossCounter.png");
            Check(enemy.Phase == AttackPhase.Windup && PlayerReceiver.Health.Current == hp, "反击前摇尚未生效");
            // 前两刀加上玩家自己的跟步已经进入贴身区，主动拉开，下一轮才能验证横断落空。
            yield return CombatWait(() => enemy.Phase == AttackPhase.Recovery && !HitReaction.IsStunned, "反击后恢复行动");
            SetKeys(Key.S);
            yield return UiFrames(13);
            SetKeys();
            yield return CombatWait(() => !enemy.IsAttacking, "反击完整收招");
            var damage = hp - PlayerReceiver.Health.Current;
            Check(damage == 12 && enemy.AttackSequence == sequence + 1 && enemy.Defense.State == BossDefenseState.None
                && receiver.HitCount == 0 && Attacks.Spirit.Current == spirit + gain, "只反击一次，未接回锋或重复给战意");
            evidence.checks.Add($"C16c Guard 战意 +{gain:F1} 架势 -{loss:F1} 反击伤害 {damage:F1} 总出刀 {enemy.AttackSequence}");
        }

        private IEnumerator VerifyHealingRelaunch()
        {
            var current = player;
            Enemy.enabled = false;
            Check(input.GetBindingLabel("Gameplay/Heal") == "J", "新进程已载入喝药键 J");
            Check(PlayerReceiver.TryReceiveDamage(12), "模拟损失 12 点生命");
            yield return CombatWait(() => !HitReaction.IsStunned, "受击后恢复行动");
            yield return KeyTap(Key.R);
            Check(player == current && !Attacks.Healing.Active && PlayerReceiver.Health.Current == 88,
                "旧键 R 不喝药也不重开");
            yield return KeyTap(Key.J);
            yield return CombatWait(() => Attacks.Healing.Applied, "改键后喝药生效");
            Check(Attacks.Healing.TotalRestored == 12 && PlayerReceiver.Health.Current == 100
                && Attacks.Healing.Remaining == 4, "跨进程改键保留，按实际缺口恢复");
            yield return UiFrames(2);
            CaptureImage("Rebound.png");
            yield return KeyTap(Key.Escape);
            yield return UiClick("OpenSettings");
            yield return UiClick("OpenBindings");
            yield return UiClick("BindingDefaults");
            yield return UiClick("ApplyBindings");
            Check(!PlayerPrefs.HasKey(BindingPreferences.StorageKey) && input.GetBindingLabel("Gameplay/Heal") == "R",
                "恢复默认喝药键并清除独立验证存档");
        }

        private PlayerAttackPresentation Appearance => player.Find("Visual").GetComponent<PlayerAttackPresentation>();

        private void RecordPose(string name, int start)
        {
            var target = Enemy.GetComponent<DamageReceiver>();
            var p = player.position;
            evidence.checks.Add($"C16c {name} 帧 {Time.frameCount - start} {Attacks.Phase} {Attacks.Elapsed:F4} " +
                $"位置 {p.x:F4},{p.y:F4},{p.z:F4} 命中 {target.HitCount} 伤害 {target.TotalDamage:F3} " +
                $"架势 {Enemy.Posture.Current:F3} 体力 {Attacks.Stamina.Current:F3} 战意 {Attacks.Spirit.Current:F3} " +
                $"受击 {PlayerReceiver.HitCount} 硬直 {HitReaction.IsStunned}");
            CaptureImage(name + ".png");
        }

        private IEnumerator EnterReady()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return CombatWait(() => Attacks.Stance.Ready, "轻击后组合输入完成纳刀");
            yield return null;
            Check(!Appearance.RigVisible || Appearance.Rig.Docked, "纳刀完成后检查入鞘");
        }

        private IEnumerator ValidateDrawRound()
        {
            var start = Time.frameCount;
            yield return EnterReady();
            RecordPose("Ready", start);
            yield return AttackClick(MouseButton.Left);
            yield return CombatWait(() => Attacks.Phase == AttackPhase.Active && Attacks.PhaseProgress >= 0.68f, "拔刀有效段");
            Check(Attacks.CurrentKind == AttackKind.DrawSlash, "纳刀后左键发动拔刀斩");
            RecordPose("Draw", start);
            yield return CombatWait(() => !Attacks.IsAttacking, "拔刀结束");
            var target = Enemy.GetComponent<DamageReceiver>();
            Check(target.HitCount == 2 && target.TotalDamage == 37 && Attacks.Spirit.Current == 115, "首刀与拔刀各一次，拔刀获得 15 战意");
            yield return AttackClick(MouseButton.Left);
            Check(Attacks.IsAttacking && PlayerReceiver.TryReceiveMeleeDamage(10, player.position + player.forward * 2),
                "前摇中收到正面近战攻击");
            yield return null;
            Check(HitReaction.IsStunned && !Attacks.IsAttacking && PlayerReceiver.TotalDamage == 10, "受击中断首刀");
            RecordPose("Interrupt", start);
            yield return CombatWait(() => !HitReaction.IsStunned, "受击恢复");
            Check(!Appearance.RigVisible || !Appearance.Rig.Docked, "中断后武器已复位");
        }

        private IEnumerator ValidateIaiRound(int level)
        {
            yield return EnterReady();
            var target = Enemy.GetComponent<DamageReceiver>();
            target.Health.ResetForEncounter();
            var before = Attacks.Spirit.Current;
            if (level > 0)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return CombatWait(() => Attacks.Iai.ChargeLevel == level, $"蓄势至 {level} 阶");
                Check(Attacks.Stance.Ready && Attacks.Spirit.Current == before, "按住不预扣战意");
                yield return UiFrames(2);
                CaptureImage($"Charge{level}.png");
            }

            Enemy.enabled = true;
            yield return CombatWait(() => Enemy.Phase == AttackPhase.Windup && Enemy.Elapsed >= Enemy.Timing.Windup - 0.095f,
                "等待中央敌人前摇末段");
            var start = Time.frameCount;
            if (level == 0) yield return AttackClick(MouseButton.Right);
            else InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return CombatWait(() => Attacks.Iai.Succeeded, $"{level} 阶居合识破真实敌人来击");
            var expected = level == 0 ? before + 50 : before - level * 100;
            Check(Attacks.Iai.Level == level && Attacks.Iai.Spent == level * 100 && Attacks.Spirit.Current == expected,
                $"普通识破回充或按阶扣费，剩余 {expected} 战意");
            yield return CombatWait(() => Attacks.Phase == AttackPhase.Active && Attacks.PhaseProgress >= 0.72f, "居合挥刀");
            RecordPose(level switch { 0 => "NormalIai", 1 => "Flash", 2 => "Cross", _ => "Trace" }, start);
            if (level == 3)
            {
                yield return CombatWait(() => Attacks.Phase == AttackPhase.Recovery && Attacks.PhaseProgress >= 0.66f, "无痕收势");
                Check(!Attacks.Stance.Active && (!Appearance.RigVisible || Appearance.Rig.Docked), "收刀动作不授予新派生");
                CaptureImage("TraceReturn.png");
            }
            yield return CombatWait(() => !Attacks.IsAttacking, "居合完整收招");
            var damage = level switch { 0 => 18, 1 => 40, 2 => 85, _ => 150 };
            var posture = level switch { 0 => 12, 1 => 30, 2 => 65, _ => 100 };
            Check(target.HitCount == 1 && target.TotalDamage == damage && Enemy.Posture.Current == Enemy.Posture.Maximum - posture,
                $"居合只结算一次，伤害 {damage}，削架势 {posture}");
            Check(PlayerReceiver.HitCount == 0 && !Attacks.Iai.Protected, "来击被化解，收招后保护已结束");
            Enemy.enabled = false;
        }

        private IEnumerator ValidateRigMovement()
        {
            Teleport(new Vector3(-4, 0, -6));
            var start = Time.frameCount;
            SetKeys(Key.W, Key.LeftCtrl);
            // 先等加速完成，再按 5.5 米/秒核对连续 12 帧的水平位移。
            yield return CombatWait(() => Mathf.Abs(motor.PlanarVelocity.magnitude - 5.5f) < 0.001f, "奔跑达到匀速");
            var origin = player.position;
            for (var i = 0; i < 12; i++) yield return null;
            var distance = Vector3.ProjectOnPlane(player.position - origin, Vector3.up).magnitude;
            Check(Mathf.Abs(distance - 1.1f) < 0.01f, $"奔跑匀速 12 帧前进 {distance:F4} 米");
            RecordPose("Run", start);
            SetKeys(Key.W, Key.LeftShift);
            for (var i = 0; i < 4; i++) yield return null;
            Check(Dodge.IsDodging, "奔跑后闪避");
            RecordPose("Dodge", start);
            SetKeys();
            yield return CombatWait(() => !Dodge.IsDodging, "闪避结束");
        }

        private IEnumerator FinishDefaultKatanaCombo()
        {
            // 接着默认配置的首刀，验证独立包内四段实际命中和资源结算。
            var costs = new[] { 8, 8, 11, 15 };
            Check(Attacks.Stamina.Current == 100 - costs[0], "首刀消耗 8 点体力");
            for (var index = 1; index < 4; index++)
            {
                var before = Attacks.Stamina.Current;
                yield return AttackClick(MouseButton.Left);
                Check(Attacks.CurrentAttackIndex == index, $"实际发动第 {index + 1} 刀");
                Check(Attacks.Stamina.Current == before - costs[index], $"第 {index + 1} 刀消耗 {costs[index]} 点体力");
                yield return CombatWait(() => Attacks.Phase == AttackPhase.Active && Attacks.PhaseProgress >= 0.26f,
                    $"第 {index + 1} 刀生效");
                CaptureImage($"Light{index + 1}.png");
                yield return CombatWait(() => !Attacks.IsAttacking, $"第 {index + 1} 刀结束");
            }
            var target = Enemy.GetComponent<DamageReceiver>();
            Check(target.HitCount == 4 && target.TotalDamage == 66, "四刀共命中 4 次并扣除 66 生命");
            Check(Enemy.Posture.Current == 207, "四刀合计削减 43 架势");
            Check(Attacks.Spirit.Current == 60 && Attacks.Combo.NextIndex == 0, "四刀积累 60 战意且连段终止");
        }

        private IEnumerator CheckConfigRound(float damage, float distance, float enemyDamage, bool fallback, double spirit)
        {
            var graybox = Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-graybox") >= 0;
            Check(Attacks.Healing.Remaining == (damage == 17 ? 2 : 5) && Attacks.Healing.TotalRestored == 0,
                "药剂库存与本局配置一致，实际恢复量已清空");
            Check(Appearance.RigVisible == !graybox && (graybox || Appearance.Rig.Body.enabled && Appearance.Rig.Body.gameObject.activeInHierarchy)
                && Appearance.transform.Find("WeaponPivot/Blade").GetComponent<Renderer>().forceRenderingOff == !graybox,
                graybox ? "灰盒模式" : "骨架模式");
            var target = Enemy.GetComponent<DamageReceiver>();
            Check(Attacks.UsedConfigFallback == fallback && Dodge.Distance == distance && Enemy.Damage == enemyDamage,
                $"版本 {Attacks.ConfigVersion}，回退 {fallback}，闪避 {Dodge.Distance} 米，敌人伤害 {Enemy.Damage}");
            // 隔离反击，保留实际轻击输入、碰撞与扣血路径。
            Enemy.enabled = false;
            Check(Attacks.LightAttackCount == 4 && Attacks.Spirit.Current == 0, "四刀引用完整，开局战意为空");
            Teleport(new Vector3(0, 0, 3.6f));
            var start = Time.frameCount;
            yield return AttackClick(MouseButton.Left);
            if (damage == 10 && !fallback)
            {
                yield return CombatWait(() => Attacks.Phase == AttackPhase.Active && Attacks.PhaseProgress >= 0.26f, "默认首刀生效");
                CaptureImage("Light1.png");
            }
            else if (damage == 17 && !fallback)
            {
                yield return CombatWait(() => Attacks.Phase == AttackPhase.Active && Attacks.PhaseProgress >= 0.55f, "首刀有效段");
                RecordPose("Cut", start);
            }
            yield return CombatWait(() => !Attacks.IsAttacking, "首刀结束");
            Check(target.HitCount == 1 && target.TotalDamage == damage, $"首刀实际命中一次，累计伤害 {target.TotalDamage}");
            Check(Attacks.Spirit.Current == spirit, $"首刀命中战意 {Attacks.Spirit.Current}");
        }
    }
}
#endif
