using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace UnityARPG.Combat
{
    internal static class CombatConfigJson
    {
        public static JObject ReadRoot(string path)
        {
            var root = JObject.Parse(File.ReadAllText(path, new UTF8Encoding(false, true)), new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            var version = root["schemaVersion"];
            if (version != null && (version.Type != JTokenType.Integer || version.ToString() != "1"))
                throw new JsonException("schemaVersion 仅支持整数 1。");
            var revision = root["revision"];
            if (revision != null && (revision.Type != JTokenType.Integer
                || !int.TryParse(revision.ToString(), out var number) || number < 1))
                throw new JsonException("revision 应为正整数，旧文件可省略。");
            return root;
        }

        public static bool IsReadError(Exception error) => error is IOException || error is UnauthorizedAccessException
            || error is JsonException || error is DecoderFallbackException || error is OverflowException;

        public static void CheckFields(JObject fields, params string[] names)
        {
            foreach (var property in fields.Properties())
                if (Array.IndexOf(names, property.Name) < 0)
                    throw new JsonException($"未知配置项 {property.Path}。");
        }

        public static float? ReadNumber(JToken token, float min, float max = float.MaxValue)
        {
            if (token == null || token.Type == JTokenType.Null)
                return null;
            if (token.Type != JTokenType.Float && token.Type != JTokenType.Integer)
                throw new JsonException($"{token.Path} 应为数值或 null。");
            var value = (float)token;
            if (!float.IsFinite(value) || value < min || value > max)
                throw new JsonException($"{token.Path} 超出有效范围 [{min}, {max}]。");
            return value;
        }

        public static float? ReadSeconds(JToken token, float min = 0)
        {
            var value = ReadNumber(token, min);
            if (value.HasValue && value.Value + 0.01f == value.Value)
                throw new JsonException($"{token.Path} 超出计时精度。");
            return value;
        }
    }

    // 同一运行会话保留最近一次完整解析的结果，单个字段出错也不发布部分覆盖。
    internal sealed class CombatConfigFile<T> where T : class
    {
        private readonly string path;
        private T lastValid;
        private string description;

        public CombatConfigFile(string path)
        {
            this.path = path;
        }

        public T Load(string label, Func<JObject, T> parse, Func<T, string> describe = null,
            string defaults = "场景与资产默认值")
        {
            try
            {
                var root = CombatConfigJson.ReadRoot(path);
                var next = parse(root);
                var summary = describe != null ? describe(next) : root.ToString(Formatting.None);
                if (summary != description)
                    Debug.Log($"{label}配置 [{path}] v1，覆盖 {summary}");
                description = summary;
                lastValid = next;
                return next;
            }
            catch (Exception error) when (CombatConfigJson.IsReadError(error))
            {
                var fallback = lastValid == null ? defaults : $"上一次有效配置 v1，覆盖 {description}";
                Debug.LogWarning($"{label}配置读取失败 [{path}]，使用{fallback}。{error.Message}");
                return lastValid;
            }
        }
    }
}
