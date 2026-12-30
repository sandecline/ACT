using System;
using System.Linq;
using UnityEngine;

namespace UnityARPG.UI
{
    [Serializable]
    public struct GameSettingsData
    {
        public float sensitivity;
        public int width, height;
        public bool fullscreen;
        public int volumePercent;
        public bool muted;
        public bool trainingDamageNumbers, challengeDamageNumbers;
    }

    public static class GamePreferences
    {
        public const string StorageKey = "UnityARPG.Settings.v1";
        private static bool loaded, displayApplied;
        private static GameSettingsData current;
        public static GameSettingsData Current { get { if (!loaded) Reload(); return current; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime() { loaded = displayApplied = false; }

        public static GameSettingsData Defaults => new GameSettingsData
        {
            sensitivity = 1, width = DefaultSize.x, height = DefaultSize.y, fullscreen = false, volumePercent = 100,
            trainingDamageNumbers = true
        };
        private static Vector2Int DefaultSize => DisplaySizes().LastOrDefault(v => v.x <= 1920 && v.y <= 1080) is var size && size.x > 0
            ? size : DesktopSize;
        private static Vector2Int DesktopSize => Screen.currentResolution.width > 0
            ? new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height) : new Vector2Int(1920, 1080);

        public static Vector2Int[] DisplaySizes()
        {
            var desktop = DesktopSize;
            return new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080),
                new Vector2Int(2560, 1440), new Vector2Int(3840, 2160), desktop }
                .Where(v => v.x <= desktop.x && v.y <= desktop.y && v.x >= 640 && v.y >= 360)
                .Distinct().OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
        }

        public static GameSettingsData Normalize(GameSettingsData data)
        {
            data.sensitivity = float.IsFinite(data.sensitivity) ? Mathf.Clamp(data.sensitivity, 0.25f, 3) : 1;
            data.volumePercent = Mathf.Clamp(data.volumePercent, 0, 100);
            if (!DisplaySizes().Contains(new Vector2Int(data.width, data.height)))
            { data.width = Defaults.width; data.height = Defaults.height; }
            return data;
        }

        public static void Reload()
        {
            current = Defaults;
            if (PlayerPrefs.HasKey(StorageKey))
                try
                {
                    // 在默认值上覆盖已有字段，旧版记录缺少音量时沿用满音量，显式保存的零仍有效。
                    object stored = current;
                    JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(StorageKey), stored);
                    current = Normalize((GameSettingsData)stored);
                }
                catch (ArgumentException) { current = Defaults; }
            loaded = true;
            PreviewAudio(current);
        }

        internal static void PreviewAudio(GameSettingsData data)
        {
            AudioListener.volume = data.muted ? 0f : Mathf.Clamp01(data.volumePercent / 100f);
        }

        public static void ApplySavedDisplayOnce()
        {
            if (displayApplied) return;
            Preview(Current); displayApplied = true;
        }

        public static void Preview(GameSettingsData data)
        {
            current = Normalize(data); loaded = true;
            PreviewAudio(current);
            Screen.SetResolution(current.width, current.height,
                current.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public static void Commit(GameSettingsData data)
        {
            current = Normalize(data); loaded = true;
            PreviewAudio(current);
            PlayerPrefs.SetString(StorageKey, JsonUtility.ToJson(current)); PlayerPrefs.Save();
        }
    }
}
