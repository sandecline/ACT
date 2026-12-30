using System;

namespace UnityARPG.Combat
{
    // 连段进度独立于当前动作；正常收招保留短时进度，明确中断时再重置。
    public sealed class ComboContext
    {
        public int NextIndex { get; private set; }
        public float Remaining { get; private set; }
        public double ExpiresAt { get; private set; }
        public bool DodgePreservationUsed { get; private set; }
        public bool ParryContinuation { get; private set; }
        public bool PursuitUsed { get; private set; }
        internal event Action ContinuationOffered;
        internal event Action ContinuationTaken;
        private int pursuitIndex;

        public int BeginNext(int attackCount)
        {
            if (attackCount <= 0 || NextIndex >= attackCount)
                throw new ArgumentOutOfRangeException(nameof(attackCount));
            var index = NextIndex;
            if (index > 0 && (DodgePreservationUsed || ParryContinuation)) ContinuationTaken?.Invoke();
            NextIndex = index + 1 < attackCount ? index + 1 : 0;
            Remaining = 0;
            ExpiresAt = 0;
            DodgePreservationUsed = false;
            ParryContinuation = false;
            PursuitUsed = false;
            pursuitIndex = 0;
            return index;
        }

        // 暂存发动时仍有效的下一刀。只有本次追风斩造成实际伤害才能归还。
        internal void BeginPursuit()
        {
            var index = NextIndex;
            Reset();
            pursuitIndex = index;
        }

        internal void ConfirmPursuit(DefenseResult result)
        {
            if (pursuitIndex == 0 || result is not (DefenseResult.Unprotected or DefenseResult.GuardBroken)) return;
            NextIndex = pursuitIndex;
            pursuitIndex = 0;
            PursuitUsed = DodgePreservationUsed = true;
        }

        public void OpenContinuation(float duration, double now, float dodgeDuration = 0)
        {
            var natural = float.IsFinite(duration) ? Math.Max(0, duration) : 0;
            var preserved = float.IsFinite(dodgeDuration) ? Math.Max(0, dodgeDuration) : 0;
            // 合法取消直接打开本次期限，避免自然期限设为 0 时提前丢失新轻击的进度。
            if (PursuitUsed) preserved = 0;
            Remaining = NextIndex > 0 ? Math.Max(natural, preserved) : 0;
            var alreadyOffered = DodgePreservationUsed || ParryContinuation;
            DodgePreservationUsed = PursuitUsed || (NextIndex > 0 && preserved > 0);
            if (Remaining > 0 && DodgePreservationUsed && !alreadyOffered) ContinuationOffered?.Invoke();
            ParryContinuation = false;
            ExpiresAt = now + Remaining;
            if (Remaining <= 0)
                Reset();
        }

        // 截止点由外部游戏时钟提供，闪避、等待或帧率变化都不会暂停或刷新它。
        public void Tick(double now)
        {
            Remaining = (float)Math.Max(0, ExpiresAt - now);
            if (Remaining <= 0)
                Reset();
        }

        public bool TryPreserveThroughDodge(float duration, double now)
        {
            Tick(now);
            if (NextIndex == 0 || DodgePreservationUsed || !float.IsFinite(duration) || duration <= 0)
                return false;
            ExpiresAt = Math.Max(ExpiresAt, now + duration);
            Remaining = (float)(ExpiresAt - now);
            DodgePreservationUsed = true;
            if (!ParryContinuation) ContinuationOffered?.Invoke();
            return true;
        }

        internal void RefreshAfterParry(float duration, double now)
        {
            Tick(now);
            if (NextIndex == 0 || duration <= 0) return;
            // 只延长仍有效的下一刀，不返还已经用过的闪避保留机会。
            ExpiresAt = Math.Max(ExpiresAt, now + duration);
            Remaining = (float)(ExpiresAt - now);
            if (!DodgePreservationUsed && !ParryContinuation) ContinuationOffered?.Invoke();
            ParryContinuation = true;
        }

        public void Reset()
        {
            pursuitIndex = 0;
            PursuitUsed = false;
            NextIndex = 0;
            Remaining = 0;
            ExpiresAt = 0;
            DodgePreservationUsed = false;
            ParryContinuation = false;
        }
    }
}
