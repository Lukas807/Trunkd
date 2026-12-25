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
            one.SetInput(-1f, 0f);
            yield return Seconds(0.3f);
            Assert.Less(one.ForwardSpeed, -5f);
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
        public IEnumerator NoseFitsIntoTheTrunk()
        {
            two.ResetTo(new Vector3(4f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
            two.Body.constraints = RigidbodyConstraints.FreezeAll;
            one.ResetTo(new Vector3(-6f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
            yield return Seconds(0.2f);
            one.SetInput(1f, 0f);
            float deepest = 0f;
            for (float t = 0f; t < 1.5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                float nose = two.transform.InverseTransformPoint(one.transform.TransformPoint(0f, 0.6f, 1.55f)).z;
                deepest = Mathf.Max(deepest, nose + 1.8f);
            }
            Debug.Log($"[Messung] Nase steckt {deepest:F2} m im Kofferraum");
            Assert.Greater(deepest, 0.6f);
        }

        [UnityTest]
        public IEnumerator DrivingOffTheEdge_RespawnsOnTheArena()
        {
            one.ResetTo(new Vector3(-12f, 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
            one.SetInput(1f, 0f);
            float time = 0f;
            while (one.transform.position.y > -3f && time < 3f)
            {
                yield return new WaitForFixedUpdate();
                time += Time.fixedDeltaTime;
            }
            Assert.Less(time, 3f, "Auto ist nicht heruntergefallen.");
            one.SetInput(0f, 0f);
            yield return Seconds(1.4f);
            Assert.Less(one.transform.position.y, -3f, "Zu früh zurück.");
            yield return Seconds(0.8f);
            Assert.Greater(one.transform.position.y, -0.2f);
            Assert.IsTrue(one.IsGrounded);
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

        void LateUpdate()
        {
            Frames++;
            foreach (CarController car in Cars)
            {
                if (car.transform.position.y < -0.5f) continue; // stürzt gerade ab
                Vector3 p = Camera.main.WorldToViewportPoint(car.transform.position);
                SmallestMargin = Mathf.Min(SmallestMargin, p.x, 1f - p.x, p.y, 1f - p.y);
            }
        }
    }
}
