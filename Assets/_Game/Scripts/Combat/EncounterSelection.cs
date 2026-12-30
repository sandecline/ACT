using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 场景间只保留已经成功发起的对局选择，资源和训练开关留在场景实例中。
    public static class EncounterSelection
    {
        public static BossDifficulty? Challenge { get; private set; }
        public static BossStrike Drill { get; private set; }
        public static bool IsChallenge => Challenge.HasValue;
        internal static bool Preview { get; } = System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(), "-unityarpg-boss") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Choose(null);
            BeginScene();
        }

        private static BossDifficulty? nextDifficulty;
        private static BossStrike nextDrill;

        // 每次场景只消费一次请求。直接从编辑器或测试加载的新局不会继承上一次模式。
        internal static void BeginScene()
        {
            Challenge = nextDifficulty;
            Drill = nextDrill;
            Choose(null);
        }

        internal static void Choose(BossDifficulty? difficulty, BossStrike drill = BossStrike.None)
        {
            nextDifficulty = difficulty;
            nextDrill = difficulty.HasValue ? BossStrike.None : drill;
        }
    }
}
