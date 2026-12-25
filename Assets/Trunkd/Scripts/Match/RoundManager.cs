using UnityEngine;

namespace Trunkd
{
    public enum RoundPhase { Countdown, Playing, RoundOver, MatchOver }

    /// <summary>Steuert den Ablauf: Countdown, Runde, Ergebnis, nächste Runde, Matchende, Revanche.</summary>
    public sealed class RoundManager : MonoBehaviour
    {
        const int Nobody = -1;
        const float RematchLock = 1f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];
        [SerializeField] PlayerInputHub input;
        [SerializeField] TrunkHitDetector hits;
        [SerializeField] CarRespawner respawner;
        [SerializeField] ArenaShrinker arena;

        float phaseTime;
        int pendingAttacker = Nobody;
        float pendingTime;

        public MatchRules Rules => rules;
        public RoundPhase Phase { get; private set; }
        public MatchScore Score { get; private set; }
        /// <summary>Laufende Runde, beginnend bei 1. Wiederholte Runden zählen nicht doppelt.</summary>
        public int RoundNumber { get; private set; }
        /// <summary>Gewinner der letzten Runde oder -1 bei Gleichstand.</summary>
        public int RoundWinner { get; private set; } = Nobody;
        public float RoundTime { get; private set; }
        public bool IsIntro => Phase == RoundPhase.Countdown && RoundNumber == 1 && phaseTime < IntroTime;
        public float CountdownLeft => IntroTime + rules.countdownTime - phaseTime;
        public float TimeUntilShrink => Mathf.Max(0f, rules.shrinkAfter - RoundTime);

        float IntroTime => RoundNumber == 1 && Score.RoundsOf(0) + Score.RoundsOf(1) == 0 && !replay ? rules.introTime : 0f;
        bool replay;

        void OnEnable() => hits.TrunkHit += ReportHit;
        void OnDisable() => hits.TrunkHit -= ReportHit;

        void Start() => StartMatch();

        public void StartMatch()
        {
            Score = new MatchScore(rules.roundsToWin);
            RoundNumber = 1;
            replay = false;
            StartRound();
        }

        void StartRound()
        {
            RoundTime = 0f;
            RoundWinner = Nobody;
            pendingAttacker = Nobody;
            arena.SetProgress(0f);
            respawner.enabled = true;
            respawner.PlaceAtStart();
            Enter(RoundPhase.Countdown);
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
            phaseTime += Time.deltaTime;
            switch (Phase)
            {
                case RoundPhase.Countdown when CountdownLeft <= 0f:
                    Enter(RoundPhase.Playing);
                    break;
                case RoundPhase.Playing:
                    UpdatePlaying();
                    break;
                case RoundPhase.RoundOver when phaseTime >= rules.resultTime:
                    replay = RoundWinner == Nobody;
                    if (!replay) RoundNumber++;
                    StartRound();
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
            Score.AddRound(RoundWinner);
            respawner.enabled = false;
            FlingAway(attacker);
            Enter(Score.IsDecided ? RoundPhase.MatchOver : RoundPhase.RoundOver);
        }

        // Platzhalter bis Phase 3: Das getroffene Auto fliegt einfach weg.
        void FlingAway(int attacker) =>
            cars[1 - attacker].Knock(cars[attacker].transform.forward * 14f + Vector3.up * 11f);
    }
}
