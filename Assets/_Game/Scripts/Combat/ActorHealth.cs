using System;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class ActorHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private float maximum = 100;
        [SerializeField] private float current;
        private float? encounterMaximum;
        public float Maximum => encounterMaximum ?? maximum;
        public float Current => current;
        public bool IsAlive => current > 0;
        public event Action Died;
        public event Action Reset;

        private void Awake() => current = maximum;

        // 首领试玩在开局读取独立上限，场景中普通练习靶的序列化值保持不变。
        internal void ConfigureEncounter(float value)
        {
            encounterMaximum = value;
            current = value;
        }

        internal bool TryStageDamage(float damage, out float applied)
        {
            applied = 0;
            if (!isActiveAndEnabled || !IsAlive || damage <= 0 || !float.IsFinite(damage))
                return false;
            applied = Mathf.Min(current, damage);
            current = Mathf.Max(0, current - applied);
            return true;
        }

        internal float Restore(float amount)
        {
            if (!isActiveAndEnabled || !IsAlive || amount <= 0 || !float.IsFinite(amount)) return 0;
            var before = current;
            current = Mathf.Min(Maximum, current + amount);
            return current - before;
        }

        internal void PublishDeath() => Died?.Invoke();

        // 供遭遇初始化和验证工具恢复个体；完整战斗重置仍通过重载场景完成。
        public void ResetForEncounter()
        {
            current = Maximum;
            Reset?.Invoke();
        }

        private void OnValidate()
        {
            maximum = float.IsFinite(maximum) ? Mathf.Max(1, maximum) : 100;
        }
    }
}
