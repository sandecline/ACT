using System;
using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 派生动作决定窗口何时开放。识别成功就消费双键，费用与执行结果由接收方处理。
    public interface IAttackChordHandler
    {
        bool IsWindowOpen { get; }
        void OnAttackChord();
    }

    internal readonly struct AttackRequest
    {
        public AttackKind Kind { get; }
        public float Delay { get; }
        public AttackKind FollowUp { get; }

        public AttackRequest(AttackKind kind, float delay = 0, AttackKind followUp = AttackKind.None)
        {
            Kind = kind;
            Delay = delay;
            FollowUp = followUp;
        }
    }

    // 只暂存等待组合的首键，与已提交攻击的单槽缓存和连段期限分开。
    internal sealed class AttackChordResolver
    {
        private AttackKind first;
        private double pressedAt;
        private double startedAt;
        private int bindingRevision;
        public bool IsPending => first != AttackKind.None;

        public void Clear() => first = AttackKind.None;

        public AttackRequest Resolve(PlayerInputReader input, PlayerAttackController attacks)
        {
            if (IsPending && bindingRevision != input.BindingRevision)
                Clear();

            var light = input.LightAttackPressed;
            var heavy = input.HeavyAttackPressed && attacks.HeavyDefinition != null;
            if (!IsPending && !light && !heavy)
                return default;

            var handler = attacks.ChordHandler;
            var open = handler != null && handler.IsWindowOpen && attacks.HeavyDefinition != null;
            if (!IsPending && !open)
                return new AttackRequest(heavy ? AttackKind.Heavy : AttackKind.Light);

            var sheathe = open && attacks.SheatheInput;
            // 允许按住起手轻击再补重击。重新点下的两键仍按事件时间判断，不能把旧重击当作组合。
            if (sheathe && heavy && !light && attacks.OriginalLightHeld)
            {
                Commit(input, attacks, handler);
                return default;
            }
            var tolerance = attacks.CurrentChordWindowMs;
            var window = tolerance / 1000.0;
            if (!IsPending)
            {
                first = light && (!heavy || input.LightPressedAt <= input.HeavyPressedAt)
                    ? AttackKind.Light : AttackKind.Heavy;
                pressedAt = first == AttackKind.Light ? input.LightPressedAt : input.HeavyPressedAt;
                startedAt = Time.timeAsDouble;
                bindingRevision = input.BindingRevision;
            }

            var lightFirst = first == AttackKind.Light;
            var otherPressed = lightFirst ? heavy : light;
            var otherTime = lightFirst ? input.HeavyPressedAt : input.LightPressedAt;
            var held = lightFirst ? input.LightAttackHeld : input.HeavyAttackHeld;
            var releasedAt = lightFirst ? input.LightReleasedAt : input.HeavyReleasedAt;
            // 先检查事件时刻再检查当前时刻，低帧率下一批事件可能跨过整个容差。
            // 输入系统会转换设备时钟基准，按微秒比较以消除边界处的浮点误差。
            var gap = Math.Round((otherTime - pressedAt) * 1000000);
            if (open && otherPressed && gap >= 0 && gap <= tolerance * 1000.0
                && (held || releasedAt >= otherTime))
            {
                Commit(input, attacks, handler);
                return default;
            }

            // 设备时刻只比较两次按下；等待、蓄力补偿和缓存扣时共用对局时钟。
            var waited = Time.timeAsDouble - startedAt;
            var completing = attacks.IsAttacking && attacks.Elapsed + Time.deltaTime >= attacks.Timing.Duration;
            // 轻击收招后仍有纳刀窗口，两次按下允许分布在收招前后相邻帧。
            if (open && (!completing || sheathe)
                && held && !otherPressed && waited < window)
                return default;

            var followUp = otherPressed ? (lightFirst ? AttackKind.Heavy : AttackKind.Light) : AttackKind.None;
            var single = new AttackRequest(first, (float)waited, followUp);
            Clear();
            return single;
        }

        private void Commit(PlayerInputReader input, PlayerAttackController attacks, IAttackChordHandler handler)
        {
            Clear();
            input.ConsumeAttackChord();
            attacks.CommitChord(handler);
        }
    }
}
