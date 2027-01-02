namespace Selfcraft.Core.Content;

/// <summary>
/// Fertige Muster für das Mosaik (<see cref="Mosaics"/>): Rand, Ecke, Stern, Welle, Fisch, Sonne. Rand, Ecke und Welle setzen sich von Feld zu Feld fort. Sie liegen nur als Entwurf im
/// Fenster; was man daraus macht, ist frei.
/// </summary>
public static class MosaicPatterns
{
    public static readonly (string Key, string Name)[] All = [("border", "Rand"), ("corner", "Ecke"), ("star", "Stern"), ("wave", "Welle"), ("fish", "Fisch"), ("sun", "Sonne")];

    // Die Steine der Muster, als Nummern aus Mosaics.Stones
    private const byte Red = 9, Dark = 4, Cream = 6, Amber = 11, Sea = 19, Blue = 23, Gold = 24, Orange = 26, Marble = 29, Sand = 31, Slate = 34, White = 21, Green = 13, Rust = 2;

    /// <summary>Das Muster, zeilenweise von links oben.</summary>
    public static byte[] Picture(int pattern)
    {
        var p = new byte[Mosaics.Cells];
        for (int y = 0; y < Mosaics.Side; y++)
        for (int x = 0; x < Mosaics.Side; x++)
            p[y * Mosaics.Side + x] = pattern switch
            {
                0 => Band(15 - y, x),
                1 => Band(System.Math.Min(x, 15 - y), System.Math.Max(x, 15 - y)),
                2 => Star(x - 7.5, y - 7.5),
                3 => Wave(x, y),
                4 => Fish(x, y),
                _ => Sun(x, y),
            };
        return p;
    }

    /// <summary>Borte: rot, eine dunkle Ader, Rauten auf hellem Grund, wieder eine Ader. <paramref name="d"/> zählt vom Rand nach innen, <paramref name="t"/> am Rand entlang.</summary>
    private static byte Band(int d, int t)
    {
        if (d < 2) return (t + d) % 4 == 0 ? Sand : Red;
        if (d is 2 or 9) return Dark;
        if (d > 9) return d == 11 ? Sand : Marble;
        double off = System.Math.Abs((t + 6) % 8 - 3.5) + System.Math.Abs(d - 5.5);
        return off <= 1 ? Gold : off <= 3 ? Blue : Cream;
    }

    private static byte Star(double x, double y)
    {
        double ax = System.Math.Abs(x), ay = System.Math.Abs(y), r = System.Math.Sqrt(x * x + y * y);
        bool square = ax <= 4.5 && ay <= 4.5, diamond = ax + ay <= 7;
        if (r < 1.6) return Gold;
        if (r < 3) return Orange;
        if (square && diamond) return (ax > ay) == (x * y > 0) ? Red : Rust;
        if (square) return Blue;
        if (diamond) return Blue;
        if (ax > 7 || ay > 7) return Dark;
        return ax + ay > 11.5 ? Gold : Marble;
    }

    private static byte Wave(int x, int y)
    {
        double at = y + 2.2 * System.Math.Sin(x * System.Math.PI / 8) + 16;
        return ((int)System.Math.Floor(at) % 8) switch { 0 => White, 1 => Sea, 2 or 3 => Green, 4 or 5 => Blue, 6 => Slate, _ => Blue };
    }

    // Fisch und Sonne sind gemalt, Stein für Stein; von der Sonne nur das Viertel links oben, der Rest ist gespiegelt.
    private const string FishStones =
        "BBBBBBBBBBBBBBBB" +
        "SSBBBBSSSSBBBBSS" +
        "BBSSSSBBBBSSSSBB" +
        "BSBBBBBRRRBBBBBB" +
        "BBBBBBRRRRRBBBBB" +
        "BBSBBOOOOOOOBBRR" +
        "BBBBOOOOGOOOOBRO" +
        "BBBOSSOGOOGOORRO" +
        "BBOOSDOOOGOOOROB" +
        "BBBOOOOGOOGOORRO" +
        "BBBBcccOGOOOOBRO" +
        "BBBBBcccccccBBRR" +
        "BBBBBBBRRRBBBBBB" +
        "BBBBBBBBRRBBBBBB" +
        "SSBBBBSSSSBBBBSS" +
        "BBSSSSBBBBSSSSBB";

    private const string SunQuarter =
        "cccBBBBO" +
        "cOBBBBBO" +
        "cBOOBBOO" +
        "BBOOBBBB" +
        "BBBBBBRR" +
        "BBBBBRAA" +
        "BBOBRAGG" +
        "OOOBRAGG";

    private static byte Fish(int x, int y) => Painted(FishStones[y * Mosaics.Side + x]);

    private static byte Sun(int x, int y) => Painted(SunQuarter[System.Math.Min(y, 15 - y) * 8 + System.Math.Min(x, 15 - x)]);

    private static byte Painted(char stone) => stone switch { 'B' => Blue, 'S' => Sea, 'R' => Red, 'O' => Orange, 'G' => Gold, 'D' => Dark, 'A' => Amber, _ => Cream };
}

/// <summary>Mosaike als Bild für Fenster, Vorschau und Lexikon. In der Welt malt sie der Shader, der Aufbau ist derselbe.</summary>
public static class MosaicArt
{
    /// <summary>So viele Bildpunkte ist ein Stein groß.</summary>
    public const int Dots = 8;

    public const int Wide = Mosaics.Side * Dots;

    /// <summary>RGBA; freie Stellen bleiben durchsichtig.</summary>
    public static byte[] Picture(ReadOnlySpan<byte> stones)
    {
        var data = new byte[Wide * Wide * 4];
        for (int cy = 0; cy < Mosaics.Side; cy++)
        for (int cx = 0; cx < Mosaics.Side; cx++)
            if (stones[cy * Mosaics.Side + cx] is > 0 and var color) Stone(data, Wide, cx * Dots, cy * Dots, color, cx * 31 + cy * 17);
        return data;
    }

    /// <summary>Ein einzelner Stein mit seiner Fuge, für die Auswahl.</summary>
    public static byte[] Swatch(int color)
    {
        var data = new byte[Dots * Dots * 4];
        Stone(data, Dots, 0, 0, color, 0);
        return data;
    }

    private static void Stone(byte[] data, int wide, int x0, int y0, int color, int seed)
    {
        var (stuff, rgb) = (Mosaics.Of(color).Stuff, Mosaics.Of(color).Rgb);
        double own = 0.93 + 0.14 * Gen.Hashing.Unit(seed, 3, 5, 7);
        for (int y = 0; y < Dots; y++)
        for (int x = 0; x < Dots; x++)
        {
            bool grout = x == Dots - 1 || y == Dots - 1;
            double lit = own * (x == 0 || y == 0 ? 1.1 : x == Dots - 2 || y == Dots - 2 ? 0.86 : 1);
            if (stuff is MosaicStuff.Glass or MosaicStuff.Glaze && x is 2 or 3 && y == 2) lit *= stuff == MosaicStuff.Glass ? 1.45 : 1.25; // Glanzlicht
            int at = ((y0 + y) * wide + x0 + x) * 4;
            (data[at], data[at + 1], data[at + 2], data[at + 3]) = grout ? ((byte)146, (byte)138, (byte)126, (byte)255) : (Tone(rgb.R), Tone(rgb.G), Tone(rgb.B), (byte)255);
            byte Tone(byte c) => (byte)System.Math.Min(255, c * lit);
        }
    }
}
