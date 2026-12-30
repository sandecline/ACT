#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        [Serializable]
        private sealed class CombatFrameWindow
        {
            public int requestedFps, width, height, frames, hitsTaken;
            public double realSeconds, gameSeconds, measuredFps, p50Ms, p95Ms, maximumMs;
            public string firstStrike, lastStrike;
        }

        // 在同一场挑战里按时间连续取样，保留招式与命中背景，不将不同窗口视作同一负载。
        private IEnumerator MeasureChallengeFrames()
        {
            var capture = Time.captureDeltaTime;
            var target = Application.targetFrameRate;
            var sync = QualitySettings.vSyncCount;
            var intervals = new List<double>(1024);
            var receiver = PlayerReceiver;
            var enemy = Enemy;
            try
            {
                Time.captureDeltaTime = 0;
                QualitySettings.vSyncCount = 0;
                foreach (var rate in new[] { 30, 60, 120 })
                {
                    Application.targetFrameRate = rate;
                    intervals.Clear();
                    yield return new WaitForSecondsRealtime(0.35f);
                    var window = new CombatFrameWindow
                    {
                        requestedFps = rate, width = Screen.width, height = Screen.height,
                        firstStrike = enemy.CurrentStrike.ToString()
                    };
                    var hits = receiver.HitCount;
                    var game = Time.timeAsDouble;
                    var start = Time.realtimeSinceStartupAsDouble;
                    var previous = start;
                    do
                    {
                        yield return null;
                        var now = Time.realtimeSinceStartupAsDouble;
                        intervals.Add((now - previous) * 1000);
                        previous = now;
                    } while (previous - start < 2);
                    window.realSeconds = previous - start;
                    window.gameSeconds = Time.timeAsDouble - game;
                    window.frames = intervals.Count;
                    window.measuredFps = intervals.Count / window.realSeconds;
                    window.hitsTaken = receiver.HitCount - hits;
                    window.lastStrike = enemy.CurrentStrike.ToString();
                    intervals.Sort();
                    window.p50Ms = intervals[(intervals.Count - 1) / 2];
                    window.p95Ms = intervals[(int)Math.Ceiling(intervals.Count * 0.95) - 1];
                    window.maximumMs = intervals[intervals.Count - 1];
                    evidence.challengeFrames.Add(window);
                    Check(receiver.Health.IsAlive && enemy.Approach.HasStarted && window.gameSeconds > 0,
                        $"困难挑战 {rate} FPS 请求下持续运行，采样期间未进入结算");
                }
            }
            finally
            {
                Application.targetFrameRate = target;
                QualitySettings.vSyncCount = sync;
                Time.captureDeltaTime = capture;
            }
        }
    }
}
#endif
