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

        [SerializeField] RoundManager match;

        PanelRenderer panel;
        VisualElement[] pips;
        VisualElement intro;
        Label goal;
        Label timer;
        Label banner;
        Label subline;
        VisualElement skipHint;
        string shownBanner;

        public VisualElement Root { get; private set; }

        void OnEnable()
        {
            panel = GetComponent<PanelRenderer>();
            panel.RegisterUIReloadCallback(OnReload);
        }

        void OnDisable() => panel.UnregisterUIReloadCallback(OnReload);

        void OnReload(PanelRenderer _, VisualElement root, int version)
        {
            Root = root.Q("hud");
            pips = new[] { root.Q("pips-one"), root.Q("pips-two") };
            intro = root.Q("intro");
            goal = root.Q<Label>("goal");
            timer = root.Q<Label>("timer");
            banner = root.Q<Label>("banner");
            subline = root.Q<Label>("subline");
            skipHint = root.Q("skip-hint");
            shownBanner = null;
        }

        void Update()
        {
            if (Root == null || match.Score == null) return;
            Root.EnableInClassList("hidden", match.Phase == RoundPhase.Menu);
            for (int player = 0; player < pips.Length; player++) ShowPips(player);
            ShowTimer();
            ShowIntro();
            ShowMessage();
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
                ? "Ramm den Gegner hinten in die gelbe Seite!"
                : "Lass dich hinten in die gelbe Seite rammen!";
        }

        void ShowMessage()
        {
            switch (match.Phase)
            {
                case RoundPhase.Countdown when match.IsIntro:
                    Show("", "", -1);
                    break;
                case RoundPhase.Countdown:
                    Show(match.CountdownNumber.ToString(), $"Runde {match.RoundNumber}", -1);
                    break;
                case RoundPhase.Playing:
                    Show(match.RoundTime < GoMessageTime ? "LOS!" : "", "", -1);
                    break;
                case RoundPhase.HitMoment:
                    Show(match.IsExploding ? "TRUNK'D!" : "", "", -1);
                    break;
                case RoundPhase.RoundOver when match.RoundWinner < 0:
                    Show("GLEICHZEITIG!", "Die Runde wird wiederholt", -1);
                    break;
                case RoundPhase.RoundOver:
                    Show($"SPIELER {match.RoundWinner + 1} PUNKTET!",
                        $"{match.Score.RoundsOf(0)} : {match.Score.RoundsOf(1)}", match.RoundWinner);
                    break;
                case RoundPhase.MatchOver:
                    Show($"SPIELER {match.RoundWinner + 1} GEWINNT!", "Revanche?  Enter  oder  Start / A", match.RoundWinner);
                    break;
            }
        }

        void Show(string message, string detail, int player)
        {
            subline.text = detail;
            if (message == shownBanner) return;

            shownBanner = message;
            banner.text = message;
            for (int i = 0; i < PlayerClasses.Length; i++) banner.EnableInClassList(PlayerClasses[i], i == player);

            // Neue Meldung ploppt auf: erst groß ohne Übergang, im nächsten Moment auf Normalgröße.
            banner.AddToClassList("banner--pop");
            banner.schedule.Execute(() => banner.RemoveFromClassList("banner--pop")).StartingIn(30);
        }
    }
}
