using System;
using UnityEngine;

namespace Trunkd
{
    public enum RoundPhase { Menu, Countdown, Playing, HitMoment, RoundOver, MatchOver }

    /// <summary>Local: beide an diesem PC. Host: rechnet online für beide. Guest: folgt dem Host.</summary>
    public enum MatchRole { Local, Host, Guest }

    /// <summary>Steuert den Ablauf: Menü, Countdown, Runde, Treffer-Moment, Ergebnis, nächste Runde, Matchende, Revanche.</summary>
    public sealed class RoundManager : MonoBehaviour
    {
        const int Nobody = -1;
        const float RematchLock = 1f;
        const float SkipLock = 0.25f;
        /// <summary>So lange darf beim Gast die Treffer-Szene noch zu Ende laufen, wenn der Gastgeber schon fertig ist.</summary>
        const float SequenceGrace = 0.4f;
        /// <summary>So tief unter der Tischkante gilt ein Auto als heruntergefallen.</summary>
        const float FallDepth = 2.5f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];
        [SerializeField] PlayerInputHub input;
        [SerializeField] HitDetector hits;
        [SerializeField] CarRespawner respawner;
        [SerializeField] ArenaShrinker arena;
        [SerializeField] HitSequence hitSequence;
        [SerializeField] HitStop hitStop;
        [SerializeField] Maps maps;
        [SerializeField] KeyField keys;
        [SerializeField] SkidMarks marks;

        float phaseTime;
        int pendingAttacker = Nobody;
        float pendingTime;
        int setup;
        int attackerOfHit = Nobody;
        float resultWaitsSince;

        /// <summary>Der Gast möchte die Treffer-Szene überspringen oder eine Revanche.</summary>
        public event Action ContinueRequested;

        public MatchRole Role { get; private set; }
        public bool IsOnline => Role != MatchRole.Local;
        public MatchRules Rules => rules;
        public bool IsPaused { get; private set; }
        public Maps Maps => maps;
        /// <summary>Gewähltes Spielfeld. <see cref="Maps.Count"/> bedeutet: jede Runde ein anderes.</summary>
        public int MapChoice { get; private set; }
        public bool ChangesMapEveryRound => MapChoice >= maps.Count;
        /// <summary>Der Verlierer der Runde wurde nicht gerammt, sondern ist heruntergefallen.</summary>
        public bool WonByFall => RoundWinner >= 0 && attackerOfHit == Nobody;
        /// <summary>Wer diese Runde gewinnt, gewinnt vielleicht schon das Match.</summary>
        public bool IsMatchPoint => Mathf.Max(Score.RoundsOf(0), Score.RoundsOf(1)) == rules.roundsToWin - 1;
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
        public float TimeUntilShrink => Mathf.Max(0f, rules.shrinkAfter - RoundTime);

        float timeScaleBeforePause;
        float IntroTime => RoundNumber == 1 && Score.RoundsOf(0) + Score.RoundsOf(1) == 0 && !replay ? rules.introTime : 0f;
        bool replay;

        void OnEnable() => hits.Hit += OnHit;

        void OnDisable()
        {
            hits.Hit -= OnHit;
            SetPaused(false);
        }

        void Start() => OpenMenu();

