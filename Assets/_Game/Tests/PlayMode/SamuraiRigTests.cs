#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public sealed class SamuraiRigTests
    {
        [UnityTest]
        public IEnumerator DrawSwordHandsOffOneVisibleBladeAndReturnsSheathToHip()
        {
            yield return CheckMotion(true);
        }

        [UnityTest]
        public IEnumerator RunMovesLegsWithoutRootTravelOrVisibleWeapon()
        {
            yield return CheckMotion(false);
        }

        // 在隔离位置实播作者的两个预制体。只检查资源自身，不改变战斗场景与角色控制器。
        private static IEnumerator CheckMotion(bool draw)
        {
            const string root = "Assets/Oedo TIME!/SamuraiFreeModel/Prefabs/";
            if (!AssetDatabase.IsValidFolder("Assets/Oedo TIME!"))
                Assert.Ignore("当前机器没有本地试用包，请参阅 Docs/AssetSources.md。");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root +
                (draw ? "SamuraiFreeModel_Katana.prefab" : "SamuraiFreeModel.prefab"));
            Assert.That(prefab, Is.Not.Null);
            var step = Time.captureDeltaTime;
            var stage = new GameObject("G4a motion check");
            try
            {
                Time.captureDeltaTime = 1f / 60;
                stage.transform.position = new Vector3(80, 0, 80);
                var actor = Object.Instantiate(prefab, stage.transform, false);
                var animator = actor.GetComponentInChildren<Animator>();
                Assert.That(animator.isHuman && !animator.applyRootMotion, Is.True);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var origin = actor.transform.position;
                var bones = actor.GetComponentsInChildren<Transform>(true);
                Transform Bone(string name) => bones.Single(b => b.name == name);
                var hip = Bone("bone_sword");
                var left = Bone("bone_sword_lhand");
                var right = Bone("bone_sword_hand");
                var sheath = Bone("bone_sheath");
                var held = Bone("bone_sheath_hand");
                var joint = animator.GetBoneTransform(draw ? HumanBodyBones.RightHand : HumanBodyBones.RightFoot);
                var camera = new GameObject("Rig camera").AddComponent<Camera>();
                camera.transform.SetParent(stage.transform, false);
                camera.transform.localPosition = new Vector3(2.6f, 1.38f, 4);
                camera.transform.LookAt(origin + Vector3.up * 0.8f);
                camera.orthographic = true;
                camera.orthographicSize = 1.04f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 8;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
                var light = new GameObject("Rig key").AddComponent<Light>();
                light.transform.SetParent(stage.transform, false);
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(35, 205, 0);
                light.intensity = 1.5f;
                yield return null;
                yield return null;
                var first = joint.position;
                var travel = 0f;
                var early = false;
                var late = false;
                using var view = new UiEvidenceCapture.View(1120, 840, camera);
                for (var i = 0; i < 100; i++)
                {
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    Assert.That(state.IsName(draw ? "Samurai_DrawSword" : "Samurai_Run"), Is.True);
                    var time = state.normalizedTime;
                    travel = Mathf.Max(travel, Vector3.Distance(first, joint.position));
                    Assert.That(Vector3.Distance(origin, actor.transform.position), Is.LessThan(0.001f));
                    if (!early && time >= 0.30f)
                    {
                        early = true;
                        if (draw)
                        {
                            Assert.That(Visible(left) && !Visible(right) && !Visible(hip), Is.True);
                            Assert.That(Visible(held) && !Visible(sheath), Is.True);
                        }
                        view.Save(draw ? "Character/DrawStart.png" : "Character/Run.png");
                    }
                    if (time >= 0.86f)
                    {
                        late = true;
                        if (draw)
                        {
                            Assert.That(Visible(right) && !Visible(left) && !Visible(hip), Is.True);
                            Assert.That(Visible(sheath) && !Visible(held), Is.True);
                            view.Save("Character/DrawEnd.png");
                        }
                        break;
                    }
                    if (!draw && time > 0.08f)
                        Assert.That(Visible(left) || Visible(hip) || Visible(right) || Visible(sheath) || Visible(held), Is.False);
                    yield return null;
                }
                Assert.That(early && late, Is.True);
                Assert.That(travel, Is.GreaterThan(0.06f));
            }
            finally
            {
                Object.Destroy(stage);
                Time.captureDeltaTime = step;
            }
        }

        private static bool Visible(Transform bone) => bone.localScale.sqrMagnitude > 0.01f;
    }
}
#endif
