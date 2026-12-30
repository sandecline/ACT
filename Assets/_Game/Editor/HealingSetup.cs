using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnityARPG.Editor
{
    public static class HealingSetup
    {
        private const string Path = "Assets/_Game/Input/PlayerControls.inputactions";

        [MenuItem("UnityARPG/Combat/Install Healing C6a")]
        public static void Install()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(Path);
            var legacy = asset.FindAction("Control/ResetEncounter");
            var heal = asset.FindAction("Gameplay/Heal");
            if (legacy == null && heal != null)
            {
                Validate(asset);
                return;
            }
            if (heal != null || legacy == null || legacy.bindings.Count != 1
                || legacy.bindings[0].id.ToString() != "0e2e3b0d-9b78-4d74-be04-d873f514804b"
                || legacy.bindings[0].path != "<Keyboard>/r"
                || asset.bindings.Count(b => string.Equals(b.path, "<Keyboard>/r", StringComparison.OrdinalIgnoreCase)) != 1)
                throw new InvalidOperationException("重开绑定与预期不一致，保留现有输入资产。");

            var copy = InputActionAsset.FromJson(asset.ToJson());
            try
            {
                copy.FindAction("Control/ResetEncounter", true).RemoveAction();
                copy.FindActionMap("Gameplay", true).AddAction("Heal", InputActionType.Button, "<Keyboard>/r");
                Validate(copy);
                foreach (var action in asset)
                {
                    if (action == legacy) continue;
                    var after = copy.FindAction(action.actionMap.name + "/" + action.name, true);
                    if (action.id != after.id || !action.bindings.Select(x => x.id).SequenceEqual(after.bindings.Select(x => x.id)))
                        throw new InvalidOperationException("迁移改变了其他操作的标识，未写入。");
                }
                File.WriteAllText(Path, copy.ToJson(), new UTF8Encoding(false));
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceUpdate);
            Validate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(Path));
        }

        private static void Validate(InputActionAsset asset)
        {
            var heal = asset.FindAction("Gameplay/Heal", true);
            if (asset.FindAction("Control/ResetEncounter") != null || heal.type != InputActionType.Button
                || heal.bindings.Count != 1 || heal.bindings[0].path != "<Keyboard>/r")
                throw new InvalidOperationException("喝药输入迁移检查失败。");
            Debug.Log($"[C6a] PASS 喝药绑定 {heal.bindings[0].id}");
        }
    }
}
