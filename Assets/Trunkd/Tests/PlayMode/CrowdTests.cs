using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Trunkd.Tests
{
    /// <summary>Runden zu dritt und zu viert: Ausscheiden bis zum Letzten, Startplätze, Kamera und Anzeige.</summary>
    public sealed class CrowdTests
    {
        RoundManager match;
        CarController[] cars;
        MatchHud hud;
        readonly List<(int player, bool fell)> knocked = new List<(int, bool)>();

        IEnumerator Load(int players, int map = 0, bool playing = true)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            hud = Object.FindAnyObjectByType<MatchHud>();
            cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            knocked.Clear();
            match.KnockedOut += (player, fell) => knocked.Add((player, fell));
            yield return null;
            match.SetLocalPlayers(players);
            match.ChooseMap(map);
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            match.StartMatch();
            if (playing) yield return Until(RoundPhase.Playing);
        }

        IEnumerator Until(RoundPhase phase)
        {
            Time.timeScale = 10f;
            for (float t = 0f; match.Phase != phase && t < 40f; t += Time.unscaledDeltaTime) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(phase, match.Phase);
        }

        IEnumerator AfterTieWindow() { yield return new WaitForSeconds(match.Rules.tieWindow + 0.15f); }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator LastOneStanding_GetsThePoint()
        {
            yield return Load(4);
            match.ReportHit(2, 0);
            yield return AfterTieWindow();
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
            CollectionAssert.AreEqual(new[] { (0, false) }, knocked);
            Assert.IsTrue(cars[0].IsOut);
            Assert.AreEqual("BOLLER IST RAUS!", hud.Root.Q<Label>("callout").text);
            Assert.AreEqual(0, match.Score.RoundsOf(2), "Für Zwischentreffer gibt es noch keinen Punkt.");

            match.ReportHit(0, 1);
            match.ReportHit(1, 0);
            yield return AfterTieWindow();
            Assert.AreEqual(3, match.Alive.Count, "Wer raus ist, trifft nicht und wird nicht getroffen.");

            match.ReportHit(3, 1);
            yield return AfterTieWindow();
            Assert.AreEqual(2, match.Alive.Count);
            match.ReportHit(3, 2);
            yield return AfterTieWindow();
            Assert.AreEqual(RoundPhase.HitMoment, match.Phase, "Der letzte Treffer bekommt die große Szene.");
            Assert.AreEqual(3, match.RoundWinner);
            yield return Until(RoundPhase.RoundOver);
            Assert.AreEqual(1, match.Score.RoundsOf(3));
            yield return null; // Die Anzeige zieht ein Bild später nach.
            StringAssert.Contains("ENTE", hud.Root.Q<Label>("banner").text);

            yield return Until(RoundPhase.Countdown);
            Assert.AreEqual(4, match.Alive.Count);
            foreach (CarController car in cars)
            {
                Assert.IsTrue(car.gameObject.activeSelf && !car.IsOut && car.Body.detectCollisions && !car.Body.isKinematic, car.name);
                Assert.AreEqual(1f, car.transform.localScale.x, 0.001f, car.name);
            }
        }

        [UnityTest]
        public IEnumerator TwoWhoHitEachOther_AreBothOut()
        {
            yield return Load(3);
            match.ReportHit(0, 1);
            match.ReportHit(1, 0);
            yield return AfterTieWindow();
            Assert.AreEqual(2, knocked.Count);
            Assert.AreEqual(2, match.RoundWinner, "Der Dritte bleibt übrig.");
            Assert.AreEqual(1, match.Score.RoundsOf(2));

            yield return Until(RoundPhase.Playing);
            match.ReportHit(0, 1);
            match.ReportHit(1, 2);
            match.ReportHit(2, 0);
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.AreEqual(-1, match.RoundWinner, "Alle auf einmal: Die Runde zählt nicht.");
            yield return Until(RoundPhase.Playing);
            Assert.AreEqual(2, match.RoundNumber);
            Assert.AreEqual(3, match.Alive.Count);
        }

        [UnityTest]
        public IEnumerator RealRam_KnocksOneOut_AndTheOthersPlayOn()
        {
            yield return Load(4);
            foreach (Bumper bumper in Object.FindObjectsByType<Bumper>()) bumper.gameObject.SetActive(false);
            cars[2].ResetTo(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            cars[3].ResetTo(new Vector3(-6f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
            for (float t = 0f; t < 1.5f && match.Alive.Count == 4; t += Time.deltaTime)
            {
                cars[3].SetInput(1f, 0f, false);
                yield return null;
            }
            cars[3].SetInput(0f, 0f, false);
            CollectionAssert.AreEqual(new[] { (2, false) }, knocked);
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
            float before = cars[2].transform.position.magnitude;
            yield return new WaitForSeconds(0.7f);
            Assert.Greater(cars[2].transform.position.magnitude, before + 5f, "Der Getroffene fliegt vom Feld.");
            Assert.AreEqual(1f, Time.timeScale, "Die Zeitlupe endet, die anderen fahren weiter.");
        }

        [UnityTest]
        public IEnumerator FallingOff_KnocksOneOutAtATime()
        {
            yield return Load(4, 1);
            cars[1].ResetTo(new Vector3(40f, -4f, 0f), Quaternion.identity);
            yield return new WaitForSeconds(0.1f);
            CollectionAssert.AreEqual(new[] { (1, true) }, knocked);
            Assert.AreEqual(RoundPhase.Playing, match.Phase);
            cars[0].ResetTo(new Vector3(40f, -4f, 0f), Quaternion.identity);
            cars[3].ResetTo(new Vector3(-40f, -4f, 0f), Quaternion.identity);
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(2, match.RoundWinner);
            Assert.IsTrue(match.WonByFall);
        }

        [UnityTest]
        public IEnumerator EveryMap_HasFourFreeStartPlaces_AndTheCameraSeesAllCars([NUnit.Framework.Range(0, 9)] int map)
        {
            // Noch vor dem Startsignal, danach drehen und bewegen sich manche Karten.
            yield return Load(4, map, false);
            for (int i = 0; i < 40; i++) yield return new WaitForFixedUpdate();
            var view = Object.FindAnyObjectByType<PartyCamera>().GetComponent<Camera>();
            yield return new WaitForSeconds(1f);
            List<StartPlace> places = match.Maps.Current.DrawStarts(4, match.State.Luck);
            for (int i = 0; i < cars.Length; i++)
            {
                Vector3 away = cars[i].transform.position - places[i].position;
                away.y = 0f;
                Assert.Less(away.magnitude, 0.5f, $"{cars[i].name} wurde vom Startplatz geschoben.");
                Assert.IsTrue(cars[i].IsGrounded, cars[i].name);
                Assert.Greater(cars[i].transform.up.y, 0.96f, cars[i].name);
                Vector3 seen = view.WorldToViewportPoint(cars[i].transform.position);
                Assert.IsTrue(seen.z > 0f && seen.x > 0.03f && seen.x < 0.97f && seen.y > 0.03f && seen.y < 0.92f, $"{cars[i].name} ist nicht im Bild: {seen}");
                for (int other = 0; other < i; other++)
                    Assert.Greater(Vector3.Distance(cars[i].transform.position, cars[other].transform.position), 6f);
                // Geradeaus ist erst einmal frei.
                Vector3 from = cars[i].transform.position + Vector3.up * 0.7f;
                foreach (RaycastHit hit in Physics.SphereCastAll(from, 0.6f, cars[i].transform.forward, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                    Assert.IsTrue(hit.rigidbody == cars[i].Body || hit.normal.y > 0.7f, $"{cars[i].name} startet vor {hit.collider.name}.");
            }
        }

        [UnityTest]
        public IEnumerator Hud_ShowsOnlyWhoPlays_AndFadesWhoIsOut()
        {
            yield return Load(3);
            yield return null;
            List<VisualElement> slots = hud.Root.Query(className: "player").ToList();
            Assert.AreEqual(3, slots.FindAll(slot => !slot.ClassListContains("hidden")).Count);
            Assert.IsTrue(hud.Root.ClassListContains("hud--crowd"));
            match.ReportHit(0, 2);
            yield return AfterTieWindow();
            yield return null;
            Assert.AreEqual(1, slots.FindAll(slot => slot.ClassListContains("player--out") && !slot.ClassListContains("hidden")).Count);
            Assert.IsFalse(cars[3].gameObject.activeSelf);
        }
    }
}
