using System;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 只在首领挑战接战后监听已经提交的动作。训练没有统计实例，也不会污染历史。
    public sealed class BattleStatistics : IDisposable
    {
        private readonly PlayerAttackController player;
        private readonly EnemyAttackController enemy;
        private readonly PlayerDodgeController dodge;
        private readonly DamageReceiver hero, boss;
        private MoveTotals outgoing, incoming;
        private bool dealt, hurt, parryCounted;
        private double? secondAt;
        private float priorDamage, priorTaken, priorHealing;
        private int priorDoses;
        private double priorGain, priorSpend, priorOverflow;

        public BattleRecord Record { get; private set; }
        public bool Complete => Record?.outcome != null;
        private bool Recording => Record != null && !Complete;

        internal BattleStatistics(PlayerAttackController attacks, EnemyAttackController opponent)
        {
            player = attacks;
            enemy = opponent;
            dodge = player.GetComponent<PlayerDodgeController>();
            hero = player.GetComponent<DamageReceiver>();
            boss = enemy.GetComponent<DamageReceiver>();
            enemy.Approach.Engaged += Begin;
        }

        private void Begin()
        {
            if (Record != null) return;
            Record = new BattleRecord
            {
                id = Guid.NewGuid().ToString("N"),
                build = Application.version + "/" + Application.buildGUID,
                config = player.ConfigVersion,
                mode = player.UsedConfigFallback ? "Fallback" : BattleJournal.Mode,
                difficulty = EncounterSelection.Challenge.Value.ToString(),
                startedUtc = DateTime.UtcNow.ToString("O")
            };
            priorDamage = boss.TotalDamage;
            priorTaken = hero.TotalDamage;
            priorHealing = player.Healing.TotalRestored;
            priorDoses = player.Healing.Used;
            priorGain = player.Spirit.Gained;
            priorSpend = player.Spirit.Spent;
            priorOverflow = player.Spirit.Overflow;
            player.Strikes.Began += PlayerStarted;
            player.Strikes.Resolved += PlayerResolved;
            enemy.Strikes.Began += BossStarted;
            enemy.Strikes.Resolved += BossResolved;
            player.Combo.ContinuationOffered += Offer;
            player.Combo.ContinuationTaken += Continue;
            player.Defense.ParryStarted += Parry;
            dodge.DodgeStarted += Dodge;
            enemy.Posture.Broken += Break;
            if (enemy.BattlePhase != null) enemy.BattlePhase.EnteredSecond += Second;
            hero.Health.Died += End;
            boss.Health.Died += End;
        }

        private void PlayerStarted()
        {
            if (!Recording) return;
            var kind = player.CurrentKind;
            var key = kind switch
            {
                AttackKind.Light => "Light" + (player.CurrentAttackIndex + 1),
                AttackKind.Iai => player.Iai.Level == 0 ? "IaiNormal" : "Iai" + player.Iai.Level,
                _ => kind.ToString()
            };
            if (kind == AttackKind.Light && player.CurrentAttackIndex == 3) Record.fourCuts++;
            StartOutgoing(key);
        }

        private void StartOutgoing(string key)
        {
            outgoing = BattleRecord.Move(Record.attacks, key);
            outgoing.uses++;
            dealt = false;
        }

        internal void BeginExecution()
        {
            if (Recording) StartOutgoing("Execution");
        }

        internal void ExecutionHit(float damage)
        {
            if (!Recording) return;
            Record.executions++;
            PlayerResolved(DefenseResult.Unprotected, damage);
        }

        private void PlayerResolved(DefenseResult result, float amount)
        {
            if (!Recording || outgoing == null || amount <= 0) return;
            // 命中率按造成扣血的出招数，伤害按每个受击目标的实际损失。
            if (!dealt) outgoing.hits++;
            dealt = true;
            outgoing.damage += amount;
        }

        private void BossStarted()
        {
            if (!Recording) return;
            incoming = BattleRecord.Move(Record.incoming, enemy.CurrentStrike.ToString());
            incoming.uses++;
            hurt = parryCounted = false;
        }

        internal void Slam(float damage) => BossResolved(DefenseResult.Unprotected, damage);

        private void BossResolved(DefenseResult result, float amount)
        {
            if (!Recording || incoming == null) return;
            switch (result)
            {
                case DefenseResult.Blocked: Record.blocks++; break;
                case DefenseResult.GuardBroken: Record.guardBreaks++; break;
                case DefenseResult.Parried:
                    if (!parryCounted) Record.parryAttempts++;
                    Record.parries++;
                    break;
                case DefenseResult.Countered:
                    if (outgoing != null) outgoing.counters++;
                    break;
            }
            if (amount <= 0) return;
            if (!hurt) incoming.hits++;
            hurt = true;
            incoming.damage += amount;
        }

        private void Parry()
        {
            if (!Recording || !enemy.CanParry || enemy.Phase is not (AttackPhase.Windup or AttackPhase.Active)) return;
            Record.parryAttempts++;
            parryCounted = true;
        }

        private void Offer() { if (Recording) Record.continuationOffers++; }
        private void Continue() { if (Recording) Record.continuations++; }
        private void Dodge() { if (Recording) Record.dodges++; }
        private void Break() { if (Recording) Record.breaks++; }
        private void Second() { if (Recording) secondAt = enemy.Approach.Elapsed; }
        private void End() => Finish();

        // 双方当帧的扣血已提交，死亡通知、结果页、退出和重开可安全地重复请求收尾。
        internal void Finish(bool aborted = false)
        {
            if (!Recording) return;
            var dead = !hero.Health.IsAlive;
            var defeated = !boss.Health.IsAlive;
            if (!dead && !defeated && !aborted) return;
            var r = Record;
            r.outcome = dead ? defeated ? "MutualDefeat" : "Defeat" : defeated ? "Victory" : "Aborted";
            r.seconds = enemy.Approach.Elapsed;
            r.phaseOne = Math.Min(secondAt ?? r.seconds, r.seconds);
            r.phaseTwo = r.seconds - r.phaseOne;
            r.playerHealth = hero.Health.Current;
            r.bossHealth = boss.Health.Current;
            r.damageDealt = boss.TotalDamage - priorDamage;
            r.damageTaken = hero.TotalDamage - priorTaken;
            r.doses = player.Healing.Used - priorDoses;
            r.remainingDoses = player.Healing.Remaining;
            r.restored = player.Healing.TotalRestored - priorHealing;
            r.spiritGained = player.Spirit.Gained - priorGain;
            r.spiritSpent = player.Spirit.Spent - priorSpend;
            r.spiritOverflow = player.Spirit.Overflow - priorOverflow;
            BattleJournal.Submit(r);
        }

        public void Dispose()
        {
            if (enemy) enemy.Approach.Engaged -= Begin;
            if (Record == null) return;
            player.Strikes.Began -= PlayerStarted;
            player.Strikes.Resolved -= PlayerResolved;
            enemy.Strikes.Began -= BossStarted;
            enemy.Strikes.Resolved -= BossResolved;
            player.Combo.ContinuationOffered -= Offer;
            player.Combo.ContinuationTaken -= Continue;
            player.Defense.ParryStarted -= Parry;
            dodge.DodgeStarted -= Dodge;
            enemy.Posture.Broken -= Break;
            if (enemy.BattlePhase != null) enemy.BattlePhase.EnteredSecond -= Second;
            hero.Health.Died -= End;
            boss.Health.Died -= End;
        }
    }
}
