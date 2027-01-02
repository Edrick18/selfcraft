namespace Selfcraft.Core.Content.Animals;

/// <summary>Die Kacheln der Draht- und Weidezäune (32 × 32, selbst gemalt): Pfosten, verzinkter Draht, Geflecht mit Löchern, Litze, Isolatoren, Geräte, Solarzelle, Warnschild.</summary>
public static class PastureArt
{
    public const int Post = 0, PostEnd = 1, Zinc = 2, Mesh = 3, Wire = 4, Barb = 5, Tape = 6, Porcelain = 7, Handle = 8, Shell = 9, Front = 10, Cell = 11, Sign = 12, Lead = 13, Copper = 14,
        Coil = 15, Glow = 16, Count = 17;

    /// <summary>So viele Kacheln kommen auf einen Block: Das Geflecht hat Maschen von zwei Pixeln, das Schild zeigt auf seiner Tafel genau eine Kachel.</summary>
    public const float MeshZoom = 2, SignZoom = 2.5f;

    /// <summary>Nummer der ersten dieser Kacheln im ganzen Bestand.</summary>
    public static int First => ContentPacks.Of(ContentId.Animals).FirstTile + PetArt.Count;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index == Mesh) return Chain(x, y);
        var c = index switch
        {
            Post => Wood(x, y),
            PostEnd => Rings(x, y),
            Zinc => Shade(0x9BA3A8, (Noise(x / 5, y / 6, 3) > 0.6 ? 1.05 : 0.96) + 0.1 * (Noise(x, y / 3, 4) - 0.5) - (x % 16 == 0 ? 0.08 : 0)),
            Wire => Shade(0x8E969B, 0.92 + 0.14 * Noise(x / 2, y / 4, 5) + ((x + y) % 8 == 0 ? 0.08 : 0)),
            Barb => Shade(0x7C7F80, (Noise(x / 2, y / 2, 6) > 0.82 ? 0.74 : 0.95) + 0.12 * Noise(x, y, 7)),
            Tape => Strand(x, y),
            Porcelain => Shade(0xEDEBE2, (y % 16 is 0 or 15 ? 0.86 : 0.97) + 0.05 * Noise(x / 3, y / 3, 8)),
            Handle => Shade(0xE5671E, (y % 5 == 0 ? 0.8 : 1) * (0.94 + 0.08 * Noise(x, y, 9))),
            Shell => Shade(0x3F6B4A, 0.92 + 0.08 * Noise(x / 2, y / 2, 10) + 0.06 * (Noise(x, y, 11) - 0.5)),
            Front => Panel(x, y),
            Cell => Solar(x, y),
            Sign => Warning(x, y),
            Lead => Shade(0xB5302A, 0.9 + 0.14 * Noise(x / 3, y / 3, 12)),
            Copper => Shade(0xB87544, (x % 8 < 2 ? 1.12 : 0.94) + 0.1 * Noise(x, y / 4, 13)),
            Coil => Shade(0x959CA0, (y % 4 == 0 ? 0.55 : y % 4 == 1 ? 1.1 : 0.92) + 0.08 * Noise(x / 3, y, 14)),
            _ => Shade(0x9CF08A, 0.96 + 0.08 * Noise(x / 4, y / 4, 15)),
        };
        return (c.R, c.G, c.B, 255);
    }

    /// <summary>Maschendraht: Rauten aus Draht, dazwischen Luft. Acht Punkte je Masche, an jedem Rand geht es weiter.</summary>
    private static (byte, byte, byte, byte) Chain(int x, int y)
    {
        int a = (x + y) % 8, b = (x - y + 32) % 8;
        if (a != 0 && b != 0) return (142, 150, 155, 0);
        // wo sich die Drähte umschlingen, liegt abwechselnd der eine oben
        double f = a == 0 && b == 0 ? 0.78 : a == 0 ? 1.06 : 0.92;
        var c = Shade(0x99A1A6, f + 0.06 * (Noise(x, y, 16) - 0.5));
        return (c.R, c.G, c.B, 255);
    }

    private static (byte R, byte G, byte B) Wood(int x, int y)
    {
        double f = 0.86 + 0.16 * Noise(x / 2, y / 11, 17) + 0.09 * (Noise(x, y / 4, 18) - 0.5);
        if (Noise(x, y / 13, 19) > 0.88) f *= 0.72; // Trockenriss
        return Shade(Noise(x / 6, y / 9, 20) > 0.7 ? 0x8C7C66 : 0x96876F, f);
    }

    private static (byte R, byte G, byte B) Rings(int x, int y)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)) + Noise(x / 4, y / 4, 21);
        return Shade(0xA89878, ((int)r % 4 == 0 ? 0.78 : 0.95) + 0.08 * Noise(x, y, 22));
    }

    /// <summary>Litze: weiß, darin zwei Fäden in Orange, schräg gedreht.</summary>
    private static (byte R, byte G, byte B) Strand(int x, int y)
    {
        int turn = (x + y) % 8;
        return Shade(turn is 0 or 1 ? 0xE8702A : turn == 4 ? 0xB9C2C6 : 0xF2F1EA, 0.95 + 0.07 * Noise(x, y, 23));
    }

    /// <summary>Vorderseite des Geräts: gelber Streifen, Blitz, eine Reihe Kontrollleuchten und der Regler.</summary>
    private static (byte R, byte G, byte B) Panel(int x, int y)
    {
        double grain = 0.95 + 0.07 * Noise(x / 2, y / 2, 24);
        if (x is < 2 or > 29 || y is < 2 or > 29) return Shade(0x35573E, grain);
        if (y is >= 5 and <= 15)
        {
            if (y is 5 or 15) return Shade(0x1F241F, grain);
            return InBolt(x - 11, y - 5, 10) ? Shade(0x1F241F, grain) : Shade(0xEFC21E, grain);
        }
        if (y is >= 19 and <= 21 && x is >= 5 and <= 20) return x % 4 < 2 ? Shade(x < 14 ? 0x7CD86C : 0xD8D04A, 1) : Shade(0x26352A, grain);
        double dx = x - 24.5, dy = y - 22.5, r = dx * dx + dy * dy;
        if (r < 14) return x == 24 && y < 23 ? Shade(0xE9E6DA, 1) : Shade(0x2A2E2B, grain);
        return Shade(0x416E4C, grain);
    }

    /// <summary>Solarzelle: dunkelblaue Felder mit feinen Leiterbahnen, außen der Rahmen.</summary>
    private static (byte R, byte G, byte B) Solar(int x, int y)
    {
        if (x is 0 or 31 || y is 0 or 31) return Shade(0xA9AFB2, 0.95);
        if (x % 8 == 0 || y % 10 == 1) return Shade(0xB7C0CC, 0.82);
        return Shade(x % 2 == 0 ? 0x1E2F58 : 0x243866, 0.94 + 0.1 * Noise(x / 8, y / 10, 25));
    }

    /// <summary>Warnschild: schwarz gerahmte gelbe Tafel mit einem Blitz, darunter ein Zaunfeld.</summary>
    private static (byte R, byte G, byte B) Warning(int x, int y)
    {
        double grain = 0.96 + 0.06 * Noise(x / 3, y / 3, 26);
        if (x is < 1 or > 30 || y is < 1 or > 30) return Shade(0xC9A018, grain);
        if (x is 1 or 2 or 29 or 30 || y is 1 or 2 or 29 or 30) return Shade(0x1B1B18, grain);
        if (x is 4 or 27 && y is 4 or 27) return Shade(0x8C8C88, 0.9); // Niete
        if (InBolt(x - 9, y - 4, 16)) return Shade(0x1B1B18, grain);
        if (y is 23 or 26 && x is > 4 and < 27 || y is > 20 and < 29 && x is 8 or 16 or 24 && y is > 20 and < 29) return Shade(0x1B1B18, grain);
        return Shade(0xF2C81C, grain);
    }

    /// <summary>Liegt der Punkt in einem Blitz dieser Höhe (etwa vier Fünftel so breit)?</summary>
    private static bool InBolt(int x, int y, int high)
    {
        if (y < 0 || y > high) return false;
        double t = y / (double)high, wide = high * 0.22;
        // oberes Stück nach links unten, dann der Knick nach rechts, dann spitz nach links unten aus
        double left = t < 0.5 ? high * (0.52 - 0.72 * t) : high * (0.62 - 0.9 * (t - 0.5)), w = t < 0.5 ? wide * 1.35 : wide * (2.2 - 2 * t) + 0.4;
        return x >= left && x <= left + w || t is > 0.42 and < 0.56 && x >= high * 0.2 && x <= high * 0.86;
    }

    private static (byte R, byte G, byte B) Shade(int rgb, double f) => ((byte)System.Math.Clamp((rgb >> 16) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255),
        (byte)System.Math.Clamp((rgb & 255) * f, 0, 255));

    /// <summary>Fester Zufall 0 bis 1 je Punkt.</summary>
    private static double Noise(int x, int y, int seed) => Gen.Hashing.Unit(0x50A5, x, y, seed);
}
