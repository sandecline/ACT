using System;
using System.Reflection;
using NUnit.Framework;
using UnityARPG.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Tests
{
    // 仅替换加载边界，失败测试不改 Build Settings；延迟测试仍使用真实 Unity 操作。
    internal sealed class SceneLoadScope : IDisposable
    {
        private static readonly FieldInfo CanLoad = typeof(SceneTransition).GetField("canLoad", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo Load = typeof(SceneTransition).GetField("load", BindingFlags.Static | BindingFlags.NonPublic);
        private readonly object previousCanLoad = CanLoad.GetValue(null), previousLoad = Load.GetValue(null);
        public AsyncOperation Pending { get; private set; }
        public int Requests { get; private set; }

        public SceneLoadScope(string mode)
        {
            Assert.That(SceneTransition.IsLoading, Is.False, "前次加载应已结束。");
            CanLoad.SetValue(null, (Func<string, bool>)(_ => mode != "missing"));
            Load.SetValue(null, (Func<string, AsyncOperation>)(path => {
                Requests++;
                if (mode == "throw") throw new InvalidOperationException("G2 simulated load failure");
                if (mode == "null") return null;
                Pending = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
                Pending.allowSceneActivation = false;
                return Pending;
            }));
        }

        public void Dispose()
        {
            if (Pending != null) Pending.allowSceneActivation = true;
            CanLoad.SetValue(null, previousCanLoad); Load.SetValue(null, previousLoad);
        }
    }

    public sealed class SceneTransitionTests
    {
        [TestCase("")]
        [TestCase("Assets/_Game/Scenes/DoesNotExist.unity")]
        public void InvalidSceneDoesNotLockFutureRequests(string path)
        {
            Assert.That(SceneTransition.TryLoad(path, out var error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(SceneTransition.IsLoading, Is.False);
        }

        [TestCase("missing")]
        [TestCase("null")]
        [TestCase("throw")]
        public void FailedRequestReleasesGateAndCanRetry(string mode)
        {
            using var scope = new SceneLoadScope(mode);
            for (var i = 0; i < 2; i++)
            {
                Assert.That(SceneTransition.TryLoad("test", out var error), Is.False);
                Assert.That(error, Is.Not.Empty);
                Assert.That(SceneTransition.IsLoading, Is.False);
            }
            Assert.That(scope.Requests, Is.EqualTo(mode == "missing" ? 0 : 2));
        }
    }
}
