using UnityEngine;

namespace UnityARPG.Combat
{
    // 一次出招共用同一组时间边界，避免判定、表现和取消各自计算。
    public readonly struct AttackTiming
    {
        public float Windup { get; }
        public float Active { get; }
        public float Recovery { get; }
        public bool DodgeCancelEnabled { get; }
        public float DodgeCancelRecoveryStart { get; }
        public float ActiveEnd => Windup + Active;
        public float Duration => ActiveEnd + Recovery;
        public float DodgeCancelStartTime => ActiveEnd + Recovery * DodgeCancelRecoveryStart;

        internal AttackTiming(float windup, float active, float recovery, bool enabled, float cancelStart)
        {
            Windup = windup;
            Active = active;
            Recovery = recovery;
            DodgeCancelEnabled = enabled;
            DodgeCancelRecoveryStart = cancelStart;
        }

        public bool IsDodgeCancelWindow(float elapsed) => DodgeCancelEnabled
            && elapsed >= DodgeCancelStartTime && elapsed < Duration;
    }

    [CreateAssetMenu(menuName = "UnityARPG/Combat/Attack Definition")]
    public sealed class AttackDefinition : ScriptableObject
    {
        [SerializeField, Min(0.01f)] private float windup = 0.18f;
        [SerializeField, Min(0.01f)] private float active = 0.12f;
        [SerializeField, Min(0.01f)] private float recovery = 0.3f;
        [SerializeField, Min(0)] private float damage = 10;
        [SerializeField] private Vector3 hitCenter = new(0, 1, 1.1f);
        [SerializeField] private Vector3 hitHalfExtents = new(0.85f, 0.65f, 0.6f);
        [SerializeField] private bool dodgeCancelEnabled;
        [SerializeField, Range(0, 1)] private float dodgeCancelRecoveryStart = 0.5f;
        // 安装工具用此标记区分首次接入与用户后来主动关闭窗口的情况。
        [SerializeField, HideInInspector] private bool dodgeCancelConfigured;

        public float Windup => windup;
        public float Active => active;
        public float Recovery => recovery;
        public AttackTiming Timing => new(windup, active, recovery, dodgeCancelEnabled, DodgeCancelRecoveryStart);
        public float Duration => Timing.Duration;
        public float Damage => damage;
        public Vector3 HitCenter => hitCenter;
        public Vector3 HitHalfExtents => hitHalfExtents;
        public bool DodgeCancelEnabled => dodgeCancelEnabled;
        public float DodgeCancelRecoveryStart => Mathf.Clamp01(float.IsFinite(dodgeCancelRecoveryStart)
            ? dodgeCancelRecoveryStart : 0.5f);
        public float DodgeCancelStartTime => Timing.DodgeCancelStartTime;

        public bool IsDodgeCancelWindow(float attackElapsed) => Timing.IsDodgeCancelWindow(attackElapsed);

        private void OnValidate()
        {
            windup = Mathf.Max(0.01f, windup);
            active = Mathf.Max(0.01f, active);
            recovery = Mathf.Max(0.01f, recovery);
            dodgeCancelRecoveryStart = DodgeCancelRecoveryStart;
            hitHalfExtents = new Vector3(Mathf.Max(0.01f, hitHalfExtents.x),
                Mathf.Max(0.01f, hitHalfExtents.y), Mathf.Max(0.01f, hitHalfExtents.z));
        }
    }
}
