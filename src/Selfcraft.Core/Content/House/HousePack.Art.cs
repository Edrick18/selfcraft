using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Canvas = Selfcraft.Core.Meshing.Paintings.Canvas;
using Rgb = (double R, double G, double B);

namespace Selfcraft.Core.Content;

/// <summary>Paket House: eigene Kacheln. Sie liegen als ein Block am Ende des Atlas (<see cref="BlockRegistry.TileHouse0"/>).</summary>
public sealed partial class HousePack
{
    private static int _next;

    private static int Take(int count = 1) => (_next += count) - count;

    public static readonly int TileLacquer = Take(HouseIds.Lacquers), TileGlaze = Take(HouseIds.Ceramics.Length), TileStoneTop = Take(), TileOakTop = Take(), TileSteel = Take(), TileChrome = Take(),
        TileBath = Take(), TileJet = Take(), TileMirror = Take(), TilePlastic = Take(), TileBakelite = Take(), TileSpeaker = Take(), TileDialOff = Take(), TileDialOn = Take(),
        TileCover = Take(HomeIds.Cloths + 1), TileTowel = Take(HomeIds.Cloths), TileFace = Take(4), TileShade = Take(6), TileShadeOn = Take(6), TileTubeOff = Take(), TileTubeOn = Take(),
        TileBulbOff = Take(), TileBulbOn = Take(5), TilePorcelain = Take(), TileRim = Take(), TileDrumGlass = Take(), TileLaundry = Take(), TilePanel = Take(), TileMarble = Take(), TileTiles = Take(),
        TileRubble = Take(), TileBrickwork = Take(), TileAsh = Take(), TileBulbTinted = Take(5), AllTiles = _next;

    public static int Tile(int k) => BlockRegistry.TileHouse0 + k;

    /// <summary>Kacheln, die selbst leuchten: Skala, Lampenschirme, Röhren und Lämpchen (siehe <c>Models.TileGlows</c>).</summary>
    public static bool Glows(int tile)
    {
        int k = tile - BlockRegistry.TileHouse0;
        return k >= 0 && k < AllTiles && (k == TileDialOn || k >= TileShadeOn && k < TileTubeOff || k == TileTubeOn || k >= TileBulbOn && k < TilePorcelain);
    }

    /// <summary>Alle Kacheln des Pakets behalten ihre gemalten Farben.</summary>
    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileHouse0 && tile < BlockRegistry.TileHouse0 + AllTiles;

    // ---------------- Farben ----------------

    private static readonly Rgb[] Lacquer = [(232, 229, 220), (120, 126, 130), (150, 48, 42), (96, 122, 98), (62, 92, 122)];
    private static readonly Rgb[] Glaze = [(238, 238, 233), (176, 210, 194), (226, 188, 184)];
    private static readonly Rgb[] Bulbs = [(255, 214, 138), (255, 92, 72), (120, 226, 110), (96, 150, 255), (255, 178, 60)];

