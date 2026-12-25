using System;
using UnityEngine;

namespace Trunkd
{
    public enum Sfx { Graze, Thud, Crash, Blocks, Boing, Fly, Beep, Go, Point, Victory, Cheer, Select, Confirm }

    /// <summary>Spielt alle einmaligen Geräusche und hängt sich dafür an Rempler, Stapeltürme, Klötze und den Rundenablauf.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class GameSounds : MonoBehaviour
    {
        [Tooltip("Reihenfolge wie im Enum Sfx.")]
        [SerializeField] AudioClip[] clips;
        [Range(0f, 1f)] [SerializeField] float volume = 0.8f;
        [SerializeField] RoundManager match;
        [SerializeField] HitDetector hits;
        [SerializeField] Bumper[] bumpers;
        [SerializeField] ArenaWall wall;

        AudioSource source;
        RoundPhase lastPhase;
        int lastCount;

        void Awake() => source = GetComponent<AudioSource>();

        void OnEnable()
        {
            hits.Impacted += OnImpact;
            foreach (Bumper bumper in bumpers) bumper.Popped += OnBumperPopped;
            wall.Hit += OnWallHit;
        }

        void OnDisable()
        {
            hits.Impacted -= OnImpact;
            foreach (Bumper bumper in bumpers) bumper.Popped -= OnBumperPopped;
            wall.Hit -= OnWallHit;
        }

        public void Play(Sfx sound, float loudness = 1f, float pitch = 1f)
        {
            source.pitch = pitch;
            source.PlayOneShot(clips[(int)sound], volume * loudness);
        }

        public void StopAll() => source.Stop();

        void OnImpact(Impact impact)
        {
            float force = Mathf.InverseLerp(0f, 18f, impact.Speed);
            if (impact.Grade == HitGrade.Graze) Play(Sfx.Graze, 0.55f, Vary(1f));
            else Play(Sfx.Thud, Mathf.Lerp(0.6f, 1f, force), Vary(Mathf.Lerp(1.15f, 0.9f, force)));
        }

        void OnBumperPopped() => Play(Sfx.Boing, 0.9f, Vary(1f));

        void OnWallHit(Vector3 _, float speed) => Play(Sfx.Blocks, Mathf.Lerp(0.5f, 1f, speed / 15f), Vary(1f));

        static float Vary(float pitch) => pitch * UnityEngine.Random.Range(0.92f, 1.09f);

        void Update()
        {
            int count = match.CountdownNumber;
            if (count != lastCount && count > 0) Play(Sfx.Beep, 0.9f, 1f + 0.12f * (3 - count));
            lastCount = count;

            if (match.Phase == lastPhase) return;
            lastPhase = match.Phase;
            if (lastPhase == RoundPhase.Playing) Play(Sfx.Go, 0.7f);
            else if (lastPhase == RoundPhase.RoundOver && match.RoundWinner >= 0)
            {
                Play(Sfx.Point);
                Play(Sfx.Cheer, 0.45f);
            }
            else if (lastPhase == RoundPhase.MatchOver)
            {
                Play(Sfx.Victory);
                Play(Sfx.Cheer, 0.7f);
            }
        }
    }
}
