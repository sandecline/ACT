using System;
using UnityEngine;
using UnityARPG.Combat;

namespace UnityARPG.Player
{
    // 以角色局部米制坐标描述刀柄与重心。姿态只读战斗状态，绝不移动玩家根节点。
    public struct KatanaPose
    {
        public Vector3 hand, hip, torso, leftStep, rightStep;
        public Quaternion angle;
        public float seat, support, leftToe, rightToe, drink;
        public bool flask;

        public static KatanaPose Guard => new()
        {
            hand = new Vector3(0.014f, 0.762f, 0.354f),
            angle = Quaternion.Euler(-41, -7, 0)
        };

        public static KatanaPose Ready => new()
        {
            seat = 1, support = 1, hip = new Vector3(-0.02f, -0.055f, 0),
            torso = new Vector3(15, -36, -4),
            leftStep = new Vector3(-0.025f, 0, -0.05f), rightStep = new Vector3(0.035f, 0, 0.04f),
            angle = Quaternion.identity
        };

        public static KatanaPose Mix(KatanaPose a, KatanaPose b, float t) => new()
        {
            hand = Vector3.Lerp(a.hand, b.hand, t), angle = Quaternion.Slerp(a.angle, b.angle, t),
            hip = Vector3.Lerp(a.hip, b.hip, t), torso = Vector3.Lerp(a.torso, b.torso, t),
            seat = Mathf.Lerp(a.seat, b.seat, t), support = Mathf.Lerp(a.support, b.support, t),
            leftStep = Vector3.Lerp(a.leftStep, b.leftStep, t), rightStep = Vector3.Lerp(a.rightStep, b.rightStep, t),
            leftToe = Mathf.Lerp(a.leftToe, b.leftToe, t), rightToe = Mathf.Lerp(a.rightToe, b.rightToe, t)
        };
    }

    public sealed class KatanaRig
    {
        private readonly KatanaRigProfile profile;
        private readonly Transform root, hips, spine, head, sleeveL, sleeveR, flask;
        private readonly Transform[] bones;
        private readonly Quaternion[] rest;
        private readonly Limb left, right, legL, legR;
        private readonly Quaternion headRest;
        private readonly Vector3 hipRest;
        private readonly IaiBladeTrail trail;
        private readonly Mesh longBlade, longSheath;
        private readonly KatanaAfterimage echoes;
        public Transform Root => root;
        internal KatanaPose CurrentPose { get; private set; }
        public Transform Grip { get; }
        public Transform Support { get; }
        public Transform Blade { get; }
        internal float BladeLength { get; }
        public Transform Sheath { get; }
        public bool Docked => Blade.parent == Sheath;
        // 测试和调试可能在下一帧移动后、姿态更新前读取目标，使用角色坐标保持相同采样时刻。
        private Vector3 supportLocal;
        public Vector3 SupportPoint => root.TransformPoint(supportLocal);
        public Renderer Body { get; }
        public float GripError => Vector3.Distance(Grip.position, Blade.position);
        public float SupportError => Vector3.Distance(Support.position, SupportPoint);

