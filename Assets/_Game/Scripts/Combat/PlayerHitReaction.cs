using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DefaultExecutionOrder(-70)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DamageReceiver), typeof(PlayerAttackController), typeof(PlayerMotor))]
    public sealed class PlayerHitReaction : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float stunDuration = 0.3f;
        private DamageReceiver receiver;
        private PlayerMotor motor;
        private PlayerInputReader input;
        private float stunUntil;
        private float guardBreakUntil;
        private Vector3 push;
        private float pushElapsed;
        public bool IsGuardBroken => IsStunned && Time.time < guardBreakUntil;

        public float StunDuration => stunDuration;
        public float Remaining => Mathf.Max(0, stunUntil - Time.time);
        public bool IsStunned => isActiveAndEnabled && receiver.Health.IsAlive && Remaining > 0;
        internal bool CanReact => isActiveAndEnabled && receiver.Health.IsAlive && input.IsGameplayActive;

        private void Awake()
        {
            receiver = GetComponent<DamageReceiver>();
            motor = GetComponent<PlayerMotor>();
            input = GetComponent<PlayerInputReader>();
        }

        private void OnEnable()
        {
            receiver.Interrupted += React;
            receiver.Health.Died += Clear;
            receiver.Health.Reset += Clear;
            input.GameplayDeactivated += Clear;
        }

        private void React()
        {
            if (!CanReact)
            {
                Clear();
                return;
            }
            // 重复受击从当前时刻刷新，不累加时长；不封锁整个输入，避免停掉敌人和镜头。
            push = Vector3.zero;
            stunUntil = Mathf.Max(stunUntil, Time.time + stunDuration);
            motor.StopPlanarMotion();
        }

        internal void ApplyGuardBreak(float duration)
        {
            if (!CanReact) return;
            guardBreakUntil = stunUntil = Time.time + duration;
        }

        internal void Push(Vector3 displacement)
        {
            if (!CanReact) return;
            push = displacement;
            pushElapsed = 0;
        }

        // 受击期间逐步衰减，位移仍由 PlayerMotor 的一次胶囊移动处理。
        internal Vector3 ConsumePush(float delta)
        {
            if (push == Vector3.zero) return Vector3.zero;
            var a = Mathf.Clamp01(pushElapsed / stunDuration);
            pushElapsed += delta;
            var b = Mathf.Clamp01(pushElapsed / stunDuration);
            var step = push * ((1 - a) * (1 - a) - (1 - b) * (1 - b));
            if (b >= 1) push = Vector3.zero;
            return step;
        }

        private void Clear()
        {
            stunUntil = 0;
            guardBreakUntil = 0;
            push = Vector3.zero;
        }

        private void OnDisable()
        {
            if (receiver != null)
            {
                receiver.Interrupted -= React;
                receiver.Health.Died -= Clear;
                receiver.Health.Reset -= Clear;
            }
            if (input != null)
                input.GameplayDeactivated -= Clear;
            Clear();
        }

        private void OnValidate() => stunDuration = Mathf.Max(0.01f, stunDuration);
    }
}
