using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private TargetLockController Lock => player.GetComponent<TargetLockController>();
        private static LockableTarget Target(string name) => GameObject.Find(name).GetComponent<LockableTarget>();

        [UnityTest]
        public IEnumerator LockSelectsCenterAndUnlockPreservesCameraAngle()
        {
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            yield return Frames(60);
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var settled = rig.rotation;
            yield return Look(new Vector2(0, 1000));
            yield return Frames(3);
            Assert.That(Quaternion.Angle(settled, rig.rotation), Is.LessThan(0.1f));
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(Quaternion.Angle(settled, rig.rotation), Is.LessThan(0.1f));
            var yaw = rig.eulerAngles.y;
            yield return Look(new Vector2(20, 0));
            yield return Frames(3);
            Assert.That(Mathf.DeltaAngle(yaw, rig.eulerAngles.y), Is.EqualTo(2.4f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator LockRejectsMissingOffscreenDistantAndOccludedTargets()
        {
            var center = Target("TargetCenter");
            Target("TargetLeft").enabled = false;
            Target("TargetRight").enabled = false;
            center.enabled = false;
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.False);
            center.enabled = true;
            center.transform.position = player.position + Vector3.forward * 16;
            Physics.SyncTransforms();
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.False, "首次锁定不能选择 15 米以外目标。");
            center.transform.position = player.position + Vector3.back * 10;
            Physics.SyncTransforms();
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.False, "屏幕后方目标不可选。");
            center.transform.position = new Vector3(0, 0, 5);
            var blocker = CreateSightBlocker(center);
            try
            {
                yield return PressLock();
                Assert.That(Lock.IsLocked, Is.False, "实体遮挡的目标不可选。");
                blocker.SetActive(false);
                Physics.SyncTransforms();
                yield return PressLock();
                Assert.That(Lock.CurrentTarget, Is.EqualTo(center));
            }
            finally { Object.Destroy(blocker); }
        }

        [UnityTest]
        public IEnumerator LockBreaksScreenPositionTiesByDistance()
        {
            var near = Target("TargetLeft");
            var far = Target("TargetRight");
            Target("TargetCenter").enabled = false;
            var camera = UnityEngine.Camera.main;
            var ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.8f, 0));
            // 两个瞄准点放到同一视线上；禁用实体碰撞以隔离排序和遮挡两个规则。
            near.GetComponent<Collider>().enabled = false;
            far.GetComponent<Collider>().enabled = false;
            near.transform.position += ray.GetPoint(9) - near.AimPosition;
            far.transform.position += ray.GetPoint(12) - far.AimPosition;
            near.enabled = false;
            near.enabled = true;
            Physics.SyncTransforms();
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(near));
        }

        [UnityTest]
        public IEnumerator SwitchingUsesDirectionCooldownAndDoesNotWrap()
        {
            yield return PressLock();
            yield return Frames(45);
            var center = Target("TargetCenter");
            var right = Target("TargetRight");
            yield return Look(new Vector2(80, 0));
            yield return Frames(2);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(right));
            // 冷却期间的大量反向输入不能积压到冷却结束之后。
            for (var i = 0; i < 6; i++)
                yield return Look(new Vector2(-500, 0));
            // 冷却采用真实时间，captureDeltaTime 只控制模拟步长，不能用帧数代替等待。
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(right));
            yield return Look(new Vector2(80, 0));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(right), "右侧没有候选时不循环。");
            yield return Look(new Vector2(-80, 0));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(center), "向左应先选屏幕上更近的中间目标。");
            yield return Look(new Vector2(-80, 0));
            yield return Frames(3);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetLeft")));
        }

        [UnityTest]
        public IEnumerator SwitchAccumulatorClearsOnStopAndDirectionChange()
        {
            yield return PressLock();
            yield return Frames(45);
            var center = Target("TargetCenter");
            yield return Look(new Vector2(60, 0));
            yield return Frames(3);
            yield return Look(new Vector2(40, 0));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(center), "停止输入后不能继续累计上一次拨动。");
            yield return Look(new Vector2(-40, 0));
            yield return Look(new Vector2(-39, 0));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(center), "换向后只累计新方向的像素。");
            yield return Look(new Vector2(-1, 0));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetLeft")), "同向累计达到 80 像素应切换一次。");
        }

        [UnityTest]
        public IEnumerator LockRetainsOccludedTargetButRejectsOccludedSwitch()
        {
            yield return PressLock();
            yield return Frames(45);
            var center = Target("TargetCenter");
            var blocker = CreateSightBlocker(center);
            try
            {
                yield return Frames(10);
                Assert.That(Lock.CurrentTarget, Is.EqualTo(center), "保持锁定时不因遮挡自动换目标。");
                blocker.SetActive(false);
                var right = Target("TargetRight");
                blocker.transform.position = Vector3.Lerp(UnityEngine.Camera.main.transform.position, right.AimPosition, 0.75f);
                blocker.SetActive(true);
                Physics.SyncTransforms();
                yield return Look(new Vector2(80, 0));
                yield return Frames(3);
                Assert.That(Lock.CurrentTarget, Is.EqualTo(center), "切换候选也必须无遮挡。");
            }
            finally { Object.Destroy(blocker); }
        }

        [UnityTest]
        public IEnumerator LockUnlocksForDisabledDestroyedOrDistantTarget()
        {
            var center = Target("TargetCenter");
            Target("TargetLeft").enabled = false;
            Target("TargetRight").enabled = false;
            yield return PressLock();
            center.transform.position = player.position + Vector3.forward * 16;
            yield return Frames(3);
            Assert.That(Lock.IsLocked, Is.True, "15 米获取距离与 20 米保持距离应分开。");
            center.transform.position = player.position + Vector3.forward * 21;
            yield return Frames(3);
            Assert.That(Lock.IsLocked, Is.False);
            center.transform.position = new Vector3(0, 0, 5);
            Physics.SyncTransforms();
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.True);
            center.enabled = false;
            yield return Frames(3);
            Assert.That(Lock.IsLocked, Is.False);
            center.enabled = true;
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.True);
            center.gameObject.SetActive(false);
            yield return Frames(3);
            Assert.That(Lock.IsLocked, Is.False);
            center.gameObject.SetActive(true);
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.True);
            Object.Destroy(center.gameObject);
            yield return Frames(3);
            Assert.That(Lock.IsLocked, Is.False);
        }

        [UnityTest]
        public IEnumerator LockedMovementFacesTargetAndAllowsSprintStrafeAndRetreat()
        {
            yield return PressLock();
            yield return Frames(45);
            var start = player.position;
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(25);
            Assert.That(player.position.x - start.x, Is.GreaterThan(1));
            Assert.That(motor.PlanarVelocity.magnitude, Is.EqualTo(5.5f).Within(0.02f));
            AssertFacingTarget();
            SetKeys(Key.S);
            var initialDistance = Vector3.Distance(player.position, Lock.CurrentTarget.AimPosition);
            yield return Frames(25);
            Assert.That(Vector3.Distance(player.position, Lock.CurrentTarget.AimPosition), Is.GreaterThan(initialDistance + 0.6f));
            AssertFacingTarget();
            SetKeys();
            yield return Frames(60);
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var direction = Vector3.ProjectOnPlane(Lock.CurrentTarget.AimPosition - rig.position, Vector3.up).normalized;
            Assert.That(Vector3.Dot(Vector3.ProjectOnPlane(rig.forward, Vector3.up).normalized, direction), Is.GreaterThan(0.999f));
        }

        [UnityTest]
        public IEnumerator FocusLossClearsLockAndPartialSwitchGesture()
        {
            yield return PressLock();
            yield return Frames(45);
            yield return Look(new Vector2(60, 0));
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Lock.IsLocked, Is.False);
            yield return Frames(3);
            yield return ResumeAfterFocus();
            Assert.That(Lock.IsLocked, Is.False);
            yield return PressLock();
            var target = Lock.CurrentTarget;
            yield return Look(new Vector2(20, 0));
            yield return Frames(2);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            Lock.enabled = false;
            Assert.That(Lock.IsLocked, Is.False);
        }

        private IEnumerator PressLock()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Middle));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
        }

        private IEnumerator Look(Vector2 delta)
        {
            InputSystem.QueueDeltaStateEvent(mouse.delta, delta);
            yield return null;
        }

        private static GameObject CreateSightBlocker(LockableTarget target)
        {
            var blocker = new GameObject("LockVisibilityTest");
            blocker.transform.position = Vector3.Lerp(UnityEngine.Camera.main.transform.position, target.AimPosition, 0.75f);
            blocker.AddComponent<BoxCollider>().size = Vector3.one * 1.5f;
            Physics.SyncTransforms();
            return blocker;
        }

        private void AssertFacingTarget()
        {
            var direction = Vector3.ProjectOnPlane(Lock.CurrentTarget.AimPosition - player.position, Vector3.up).normalized;
            Assert.That(Vector3.Dot(player.forward, direction), Is.GreaterThan(0.99f));
        }
    }
}
