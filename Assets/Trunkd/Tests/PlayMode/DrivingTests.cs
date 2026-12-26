using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Trunkd.Tests
{
    /// <summary>Fährt die echten Autos in der echten Szene. Läuft im Zeitraffer, die Physikschritte bleiben gleich.</summary>
    public sealed class DrivingTests
    {
        CarController one;
        CarController two;

        static float Radius => Object.FindAnyObjectByType<Maps>().Current.outline.halfSize.x;

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            // Nur das Fahren testen: keine Eingabe, kein Rundenablauf.
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            Object.FindAnyObjectByType<RoundManager>().enabled = false;
            foreach (Bumper bumper in Object.FindObjectsByType<Bumper>()) bumper.gameObject.SetActive(false);
            one = GameObject.Find("Car Player 1").GetComponent<CarController>();
            two = GameObject.Find("Car Player 2").GetComponent<CarController>();
            foreach (string other in new[] { "Car Player 3", "Car Player 4" }) GameObject.Find(other).SetActive(false);
            Time.timeScale = 8f;
            yield return Seconds(0.4f);
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator FullThrottle_IsNearTopSpeedWithinHalfASecond()
        {
            one.SetInput(1f, 0f);
            yield return Seconds(0.5f);
            Assert.Greater(one.ForwardSpeed, one.Tuning.maxSpeed * 0.9f);
        }

        /// <summary>Quietschen, Qualm und Spuren hängen alle an SkidEffects.Intensity.</summary>
        [UnityTest]
        public IEnumerator SharpCurves_SquealAndLeaveMarks_StraightDrivingDoesNot()
        {
            var skid = one.GetComponent<SkidEffects>();
            Mesh marks = Object.FindAnyObjectByType<SkidMarks>().GetComponent<MeshFilter>().sharedMesh;
            ParticleSystem smoke = one.transform.Find("Visual/Skid Smoke").GetComponent<ParticleSystem>();
            one.ResetTo(new Vector3(0f, 0.05f, -11f), Quaternion.identity);
            Time.timeScale = 1f;
            one.SetInput(1f, 0f);
            yield return Seconds(0.75f);
            float straight = skid.Intensity;

            float curve = 0f;
            int puffs = 0;
            one.SetInput(1f, 1f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                yield return null;
                curve = Mathf.Max(curve, skid.Intensity);
                puffs = Mathf.Max(puffs, smoke.particleCount);
            }
            int visible = System.Array.FindAll(marks.colors, c => c.a > 0.2f).Length / 4;
            Debug.Log($"[Messung] Rutschen geradeaus {straight:F2}, scharfe Kurve {curve:F2}, {puffs} Wölkchen, {visible} Spurstücke");
            Assert.Less(straight, 0.05f);
            Assert.Greater(curve, 0.5f);
            Assert.Greater(puffs, 5);
            Assert.Greater(visible, 10);
        }

        [UnityTest]
        public IEnumerator FullSteer_TurnsAroundInUnderOneAndAHalfSeconds_AndSlides()
        {
            one.SetInput(1f, 0f);
            yield return Seconds(0.4f);
            one.SetInput(1f, 1f);
            Vector3 startForward = one.transform.forward;
            float slide = 0f;
            float time = 0f;
            while (Vector3.Angle(startForward, one.transform.forward) < 170f && time < 1.5f)
            {
                yield return new WaitForFixedUpdate();
                time += Time.fixedDeltaTime;
                slide = Mathf.Max(slide, Mathf.Abs(one.SidewaysSpeed));
            }
            Debug.Log($"[Messung] Wende in {time:F2}s, seitliches Rutschen max {slide:F1} m/s");
            Assert.Less(time, 1.5f);
            Assert.That(slide, Is.InRange(2f, 9f), "Soll leicht driften: weder Schienen noch Eis.");
        }

        [UnityTest]
        public IEnumerator Throttle_Backwards_Reverses()
        {
            one.ResetTo(new Vector3(0f, 0.05f, 6f), Quaternion.identity);
            one.SetInput(-1f, 0f);
            yield return Seconds(0.3f);
            Assert.Less(one.ForwardSpeed, -8f);
            yield return Seconds(0.3f);
            Assert.AreEqual(-one.Tuning.maxSpeed, one.ForwardSpeed, 1f, "Rückwärts soll so schnell sein wie vorwärts.");
        }

        [UnityTest]
        public IEnumerator Parked_StaysPutAndLevel()
        {
            Vector3 start = one.transform.position;
            yield return Seconds(3f);
            Assert.Less(Vector3.Distance(start, one.transform.position), 0.1f);
            Assert.Greater(one.transform.up.y, 0.99f);
        }

        [UnityTest]
        public IEnumerator OnItsRoofOrSide_RightsItself([Values(90f, 180f, 270f)] float roll)
        {
            one.ResetTo(new Vector3(0f, 1.3f, 0f), Quaternion.Euler(0f, 90f, roll));
            yield return Seconds(2.5f);
            Assert.Greater(one.transform.up.y, 0.95f);
            Assert.IsTrue(one.IsGrounded);
        }

        [UnityTest]
        public IEnumerator Ramming_ShovesTheOtherCar()
        {
            // Seitlicher Treffer in die Tür
            two.ResetTo(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            one.ResetTo(new Vector3(-8f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
            yield return Seconds(0.2f);
            one.SetInput(1f, 0f);
            float topSpeed = 0f;
            float sinceContact = 0f;
            // Nur der erste Stoß zählt. Bei gehaltenem Vollgas rammt das Auto sein Opfer danach noch einmal.
            for (float t = 0f; t < 1.2f && sinceContact < 0.1f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                topSpeed = Mathf.Max(topSpeed, two.Body.linearVelocity.x);
                if (topSpeed > 0.5f) sinceContact += Time.fixedDeltaTime;
            }
            Debug.Log($"[Messung] Gerammtes Auto wurde auf {topSpeed:F1} m/s geschoben");
            Assert.That(topSpeed, Is.InRange(8f, 16f), "Rempler soll spürbar sein, aber niemanden abschießen.");
        }

        [UnityTest]
        public IEnumerator NobodyEscapesTheArena([Values(0f, 5.6f, 40f, 75f)] float angle, [Values(false, true)] bool backwards)
        {
            // Mit Vollgas aus der Mitte gegen die Bande, dabei leicht lenken, damit das Auto auch daran entlangrutscht.
            one.ResetTo(new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, angle, 0f));
            float farthest = 0f, highest = 0f;
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                one.SetInput(backwards ? -1f : 1f, t < 1.5f ? 0f : 0.25f);
                yield return new WaitForFixedUpdate();
                Vector3 p = one.transform.position;
                farthest = Mathf.Max(farthest, new Vector2(p.x, p.z).magnitude);
                highest = Mathf.Max(highest, p.y);
            }
            Assert.That(farthest, Is.InRange(Radius - 4f, Radius), "Soll bis zur Bande kommen, aber nicht hindurch.");
            Assert.Less(highest, 1.5f, "Klettert an der Bande hoch.");
            Assert.Greater(one.transform.up.y, 0.8f);
        }

        [UnityTest]
        public IEnumerator Wall_BouncesCarBack_AndItCanDriveAway()
        {
            one.ResetTo(new Vector3(10f - Radius, 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
            one.SetInput(1f, 0f);
            float bounce = 0f;
            for (float t = 0f; t < 1.2f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                bounce = Mathf.Max(bounce, one.Body.linearVelocity.x);
            }
            Debug.Log($"[Messung] Abprall von der Bande mit {bounce:F1} m/s");
            Assert.That(bounce, Is.InRange(2f, 9f));
            one.SetInput(-1f, 0f);
            yield return Seconds(1f);
            Assert.Greater(one.transform.position.x, 8f - Radius, "Auto hängt an der Bande fest.");
        }

        [UnityTest]
        public IEnumerator ClosingWall_PushesParkedCarsInward()
        {
            var arena = Object.FindAnyObjectByType<ArenaShrinker>();
            one.ResetTo(new Vector3(2.4f - Radius, 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
            two.ResetTo(new Vector3(0f, 0.05f, 1.8f - Radius), Quaternion.Euler(0f, 90f, 0f));
            const float duration = 40f;
            for (float t = 0f; t < duration; t += Time.fixedDeltaTime)
            {
                arena.SetProgress(t / duration);
                yield return new WaitForFixedUpdate();
            }
            foreach (CarController car in new[] { one, two })
            {
                Assert.Less(new Vector2(car.transform.position.x, car.transform.position.z).magnitude, Radius * arena.Size, car.name);
                Assert.Greater(car.transform.up.y, 0.9f, car.name);
                Assert.Less(car.transform.position.y, 0.5f, car.name);
            }
        }

        [UnityTest]
        public IEnumerator BothCarsStayInFrame_WhileRacingAround()
        {
            Time.timeScale = 2f;
            var probe = new GameObject("Probe").AddComponent<FrameProbe>();
            probe.Cars = new[] { one, two };
            var random = new System.Random(7);
            for (int leg = 0; leg < 14; leg++)
            {
                one.SetInput(1f, (float)random.NextDouble() * 2f - 1f);
                two.SetInput(1f, (float)random.NextDouble() * 2f - 1f);
                yield return Seconds(0.6f);
            }
            Debug.Log($"[Messung] Kleinster Abstand zum Bildrand {probe.SmallestMargin:P0} in {probe.Frames} Bildern");
            Assert.Greater(probe.Frames, 50);
            Assert.Greater(probe.SmallestMargin, 0.02f);
        }

        static IEnumerator Seconds(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }
    }

    /// <summary>Misst nach der Kamerabewegung jedes Bildes, wie nah die Autos dem Bildrand kommen.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class FrameProbe : MonoBehaviour
    {
        public CarController[] Cars;
        public float SmallestMargin = 1f;
        public int Frames;

        // Nicht Camera.main: Im Hauptmenü ruht die Spielkamera.
        Camera view;

        void Awake() => view = FindAnyObjectByType<PartyCamera>().GetComponent<Camera>();

        void LateUpdate()
        {
            Frames++;
            foreach (CarController car in Cars)
            {
                Vector3 p = view.WorldToViewportPoint(car.transform.position);
                SmallestMargin = Mathf.Min(SmallestMargin, p.x, 1f - p.x, p.y, 1f - p.y);
            }
        }
    }
}
