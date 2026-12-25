using UnityEngine;

namespace Trunkd
{
    /// <summary>Dauergeräusche eines Autos: Motorbrummen nach Tempo und Reifenquietschen nach Rutschen.</summary>
    public sealed class CarSounds : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] SkidEffects skid;
        [SerializeField] RoundManager match;
        [SerializeField] AudioSource motor;
        [SerializeField] AudioSource tyres;
        [Tooltip("Verstimmt die Autos leicht gegeneinander, damit man sie unterscheiden kann.")]
        [SerializeField] float tone = 1f;
        [SerializeField] float idleVolume = 0.05f;
        [SerializeField] float motorVolume = 0.2f;
        [SerializeField] float skidVolume = 0.42f;

        float revs;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool audible = Time.timeScale > 0f && car.enabled && match.Phase != RoundPhase.Menu;
            float pace = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) / car.Tuning.maxSpeed);
            revs = Mathf.Lerp(revs, 0.75f * pace + 0.25f * Mathf.Abs(car.Throttle), 1f - Mathf.Exp(-9f * dt));

            // In der Zeitlupe brummt alles tiefer.
            float slow = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Time.timeScale));
            Fade(motor, audible ? Mathf.Lerp(idleVolume, motorVolume, revs) : 0f, 8f * dt);
            Fade(tyres, audible ? skid.Intensity * skidVolume : 0f, 14f * dt);
            motor.pitch = Mathf.Lerp(0.7f, 1.65f, revs) * tone * slow;
            tyres.pitch = Mathf.Lerp(0.85f, 1.12f, pace) * tone * slow;
            motor.panStereo = tyres.panStereo = Mathf.Clamp(transform.position.x / 28f, -0.6f, 0.6f);
        }

        static void Fade(AudioSource source, float volume, float step) => source.volume = Mathf.Lerp(source.volume, volume, Mathf.Clamp01(step));
    }
}
