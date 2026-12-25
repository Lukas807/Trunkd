using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Einzige Farbquelle des Spiels.
    /// Stil: Spielzeug-Stadion – klobige Formen, Bonbonfarben, große offene Kofferräume.
    /// Gelb ist für die Trefferfläche reserviert (Seiten hinten), damit man sie sofort erkennt.
    /// </summary>
    public static class Palette
    {
        public static readonly Color PlayerOne = Hex(0xFF5B3A);
        public static readonly Color PlayerTwo = Hex(0x1FC8B4);
        public static readonly Color Target = Hex(0xFFD22E);
        public static readonly Color TrunkInside = Hex(0x26102E);

        public static readonly Color Floor = Hex(0x47549B);
        public static readonly Color FloorRing = Hex(0x5766B5);
        public static readonly Color Edge = Hex(0xF6F1E7);
        public static readonly Color Ground = Hex(0x8C79B8);
        public static readonly Color StandA = Hex(0x574A86);
        public static readonly Color StandB = Hex(0x645699);
        public static readonly Color Mast = Hex(0x3A2F5C);
        public static readonly Color FanOne = Hex(0xD9694F);
        public static readonly Color FanTwo = Hex(0x3FA79C);
        public static readonly Color SkinA = Hex(0xF3C9A5);
        public static readonly Color SkinB = Hex(0xB97A55);
        public static readonly Color SkinC = Hex(0x7A4B36);
        public static readonly Color Bumper = Hex(0xEE4C93);

        public static readonly Color Tyre = Hex(0x231C33);
        public static readonly Color Glass = Hex(0xCDEFFB);
        public static readonly Color Light = Hex(0xFFF6D8);

        public static readonly Color Sky = Hex(0x93DDF0);
        public static readonly Color AmbientMid = Hex(0xA9B4DA);
        public static readonly Color AmbientGround = Hex(0x6A4C6E);
        public static readonly Color Sun = Hex(0xFFF0D6);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
