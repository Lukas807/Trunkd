using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trunkd
{
    public enum Sfx { Graze, Thud, Crash, Blocks, Boing, Fly, Beep, Go, Point, Victory, Cheer, Select, Confirm, Key, Toast, Foam, Fall, Logo, Toot, Ding, Clack, Scratch }

    /// <summary>
    /// Spielt alle einmaligen Geräusche und hängt sich dafür an Rempler, Hindernisse, Bande, Schlüssel und den Rundenablauf.
    /// Das Erkennungszeichen DONK - HÖNK ("Trunk'd!") steckt im Logo, im Startsignal, im Punkt und im Sieg.
    /// Beim Volltreffer ist es auf die Zeitlupe verteilt: DONK beim Knall (Crash), HÖNK beim Abflug (Fly).
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        /// <summary>Gleichzeitig hörbare Geräusche. Jedes hat seine eigene Tonhöhe.</summary>
        const int Channels = 12;
        /// <summary>Halbtöne der Menüzeilen von oben nach unten, alle passen zueinander.</summary>
        static readonly int[] RowTones = { 7, 4, 2, 0, -3, -5, -8, -10, -12, -15, -17, -20 };

        [Tooltip("Heißen wie im Enum Sfx. Gibt es mehrere Aufnahmen, hängt eine Ziffer dran: Thud0, Thud1 ...")]
        [SerializeField] AudioClip[] clips;
        [Range(0f, 1f)] [SerializeField] float volume = 0.8f;
        [SerializeField] RoundManager match;
        [SerializeField] HitDetector hits;
        [SerializeField] Maps maps;
        [SerializeField] KeyField keys;
        [Tooltip("Nach Spielern sortiert, für ihre Stimmen.")]
        [SerializeField] CarSounds[] cars;

        readonly Dictionary<Sfx, List<AudioClip>> takes = new Dictionary<Sfx, List<AudioClip>>();
        readonly Dictionary<Sfx, int> lastTake = new Dictionary<Sfx, int>();
        readonly AudioSource[] channels = new AudioSource[Channels];
        int nextChannel;
        RoundPhase lastPhase;
        int lastCount;

        void Awake()
        {
            foreach (AudioClip clip in clips)
            {
                var sound = System.Enum.Parse<Sfx>(clip.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));
                if (!takes.TryGetValue(sound, out List<AudioClip> list)) takes[sound] = list = new List<AudioClip>();
                list.Add(clip);
            }
            for (int i = 0; i < channels.Length; i++)
            {
                channels[i] = gameObject.AddComponent<AudioSource>();
                channels[i].playOnAwake = false;
                channels[i].spatialBlend = 0f;
            }
        }

        /// <summary>Begrüßt mit dem Logo-Klang, sobald das Startbild von Unity weg ist.</summary>
        IEnumerator Start()
        {
            while (!SplashScreen.isFinished) yield return null;
            if (match.Phase == RoundPhase.Menu) Play(Sfx.Logo, 0.8f, 1f, 0.25f);
        }

        void OnEnable()
        {
            hits.Impacted += OnImpact;
            keys.Taken += OnKeyTaken;
            match.KnockedOut += OnKnockedOut;
            foreach (ArenaMap map in maps.All)
            {
                map.wall.Hit += OnWallHit;
                foreach (Bumper bumper in map.bumpers) bumper.Popped += OnBumperPopped;
                foreach (FoamPuff puff in map.foam) puff.Popped += OnFoamPopped;
                foreach (RollingBall ball in map.balls) ball.Clacked += OnBallClacked;
                if (map.machine != null) map.machine.Sounded += OnMachineSounded;
            }
        }

        void OnDisable()
        {
            hits.Impacted -= OnImpact;
            keys.Taken -= OnKeyTaken;
            match.KnockedOut -= OnKnockedOut;
            foreach (ArenaMap map in maps.All)
            {
                map.wall.Hit -= OnWallHit;
                foreach (Bumper bumper in map.bumpers) bumper.Popped -= OnBumperPopped;
                foreach (FoamPuff puff in map.foam) puff.Popped -= OnFoamPopped;
                foreach (RollingBall ball in map.balls) ball.Clacked -= OnBallClacked;
                if (map.machine != null) map.machine.Sounded -= OnMachineSounded;
            }
        }

        public void Play(Sfx sound, float loudness = 1f, float pitch = 1f, float delay = 0f)
        {
            AudioSource channel = FreeChannel();
            channel.clip = NextTake(sound);
            channel.pitch = pitch;
            channel.volume = volume * loudness;
            channel.PlayDelayed(delay);
        }

        public void StopAll()
        {
            foreach (AudioSource channel in channels) channel.Stop();
        }

        /// <summary>Tonhöhe, die so viele Halbtöne höher liegt.</summary>
        public static float Tone(int semitones) => Mathf.Pow(2f, semitones / 12f);

        /// <summary>Tonhöhe einer Menüzeile: Weiter unten klingt es tiefer.</summary>
        public static float RowTone(int row) => Tone(RowTones[Mathf.Min(row, RowTones.Length - 1)]);

        /// <summary>Wählt zufällig eine Aufnahme, aber nie zweimal hintereinander dieselbe.</summary>
        AudioClip NextTake(Sfx sound)
        {
            List<AudioClip> list = takes[sound];
            if (list.Count == 1) return list[0];
            int take = lastTake.TryGetValue(sound, out int last) ? (last + Random.Range(1, list.Count)) % list.Count : Random.Range(0, list.Count);
            lastTake[sound] = take;
            return list[take];
        }

        /// <summary>Ein stiller Kanal, sonst der, der am längsten nicht dran war.</summary>
        AudioSource FreeChannel()
        {
            for (int i = 0; i < Channels; i++)
            {
                AudioSource channel = channels[(nextChannel + i) % Channels];
                if (channel.isPlaying) continue;
                nextChannel = (nextChannel + i + 1) % Channels;
                return channel;
            }
            AudioSource oldest = channels[nextChannel];
            nextChannel = (nextChannel + 1) % Channels;
            return oldest;
        }

        void OnImpact(Impact impact)
        {
            float force = Mathf.InverseLerp(0f, 18f, impact.Speed);
            if (impact.Grade == HitGrade.Graze) Play(Sfx.Graze, 0.55f, Vary(1f));
            else Play(Sfx.Thud, Mathf.Lerp(0.6f, 1f, force), Vary(Mathf.Lerp(1.15f, 0.9f, force)));
        }

        void OnBumperPopped(Bumper bumper, Vector3 _) => Play(bumper.Sound, 0.9f, Vary(1f));
        void OnWallHit(CarController _, Vector3 __, float speed) => Play(Sfx.Blocks, Mathf.Lerp(0.5f, 1f, speed / 15f), Vary(1f));
        void OnFoamPopped(Vector3 _) => Play(Sfx.Foam, 0.6f, Vary(1f));
        void OnBallClacked(float speed) => Play(Sfx.Clack, Mathf.Lerp(0.25f, 0.9f, speed / 14f), Vary(1f));
        void OnMachineSounded(Sfx sound, float loudness) => Play(sound, loudness);
        void OnKeyTaken(WindupKey _, int __) => Play(Sfx.Key, 0.9f, Vary(1f));

        void OnKnockedOut(int player, bool fell)
        {
            Play(fell ? Sfx.Fall : Sfx.Crash, 0.9f);
            if (!fell) Play(Sfx.Fly, 0.8f, 1f, 0.22f);
            cars[player].Ouch(1f, fell ? 0f : 0.12f);
        }

        static float Vary(float pitch) => pitch * Random.Range(0.92f, 1.09f);

        void Update()
        {
            int count = match.CountdownNumber;
            // G, A, H, und das Startsignal landet auf dem C.
            if (count != lastCount && count > 0) Play(Sfx.Beep, 0.9f, Tone(2 * (3 - count)));
            lastCount = count;

            if (match.Phase == lastPhase) return;
            lastPhase = match.Phase;
            if (lastPhase == RoundPhase.Menu) Play(Sfx.Logo, 0.8f);
            else if (lastPhase == RoundPhase.Playing) Play(Sfx.Go, 0.8f);
            else if (lastPhase == RoundPhase.RoundOver && match.RoundWinner >= 0)
            {
                if (match.WonByFall) cars[match.RoundWinner].Laugh(0.5f);
                else Play(Sfx.Point);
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
