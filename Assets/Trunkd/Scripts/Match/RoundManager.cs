using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trunkd
{
    public enum RoundPhase { Menu, Countdown, Playing, HitMoment, RoundOver, MatchOver }

    /// <summary>Local: alle an diesem PC. Host: rechnet online für alle. Guest: folgt dem Host.</summary>
    public enum MatchRole { Local, Host, Guest }

    /// <summary>
    /// Steuert den Ablauf: Menü, Countdown, Runde, Treffer-Moment, Ergebnis, nächste Runde, Matchende, Revanche.
    /// Wer gerammt wird oder herunterfällt, scheidet aus. Den Punkt bekommt, wer als Letzter übrig ist.
    /// </summary>
    public sealed class RoundManager : MonoBehaviour
    {
        const int Nobody = -1;
        const float RematchLock = 1f;
        const float SkipLock = 0.25f;
        /// <summary>So lange darf beim Gast die Treffer-Szene noch zu Ende laufen, wenn der Gastgeber schon fertig ist.</summary>
        const float SequenceGrace = 0.4f;
        /// <summary>Geht die Uhr der Karte beim Gast um mehr Sekunden falsch, springt sie statt zu gleiten.</summary>
        const float ClockJump = 0.3f;
        /// <summary>So tief unter dem Feld verschwindet ein ausgeschiedenes Auto ganz.</summary>
        const float VanishDepth = 40f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars;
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
        /// <summary>Volltreffer, die noch kurz auf einen Gegentreffer warten.</summary>
        readonly List<(int attacker, int victim)> pendingHits = new List<(int, int)>();
        PlayerSet pendingLosers;
        float pendingTime;
        int setup;
        int attackerOfHit = Nobody;
        int victimOfHit = Nobody;
        /// <summary>Wer ab der nächsten Runde mitspielt.</summary>
        PlayerSet invited = PlayerSet.FirstOnes(2);
        float resultWaitsSince;
        /// <summary>Losnummer der Runde. Aus ihr ergeben sich Startplätze und Ablauf der Karte.</summary>
        int luck;
        /// <summary>Reihenfolge bei "jede Runde anders", für jedes Match neu gemischt.</summary>
        int[] mapOrder;
        float mapClock;
        float mapClockError;

        /// <summary>Der Gast möchte die Treffer-Szene überspringen oder eine Revanche.</summary>
        public event Action ContinueRequested;

        /// <summary>Dieser Spieler ist ausgeschieden, ohne dass die große Treffer-Szene läuft. true = heruntergefallen.</summary>
        public event Action<int, bool> KnockedOut;

        public MatchRole Role { get; private set; }
        public bool IsOnline => Role != MatchRole.Local;
        /// <summary>Eigener Platz im Online-Spiel, sonst -1.</summary>
        public int OnlineSeat => IsOnline ? input.OnlinePlayer : Nobody;
        /// <summary>Wer in dieser Runde mitspielt.</summary>
        public PlayerSet Players { get; private set; } = PlayerSet.FirstOnes(2);
        /// <summary>Wer in dieser Runde noch nicht ausgeschieden ist.</summary>
        public PlayerSet Alive { get; private set; } = PlayerSet.FirstOnes(2);
        /// <summary>So viele spielen an diesem PC.</summary>
        public int LocalPlayers { get; private set; } = 2;
        public MatchRules Rules => rules;
        public bool IsPaused { get; private set; }
        public Maps Maps => maps;
        /// <summary>Gewähltes Spielfeld. <see cref="Maps.Count"/> bedeutet: jede Runde ein anderes.</summary>
        public int MapChoice { get; private set; }
        public bool ChangesMapEveryRound => MapChoice >= maps.Count;
        /// <summary>Der letzte Gegner wurde nicht gerammt, sondern ist heruntergefallen.</summary>
        public bool WonByFall => RoundWinner >= 0 && attackerOfHit == Nobody && victimOfHit != Nobody;
        /// <summary>Wer zuletzt getroffen wurde oder heruntergefallen ist, sonst -1.</summary>
        public int LastVictim => victimOfHit;
        /// <summary>Wer diese Runde gewinnt, gewinnt vielleicht schon das Match.</summary>
        public bool IsMatchPoint => Score.IsMatchPoint;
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
        float IntroTime => RoundNumber == 1 && !replay ? rules.introTime : 0f;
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

        /// <summary>Legt fest, wie viele an diesem PC spielen.</summary>
        public void SetLocalPlayers(int count)
        {
            LocalPlayers = Mathf.Clamp(count, 2, PlayerSet.Max);
            invited = PlayerSet.FirstOnes(LocalPlayers);
            input.SetPlayers(LocalPlayers);
            if (Phase == RoundPhase.Menu) ResetRound();
        }

        /// <param name="seat">Eigener Platz, der Gastgeber sitzt auf 0.</param>
        public void StartOnlineMatch(MatchRole role, int seat, PlayerSet players)
        {
            Role = role;
            invited = players;
            input.IsOnline = true;
            input.OnlinePlayer = seat;
            input.SetPlayers(PlayerSet.Max);
            StartMatch();
        }

        /// <summary>Beim Gastgeber: Wer weg ist, verschwindet sofort. Wer neu ist, fährt ab der nächsten Runde mit.</summary>
        public void SetOnlinePlayers(PlayerSet present)
        {
            invited = present;
            RemoveMissing(present);
            if (Phase != RoundPhase.Playing || Alive.Count > 1) return;
            attackerOfHit = victimOfHit = Nobody;
            RoundWinner = Alive.First;
            ShowResult();
        }

        public void EndOnlineMatch()
        {
            SetPaused(false);
            Role = MatchRole.Local;
            input.IsOnline = false;
            input.SetPlayers(LocalPlayers);
            invited = PlayerSet.FirstOnes(LocalPlayers);
            OpenMenu();
        }

        void ResetMatch()
        {
            Score = new MatchScore(rules.roundsToWin);
            RoundNumber = 1;
            replay = false;
            ShuffleMaps();
            ResetRound();
        }

        void ShuffleMaps()
        {
            mapOrder = new int[maps.Count];
            for (int i = 0; i < mapOrder.Length; i++)
            {
                int other = UnityEngine.Random.Range(0, i + 1);
                mapOrder[i] = mapOrder[other];
                mapOrder[other] = i;
            }
        }

        void ResetRound()
        {
            setup++;
            hitStop.End();
            attackerOfHit = victimOfHit = Nobody;
            RoundTime = 0f;
            RoundWinner = Nobody;
            ForgetHits();
            for (int player = 0; player < cars.Length; player++)
                if (invited.Contains(player) && !Players.Contains(player)) Score.Clear(player);
            Players = Alive = invited;
            arena.SetProgress(0f);
            // Beim Gast bestimmt der Gastgeber das Spielfeld, siehe FollowNewRound.
            if (Role != MatchRole.Guest) maps.Show(ChangesMapEveryRound ? mapOrder[(RoundNumber - 1) % maps.Count] : MapChoice);
            mapClock = mapClockError = 0f;
            if (Role != MatchRole.Guest) luck = UnityEngine.Random.Range(0, ushort.MaxValue + 1);
            maps.Current.ResetGround(luck);
            if (maps.Current.sand != null) marks.Clear();
            keys.Restore();
            respawner.enabled = Role != MatchRole.Guest;
            respawner.PlaceAtStart(Players, luck);
        }

        void ForgetHits()
        {
            pendingHits.Clear();
            pendingLosers = default;
        }

        void Enter(RoundPhase phase)
        {
            Phase = phase;
            phaseTime = 0f;
            UpdateDriving();
            hits.enabled = phase == RoundPhase.Playing;
        }

        void UpdateDriving() => input.DrivingEnabled = Phase == RoundPhase.Playing && !(IsOnline && IsPaused);

        /// <summary>
        /// Zug, Plattenteller und alle anderen beweglichen Kartenteile hängen nur an dieser Uhr. Sie läuft im Takt der Physik,
        /// darum stehen sie online bei allen an derselben Stelle.
        /// </summary>
        void FixedUpdate()
        {
            bool running = Phase == RoundPhase.Playing;
            if (running)
            {
                float catchUp = Mathf.Abs(mapClockError) > ClockJump ? mapClockError : mapClockError * 0.1f;
                // Nie rückwärts, sonst käme manches Geräusch doppelt.
                catchUp = Mathf.Max(catchUp, -Time.fixedDeltaTime);
                mapClock += Time.fixedDeltaTime + catchUp;
                mapClockError -= catchUp;
            }
            maps.Current.Run(mapClock, running, Role != MatchRole.Guest);
        }

        /// <summary>Beim Gast: So spät ist es auf der Karte des Gastgebers.</summary>
        public void MatchMapClock(float hostClock) => mapClockError = hostClock - mapClock;

        void Update()
        {
            if (IsPaused && !IsOnline) return;
            foreach (CarController car in cars)
                if (car.IsOut && car.transform.position.y < -VanishDepth) car.gameObject.SetActive(false);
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
            if (pendingHits.Count == 0)
            {
                if (maps.Current.CanFallOut) NoticeFalls();
                return;
            }
            pendingTime += Time.deltaTime;
            if (pendingTime > rules.tieWindow) DecideHits();
        }

        /// <summary>Runter vom Feld, raus aus der Runde. Bleibt niemand übrig, wird wiederholt.</summary>
        void NoticeFalls()
        {
            int before = Alive.Count;
            for (int player = 0; player < cars.Length; player++)
            {
                if (!Alive.Contains(player) || cars[player].transform.position.y > -maps.Current.fallDepth) continue;
                victimOfHit = player;
                KnockOut(player, true);
            }
            if (Alive.Count == before || Alive.Count > 1) return;
            RoundWinner = Alive.First;
            if (RoundWinner == Nobody) Enter(RoundPhase.RoundOver);
            else
            {
                attackerOfHit = Nobody;
                ShowResult();
            }
        }

        /// <summary>Der Gast sieht Rempler sofort, aber nur der Gastgeber entscheidet.</summary>
        void OnHit(int attacker, int victim)
        {
            if (Role != MatchRole.Guest) ReportHit(attacker, victim);
        }

        /// <summary>Nimmt einen gültigen Treffer an und wartet kurz ab, ob jemand gleichzeitig trifft.</summary>
        public void ReportHit(int attacker, int victim)
        {
            if (Phase != RoundPhase.Playing || !Alive.Contains(attacker) || !Alive.Contains(victim)) return;
            int loser = rules.LoserOfHit(attacker, victim);
            if (pendingLosers.Contains(loser)) return;
            if (pendingHits.Count == 0) pendingTime = 0f;
            pendingHits.Add((attacker, victim));
            pendingLosers = pendingLosers.With(loser);
            if (Alive.Without(pendingLosers).IsEmpty) Enter(RoundPhase.RoundOver);
        }

        /// <summary>Wer getroffen wurde, ist raus. Für den Treffer, nach dem nur noch einer übrig ist, gibt es die große Szene.</summary>
        void DecideHits()
        {
            PlayerSet left = Alive.Without(pendingLosers);
            int finale = left.Count > 1 ? -1 : pendingHits.FindIndex(hit => hit.attacker == left.First || hit.victim == left.First);
            for (int i = 0; i < pendingHits.Count; i++)
            {
                (int attacker, int victim) = pendingHits[i];
                if (i == finale) continue;
                int loser = rules.LoserOfHit(attacker, victim);
                KnockOut(loser, false, loser == victim ? attacker : victim);
            }
            (int attacker, int victim) last = finale >= 0 ? pendingHits[finale] : (Nobody, Nobody);
            ForgetHits();
            if (left.Count > 1) return;
            if (finale >= 0) PlayFinale(last.attacker, last.victim, left.First);
            else
            {
                // Die letzten beiden haben sich gegenseitig erwischt, ein Dritter bleibt übrig.
                attackerOfHit = victimOfHit = Nobody;
                RoundWinner = left.First;
                ShowResult();
            }
        }

        void PlayFinale(int attacker, int victim, int winner)
        {
            RoundWinner = winner;
            Alive = default(PlayerSet).With(winner);
            attackerOfHit = attacker;
            victimOfHit = victim;
            respawner.enabled = false;
            Enter(RoundPhase.HitMoment);
            hitSequence.Play(cars[attacker], cars[victim]);
        }

        /// <param name="by">Wer ihn getroffen hat. Weiß man es nicht, gilt der Nächste.</param>
        void KnockOut(int player, bool fell, int by = Nobody)
        {
            Alive = Alive.Without(player);
            CarController car = cars[player];
            if (!fell)
            {
                if (by == Nobody) by = NearestTo(player);
                Vector3 push = by == Nobody ? car.transform.right : car.transform.position - cars[by].transform.position;
                push.y = 0f;
                hitSequence.Launch(car, push.sqrMagnitude > 0.01f ? push.normalized : car.transform.right);
            }
            car.DropOut();
            KnockedOut?.Invoke(player, fell);
        }

        int NearestTo(int player)
        {
            int nearest = Nobody;
            float least = float.PositiveInfinity;
            for (int other = 0; other < cars.Length; other++)
            {
                float distance = (cars[other].transform.position - cars[player].transform.position).sqrMagnitude;
                if (other == player || !cars[other].IsDriving || distance >= least) continue;
                least = distance;
                nearest = other;
            }
            return nearest;
        }

        /// <summary>Nimmt alle vom Feld, die nicht mehr da sind.</summary>
        void RemoveMissing(PlayerSet present)
        {
            for (int player = 0; player < cars.Length; player++)
            {
                if (!Players.Contains(player) || present.Contains(player)) continue;
                Players = Players.Without(player);
                Alive = Alive.Without(player);
                cars[player].gameObject.SetActive(false);
                if (pendingHits.RemoveAll(hit => hit.attacker == player || hit.victim == player) == 0) continue;
                pendingLosers = default;
                foreach ((int attacker, int victim) in pendingHits) pendingLosers = pendingLosers.With(rules.LoserOfHit(attacker, victim));
            }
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
            Victim = (sbyte)victimOfHit,
            Players = Players,
            Alive = Alive,
            Scores = Score.Packed,
            Replay = replay,
            Map = (byte)maps.Index,
            Luck = (ushort)luck,
            MapClock = mapClock,
            Keys = keys.Mask
        };

        /// <summary>Bringt den Gast auf den Stand des Gastgebers. Darf beliebig oft mit demselben Stand kommen.</summary>
        public void Follow(MatchState host)
        {
            if (Role != MatchRole.Guest) return;
            if (host.Setup != setup) FollowNewRound(host);
            RemoveMissing(host.Players);
            FollowKnockouts(host);

            switch (host.Phase)
            {
                case RoundPhase.HitMoment when Phase != RoundPhase.HitMoment:
                    PlayFinale(host.Attacker, host.Victim, host.RoundWinner);
                    break;
                case RoundPhase.RoundOver or RoundPhase.MatchOver when Phase != host.Phase:
                    if (hitSequence.IsPlaying && !WaitedForSequence()) return;
                    hitSequence.Skip();
                    RoundWinner = host.RoundWinner;
                    attackerOfHit = host.Attacker;
                    victimOfHit = host.Victim;
                    Score.Packed = host.Scores;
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
            invited = host.Players;
            RoundNumber = host.RoundNumber;
            replay = host.Replay;
            luck = host.Luck;
            ResetRound();
            Score.Packed = host.Scores;
            setup = host.Setup;
            resultWaitsSince = 0f;
            Enter(RoundPhase.Countdown);
        }

        /// <summary>Wer beim Gastgeber ausgeschieden ist, fliegt auch hier. Die beiden aus der Treffer-Szene übernimmt diese selbst.</summary>
        void FollowKnockouts(MatchState host)
        {
            for (int player = 0; player < cars.Length; player++)
            {
                if (!Alive.Contains(player) || host.Alive.Contains(player)) continue;
                if (host.Phase == RoundPhase.HitMoment && (player == host.Attacker || player == host.Victim)) continue;
                KnockOut(player, maps.Current.CanFallOut && cars[player].transform.position.y < -0.4f * maps.Current.fallDepth);
            }
        }

        bool WaitedForSequence()
        {
            if (resultWaitsSince <= 0f) resultWaitsSince = Time.unscaledTime;
            return Time.unscaledTime - resultWaitsSince > SequenceGrace;
        }
    }
}
