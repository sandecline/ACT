using System;
using System.Linq;
using UnityARPG.Enemy;
using UnityEditor;
using UnityEngine;

namespace UnityARPG.Editor
{
    public static class BossRigSetup
    {
        private const string Folder = "Assets/_Game/Art/KayKit/";
        private const string Knight = Folder + "Knight.fbx";
        private const string Sword = Folder + "sword_2handed.fbx";

        private static AnimationClip[] ReadClips(string group) =>
            AssetDatabase.LoadAllAssetsAtPath(Folder + "Rig_Medium_" + group + ".fbx").OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();

        [MenuItem("UnityARPG/Character/Install Boss Rig G4e")]
        public static void Install()
        {
            const string path = "Assets/_Game/Resources/" + BossRigProfile.Resource + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<BossRigProfile>(path);
            if (!profile)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path)) throw new InvalidOperationException("首领配置路径已占用。");
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "knight_texture.png");
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!texture || !shader) throw new InvalidOperationException("缺少骑士贴图或 URP 着色器。");

                var melee = ReadClips("CombatMelee");
                AnimationClip Clip(string name) => melee.Single(c => c.name == "Melee_" + name);
                profile = ScriptableObject.CreateInstance<BossRigProfile>();
                profile.model = AssetDatabase.LoadAssetAtPath<GameObject>(Knight);
                profile.sword = AssetDatabase.LoadAssetAtPath<GameObject>(Sword);
                profile.idle = Clip("2H_Idle");
                profile.slice = Clip("2H_Attack_Slice");
                profile.chop = Clip("2H_Attack_Chop");
                profile.thrust = Clip("2H_Attack_Stab");
                profile.spin = Clip("2H_Attack_Spinning");
                profile.guard = Clip("Block");
                profile.brace = Clip("Block_Hit");
                profile.shoulder = Clip("Block_Attack");
                profile.walk = ReadClips("MovementBasic").Single(c => c.name == "Walking_A");
                profile.retreat = ReadClips("MovementAdvanced").Single(c => c.name == "Walking_Backwards");
                profile.hit = ReadClips("General").Single(c => c.name == "Hit_A");
                profile.armor = MakeMaterial("Knight Armor", shader, texture, 0.16f);
                profile.steel = MakeMaterial("Greatsword", shader, texture, 0.42f);
                Validate(profile);
                AssetDatabase.CreateAsset(profile, path);
                AssetDatabase.AddObjectToAsset(profile.armor, profile);
                AssetDatabase.AddObjectToAsset(profile.steel, profile);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
            // 旧版练习配置只补缺失的引用，不改动用户替换过的角色和已有片段。
            if (!profile.collapse && profile.model == AssetDatabase.LoadAssetAtPath<GameObject>(Knight))
            {
                profile.collapse = ReadClips("General").Single(c => c.name == "Death_A");
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
                Debug.Log($"[C11e] {profile.collapse.name} {profile.collapse.length:F3}s");
            }
            Validate(profile);
            Debug.Log("[G4e] INSTALL PASS");
        }

        private static Material MakeMaterial(string name, Shader shader, Texture2D texture, float smoothness)
        {
            var material = new Material(shader) { name = name };
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static void Validate(BossRigProfile profile)
        {
            if (!profile.Available) throw new InvalidOperationException("首领骨骼、材质或动作引用不完整。");
            var model = UnityEngine.Object.Instantiate(profile.model);
            try
            {
                var slot = model.transform.Find(profile.chest + "/" + profile.rightArm);
                profile.idle.SampleAnimation(model, 0);
                var start = slot.position;
                profile.chop.SampleAnimation(model, profile.chop.length * 0.3f);
                if (slot.position.y - start.y < 0.25f)
                    throw new InvalidOperationException("抬剑片段未驱动右手握点。");
                Debug.Log($"[G4e] skins {model.GetComponentsInChildren<SkinnedMeshRenderer>().Length}, lift {slot.position.y - start.y:F3}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(model);
            }
        }
    }
}
