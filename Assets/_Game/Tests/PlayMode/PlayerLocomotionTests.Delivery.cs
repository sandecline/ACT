using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator SteadyMovementMatchesAcrossThirtySixtyAndOneTwentySteps()
        {
            foreach (var keys in new[] { new[] { Key.W }, new[] { Key.W, Key.LeftCtrl }, new[] { Key.W, Key.D } })
            {
                var minimum = float.PositiveInfinity;
                var maximum = 0f;
                var expected = keys.Length == 2 && keys[1] == Key.LeftCtrl ? 5.5f : 3.5f;
                foreach (var rate in new[] { 30, 60, 120 })
                {
                    Time.captureDeltaTime = 1f / rate;
                    SetKeys();
                    Teleport(new Vector3(-6, 0, -6));
                    yield return Frames(3);
                    SetKeys(keys);
                    yield return Frames(rate / 2);
                    var start = player.position;
                    yield return Frames(rate);
                    var distance = HorizontalDistance(start, player.position);
                    Debug.Log($"[DeliverySteps] keys={string.Join("+", keys)}; simulatedHz={rate}; seconds=1; distance={distance:F6}");
                    Assert.That(distance, Is.EqualTo(expected).Within(expected * 0.05f));
                    minimum = Mathf.Min(minimum, distance);
                    maximum = Mathf.Max(maximum, distance);
                }
                Assert.That((maximum - minimum) / minimum, Is.LessThanOrEqualTo(0.05f));
            }
        }

        [UnityTest]
        public IEnumerator RapidLockTogglingLeavesNoStaleTargetOrGesture()
        {
            for (var index = 0; index < 8; index++)
            {
                yield return PressLock();
                Assert.That(Lock.IsLocked, Is.True);
                yield return Look(new Vector2(60, 0));
                yield return PressLock();
                Assert.That(Lock.IsLocked, Is.False);
            }
            yield return PressLock();
            var selected = Lock.CurrentTarget;
            yield return Look(new Vector2(20, 0));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(selected));
        }

        [UnityTest]
        public IEnumerator InactiveOrDestroyedAimPointSafelyReleasesLock()
        {
            var center = Target("TargetCenter");
            var aim = center.transform.Find("AimPoint").gameObject;
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(center));
            aim.SetActive(false);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
            aim.SetActive(true);
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(center));
            Object.Destroy(aim);
            yield return Frames(2);
            Assert.That(Lock.IsLocked, Is.False);
        }

        [UnityTest]
        public IEnumerator ReservedKeysPreserveActiveLockAndFocusRecaptureDoesNotTurnCamera()
        {
            yield return PressLock();
            yield return Frames(60);
            var selected = Lock.CurrentTarget;
            SetKeys(Key.Tab, Key.Q, Key.E);
            yield return Frames(4);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(selected));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(reader.IsGameplayActive, Is.True);
            SetKeys();
            reader.SendMessage("OnApplicationFocus", false);
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var angle = rig.rotation;
            yield return Look(new Vector2(1000, 1000));
            yield return ResumeAfterFocus();
            Assert.That(Quaternion.Angle(angle, rig.rotation), Is.LessThan(0.01f));
            Assert.That(Lock.IsLocked, Is.False);
        }
    }
}
