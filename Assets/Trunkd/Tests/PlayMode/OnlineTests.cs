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

        /// <param name="players">So viele spielen mit, der Gast sitzt auf dem letzten Platz.</param>
        IEnumerator LoadAsGuest(int players = 2)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            yield return null;
            match.StartOnlineMatch(MatchRole.Guest, players - 1, PlayerSet.FirstOnes(players));
        }

        static MatchState NewState(int setup, int round, RoundPhase phase, int players = 2) => new MatchState
        {
            Setup = setup, Phase = phase, RoundNumber = (byte)round, RoundWinner = -1, Attacker = -1, Victim = -1,
            Players = PlayerSet.FirstOnes(players), Alive = PlayerSet.FirstOnes(players)
        };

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
            MatchState host = NewState(40, 2, RoundPhase.Countdown);
            host.Scores = MatchScore.Pack(1, 0);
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
            host.Victim = 0;
            host.RoundWinner = 1;
            host.Alive = host.Alive.Without(0);
            match.Follow(host);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase);
            yield return new WaitForSecondsRealtime(0.3f);

            host.Phase = RoundPhase.RoundOver;
            host.Scores = MatchScore.Pack(1, 1);
            match.Follow(host);
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase, "Die Szene darf beim Gast kurz nachlaufen.");
            yield return new WaitForSecondsRealtime(0.5f);
            match.Follow(host);
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.AreEqual(1, match.Score.RoundsOf(1));
            Assert.AreEqual(1f, Time.timeScale);

            host = NewState(41, 3, RoundPhase.Countdown);
            host.Scores = MatchScore.Pack(1, 1);
            match.Follow(host);
            Assert.AreEqual(3, match.RoundNumber);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
        }

        [UnityTest]
        public IEnumerator Guest_TakesStartPlaces_AndTheClockOfTheMap_FromTheHost()
        {
            yield return LoadAsGuest();
            MatchState host = NewState(40, 1, RoundPhase.Countdown);
            host.Map = 9;
            host.Luck = 4711;
            match.Follow(host);
            Assert.AreEqual(4711, match.State.Luck);
            var places = match.Maps.Current.DrawStarts(2, 4711);
            for (int i = 0; i < 2; i++) Assert.Less(Vector3.Distance(cars[i].transform.position, places[i].position), 0.5f, cars[i].name);

            Transform engine = match.Maps.Current.transform.Find("Lok");
            Vector3 parked = engine.position;
            host.Phase = RoundPhase.Playing;
            match.Follow(host);
            match.MatchMapClock(5f);
            for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(5f, match.State.MapClock, 0.1f, "Eine große Abweichung holt der Gast sofort auf.");
            Assert.Greater(Vector3.Distance(engine.position, parked), 5f, "Der Zug steht dort, wo er beim Gastgeber ist.");

            float before = match.State.MapClock;
            match.MatchMapClock(before - 0.05f);
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.GreaterOrEqual(match.State.MapClock, before, "Die Uhr läuft nie rückwärts.");
                before = match.State.MapClock;
            }
        }

        [Test]
        public void Prediction_KeepsABump_TheHostCannotKnowYet()
        {
            var prediction = new CarPrediction();
            for (int step = 0; step <= 20; step++) prediction.Record(step, At(0f), step < 15 ? 0f : 0.28f - (step - 15) * 0.01f);
            Assert.IsFalse(prediction.TryCorrectStun(10, 0f, 0.01f, out _), "Der Gastgeber war vor dem Abprall, das ist kein Widerspruch.");
            Assert.IsFalse(prediction.TryCorrectStun(17, 0.26f, 0.01f, out _));
            Assert.IsTrue(prediction.TryCorrectStun(18, 0f, 0.01f, out float now), "Beim Gastgeber gab es keinen Abprall.");
            Assert.AreEqual(0f, now);
            Assert.IsTrue(prediction.TryCorrectStun(19, 0.2f, 0.01f, out now));
            Assert.AreEqual(0.19f, now, 0.001f);
            Assert.IsFalse(prediction.TryCorrectStun(20, 0.19f, 0.01f, out _), "Einmal ausgeglichen reicht.");
        }

        [Test]
        public void BallState_KeepsPlaceAndSpeed_ToTheCentimetre()
        {
            var state = new BallState(true, new Vector3(-21.337f, 1.361f, 14.002f), new Vector3(12.5f, -0.25f, -19.99f));
            Assert.Less(Vector3.Distance(state.Motion.Position, new Vector3(-21.337f, 1.361f, 14.002f)), 0.01f);
            Assert.Less(Vector3.Distance(state.Motion.Velocity, new Vector3(12.5f, -0.25f, -19.99f)), 0.01f);
        }

        [UnityTest]
        public IEnumerator Guest_TakesMap_Keys_AndFalls_FromTheHost()
        {
            yield return LoadAsGuest();
            MatchState host = NewState(40, 1, RoundPhase.Countdown);
            host.Map = 1;
            host.Keys = 0b1111;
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
            host.Victim = 0;
            host.Alive = host.Alive.Without(0);
            host.Scores = MatchScore.Pack(0, 1);
            match.Follow(host);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
        }

        [UnityTest]
        public IEnumerator Guest_SeesKnockouts_Leavers_AndLateJoiners()
        {
            yield return LoadAsGuest(4);
            Assert.AreEqual(3, match.OnlineSeat);
            var knocked = new System.Collections.Generic.List<(int, bool)>();
            match.KnockedOut += (player, fell) => knocked.Add((player, fell));
            MatchState host = NewState(40, 1, RoundPhase.Playing, 4);
            match.Follow(host);
            yield return new WaitForSeconds(0.2f);

            host.Alive = host.Alive.Without(1);
            match.Follow(host);
            match.Follow(host);
            CollectionAssert.AreEqual(new[] { (1, false) }, knocked);
            Assert.AreEqual(RoundPhase.Playing, match.Phase, "Drei fahren weiter.");
            Assert.IsTrue(cars[1].IsOut);

            // Der Frosch verlässt das Spiel: Sein Auto verschwindet, das ist kein Treffer.
            host.Players = host.Players.Without(2);
            host.Alive = host.Alive.Without(2);
            match.Follow(host);
            Assert.AreEqual(1, knocked.Count);
            Assert.IsFalse(cars[2].gameObject.activeSelf);

            // In der nächsten Runde ist jemand Neues auf seinem Platz.
            host = NewState(41, 2, RoundPhase.Countdown, 4);
            host.Scores = MatchScore.Pack(1, 0, 0, 1);
            match.Follow(host);
            Assert.AreEqual(4, match.Alive.Count);
            foreach (CarController car in cars) Assert.IsTrue(car.gameObject.activeSelf && !car.IsOut, car.name);
            Assert.AreEqual(1, match.Score.RoundsOf(3));
        }

        [UnityTest]
        public IEnumerator Host_PlaysOn_WhenSomeoneLeaves_AndWelcomesThemNextRound()
        {
            yield return LoadAsGuest();
            match.EndOnlineMatch();
            match.StartOnlineMatch(MatchRole.Host, 0, PlayerSet.FirstOnes(3));
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            Time.timeScale = 10f;
            while (match.Phase != RoundPhase.Playing) yield return null;
            match.SetOnlinePlayers(PlayerSet.FirstOnes(3).Without(1));
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
            Assert.AreEqual(new PlayerSet(0b101), match.Alive);
            match.SetOnlinePlayers(PlayerSet.FirstOnes(4));
            Assert.AreEqual(new PlayerSet(0b101), match.Alive, "Wer neu kommt, wartet auf die nächste Runde.");
            match.ReportHit(2, 0);
            while (match.RoundNumber == 1) yield return null;
            Assert.AreEqual(4, match.Players.Count);
            Assert.AreEqual(1, match.Score.RoundsOf(2));

            // Gehen alle bis auf einen, gewinnt der Rest die Runde.
            while (match.Phase != RoundPhase.Playing) yield return null;
            match.SetOnlinePlayers(new PlayerSet(0b0001));
            Assert.AreEqual(0, match.RoundWinner);
        }

        [Test]
        public void Room_KeepsSeats_WhenOthersLeave()
        {
            var room = new Room();
            foreach (ulong client in new ulong[] { 5, 6, 7 }) room[room.FreeSeat] = client;
            Assert.AreEqual(-1, room.FreeSeat);
            Assert.AreEqual(4, room.Players.Count);
            room[room.SeatOf(6)] = 0;
            Assert.AreEqual(3, room.SeatOf(7), "Niemand rutscht nach.");
            Assert.AreEqual(2, room.FreeSeat);
            Assert.AreEqual(new PlayerSet(0b1011), room.Players);
        }

        [UnityTest]
        public IEnumerator LosingTheConnection_DuringTheHitMoment_ReturnsToACleanMenu()
        {
            yield return LoadAsGuest();
            MatchState host = NewState(40, 1, RoundPhase.Playing);
            match.Follow(host);
            host.Phase = RoundPhase.HitMoment;
            host.Attacker = 0;
            host.Victim = 1;
            host.RoundWinner = 0;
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
