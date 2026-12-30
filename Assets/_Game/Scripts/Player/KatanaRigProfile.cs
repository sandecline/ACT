using UnityEngine;

namespace UnityARPG.Player
{
    // 角色特有的比例、握把偏移与原有配件留在表现配置里，战斗层只认识动作和时序。
    public sealed class KatanaRigProfile : ScriptableObject
    {
        public const string Resource = "KatanaPractice";
        public GameObject actor;
        public string gripState = "Base Layer.Samurai_DrawSword";
        [Range(0, 1)] public float gripTime = 0.91f;
        public string[] builtInWeapons = { "katana", "katana_hand", "katana_lhand", "saya", "saya_hand" };
        public string leftSleeve = "c_sode_00.l", rightSleeve = "c_sode_00.r";
        public Vector3 referenceGrip = new(0.004f, 0.76f, 0.365f);
        public Vector3 referenceAngle = new(-44, 0, 0);
        public Vector3 sheathOffset = new(-0.19f, 0.075f, 0.138f);
        public Vector3 sheathAngle = new(15, -149, -26);
        [Min(0.01f)] public float gripSpacing = 0.142f;
        public Mesh katana, scabbard;
        public Material[] finishes;
        public bool Available => actor != null && katana != null && scabbard != null && finishes?.Length == 4
            && actor.TryGetComponent<Animator>(out var animator) && animator.runtimeAnimatorController != null
            && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;
    }
}
