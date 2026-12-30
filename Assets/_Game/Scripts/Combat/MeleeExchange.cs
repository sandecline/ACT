using System;
using System.Collections.Generic;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    public enum DuelOutcome { Ongoing, Victory, Defeat, MutualDefeat }

    // 当前练习场有一名主动近战敌人和若干被动目标。先采集双方，再按时间提交。
    [DefaultExecutionOrder(-85)]
    [DisallowMultipleComponent]
    public sealed class MeleeExchange : MonoBehaviour
    {
        private readonly List<DamageNotice> notices = new(33);
        private PlayerAttackController player;
        private ActorHealth playerHealth, enemyHealth;
        private EnemyAttackController enemy;
        internal ActorHealth Opponent => enemyHealth;
        internal ExecutionAction Execution => enemy ? enemy.Execution : null;
        internal BossGrab Grab => enemy ? enemy.Grab : null;
        private int sampledIaiFrame = -1;
        public DuelOutcome Outcome { get; private set; }
        public event Action<DuelOutcome> Decided;
        public BattleStatistics Statistics { get; private set; }
        internal event Action<bool> InteractionLanded;

        private void Awake()
        {
            player = GetComponent<PlayerAttackController>();
            playerHealth = GetComponent<ActorHealth>();
            if (playerHealth != null) playerHealth.Reset += ResetOutcome;
        }

        internal void Register(EnemyAttackController opponent, ActorHealth health)
        {
            if (enemyHealth != null) enemyHealth.Reset -= ResetOutcome;
            enemy = opponent;
            enemyHealth = health;
            enemyHealth.Reset += ResetOutcome;
            if (EncounterSelection.IsChallenge && enemy.Approach != null)
                Statistics = new BattleStatistics(player, opponent);
        }

        private void Start()
        {
            if (!EncounterSelection.IsChallenge || !enemy) return;
            // 正式对决只保留中央敌人，倒序遍历以允许侧靶在停用时注销。
            var targets = LockableTarget.ActiveTargets;
            for (var i = targets.Count - 1; i >= 0; i--)
                if (targets[i].gameObject != enemy.gameObject && targets[i].gameObject.scene == gameObject.scene)
                    targets[i].gameObject.SetActive(false);
        }

        private void ResetOutcome() => Outcome = DuelOutcome.Ongoing;

        // 识破窗完全在出刀前。敌人推进时间轴后、玩家踏步前先查接触，避免大帧用错方向和距离。
        internal void ResolveIaiWindow(double contactTime)
        {
            if (!isActiveAndEnabled || player == null || !player.isActiveAndEnabled || !player.Iai.InWindow(contactTime))
                return;
            sampledIaiFrame = Time.frameCount;
            var strike = enemy.CollectMelee();
            if (strike == null) return;
            strike.Stage(notices);
            Publish();
        }

        private void LateUpdate()
        {
            if (Grab?.Active == true)
            {
                if (Grab.Resolve(out var slam))
                {
                    notices.Add(slam);
                    Statistics?.Slam(slam.Applied);
                    InteractionLanded?.Invoke(false);
                    Publish();
                }
                return;
            }
            if (Execution?.Active == true)
            {
                if (Execution.Resolve(out var strike))
                {
                    notices.Add(strike);
                    Statistics?.ExecutionHit(strike.Applied);
                    InteractionLanded?.Invoke(true);
                    Publish();
                }
                return;
            }
            var incoming = sampledIaiFrame != Time.frameCount && enemy != null && enemy.isActiveAndEnabled
                ? enemy.CollectMelee() : null;
            var outgoing = player != null && player.isActiveAndEnabled ? player.CollectMelee() : null;
            if (outgoing == null && incoming == null) return;
            if (incoming != null && outgoing != null)
            {
                // 把浮点误差限制到微秒级，时间基准不依赖哪一方先执行 Update。
                var difference = outgoing.ContactTime - incoming.ContactTime;
                if (Math.Abs(difference) <= 0.000001)
                {
                    outgoing.Stage(notices);
                    incoming.Stage(notices);
                    Publish();
                    return;
                }
                if (difference > 0) (outgoing, incoming) = (incoming, outgoing);
            }
            if (outgoing != null)
            {
                outgoing.Stage(notices);
                Publish();
            }
            if (incoming != null)
            {
                incoming.Stage(notices);
                Publish();
            }
        }

        private void Publish()
        {
            if (notices.Count == 0) return;
            if (Outcome == DuelOutcome.Ongoing && playerHealth != null)
            {
                var playerDead = !playerHealth.IsAlive;
                var opponentDead = enemyHealth != null && !enemyHealth.IsAlive;
                if (playerDead || opponentDead)
                {
                    Outcome = playerDead ? opponentDead ? DuelOutcome.MutualDefeat : DuelOutcome.Defeat
                        : DuelOutcome.Victory;
                    Statistics?.Finish();
                    Decided?.Invoke(Outcome);
                }
            }
            for (var i = 0; i < notices.Count; i++) notices[i].Publish();
            notices.Clear();
        }

        private void OnDisable()
        {
            Execution?.Cancel();
            Grab?.Cancel();
        }

        private void OnApplicationQuit() => Statistics?.Finish(aborted: true);

        private void OnDestroy()
        {
            Statistics?.Dispose();
            if (playerHealth != null) playerHealth.Reset -= ResetOutcome;
            if (enemyHealth != null) enemyHealth.Reset -= ResetOutcome;
        }
    }
}
