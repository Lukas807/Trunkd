using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Motion = Trunkd.Motion;

namespace Trunkd.Tests
{
    /// <summary>Prüft die Online-Bausteine ohne Netz: Eingabepuffer, Korrektur und den Gast, der dem Gastgeber folgt.</summary>
    public sealed class OnlineTests
    {
        RoundManager match;
        CarController[] cars;

        IEnumerator LoadAsGuest()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            yield return null;
            match.StartOnlineMatch(MatchRole.Guest);
        }

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        static DriveInput[] Batch(params int[] percent) => System.Array.ConvertAll(percent, p => new DriveInput(p / 100f, 0f));
        static int Percent(DriveInput input) => Mathf.RoundToInt(input.Throttle * 100f);

        [Test]
        public void InputBuffer_PlaysEveryStepOnce_EvenWhenPacketsAreLostOrRepeated()
        {
            var buffer = new InputBuffer();
            Assert.AreEqual(0, Percent(buffer.Next()));
            buffer.Add(2, Batch(0, 1, 2));
            buffer.Add(2, Batch(0, 1, 2));
            buffer.Add(5, Batch(3, 4, 5)); // enthält alles seit dem letzten Paket
            buffer.Add(3, Batch(1, 2, 3)); // verspätet
            for (int step = 0; step <= 5; step++)
            {
                Assert.AreEqual(step, Percent(buffer.Next()));
                Assert.AreEqual(step, buffer.LastUsed);
            }
            Assert.AreEqual(5, Percent(buffer.Next()), "Ohne Nachschub gilt die letzte Eingabe weiter.");
            Assert.AreEqual(5, buffer.LastUsed);
        }

        [Test]
        public void InputBuffer_CatchesUp_AfterAStall()
        {
            var buffer = new InputBuffer();
            buffer.Add(0, Batch(7));
            buffer.Next();
            for (int step = 1; step <= 60; step++) buffer.Add(step, Batch(step));
            buffer.Next();
            Assert.Greater(buffer.LastUsed, 50, "Alte Eingaben dürfen das Auto nicht dauerhaft verzögern.");
        }

        [Test]
        public void InputBuffer_ShrinksAnUnneededReserve()
        {
            var buffer = new InputBuffer();
            buffer.Add(9, Batch(0, 1, 2, 3, 4, 5, 6, 7, 8, 9));
            for (int step = 10; step < 1000; step++)
            {
                buffer.Add(step, Batch(step % 100));
                buffer.Next();
            }
            Assert.LessOrEqual(999 - buffer.LastUsed, 3);
        }

        static Motion At(float x) => new Motion(new Vector3(x, 0f, 0f), Quaternion.identity, Vector3.zero, Vector3.zero);

        [Test]
        public void Prediction_ComparesWithThePast_AndFixesAnErrorOnlyOnce()
        {
            var prediction = new CarPrediction();
            for (int step = 0; step <= 20; step++) prediction.Record(step, At(step));
            Assert.IsTrue(prediction.TryCorrect(10, At(10f), out Motion none));
            Assert.AreEqual(0f, none.Position.magnitude, 0.0001f, "Damals stimmte es, also gibt es nichts zu tun.");

            float total = 0f;
            for (int i = 0; i < 80; i++)
            {
                prediction.TryCorrect(10, At(11f), out Motion fix);
                total += fix.Position.x;
            }
            Assert.AreEqual(1f, total, 0.01f, "Ein Meter Fehler ergibt genau einen Meter Korrektur.");

            Assert.IsTrue(prediction.TryCorrect(12, At(50f), out Motion jump));
            Assert.AreEqual(37f, jump.Position.x, 0.01f, "Große Fehler werden sofort behoben.");
            prediction.Clear();
            Assert.IsFalse(prediction.TryCorrect(12, At(50f), out _));
        }

