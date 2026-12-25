namespace Trunkd
{
    /// <summary>Wer hinter dem Lenkrad sitzt. Spieler 1 ist Boller, Spieler 2 ist Frieda.</summary>
    public static class Drivers
    {
        static readonly string[] Names = { "Boller", "Frieda" };

        public static string NameOf(int player) => Names[player];
    }
}
