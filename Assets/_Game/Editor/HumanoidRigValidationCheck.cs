using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityARPG.Editor
{
    // 先确认能拒绝灰盒，再检查试用角色的刀鞘挂点、贴图与人体映射。
    public static class HumanoidRigValidationCheck
    {
        [MenuItem("UnityARPG/Character/Install And Validate Samurai Trial G4a")]
        public static void InstallAndValidate()
        {
            const string source = "UserSettings/G4a/Staging/Assets/Oedo TIME!";
            const string target = "Assets/Oedo TIME!";
            if (Directory.Exists(target) || File.Exists(target + ".meta"))
            {
                Run();
                return;
            }

            // 用原包确定的路径与内容联合摘要防止暂存目录夹带脚本或替换元数据。
            using var sha = SHA256.Create();
            using var bytes = new MemoryStream();
            var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            foreach (var file in files)
            {
                var name = Encoding.UTF8.GetBytes(file.Substring(source.Length + 1));
                bytes.Write(name, 0, name.Length);
                bytes.WriteByte(0);
                var hash = sha.ComputeHash(File.ReadAllBytes(file));
                bytes.Write(hash, 0, hash.Length);
            }
            var digest = BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
            if (digest != "c42dbea36ea2779b7bfa39e5bcdada6ce448a308044557275292aeb96a326f3a")
                throw new InvalidOperationException("暂存目录内容不匹配，请先运行 Tools/Prepare-SamuraiTrial.py。");
            foreach (var file in files.Where(f => f.EndsWith(".meta", StringComparison.Ordinal)))
            {
                var guid = File.ReadLines(file, Encoding.UTF8).First(l => l.StartsWith("guid: ")).Substring(6).Trim();
                if (!string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                    throw new InvalidOperationException($"项目已存在同一资源 {guid}，没有导入。");
            }
            FileUtil.CopyFileOrDirectory(source, target);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Run();
        }

        [MenuItem("UnityARPG/Character/Validate Samurai Trial G4a")]
        public static void Run()
        {
            const string graybox = "Assets/_Game/Prefabs/Player.prefab";
            try
            {
                HumanoidRigValidation.Validate(graybox, graybox);
                throw new InvalidOperationException("灰盒角色不应通过骨架校验。");
            }
            catch (InvalidOperationException exception) when (exception.Message == "未找到有效 Humanoid Avatar。")
            {
                Debug.Log("[G4a] 已正确拒绝无人体骨架的灰盒。");
            }

            const string root = "Assets/Oedo TIME!/SamuraiFreeModel/";
            const string path = root + "Prefabs/SamuraiFreeModel_Katana.prefab";
            var actor = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!actor) throw new InvalidOperationException("缺少 Oedo TIME! 试用包带刀预制体。");
            var transforms = actor.GetComponentsInChildren<Transform>(true);
            var sockets = new[] { "bone_sword", "bone_sword_lhand", "bone_sword_hand", "bone_sheath", "bone_sheath_hand" };
            foreach (var socket in sockets)
                if (transforms.Count(t => t.name == socket) != 1)
                    throw new InvalidOperationException($"武器或刀鞘挂点异常 {socket}");
            var material = AssetDatabase.LoadAssetAtPath<Material>(root + "Materials/M_Samurai.mat");
            if (!material || material.shader.name != "Universal Render Pipeline/Lit"
                || !material.GetTexture("_BaseMap") || !material.GetTexture("_BumpMap"))
                throw new InvalidOperationException("角色 URP 材质或贴图引用异常。");
            var animations = AssetDatabase.LoadAllAssetsAtPath(root + "Animations/SamuraiFreeModel_Animations.fbx")
                .OfType<AnimationClip>().Where(a => a.humanMotion && a.length > 0).ToArray();
            foreach (var clip in new[] { "Samurai_Run", "Samurai_DrawSword" })
                if (!animations.Any(a => a.name == clip))
                    throw new InvalidOperationException($"未导入人形动作 {clip}。");
            Debug.Log($"[G4a] 刀鞘挂点 {sockets.Length}，URP Lit 颜色及法线有效，动作 {string.Join(", ", animations.Select(a => a.name))}");
            HumanoidRigValidation.Validate(path, path);
        }
    }
}
