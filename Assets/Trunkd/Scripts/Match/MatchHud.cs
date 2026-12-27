using UnityEngine;
using UnityEngine.UIElements;

namespace Trunkd
{
    /// <summary>Zeigt Punktestand, Zeit, Countdown und Ergebnis. Liest nur den Zustand des RoundManager.</summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class MatchHud : MonoBehaviour
    {
        const float GoMessageTime = 0.7f;
        const long CalloutMilliseconds = 650;
        const long KnockoutMilliseconds = 1300;

        [SerializeField] RoundManager match;
        [SerializeField] HitDetector hits;
        [SerializeField] Camera view;
        [SerializeField] KeyField keys;
        [SerializeField] CarController[] cars;
        [SerializeField] PlayerInputHub input;

        PanelRenderer panel;
        VisualElement[] pips;
        VisualElement intro;
        PlayerCards cards;
        VisualElement[] slots;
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
            match.KnockedOut += OnKnockedOut;
        }

        void OnDisable()
        {
            panel.UnregisterUIReloadCallback(OnReload);
            hits.Impacted -= OnImpact;
            keys.Taken -= OnKeyTaken;
            match.KnockedOut -= OnKnockedOut;
        }

        void OnReload(PanelRenderer _, VisualElement root, int version)
        {
            Root = root.Q("hud");
            BuildSlots(root.Q("left"), root.Q("right"));
            intro = root.Q("intro");
            cards = new PlayerCards(root.Q("cards"));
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

        /// <summary>Je Spieler oben eine Karte mit Punkten und Nitrotank. Spieler 1 und 3 links, 2 und 4 rechts.</summary>
        void BuildSlots(VisualElement left, VisualElement right)
        {
            left.Clear();
            right.Clear();
            slots = new VisualElement[PlayerSet.Max];
            pips = new VisualElement[PlayerSet.Max];
            tanks = new VisualElement[PlayerSet.Max];
            chipNotes = new Label[PlayerSet.Max];
            for (int player = 0; player < slots.Length; player++)
            {
                bool isRight = player % 2 == 1;
                VisualElement slot = Box("player", isRight ? "player--right" : null), chip = Box("chip"), text = Box(), tank = Box("nitro");
                var name = new Label(Drivers.NameOf(player));
                name.AddToClassList("chip__name");
                chipNotes[player] = new Label();
                chipNotes[player].AddToClassList("chip__note");
                text.Add(name);
                text.Add(chipNotes[player]);
                chip.Add(PlayerCards.NewPortrait(player));
                chip.Add(text);
                chip.Add(pips[player] = Box("pips"));
                var label = new Label("NITRO");
                label.AddToClassList("nitro__label");
                tank.Add(Box("nitro__fill"));
                tank.Add(label);
                slot.Add(chip);
                slot.Add(tank);
                // Rechts gehört Spieler 2 ganz nach außen.
                if (isRight) right.Insert(0, slot);
                else left.Add(slot);
                slots[player] = slot;
                tanks[player] = tank;
            }
        }

        static VisualElement Box(params string[] looks)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string look in looks)
                if (look != null) box.AddToClassList(look);
            return box;
        }

        void Update()
        {
            if (Root == null || match.Score == null) return;
            Root.EnableInClassList("hidden", match.Phase == RoundPhase.Menu);
            Root.EnableInClassList("hud--crowd", match.Players.Count > 2);
            for (int player = 0; player < pips.Length; player++)
            {
                slots[player].EnableInClassList("hidden", !match.Players.Contains(player));
                slots[player].EnableInClassList("player--out", match.Phase == RoundPhase.Playing && !match.Alive.Contains(player));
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
            int me = match.OnlineSeat;
            for (int player = 0; player < chipNotes.Length; player++)
                chipNotes[player].text = player == me ? "das bist du" : match.IsOnline ? "online" : $"Spieler {player + 1}";
            if (!match.IsIntro) return;
            cards.Show(match.Players, player =>
                !match.IsOnline ? PlayerCards.Local(player, input.GamepadCount)
                : player == me ? (Drivers.NameOf(player) + " (du)", "W A S D", "Nitro: Leertaste")
                : (Drivers.NameOf(player), "online", ""));
        }

        void ShowTimer()
        {
            bool shrinking = match.Phase == RoundPhase.Playing && match.TimeUntilShrink <= 0f;
            timer.text = shrinking ? match.Maps.Current.alarm : Mathf.CeilToInt(match.TimeUntilShrink).ToString();
            timer.EnableInClassList("timer--alarm", shrinking);
        }

        void ShowIntro()
        {
            intro.EnableInClassList("hidden", !match.IsIntro);
            goal.text = match.Rules.winnerRule == WinnerRule.DriverWins
                ? match.Players.Count > 2 ? "Rammt euch in die Seite, der Letzte gewinnt!" : "Mit Vollgas in die Seite des Gegners!"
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
                    Show(match.RoundTime < GoMessageTime ? "LOS!" : "", SpectatorNote, -1);
                    break;
                case RoundPhase.HitMoment:
                    Show("VOLLTREFFER!", "", -1);
                    break;
                case RoundPhase.RoundOver when match.RoundWinner < 0:
                    Show("GLEICHZEITIG!", "Die Runde wird wiederholt", -1);
                    break;
                case RoundPhase.RoundOver:
                    Show($"{Drivers.NameOf(match.RoundWinner).ToUpperInvariant()} PUNKTET!",
                        (match.WonByFall ? $"{Drivers.NameOf(match.LastVictim)} {match.Maps.Current.fallText}   " : "") + ScoreLine, match.RoundWinner);
                    break;
                case RoundPhase.MatchOver:
                    Show($"{Drivers.NameOf(match.RoundWinner).ToUpperInvariant()} GEWINNT!", "Revanche?  Enter  oder  Start / Y", match.RoundWinner);
                    break;
            }
        }

        /// <summary>Zu zweit steht der Stand groß da, sonst reichen die Karten oben.</summary>
        string ScoreLine
        {
            get
            {
                if (match.Players.Count != 2) return "";
                int one = match.Players.First, two = match.Players.Without(one).First;
                return $"{match.Score.RoundsOf(one)} : {match.Score.RoundsOf(two)}";
            }
        }

        /// <summary>Online: Warum man selbst gerade nur zuschaut.</summary>
        string SpectatorNote => !match.IsOnline || match.Alive.Contains(match.OnlineSeat) ? ""
            : match.Players.Contains(match.OnlineSeat) ? "Du bist raus, gleich geht es weiter" : "Ab der nächsten Runde fährst du mit";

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

        void OnKnockedOut(int player, bool fell)
        {
            string name = Drivers.NameOf(player).ToUpperInvariant();
            // Wer fällt, ist längst aus dem Bild. Die Meldung bleibt am Rand des Felds stehen.
            Vector3 place = cars[player].transform.position;
            place.y = Mathf.Max(place.y, 0f);
            CallOut(fell ? $"{name} IST GEFALLEN!" : $"{name} IST RAUS!", "callout--solid", place);
            calloutEnd.ExecuteLater(KnockoutMilliseconds);
        }

        void CallOut(string message, string look, Vector3 point)
        {
            if (Root == null) return;
            callout.text = message;
            callout.EnableInClassList("callout--solid", look == "callout--solid");
            callout.EnableInClassList("callout--key", look == "callout--key");
            Vector3 place = view.WorldToViewportPoint(point);
            callout.style.left = Length.Percent(Mathf.Clamp(place.x, 0.2f, 0.8f) * 100f);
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
            for (int i = 0; i < PlayerSet.Max; i++) banner.EnableInClassList("player-" + Drivers.StyleOf(i), i == player);

            // Neue Meldung ploppt auf: erst groß ohne Übergang, im nächsten Moment auf Normalgröße.
            banner.AddToClassList("banner--pop");
            banner.schedule.Execute(() => banner.RemoveFromClassList("banner--pop")).StartingIn(30);
        }
    }
}
