using UnityEngine;

namespace Trunkd
{
    /// <summary>Geräusche eines Autos und seiner Figur: Motorbrummen nach Tempo, Quietschen nach Rutschen, Nitro, Landung, Platschen, Schreck und Lachen.</summary>
    public sealed class CarSounds : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] SkidEffects skid;
        [SerializeField] CarVisual look;
        [SerializeField] NitroEffects nitro;
        [SerializeField] RoundManager match;
        [SerializeField] AudioSource motor;
        [SerializeField] AudioSource tyres;
        [SerializeField] AudioSource jet;
        [Tooltip("Spielt die einmaligen Geräusche.")]
        [SerializeField] AudioSource voice;
        [SerializeField] AudioClip ignite;
        [SerializeField] AudioClip land;
        [SerializeField] AudioClip splash;
        [Header("Stimme der Figur")]
        [SerializeField] AudioSource mouth;
        [SerializeField] AudioClip ouch;
        [SerializeField] AudioClip laugh;
        [Range(0f, 1f)] [SerializeField] float mouthVolume = 0.8f;
        [Header("Mischung")]
        [Tooltip("Verstimmt die Autos leicht gegeneinander, damit man sie unterscheiden kann.")]
        [SerializeField] float tone = 1f;
        [SerializeField] float idleVolume = 0.05f;
        [SerializeField] float motorVolume = 0.2f;
        [SerializeField] float skidVolume = 0.42f;
        [SerializeField] float jetVolume = 0.4f;

        float revs;
        bool wasWet;

        void OnEnable()
        {
            nitro.Ignited += OnIgnited;
            look.Landed += OnLanded;
        }

        void OnDisable()
        {
            nitro.Ignited -= OnIgnited;
            look.Landed -= OnLanded;
        }

        public void SetSkidSound(AudioClip clip)
        {
            if (tyres.clip == clip) return;
            tyres.clip = clip;
            if (isActiveAndEnabled) tyres.Play(); // sonst startet es, sobald das Auto mitspielt
        }

        bool Audible => Time.timeScale > 0f && car.enabled && match.Phase != RoundPhase.Menu;

        void OnIgnited(CarController _) => Say(ignite, 0.85f);
        void OnLanded(CarVisual _, float strength) => Say(land, Mathf.Lerp(0.3f, 0.9f, strength));

        /// <summary>Die Figur erschrickt.</summary>
        public void Ouch(float pitch = 1f, float delay = 0f) => Speak(ouch, pitch, delay);

        /// <summary>Die Figur lacht über ihren Sieg.</summary>
        public void Laugh(float delay = 0f) => Speak(laugh, 1f, delay);

        void Speak(AudioClip clip, float pitch, float delay)
        {
            if (!isActiveAndEnabled) return;
            mouth.clip = clip;
            mouth.volume = mouthVolume;
            mouth.pitch = pitch;
            mouth.panStereo = Side;
            mouth.PlayDelayed(delay);
        }

        float Side => Mathf.Clamp(transform.position.x / 28f, -0.6f, 0.6f);

        void Say(AudioClip clip, float loudness)
        {
            if (!Audible) return;
            voice.pitch = tone * Random.Range(0.94f, 1.07f);
            voice.PlayOneShot(clip, loudness);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float pace = Mathf.Abs(car.ForwardSpeed) / car.Tuning.maxSpeed;
            float effort = 0.75f * Mathf.Clamp01(pace) + 0.25f * Mathf.Abs(car.Throttle) + 0.35f * Mathf.Clamp01(nitro.Power);
            revs = Mathf.Lerp(revs, effort, 1f - Mathf.Exp(-9f * dt));

            // In der Zeitlupe brummt alles tiefer.
            float slow = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Time.timeScale));
            Fade(motor, Audible ? Mathf.Lerp(idleVolume, motorVolume, revs) : 0f, 8f * dt);
            Fade(tyres, Audible ? skid.Intensity * skidVolume : 0f, 14f * dt);
            Fade(jet, Audible ? Mathf.Clamp01(nitro.Power) * jetVolume : 0f, 18f * dt);
            motor.pitch = Mathf.LerpUnclamped(0.7f, 1.65f, revs) * tone * slow;
            tyres.pitch = Mathf.Lerp(0.85f, 1.12f, pace) * tone * slow;
            jet.pitch = Mathf.Lerp(0.8f, 1.2f, pace * 0.6f) * tone * slow;
            motor.panStereo = tyres.panStereo = jet.panStereo = voice.panStereo = Side;

            bool wet = car.Ground.IsWet;
            if (wet && !wasWet && pace > 0.25f) Say(splash, Mathf.Lerp(0.4f, 0.9f, pace));
            wasWet = wet;
        }

        static void Fade(AudioSource source, float volume, float step) => source.volume = Mathf.Lerp(source.volume, volume, Mathf.Clamp01(step));
    }
}
