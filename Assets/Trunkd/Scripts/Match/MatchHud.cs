using UnityEngine;
using UnityEngine.UIElements;

namespace Trunkd
{
    /// <summary>Zeigt Punktestand, Zeit, Countdown und Ergebnis. Liest nur den Zustand des RoundManager.</summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class MatchHud : MonoBehaviour
    {
        const float GoMessageTime = 0.7f;
        static readonly string[] PlayerClasses = { "player-one", "player-two" };

        const long CalloutMilliseconds = 650;

        [SerializeField] RoundManager match;
        [SerializeField] HitDetector hits;
        [SerializeField] Camera view;
        [SerializeField] KeyField keys;
        [SerializeField] CarController[] cars;

        PanelRenderer panel;
        VisualElement[] pips;
        VisualElement intro;
        VisualElement[] cards;
        Label[] chipNames;
        Label[] chipNotes;
        VisualElement[] tanks;
        VisualElement sign;
        Label signTitle;
        Label signTagline;
        Label goal;
        Label timer;
        Label banner;
        Label subline;
        Label callout;
        IVisualElementScheduledItem calloutEnd;
        VisualElement flash;
        VisualElement skipHint;
        VisualElement topRow;
        string shownBanner;

        public VisualElement Root { get; private set; }

        void OnEnable()
        {
            panel = GetComponent<PanelRenderer>();
            panel.RegisterUIReloadCallback(OnReload);
            hits.Impacted += OnImpact;
            keys.Taken += OnKeyTaken;
        }

        void OnDisable()
        {
            panel.UnregisterUIReloadCallback(OnReload);
            hits.Impacted -= OnImpact;
            keys.Taken -= OnKeyTaken;
        }

        void OnReload(PanelRenderer _, VisualElement root, int version)
        {
            Root = root.Q("hud");
            pips = new[] { root.Q("pips-one"), root.Q("pips-two") };
            intro = root.Q("intro");
            cards = new[] { root.Q("card-one"), root.Q("card-two") };
            chipNames = new[] { root.Q<Label>("name-one"), root.Q<Label>("name-two") };
            chipNotes = new[] { root.Q<Label>("note-one"), root.Q<Label>("note-two") };
            tanks = new[] { root.Q("nitro-one"), root.Q("nitro-two") };
            sign = root.Q("sign");
            signTitle = root.Q<Label>("sign-title");
            signTagline = root.Q<Label>("sign-tagline");
            goal = root.Q<Label>("goal");
            timer = root.Q<Label>("timer");
            banner = root.Q<Label>("banner");
            subline = root.Q<Label>("subline");
            callout = root.Q<Label>("callout");
            calloutEnd = null;
            flash = root.Q("flash");
            skipHint = root.Q("skip-hint");
            topRow = root.Q(className: "top");
            shownBanner = null;
        }

        void Update()
        {
            if (Root == null || match.Score == null) return;
            Root.EnableInClassList("hidden", match.Phase == RoundPhase.Menu);
            for (int player = 0; player < pips.Length; player++)
            {
                ShowPips(player);
                ShowNitro(player);
            }
            ShowNames();
            ShowSign();
            ShowTimer();
            ShowIntro();
            ShowMessage();
            banner.EnableInClassList("banner--hit", match.Phase == RoundPhase.HitMoment);
            if (match.Phase != RoundPhase.Playing) callout.AddToClassList("callout--gone");
            // Die Nahaufnahme gehört ganz den beiden Fahrern.
            topRow.EnableInClassList("hidden", match.Phase == RoundPhase.HitMoment);
            skipHint.EnableInClassList("hidden", match.Phase != RoundPhase.HitMoment);
        }

        void ShowPips(int player)
        {
            VisualElement row = pips[player];
            while (row.childCount < match.Rules.roundsToWin)
            {
                var pip = new VisualElement();
                pip.AddToClassList("pip");
                row.Add(pip);
            }
            for (int i = 0; i < row.childCount; i++)
                row[i].EnableInClassList("pip--won", i < match.Score.RoundsOf(player));
        }

        void ShowNitro(int player)
        {
            VisualElement tank = tanks[player];
            float amount = cars[player].Nitro;
            tank.Q(className: "nitro__fill").style.width = Length.Percent(amount * 100f);
            tank.EnableInClassList("nitro--full", amount > 0.99f);
            tank.EnableInClassList("nitro--burning", cars[player].IsBoosting);
        }

        void ShowSign()
        {
            sign.EnableInClassList("hidden", match.Phase != RoundPhase.Countdown);
            sign.EnableInClassList("sign--high", match.IsIntro);
            signTitle.text = match.Maps.Current.title;
            signTagline.text = match.Maps.Current.tagline;
        }

        void ShowNames()
        {
            int me = match.Role switch { MatchRole.Host => 0, MatchRole.Guest => 1, _ => -1 };
            for (int player = 0; player < chipNames.Length; player++)
            {
                chipNames[player].text = Drivers.NameOf(player);
                chipNotes[player].text = player == me ? "das bist du" : match.IsOnline ? "online" : $"Spieler {player + 1}";
                cards[player].Q<Label>(className: "card__name").text = player == me ? Drivers.NameOf(player) + " (du)" : Drivers.NameOf(player);
                cards[player].Q<Label>(className: "card__keys").text =
                    player == me ? "W A S D" : match.IsOnline ? "online" : player == 0 ? "W A S D" : "Pfeiltasten";
                cards[player].Q<Label>(className: "card__boost").text =
                    match.IsOnline ? player == me ? "Nitro: Leertaste" : "" : player == 0 ? "Nitro: Leertaste" : "Nitro: Strg rechts";
            }
        }

        void ShowTimer()
        {
            bool shrinking = match.Phase == RoundPhase.Playing && match.TimeUntilShrink <= 0f;
            timer.text = shrinking ? "ARENA SCHRUMPFT!" : Mathf.CeilToInt(match.TimeUntilShrink).ToString();
            timer.EnableInClassList("timer--alarm", shrinking);
        }

        void ShowIntro()
        {
            intro.EnableInClassList("hidden", !match.IsIntro);
            goal.text = match.Rules.winnerRule == WinnerRule.DriverWins
                ? "Mit Vollgas in die Seite des Gegners!"
                : "Lass dich mit Vollgas in die Seite rammen!";
        }

        void ShowMessage()
        {
            switch (match.Phase)
            {
                case RoundPhase.Countdown when match.IsIntro:
                    Show("", "", -1);
                    break;
                case RoundPhase.Countdown:
                    Show(match.CountdownNumber.ToString(), match.IsMatchPoint ? $"Runde {match.RoundNumber}: Matchball!" : $"Runde {match.RoundNumber}", -1);
                    break;
                case RoundPhase.Playing:
                    Show(match.RoundTime < GoMessageTime ? "LOS!" : "", "", -1);
                    break;
                case RoundPhase.HitMoment:
                    Show("VOLLTREFFER!", "", -1);
                    break;
                case RoundPhase.RoundOver when match.RoundWinner < 0:
                    Show("GLEICHZEITIG!", "Die Runde wird wiederholt", -1);
                    break;
                case RoundPhase.RoundOver:
                    Show($"{Drivers.NameOf(match.RoundWinner).ToUpperInvariant()} PUNKTET!",
                        (match.WonByFall ? $"{Drivers.NameOf(1 - match.RoundWinner)} ist vom Tisch gefallen   " : "")
                        + $"{match.Score.RoundsOf(0)} : {match.Score.RoundsOf(1)}", match.RoundWinner);
                    break;
                case RoundPhase.MatchOver:
                    Show($"{Drivers.NameOf(match.RoundWinner).ToUpperInvariant()} GEWINNT!", "Revanche?  Enter  oder  Start / Y", match.RoundWinner);
                    break;
            }
        }

        /// <summary>Kurzes weißes Aufblitzen beim Volltreffer.</summary>
        void Flash()
        {
            flash.AddToClassList("flash--on");
            flash.schedule.Execute(() => flash.RemoveFromClassList("flash--on")).StartingIn(40);
        }

        /// <summary>Schreibt unter die Stelle des Remplers, wie gut er war.</summary>
        void OnImpact(Impact impact)
        {
            if (impact.Grade == HitGrade.Full) return;
            bool solid = impact.Grade == HitGrade.Solid;
            CallOut(solid ? "SATT!" : "gestreift", solid ? "callout--solid" : "", impact.Point);
        }

        void OnKeyTaken(WindupKey key, int _) => CallOut("AUFGEZOGEN!", "callout--key", key.transform.position);

        void CallOut(string message, string look, Vector3 point)
        {
            if (Root == null) return;
            callout.text = message;
            callout.EnableInClassList("callout--solid", look == "callout--solid");
            callout.EnableInClassList("callout--key", look == "callout--key");
            Vector3 place = view.WorldToViewportPoint(point);
            callout.style.left = Length.Percent(Mathf.Clamp(place.x, 0.1f, 0.9f) * 100f);
            callout.style.top = Length.Percent(Mathf.Clamp(1.2f - place.y, 0.2f, 0.9f) * 100f);
            callout.AddToClassList("callout--pop");
            callout.RemoveFromClassList("callout--gone");
            callout.schedule.Execute(() => callout.RemoveFromClassList("callout--pop")).StartingIn(30);
            calloutEnd?.Pause();
            calloutEnd = callout.schedule.Execute(() => callout.AddToClassList("callout--gone"));
            calloutEnd.ExecuteLater(CalloutMilliseconds);
        }

        void Show(string message, string detail, int player)
        {
            subline.text = detail;
            if (message == shownBanner) return;

            shownBanner = message;
            if (match.Phase == RoundPhase.HitMoment) Flash();
            banner.text = message;
            for (int i = 0; i < PlayerClasses.Length; i++) banner.EnableInClassList(PlayerClasses[i], i == player);

            // Neue Meldung ploppt auf: erst groß ohne Übergang, im nächsten Moment auf Normalgröße.
            banner.AddToClassList("banner--pop");
            banner.schedule.Execute(() => banner.RemoveFromClassList("banner--pop")).StartingIn(30);
        }
    }
}
