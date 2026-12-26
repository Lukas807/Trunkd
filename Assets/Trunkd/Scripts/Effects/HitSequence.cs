using System;
using System.Collections;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Der Volltreffer: Zeitlupe aus der Nähe mit Comic-Knall, Sternen und Schrauben, der Gegner hebt ab
    /// und fliegt aus dem Spielzimmer, der Sieger hüpft vor Freude.
    /// Läuft in Echtzeit unabhängig von der Zeitlupe und lässt sich jederzeit abbrechen.
    /// </summary>
    public sealed class HitSequence : MonoBehaviour
    {
        [Header("Dauer der Abschnitte in Sekunden")]
        [SerializeField] float slowMotionTime = 1.35f;
        [SerializeField] float flightTime = 0.45f;
        [SerializeField] float danceTime = 1.1f;

        [Header("Wirkung")]
        [Tooltip("Tempo der Zeitlupe. 0,06 = gut sechzehnmal langsamer.")]
        [Range(0.02f, 1f)] [SerializeField] float slowMotion = 0.06f;
        [SerializeField] float closeUpDistance = 10f;
        [Tooltip("Tempo in m/s, mit dem das getroffene Auto wegfliegt (waagerecht, hoch).")]
        [SerializeField] Vector2 launchSpeed = new Vector2(25f, 20f);
        [SerializeField] int stars = 24;
        [SerializeField] int screws = 14;

        [Header("Verbindungen")]
        [SerializeField] PartyCamera view;
        [SerializeField] GameSounds sounds;
        [SerializeField] HitStop hitStop;
        [SerializeField] Transform burst;
        [SerializeField] ParticleSystem starBits;
        [SerializeField] ParticleSystem screwBits;
        [SerializeField] ParticleSystem confetti;

        CarPose driverPose;
        CarVisual driverLook;
        CarVisual victimLook;
        Coroutine running;
        float normalTimeScale;

        public bool IsPlaying { get; private set; }

        void Awake() => burst.gameObject.SetActive(false);

        public void Play(CarController driver, CarController victim)
        {
            driverPose = driver.GetComponent<CarPose>();
            driverLook = driver.GetComponent<CarVisual>();
            victimLook = victim.GetComponent<CarVisual>();
            hitStop.End();
            normalTimeScale = Time.timeScale;
            IsPlaying = true;
            running = StartCoroutine(Run(driver, victim));
        }

        /// <summary>Schleudert ein Auto in diese Richtung vom Feld.</summary>
        public void Launch(CarController car, Vector3 push) => car.LaunchAway(push * launchSpeed.x + Vector3.up * launchSpeed.y);

        /// <summary>Springt ans Ende: Der Sieger steht auf dem Teppich, der andere ist unterwegs.</summary>
        public void Skip()
        {
            if (!IsPlaying) return;
            StopCoroutine(running);
            sounds.StopAll();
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
            burst.gameObject.SetActive(false);
            driverPose.Restore();
            LookAhead();
            IsPlaying = false;
        }

        void LookAhead()
        {
            driverLook.LookTowards(null);
            victimLook.LookTowards(null);
        }

        IEnumerator Run(CarController driver, CarController victim)
        {
            Vector3 push = victim.transform.position - driver.transform.position;
            push.y = 0f;
            push = push.sqrMagnitude > 0.01f ? push.normalized : driver.transform.forward;
            Vector3 middle = (victim.transform.position + driver.transform.position) * 0.5f + Vector3.up * 0.9f;

            // 1. Knall in Zeitlupe
            Launch(victim, push);
            driverLook.Kick(-push, 1.2f);
            victimLook.Kick(push, 2f);
            sounds.Play(Sfx.Crash);
            victim.GetComponent<CarSounds>().Ouch(0.72f, 0.3f); // in Zeitlupe, darum tief und lang
            view.Shake(0.8f);
            view.StartCloseUp(middle + push * 0.6f + Vector3.up * 0.5f, push, closeUpDistance);
            Time.timeScale = normalTimeScale * slowMotion;
            // Beide zeigen der Kamera ihr Gesicht: Der Sieger schielt zum Gegner, der guckt fassungslos ins Bild.
            driverLook.LookTowards(push * 0.9f - view.CloseUpDirection);
            victimLook.LookTowards(-push * 0.35f - view.CloseUpDirection);
            Scatter(starBits, stars, middle, push);
            Scatter(screwBits, screws, middle, push);

            burst.position = middle + view.CloseUpDirection * 2.2f + Vector3.up * 0.6f;
            burst.rotation = Quaternion.LookRotation(view.CloseUpDirection);
            burst.gameObject.SetActive(true);
            yield return Animate(slowMotionTime, p =>
            {
                float grow = Overshoot(Mathf.Clamp01(p * 7f));
                float fade = Mathf.Clamp01((1f - p) * 9f);
                burst.localScale = Vector3.one * Mathf.Max(0.01f, grow * fade * (1f + 0.12f * p));
            });
            burst.gameObject.SetActive(false);
            Time.timeScale = normalTimeScale;

            // 2. Abflug
            LookAhead();
            sounds.Play(Sfx.Fly);
            view.EndCloseUp();
            view.Shake(0.5f);
            confetti.transform.position = middle;
            confetti.Play();
            var trail = victim.GetComponent<SkidEffects>();
            yield return Animate(flightTime, _ => trail.TrailSmoke());

            // 3. Freudentanz: zwei Hüpfer mit Drehung
            driver.GetComponent<CarSounds>().Laugh();
            yield return Animate(danceTime, p =>
            {
                float hop = Mathf.Abs(Mathf.Sin(p * 2f * Mathf.PI));
                driverPose.Set(hop * 1.3f, 360f * Mathf.SmoothStep(0f, 1f, p), 0.22f * (1f - hop) * Mathf.Sin(p * Mathf.PI));
            });
            Finish();
        }

        /// <summary>Verteilt die Teile als Kranz um den Knall, aufrecht zur Kamera, damit sie die Gesichter nicht verdecken.</summary>
        void Scatter(ParticleSystem system, int count, Vector3 center, Vector3 push)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(-0.1f, 1.1f) * Mathf.PI;
                Vector3 away = push * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) + view.CloseUpDirection * UnityEngine.Random.Range(-0.35f, 0.5f);
                var bit = new ParticleSystem.EmitParams
                {
                    position = center + away * UnityEngine.Random.Range(1.3f, 3.6f),
                    velocity = away * UnityEngine.Random.Range(6f, 20f)
                };
                system.Emit(bit, 1);
            }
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

        /// <summary>Schießt kurz übers Ziel hinaus und federt zurück.</summary>
        static float Overshoot(float p)
        {
            float q = p - 1f;
            return 1f + 2.7f * q * q * q + 1.7f * q * q;
        }
    }
}
