using System.Collections.Generic;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DisallowMultipleComponent]
    public sealed class LockableTarget : MonoBehaviour
    {
        [SerializeField] private Transform aimPoint;
        [SerializeField] private string displayName = "锁定目标";
        private static readonly List<LockableTarget> targets = new();
        private ActorHealth health;

        internal static IReadOnlyList<LockableTarget> ActiveTargets => targets;
        public bool IsValid => isActiveAndEnabled && (health == null || health.IsAlive)
            && aimPoint != null && aimPoint.gameObject.activeInHierarchy;
        public Vector3 AimPosition => aimPoint != null ? aimPoint.position : transform.position;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "锁定目标" : displayName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => targets.Clear();

        private void Awake() => health = GetComponent<ActorHealth>();

        private void OnEnable()
        {
            if (!targets.Contains(this))
                targets.Add(this);
        }

        private void OnDisable() => targets.Remove(this);
    }
}
