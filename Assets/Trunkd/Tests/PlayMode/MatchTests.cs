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
        bool originalReverse;

        IEnumerator StartGame()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 6f;
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            hud = Object.FindAnyObjectByType<MatchHud>();
            originalRule = match.Rules.winnerRule;
            originalReverse = match.Rules.reverseHitsCount;
            match.Rules.winnerRule = WinnerRule.DriverWins;
            one = GameObject.Find("Car Player 1").GetComponent<CarController>();
            two = GameObject.Find("Car Player 2").GetComponent<CarController>();
            foreach (Bumper bumper in Object.FindObjectsByType<Bumper>()) bumper.gameObject.SetActive(false);
            yield return null;
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;
            if (match != null)
            {
                match.Rules.winnerRule = originalRule;
                match.Rules.reverseHitsCount = originalReverse;
            }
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
            yield return Until(RoundPhase.Playing, 15f);
            two.ResetTo(VictimSpot, Quaternion.identity);
            one.ResetTo(VictimSpot + offset, Quaternion.Euler(0f, heading, 0f));
            Hold(key);
            for (float t = 0f; t < seconds && match.Phase == RoundPhase.Playing; t += Time.deltaTime) yield return null;
            Hold();
        }

        IEnumerator HitRearSide() => DriveAt(new Vector3(-7f, 0f, -1.2f), 90f, 1.5f);

        /// <summary>Treffer landen und die ganze Treffer-Szene abwarten.</summary>
        IEnumerator ScoreForPlayerOne()
        {
            yield return HitRearSide();
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase);
            for (float t = 0f; match.Phase == RoundPhase.HitMoment; t += Time.unscaledDeltaTime)
            {
                Assert.Less(t, 8f, "Treffer-Szene endet nicht.");
                yield return null;
            }
        }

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
        public IEnumerator ReverseHit_CountsOnlyWhenTheRuleAllowsIt()
        {
            yield return StartGame();
            Vector3 left = new Vector3(-7f, 0f, -1.2f);
            match.Rules.reverseHitsCount = false;
            yield return DriveAt(left, 270f, 1.2f, Key.S);
            Assert.AreEqual(RoundPhase.Playing, match.Phase, "ausgeschaltet");
            match.Rules.reverseHitsCount = true;
            yield return DriveAt(left, 270f, 1.2f, Key.S);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase, "eingeschaltet");
        }

        [UnityTest]
        public IEnumerator HitMoment_PlaysAllSteps_AndLeavesEverythingClean()
        {
            yield return StartGame();
            float normalTime = Time.timeScale;
            yield return HitRearSide();
            var sequence = Object.FindAnyObjectByType<HitSequence>();
            var driver = one.GetComponent<CarPose>();
            var victim = two.GetComponent<CarPose>();
            bool slowMotion = false, tiny = false, inTrunk = false, swollen = false, exploded = false;
            while (match.Phase == RoundPhase.HitMoment)
            {
                slowMotion |= Time.timeScale < normalTime * 0.5f;
                tiny |= driver.Scale.x < 0.4f;
                inTrunk |= !exploded && driver.Scale.x < 0.4f && Vector3.Distance(one.transform.position, victim.TrunkPosition) < 0.05f;
                swollen |= victim.Scale.x > 1.2f;
                exploded |= sequence.HasExploded;
                Assert.AreEqual(0, match.Score.RoundsOf(0), "Punkt darf erst nach der Szene erscheinen.");
                yield return null;
            }
            Assert.IsTrue(slowMotion && tiny && inTrunk && swollen && exploded,
                $"Zeitlupe {slowMotion}, klein {tiny}, im Kofferraum {inTrunk}, ausgebeult {swollen}, Explosion {exploded}");
            AssertClean(normalTime);
            yield return new WaitForSeconds(1f);
            Assert.Greater(new Vector2(two.transform.position.x, two.transform.position.z).magnitude, 16f, "Getroffenes Auto ist nicht weggeflogen.");
            yield return Until(RoundPhase.Playing);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(one.IsGrounded && two.IsGrounded);
        }

        [UnityTest]
        public IEnumerator HitMoment_CanBeSkippedAtAnyTime([Values(0.3f, 0.7f, 1.2f, 2f, 2.8f)] float moment)
        {
            yield return StartGame();
            Time.timeScale = 1f;
            yield return Until(RoundPhase.Playing);
            yield return HitRearSide();
            yield return new WaitForSecondsRealtime(moment);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase);
            Hold(Key.Space);
            yield return null;
            yield return null;
            Hold();
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(1, match.Score.RoundsOf(0));
            AssertClean(1f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(one.IsGrounded, "Fahrer steht nicht auf der Arena.");
        }

        void AssertClean(float timeScale)
        {
            Assert.AreEqual(timeScale, Time.timeScale, "Zeitlupe hängt.");
            foreach (CarController car in new[] { one, two })
            {
                Assert.AreEqual(Vector3.one, car.GetComponent<CarPose>().Scale, car.name);
                Assert.IsFalse(car.Body.isKinematic, car.name);
            }
            Assert.IsTrue(one.Body.detectCollisions);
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
            yield return HitRearSide();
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
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase);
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
