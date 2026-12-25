using UnityEngine;

namespace Trunkd
{
    public enum RoundPhase { Menu, Countdown, Playing, HitMoment, RoundOver, MatchOver }

    /// <summary>Steuert den Ablauf: Menü, Countdown, Runde, Treffer-Moment, Ergebnis, nächste Runde, Matchende, Revanche.</summary>
    public sealed class RoundManager : MonoBehaviour
    {
        const int Nobody = -1;
        const float RematchLock = 1f;
        const float SkipLock = 0.25f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];
        [SerializeField] PlayerInputHub input;
        [SerializeField] HitDetector hits;
        [SerializeField] CarRespawner respawner;
        [SerializeField] ArenaShrinker arena;
        [SerializeField] HitSequence hitSequence;

        float phaseTime;
        int pendingAttacker = Nobody;
        float pendingTime;

        public MatchRules Rules => rules;
        public bool IsPaused { get; private set; }
        /// <summary>Im Treffer-Moment nicht, weil dort Start die Szene überspringt.</summary>
        public bool CanPause => !IsPaused && Phase != RoundPhase.Menu && Phase != RoundPhase.HitMoment;
        public RoundPhase Phase { get; private set; }
        public MatchScore Score { get; private set; }
        /// <summary>Laufende Runde, beginnend bei 1. Wiederholte Runden zählen nicht doppelt.</summary>
        public int RoundNumber { get; private set; }
        /// <summary>Gewinner der letzten Runde oder -1 bei Gleichstand.</summary>
        public int RoundWinner { get; private set; } = Nobody;
        public float RoundTime { get; private set; }
        public bool IsIntro => Phase == RoundPhase.Countdown && RoundNumber == 1 && phaseTime < IntroTime;
        public float CountdownLeft => IntroTime + rules.countdownTime - phaseTime;
        /// <summary>3, 2, 1 im Countdown, sonst 0.</summary>
        public int CountdownNumber => Phase != RoundPhase.Countdown || IsIntro
            ? 0
            : Mathf.Clamp(Mathf.CeilToInt(CountdownLeft / rules.countdownTime * 3f), 1, 3);
        /// <summary>Der Kofferraum ist gerade explodiert.</summary>
        public bool IsExploding => Phase == RoundPhase.HitMoment && hitSequence.HasExploded;
        public float TimeUntilShrink => Mathf.Max(0f, rules.shrinkAfter - RoundTime);

        float timeScaleBeforePause;
        float IntroTime => RoundNumber == 1 && Score.RoundsOf(0) + Score.RoundsOf(1) == 0 && !replay ? rules.introTime : 0f;
        bool replay;

        void OnEnable() => hits.Hit += ReportHit;

        void OnDisable()
        {
            hits.Hit -= ReportHit;
            SetPaused(false);
        }

        void Start() => OpenMenu();

        public void OpenMenu()
        {
            ResetMatch();
            Enter(RoundPhase.Menu);
        }

        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            if (paused) timeScaleBeforePause = Time.timeScale;
            Time.timeScale = paused ? 0f : timeScaleBeforePause;
        }

        public void StartMatch()
        {
            ResetMatch();
            Enter(RoundPhase.Countdown);
        }

        void ResetMatch()
        {
            Score = new MatchScore(rules.roundsToWin);
            RoundNumber = 1;
            replay = false;
            ResetRound();
        }

        void ResetRound()
        {
            RoundTime = 0f;
            RoundWinner = Nobody;
            pendingAttacker = Nobody;
            arena.SetProgress(0f);
            respawner.enabled = true;
            respawner.PlaceAtStart();
        }

        void Enter(RoundPhase phase)
        {
            Phase = phase;
            phaseTime = 0f;
            input.DrivingEnabled = phase == RoundPhase.Playing;
            hits.enabled = phase == RoundPhase.Playing;
        }

        void Update()
        {
            if (IsPaused) return;
            phaseTime += Phase == RoundPhase.HitMoment ? Time.unscaledDeltaTime : Time.deltaTime;
            switch (Phase)
            {
                case RoundPhase.Countdown when CountdownLeft <= 0f:
                    Enter(RoundPhase.Playing);
                    break;
                case RoundPhase.Playing:
                    UpdatePlaying();
                    break;
                case RoundPhase.HitMoment:
                    if (phaseTime >= SkipLock && input.SkipPressed) hitSequence.Skip();
                    if (!hitSequence.IsPlaying) ShowResult();
                    break;
                case RoundPhase.RoundOver when phaseTime >= rules.resultTime:
                    replay = RoundWinner == Nobody;
                    if (!replay) RoundNumber++;
                    ResetRound();
                    Enter(RoundPhase.Countdown);
                    break;
                case RoundPhase.MatchOver when phaseTime >= RematchLock && input.ConfirmPressed:
                    StartMatch();
                    break;
            }
        }

        void UpdatePlaying()
        {
            RoundTime += Time.deltaTime;
            arena.SetProgress((RoundTime - rules.shrinkAfter) / rules.shrinkDuration);

            if (pendingAttacker == Nobody) return;
            pendingTime += Time.deltaTime;
            if (pendingTime > rules.tieWindow) DecideRound(pendingAttacker);
        }

        /// <summary>Nimmt einen gültigen Treffer an und wartet kurz ab, ob der andere gleichzeitig trifft.</summary>
        public void ReportHit(int attacker)
        {
            if (Phase != RoundPhase.Playing) return;
            if (pendingAttacker == Nobody)
            {
                pendingAttacker = attacker;
                pendingTime = 0f;
            }
            else if (pendingAttacker != attacker)
            {
                Enter(RoundPhase.RoundOver);
            }
        }

        void DecideRound(int attacker)
        {
            RoundWinner = rules.WinnerOfHit(attacker);
            respawner.enabled = false;
            Enter(RoundPhase.HitMoment);
            hitSequence.Play(cars[attacker], cars[1 - attacker]);
        }

        void ShowResult()
        {
            Score.AddRound(RoundWinner);
            Enter(Score.IsDecided ? RoundPhase.MatchOver : RoundPhase.RoundOver);
        }
    }
}
