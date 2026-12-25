using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Trunkd.Tests
{
    public sealed class MatchScoreTests
    {
        [Test]
        public void FirstToThreeWins_AndExtraRoundsAreIgnored()
        {
            var score = new MatchScore(3);
            foreach (int player in new[] { 0, 1, 1, 0 }) score.AddRound(player);
            Assert.IsFalse(score.IsDecided);
            score.AddRound(1);
            Assert.IsTrue(score.IsDecided);
            Assert.AreEqual(1, score.Winner);
            score.AddRound(0);
            Assert.AreEqual(2, score.RoundsOf(0));
        }
    }

    /// <summary>Spielt echte Runden mit simulierter Tastatur, im Zeitraffer.</summary>
    public sealed class MatchTests : InputTestFixture
    {
        static readonly Vector3 VictimSpot = new Vector3(0f, 0.05f, 0f);

        Keyboard keyboard;
        RoundManager match;
        CarController one;
        CarController two;
        MatchHud hud;
        WinnerRule originalRule;

        IEnumerator StartGame()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 6f;
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            hud = Object.FindAnyObjectByType<MatchHud>();
            originalRule = match.Rules.winnerRule;
            match.Rules.winnerRule = WinnerRule.DriverWins;
            one = GameObject.Find("Car Player 1").GetComponent<CarController>();
            two = GameObject.Find("Car Player 2").GetComponent<CarController>();
            foreach (Bumper bumper in Object.FindObjectsByType<Bumper>()) bumper.gameObject.SetActive(false);
            yield return null;
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;
            if (match != null) match.Rules.winnerRule = originalRule;
            base.TearDown();
        }

        void Hold(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        string Banner => hud.Root.Q<Label>("banner").text;

        IEnumerator Until(RoundPhase phase, float limit = 8f)
        {
            for (float t = 0f; match.Phase != phase; t += Time.deltaTime)
            {
                Assert.Less(t, limit, $"Phase {phase} nicht erreicht, noch {match.Phase}.");
                yield return null;
            }
        }

        /// <summary>Spieler 1 fährt aus dem angegebenen Versatz auf den stehenden Spieler 2 zu, der nach Norden zeigt.</summary>
        IEnumerator DriveAt(Vector3 offset, float heading, float seconds, Key key = Key.W)
        {
            yield return Until(RoundPhase.Playing);
            two.ResetTo(VictimSpot, Quaternion.identity);
            one.ResetTo(VictimSpot + offset, Quaternion.Euler(0f, heading, 0f));
            Hold(key);
            for (float t = 0f; t < seconds && match.Phase == RoundPhase.Playing; t += Time.deltaTime) yield return null;
            Hold();
        }

        IEnumerator ScoreForPlayerOne() => DriveAt(new Vector3(-7f, 0f, -1.2f), 90f, 1.5f);

        [UnityTest]
        public IEnumerator NoControlDuringCountdown()
        {
            yield return StartGame();
            Hold(Key.W, Key.UpArrow);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Vector3 start = one.transform.position;
            yield return new WaitForSeconds(2f);
            Assert.Less(Vector3.Distance(start, one.transform.position), 0.2f);
            yield return Until(RoundPhase.Playing);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(one.ForwardSpeed, 4f);
        }

        [UnityTest]
        public IEnumerator RammingTheRearSide_WinsTheRound_AndNextRoundStartsByItself()
        {
            yield return StartGame();
            yield return ScoreForPlayerOne();
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(1, match.Score.RoundsOf(0));
            Assert.AreEqual(0, match.Score.RoundsOf(1));
            yield return null;
            StringAssert.Contains("SPIELER 1", Banner);
            yield return Until(RoundPhase.Playing);
            Assert.AreEqual(2, match.RoundNumber);
        }

        [UnityTest]
        public IEnumerator TrunkOwnerWins_FlipsTheResult()
        {
            yield return StartGame();
            match.Rules.winnerRule = WinnerRule.TrunkOwnerWins;
            yield return ScoreForPlayerOne();
            Assert.AreEqual(0, match.Score.RoundsOf(0));
            Assert.AreEqual(1, match.Score.RoundsOf(1));
        }

        // Versatz zum Opfer, das nach Norden zeigt, und eigene Fahrtrichtung in Grad
        [UnityTest]
        public IEnumerator RearSide_CountsFromManyDirections()
        {
            yield return StartGame();
            var approaches = new[]
            {
                (new Vector3(7f, 0f, -1.2f), 270f),       // rechte Seite
                (new Vector3(-5f, 0f, -6.2f), 45f),       // schräg von hinten links
            };
            foreach ((Vector3 offset, float heading) in approaches)
            {
                yield return DriveAt(offset, heading, 1.2f);
                Assert.AreEqual(0, match.RoundWinner, $"Kein Treffer aus {offset}");
            }
        }

        [UnityTest]
        public IEnumerator OtherContacts_DoNotCount()
        {
            yield return StartGame();
            var approaches = new[]
            {
                ("genau von hinten", new Vector3(0f, 0f, -7f), 0f, 0.7f),
                ("frontal", new Vector3(0f, 0f, 8f), 180f, 0.7f),
                ("vorne in die Seite", new Vector3(-7f, 0f, 1.3f), 90f, 0.5f),
                ("streift parallel vorbei", new Vector3(1.9f, 0f, -7f), 0f, 0.6f)
            };
            foreach ((string name, Vector3 offset, float heading, float seconds) in approaches)
            {
                yield return DriveAt(offset, heading, seconds);
                Assert.AreEqual(RoundPhase.Playing, match.Phase, name);
            }
        }

        [UnityTest]
        public IEnumerator Reversing_DoesNotCount()
        {
            yield return StartGame();
            yield return DriveAt(new Vector3(-7f, 0f, -1.2f), 270f, 1.2f, Key.S); // rückwärts in die Seite
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
        }

        [UnityTest]
        public IEnumerator TooSlow_DoesNotCount()
        {
            yield return StartGame();
            yield return DriveAt(new Vector3(-2.76f, 0f, -1.2f), 90f, 0.25f); // 15 cm Anlauf: rund 3,5 m/s
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
        }

        [UnityTest]
        public IEnumerator ProtectedCar_CannotBeHit()
        {
            yield return StartGame();
            yield return Until(RoundPhase.Playing);
            two.GetComponent<CarShield>().Protect(5f);
            yield return ScoreForPlayerOne();
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
        }

        [UnityTest]
        public IEnumerator FallenCar_ComesBackProtected_ForAShortTime()
        {
            yield return StartGame();
            yield return Until(RoundPhase.Playing);
            var shield = one.GetComponent<CarShield>();
            one.ResetTo(new Vector3(30f, -2f, 0f), Quaternion.identity);
            for (float t = 0f; !shield.IsProtected; t += Time.deltaTime)
            {
                Assert.Less(t, 3f, "Kein Schutz nach Absturz.");
                yield return null;
            }
            Assert.Greater(one.transform.position.y, -0.5f);
            yield return new WaitForSeconds(match.Rules.protectionTime + 0.2f);
            Assert.IsFalse(shield.IsProtected);
            Assert.AreEqual(0, match.Score.RoundsOf(1), "Absturz darf keinen Punkt geben.");
        }

        [UnityTest]
        public IEnumerator SimultaneousHits_ReplayTheRound_LaterHitsDoNot()
        {
            yield return StartGame();
            yield return Until(RoundPhase.Playing);
            match.ReportHit(0);
            match.ReportHit(1);
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(-1, match.RoundWinner);
            yield return Until(RoundPhase.Playing);
            Assert.AreEqual(1, match.RoundNumber);
            Assert.AreEqual(0, match.Score.RoundsOf(0) + match.Score.RoundsOf(1));

            match.ReportHit(1);
            yield return new WaitForSeconds(match.Rules.tieWindow + 0.2f);
            match.ReportHit(0);
            Assert.AreEqual(1, match.RoundWinner);
        }

        [UnityTest]
        public IEnumerator Arena_ShrinksAfterAMinute_AndResetsNextRound()
        {
            yield return StartGame();
            Time.timeScale = 25f;
            var arena = Object.FindAnyObjectByType<ArenaShrinker>();
            yield return Until(RoundPhase.Playing);
            while (match.RoundTime < match.Rules.shrinkAfter - 2f) yield return null;
            Assert.AreEqual(1f, arena.Size);
            while (match.RoundTime < match.Rules.shrinkAfter + match.Rules.shrinkDuration + 1f) yield return null;
            Assert.AreEqual(match.Rules.smallestSize, arena.Size, 0.001f);
            StringAssert.Contains("SCHRUMPFT", hud.Root.Q<Label>("timer").text);

            float edge = 16f * arena.Size;
            Assert.IsTrue(Physics.Raycast(new Vector3(0f, 3f, edge - 0.6f), Vector3.down, 6f, 1 << 6), "Boden fehlt innen.");
            Assert.IsFalse(Physics.Raycast(new Vector3(0f, 3f, edge + 0.6f), Vector3.down, 6f, 1 << 6), "Boden steht außen über.");

            Time.timeScale = 6f;
            yield return ScoreForPlayerOne();
            yield return Until(RoundPhase.Countdown);
            Assert.AreEqual(1f, arena.Size);
        }

        [UnityTest]
        public IEnumerator WholeMatch_EndsAtThree_AndEnterStartsARematch()
        {
            yield return StartGame();
            for (int round = 1; round <= 3; round++)
            {
                yield return ScoreForPlayerOne();
                Assert.AreEqual(round, match.Score.RoundsOf(0), $"Runde {round}");
            }
            Assert.AreEqual(RoundPhase.MatchOver, match.Phase);
            yield return null;
            StringAssert.Contains("GEWINNT", Banner);
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(RoundPhase.MatchOver, match.Phase, "Match darf nicht von allein neu starten.");

            Hold(Key.Enter);
            yield return null;
            yield return null;
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Assert.AreEqual(0, match.Score.RoundsOf(0));
            Assert.AreEqual(1, match.RoundNumber);
        }
    }
}
