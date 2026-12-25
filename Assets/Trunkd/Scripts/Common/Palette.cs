using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Einzige Farbquelle des Spiels.
    /// Stil: Aufziehspielzeug im Spielzimmer – glänzendes Plastik, dicker Teppich, warmes Holz und warmes Licht.
    /// </summary>
    public static class Palette
    {
        // Autos und Fahrer
        public static readonly Color PlayerOne = Hex(0xE3202B);
        public static readonly Color PlayerTwo = Hex(0x1E88E0);
        public static readonly Color Dark = Hex(0x1C1A1E);
        public static readonly Color Cream = Hex(0xF6E6C8);
        public static readonly Color Light = Hex(0xFFFBEA);
        public static readonly Color Chrome = Hex(0xD5DAE2);
        public static readonly Color Gold = Hex(0xE5A21A);
        public static readonly Color Rubber = Hex(0x242126);
        public static readonly Color Bull = Hex(0x5A2A18);
        public static readonly Color BullDark = Hex(0x2C130B);
        public static readonly Color Snout = Hex(0xF0937F);
        public static readonly Color Horn = Hex(0xF5E3BE);
        public static readonly Color Penguin = Hex(0x14193C);
        public static readonly Color EyeWhite = Hex(0xFFFFFF);
        public static readonly Color Beak = Hex(0xF77A1E);
        public static readonly Color Hat = Hex(0xEF4B37);
        public static readonly Color Wool = Hex(0xEFE0C6);

        // Spielzimmer
        public static readonly Color RugTeal = Hex(0x17636E);
        public static readonly Color RugOrange = Hex(0xF25E3A);
        public static readonly Color RugCream = Hex(0xFFDCC4);
        public static readonly Color Wood = Hex(0xE3AF6C);
        public static readonly Color ToyRed = Hex(0xE23B3B);
        public static readonly Color ToyBlue = Hex(0x2D86D9);
        public static readonly Color ToyGreen = Hex(0x2FA24F);
        public static readonly Color ToyYellow = Hex(0xF5AE27);
        public static readonly Color ToyPurple = Hex(0x6E3FB0);
        public static readonly Color Paper = Hex(0xF7ECD4);
        public static readonly Color MarbleBlue = Hex(0x4AA6D8);
        public static readonly Color MarbleGreen = Hex(0x9AB53A);
        public static readonly Color MarblePink = Hex(0xC25A8E);
        public static readonly Color Sofa = Hex(0x54308A);
        public static readonly Color SofaLight = Hex(0x6A3FA6);
        public static readonly Color Wall = Hex(0x17806F);

        // Treffer
        public static readonly Color Star = Hex(0xFFB01F);
        public static readonly Color StarRed = Hex(0xFF6B3D);
        public static readonly Color BurstOuter = Hex(0xFFA63A);
        public static readonly Color BurstInner = Hex(0xFFF3D0);

        // Licht
        public static readonly Color Sun = Hex(0xFFE9CC);
        public static readonly Color AmbientTop = Hex(0xD9CBB8);
        public static readonly Color AmbientMid = Hex(0xC4AC98);
        public static readonly Color AmbientGround = Hex(0x9C6A4A);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