    /// <summary>Farbe eines Pixels (32 × 32), wenn die Kachel zu diesem Paket gehört.</summary>
    public static (byte R, byte G, byte B, byte A)? OwnTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileHouse0;
        if (k < 0 || k >= AllTiles) return null;
        double N(int salt, int sx = 1, int sy = 1) => Hashing.Unit(12000 + k, x / sx, y / sy, salt) - 0.5; // −0,5 bis 0,5
        if (k < TileGlaze) return Solid(Lacquer[k - TileLacquer], 1 + N(1, 3, 32) * 0.02 + N(2) * 0.018 + (15.5 - y) * 0.0012); // seidenmatt, von oben eine Spur heller
        if (k < TileStoneTop) return Glossy(Glaze[k - TileGlaze], x, y, N(1) * 0.012);
        if (k == TileStoneTop) return Granite(x, y);
        if (k == TileOakTop) return ButcherBlock(x, y);
        if (k == TileSteel) return Solid((176, 180, 183), 1 + N(1, 32) * 0.09 + N(2, 9) * 0.05 + N(3) * 0.02); // waagerecht gebürstet
        if (k == TileChrome) return Solid(Lerp((236, 240, 244), (118, 126, 134), 0.5 + 0.5 * System.Math.Sin(y * 0.62 + 0.6)), 1 + N(1) * 0.02);
        if (k == TileBath) return Bathwater(x, y);
        if (k == TileJet) return Solid(Lerp((196, 222, 232), (240, 250, 254), Hashing.Unit(12000 + k, x, y / 6, 1)), 1 + N(2, 1, 2) * 0.05);
        if (k == TileMirror) return Silvered(x, y);
        if (k == TilePlastic) return Solid((52, 53, 56), 1 + N(1) * 0.1 + N(2, 2, 2) * 0.05);
        if (k == TileBakelite) return Solid(Lerp((92, 48, 30), (54, 28, 20), 0.5 + 0.5 * System.Math.Sin(x * 0.4 + 2.2 * System.Math.Sin(y * 0.23) + N(3, 4, 4))), 1 + N(1) * 0.05);
        if (k == TileSpeaker) return SpeakerCloth(x, y);
        if (k == TileDialOff || k == TileDialOn) return Dial(x, y, k == TileDialOn);
        if (k < TileTowel) return k - TileCover == HouseIds.LeatherSofa ? Hide(x, y) : Upholstery(k - TileCover, x, y);
        if (k < TileFace) return Terry(k - TileTowel, x, y);
        if (k < TileShade) return ClockFace(k - TileFace, x, y);
        if (k < TileTubeOff) return ShadeCloth(HouseIds.Shades[(k - TileShade) % 6], k >= TileShadeOn, x, y);
        if (k == TileTubeOff) return Solid((226, 229, 226), 1 + N(1, 32) * 0.02);
        if (k == TileTubeOn) return Solid((250, 253, 255), 1);
        if (k == TileBulbOff) return Solid((190, 184, 168), 1 + N(1) * 0.04);
        if (k < TilePorcelain) return Solid(Bulbs[k - TileBulbOn], 1);
        if (k == TilePorcelain) return Glossy((236, 232, 220), x, y, N(1) * 0.014);
        if (k == TileRim) return Solid((58, 92, 138), 1 + N(1) * 0.08);
        if (k == TileDrumGlass) return Porthole(x, y);
        if (k == TileLaundry) return Drum(x, y);
        if (k == TilePanel) return Panel(x, y);
        if (k == TileMarble) return MarbleSlab(x, y);
        if (k == TileTiles) return WallTiles(x, y);
        if (k == TileRubble) return Fieldstone(x, y);
        if (k == TileBrickwork) return Brickwork(x, y);
        if (k >= TileBulbTinted) return Solid(Lerp(Bulbs[k - TileBulbTinted], (92, 88, 84), 0.42), 0.82 + N(1) * 0.04); // buntes Glas ohne Licht
        return Solid(Lerp((92, 88, 84), (156, 150, 142), Hashing.Unit(12000 + k, x / 2, y / 2, 1)), 1 + N(2) * 0.16); // Asche
    }

    private static byte Byte(double v) => (byte)System.Math.Clamp(v, 0, 255);

    private static (byte, byte, byte, byte) Solid(Rgb c, double k) => (Byte(c.R * k), Byte(c.G * k), Byte(c.B * k), 255);

    private static Rgb Lerp(Rgb a, Rgb b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Glasur: glatt, mit weichem Glanz quer darüber.</summary>
    private static (byte, byte, byte, byte) Glossy(Rgb c, int x, int y, double grain)
    {
        double shine = System.Math.Max(0, 1 - System.Math.Abs((x + y * 0.55) % 32 - 9) / 6.0) * 0.045;
        return Solid(c, 0.985 + grain + shine);
    }

    /// <summary>Dunkler Granit, poliert, mit hellen und warmen Körnern.</summary>
    private static (byte, byte, byte, byte) Granite(int x, int y)
    {
        double big = Hashing.Unit(12101, x / 3, y / 3, 1), fine = Hashing.Unit(12101, x, y, 2);
        Rgb c = Lerp((66, 68, 72), (92, 93, 95), big);
        if (fine > 0.93) c = (178, 178, 172);
        else if (fine > 0.87) c = (138, 122, 108);
        else if (fine < 0.1) c = (38, 39, 42);
        return Solid(c, 1 + (Hashing.Unit(12101, x, y, 3) - 0.5) * 0.06);
    }

    /// <summary>Verleimte Eiche: schmale Stäbe mit versetzten Stößen, geölt.</summary>
    private static (byte, byte, byte, byte) ButcherBlock(int x, int y)
    {
        int row = y / 4, at = (x + row * 13) % 32, stave = row * 2 + (at >= 16 ? 1 : 0);
        double tone = 0.92 + Hashing.Unit(12102, stave, 0, 1) * 0.16, grain = (Hashing.Unit(12102, x / 7 + stave * 9, y, 2) - 0.5) * 0.1;
        if (y % 4 == 3) tone *= 0.9;
        if (at % 16 == 0) tone *= 0.88;
        return Solid((186, 142, 92), tone + grain);
    }

    private static (byte, byte, byte, byte) Bathwater(int x, int y)
    {
        double wave = System.Math.Sin((x + 3 * System.Math.Sin(y * 0.3926991)) * 0.3926991) + System.Math.Sin((y + 2 * System.Math.Sin(x * 0.3926991)) * 0.5890486);
        double t = System.Math.Clamp(0.45 + wave * 0.24, 0, 1);
        var c = Lerp((112, 172, 184), (168, 212, 216), t);
        return Solid(wave > 1.55 ? (226, 244, 244) : c, 1);
    }

    /// <summary>Spiegelglas: Himmel, Zimmer und Boden verschwommen, zwei schräge Glanzstreifen.</summary>
    private static (byte, byte, byte, byte) Silvered(int x, int y)
    {
        var c = y < 15 ? Lerp((214, 224, 228), (176, 190, 196), y / 15.0) : Lerp((168, 178, 180), (134, 140, 142), (y - 15) / 17.0);
        double d = (x + y * 0.8) % 40;
        double shine = d is > 11 and < 16 ? 0.1 : d is > 18 and < 20 ? 0.07 : 0;
        return Solid(Lerp(c, (250, 252, 253), shine * 3), 1);
    }

    private static (byte, byte, byte, byte) SpeakerCloth(int x, int y)
    {
        bool over = (x / 2 + y / 2) % 2 == 0;
        return Solid(over ? (174, 146, 98) : (122, 98, 64), 1 + (Hashing.Unit(12103, x, y, 1) - 0.5) * 0.14 - ((x & 1) == 1 && (y & 1) == 1 ? 0.12 : 0));
    }

    /// <summary>Senderskala: Teilstriche, Zahlenreihen, ein roter Zeiger; an von hinten beleuchtet.</summary>
    private static (byte, byte, byte, byte) Dial(int x, int y, bool on)
    {
        Rgb back = on ? (255, 214, 132) : (120, 104, 74), ink = on ? (96, 56, 20) : (52, 42, 30), c = back;
        int row = y % 16;
        if (row is 3 or 4 && x % 4 == 1 || row is 5 && x % 8 == 1) c = ink;
        else if (row is >= 8 and <= 11 && x % 6 < 4 && Hashing.Unit(12104, x, y, 1) > 0.42) c = ink;
        if (x is 20 or 21) c = (190, 40, 30);
        return Solid(c, on ? 1 : 1 + (Hashing.Unit(12104, x, y, 2) - 0.5) * 0.06);
    }

    /// <summary>Möbelstoff: kräftiger Köper mit feinen helleren Fäden.</summary>
    private static (byte, byte, byte, byte) Upholstery(int cloth, int x, int y)
    {
        var c = HomeIds.ClothRgb(cloth);
        int d = (x + y) % 4;
        double k = (d < 2 ? 1.06 : 0.93) * (1 + (Hashing.Unit(12200 + cloth, x, y, 1) - 0.5) * 0.09 + (Hashing.Unit(12200 + cloth, x / 8, y / 8, 2) - 0.5) * 0.05);
        return Solid(Hashing.Unit(12200 + cloth, x, y, 3) > 0.97 ? Lerp(c, (236, 226, 204), 0.12) : c, k);
    }

    private static (byte, byte, byte, byte) Hide(int x, int y)
    {
        double a = Hashing.Unit(12215, x / 3, y / 3, 1), b = Hashing.Unit(12215, (x + 1) / 4, (y + 2) / 4, 2), crease = Hashing.Unit(12215, (x + y / 3) / 11, y / 2, 3) > 0.93 ? 0.86 : 1;
        return Solid((112, 66, 40), (0.92 + a * 0.1 + b * 0.08) * crease * (1 + (Hashing.Unit(12215, x, y, 4) - 0.5) * 0.07));
    }

    /// <summary>Frottee: kurze Schlingen, unten (Reihe 22 bis 27) eine glatte Bordüre.</summary>
    private static (byte, byte, byte, byte) Terry(int cloth, int x, int y)
    {
        var c = HomeIds.ClothRgb(cloth);
        Rgb band = cloth is (int)Dye.White or (int)Dye.Yellow or HomeIds.Pink ? Lerp(c, (74, 96, 126), 0.7) : Lerp(c, (236, 228, 208), 0.72);
        if (y is >= 22 and <= 27) return Solid(y is 22 or 27 ? Lerp(c, (40, 36, 36), 0.25) : band, 1 + (Hashing.Unit(12220 + cloth, x, y, 2) - 0.5) * 0.04);
        return Solid(c, 1.02 + (Hashing.Unit(12220 + cloth, x, y, 1) - 0.5) * 0.2 - ((x + y) % 2 == 0 ? 0.05 : 0));
    }

    private static (byte, byte, byte, byte) ShadeCloth(int cloth, bool on, int x, int y)
    {
        var c = HomeIds.ClothRgb(cloth);
        double weave = ((x ^ y) & 1) == 0 ? 1.03 : 0.97;
        if (!on) return Solid(Lerp(c, (232, 224, 206), 0.16), weave * (1 + (Hashing.Unit(12240 + cloth, x, y, 1) - 0.5) * 0.05));
        double near = 1 - System.Math.Abs(y - 17) / 26.0; // innen steht die Birne in der Mitte
        return Solid(Lerp(Lerp(c, (255, 200, 120), 0.3), (255, 240, 205), near * 0.32), 1.08 + (weave - 1) * 0.6);
    }

    /// <summary>Bullauge der Waschmaschine: dunkles Glas mit Spiegelung.</summary>
    private static (byte, byte, byte, byte) Porthole(int x, int y)
    {
        double d = (x + y) % 32;
        return Solid(Lerp((46, 58, 66), (120, 144, 154), d is > 8 and < 12 ? 0.55 : d is > 14 and < 16 ? 0.35 : 0.08 + y * 0.004), 1);
    }

    private static (byte, byte, byte, byte) Drum(int x, int y)
    {
        double w = System.Math.Sin(x * 0.55 + 2 * System.Math.Sin(y * 0.4)) + System.Math.Sin(y * 0.7 + x * 0.2);
        Rgb c = w > 0.9 ? (222, 218, 206) : w > 0.1 ? (152, 74, 62) : w > -0.8 ? (76, 100, 134) : (206, 226, 232);
        return Solid(c, 0.9 + (Hashing.Unit(12105, x, y, 1) - 0.5) * 0.1);
    }

    /// <summary>Bedienfeld: helles Blech, Schlitze und zwei Lämpchen.</summary>
    private static (byte, byte, byte, byte) Panel(int x, int y)
    {
        Rgb c = (206, 208, 206);
        if (y % 8 == 4 && x % 16 is > 2 and < 12) c = (96, 100, 104);
        if (x % 16 == 14 && y % 8 == 4) c = (188, 62, 44);
        return Solid(c, 1 + (Hashing.Unit(12106, x, y, 1) - 0.5) * 0.03);
    }

    private static (byte, byte, byte, byte) MarbleSlab(int x, int y)
    {
        double vein = System.Math.Abs(System.Math.Sin((x * 0.6 + y + 6 * System.Math.Sin(x * 0.19) + 3 * Hashing.Unit(12107, x / 5, y / 5, 1)) * 0.19634954));
        var c = Lerp((150, 152, 158), (232, 230, 226), System.Math.Clamp(vein * 5, 0, 1));
        return Solid(c, 1 + (Hashing.Unit(12107, x, y, 2) - 0.5) * 0.025);
    }

    /// <summary>Weiße Wandfliesen, vier mal vier Pixel des Modells, mit grauer Fuge.</summary>
    private static (byte, byte, byte, byte) WallTiles(int x, int y)
    {
        int tx = x % 8, ty = y % 8;
        if (tx == 0 || ty == 0) return Solid((170, 176, 176), 1);
        double tone = 0.98 + Hashing.Unit(12108, x / 8, y / 8, 1) * 0.04 + (tx == 1 || ty == 1 ? 0.03 : 0) - (tx == 7 || ty == 7 ? 0.04 : 0);
        return Solid((226, 232, 230), tone);
    }

    /// <summary>Bruchstein: verschieden große, rundliche Steine in hellem Mörtel; an den Rändern geht das Muster weiter.</summary>
    private static (byte, byte, byte, byte) Fieldstone(int x, int y)
    {
        const int cell = 8, across = 4;
        double best = 99, second = 99;
        int who = 0;
        for (int cy = -1; cy <= across; cy++)
        for (int cx = -1; cx <= across; cx++)
        {
            int wx = (cx + across) % across, wy = (cy + across) % across, id = wy * across + wx;
            double px = (cx + 0.2 + 0.6 * Hashing.Unit(12109, wx, wy, 1)) * cell, py = (cy + 0.2 + 0.6 * Hashing.Unit(12109, wx, wy, 2)) * cell;
            double d = System.Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py) * 1.7);
            if (d < best) (second, best, who) = (best, d, id);
            else if (d < second) second = d;
        }
        double edge = second - best;
        if (edge < 1.3) return Solid((166, 160, 148), 0.92 + Hashing.Unit(12109, x, y, 3) * 0.1);
        Rgb c = Lerp((112, 108, 102), (146, 134, 118), Hashing.Unit(12109, who, 0, 4));
        double lit = 1 + System.Math.Clamp((edge - 1.3) * 0.03, 0, 0.1) + (Hashing.Unit(12109, x, y, 5) - 0.5) * 0.09 + (Hashing.Unit(12109, x / 3, y / 3, 6) - 0.5) * 0.08;
        return Solid(c, edge < 2.2 ? lit * 0.88 : lit);
    }

    /// <summary>Feine Ziegel (acht Lagen auf den Block), Läuferverband.</summary>
    private static (byte, byte, byte, byte) Brickwork(int x, int y)
    {
        int row = y / 4, at = (x + row % 2 * 4) % 32, brick = at / 8;
        if (y % 4 == 3 || at % 8 == 7) return Solid((178, 166, 150), 0.93 + Hashing.Unit(12110, x, y, 1) * 0.1);
        double tone = 0.86 + Hashing.Unit(12110, brick, row, 2) * 0.26 + (y % 4 == 0 ? 0.05 : 0) + (Hashing.Unit(12110, x, y, 3) - 0.5) * 0.08;
        return Solid(Lerp((150, 72, 52), (168, 94, 66), Hashing.Unit(12110, brick, row, 4)), tone);
    }

    // ---------------- Zifferblätter ----------------

    private static readonly Lazy<Rgb[]>[] Faces = [.. Enumerable.Range(0, 4).Select(i => new Lazy<Rgb[]>(() => PaintFace(i)))];

    private static (byte, byte, byte, byte) ClockFace(int no, int x, int y) => Solid(Faces[no].Value[y * 32 + x], 1);

    /// <summary>Zifferblatt über die ganze Kachel, ohne Zeiger: Küchenuhr, Bahnhofsuhr, hölzerne Uhr, Standuhr.</summary>
    private static Rgb[] PaintFace(int no)
    {
        var c = new Canvas(32, 12300 + no, 32);
        (Rgb ground, Rgb ink, Rgb accent) = no switch
        {
            0 => ((246, 243, 232), (52, 66, 84), (176, 56, 46)),
            1 => ((250, 250, 248), (24, 24, 26), (24, 24, 26)),
            2 => ((232, 212, 172), (62, 38, 24), (120, 74, 40)),
            _ => ((238, 226, 190), (44, 32, 24), (168, 128, 58)),
        };
        c.Fade(0, 32, ground, ground);
        void Tick(double hour, double r0, double r1, double thick, Rgb col)
        {
            double a = hour * System.Math.PI / 6, sx = System.Math.Sin(a), sy = -System.Math.Cos(a);
            c.Line(col, thick, 16 + sx * r0, 16 + sy * r0, 16 + sx * r1, 16 + sy * r1);
        }
        if (no == 3) // Standuhr: vergoldeter Ring, dicke römische Striche
        {
            c.Oval(accent, 16, 16, 15.4, 15.4);
            c.Oval(ground, 16, 16, 14.2, 14.2);
            c.Oval(Lerp(ground, accent, 0.45), 16, 16, 6.6, 6.6);
            c.Oval(ground, 16, 16, 5.6, 5.6);
        }
        for (int m = 0; m < 60; m++) if (no != 0 && m % 5 != 0) Tick(m / 5.0, 13.1, 13.9, 0.45, ink);
        for (int h = 0; h < 12; h++)
        {
            bool quarter = h % 3 == 0;
            Tick(h, quarter ? 9.6 : no == 1 ? 10.2 : 11.2, 13.8, quarter ? 1.9 : 1.2, quarter ? accent : ink);
        }
        if (no == 0) c.Oval(accent, 16, 16, 1.6, 1.6);
        return c.Finish();
    }
}