        [UnityTest]
        public IEnumerator Guest_FollowsTheHost_ThroughAWholeRound()
        {
            yield return LoadAsGuest();
            var host = new MatchState { Setup = 40, Phase = RoundPhase.Countdown, RoundNumber = 2, ScoreOne = 1, RoundWinner = -1, Attacker = -1 };
            match.Follow(host);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Assert.AreEqual(2, match.RoundNumber);
            Assert.AreEqual(1, match.Score.RoundsOf(0));

            host.PhaseTime = 60f;
            match.Follow(host);
            yield return null;
            yield return null;
            Assert.AreEqual(RoundPhase.Countdown, match.Phase, "Der Gast startet die Runde nicht von selbst.");

            host.Phase = RoundPhase.Playing;
            match.Follow(host);
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
            match.GetComponent<HitDetector>().enabled = false;
            Assert.AreEqual(RoundPhase.Playing, match.Phase);

            host.Phase = RoundPhase.HitMoment;
            host.Attacker = 1;
            host.RoundWinner = 1;
            match.Follow(host);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase);
            yield return new WaitForSecondsRealtime(0.3f);

            host.Phase = RoundPhase.RoundOver;
            host.ScoreTwo = 1;
            match.Follow(host);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase, "Die Szene darf beim Gast kurz nachlaufen.");
            yield return new WaitForSecondsRealtime(0.5f);
            match.Follow(host);
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.AreEqual(1, match.Score.RoundsOf(1));
            Assert.AreEqual(1f, Time.timeScale);

            host = new MatchState { Setup = 41, Phase = RoundPhase.Countdown, RoundNumber = 3, ScoreOne = 1, ScoreTwo = 1, RoundWinner = -1, Attacker = -1 };
            match.Follow(host);
            Assert.AreEqual(3, match.RoundNumber);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
        }

        [UnityTest]
        public IEnumerator Guest_TakesMap_Keys_AndFalls_FromTheHost()
        {
            yield return LoadAsGuest();
            var host = new MatchState { Setup = 40, Phase = RoundPhase.Countdown, RoundNumber = 1, RoundWinner = -1, Attacker = -1, Map = 1, Keys = 0b1111 };
            match.Follow(host);
            Assert.AreEqual(1, match.Maps.Index);

            var keys = match.GetComponent<KeyField>();
            int taken = 0;
            keys.Taken += (_, _) => taken++;
            host.Phase = RoundPhase.Playing;
            host.Keys = 0b1101;
            match.Follow(host);
            match.Follow(host);
            Assert.AreEqual(0b1101, keys.Mask);
            Assert.AreEqual(1, taken, "Einmal eingesammelt heißt einmal Glitzer.");

            cars[0].ResetTo(new Vector3(30f, -6f, 0f), Quaternion.identity);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(RoundPhase.Playing, match.Phase, "Nur der Gastgeber entscheidet, wer gefallen ist.");
            host.Phase = RoundPhase.RoundOver;
            host.RoundWinner = 1;
            host.ScoreTwo = 1;
            match.Follow(host);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
        }

        [UnityTest]
        public IEnumerator LosingTheConnection_DuringTheHitMoment_ReturnsToACleanMenu()
        {
            yield return LoadAsGuest();
            var host = new MatchState { Setup = 40, Phase = RoundPhase.Playing, RoundNumber = 1, RoundWinner = -1, Attacker = -1 };
            match.Follow(host);
            host.Phase = RoundPhase.HitMoment;
            host.Attacker = 0;
            match.Follow(host);
            yield return new WaitForSecondsRealtime(1.2f);
            match.EndOnlineMatch();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
            Assert.AreEqual(1f, Time.timeScale);
            match.Follow(host);
            Assert.AreEqual(RoundPhase.Menu, match.Phase, "Eine verspätete Nachricht darf niemanden ins Spiel zurückholen.");
            foreach (CarController car in cars)
            {
                Assert.IsTrue(car.enabled && !car.Body.isKinematic && car.Body.detectCollisions);
                Assert.AreEqual(1f, car.transform.localScale.x, 0.001f);
            }
        }
    }
}
