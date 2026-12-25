using System;
using UnityEngine;

namespace Trunkd
{
    public enum Sfx { Bump, Boing, Crash, Pop, Suck, Slam, Thump, Explosion, Land, Beep, Go, Point, Victory, Cheer }

    /// <summary>Spielt alle Geräusche ab und hängt sich dafür an Rempler, Prellböcke, Bande und den Rundenablauf.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class GameSounds : MonoBehaviour
    {
        [Tooltip("Reihenfolge wie im Enum Sfx.")]
        [SerializeField] AudioClip[] clips;
        [Range(0f, 1f)] [SerializeField] float volume = 0.8f;
        [SerializeField] RoundManager match;
        [SerializeField] CarController[] cars;
        [SerializeField] Bumper[] bumpers;
        [SerializeField] ArenaWall wall;

        AudioSource source;
        RoundPhase lastPhase;
        int lastCount;
        bool wasExploding;

        void Awake() => source = GetComponent<AudioSource>();

        void OnEnable()
        {
            foreach (CarController car in cars) car.Bumped += OnBumped;
            foreach (Bumper bumper in bumpers) bumper.Popped += OnBumperPopped;
            wall.Hit += OnWallHit;
        }

        void OnDisable()
        {
            foreach (CarController car in cars) car.Bumped -= OnBumped;
            foreach (Bumper bumper in bumpers) bumper.Popped -= OnBumperPopped;
            wall.Hit -= OnWallHit;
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

        void OnWallHit(float speed) =>
            Play(Sfx.Bump, 0.7f * Mathf.InverseLerp(0f, 15f, speed), UnityEngine.Random.Range(0.65f, 0.8f));

        void Update()
        {
            PlayCountdown();
            if (match.IsExploding && !wasExploding) Play(Sfx.Cheer, 0.8f);
            wasExploding = match.IsExploding;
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
    }
}
