using UnityARPG.Input;

namespace UnityARPG.Combat
{
    public enum ActionBlockReason
    {
        None, Disabled, Inactive, Stunned, MovementUnavailable, AlreadyDodging, Airborne, Cooldown, AttackLocked, Exhausted
    }

    // 每帧只选一个主动作，阶段推进和位移仍由各自动作组件负责。
    internal static class PlayerActionRules
    {
        internal static ActionBlockReason ControlBlock(PlayerInputReader input, PlayerHitReaction reaction)
        {
            if (!input.IsGameplayActive) return ActionBlockReason.Inactive;
            if (reaction != null && reaction.IsStunned) return ActionBlockReason.Stunned;
            return ActionBlockReason.None;
        }

        internal static bool TryStartDodge(PlayerDodgeController dodge)
        {
            return dodge != null && dodge.isActiveAndEnabled && dodge.TryConsumeRequest();
        }

        // 闪避优先级只对能实际发动的请求生效，拒绝后继续处理同帧的攻击键。
        internal static AttackRequest ResolveAttackOrStartDodge(PlayerInputReader input, PlayerAttackController attacks,
            PlayerDodgeController dodge, AttackChordResolver chords)
        {
            var dodging = (dodge != null && dodge.IsDodging) || TryStartDodge(dodge);
            var guarding = attacks.UpdateDefense(!dodging);
            if (dodging || guarding || attacks.IsCharging || attacks.Stance.Queued)
            {
                chords.Clear();
                return default;
            }
            return chords.Resolve(input, attacks);
        }

        // 轻击终结段不能缓存新一轮轻击，但仍允许识别组合。
        internal static bool CanBuffer(AttackKind kind, PlayerAttackController attacks) =>
            kind == AttackKind.Heavy || (kind == AttackKind.Light
                && (attacks.CurrentKind != AttackKind.Light || attacks.Combo.NextIndex > 0));
    }
}
