using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Trunkd.Tests
{
    /// <summary>Karten mit beweglichen Teilen, rollende Kugeln und ausgeloste Startplätze.</summary>
    public sealed class LivelyMapTests
    {
        const int Pool = 5, Platter = 6, Pinball = 7, Pizza = 8, Railway = 9;

        RoundManager match;
        CarController[] cars;
        CarController one, two;

        ArenaMap Map => match.Maps.Current;

        IEnumerator Load(int map, int players = 2)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            one = cars[0];
            two = cars[1];
            yield return null;
            match.SetLocalPlayers(players);
            match.ChooseMap(map);
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            match.StartMatch();
            yield return Until(RoundPhase.Playing);
        }

        IEnumerator Until(RoundPhase phase)
        {
            Time.timeScale = 10f;
            for (float t = 0f; match.Phase != phase && t < 40f; t += Time.unscaledDeltaTime) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(phase, match.Phase);
        }

        static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
        }

        static void Place(CarController car, Vector3 position, float heading = 0f, float speed = 0f)
        {
            position.y = 0.05f;
            car.ResetTo(position, Quaternion.Euler(0f, heading, 0f));
            car.Body.linearVelocity = car.transform.forward * speed;
        }

        static float Flat(Vector3 offset) => new Vector2(offset.x, offset.z).magnitude;
        static Vector3 Towards(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        static float HeadingOf(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator StartPlaces_AreDifferentEveryTime_FarApart_AndTheSameForTheSameNumber()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            foreach (ArenaMap map in Resources.FindObjectsOfTypeAll<ArenaMap>())
            {
                foreach (StartPlace place in map.startPlaces)
                    Assert.AreEqual(Vector3.zero, map.drain == null ? Vector3.zero : map.drain.FlowAt(place.position), $"{map.title}: Am Startplatz {place.position} zieht der Abfluss.");
                var seen = new HashSet<Vector3>();
                float closest = float.PositiveInfinity;
                for (int luck = 0; luck < 300; luck++)
                    for (int count = 2; count <= 4; count++)
                    {
                        List<StartPlace> drawn = map.DrawStarts(count, luck * 211);
                        CollectionAssert.AreEqual(drawn, map.DrawStarts(count, luck * 211));
                        Assert.AreEqual(count, drawn.Count);
                        seen.Add(drawn[0].position);
                        for (int i = 0; i < count; i++)
                            for (int other = 0; other < i; other++)
                                closest = Mathf.Min(closest, Vector3.Distance(drawn[i].position, drawn[other].position));
                    }
                Debug.Log($"[Messung] Startplätze {map.title}: {map.startPlaces.Length} Stellen, kleinster Abstand {closest:F1} m");
                Assert.Greater(seen.Count, 10, map.title);
                Assert.Greater(closest, 7f, map.title);
            }
        }

        [UnityTest]
        public IEnumerator NextRound_StartsSomewhereElse()
        {
            yield return Load(0);
            int before = match.State.Luck;
            List<StartPlace> places = Map.DrawStarts(2, before);
            match.ReportHit(0, 1);
            yield return Until(RoundPhase.Countdown);
            Assert.AreNotEqual(before, match.State.Luck);
            List<StartPlace> next = Map.DrawStarts(2, match.State.Luck);
            Assert.Less(Flat(one.transform.position - next[0].position), 0.5f);
            Assert.AreNotEqual(places[0].heading, next[0].heading);
        }

        [UnityTest]
        public IEnumerator Pool_EveryPocketSwallowsCarsAndBalls()
        {
            yield return Load(Pool);
            match.enabled = false;
            Place(two, new Vector3(0f, 0f, 0f));
            RollingBall ball = Map.balls[0];
            for (int i = 1; i <= 6; i++)
            {
                Vector3 pocket = Map.transform.Find("Loch_" + i).position;
                Vector3 before = pocket - Vector3.ClampMagnitude(new Vector3(pocket.x, 0f, pocket.z), 7f);
                Place(one, before, HeadingOf(pocket - before), 9f);
                one.SetInput(0.6f, 0f);
                float lowest = 0f;
                for (int step = 0; step < 200; step++)
                {
                    yield return new WaitForFixedUpdate();
                    lowest = Mathf.Min(lowest, one.transform.position.y);
                }
                Assert.Less(lowest, -Map.fallDepth, $"Loch {i} verschluckt kein Auto. Es steht bei {one.transform.position}.");

                ball.Restore();
                // Näher am Loch als das Auto, vor Loch 1 liegt die Kreide.
                ball.transform.position = pocket - Vector3.ClampMagnitude(new Vector3(pocket.x, 0f, pocket.z), 4.5f) + Vector3.up * 1.4f;
                ball.Body.linearVelocity = (pocket - before).normalized * 6f;
                for (int step = 0; step < 300 && ball.IsThere; step++)
                {
                    yield return new WaitForFixedUpdate();
                    ball.CheckFall(Map.fallDepth);
                }
                Assert.IsFalse(ball.IsThere, $"Loch {i} verschluckt keine Kugel. Sie liegt bei {ball.Body.position}.");
            }
            Map.ResetGround();
            Assert.IsTrue(ball.IsThere, "In der nächsten Runde liegen alle Kugeln wieder da.");

            match.enabled = true;
            Place(one, Map.transform.Find("Loch_1").position);
            yield return Until(RoundPhase.RoundOver);
            Assert.AreEqual(1, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
        }

        [UnityTest]
        public IEnumerator Pool_BallsRollAway_AndTheCarStaysDown()
        {
            yield return Load(Pool);
            RollingBall ball = Map.balls[0];
            Vector3 home = ball.Body.position, side = home.x > 0f ? Vector3.left : Vector3.right;
            Place(two, new Vector3(0f, 0f, home.z > 0f ? -10f : 10f));
            Place(one, home + side * 6f, HeadingOf(-side), 12f);
            one.SetInput(1f, 0f);
            float fastest = 0f, highest = 0f, clack = 0f;
            ball.Clacked += speed => clack = Mathf.Max(clack, speed);
            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                fastest = Mathf.Max(fastest, Flat(ball.Body.linearVelocity));
                highest = Mathf.Max(highest, one.transform.position.y);
            }
            Debug.Log($"[Messung] Billard: Kugel {fastest:F1} m/s, Auto hüpft {highest:F2} m, Klack {clack:F1}");
            Assert.Greater(fastest, 8f);
            Assert.Greater(clack, 5f);
            Assert.Less(highest, 1.2f);
        }

        [UnityTest]
        public IEnumerator Platter_CarriesParkedCars_AndTheArmPushesThem()
        {
            yield return Load(Platter);
            Map.ResetGround();
            Place(two, new Vector3(0f, 0f, -6f));
            Place(one, new Vector3(0f, 0f, 11f));
            float angle = HeadingOf(one.transform.position), turned = one.transform.eulerAngles.y;
            yield return Steps(200);
            float moved = Mathf.DeltaAngle(angle, HeadingOf(one.transform.position));
            Debug.Log($"[Messung] Plattenspieler: in 2 s {moved:F0} Grad mitgefahren, {Mathf.DeltaAngle(turned, one.transform.eulerAngles.y):F0} Grad gedreht, Abstand {Flat(one.transform.position):F1} m");
            Assert.AreEqual(40f, moved, 10f);
            Assert.AreEqual(40f, Mathf.DeltaAngle(turned, one.transform.eulerAngles.y), 10f);
            Assert.AreEqual(11f, Flat(one.transform.position), 1.5f);

            // Einmal rundherum parken: Irgendwann kommt der Arm vorbei.
            float hardest = 0f;
            var bumper = Map.transform.Find("Tonarm").GetComponent<Bumper>();
            Time.timeScale = 4f;
            bool wasHit = false;
            for (int i = 0; i < 900 && !wasHit; i++)
            {
                if (match.Phase != RoundPhase.Playing) break;
                Vector3 fair = Quaternion.Euler(0f, 0.4f, 0f) * one.transform.position;
                yield return new WaitForFixedUpdate();
                float jump = Flat(one.transform.position - fair) / Time.fixedDeltaTime;
                hardest = Mathf.Max(hardest, jump);
                wasHit = jump > 5f;
            }
            Debug.Log($"[Messung] Tonarm: Stoß {hardest:F1} m/s ({bumper.name})");
            Assert.IsTrue(wasHit, "Der Tonarm hat das Auto nie getroffen.");
        }

        [UnityTest]
        public IEnumerator Pizza_SliceTakesTheCarWithIt_AndOneSliceStays()
        {
            yield return Load(Pizza);
            // Losnummer 0: Stück 1 zuerst, dann der Reihe nach. Stück 8 bleibt.
            Map.ResetGround();
            float Heading(int slice) => 90f - (29.5f + 45f * slice);
            Place(one, Towards(Heading(0)) * 9f, Heading(0) + 180f);
            Place(two, Towards(Heading(7)) * 9f, Heading(7) + 180f);
            Time.timeScale = 4f;
            float clock = match.State.MapClock;
            Assert.Less(clock, 9f);
            while (match.Phase == RoundPhase.Playing && match.State.MapClock < 16f) yield return new WaitForFixedUpdate();
            float fellAt = match.State.MapClock;
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase, $"Das Auto steht noch bei {one.transform.position}.");
            Assert.AreEqual(1, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
            Debug.Log($"[Messung] Pizza: gefallen nach {fellAt:F1} s");
            Assert.Greater(fellAt, 12f);

            yield return Until(RoundPhase.Playing);
            Map.ResetGround();
            Place(one, Towards(Heading(7)) * 6f, Heading(7));
            Place(two, Towards(Heading(7)) * 13f, Heading(7) + 180f);
            Time.timeScale = 20f;
            while (match.Phase == RoundPhase.Playing && match.State.MapClock < 95f) yield return new WaitForFixedUpdate();
            Time.timeScale = 1f;
            Assert.AreEqual(RoundPhase.Playing, match.Phase, "Auf dem letzten Stück muss man bleiben können.");
            for (int slice = 0; slice < 8; slice++)
                Assert.AreEqual(slice == 7, Map.transform.Find("Stueck_" + (slice + 1)).GetComponentInChildren<Renderer>().enabled, $"Stück {slice + 1}");
        }

        [UnityTest]
        public IEnumerator Pinball_ShootsCarsBack_AndTheBallReturns()
        {
            yield return Load(Pinball);
            Place(two, new Vector3(-13f, 0f, -4f));
            Vector3 bumper = Map.transform.Find("Bumper_3").position;
            Place(one, bumper + Vector3.back * 7f, 0f, 10f);
            float backwards = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                backwards = Mathf.Min(backwards, one.Body.linearVelocity.z);
            }
            Assert.Less(backwards, -8f, "Der Pilz schießt zurück.");

            float up = 0f;
            foreach (string side in new[] { "L", "R" })
            {
                Transform finger = Map.transform.Find("Flipperfinger_" + side);
                Vector3 tip = finger.position + finger.Find("Blade").forward * 4.5f + Vector3.forward * 2.6f;
                up = 0f;
                for (int i = 0; i < 450 && up < 6f; i++)
                {
                    if (i % 20 == 0) Place(one, tip, 90f);
                    yield return new WaitForFixedUpdate();
                    up = Mathf.Max(up, one.Body.linearVelocity.z);
                }
                Debug.Log($"[Messung] Flipperfinger {side}: {up:F1} m/s nach oben");
                Assert.Greater(up, 6f, side);
                Assert.Less(up, 27f, side);
            }

            RollingBall ball = Map.balls[0];
            Place(one, new Vector3(13f, 0f, -4f));
            ball.Body.position = new Vector3(0.8f, -3f, -22f);
            yield return Steps(3);
            Assert.IsFalse(ball.IsThere);
            Time.timeScale = 4f;
            yield return new WaitForSeconds(3.3f);
            Assert.IsTrue(ball.IsThere, "Die Stahlkugel kommt wieder ins Spiel.");
        }

        [UnityTest]
        public IEnumerator Train_PushesCarsOffTheTrack_AndTheGatesFollowIt()
        {
            yield return Load(Railway);
            Map.ResetGround();
            Transform engine = Map.transform.Find("Lok"), gate = Map.transform.Find("Schranke_1/Arm");
            Place(two, new Vector3(0f, 0f, 0f));
            float hardest = 0f, least = 90f, most = 0f, deepest = 0f;
            Time.timeScale = 4f;
            for (int hits = 0; hits < 3; hits++)
            {
                // Quer aufs Gleis, ein Stück vor die Lok.
                yield return Steps(150);
                Vector3 ahead = engine.position + engine.forward * 9f;
                Place(one, ahead, HeadingOf(engine.forward) + 90f);
                float fastest = 0f;
                for (int i = 0; i < 150; i++)
                {
                    yield return new WaitForFixedUpdate();
                    fastest = Mathf.Max(fastest, Flat(one.Body.linearVelocity));
                    Vector3 inside = engine.InverseTransformPoint(one.transform.position);
                    if (Mathf.Abs(inside.z) < 3f) deepest = Mathf.Max(deepest, 1.7f - Mathf.Abs(inside.x));
                    float angle = Mathf.Abs(Mathf.DeltaAngle(0f, gate.localEulerAngles.x));
                    least = Mathf.Min(least, angle);
                    most = Mathf.Max(most, angle);
                }
                hardest = Mathf.Max(hardest, fastest);
                if (match.Phase != RoundPhase.Playing) yield return Until(RoundPhase.Playing);
                Time.timeScale = 4f;
            }
            Debug.Log($"[Messung] Zug: Stoß {hardest:F1} m/s, höchstens {deepest:F1} m in der Lok, Schranke {least:F0} bis {most:F0} Grad");
            Assert.Greater(hardest, 8f);
            Assert.Less(least, 5f, "Schranke zu");
            Assert.Greater(most, 60f, "Schranke auf");
        }

        [UnityTest]
        public IEnumerator Pinball_NobodyHidesBehindTheSlings([Values(-19f, -16f, 17f, 19f)] float x)
        {
            yield return Load(Pinball);
            Place(two, new Vector3(0f, 0f, 0f));
            Place(one, new Vector3(x, 0f, 5f), 180f, 14f);
            one.SetInput(1f, 0f, true);
            float lowest = 0f;
            for (int i = 0; i < 250; i++)
            {
                yield return new WaitForFixedUpdate();
                Vector3 place = one.transform.position;
                if (Mathf.Abs(place.x - 0.85f) > 15f) lowest = Mathf.Min(lowest, place.z);
            }
            Assert.Greater(lowest, -4f, Describe(one));
        }

        /// <summary>Mit Vollgas gegen den Rand und dann rückwärts: Man muss überall wieder wegkommen.</summary>
        [UnityTest]
        public IEnumerator Edge_LetsYouReverseAway([Values(Pool, Pizza)] int map)
        {
            yield return Load(map);
            match.enabled = false;
            two.gameObject.SetActive(false);
            foreach (Bumper bumper in Map.bumpers) bumper.gameObject.SetActive(false); // Die schubsen selbst.
            Time.timeScale = 10f;
            float worst = float.PositiveInfinity;
            string where = "";
            for (int i = 0; i < 48; i++)
                foreach (float turned in new[] { -35f, 0f, 35f })
                {
                    Vector3 outward = Towards(i * 7.5f), start = outward;
                    while (Map.DistanceToEdge(start + outward) < -4f) start += outward;
                    Place(one, start, i * 7.5f + turned, 10f);
                    one.SetInput(1f, 0f);
                    yield return Steps(80);
                    if (one.transform.position.y < -0.4f) continue; // im Loch
                    one.SetInput(-1f, 0f);
                    yield return Steps(50);
                    float away = -one.ForwardSpeed;
                    if (away >= worst || one.transform.position.y < -0.4f) continue;
                    worst = away;
                    where = $"{away:F1} m/s rückwärts, Richtung {i * 7.5f} + {turned}, {Describe(one)}";
                }
            Debug.Log("[Messung] Zurücksetzen am schlechtesten: " + where);
            Assert.Greater(worst, 5f, where);
        }

        string Describe(CarController car)
        {
            var touching = new List<string>();
            foreach (Collider other in Physics.OverlapBox(car.transform.position + Vector3.up, new Vector3(1.5f, 1f, 1.9f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (other.attachedRigidbody != car.Body) touching.Add(other.name + (other.attachedRigidbody == null ? "" : "/" + other.attachedRigidbody.name));
            return $"{Map.title} {car.name} {car.transform.position} Blick {car.transform.eulerAngles} Räder {car.IsGrounded} Gas {car.Throttle} Lenkung {car.Steer:F1} betäubt {car.StunLeft:F1} Uhr {match.State.MapClock:F0} an {string.Join(", ", touching)}";
        }

        /// <summary>Vier Autos fahren wild durcheinander: Niemand darf hinter der Bande hängen bleiben oder sich festfahren.</summary>
        [UnityTest]
        public IEnumerator WildDriving_NeverGetsStuck([Values(Pool, Platter, Pinball, Pizza, Railway)] int map)
        {
            yield return Load(map, 4);
            // Der Flipper ist unten eckig, der Umriss aber rund.
            float beyond = map == Pinball ? 4.5f : 1f;
            var random = new System.Random(5);
            var still = new float[4];
            var outside = new float[4];
            var inputs = new (float throttle, float steer, bool boost)[4];
            float longestStill = 0f, longestOutside = 0f;
            Vector3 stillAt = default, outsideAt = default;
            int rounds = 0;
            for (float played = 0f; played < 75f;)
            {
                if (match.Phase == RoundPhase.MatchOver || match.Phase == RoundPhase.Menu) match.StartMatch();
                if (match.Phase != RoundPhase.Playing)
                {
                    Time.timeScale = 10f;
                    while (match.Phase != RoundPhase.Playing && match.Phase != RoundPhase.MatchOver) yield return null;
                    System.Array.Clear(still, 0, 4);
                    System.Array.Clear(outside, 0, 4);
                    rounds++;
                    continue;
                }
                Time.timeScale = 10f;
                for (int i = 0; i < 4; i++)
                {
                    CarController car = cars[i];
                    if (!car.IsDriving || car.IsOut) continue;
                    // Meistens vorwärts, manchmal zurück, wie jemand, der sich wieder herausfährt.
                    if (random.NextDouble() < 0.025)
                        inputs[i] = (random.NextDouble() < 0.7 ? 1f : -1f, (float)random.NextDouble() * 2f - 1f, random.NextDouble() < 0.3);
                    if (inputs[i].throttle == 0f) inputs[i].throttle = 1f;
                    // Wer eine Sekunde steht, versucht es andersherum. Hilft das nicht, steckt er wirklich fest.
                    if (still[i] >= 1f && still[i] % 1f < Time.fixedDeltaTime) inputs[i] = (-inputs[i].throttle, inputs[i].steer, false);
                    car.SetInput(inputs[i].throttle, inputs[i].steer, inputs[i].boost);
                    bool isStill = Flat(car.Body.linearVelocity - car.Ground.Flow) < 0.4f;
                    bool isOutside = Map.DistanceToEdge(car.transform.position) > beyond;
                    still[i] = isStill ? still[i] + Time.fixedDeltaTime : 0f;
                    outside[i] = isOutside ? outside[i] + Time.fixedDeltaTime : 0f;
                    if (still[i] > longestStill) (longestStill, stillAt) = (still[i], car.transform.position);
                    if (still[i] >= 3f && still[i] < 3f + Time.fixedDeltaTime) Debug.Log("[Messung] Steht: " + Describe(car));
                    if (outside[i] > longestOutside) (longestOutside, outsideAt) = (outside[i], car.transform.position);
                    Assert.Less(car.transform.position.magnitude, 60f);
                }
                yield return new WaitForFixedUpdate();
                played += Time.fixedDeltaTime;
            }
            Debug.Log($"[Messung] {Map.title}: {rounds} Runden, längster Stillstand {longestStill:F1} s bei {stillAt}, längste Zeit draußen {longestOutside:F1} s bei {outsideAt}");
            Assert.Less(longestStill, 4f, $"Festgefahren bei {stillAt}");
            Assert.Less(longestOutside, 5f, $"Draußen hängen geblieben bei {outsideAt}");
        }
    }
}