        public void OpenMenu()
        {
            hitSequence.Skip();
            ResetMatch();
            Enter(RoundPhase.Menu);
        }

        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            hitStop.End();
            IsPaused = paused;
            if (IsOnline)
            {
                // Der andere spielt weiter: Das Menü liegt nur darüber, das eigene Auto rollt aus.
                UpdateDriving();
                return;
            }
            if (paused) timeScaleBeforePause = Time.timeScale;
            Time.timeScale = paused ? 0f : timeScaleBeforePause;
        }

        /// <summary>Wählt das Spielfeld und zeigt es im Menü gleich als Vorschau.</summary>
        public void ChooseMap(int choice)
        {
            choice = Mathf.Clamp(choice, 0, maps.Count);
            if (choice == MapChoice) return;
            MapChoice = choice;
            if (Phase == RoundPhase.Menu && !IsOnline) ResetRound();
        }

        public void StartMatch()
        {
            ResetMatch();
            Enter(RoundPhase.Countdown);
        }

        public void StartOnlineMatch(MatchRole role)
        {
            Role = role;
            input.IsOnline = true;
            input.OnlinePlayer = role == MatchRole.Host ? 0 : 1;
            StartMatch();
        }

        public void EndOnlineMatch()
        {
            SetPaused(false);
            Role = MatchRole.Local;
            input.IsOnline = false;
            OpenMenu();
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
            setup++;
            hitStop.End();
            attackerOfHit = Nobody;
            RoundTime = 0f;
            RoundWinner = Nobody;
            pendingAttacker = Nobody;
            arena.SetProgress(0f);
            // Beim Gast bestimmt der Gastgeber das Spielfeld, siehe FollowNewRound.
            if (Role != MatchRole.Guest) maps.Show(ChangesMapEveryRound ? (RoundNumber - 1) % maps.Count : MapChoice);
            maps.Current.ResetGround();
            if (maps.Current.sand != null) marks.Clear();
            keys.Restore();
            respawner.enabled = Role != MatchRole.Guest;
            respawner.PlaceAtStart();
        }

        void Enter(RoundPhase phase)
        {
            Phase = phase;
            phaseTime = 0f;
            UpdateDriving();
            hits.enabled = phase == RoundPhase.Playing;
        }

        void UpdateDriving() => input.DrivingEnabled = Phase == RoundPhase.Playing && !(IsOnline && IsPaused);

        void Update()
        {
            if (IsPaused && !IsOnline) return;
            phaseTime += Phase == RoundPhase.HitMoment ? Time.unscaledDeltaTime : Time.deltaTime;
            if (Role == MatchRole.Guest)
            {
                if (Phase == RoundPhase.Playing) AdvanceRound();
                if (WantsToContinue) ContinueRequested?.Invoke();
                return;
            }

            if (WantsToContinue) Continue();
            switch (Phase)
            {
                case RoundPhase.Countdown when CountdownLeft <= 0f:
                    Enter(RoundPhase.Playing);
                    break;
                case RoundPhase.Playing:
                    UpdatePlaying();
                    break;
                case RoundPhase.HitMoment:
                    if (!hitSequence.IsPlaying) ShowResult();
                    break;
                case RoundPhase.RoundOver when phaseTime >= rules.resultTime:
                    replay = RoundWinner == Nobody;
                    if (!replay) RoundNumber++;
                    ResetRound();
                    Enter(RoundPhase.Countdown);
                    break;
            }
        }

        bool WantsToContinue => !IsPaused && (Phase switch
        {
            RoundPhase.HitMoment => phaseTime >= SkipLock && input.SkipPressed,
            RoundPhase.MatchOver => phaseTime >= RematchLock && input.SkipPressed,
            _ => false
        });

        /// <summary>Überspringt die Treffer-Szene oder startet nach dem Match die Revanche.</summary>
        public void Continue()
        {
            if (Phase == RoundPhase.HitMoment) hitSequence.Skip();
            else if (Phase == RoundPhase.MatchOver) StartMatch();
        }

        void AdvanceRound()
        {
            RoundTime += Time.deltaTime;
            arena.SetProgress((RoundTime - rules.shrinkAfter) / rules.shrinkDuration);
        }

        void UpdatePlaying()
        {
            AdvanceRound();
            if (pendingAttacker == Nobody)
            {
                if (maps.Current.openEdge) NoticeFalls();
                return;
            }
            pendingTime += Time.deltaTime;
            if (pendingTime > rules.tieWindow) DecideRound(pendingAttacker);
        }

        /// <summary>Runter vom Tisch, raus aus der Runde. Fallen beide zusammen, wird wiederholt.</summary>
        void NoticeFalls()
        {
            bool oneFell = cars[0].transform.position.y < -FallDepth, twoFell = cars[1].transform.position.y < -FallDepth;
            if (oneFell && twoFell) Enter(RoundPhase.RoundOver);
            else if (oneFell || twoFell)
            {
                RoundWinner = oneFell ? 1 : 0;
                ShowResult();
            }
        }

        /// <summary>Der Gast sieht Rempler sofort, aber nur der Gastgeber entscheidet.</summary>
        void OnHit(int attacker)
        {
            if (Role != MatchRole.Guest) ReportHit(attacker);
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
            attackerOfHit = attacker;
            respawner.enabled = false;
            Enter(RoundPhase.HitMoment);
            hitSequence.Play(cars[attacker], cars[1 - attacker]);
        }

        void ShowResult()
        {
            Score.AddRound(RoundWinner);
            Enter(Score.IsDecided ? RoundPhase.MatchOver : RoundPhase.RoundOver);
        }

        // ---------- Online ----------

        /// <summary>Alles, was der Gast über den Ablauf wissen muss.</summary>
        public MatchState State => new MatchState
        {
            Setup = setup,
            Phase = Phase,
            PhaseTime = phaseTime,
            RoundTime = RoundTime,
            RoundNumber = (byte)RoundNumber,
            RoundWinner = (sbyte)RoundWinner,
            Attacker = (sbyte)attackerOfHit,
            ScoreOne = (byte)Score.RoundsOf(0),
            ScoreTwo = (byte)Score.RoundsOf(1),
            Replay = replay,
            Map = (byte)maps.Index,
            Keys = keys.Mask
        };

        /// <summary>Bringt den Gast auf den Stand des Gastgebers. Darf beliebig oft mit demselben Stand kommen.</summary>
        public void Follow(MatchState host)
        {
            if (Role != MatchRole.Guest) return;
            if (host.Setup != setup) FollowNewRound(host);

            switch (host.Phase)
            {
                case RoundPhase.HitMoment when Phase != RoundPhase.HitMoment:
                    DecideRound(host.Attacker);
                    break;
                case RoundPhase.RoundOver or RoundPhase.MatchOver when Phase != host.Phase:
                    if (hitSequence.IsPlaying && !WaitedForSequence()) return;
                    hitSequence.Skip();
                    RoundWinner = host.RoundWinner;
                    attackerOfHit = host.Attacker;
                    Score.Set(host.ScoreOne, host.ScoreTwo);
                    Enter(host.Phase);
                    break;
                case RoundPhase.Countdown or RoundPhase.Playing:
                    if (Phase != host.Phase) Enter(host.Phase);
                    // Nur vorwärts, damit Uhr und Countdown nicht zurückspringen.
                    phaseTime = Mathf.Max(phaseTime, host.PhaseTime);
                    RoundTime = Mathf.Max(RoundTime, host.RoundTime);
                    keys.Follow(host.Keys);
                    break;
            }
        }

        void FollowNewRound(MatchState host)
        {
            hitSequence.Skip();
            arena.SetProgress(0f);
            maps.Show(host.Map);
            Score.Set(host.ScoreOne, host.ScoreTwo);
            RoundNumber = host.RoundNumber;
            replay = host.Replay;
            ResetRound();
            setup = host.Setup;
            resultWaitsSince = 0f;
            Enter(RoundPhase.Countdown);
        }

        bool WaitedForSequence()
        {
            if (resultWaitsSince <= 0f) resultWaitsSince = Time.unscaledTime;
            return Time.unscaledTime - resultWaitsSince > SequenceGrace;
        }
    }
}
