#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public sealed class KatanaRigTests
    {
        [UnityTest]
        public IEnumerator GripsFollowHandsAndWaistWithoutDuplicateWeapons()
        {
            var profile = Resources.Load<KatanaRigProfile>(KatanaRigProfile.Resource);
            if (!profile || !profile.actor) Assert.Ignore("本机缺少 G4a 试用角色或 G4b 配置。");
            var stage = new GameObject("G4b");
            KatanaRig rig = null;
            stage.transform.position = new Vector3(60, 0, 40);
            try
            {
                rig = new KatanaRig(stage.transform, profile);
                var camera = new GameObject("Pose camera").AddComponent<Camera>();
                camera.transform.SetParent(stage.transform, false);
                camera.orthographic = true;
                camera.orthographicSize = 1.01f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 8;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
                var key = new GameObject("Key").AddComponent<Light>();
                key.transform.SetParent(stage.transform, false);
                key.type = LightType.Directional;
                key.transform.rotation = Quaternion.Euler(35, 150, 0);
                key.intensity = 1.25f;
                yield return null;
                using var view = new UiEvidenceCapture.View(960, 800, camera);
                Assert.That(rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>().Count(s => s.enabled), Is.EqualTo(1));
                var solid = rig.Root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                Assert.That(solid.Select(r => r.transform), Is.EquivalentTo(new[] { rig.Blade, rig.Sheath }));
                Assert.That(rig.Root.GetComponentInChildren<Collider>(), Is.Null);
                foreach (var ready in new[] { false, true, false })
                {
                    rig.Apply(ready ? KatanaPose.Ready : KatanaPose.Guard);
                    yield return null;
                    var name = ready ? "Ready" : "Guard";
                    foreach (var side in new[] { false, true })
                    {
                        camera.transform.localPosition = side ? new Vector3(-4, 1.13f, 1.2f) : new Vector3(1, 1.1f, 4);
                        camera.transform.LookAt(stage.transform.position + Vector3.up * 0.78f);
                        view.Save($"Character/{name}{(side ? "Side" : "Front")}.png");
                    }
                    Debug.Log($"[G4b] {name} 右手 {rig.GripError:F4} 左手 {rig.SupportError:F4} 位置 {rig.Grip.position - stage.transform.position:F3}");
                    Assert.That(rig.Docked, Is.EqualTo(ready));
                    Assert.That(rig.GripError, Is.LessThan(0.025f));
                    Assert.That(rig.SupportError, Is.LessThan(0.025f));
                    if (ready)
                    {
                        Assert.That(Vector3.Distance(rig.Sheath.position, rig.Blade.TransformPoint(Vector3.forward * 0.08f)),
                            Is.LessThan(0.004f));
                        stage.transform.Rotate(0, 50, 0);
                        rig.Apply(KatanaPose.Ready);
                        Assert.That(rig.GripError, Is.LessThan(0.025f));
                        stage.transform.rotation = Quaternion.identity;
                    }
                }
            }
            finally
            {
                rig?.ReleaseMeshes();
                Object.Destroy(stage);
            }
        }
    }
}
#endif
