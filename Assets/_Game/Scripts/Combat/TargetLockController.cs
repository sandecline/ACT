using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Combat
{
    [DefaultExecutionOrder(-75)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInputReader))]
    public sealed class TargetLockController : MonoBehaviour
    {
        [SerializeField] private UnityEngine.Camera viewCamera;
        [SerializeField, Min(0.1f)] private float acquisitionDistance = 15;
        [SerializeField, Min(0.1f)] private float retentionDistance = 20;
        [SerializeField, Min(1)] private float switchThreshold = 80;
        [SerializeField, Min(0)] private float switchCooldown = 0.25f;
        [SerializeField] private LayerMask obstructionMask = Physics.DefaultRaycastLayers;

        private readonly RaycastHit[] visibilityHits = new RaycastHit[32];
        private PlayerInputReader input;
        private LockableTarget currentTarget;
        private float horizontalTotal;
        private int gestureDirection;
        private float nextSwitchTime;

        public bool IsLocked => isActiveAndEnabled && currentTarget != null && currentTarget.IsValid;
        public LockableTarget CurrentTarget => IsLocked ? currentTarget : null;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            if (viewCamera == null)
            {
                Debug.LogError("锁定控制器缺少场景相机引用。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            input.FocusLost += Unlock;
            input.GameplayDeactivated += Unlock;
        }

        private void Update()
        {
            if (!IsLocked || (currentTarget.AimPosition - transform.position).sqrMagnitude > retentionDistance * retentionDistance)
                Unlock();
            if (!input.IsGameplayActive)
            {
                ResetGesture();
                return;
            }
            if (input.LockPressed)
            {
                if (IsLocked)
                    Unlock();
                else
                    currentTarget = SelectTarget(0);
                ResetGesture();
                return;
            }
            if (IsLocked)
                UpdateSwitchGesture();
        }

        private void UpdateSwitchGesture()
        {
            var horizontal = input.LookDelta.x;
            if (Time.time < nextSwitchTime || Mathf.Abs(horizontal) < 0.01f)
            {
                ResetGesture();
                return;
            }
            var direction = horizontal > 0 ? 1 : -1;
            if (direction != gestureDirection)
                ResetGesture();
            gestureDirection = direction;
            horizontalTotal += Mathf.Abs(horizontal);
            if (horizontalTotal < switchThreshold)
                return;

            var candidate = SelectTarget(direction);
            if (candidate != null)
                currentTarget = candidate;
            // 即使没有候选也消费这次拨动，不循环、不积压超出阈值的像素。
            nextSwitchTime = Time.time + switchCooldown;
            ResetGesture();
        }

        private LockableTarget SelectTarget(int direction)
        {
            var origin = direction == 0
                ? new Vector2(viewCamera.pixelWidth * 0.5f, viewCamera.pixelHeight * 0.5f)
                : ScreenPosition(currentTarget.AimPosition);
            LockableTarget best = null;
            var bestScore = float.PositiveInfinity;
            var bestDistance = float.PositiveInfinity;
            var targets = LockableTarget.ActiveTargets;
            for (var index = 0; index < targets.Count; index++)
            {
                var target = targets[index];
                if (target == null || !target.IsValid || target == currentTarget || target.transform.IsChildOf(transform))
                    continue;
                var distance = (target.AimPosition - transform.position).sqrMagnitude;
                if (distance > acquisitionDistance * acquisitionDistance)
                    continue;
                var viewport = viewCamera.WorldToViewportPoint(target.AimPosition);
                if (viewport.z <= 0 || viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1)
                    continue;
                var offset = ScreenPosition(target.AimPosition) - origin;
                if (direction != 0 && offset.x * direction <= 0.01f)
                    continue;
                var score = offset.sqrMagnitude;
                var tied = Mathf.Abs(score - bestScore) <= 0.01f;
                if ((score > bestScore && !tied) || (tied && distance >= bestDistance) || !HasLineOfSight(target))
                    continue;
                best = target;
                bestScore = score;
                bestDistance = distance;
            }
            return best;
        }

        private Vector2 ScreenPosition(Vector3 position)
        {
            var viewport = viewCamera.WorldToViewportPoint(position);
            // 使用像素距离排序，避免宽屏下横纵方向使用不同的权重。
            return new Vector2(viewport.x * viewCamera.pixelWidth, viewport.y * viewCamera.pixelHeight);
        }

        private bool HasLineOfSight(LockableTarget target)
        {
            var origin = viewCamera.transform.position;
            var displacement = target.AimPosition - origin;
            var distance = displacement.magnitude;
            if (distance < 0.001f)
                return true;
            var count = Physics.RaycastNonAlloc(origin, displacement / distance, visibilityHits,
                distance, obstructionMask, QueryTriggerInteraction.Ignore);
            // 缓冲区满时无法证明视线畅通，保守地排除候选。
            if (count == visibilityHits.Length)
                return false;
            for (var index = 0; index < count; index++)
            {
                var hit = visibilityHits[index].transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(target.transform))
                    return false;
            }
            return true;
        }

        public void Unlock()
        {
            currentTarget = null;
            nextSwitchTime = 0;
            ResetGesture();
        }

        private void ResetGesture()
        {
            horizontalTotal = 0;
            gestureDirection = 0;
        }

        private void OnDisable()
        {
            if (input != null)
            {
                input.FocusLost -= Unlock;
                input.GameplayDeactivated -= Unlock;
            }
            Unlock();
        }

        private void OnValidate()
        {
            retentionDistance = Mathf.Max(acquisitionDistance, retentionDistance);
        }
    }
}
