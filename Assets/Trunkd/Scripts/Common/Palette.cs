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

        // Reifenspuren
        public static readonly Color SkidOnRug = new Color(0.12f, 0.06f, 0.04f, 0.95f);
        public static readonly Color SkidOnWater = new Color(1f, 1f, 1f, 0.55f);
        public static readonly Color SkidOnSand = new Color(0.42f, 0.26f, 0.12f, 0.75f);
        public static readonly Color SkidOnMat = new Color(0.01f, 0.04f, 0.05f, 0.9f);

        // Küchentisch
        public static readonly Color KitchenSun = Hex(0xFFE8CC);
        public static readonly Color KitchenTop = Hex(0xB4ABA2);
        public static readonly Color KitchenMiddle = Hex(0xA29488);
        public static readonly Color KitchenGround = Hex(0x745E4E);
        public static readonly Color Steel = Hex(0xC4CEDA);
        public static readonly Color TableWood = Hex(0xB8743A);
        public static readonly Color KitchenFloor = Hex(0x56696B);
        public static readonly Color KitchenWall = Hex(0x3E4C50);
        public static readonly Color Porcelain = Hex(0xFBF7EE);
        public static readonly Color Pancake = Hex(0xCF7F2E);
        public static readonly Color PancakeEdge = Hex(0xE09A48);
        public static readonly Color Syrup = Hex(0x93400C);
        public static readonly Color Butter = Hex(0xFFE27A);
        public static readonly Color ToasterRed = Hex(0xD8262C);
        public static readonly Color Crust = Hex(0xA65C22);
        public static readonly Color Bread = Hex(0xF3CD8C);
        public static readonly Color MugYellow = Hex(0xFFB81F);
        public static readonly Color Coffee = Hex(0x3A1C0E);
        public static readonly Color Pepper = Hex(0x33303A);
        public static readonly Color Cookie = Hex(0xCB8A45);
        public static readonly Color Choco = Hex(0x3E2012);

        // Badewanne
        public static readonly Color TubWater = Hex(0xB2DEE2);
        public static readonly Color BathWall = Hex(0x1E7F86);
        public static readonly Color Hole = Hex(0x0C1114);
        public static readonly Color Foam = Hex(0xFFFFFF);
        public static readonly Color SoapPink = Hex(0xF77FB0);
        public static readonly Color SoapPurple = Hex(0x9A6BE0);
        public static readonly Color Sponge = Hex(0xFFD23A);
        public static readonly Color Scrub = Hex(0x3FA35A);
        public static readonly Color Water = Hex(0x1296C8);
        public static readonly Color WaterDust = Hex(0xD6F2FF);
        public static readonly Color BathSun = Hex(0xFFFAF2);
        public static readonly Color BathTop = Hex(0xB2C0C6);
        public static readonly Color BathMiddle = Hex(0xA2B4B8);
        public static readonly Color BathGround = Hex(0x7E989A);

        // Sandkasten
        public static readonly Color Sand = Hex(0xF3C783);
        public static readonly Color SandDark = Hex(0xA8703A);
        public static readonly Color SandMound = Hex(0xE0A050);
        public static readonly Color SandCake = Hex(0xEDB05C);
        public static readonly Color SandWood = Hex(0xC98A4B);
        public static readonly Color Coral = Hex(0xF2604A);
        public static readonly Color BucketBlue = Hex(0x2B8FE0);
        public static readonly Color Grass = Hex(0x5DA83A);
        public static readonly Color Blade = Hex(0x6FBF43);
        public static readonly Color Hedge = Hex(0x2F6E33);
        public static readonly Color Sky = Hex(0x8FD0F2);
        public static readonly Color GardenTop = Hex(0xA8B4C2);
        public static readonly Color GardenMiddle = Hex(0x9C9A88);
        public static readonly Color GardenGround = Hex(0x74654A);

        // Nachtschicht
        public static readonly Color DeskWood = Hex(0x7A5A6A);
        public static readonly Color KeyboardBody = Hex(0x2C3350);
        public static readonly Color Keycap = Hex(0xC9D0E4);
        public static readonly Color NoteYellow = Hex(0xFFD84A);
        public static readonly Color NotePurple = Hex(0x9C6CE8);
        public static readonly Color RulerYellow = Hex(0xFFC83A);
        public static readonly Color EraserPink = Hex(0xF58CA6);
        public static readonly Color NightDust = Hex(0x9FB2D8);
        public static readonly Color NightWall = Hex(0x141A38);
        public static readonly Color Moon = Hex(0x5C7CFF);
        public static readonly Color Lamp = Hex(0xFFE6BC);
        public static readonly Color NightTop = Hex(0x3A4C98);
        public static readonly Color NightMiddle = Hex(0x2A3878);
        public static readonly Color NightGround = Hex(0x1B2348);

        // Schlüssel und Nitro
        public static readonly Color Glow = Hex(0xFFE3A0);
        public static readonly Color KeyGold = Hex(0xF7B526);
        public static readonly Color FlameOuter = Hex(0xFF7A1A);
        public static readonly Color FlameInner = Hex(0xFFE58A);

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
