using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace UnityARPG.Combat
{
    [Serializable]
    public sealed class MoveTotals
    {
        public string move;
        public int uses, hits, counters;
        public float damage;
    }

    [Serializable]
    public sealed class BattleRecord
    {
        public int schemaVersion = 1;
        public string id, build, config, mode, difficulty, startedUtc, outcome;
        public double seconds, phaseOne, phaseTwo;
        public float playerHealth, bossHealth, damageDealt, damageTaken, restored;
        public int doses, remainingDoses, blocks, guardBreaks, dodges, parryAttempts, parries;
        public int fourCuts, continuationOffers, continuations, breaks, executions;
        public double spiritGained, spiritSpent, spiritOverflow;
        public List<MoveTotals> attacks = new();
        public List<MoveTotals> incoming = new();

        internal static MoveTotals Move(List<MoveTotals> table, string name)
        {
            foreach (var item in table)
                if (item.move == name) return item;
            var row = new MoveTotals { move = name };
            table.Add(row);
            return row;
        }

        [JsonIgnore]
        public string Accuracy
        {
            get
            {
                int hits = 0, total = 0;
                foreach (var row in attacks)
                {
                    hits += row.hits;
                    total += row.uses;
                }
                return Ratio(hits, total);
            }
        }

        public static string Ratio(int hits, int total) => total <= 0 ? "—" : $"{100f * hits / total:0.#}%";
    }
}
