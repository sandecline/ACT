using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator AwaitNewCombat()
        {
            for (var i = 0; i < 180 && (player || !GameObject.Find("Player")); i++) yield return null;
            Assert.That(player == null, Is.True);
            Time.captureDeltaTime = 1f / 60;
            player = GameObject.Find("Player").transform;
            reader = player.GetComponent<PlayerInputReader>();
            motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            yield return Frames(3);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
        }

        private IEnumerator ReturnToModes(string button)
        {
            yield return UiClick(Pause.transform, button);
            for (var i = 0; i < 180 && !Object.FindFirstObjectByType<MainMenuController>(); i++) yield return null;
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true);
            yield return Frames(3);
            Assert.That(EncounterSelection.IsChallenge, Is.False);
            Assert.That(EncounterSelection.Drill, Is.EqualTo(BossStrike.None));
        }

        [UnityTest]
        public IEnumerator EncounterModesNormalIaiRecordsCounterAndActualLethalDamage()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup("{}", "{}", @"{""bossTactics"":{""normal"":{""health"":15}}}");
            yield return TogglePause();
            yield return ReturnToModes("ReturnMainMenu");
            var main = Object.FindFirstObjectByType<MainMenuController>();
            yield return UiClick(main.transform, "OpenChallenge");
            yield return UiClick(main.transform, "ChallengeNormal");
            yield return AwaitNewCombat();

            // 警戒圈外空挥收刀，接战后只用普通识破取胜，区分化解、命中和实际扣血。
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return PressTechnique();
            yield return WaitForSheathed();
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Teleport(new Vector3(0, 0, 3.35f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            var enemy = EnemyAttack;
            for (var i = 0; i < 150 && enemy.Elapsed < enemy.Timing.Windup - 0.09f; i++) yield return null;
            yield return TapIai();
            var stats = Attack.Exchange.Statistics;
            for (var i = 0; i < 60 && !stats.Complete; i++) yield return null;
            var record = stats.Record;
            Assert.That(record.outcome, Is.EqualTo("Victory"));
            var normal = record.attacks.Find(move => move.move == "IaiNormal");
            Assert.That(normal, Is.Not.Null);
            Assert.That((normal.uses, normal.counters, normal.hits), Is.EqualTo((1, 1, 1)));
            Assert.That(normal.damage, Is.EqualTo(15));
            Assert.That(record.damageTaken, Is.Zero);
            Assert.That(record.spiritGained, Is.EqualTo(50));
            Assert.That(record.spiritSpent, Is.Zero);
        }

        [UnityTest]
        public IEnumerator EncounterModesSameFrameLethalExchangeCountsBothHitsOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup(@"{""light1"":{""windup"":0.234375}}", "{}",
                @"{""windup"":0.25,""bossTactics"":{""normal"":{""health"":10}}}");
            yield return TogglePause();
            yield return ReturnToModes("ReturnMainMenu");
            var main = Object.FindFirstObjectByType<MainMenuController>();
            yield return UiClick(main.transform, "OpenChallenge");
            yield return UiClick(main.transform, "ChallengeNormal");
            yield return AwaitNewCombat();
            Time.captureDeltaTime = 1f / 64;
            Assert.That(PlayerReceiver.TryReceiveDamage(90), Is.True);
            yield return Frames(24);
            Teleport(new Vector3(0, 0, 3.35f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ClickLight();
            yield return CrossExchange();
            var stats = Attack.Exchange.Statistics;
            Assert.That(stats.Record.outcome, Is.EqualTo("MutualDefeat"));
            Assert.That(stats.Record.damageDealt, Is.EqualTo(10));
            Assert.That(stats.Record.damageTaken, Is.EqualTo(10));
            Assert.That(stats.Record.attacks[0].hits, Is.EqualTo(1));
            Assert.That(stats.Record.incoming[0].damage, Is.EqualTo(10));
            Assert.That(stats.Record.attacks[0].move, Is.EqualTo("Light1"));
            var summary = Pause.transform.Find("DeathPanel/ChallengeSummary/SummaryValues").GetComponent<Text>();
            Assert.That(summary.text, Does.Contain("承受伤害    10\n"));
            Assert.That(Pause.transform.Find("DeathPanel/DeathTitle").GetComponent<Text>().text, Is.EqualTo("同归于尽"));
            yield return Frames(47);
            UiEvidenceCapture.Save("Modes/DoubleFall.png");
            yield return Frames(35);
            Assert.That(Pause.ResultsRevealed, Is.True);
            UiEvidenceCapture.Save("Modes/MutualDefeat.png");
            yield return ReturnToModes("DeathReturnMain");
            Assert.That(stats.Record.outcome, Is.EqualTo("MutualDefeat"));
        }

        [UnityTest]
        public IEnumerator EncounterModesDamageSettingsAndActualHealthLoss()
        {
            using var prefs = new PreferenceScope();
            PlayerPrefs.SetString(GamePreferences.StorageKey, "{\"sensitivity\":1}");
            GamePreferences.Reload();
            Assert.That(GamePreferences.Current.trainingDamageNumbers, Is.True);
            Assert.That(GamePreferences.Current.challengeDamageNumbers, Is.False);
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            Teleport(new Vector3(0, 0, 2));
            yield return Frames(10);
            Assert.That(enemy.TryReceiveDamage(200), Is.True);
            yield return Frames(3);
            var number = Object.FindFirstObjectByType<CombatHudController>().transform.Find("DamageNumber");
            Assert.That(number.GetComponent<Text>().text, Is.EqualTo("100"));
            UiEvidenceCapture.Save("Modes/Numbers.png");
            yield return OpenPauseSettings();
            yield return UiClick(Settings.transform, "TrainingNumbers");
            yield return UiClick(Settings.transform, "ChallengeNumbers");
            yield return UiClick(Settings.transform, "ApplySettings");
            GamePreferences.Reload();
            Assert.That(GamePreferences.Current.trainingDamageNumbers, Is.False);
            Assert.That(GamePreferences.Current.challengeDamageNumbers, Is.True);
            UiEvidenceCapture.Save("Modes/Settings.png");
            yield return SettingsEscape();
            yield return TogglePause();
            Assert.That(number.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator EncounterModesTrainingAssistsAndFixedGrabResetTogether()
        {
            var enemy = EnemyAttack.GetComponent<DamageReceiver>();
            Assert.That(PlayerReceiver.TryReceiveDamage(12) && enemy.TryReceiveDamage(100), Is.True);
            yield return Frames(22);
            yield return TogglePause();
            yield return UiClick(Pause.transform, "HealPlayer");
            yield return UiClick(Pause.transform, "HealOpponents");
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(100));
            Assert.That(enemy.Health.Current, Is.EqualTo(100));
            yield return UiClick(Pause.transform, "PracticeStamina");
            yield return UiClick(Pause.transform, "PracticeSpirit");
            yield return TogglePause();
            yield return ClickLight();
            yield return Frames(5);
            Assert.That(Attack.IsAttacking, Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(Attack.Stamina.Maximum));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(Attack.Spirit.Maximum));
            yield return TogglePause();
            for (var i = 0; i < 8; i++) yield return UiClick(Pause.transform, "CycleDrill");
            UiEvidenceCapture.Save("Modes/Training.png");
            yield return UiClick(Pause.transform, "StartDrill");
            yield return AwaitNewCombat();
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Assert.That(EncounterSelection.Drill, Is.EqualTo(BossStrike.Grab));
            Assert.That(EnemyAttack.BattlePhase, Is.Null);
            Teleport(Vector3.zero);
            var enemyAI = EnemyAttack;
            for (var i = 0; i < 240 && !enemyAI.IsAttacking; i++) yield return null;
            Assert.That(enemyAI.Phase, Is.EqualTo(AttackPhase.Windup),
                $"{enemyAI.Approach.State}  {enemyAI.transform.position}  {enemyAI.Approach.Elapsed:F3}");
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.Grab));
            yield return TogglePause();
            for (var i = 0; i < 4; i++) yield return UiClick(Pause.transform, "CycleDrill");
            yield return UiClick(Pause.transform, "StartDrill");
            yield return AwaitNewCombat();
            Teleport(Vector3.zero);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return Frames(12);
            Assert.That(EnemyAttack.CurrentStrike, Is.EqualTo(BossStrike.Meteor));
            var view = EnemyAttack.GetComponentInChildren<EnemyAttackPresentation>();
            Assert.That(view.transform.Find("BossWave").GetComponent<LineRenderer>().enabled, Is.True);
            UiEvidenceCapture.Save("Modes/Meteor.png");
            yield return TogglePause();
            yield return ReturnToModes("ReturnMainMenu");
        }

        [UnityTest]
        public IEnumerator EncounterModesChallengeVictoryRetryDefeatAndReturn()
        {
            yield return TogglePause();
            yield return UiClick(Pause.transform, "PracticeSpirit");
            yield return ReturnToModes("ReturnMainMenu");
            var main = Object.FindFirstObjectByType<MainMenuController>();
            yield return UiClick(main.transform, "OpenChallenge");
            UiEvidenceCapture.Save("Modes/Difficulty.png");
            using (new SceneLoadScope("missing"))
            {
                yield return UiClick(main.transform, "ChallengeHard");
                Assert.That(EncounterSelection.IsChallenge || main.IsLoading, Is.False);
            }
            yield return UiClick(main.transform, "ChallengeHard");
            yield return AwaitNewCombat();
            Assert.That(EnemyAttack.Tactics.Difficulty, Is.EqualTo(BossDifficulty.Hard));
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Assert.That(Pause.transform.Find("PausePanel/Training") == null, Is.True);
            Assert.That(Object.FindObjectsByType<LockableTarget>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(EnemyAttack.Approach.HasStarted, Is.False);
            var hud = Object.FindFirstObjectByType<CombatHudController>().transform.Find("TargetHealth");
            Assert.That(hud.gameObject.activeSelf, Is.False);
            Teleport(Vector3.zero);
            yield return Frames(12);
            Assert.That(EnemyAttack.Approach.Elapsed, Is.Positive);
            Assert.That(hud.gameObject.activeSelf && !Lock.IsLocked, Is.True);
            UiEvidenceCapture.Save("Modes/Challenge.png");
            Teleport(new Vector3(0, 0, 3.35f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ParryCurrentBossCut();
            yield return WaitForReturnCut();
            yield return ParryCurrentBossCut();
            var record = Attack.Exchange.Statistics.Record;
            Assert.That(record.parries, Is.EqualTo(2));
            Assert.That(record.parryAttempts, Is.EqualTo(2));
            var feedback = player.Find("CombatFeedback");
            Assert.That(feedback.GetComponent<AudioSource>(), Is.Not.Null);
            var sparks = feedback.GetComponentsInChildren<LineRenderer>();
            Assert.That(System.Array.FindAll(sparks, line => line.enabled).Length, Is.EqualTo(10));
            yield return Frames(2);
            UiEvidenceCapture.Save("Modes/Parry.png");
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TryReceiveDamage(1700), Is.True);
            yield return Frames(92);
            Assert.That(EnemyAttack.BattlePhase.Second, Is.True);
            var knight = EnemyAttack.GetComponentInChildren<EnemyAttackPresentation>().Rig;
            var oldPosition = EnemyAttack.transform.position;
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().TryReceiveDamage(3200), Is.True);
            yield return Frames(6);
            Assert.That(Pause.IsDeathVisible, Is.True);
            Assert.That(record.outcome, Is.EqualTo("Victory"));
            Assert.That(record.damageDealt, Is.EqualTo(3200));
            Assert.That(record.phaseTwo, Is.Positive);
            Assert.That(record.phaseOne + record.phaseTwo, Is.EqualTo(record.seconds).Within(0.001));
            Assert.That(record.Accuracy, Is.EqualTo("—"));
            Assert.That(Pause.transform.Find("DeathPanel/DeathTitle").GetComponent<Text>().text, Is.EqualTo("挑战胜利"));
            Assert.That(Pause.ResultsRevealed, Is.False);
            yield return Frames(34);
            if (knight != null)
            {
                Assert.That(knight.Root.gameObject.activeInHierarchy, Is.True);
                Assert.That(knight.Sword.localPosition.y, Is.LessThan(0.16f));
            }
            Assert.That(EnemyAttack.transform.position, Is.EqualTo(oldPosition));
            UiEvidenceCapture.Save("Modes/KnightFall.png");
            yield return Frames(36);
            Assert.That(Pause.ResultsRevealed, Is.True);
            UiEvidenceCapture.Save("Modes/Victory.png");
            using (var view = new UiEvidenceCapture.View(2560, 1440))
            {
                yield return Frames(2);
                CheckLayoutAndCapture(view, "Modes/ChallengeResults1440.png");
            }
            yield return UiClick(Pause.transform, "RetryEasy");
            yield return AwaitNewCombat();
            Assert.That(EnemyAttack.Tactics.Difficulty, Is.EqualTo(BossDifficulty.Easy));
            Assert.That(Attack.Exchange.Statistics.Record, Is.Null);
            var hero = player.GetComponentInChildren<PlayerAttackPresentation>().Rig;
            Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True);
            yield return Frames(6);
            Assert.That(Pause.transform.Find("DeathPanel/DeathTitle").GetComponent<Text>().text, Is.EqualTo("挑战失败"));
            yield return Frames(43);
            if (hero != null)
            {
                Assert.That(hero.Root.gameObject.activeInHierarchy, Is.True);
                Assert.That(Vector3.Dot(hero.Root.up, Vector3.up), Is.LessThan(0.25f));
            }
            UiEvidenceCapture.Save("Modes/SamuraiFall.png");
            yield return Frames(27);
            Assert.That(Pause.ResultsRevealed, Is.True);
            UiEvidenceCapture.Save("Modes/Defeat.png");
            yield return UiClick(Pause.transform, "DeathRestart");
            yield return AwaitNewCombat();
            Assert.That(EnemyAttack.Tactics.Difficulty, Is.EqualTo(BossDifficulty.Easy));
            Assert.That(EnemyAttack.Approach.Elapsed, Is.Zero);
            Teleport(Vector3.zero);
            yield return Frames(12);
            var aborted = Attack.Exchange.Statistics.Record;
            yield return TogglePause();
            yield return ReturnToModes("ReturnMainMenu");
            Assert.That(aborted.outcome, Is.EqualTo("Aborted"));
        }
    }
}
