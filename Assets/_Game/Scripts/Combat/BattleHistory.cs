using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Enemy;

namespace UnityARPG.Combat
{
    public sealed class DifficultyHistory
    {
        public int Attempts { get; private set; }
        public int Victories { get; private set; }
        public DateTimeOffset? FirstWin { get; private set; }
        public double? BestSeconds { get; private set; }

        internal void Include(string outcome, DateTimeOffset? date, double? seconds)
        {
            if (outcome == "Aborted") return;
            Attempts++;
            if (outcome != "Victory") return;
            Victories++;
            if (date.HasValue && (!FirstWin.HasValue || date.Value < FirstWin.Value)) FirstWin = date;
            if (seconds.HasValue && (!BestSeconds.HasValue || seconds.Value < BestSeconds.Value)) BestSeconds = seconds;
        }
    }

    public sealed class BattleHistory
    {
        private static readonly string[] Columns = ("schemaVersion,id,mode,difficulty,startedUtc,outcome,seconds,phaseOne,phaseTwo,"
            + "playerHealth,bossHealth,damageDealt,damageTaken,restored,doses,remainingDoses,blocks,guardBreaks,dodges,"
            + "parryAttempts,parries,fourCuts,continuationOffers,continuations,breaks,executions,spiritGained,spiritSpent,"
            + "spiritOverflow,attacks,incoming,build,config").Split(',');
        private readonly DifficultyHistory[] summaries = { new(), new(), new() };
        private readonly List<JObject> records = new();
        private readonly List<string> invalid = new();
        private readonly HashSet<Guid> ids = new();
        public bool Readable { get; private set; } = true;
        public int Count => records.Count;
        public IReadOnlyList<string> Invalid => invalid;
        public DifficultyHistory For(BossDifficulty difficulty) => summaries[(int)difficulty];

        internal static BattleHistory Read(string folder, string mode)
        {
            var history = new BattleHistory();
            try
            {
                if (File.Exists(folder)) history.Readable = false;
                if (!Directory.Exists(folder)) return history;
                foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
                {
                    try
                    {
                        if (new FileInfo(file).Length > 1024 * 1024 || !history.Include(file, mode))
                            history.invalid.Add(Path.GetFileName(file));
                    }
                    catch (Exception e) when (BattleArchive.IsFileError(e) || e is JsonException or FormatException or OverflowException)
                    {
                        history.invalid.Add(Path.GetFileName(file));
                    }
                }
            }
            catch (Exception e) when (BattleArchive.IsFileError(e))
            {
                history.Readable = false;
            }
            return history;
        }

        private bool Include(string file, string mode)
        {
            using var stream = new StreamReader(file, new UTF8Encoding(false, true));
            using var reader = new JsonTextReader(stream) { DateParseHandling = DateParseHandling.None, MaxDepth = 16 };
            var row = JObject.Load(reader);
            if (reader.Read() || !Guid.TryParseExact(row["id"]?.ToString(), "N", out var id)) return false;
            var version = row["schemaVersion"]?.ToString();
            if (version != null && version != "1") return false;
            if (row["mode"]?.ToString() != mode) return true;
            var key = row["difficulty"]?.ToString();
            var outcome = row["outcome"]?.ToString();
            if (!Enum.TryParse<BossDifficulty>(key, out var difficulty) || !Enum.IsDefined(typeof(BossDifficulty), difficulty)
                || difficulty.ToString() != key || outcome is not ("Victory" or "Defeat" or "MutualDefeat" or "Aborted"))
                return false;

            DateTimeOffset? date = null;
            if (row["startedUtc"] is JValue { Value: not null } whenStarted)
            {
                if (!DateTimeOffset.TryParse(whenStarted.ToString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var parsed)) return false;
                date = parsed;
            }
            double? seconds = null;
            if (row["seconds"] is JValue { Value: not null } duration)
            {
                if (duration.Type is not (JTokenType.Integer or JTokenType.Float)) return false;
                var value = (double)duration;
                if (!double.IsFinite(value) || value < 0 || value > TimeSpan.MaxValue.TotalSeconds) return false;
                seconds = value;
            }
            if (!ids.Add(id)) return true;
            For(difficulty).Include(outcome, date, seconds);
            records.Add(row);
            return true;
        }

        internal string Csv()
        {
            var text = new StringBuilder(string.Join(",", Columns)).AppendLine();
            foreach (var row in records)
            {
                for (var i = 0; i < Columns.Length; i++)
                {
                    if (i != 0) text.Append(',');
                    var field = row[Columns[i]];
                    if (field == null || field.Type == JTokenType.Null) continue;
                    var cell = field.Type == JTokenType.String ? field.ToString() : field.ToString(Formatting.None);
                    // 保护表格中的外部文本，保留嵌套的逐招数据，旧记录缺失列保持空白。
                    var trimmed = cell.TrimStart();
                    if (field.Type == JTokenType.String && trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
                        cell = "'" + cell;
                    text.Append('"').Append(cell.Replace("\"", "\"\"")).Append('"');
                }
                text.AppendLine();
            }
            return text.ToString();
        }
    }
}
