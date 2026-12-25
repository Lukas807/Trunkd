using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Einzige Farbquelle des Spiels.
    /// Stil: Autoscooter auf der Abendkirmes – glänzender Lack, Chrom, Gummi, bunte Lichter vor dunklem Himmel.
    /// Gelb ist für die Trefferfläche reserviert (Seiten hinten), damit man sie sofort erkennt.
    /// </summary>
    public static class Palette
    {
        public static readonly Color PlayerOne = Hex(0xFF5B3A);
        public static readonly Color PlayerTwo = Hex(0x1FC8B4);
        public static readonly Color Target = Hex(0xFFD22E);
        public static readonly Color TrunkInside = Hex(0x26102E);

        public static readonly Color Floor = Hex(0x3E467C);
        public static readonly Color FloorRing = Hex(0x7C6BD6);
        public static readonly Color Edge = Hex(0xF6F1E7);
        public static readonly Color Ground = Hex(0x2F2550);
        public static readonly Color StandA = Hex(0x43356E);
        public static readonly Color StandB = Hex(0x4F3F80);
        public static readonly Color FloorB = Hex(0x475090);
        public static readonly Color FloorGap = Hex(0x1C1D3A);
        public static readonly Color Chrome = Hex(0xDCE3F2);
        public static readonly Color SignBack = Hex(0x7A1450);
        public static readonly Color BulbOn = Hex(0xFFE0A3);
        public static readonly Color BulbOff = Hex(0x7A5C4A);
        public static readonly Color Neon = Hex(0x7DF3FF);
        public static readonly Color AmbientTop = Hex(0xA79FD8);
        public static readonly Color Mast = Hex(0x2A2146);
        public static readonly Color FanOne = Hex(0xD9694F);
        public static readonly Color FanTwo = Hex(0x3FA79C);
        public static readonly Color SkinA = Hex(0xF3C9A5);
        public static readonly Color SkinB = Hex(0xB97A55);
        public static readonly Color SkinC = Hex(0x7A4B36);
        public static readonly Color Bumper = Hex(0xE8347F);

        public static readonly Color Tyre = Hex(0x231C33);
        public static readonly Color Glass = Hex(0xBFEFFF);
        public static readonly Color Light = Hex(0xFFF6D8);

        public static readonly Color Sky = Hex(0x1B1438);
        public static readonly Color AmbientMid = Hex(0x8A7FC0);
        public static readonly Color AmbientGround = Hex(0x4B3A6E);
        public static readonly Color Sun = Hex(0xFFEBD2);

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
