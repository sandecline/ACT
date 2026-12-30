using System;
using System.IO;
using System.Linq;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UnityARPG.Tests
{
    internal static class UiEvidenceCapture
    {
        private static readonly string evidenceRoot = FindEvidenceRoot();

        private static string FindEvidenceRoot()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-uiEvidenceRoot");
            return index >= 0 && index + 1 < args.Length ? args[index + 1]
                : Path.Combine("Docs/Evidence/EditorRuns", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
        }

        public static void Save(string relativePath)
        {
            using var view = new View(1920, 1080);
            view.Save(relativePath);
        }

        // 只改变测试中的离屏目标与画布缩放，不改变显示器模式、工程配置或战斗参数。
        internal sealed class View : IDisposable
        {
            public Camera Camera { get; }
            public int Width { get; }
            public int Height { get; }
            private readonly RenderTexture texture, active, previousTarget;
            private readonly float aspect;
            private readonly (Canvas canvas, CanvasScaler scaler, float scale, bool enabled)[] canvases;

            public View(int width, int height, Camera source = null)
            {
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new InvalidOperationException("界面渲染验证需要图形设备。");
                Width = width; Height = height;
                Camera = source != null ? source : Object.FindFirstObjectByType<Camera>();
                active = RenderTexture.active; aspect = Camera.aspect; previousTarget = Camera.targetTexture;
                texture = new RenderTexture(width, height, 24); texture.Create();
                canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(c => c.worldCamera == Camera && c.renderMode == RenderMode.ScreenSpaceCamera)
                    .Select(c => (canvas: c, scaler: c.GetComponent<CanvasScaler>(), scale: c.scaleFactor,
                        enabled: c.GetComponent<CanvasScaler>() != null && c.GetComponent<CanvasScaler>().enabled)).ToArray();
                Camera.targetTexture = texture; Camera.aspect = (float)width / height;
                foreach (var item in canvases)
                {
                    if (item.scaler != null) item.scaler.enabled = false;
                    var reference = item.scaler != null ? item.scaler.referenceResolution : new Vector2(1920, 1080);
                    var match = item.scaler != null ? item.scaler.matchWidthOrHeight : 0.5f;
                    item.canvas.scaleFactor = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), match));
                }
                Refresh();
            }

            public void Refresh()
            {
                Canvas.ForceUpdateCanvases();
                var hud = Object.FindFirstObjectByType<CombatHudController>();
                if (hud != null && hud.isActiveAndEnabled) hud.SendMessage("LateUpdate");
                foreach (var item in canvases)
                    if (item.canvas != null)
                        foreach (var label in item.canvas.GetComponentsInChildren<Text>()) label.SetAllDirty();
                Canvas.ForceUpdateCanvases();
            }

            public void Save(string relativePath)
            {
                Refresh();
                var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                var previous = RenderTexture.active;
                try
                {
                    RenderPipeline.SubmitRenderRequest(Camera, new RenderPipeline.StandardRequest { destination = texture });
                    RenderTexture.active = texture; image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); image.Apply();
                    var path = Path.Combine(evidenceRoot, relativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, image.EncodeToPNG());
                }
                finally { RenderTexture.active = previous; Object.Destroy(image); }
            }

            public void Dispose()
            {
                if (Camera != null) { Camera.targetTexture = previousTarget; Camera.aspect = aspect; }
                RenderTexture.active = active;
                foreach (var item in canvases)
                {
                    if (item.canvas == null) continue;
                    item.canvas.scaleFactor = item.scale;
                    if (item.scaler != null) item.scaler.enabled = item.enabled;
                }
                Refresh(); texture.Release(); Object.Destroy(texture);
            }
        }
    }
}
