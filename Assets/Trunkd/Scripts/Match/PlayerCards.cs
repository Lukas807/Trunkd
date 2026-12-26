using System;
using UnityEngine.UIElements;

namespace Trunkd
{
    /// <summary>Eine Reihe mit einer Karte je Fahrer: Porträt, Name und darunter zwei Zeilen, meist die Tasten. Für Menü und Einführung.</summary>
    public sealed class PlayerCards
    {
        readonly VisualElement row;
        readonly VisualElement[] cards = new VisualElement[PlayerSet.Max];

        public PlayerCards(VisualElement row)
        {
            this.row = row;
            row.Clear();
            for (int player = 0; player < cards.Length; player++)
            {
                var card = new VisualElement();
                card.AddToClassList("card");
                card.Add(NewPortrait(player, "portrait--big"));
                var text = new VisualElement();
                foreach (string line in new[] { "card__name", "card__keys", "card__boost" })
                {
                    var label = new Label();
                    label.AddToClassList(line);
                    text.Add(label);
                }
                card.Add(text);
                row.Add(card);
                cards[player] = card;
            }
        }

        public static VisualElement NewPortrait(int player, string extra = null)
        {
            var portrait = new VisualElement();
            portrait.AddToClassList("portrait");
            portrait.AddToClassList("portrait--" + Drivers.StyleOf(player));
            if (extra != null) portrait.AddToClassList(extra);
            return portrait;
        }

        /// <param name="describe">Nennt je Spieler Name und die zwei Zeilen darunter.</param>
        /// <param name="faded">Diese Plätze sind noch leer.</param>
        public void Show(PlayerSet players, Func<int, (string name, string keys, string boost)> describe, PlayerSet faded = default)
        {
            row.EnableInClassList("controls--crowd", players.Count > 2);
            for (int player = 0; player < cards.Length; player++)
            {
                cards[player].EnableInClassList("hidden", !players.Contains(player));
                cards[player].EnableInClassList("card--empty", faded.Contains(player));
                (string name, string keys, string boost) = describe(player);
                cards[player].Q<Label>(className: "card__name").text = name;
                cards[player].Q<Label>(className: "card__keys").text = keys;
                cards[player].Q<Label>(className: "card__boost").text = boost;
            }
        }

        /// <summary>Tasten an einem gemeinsamen PC.</summary>
        /// <param name="gamepads">So viele sind angeschlossen. Spieler 3 und 4 brauchen eins.</param>
        public static (string name, string keys, string boost) Local(int player, int gamepads) => player switch
        {
            0 => (Drivers.NameOf(0), "W A S D", "Nitro: Leertaste"),
            1 => (Drivers.NameOf(1), "Pfeiltasten", "Nitro: Strg rechts"),
            _ => (Drivers.NameOf(player), gamepads > player - 2 ? "Gamepad" : "Gamepad fehlt", "Nitro: X oder RB")
        };
    }
}