        public KatanaRig(Transform visual, KatanaRigProfile settings, float extension = 0)
        {
            profile = settings;
            root = UnityEngine.Object.Instantiate(profile.actor, visual, false).transform;
            root.name = "Fighter";
            root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var anim = root.GetComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // 取一次原始握刀姿态，保留手指弯曲和辅助骨权重，之后由局部姿态控制四肢。
            anim.keepAnimatorStateOnDisable = true;
            anim.Rebind();
            anim.Play(profile.gripState, 0, profile.gripTime);
            anim.Update(0);
            anim.enabled = false;
            Transform Bone(HumanBodyBones id) => anim.GetBoneTransform(id);
            hips = Bone(HumanBodyBones.Hips);
            spine = Bone(HumanBodyBones.Spine);
            head = Bone(HumanBodyBones.Head);
            hipRest = root.InverseTransformPoint(hips.position);
            headRest = Quaternion.Inverse(root.rotation) * head.rotation;
            left = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm),
                Bone(HumanBodyBones.LeftHand), Bone(HumanBodyBones.LeftShoulder));
            right = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm),
                Bone(HumanBodyBones.RightHand), Bone(HumanBodyBones.RightShoulder));
            legL = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
            legR = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
            bones = root.GetComponentsInChildren<Transform>(true);
            rest = new Quaternion[bones.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                var t = bones[i];
                rest[i] = t.localRotation;
                if (t.name == profile.leftSleeve) sleeveL = t;
                if (t.name == profile.rightSleeve) sleeveR = t;
            }
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (Array.IndexOf(profile.builtInWeapons, skin.name) >= 0) skin.enabled = false;
                else if (skin.enabled) Body = skin;
            }
            var reference = Quaternion.Euler(profile.referenceAngle);
            Grip = Socket(right.End, "RightGrip", profile.referenceGrip, reference);
            Support = Socket(left.End, "LeftGrip", profile.referenceGrip - reference * Vector3.forward * profile.gripSpacing, reference);
            if (extension > 0 && profile.katana.isReadable && profile.scabbard.isReadable)
            {
                longBlade = Extend(profile.katana, 0.112f, extension);
                longSheath = Extend(profile.scabbard, 0.174f, extension);
            }
            Sheath = Part(hips, "WaistSaya", longSheath ? longSheath : profile.scabbard);
            Sheath.SetLocalPositionAndRotation(profile.sheathOffset, Quaternion.Euler(profile.sheathAngle));
            Blade = Part(Grip, "HandKatana", longBlade ? longBlade : profile.katana);
            var bottle = Resources.Load<Mesh>("HealingFlask");
            if (bottle != null) flask = Part(root, "HealingFlask", bottle);
            BladeLength = (longBlade ? longBlade : profile.katana).bounds.max.z;
            trail = new IaiBladeTrail(Blade, profile.finishes[0], BladeLength);
            echoes = new KatanaAfterimage((SkinnedMeshRenderer)Body);
            Apply(KatanaPose.Guard);
        }

        // 只拉长刃身与鞘身，保留刀镡、双手握距、鞘口和腰间绑带。原始共享网格保持不变。
        private static Mesh Extend(Mesh source, float start, float extension)
        {
            var mesh = UnityEngine.Object.Instantiate(source);
            var vertices = mesh.vertices;
            var end = source.bounds.max.z;
            for (var i = 0; i < vertices.Length; i++)
                vertices[i].z += extension * Mathf.InverseLerp(start, end, vertices[i].z);
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        public void ReleaseMeshes()
        {
            echoes.Dispose();
            if (longBlade) UnityEngine.Object.Destroy(longBlade);
            if (longSheath) UnityEngine.Object.Destroy(longSheath);
        }

        private Transform Socket(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var socket = new GameObject(name).transform;
            socket.SetParent(parent, false);
            socket.SetPositionAndRotation(root.TransformPoint(position), root.rotation * rotation);
            return socket;
        }

        private Transform Part(Transform parent, string name, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = profile.finishes;
            return part.transform;
        }

        public void Apply(KatanaPose pose)
        {
            CurrentPose = pose;
            // 每帧从同一参考姿态求解，避免暂停、恢复或中断后累积旋转误差。
            for (var i = 1; i < bones.Length; i++) bones[i].localRotation = rest[i];
            hips.position = root.TransformPoint(hipRest + pose.hip);
            hips.localRotation *= Quaternion.Euler(0, pose.torso.y * 0.32f, 0);
            spine.localRotation *= Quaternion.Euler(pose.torso.x, pose.torso.y * 0.68f, pose.torso.z);
            head.rotation = root.rotation * Quaternion.Euler(pose.torso * 0.22f) * headRest;
            Foot(legL, -1, pose.leftStep, pose.leftToe);
            Foot(legR, 1, pose.rightStep, pose.rightToe);

            var seat = pose.seat;
            var dock = seat >= 0.999f;
            var parent = dock ? Sheath : Grip;
            if (Blade.parent != parent)
            {
                Blade.SetParent(parent, false);
                Blade.SetLocalPositionAndRotation(dock ? Vector3.back * 0.08f : Vector3.zero, Quaternion.identity);
            }
            var handle = Sheath.TransformPoint(Vector3.back * 0.08f);
            var hand = Vector3.Lerp(root.TransformPoint(pose.hand + pose.hip), handle, seat);
            var rotation = Quaternion.Slerp(root.rotation * pose.angle, Sheath.rotation, seat);
            Arm(right, 1, Grip, hand, rotation, seat);
            var second = Blade.TransformPoint(Vector3.back * profile.gripSpacing);
            var support = Vector3.Lerp(second, Sheath.TransformPoint(Vector3.forward * 0.036f), pose.support);
            if (pose.flask)
            {
                var sip = root.TransformPoint(new Vector3(-0.046f, 1.105f, 0.298f) + pose.hip);
                support = Vector3.Lerp(support, sip, pose.drink);
            }
            supportLocal = root.InverseTransformPoint(support);
            Arm(left, -1, Support, support, Quaternion.Slerp(Blade.rotation,
                root.rotation * Quaternion.Euler(-12, 30, -10), pose.support), 0);
            if (flask != null)
            {
                if (flask.gameObject.activeSelf != pose.flask) flask.gameObject.SetActive(pose.flask);
                if (pose.flask)
                    flask.SetPositionAndRotation(Support.position, root.rotation *
                        Quaternion.Euler(-90 - 108 * pose.drink, -31, 0));
            }
            FollowSleeve(sleeveL, left, -1);
            FollowSleeve(sleeveR, right, 1);
        }

        private void FollowSleeve(Transform sleeve, Limb arm, int side)
        {
            if (sleeve == null) return;
            sleeve.position = arm.Middle.position + root.rotation * new Vector3(0.026f * side, -0.06f, 0);
            sleeve.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(root.forward,
                Vector3.ProjectOnPlane(arm.End.position - arm.Middle.position, root.up), root.up) * 0.4f, root.up) * sleeve.rotation;
        }

        private void Arm(Limb arm, int side, Transform socket, Vector3 contact, Quaternion orientation, float reach)
        {
            var wristRotation = orientation * Quaternion.Inverse(socket.localRotation);
            var wrist = contact - wristRotation * Vector3.Scale(arm.End.lossyScale, socket.localPosition);
            // 跨身握住腰间刀柄时，锁骨随手臂前送，避免只靠小臂硬拉。
            arm.Reach(wrist, Mathf.Max(27 * reach, 18 * Mathf.InverseLerp(0.36f, 0.54f, CurrentPose.hand.z)));
            arm.Solve(wrist, root.rotation * new Vector3(side * 0.68f, -1, -0.3f));
            arm.End.rotation = wristRotation;
        }

        private void Foot(Limb leg, int side, Vector3 step, float pitch)
        {
            var position = new Vector3(side * 0.137f, 0.09f, side * 0.086f) + step;
            var rotation = root.rotation * Quaternion.Euler(pitch, 10 * side, 0) * Quaternion.Euler(-68.7f, 0, 180);
            leg.Solve(root.TransformPoint(position), root.rotation * new Vector3(side * 0.3f, 0, 1));
            leg.End.rotation = rotation;
        }

        internal void SampleTrail(IaiCounter iai, AttackPhase phase, float progress)
        {
            if (iai.Active) trail.Sample(iai, phase, progress);
            else trail.Clear();
            if (iai.Active && iai.Level == 3) echoes.Sample(phase, progress);
            else echoes.Clear();
        }

        internal void Clear()
        {
            trail.Clear();
            echoes.Clear();
        }

        // 余弦定理确定肘膝位置。目标超过臂长时限制到可达半径，不拉长骨骼。
        private sealed class Limb
        {
            private readonly Transform top, shoulder;
            private readonly float length;
            public readonly Transform Middle, End;

            public Limb(Transform top, Transform middle, Transform end, Transform shoulder = null)
            {
                this.shoulder = shoulder;
                length = Vector3.Distance(top.position, middle.position) + Vector3.Distance(middle.position, end.position);
                this.top = top;
                Middle = middle;
                End = end;
            }

            public void Reach(Vector3 goal, float degrees)
            {
                if (shoulder == null) return;
                var excess = Vector3.Distance(top.position, goal) - length;
                degrees = Mathf.Max(degrees, Mathf.Min(34, excess * 510));
                if (degrees <= 0) return;
                var turn = Quaternion.FromToRotation(top.position - shoulder.position, goal - shoulder.position);
                shoulder.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, degrees) * shoulder.rotation;
            }

            public void Solve(Vector3 goal, Vector3 pole)
            {
                var origin = top.position;
                var a = Vector3.Distance(origin, Middle.position);
                var b = Vector3.Distance(Middle.position, End.position);
                var forward = (goal - origin).normalized;
                var distance = Mathf.Clamp(Vector3.Distance(origin, goal), Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
                var along = (distance * distance + a * a - b * b) / (2 * distance);
                var offset = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                var bend = Vector3.ProjectOnPlane(pole, forward).normalized;
                var elbow = forward * along + bend * offset;
                top.rotation = Quaternion.FromToRotation(Middle.position - origin, elbow) * top.rotation;
                var toTip = origin + forward * distance - Middle.position;
                Middle.rotation = Quaternion.FromToRotation(End.position - Middle.position, toTip) * Middle.rotation;
            }
        }
    }
}
