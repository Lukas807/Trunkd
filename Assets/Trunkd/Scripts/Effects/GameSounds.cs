using System;
using UnityEngine;

namespace Trunkd
{
    public enum Sfx { Bump, Boing, Crash, Pop, Suck, Slam, Thump, Explosion, Land, Fall, Beep, Go, Point, Victory }

    /// <summary>Spielt alle Geräusche ab und hängt sich dafür an Rempler, Prellböcke und den Rundenablauf.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class GameSounds : MonoBehaviour
    {
        [Tooltip("Reihenfolge wie im Enum Sfx.")]
        [SerializeField] AudioClip[] clips;
        [Range(0f, 1f)] [SerializeField] float volume = 0.8f;
        [SerializeField] RoundManager match;
        [SerializeField] CarController[] cars;
        [SerializeField] Bumper[] bumpers;

        AudioSource source;
        RoundPhase lastPhase;
        int lastCount;
        bool[] falling;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            falling = new bool[cars.Length];
        }

        void OnEnable()
        {
            foreach (CarController car in cars) car.Bumped += OnBumped;
            foreach (Bumper bumper in bumpers) bumper.Popped += OnBumperPopped;
        }

        void OnDisable()
        {
            foreach (CarController car in cars) car.Bumped -= OnBumped;
            foreach (Bumper bumper in bumpers) bumper.Popped -= OnBumperPopped;
        }

        public void Play(Sfx sound, float loudness = 1f, float pitch = 1f)
        {
            source.pitch = pitch;
            source.PlayOneShot(clips[(int)sound], volume * loudness);
        }

        public void StopAll() => source.Stop();

        void OnBumped(float speed) =>
            Play(Sfx.Bump, Mathf.InverseLerp(0f, 14f, speed), UnityEngine.Random.Range(0.9f, 1.15f));

        void OnBumperPopped() => Play(Sfx.Boing, 0.8f, UnityEngine.Random.Range(0.92f, 1.1f));

        void Update()
        {
            PlayCountdown();
            PlayFalls();
        }

        void PlayCountdown()
        {
            int count = match.CountdownNumber;
            if (count != lastCount && count > 0) Play(Sfx.Beep);
            lastCount = count;

            if (match.Phase == lastPhase) return;
            lastPhase = match.Phase;
            if (lastPhase == RoundPhase.Playing) Play(Sfx.Go);
            else if (lastPhase == RoundPhase.RoundOver && match.RoundWinner >= 0) Play(Sfx.Point);
            else if (lastPhase == RoundPhase.MatchOver) Play(Sfx.Victory);
        }

        void PlayFalls()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                bool isFalling = cars[i].transform.position.y < -1f;
                if (isFalling && !falling[i] && match.Phase == RoundPhase.Playing) Play(Sfx.Fall, 0.7f);
                falling[i] = isFalling;
            }
        }
    }
}
