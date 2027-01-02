using Unity.Cinemachine;
using UnityARPG.Input;
using UnityARPG.Combat;
using UnityARPG.UI;
using UnityEngine;

namespace UnityARPG.Cameras
{
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class PlayerCameraController : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform trackingTarget;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private TargetLockController targetLock;
        [SerializeField, Min(0.01f)] private float lockRotationSmoothTime = 0.12f;
        [SerializeField, Range(0, 30)] private float lockPitchOffset = 10;
        [SerializeField, Min(0)] private float horizontalSensitivity = 0.12f;
        [SerializeField, Min(0)] private float verticalSensitivity = 0.12f;
        [SerializeField, Range(-89, 89)] private float minimumPitch = -30;
        [SerializeField, Range(-89, 89)] private float maximumPitch = 65;

        private float yaw;
        private float pitch;
        private bool wasLocked;
        private PlayerAttackController attacks;
        private PlayerAttackPresentation appearance;
        private readonly DuelFraming framing = new();

        private void Awake()
        {
            GamePreferences.ApplySavedDisplayOnce();
            if (input == null || trackingTarget == null || brain == null)
            {
                Debug.LogError("自由相机缺少输入、跟踪点或 CinemachineBrain 引用。", this);
                enabled = false;
                return;
            }
            attacks = input.GetComponent<PlayerAttackController>();
            if (attacks) appearance = attacks.GetComponentInChildren<PlayerAttackPresentation>();
            yaw = transform.eulerAngles.y;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0, transform.eulerAngles.x), minimumPitch, maximumPitch);
        }

        private void Update()
        {
            if (input.IsMenuPaused) return;
            var locked = targetLock != null && targetLock.IsLocked;
            if (locked)
            {
                wasLocked = true;
                return;
            }
            if (!wasLocked && input != null && input.IsGameplayActive)
            {
                // 鼠标已提供本帧增量，不再乘 deltaTime。
                var sensitivity = GamePreferences.Current.sensitivity;
                yaw = Mathf.Repeat(yaw + input.LookDelta.x * horizontalSensitivity * sensitivity, 360);
                pitch = Mathf.Clamp(pitch - input.LookDelta.y * verticalSensitivity * sensitivity, minimumPitch, maximumPitch);
            }
            // 在角色运动前更新方向，供 PlayerMotor 使用同一帧的水平移动基准。
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            wasLocked = false;
        }

        private void LateUpdate()
        {
            if (input.IsMenuPaused) return;
            if (trackingTarget == null || brain == null)
                return;
            transform.position = trackingTarget.position;
            if (targetLock != null && targetLock.IsLocked)
            {
                var direction = targetLock.CurrentTarget.AimPosition - transform.position;
                if (direction.sqrMagnitude > 0.0001f)
                {
                    var desired = Quaternion.LookRotation(direction, Vector3.up).eulerAngles;
                    var desiredPitch = Mathf.Clamp(Mathf.DeltaAngle(0, desired.x) + lockPitchOffset, minimumPitch, maximumPitch);
                    var blend = 1 - Mathf.Exp(-Time.deltaTime / lockRotationSmoothTime);
                    yaw = Mathf.LerpAngle(yaw, desired.y, blend);
                    pitch = Mathf.Lerp(pitch, desiredPitch, blend);
                    transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                }
            }
            // 位移方向依赖基础相机朝向，构图修正只在 Cinemachine 采样期间生效。
            var basis = Quaternion.Euler(pitch, yaw, 0);
            var origin = trackingTarget.position;
            framing.Apply(transform, origin, basis, yaw, pitch, attacks, targetLock, input.IsDeathMenuOpen);
            try
            {
                if (appearance && appearance.Feedback && !input.IsDeathMenuOpen)
                    transform.position += transform.rotation * appearance.Feedback.CameraOffset;
                brain.ManualUpdate();
            }
            finally
            {
                transform.SetPositionAndRotation(origin, basis);
            }
        }

        private void OnValidate()
        {
            minimumPitch = Mathf.Clamp(minimumPitch, -89, 89);
            maximumPitch = Mathf.Clamp(maximumPitch, minimumPitch, 89);
        }
    }
}
