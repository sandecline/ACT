using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

namespace UnityARPG.Combat
{
    public sealed class BattleArchive
    {
        private readonly Dictionary<string, string> pending = new();
        private readonly string mode;
        public string Folder { get; }
        public int Pending => pending.Count;

        public BattleArchive(string folder, string mode)
        {
            Folder = folder;
            this.mode = mode;
        }

        public bool Save(BattleRecord record)
        {
            if (record == null || record.mode != mode || string.IsNullOrEmpty(record.outcome)
                || !Guid.TryParseExact(record.id, "N", out _)) return false;
            if (!pending.ContainsKey(record.id))
                pending.Add(record.id, JsonConvert.SerializeObject(record, Formatting.Indented));
            return Write(record.id);
        }

        public bool Retry()
        {
            foreach (var id in new List<string>(pending.Keys)) Write(id);
            return Pending == 0;
        }

        private bool Write(string id)
        {
            try
            {
                var path = Path.Combine(Folder, id + ".json");
                var payload = pending[id];
                if (File.Exists(path))
                {
                    // 已发布的同局内容可以重试，编号冲突时绝不覆盖另一份记录。
                    if (File.ReadAllText(path, Encoding.UTF8) != payload) return false;
                }
                else Publish(path, payload, false);
                pending.Remove(id);
                return true;
            }
            catch (Exception e) when (IsFileError(e))
            {
                return false;
            }
        }

        internal static bool IsFileError(Exception e) => e is IOException or UnauthorizedAccessException
            or NotSupportedException or ArgumentException or System.Security.SecurityException;

        private void Publish(string path, string contents, bool bom)
        {
            Directory.CreateDirectory(Folder);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, contents, new UTF8Encoding(bom));
                File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        public BattleHistory ReadHistory() => BattleHistory.Read(Folder, mode);

        public bool Export(out string path)
        {
            path = null;
            var history = ReadHistory();
            if (!history.Readable || history.Count == 0) return false;
            try
            {
                var name = $"Battles-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.csv";
                var output = Path.Combine(Folder, name);
                Publish(output, history.Csv(), true);
                path = output;
                return true;
            }
            catch (Exception e) when (IsFileError(e))
            {
                return false;
            }
        }
    }

    // 测试、编辑器试玩和独立版使用独立来源，训练与校验局不提交正式成绩。
    internal static class BattleJournal
    {
        private static BattleArchive archive;
        internal static string Mode => Application.isBatchMode || EncounterSelection.Preview
            ? "Validation" : Application.isEditor ? "Editor" : "Challenge";

        internal static BattleArchive Current => archive ??= new BattleArchive(
            Path.Combine(Application.persistentDataPath, "BattleRecords", Mode == "Challenge" ? "" : Mode), Mode);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            archive = null;
            validating = false;
        }

        private static bool validating;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static void UseValidationFolder(string output)
        {
            if (Mode != "Validation") return;
            archive = new BattleArchive(Path.Combine(output, "BattleRecords"), Mode);
            validating = true;
        }
#endif

        internal static void Submit(BattleRecord record)
        {
            if (record.mode != "Fallback" && (record.mode != "Validation" || validating)) Current.Save(record);
        }
    }
}
