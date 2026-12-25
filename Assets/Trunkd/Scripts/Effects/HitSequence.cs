using System;
using System.Collections;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Der Treffer-Moment: Zeitlupe, das rammende Auto wird klein gequetscht und in den Kofferraum gesaugt,
    /// Klappe zu, das große Auto hüpft und beult sich aus, Konfetti-Explosion.
    /// Läuft in Echtzeit unabhängig von der Zeitlupe und lässt sich jederzeit abbrechen.
    /// </summary>
    public sealed class HitSequence : MonoBehaviour
    {
        [Header("Dauer der Abschnitte in Sekunden")]
        [SerializeField] float slowMotionTime = 0.55f;
        [SerializeField] float squashTime = 0.35f;
        [SerializeField] float suckTime = 0.42f;
        [SerializeField] float slamTime = 0.14f;
        [SerializeField] float struggleTime = 1f;
        [SerializeField] float flightTime = 1f;

        [Header("Wirkung")]
        [Tooltip("Tempo der Zeitlupe. 0,12 = gut achtmal langsamer.")]
        [Range(0.02f, 1f)] [SerializeField] float slowMotion = 0.12f;
        [Tooltip("Größe des kleinen Autos im Kofferraum.")]
        [Range(0.1f, 0.6f)] [SerializeField] float smallSize = 0.32f;
        [SerializeField] float closeUpDistance = 13f;
        [Tooltip("Tempo in m/s, mit dem das getroffene Auto aus der Arena fliegt (waagerecht, hoch).")]
        [SerializeField] Vector2 launchSpeed = new Vector2(24f, 21f);

        [Header("Verbindungen")]
        [SerializeField] PartyCamera view;
        [SerializeField] GameSounds sounds;
        [SerializeField] ArenaShrinker arena;
        [SerializeField] ParticleSystem confetti;
        [SerializeField] ParticleSystem puff;

        CarController driver;
        CarController victim;
        CarPose driverPose;
        CarPose victimPose;
        Coroutine running;
        float normalTimeScale;
        Vector3 landing;

        public bool IsPlaying { get; private set; }
        /// <summary>Ab der Explosion bis zum Ende der Szene.</summary>
        public bool HasExploded { get; private set; }

        public void Play(CarController driverCar, CarController victimCar)
        {
            driver = driverCar;
            victim = victimCar;
            driverPose = driver.GetComponent<CarPose>();
            victimPose = victim.GetComponent<CarPose>();
            normalTimeScale = Time.timeScale;
            HasExploded = false;
            IsPlaying = true;
            running = StartCoroutine(Run());
        }

        /// <summary>Springt ans Ende: rammendes Auto steht auf der Arena, das getroffene ist weg.</summary>
        public void Skip()
        {
            if (!IsPlaying) return;
            StopCoroutine(running);
            sounds.StopAll();
            if (!HasExploded)
            {
                landing = LandingSpot();
                Explode();
            }
            PutDriverDown();
            Finish();
        }

        void OnDisable()
        {
            // Beim Szenenwechsel können die Autos schon zerstört sein, darum nur die Zeitlupe beenden.
            if (IsPlaying) Time.timeScale = normalTimeScale;
            IsPlaying = false;
        }

        void Finish()
        {
            Time.timeScale = normalTimeScale;
            view.EndCloseUp();
            driverPose.Restore();
            victimPose.Restore();
            IsPlaying = false;
            HasExploded = false;
        }

        IEnumerator Run()
        {
            // 1. Zeitlupe: der echte Aufprall läuft langsam weiter, die Kamera zoomt heran.
            sounds.Play(Sfx.Crash);
            view.Shake(0.5f);
            view.StartCloseUp(driver.transform, victim.transform, closeUpDistance);
            Time.timeScale = normalTimeScale * slowMotion;
            yield return Animate(slowMotionTime, _ => { });
            Time.timeScale = normalTimeScale;

            driver.SetFrozen(true);
            victim.SetFrozen(true);
            Vector3 driverStart = driver.transform.position;
            Quaternion driverTurn = driver.transform.rotation;
            Vector3 victimStart = victim.transform.position;
            Quaternion victimTurn = victim.transform.rotation;
            Vector3 victimSpot = arena.ClampInside(victimStart, 2.5f);
            Quaternion victimUpright = Quaternion.LookRotation(FlatForward(victim.transform));
            Vector3 driverSpot = victimSpot + (driverStart - victimStart);
            driverSpot.y = 0f;

            // 2. Plopp: platt drücken, dann klein zusammenschnurren.
            sounds.Play(Sfx.Pop);
            puff.transform.position = driverSpot + Vector3.up;
            puff.Play();
            Vector3 flat = new Vector3(1.35f, 0.35f, 1.35f);
            yield return Animate(squashTime, p =>
            {
                float settle = Smooth(p);
                victim.transform.SetPositionAndRotation(Vector3.Lerp(victimStart, victimSpot, settle),
                    Quaternion.Slerp(victimTurn, victimUpright, settle));
                driver.transform.position = Vector3.Lerp(driverStart, driverSpot, settle);
                driverPose.Scale = p < 0.45f
                    ? Vector3.Lerp(Vector3.one, flat, Smooth(p / 0.45f))
                    : Vector3.LerpUnclamped(flat, Vector3.one * smallSize, Overshoot((p - 0.45f) / 0.55f));
            });

            // 3. In hohem Bogen in den Kofferraum.
            sounds.Play(Sfx.Suck);
            yield return Animate(suckTime, p =>
            {
                float pull = p * p;
                Vector3 path = Vector3.Lerp(driverSpot, victimPose.TrunkPosition, pull);
                driver.transform.position = path + Vector3.up * (3f * Mathf.Sin(pull * Mathf.PI));
                driver.transform.rotation = victimUpright * Quaternion.Euler(720f * pull, 0f, 0f);
            });

            // 4. Klappe zu.
            yield return Animate(slamTime, p => victimPose.SetLid(1f - p * p));
            sounds.Play(Sfx.Slam);
            view.Shake(0.75f);

            // 5. Hüpfen und ausbeulen, immer heftiger.
            int hopsPlayed = 0;
            const int hops = 4;
            yield return Animate(struggleTime, p =>
            {
                float beat = p * hops;
                if (hopsPlayed < Mathf.Min(hops, Mathf.FloorToInt(beat) + 1))
                {
                    sounds.Play(Sfx.Thump, 1f, 0.9f + 0.15f * hopsPlayed);
                    view.Shake(0.2f + 0.08f * hopsPlayed);
                    hopsPlayed++;
                }
                float hop = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
                float swell = Mathf.Lerp(0.1f, 0.45f, p);
                float side = Mathf.Floor(beat) % 2f == 0f ? 1f : -1f;
                victim.transform.SetPositionAndRotation(
                    victimSpot + Vector3.up * (hop * Mathf.Lerp(0.35f, 0.9f, p)),
                    victimUpright * Quaternion.Euler(-9f * hop, 0f, 11f * hop * side));
                victimPose.Scale = new Vector3(1f + swell * (0.5f + hop), 1f + swell * (1f - hop) * 0.8f, 1f + swell * hop * 0.5f);
                victimPose.SetLid(0.12f * hop);
                driver.transform.SetPositionAndRotation(victimPose.TrunkPosition, victim.transform.rotation);
            });

            // 6. Explosion: kleines Auto schießt heraus, das große fliegt aus der Arena.
            landing = LandingSpot();
            Vector3 takeOff = victimPose.TrunkPosition;
            Quaternion landingTurn = Quaternion.LookRotation(FlatForward(victim.transform));
            Explode();
            yield return Animate(flightTime, p =>
            {
                driver.transform.position = Vector3.Lerp(takeOff, landing, p) + Vector3.up * (7f * 4f * p * (1f - p));
                driver.transform.rotation = landingTurn * Quaternion.Euler(-720f * p, 0f, 0f);
                driverPose.Scale = Vector3.one * Mathf.Lerp(smallSize, 1f, Overshoot(Mathf.Clamp01(p * 1.6f)));
            });

            PutDriverDown();
            sounds.Play(Sfx.Land);
            view.Shake(0.35f);
            yield return Animate(0.22f, p =>
            {
                float squash = Mathf.Sin(p * Mathf.PI) * 0.3f;
                driverPose.Scale = new Vector3(1f + squash, 1f - squash, 1f + squash);
            });
            Finish();
        }

        void Explode()
        {
            HasExploded = true;
            Vector3 center = victimPose.TrunkPosition;
            confetti.transform.position = center;
            confetti.Play();
            sounds.Play(Sfx.Explosion);
            view.EndCloseUp();
            view.Shake(1f);

            victimPose.Scale = Vector3.one;
            victimPose.SetLid(1.7f);
            Vector3 outward = victim.transform.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1f) outward = FlatForward(victim.transform);
            victim.LaunchAway(outward.normalized * launchSpeed.x + Vector3.up * launchSpeed.y);
        }

        void PutDriverDown()
        {
            Vector3 heading = FlatForward(driver.transform);
            driver.SetFrozen(false);
            driver.ResetTo(landing + Vector3.up * 0.05f, Quaternion.LookRotation(heading));
            driverPose.Restore();
        }

        /// <summary>In der freien Mitte zwischen den Prellböcken.</summary>
        Vector3 LandingSpot()
        {
            Vector3 spot = victim.transform.position;
            spot.y = 0f;
            return Vector3.ClampMagnitude(spot, 3.5f * arena.Size);
        }

        /// <summary>Ruft <paramref name="step"/> jedes Bild mit dem Fortschritt 0 bis 1 auf, am Ende sicher mit 1.</summary>
        IEnumerator Animate(float duration, Action<float> step)
        {
            for (float time = 0f; time < duration; time += Mathf.Min(Time.unscaledDeltaTime, 0.05f) * normalTimeScale)
            {
                step(time / duration);
                yield return null;
            }
            step(1f);
        }

        static Vector3 FlatForward(Transform car)
        {
            Vector3 forward = Vector3.ProjectOnPlane(car.forward, Vector3.up);
            return forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
        }

        static float Smooth(float p) => Mathf.SmoothStep(0f, 1f, p);

        /// <summary>Schießt kurz übers Ziel hinaus und federt zurück.</summary>
        static float Overshoot(float p)
        {
            float q = p - 1f;
            return 1f + 2.7f * q * q * q + 1.7f * q * q;
        }
    }
}
