using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln des Ruinen-Zierats (<see cref="Clutter"/>), 32 × 32: die Werkstoffe, aus denen die Stücke gebaut sind. Holz ist längs der Zeile gemalt und wird von
/// den Modellen mit <see cref="ModelBox.Grain"/> gedreht; Tuch hat senkrechte Falten, die Streifen der Vordächer laufen senkrecht.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly MetalLook ClutterRust = new((128, 76, 46), (88, 56, 42), (176, 96, 46), 0.3),
        ClutterIron = new((76, 74, 74), (58, 56, 57), (108, 76, 56), 0.08), ClutterBrass = new((166, 134, 66), (122, 100, 56), (84, 120, 96), 0.12),
        ClutterGold = new((214, 172, 70), (168, 128, 52), (128, 96, 46), 0.04), ClutterCopper = new((162, 96, 66), (118, 82, 64), (74, 140, 118), 0.3);

    private static Texel ClutterTexel(int k, int px, int py)
    {
        int seed = 34000 + k * 37;
        double x = px + 0.5, y = py + 0.5;
        return k switch
        {
            Clutter.TileOak => ClutterWood(seed, px, py, x, y, (128, 96, 64), 1),
            Clutter.TileButt => Butt(seed, px, py, (150, 112, 74), 15.5, 15.5),
            Clutter.TilePale => ClutterWood(seed, px, py, x, y, (176, 143, 100), 0.85),
            Clutter.TileDark => ClutterWood(seed, px, py, x, y, (88, 58, 40), 0.9),
            Clutter.TileIron => Beaten(seed, px, py, ClutterIron, 0, 0.55),
            Clutter.TileRust => RuinMix(Casting(seed, px, py, ClutterRust), (70, 42, 30), System.Math.Clamp(Fbm(seed + 9, x, y, 8) * 1.4 - 0.25, 0, 0.55)),
            Clutter.TileBrass => Beaten(seed, px, py, ClutterBrass, 6, 0.4),
            Clutter.TileGold => Beaten(seed, px, py, ClutterGold, 10, 0.3),
            Clutter.TileCopper => ClutterPatina(seed, px, py, x, y),
            Clutter.TileTerra => ClutterClay(seed, px, py, x, y, (164, 100, 68)),
            Clutter.TileGlaze => ClutterGlaze(seed, px, py, x, y),
            Clutter.TilePainted => ClutterPainted(seed, px, py, x, y),
            Clutter.TileStone => ClutterStoneFace(seed, px, py, x, y),
            Clutter.TileCarved => ClutterCarved(seed, px, py, x, y),
            Clutter.TileSlab => ClutterTablet(seed, px, py, x, y),
            Clutter.TileRed => ClutterCloth(seed, px, py, x, y, (146, 52, 44)),
            Clutter.TileBlue => ClutterCloth(seed, px, py, x, y, (58, 76, 122)),
            Clutter.TileCanvas => ClutterCloth(seed, px, py, x, y, (174, 160, 128)),
            Clutter.TileStripeRed => ClutterCloth(seed, px, py, x, y, px % 10 < 5 ? (156, 54, 44) : (204, 190, 160)),
            Clutter.TileStripeBlue => ClutterCloth(seed, px, py, x, y, px % 10 < 5 ? (58, 80, 130) : (204, 190, 160)),
            Clutter.TileStraw => ClutterStrawTexel(seed, px, py),
            Clutter.TileFur => ClutterFurTexel(seed, px, py, x, y),
            Clutter.TileLeather => Hide(seed, px, py, (112, 72, 46)),
            Clutter.TileSpines => ClutterBookSpines(seed, px, py),
            Clutter.TilePaper => ClutterPage(seed, px, py, x, y),
            Clutter.TileBone => ClutterBoneTexel(seed, px, py, x, y),
            Clutter.TileRope => ClutterRopeTexel(seed, px, py),
            Clutter.TileGlass => ClutterGlassTexel(seed, px, py, x, y),
            Clutter.TileGlow => ClutterGlowTexel(seed, px, py, x, y),
            Clutter.TileGlobe => ClutterMapTexel(seed, px, py, x, y),
            Clutter.TileRubble => ClutterRubbleTexel(seed, px, py, x, y),
            Clutter.TileBrick => ClutterBrickTexel(seed, px, py, x, y),
            Clutter.TileAsh => ClutterAshTexel(seed, px, py, x, y),
            Clutter.TileEmber => ClutterEmberTexel(seed, px, py, x, y),
            Clutter.TileGreens => ClutterGreensTexel(seed, px, py, x, y),
            _ => ClutterFruitTexel(seed, px, py, x, y),
        };
    }

    /// <summary>Altes Holz: die Faser längs, dazu Flecken vom Wetter und feine dunkle Risse.</summary>
    private static Texel ClutterWood(int seed, int px, int py, double x, double y, (int R, int G, int B) color, double figure)
    {
        var c = Beam(seed, px, py, color, figure);
        double stain = Fbm(seed + 21, x, y, 16);
        if (stain > 0.14) c = RuinMix(c, (62, 50, 40), System.Math.Min((stain - 0.14) * 1.5, 0.45));
        else if (stain < -0.24) c = RuinMix(c, (170, 160, 140), System.Math.Min((-stain - 0.24) * 1.3, 0.3));
        for (int i = 0; i < 2; i++)
        {
            double at = 7 + i * 15 + Hashing.Unit(seed, i, 0, 41) * 6, from = Hashing.Unit(seed, i, 0, 42) * 32, len = 8 + Hashing.Unit(seed, i, 0, 43) * 12;
            double along = (x - from + 32) % 32;
            if (along < len && System.Math.Abs(y - at - Value(seed + 30 + i, x, 0.5, 8)) < 0.6 * System.Math.Min(1, System.Math.Min(along, len - along) / 3))
                return RuinMix(c, (30, 20, 14), 0.75);
        }
        return c;
    }

    private static Texel ClutterPatina(int seed, int px, int py, double x, double y)
    {
        var c = Beaten(seed, px, py, ClutterCopper, 0, 0.5);
        double green = Fbm(seed + 31, x, y, 8);
        return green > 0.02 ? RuinMix(c, (90, 152, 126), System.Math.Min((green - 0.02) * 2.4, 0.75)) : c;
    }

    /// <summary>Gebrannter Ton: körnig, mit Drehrillen.</summary>
    private static Texel ClutterClay(int seed, int px, int py, double x, double y, (int R, int G, int B) color)
    {
        double light = Fbm(seed + 1, x, y, 16) * 20 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 20 + (py % 6 == 0 ? -13 : py % 6 == 1 ? 9 : 0);
        var c = Lit(color, light);
        return Hashing.Unit(seed, px, py, 4) < 0.025 ? RuinMix(c, (230, 196, 160), 0.5) : c;
    }

    /// <summary>Glasur: dunkles Grün, das nach unten in braunen Zungen läuft, mit hellem Glanz.</summary>
    private static Texel ClutterGlaze(int seed, int px, int py, double x, double y)
    {
        double run = Value(seed + 3, x, 0.5, 4) * 6 + Value(seed + 4, x, 0.5, 2) * 3;
        var c = y > 21 + run ? ClutterClay(seed, px, py, x, y, (150, 104, 72)) : Lit((72, 104, 74), Fbm(seed + 1, x, y, 8) * 26 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 12);
        if (y > 19 + run && y <= 21 + run) c = RuinMix(c, (96, 72, 40), 0.7);
        return x is > 6 and < 9 && y < 15 ? RuinMix(c, (206, 226, 196), 0.45 - System.Math.Abs(x - 7.5) * 0.2) : c;
    }

    /// <summary>Bemalter Ton: zwei schwarze Bänder, dazwischen ein Zickzack und Punkte.</summary>
    private static Texel ClutterPainted(int seed, int px, int py, double x, double y)
    {
        var c = ClutterClay(seed, px, py, x, y, (176, 108, 70));
        bool band = py is 6 or 7 or 8 or 23 or 24 or 25;
        int zig = System.Math.Abs(px % 8 - 4);
        bool wave = py is >= 12 and <= 19 && System.Math.Abs(py - 13 - zig) <= 1;
        bool dot = py is 3 or 28 && px % 5 is 1 or 2;
        return band || wave || dot ? RuinMix(c, (40, 28, 24), Hashing.Unit(seed, px, py, 7) < 0.12 ? 0.3 : 0.85) : c;
    }

    private static Texel ClutterStoneFace(int seed, int px, int py, double x, double y)
    {
        double light = Fbm(seed + 1, x, y, 16) * 24 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 18;
        var c = Lit((142, 138, 128), light);
        double lichen = Fbm(seed + 25, x, y, 8);
        if (lichen > 0.32) c = RuinMix(c, Hashing.Unit(seed, px, py, 3) < 0.4 ? (112, 124, 80) : (164, 170, 130), 0.6);
        var (d1, d2, _, _, _) = Cells(seed + 6, x, y, 16);
        return d2 - d1 < 0.6 && Fbm(seed + 7, x, y, 8) > 0 ? RuinMix(c, (70, 66, 60), 0.6) : c;
    }

    /// <summary>Stein mit eingehauenen Zeilen: kurze Striche und Winkel, jeder mit heller Unterkante.</summary>
    private static Texel ClutterCarved(int seed, int px, int py, double x, double y)
    {
        var c = ClutterStoneFace(seed, px, py, x, y);
        if (px is 2 or 29 && py is > 2 and < 29 || py is 2 or 29 && px is > 2 and < 29) return RuinMix(c, (70, 66, 58), 0.65);
        if (px is < 5 or > 26 || py is < 5 or > 26) return c;
        bool Cut(int ax, int ay)
        {
            int row = (ay - 5) / 6, col = (ax - 5) / 4, ry = (ay - 5) % 6, rx = (ax - 5) % 4;
            if (ry > 3 || rx > 2) return false;
            int shape = (int)(Hashing.Unit(seed, col, row, 8) * 5);
            return shape switch { 0 => rx == 1, 1 => ry == 0 || rx == 0, 2 => ry == rx + 1, 3 => ry == 2 || rx == 2, _ => ry == 0 || ry == 3 };
        }
        return Cut(px, py) ? RuinMix(c, (64, 60, 52), 0.75) : Cut(px, py - 1) ? RuinMix(c, (200, 196, 182), 0.5) : c;
    }

    /// <summary>Tontafel mit Keilschrift: Reihen kleiner dreieckiger Eindrücke.</summary>
    private static Texel ClutterTablet(int seed, int px, int py, double x, double y)
    {
        var c = ClutterClay(seed, px, py, x, y, (184, 152, 110));
        int rx = px % 4, ry = py % 5;
        if (px is < 3 or > 28 || py is < 3 or > 28 || Hashing.Unit(seed, px / 4, py / 5, 9) < 0.18) return c;
        bool turned = Hashing.Unit(seed, px / 4, py / 5, 10) < 0.45;
        bool wedge = turned ? rx == 1 && ry is 1 or 2 or 3 || rx == 2 && ry == 1 : ry == 1 && rx is 0 or 1 or 2 || ry == 2 && rx == 1;
        return wedge ? RuinMix(c, (96, 70, 46), 0.75) : ry == 4 ? RuinMix(c, (130, 104, 72), 0.35) : c;
    }

    /// <summary>Tuch mit senkrechten Falten, Gewebe und Stockflecken.</summary>
    private static Texel ClutterCloth(int seed, int px, int py, double x, double y, (int R, int G, int B) color)
    {
        double fold = System.Math.Sin((x + Value(seed + 2, 0.5, y, 16) * 2) / 32 * System.Math.Tau * 3) * 13;
        double weave = ((px + py) % 2 == 0 ? 5 : -5) + (Hashing.Unit(seed, px, py, 2) - 0.5) * 14;
        var c = Lit(color, fold + weave + Fbm(seed + 1, x, y, 8) * 10);
        double stain = Fbm(seed + 21, x, y, 16);
        return stain > 0.2 ? RuinMix(c, (104, 90, 66), System.Math.Min((stain - 0.2) * 1.8, 0.55)) : c;
    }

    private static Texel ClutterStrawTexel(int seed, int px, int py)
    {
        var c = Lit((150, 122, 62), (Hashing.Unit(seed, px, py, 1) - 0.5) * 26);
        for (int layer = 0; layer < 2; layer++)
        {
            int slant = layer == 0 ? (px + py * 2) : (px * 2 - py + 64);
            int line = Wrap(slant, 64) / 5, along = layer == 0 ? px : py;
            if (Wrap(slant, 64) % 5 < 2 && Hashing.Unit(seed + layer, line, (along + line * 7) / 11, 3) < 0.65)
                c = Lit(Hashing.Unit(seed + layer, line, 0, 4) < 0.4 ? (214, 184, 100) : (184, 154, 78), (Wrap(slant, 64) % 5 == 0 ? 14 : -12) + (Hashing.Unit(seed, px, py, 5) - 0.5) * 18);
        }
        return c;
    }

    private static Texel ClutterFurTexel(int seed, int px, int py, double x, double y)
    {
        double patch = Fbm(seed + 1, x, y, 16);
        var c = Lit(patch > 0.1 ? (86, 62, 46) : patch < -0.18 ? (176, 156, 128) : (128, 100, 74), (Hashing.Unit(seed, px, py, 2) - 0.5) * 22);
        int strand = Wrap(py + (int)(Hashing.Unit(seed, px, 0, 3) * 7), 32) % 7;
        return strand == 0 ? Lit((60, 44, 32), 0) : strand == 1 ? RuinMix(c, (208, 190, 160), 0.3) : c;
    }

    private static Texel ClutterBookSpines(int seed, int px, int py)
    {
        // Bücher verschiedener Breite nebeneinander, jedes mit Bünden und Goldzeile
        int at = 0, book = 0;
        while (true)
        {
            int wide = 3 + (int)(Hashing.Unit(seed, book, 0, 1) * 4);
            if (px < at + wide || at + wide >= 32) break;
            at += wide;
            book++;
        }
        (int R, int G, int B)[] leathers = [(118, 44, 36), (52, 72, 52), (44, 56, 92), (110, 80, 46), (70, 46, 34), (92, 36, 56), (142, 112, 70)];
        var color = leathers[(int)(Hashing.Unit(seed, book, 0, 2) * leathers.Length)];
        int inside = px - at;
        var c = Lit(color, (inside == 0 ? -34 : inside == 1 ? 12 : 0) + (Hashing.Unit(seed, px, py, 3) - 0.5) * 18);
        if (py is 4 or 5 or 26 or 27) c = RuinMix(c, (30, 20, 16), py is 4 or 26 ? 0.55 : 0.2);
        if (py is 9 or 13 && inside > 0 && Hashing.Unit(seed, book, py, 4) < 0.6) c = RuinMix(c, (206, 170, 84), 0.7);
        return c;
    }

    /// <summary>Vergilbtes Pergament mit Zeilen verblasster Schrift.</summary>
    private static Texel ClutterPage(int seed, int px, int py, double x, double y)
    {
        var c = Lit((214, 196, 154), Fbm(seed + 1, x, y, 16) * 16 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 10);
        double stain = Fbm(seed + 9, x, y, 16);
        if (stain > 0.2) c = RuinMix(c, (158, 122, 76), System.Math.Min((stain - 0.2) * 1.7, 0.6));
        bool ink = py % 4 == 2 && px is > 3 and < 28 && px != 15 && px != 16 && Hashing.Unit(seed, px / 3, py, 3) < 0.8 && Hashing.Unit(seed, px, py, 4) < 0.75;
        return ink ? RuinMix(c, (62, 44, 34), 0.72) : c;
    }

    private static Texel ClutterBoneTexel(int seed, int px, int py, double x, double y)
    {
        var c = Lit((204, 194, 168), Fbm(seed + 1, x, y, 8) * 24 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 14);
        if (Hashing.Unit(seed, px, py, 3) < 0.03) return RuinMix(c, (96, 82, 62), 0.6);
        double age = Fbm(seed + 9, x, y, 16);
        return age > 0.12 ? RuinMix(c, (140, 116, 82), System.Math.Min((age - 0.12) * 1.5, 0.5)) : c;
    }

    private static Texel ClutterRopeTexel(int seed, int px, int py)
    {
        int t = Wrap(px + py, 32) % 6;
        var c = Lit((172, 142, 96), (t == 0 ? -38 : t == 1 ? -12 : t == 3 ? 18 : 2) + (Hashing.Unit(seed, px, py, 2) - 0.5) * 22);
        return c;
    }

    private static Texel ClutterGlassTexel(int seed, int px, int py, double x, double y)
    {
        var c = Lit((132, 164, 154), Fbm(seed + 1, x, y, 8) * 20 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8);
        int d = Wrap(px + py, 32);
        if (d is 9 or 10 or 11 || d == 15) c = RuinMix(c, (226, 240, 232), d == 10 ? 0.75 : 0.45);
        return Fbm(seed + 9, x, y, 8) > 0.3 ? RuinMix(c, (116, 112, 88), 0.4) : c; // Staub
    }

    /// <summary>Erleuchtetes Laternenglas: warm, in der Mitte heller.</summary>
    private static Texel ClutterGlowTexel(int seed, int px, int py, double x, double y)
    {
        double r = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16)) / 20;
        var c = Rgb(255, 214 - r * 70, 120 - r * 66);
        return Hashing.Unit(seed, px, py, 2) < 0.08 ? RuinMix(c, (255, 244, 190), 0.6) : c;
    }

    /// <summary>Alte Weltkarte auf der Kugel: blasses Meer, bräunlich-grüne Länder und Gradnetz.</summary>
    private static Texel ClutterMapTexel(int seed, int px, int py, double x, double y)
    {
        double land = Fbm(seed + 1, x, y, 16) + Fbm(seed + 5, x, y, 8) * 0.4;
        var c = land > 0.12 ? Lit(land > 0.34 ? (138, 110, 66) : (120, 130, 76), (Hashing.Unit(seed, px, py, 2) - 0.5) * 22)
            : Lit((132, 154, 148), (Hashing.Unit(seed, px, py, 2) - 0.5) * 14);
        if (land is > 0.08 and <= 0.12) c = RuinMix(c, (78, 60, 40), 0.7);
        return px % 8 == 0 || py % 8 == 0 ? RuinMix(c, (84, 66, 46), 0.4) : c;
    }

    private static Texel ClutterRubbleTexel(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
        double light = (Hashing.Unit(seed, id, 0, 1) - 0.5) * 48 - (x - cx + y - cy) * 3.4 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 22;
        var c = Lit((132, 126, 116), light);
        return d2 - d1 < 1.1 ? Rgb(62, 56, 50) : c;
    }

    private static Texel ClutterBrickTexel(int seed, int px, int py, double x, double y)
    {
        int row = py / 8, col = (px + (row % 2) * 8) / 16;
        bool mortar = py % 8 == 7 || (px + (row % 2) * 8) % 16 == 15;
        var c = mortar ? Lit((150, 140, 124), (Hashing.Unit(seed, px, py, 1) - 0.5) * 24)
            : Lit((156, 84, 58), (Hashing.Unit(seed, col, row, 2) - 0.5) * 36 + (Hashing.Unit(seed, px, py, 3) - 0.5) * 22 + (py % 8 == 0 ? 14 : 0));
        return Fbm(seed + 9, x, y, 4) > 0.42 ? RuinMix(c, (188, 160, 140), 0.45) : c;
    }

    private static Texel ClutterAshTexel(int seed, int px, int py, double x, double y)
    {
        var c = Lit((112, 108, 102), Fbm(seed + 1, x, y, 8) * 40 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 36);
        return Fbm(seed + 9, x, y, 4) > 0.3 ? RuinMix(c, (30, 26, 24), 0.75) : c;
    }

    private static Texel ClutterEmberTexel(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, _, _) = Cells(seed, x, y, 8);
        var c = d2 - d1 < 1.6 ? Rgb(255, 150 + Hashing.Unit(seed, px, py, 1) * 60, 40)
            : Hashing.Unit(seed, id, 0, 2) < 0.4 ? Rgb(190, 70, 24) : Rgb(56, 36, 30);
        return Hashing.Unit(seed, px, py, 3) < 0.05 ? Rgb(255, 222, 130) : c;
    }

    /// <summary>Welkes Gemüse: Kohlblätter, dazwischen Rüben und Möhren.</summary>
    private static Texel ClutterGreensTexel(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
        (int R, int G, int B)[] kinds = [(106, 132, 62), (134, 150, 74), (190, 106, 44), (108, 128, 60), (176, 160, 120), (130, 74, 94)];
        var color = kinds[(int)(Hashing.Unit(seed, id, 0, 1) * kinds.Length)];
        double light = 14 - d1 * 9 - (y - cy) * 3 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 22;
        if (System.Math.Abs(x - cx) < 0.6 && y < cy) light += 16; // Blattrippe
        return d2 - d1 < 0.9 ? Rgb(48, 42, 24) : Lit(color, light);
    }

    private static Texel ClutterFruitTexel(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
        (int R, int G, int B)[] kinds = [(166, 50, 36), (196, 142, 50), (134, 40, 42), (150, 130, 54)];
        var color = kinds[(int)(Hashing.Unit(seed, id, 0, 1) * kinds.Length)];
        double light = 20 - d1 * 11 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 16;
        if ((x - cx + 1.4) * (x - cx + 1.4) + (y - cy + 1.4) * (y - cy + 1.4) < 1.2) light += 46;
        return d2 - d1 < 1.1 ? Rgb(44, 30, 20) : Lit(color, light);
    }
}
