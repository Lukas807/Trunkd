namespace Trunkd
{
    /// <summary>Wer hinter dem Lenkrad sitzt: Boller, Frieda, Frosch und Ente, in der Reihenfolge der Spieler.</summary>
    public static class Drivers
    {
        static readonly string[] Names = { "Boller", "Frieda", "Frosch", "Ente" };
        static readonly string[] Styles = { "one", "two", "three", "four" };

        public static string NameOf(int player) => Names[player];

        /// <summary>Endung der Klassen in MatchHud.uss, die Farbe und Porträt festlegen.</summary>
        public static string StyleOf(int player) => Styles[player];
    }
}
