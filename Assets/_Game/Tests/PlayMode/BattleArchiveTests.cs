using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Tests
{
    public sealed class BattleArchiveTests
    {
        private string root;
        private BattleArchive archive;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Application.temporaryCachePath, "ACT-Records-" + Guid.NewGuid().ToString("N"));
            archive = new BattleArchive(root, "Test");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(root)) File.Delete(root);
            if (!Directory.Exists(root)) return;
            foreach (var path in Directory.GetFiles(root)) File.Delete(path);
            Directory.Delete(root);
        }

        private static BattleRecord Record(string outcome, double seconds, string difficulty = "Normal") => new()
        {
            id = Guid.NewGuid().ToString("N"), mode = "Test", difficulty = difficulty, outcome = outcome,
            startedUtc = "2026-12-30T00:10:00Z", seconds = seconds, config = "太刀,测试"
        };

        [Test]
        public void FailedSaveSurvivesRetryDuplicateAndSameSecond()
        {
            var first = Record("Victory", 33);
            File.WriteAllText(root, "阻止创建目录", Encoding.UTF8);
            Assert.That(archive.Save(first), Is.False);
            Assert.That(archive.Pending, Is.EqualTo(1));
            Assert.That(archive.ReadHistory().Readable, Is.False);
            File.Delete(root);
            Assert.That(archive.Retry() && archive.Save(first), Is.True);
            Assert.That(archive.Pending, Is.Zero);
            Assert.That(archive.Save(Record("Victory", 25)), Is.True);
            Assert.That(Directory.GetFiles(root).Length, Is.EqualTo(2));
            Assert.That(archive.ReadHistory().For(BossDifficulty.Normal).BestSeconds, Is.EqualTo(25));
        }

        [Test]
        public void SummaryAndCsvSkipBrokenRecordsAndPreserveUnknownColumns()
        {
            var older = Record("Victory", 45);
            older.startedUtc = "2026-12-29T23:59:00Z";
            foreach (var record in new[] { Record("Victory", 35), older, Record("Defeat", 8),
                         Record("MutualDefeat", 2), Record("Aborted", 3), Record("Defeat", 7, "Hard") })
                Assert.That(archive.Save(record), Is.True);
            var legacy = "{\"id\":\"" + Guid.NewGuid().ToString("N") +
                "\",\"mode\":\"Test\",\"difficulty\":\"Easy\",\"outcome\":\"Victory\"}";
            File.WriteAllText(Path.Combine(root, "legacy.json"), legacy, Encoding.UTF8);
            File.WriteAllText(Path.Combine(root, "copy.json"), legacy, Encoding.UTF8);
            File.WriteAllText(Path.Combine(root, "bad.json"), "{", Encoding.UTF8);
            var history = archive.ReadHistory();
            Assert.That(history.Count, Is.EqualTo(7));
            Assert.That(history.Invalid, Is.EquivalentTo(new[] { "bad.json" }));
            var normal = history.For(BossDifficulty.Normal);
            Assert.That(normal.Attempts, Is.EqualTo(4));
            Assert.That(normal.Victories, Is.EqualTo(2));
            Assert.That(normal.FirstWin.Value.UtcDateTime.Day, Is.EqualTo(29));
            Assert.That(normal.BestSeconds, Is.EqualTo(35));
            Assert.That(history.For(BossDifficulty.Easy).BestSeconds, Is.Null);
            Assert.That(history.For(BossDifficulty.Hard).Victories, Is.Zero);
            Assert.That(archive.Export(out var csv), Is.True);
            Assert.That(File.ReadAllLines(csv, Encoding.UTF8).Length, Is.EqualTo(8));
            Assert.That(File.ReadAllText(csv, Encoding.UTF8), Does.Contain("\"太刀,测试\""));
        }
    }
}
