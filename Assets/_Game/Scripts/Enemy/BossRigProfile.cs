using UnityEngine;

namespace UnityARPG.Enemy
{
    // 同构替换只改这份外观配置。异构骨架需先准备与其路径匹配的动画和握点。
    public sealed class BossRigProfile : ScriptableObject
    {
        public const string Resource = "BossPractice";
        public GameObject model, sword;
        public Material armor, steel;
        [Min(0.01f)] public float bodyScale = 1.08f, swordScale = 1f;
        public string torso = "Knight_Body";
        public string chest = "Rig_Medium/root/hips/spine/chest";
        public string rightArm = "upperarm.r/lowerarm.r/wrist.r/hand.r/handslot.r";
        public string leftArm = "upperarm.l/lowerarm.l/wrist.l/hand.l/handslot.l";
        // 剑身沿本地 +Y，右手握靠近剑首的一端，左手紧邻护手。
        public float rightGrip = -0.145f, leftGrip = 0.035f;
        public Vector3 guardCenter = new(0.17f, 1.12f, 0.86f);
        public Vector3 raisedCenter = new(-0.42f, 1.57f, 0.38f);
        public Vector3 raisedDirection = new(-0.45f, 0.87f, -0.24f);
        public AnimationClip idle, walk, retreat, hit, guard, brace, shoulder;
        public AnimationClip slice, chop, thrust, spin;
        public AnimationClip collapse;

        public bool Available => model && sword && armor && steel && bodyScale > 0 && swordScale > 0
            && idle && walk && retreat && hit && guard && brace && shoulder && slice && chop && thrust && spin
            && model.transform.Find(torso)?.GetComponent<SkinnedMeshRenderer>()
            && model.transform.Find(chest) && HasArm(rightArm) && HasArm(leftArm)
            && sword.GetComponentInChildren<MeshRenderer>(true)
            && !model.GetComponentInChildren<Collider>(true) && !sword.GetComponentInChildren<Collider>(true);

        private bool HasArm(string path) => !string.IsNullOrEmpty(path) && path.Split('/').Length >= 3
            && model.transform.Find(chest + "/" + path);
    }
}
