using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Trunkd.Tests
{
    /// <summary>Spielfelder, Untergründe, Nitro, Schlüssel und Effekte.</summary>
    public sealed class MapTests : InputTestFixture
    {
        const int Kitchen = 1, Bath = 2, Sandbox = 3, Desk = 4;

        RoundManager match;
        Maps maps;
        CarController one, two;

        IEnumerator Load(int map, bool driving = true)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            maps = match.Maps;
            one = GameObject.Find("Car Player 1").GetComponent<CarController>();
            two = GameObject.Find("Car Player 2").GetComponent<CarController>();
            yield return null; // erst öffnet sich noch das Menü
            match.ChooseMap(map);
            match.StartMatch();
            if (!driving) yield break;
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            yield return WaitFor(RoundPhase.Playing);
        }

        IEnumerator WaitFor(RoundPhase phase)
        {
            Time.timeScale = 10f;
            for (float t = 0f; match.Phase != phase && t < 40f; t += Time.deltaTime) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(phase, match.Phase);
        }

        static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
        }

        static void Place(CarController car, float x, float z, float heading, float speed = 0f)
        {
            car.ResetTo(new Vector3(x, 0.05f, z), Quaternion.Euler(0f, heading, 0f));
            car.Body.linearVelocity = car.transform.forward * speed;
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator Nitro_IsFaster_BurnsEmpty_AndDriftingFillsItAgain()
        {
            yield return Load(0);
            Place(two, 0f, 14f, 90f);
            Place(one, -14f, -12f, 90f);
            one.FillNitro();
            one.SetInput(1f, 0f, true);
            float fastest = 0f;
            for (int i = 0; i < 90; i++)
            {
                yield return new WaitForFixedUpdate();
                fastest = Mathf.Max(fastest, one.ForwardSpeed);
            }
            Assert.IsTrue(one.IsBoosting);
            Assert.Greater(one.GetComponent<NitroEffects>().Power, 0.5f, "Man muss die Flamme sehen.");
            Assert.Greater(fastest, one.Tuning.maxSpeed + 4f);

            yield return Steps(200);
            Assert.IsFalse(one.IsBoosting, "Der Tank muss irgendwann leer sein.");

            Place(one, 0f, -11f, 90f, 12f);
            one.SetInput(1f, -1f);
            float before = one.Nitro;
            yield return Steps(100);
            float drifting = one.Nitro - before;
            Place(one, -14f, -12f, 90f);
            before = one.Nitro;
            yield return Steps(100);
            Debug.Log($"[Messung] Nitro: Spitze {fastest:F1} m/s, Tank je Sekunde {drifting:P0} im Drift, {one.Nitro - before:P0} im Stand");
            Assert.Greater(drifting, (one.Nitro - before) * 2f);
        }

        [UnityTest]
        public IEnumerator FallingOffTheTable_LosesTheRound_BothFalling_RepeatsIt()
        {
            yield return Load(Kitchen);
            Place(one, 17f, -9f, 90f);
            one.SetInput(1f, 0f);
            for (float t = 0f; match.Phase == RoundPhase.Playing && t < 4f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
            Assert.AreEqual(1, match.Score.RoundsOf(1));
            yield return null;
            StringAssert.Contains("vom Tisch", Object.FindAnyObjectByType<MatchHud>().Root.Q<Label>("subline").text);

            yield return WaitFor(RoundPhase.Playing);
            Assert.Greater(one.transform.position.y, -0.5f, "In der nächsten Runde stehen beide wieder auf dem Tisch.");
            one.ResetTo(new Vector3(31f, 1f, 0f), Quaternion.identity);
            two.ResetTo(new Vector3(-31f, 1f, 0f), Quaternion.identity);
            for (float t = 0f; match.Phase == RoundPhase.Playing && t < 4f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(-1, match.RoundWinner);
            Assert.AreEqual(1, match.Score.RoundsOf(1), "Fallen beide, bekommt niemand einen Punkt.");
        }

        [UnityTest]
        public IEnumerator NobodyLeavesTheWalledMaps([Values(0, Bath, Sandbox, Desk)] int map)
        {
            yield return Load(map);
            Object.FindAnyObjectByType<RoundManager>().enabled = false;
            Time.timeScale = 4f;
            float worst = float.NegativeInfinity;
            for (int i = 0; i < 6; i++)
            {
                // Mit Nitro aus der Mitte heraus in alle Richtungen.
                float a = i * 60f + 20f, b = a + 180f;
                Vector3 from = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 7f;
                Place(one, from.x, from.z, a);
                Place(two, -from.x, -from.z, b);
                foreach (CarController car in new[] { one, two })
                {
                    car.FillNitro();
                    car.SetInput(1f, 0f, true);
                }
                for (int step = 0; step < 150; step++)
                {
                    yield return new WaitForFixedUpdate();
                    worst = Mathf.Max(worst, maps.Current.DistanceToEdge(one.transform.position), maps.Current.DistanceToEdge(two.transform.position));
                }
                Assert.Greater(Mathf.Min(one.transform.position.y, two.transform.position.y), -0.5f);
            }
            Debug.Log($"[Messung] {maps.Current.title}: größte Nähe zum Rand {worst:F2} m");
            Assert.Less(worst, 0.6f);
        }

        [UnityTest]
        public IEnumerator Puddles_AreSlippery()
        {
            yield return Load(Bath);
            float slidOnFloor = 0f, slidOnWater = 0f;
            foreach (bool wet in new[] { false, true })
            {
                Place(two, 3f, 11f, 90f);
                Place(one, wet ? 13f : -1f, wet ? -8.5f : -11f, 0f);
                one.Body.linearVelocity = Vector3.right * 5f;
                yield return Steps(20);
                Assert.AreEqual(wet, one.Ground.IsWet);
                if (wet) slidOnWater = one.Body.linearVelocity.x;
                else slidOnFloor = one.Body.linearVelocity.x;
            }
            Debug.Log($"[Messung] Seitliches Rutschen nach 0,2 s: trocken {slidOnFloor:F1}, nass {slidOnWater:F1} m/s");
            Assert.Greater(slidOnWater, slidOnFloor + 1f);
        }

        [UnityTest]
        public IEnumerator Drain_PullsParkedCars_ButYouCanDriveOut()
        {
            yield return Load(Bath);
            Place(two, 3f, 11f, 90f);
            Place(one, 5.5f, 0f, 90f);
            yield return Steps(100);
            float pulled = 5.5f - new Vector2(one.transform.position.x, one.transform.position.z).magnitude;
            Assert.Greater(pulled, 0.6f);
            one.SetInput(1f, 0f);
            yield return Steps(120);
            Assert.Greater(new Vector2(one.transform.position.x, one.transform.position.z).magnitude, 9f);
        }

        [UnityTest]
        public IEnumerator SyrupAndLooseSand_SlowYouDown_TracksDoNot()
        {
            yield return Load(Kitchen);
            Place(one, 10f, 5.25f, 90f, 14f);
            one.SetInput(1f, 0f);
            yield return Steps(12);
            Assert.Less(one.ForwardSpeed, 13f, "Sirup klebt.");

            yield return Load(Sandbox);
            Place(two, 0f, 12f, 90f);
            var speeds = new List<float>();
            foreach (float z in new[] { -10.75f, -15.2f })
            {
                Place(one, -3f, z, 90f, 6f);
                one.SetInput(1f, 0f);
                yield return Steps(45);
                speeds.Add(one.ForwardSpeed);
            }
            Debug.Log($"[Messung] Sandkasten: {speeds[0]:F1} m/s in der Spur, {speeds[1]:F1} m/s im losen Sand");
            Assert.Greater(speeds[0], speeds[1] + 2f);
        }

        [UnityTest]
        public IEnumerator Ramp_ThrowsYouIntoTheAir_AndYouLand()
        {
            yield return Load(Desk);
            Place(two, 15f, 0f, 0f);
            Place(one, 0f, -12.4f, 0f, 10f);
            one.SetInput(1f, 0f);
            bool landed = false;
            float highest = 0f;
            one.GetComponent<CarVisual>().Landed += (_, _) => landed = true;
            for (int i = 0; i < 200; i++)
            {
                yield return new WaitForFixedUpdate();
                highest = Mathf.Max(highest, one.transform.position.y);
            }
            Assert.Greater(highest, 1.8f);
            Assert.IsTrue(landed);
        }

        [UnityTest]
        public IEnumerator GoldenKey_FillsTheTank_AndComesBack()
        {
            yield return Load(Kitchen);
            WindupKey key = maps.Current.keys[0];
            Place(two, 14f, -5f, 0f);
            byte all = Object.FindAnyObjectByType<KeyField>().Mask;
            Place(one, key.transform.position.x, key.transform.position.z, 0f);
            yield return Steps(3);
            Assert.IsFalse(key.IsThere);
            Assert.Greater(one.Nitro, 0.98f);
            Assert.AreNotEqual(all, Object.FindAnyObjectByType<KeyField>().Mask);
            yield return null;
            Assert.AreEqual("AUFGEZOGEN!", Object.FindAnyObjectByType<MatchHud>().Root.Q<Label>("callout").text);

            Place(one, -14f, -5f, 0f);
            Time.timeScale = 8f;
            yield return new WaitForSeconds(match.Rules.keyReturnTime + 0.3f);
            Assert.IsTrue(key.IsThere);
        }

        [UnityTest]
        public IEnumerator EveryRoundAnotherMap_GoesThroughAll()
        {
            yield return Load(99, false); // hinter dem letzten Spielfeld liegt "jede Runde anders"
            var seen = new HashSet<int>();
            for (int round = 0; round < 3; round++)
            {
                Assert.IsTrue(seen.Add(maps.Index), "Kein Spielfeld doppelt, solange nicht alle dran waren.");
                yield return WaitFor(RoundPhase.Playing);
                match.ReportHit(round % 2, 1 - round % 2);
                yield return WaitFor(RoundPhase.RoundOver);
                yield return WaitFor(RoundPhase.Countdown);
            }
        }

        [UnityTest]
        public IEnumerator Shrinking_KeepsCarsInside_OnEveryNewMap([Values(Kitchen, Bath, Sandbox, Desk)] int map)
        {
            yield return Load(map);
            match.enabled = false;
            var arena = Object.FindAnyObjectByType<ArenaShrinker>();
            Place(one, -14f, 1f, 90f);
            Place(two, 14f, -1f, 270f);
            Time.timeScale = 6f;
            for (float p = 0f; p < 1f; p += Time.fixedDeltaTime / 12f)
            {
                arena.SetProgress(p);
                yield return new WaitForFixedUpdate();
            }
            yield return Steps(60);
            foreach (CarController car in new[] { one, two })
            {
                Assert.Less(maps.Current.DistanceToEdge(car.transform.position), 0.3f, car.name);
                Assert.Less(Mathf.Abs(car.transform.position.y), 2.5f, car.name);
            }
            arena.SetProgress(0f);
            Assert.AreEqual(1f, maps.Current.Size);
        }

        [UnityTest]
        public IEnumerator HitStop_IsShort_AndPauseDoesNotKeepItFrozen()
        {
            yield return Load(0);
            var stop = Object.FindAnyObjectByType<HitStop>();
            stop.Begin(0.08f);
            Assert.Less(Time.timeScale, 0.1f);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(1f, Time.timeScale);

            stop.Begin(0.08f);
            match.SetPaused(true);
            Assert.AreEqual(0f, Time.timeScale);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(0f, Time.timeScale, "Pause bleibt Pause.");
            match.SetPaused(false);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator BoostKeys_WorkForBothPlayers()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return Load(0, false);
            yield return WaitFor(RoundPhase.Playing);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return Steps(6);
            Assert.IsTrue(one.IsBoosting && !two.IsBoosting, "Leertaste gehört Spieler 1.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightCtrl));
            yield return Steps(6);
            Assert.IsTrue(two.IsBoosting && !one.IsBoosting, "Strg rechts gehört Spieler 2.");
        }

        [UnityTest]
        public IEnumerator MapPage_PreviewsAndStartsTheChosenMap()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            yield return null;
            yield return null;
            IEnumerator Tap(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            yield return Tap(Key.Enter); // Spielerzahl
            yield return Tap(Key.Enter); // Spielfeld
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            Assert.AreEqual(Bath, match.Maps.Index, "Die Vorschau zeigt das ausgewählte Spielfeld.");
            Assert.AreEqual("Badewanne", Object.FindAnyObjectByType<GameMenu>().Root.Q<Label>("sign-title").text);
            yield return Tap(Key.Escape);
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Assert.AreEqual(Bath, match.Maps.Index);
        }
    }
}
