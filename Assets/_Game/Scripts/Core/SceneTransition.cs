using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Core
{
    // 所有正式切场共用一个进行中的请求，不创建常驻对象，也不接管玩法状态。
    public static class SceneTransition
    {
        private static AsyncOperation operation;
        private static bool starting;
        private static Func<string, bool> canLoad = Application.CanStreamedLevelBeLoaded;
        private static Func<string, AsyncOperation> load = LoadScene;
        public static bool IsLoading => starting || operation != null && !operation.isDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            operation = null; starting = false;
            canLoad = Application.CanStreamedLevelBeLoaded;
            load = LoadScene;
        }

        private static AsyncOperation LoadScene(string path) => SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);

        // 拒绝或同步失败时不改变调用方；仅在收到有效加载操作后，由调用方收尾输入与界面。
        public static bool TryLoad(string path, out string error)
        {
            if (IsLoading) { error = "场景正在加载，请稍候。"; return false; }
            starting = true;
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !canLoad(path))
                { error = "场景暂时无法加载，请检查游戏文件后重试。"; return false; }
                var next = load(path);
                if (next == null) { error = "场景加载未能开始，请重试。"; return false; }
                operation = next;
                next.completed += OnCompleted;
                error = null;
                return true;
            }
            catch (Exception failure)
            {
                Debug.LogWarning("场景加载请求失败：" + failure);
                error = "场景加载失败，请重试或返回菜单。";
                return false;
            }
            finally { starting = false; }
        }

        private static void OnCompleted(AsyncOperation completed)
        {
            completed.completed -= OnCompleted;
            if (ReferenceEquals(operation, completed)) operation = null;
        }
    }
}
