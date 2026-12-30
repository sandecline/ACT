#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        [Serializable]
        private sealed class CombatSample
        {
            public int requestedFps, frames, hits;
            public double realSeconds, measuredFps, comboGameSeconds, chargeGameSeconds;
            public float damage, maximumFrameMilliseconds;
        }

        private CombatSample activeCombatSample;

        private void Update()
        {
            if (activeCombatSample != null)
            {
                activeCombatSample.frames++;
                activeCombatSample.maximumFrameMilliseconds = Mathf.Max(activeCombatSample.maximumFrameMilliseconds,
                    Time.unscaledDeltaTime * 1000);
            }
            if (activeEncounterSample != null)
            {
                activeEncounterSample.frames++;
                activeEncounterSample.maximumFrameMilliseconds = Mathf.Max(activeEncounterSample.maximumFrameMilliseconds,
                    Time.unscaledDeltaTime * 1000);
            }
        }

        private IEnumerator ValidateCombat()
        {
            var attacks = player.GetComponent<PlayerAttackController>();
            var receiver = GameObject.Find("TargetCenter").GetComponent<DamageReceiver>();
            Check(attacks != null && attacks.LightAttackCount == 4 && attacks.HeavyDefinition != null
                && attacks.ChargedHeavyDefinition != null, "独立程序包含四段轻击、普通与强化重击引用");

            foreach (var rate in new[] { 30, 60, 120 })
            {
                player.GetComponent<ActorHealth>().ResetForEncounter();
                receiver.Health.ResetForEncounter();
                Application.targetFrameRate = rate;
                SetKeys();
                InputSystem.QueueStateEvent(mouse, new MouseState());
                Teleport(new Vector3(0, 0, 3.6f));
                yield return new WaitForSecondsRealtime(0.6f);
                var initialHits = receiver.HitCount;
                var initialDamage = receiver.TotalDamage;
                var sample = new CombatSample { requestedFps = rate };
                activeCombatSample = sample;
                var realStart = Time.realtimeSinceStartupAsDouble;
                var comboStart = Time.timeAsDouble;

                yield return AttackClick(MouseButton.Left);
                for (var next = 1; next < 4; next++)
                {
                    yield return CombatWait(() => attacks.Phase == AttackPhase.Recovery
                        && attacks.Elapsed >= attacks.Timing.Duration - 0.12f, "轻击进入收招缓存窗口");
                    yield return AttackClick(MouseButton.Left);
                    var expectedIndex = next;
                    yield return CombatWait(() => attacks.CurrentKind == AttackKind.Light
                        && attacks.CurrentAttackIndex == expectedIndex, $"轻击续段 {next + 1}");
                }
                yield return CombatWait(() => !attacks.IsAttacking, "四段轻击结束");
                sample.comboGameSeconds = Time.timeAsDouble - comboStart;
                Check(receiver.HitCount - initialHits == 4 && Mathf.Abs(receiver.TotalDamage - initialDamage - 66) < 0.001f,
                    $"{rate} FPS 请求下四段轻击共 4 次、66 点");

                yield return AttackClick(MouseButton.Right);
                Check(attacks.CurrentKind == AttackKind.Heavy && !attacks.IsCharging, "短按松开为普通重击");
                yield return CombatWait(() => !attacks.IsAttacking, "普通重击结束");
                Check(receiver.HitCount - initialHits == 5 && Mathf.Abs(receiver.TotalDamage - initialDamage - 88) < 0.001f,
                    $"{rate} FPS 请求下普通重击增加 1 次、22 点");

                // 六次攻击合计超过靶子生命上限，保留前五击实测值，满血后单独测强化突刺。
                sample.hits = receiver.HitCount - initialHits;
                sample.damage = receiver.TotalDamage - initialDamage;
                receiver.Health.ResetForEncounter();
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return CombatWait(() => attacks.IsCharging, "按住进入蓄力");
                var chargeStart = Time.timeAsDouble - attacks.ChargeElapsed;
                yield return CombatWait(() => attacks.CurrentKind == AttackKind.ChargedHeavy, "蓄满自动强化");
                sample.chargeGameSeconds = Time.timeAsDouble - chargeStart;
                Check(input.HeavyAttackHeld && !attacks.IsCharging, "仍按住右键时自动进入强化突刺");
                Check(Math.Abs(sample.chargeGameSeconds - attacks.FullChargeDuration)
                    <= Math.Max(0.1, sample.maximumFrameMilliseconds * 0.002), $"{rate} FPS 请求下蓄力阈值符合帧采样容差");
                yield return CombatWait(() => !attacks.IsAttacking, "强化突刺结束");
                yield return new WaitForSecondsRealtime(0.4f);
                Check(!attacks.IsAttacking && receiver.HitCount == 1, "自动强化后继续按住不连发");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return new WaitForSecondsRealtime(0.2f);
                Check(!attacks.IsAttacking && receiver.HitCount == 1, "自动强化后松开不补发");
                sample.hits += receiver.HitCount;
                sample.damage += receiver.TotalDamage;
                Check(sample.hits == 6 && Mathf.Abs(sample.damage - 124) < 0.001f,
                    $"{rate} FPS 请求下四轻击加普通及强化重击共 6 次、124 点");
                sample.realSeconds = Time.realtimeSinceStartupAsDouble - realStart;
                sample.measuredFps = sample.frames / sample.realSeconds;
                activeCombatSample = null;
                evidence.combatSamples.Add(sample);
            }

            Application.targetFrameRate = 60;
            player.GetComponent<ActorHealth>().ResetForEncounter();
            receiver.Health.ResetForEncounter();
            // 截图读回与编码不计入帧率样本；用正常鼠标视角输入避免角色挡住武器。
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(600, 0));
            yield return new WaitForSecondsRealtime(0.3f);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return CombatWait(() => attacks.IsCharging, "截图前进入蓄力");
            yield return CombatWait(() => attacks.CurrentKind == AttackKind.ChargedHeavy, "截图前自动强化");
            yield return CombatWait(() => attacks.Elapsed >= attacks.Timing.Windup
                + attacks.Timing.Active * 0.45f, "强化突刺进入截图时刻");
            Check(attacks.CurrentKind == AttackKind.ChargedHeavy && attacks.Phase == AttackPhase.Active,
                "截图采集于强化突刺生效阶段");
            CaptureImage("ChargedThrust.png");
            yield return CombatWait(() => !attacks.IsAttacking, "截图攻击结束");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            yield return null;
            var hitsBeforeFocusLoss = receiver.HitCount;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return CombatWait(() => attacks.IsCharging, "焦点检查前开始蓄力");
            input.SendMessage("OnApplicationFocus", false);
            Check(!attacks.IsAttacking && attacks.BufferedAttack == AttackKind.None, "独立程序失焦取消蓄力与缓存");
            yield return ResumeAfterFocus();
            yield return new WaitForSecondsRealtime(0.9f);
            Check(!attacks.IsAttacking && receiver.HitCount == hitsBeforeFocusLoss, "捕获与释放不补发蓄力攻击");
            yield return AttackClick(MouseButton.Left);
            yield return CombatWait(() => !attacks.IsAttacking, "恢复后新输入完成攻击");
            Check(receiver.HitCount == hitsBeforeFocusLoss + 1, "恢复后新输入仍可正常命中");
            evidence.combatValidated = true;
        }

        private IEnumerator AttackClick(MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private IEnumerator CombatWait(Func<bool> condition, string description)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Check(condition(), description);
        }
    }
}
#endif
