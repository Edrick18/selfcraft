using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln des weiteren Zierats (<see cref="Clutter.FindTile0"/>), 32 × 32: Tücher in mehr Farben, gebleichter Walknochen, graues und geteertes Wrackholz,
/// genietetes Blech, Flüssigkeiten, Zifferblatt, Seekarte und Bauplan, Farben für Spielzeug, Erz, Saat und Felle.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly MetalLook FindSteel = new((128, 130, 130), (98, 100, 102), (126, 88, 58), 0.05), FindSilver = new((192, 194, 194), (150, 152, 156), (104, 100, 96), 0.03),
        FindBoiler = new((86, 82, 80), (66, 63, 62), (128, 78, 48), 0.16), FindCopper = new((186, 106, 72), (142, 82, 58), (96, 140, 116), 0.06);

    private static Texel? FindTexel(int tile, int px, int py)
    {
        if (!Clutter.IsFindTile(tile)) return null;
        int k = tile - BlockRegistry.TileFinds0 + Clutter.FindTile0, seed = 50000 + (tile - BlockRegistry.TileFinds0) * 41;
        double x = px + 0.5, y = py + 0.5;
        double Noise(int salt) => Hashing.Unit(seed, px, py, salt) - 0.5;
        return k switch
        {
            Clutter.TileGreenCloth => ClutterCloth(seed, px, py, x, y, (74, 98, 62)),
            Clutter.TilePurpleCloth => ClutterCloth(seed, px, py, x, y, (102, 62, 96)),
            Clutter.TileOchreCloth => ClutterCloth(seed, px, py, x, y, (178, 132, 62)),
            Clutter.TileWhiteCloth => ClutterCloth(seed, px, py, x, y, (208, 202, 186)),
            Clutter.TileBrownCloth => ClutterCloth(seed, px, py, x, y, (108, 80, 58)),
            Clutter.TileGreyCloth => ClutterCloth(seed, px, py, x, y, (112, 112, 110)),
            Clutter.TilePlaid => FindPlaid(seed, px, py, x, y),
            Clutter.TileRugRed => FindRug(seed, px, py, x, y, (138, 44, 40), (44, 56, 92)),
            Clutter.TileRugBlue => FindRug(seed, px, py, x, y, (48, 68, 108), (152, 62, 46)),
            Clutter.TileDarkLeather => Hide(seed, px, py, (72, 50, 38)),
            Clutter.TileWhaleBone => FindWhaleBone(seed, px, py, x, y),
            Clutter.TileGreyWood => FindDriftwood(seed, px, py, x, y),
            Clutter.TileTarWood => FindTar(seed, px, py, x, y),
            Clutter.TileHullPaint => FindPaint(seed, px, py, x, y),
            Clutter.TileBarnacle => FindBarnacles(seed, px, py, x, y),
            Clutter.TileRivets => FindRivets(seed, px, py, x, y),
            Clutter.TileSteel => Beaten(seed, px, py, FindSteel, 4, 0.25),
            Clutter.TileCopperBright => Beaten(seed, px, py, FindCopper, 6, 0.35),
            Clutter.TileDial => FindDial(seed, px, py, x, y),
            Clutter.TileLiquidGreen => FindLiquid(seed, px, py, x, y, (72, 130, 88)),
            Clutter.TileLiquidAmber => FindLiquid(seed, px, py, x, y, (178, 116, 40)),
            Clutter.TileLiquidBlue => FindLiquid(seed, px, py, x, y, (62, 108, 146)),
            Clutter.TileLiquidRed => FindLiquid(seed, px, py, x, y, (136, 44, 44)),
            Clutter.TileSilver => Beaten(seed, px, py, FindSilver, 6, 0.3),
            Clutter.TileVelvet => Lit((92, 26, 44), Fbm(seed + 1, x, y, 8) * 22 + Noise(2) * 9),
            Clutter.TileChart => FindChart(seed, px, py, x, y),
            Clutter.TilePlan => FindPlan(seed, px, py, x, y),
            Clutter.TileDelft => FindDelft(seed, px, py, x, y),
            Clutter.TileCream => Lit((212, 202, 180), Fbm(seed + 1, x, y, 8) * 14 + Noise(2) * 8 + (px is > 6 and < 10 ? 12 : 0)),
            Clutter.TileToyRed => FindToy(seed, px, py, x, y, (158, 58, 44)),
            Clutter.TileToyBlue => FindToy(seed, px, py, x, y, (72, 102, 134)),
            Clutter.TileToyYellow => FindToy(seed, px, py, x, y, (196, 156, 68)),
            Clutter.TileGrain => FindGrains(seed, px, py, 4, [(204, 168, 92), (188, 148, 74), (218, 188, 118)]),
            Clutter.TileSeeds => FindGrains(seed, px, py, 4, [(112, 80, 50), (178, 158, 116), (84, 66, 48), (150, 108, 60)]),
            Clutter.TileCopperOre => FindOre(seed, px, py, x, y, (118, 112, 104), (72, 148, 116), (186, 112, 66)),
            Clutter.TileIronOre => FindOre(seed, px, py, x, y, (112, 100, 92), (150, 74, 48), (104, 54, 42)),
            Clutter.TileNet => FindNet(seed, px, py, x, y),
            Clutter.TileCork => Lit((186, 146, 100), Fbm(seed + 1, x, y, 4) * 24 + (Hashing.Unit(seed, px / 2, py / 2, 3) < 0.12 ? -48 : 0) + Noise(2) * 12),
            Clutter.TileWhiteFur => FindFur(seed, px, py, x, y, (208, 200, 184), (170, 158, 138)),
            Clutter.TileRedFur => FindFur(seed, px, py, x, y, (158, 92, 48), (104, 60, 36)),
            Clutter.TileLabel => FindLabel(seed, px, py, x, y),
            Clutter.TileGem => FindGem(seed, px, py, x, y),
            Clutter.TileDamp => Lit((108, 96, 74), Fbm(seed + 1, x, y, 8) * 26 + Noise(2) * 22),
            Clutter.TileSkin => Lit((190, 158, 120), Fbm(seed + 1, x, y, 16) * 24 + Fbm(seed + 2, x, y, 4) * 10 + Noise(2) * 8),
            _ => Hide(seed, px, py, (62, 84, 66)), // Buchdeckel
        };
    }

    /// <summary>Karierter Wollstoff.</summary>
    private static Texel FindPlaid(int seed, int px, int py, double x, double y)
    {
        int a = px % 16, b = py % 16;
        bool across = a is >= 3 and <= 8, down = b is >= 3 and <= 8;
        (int, int, int) color = across && down ? (70, 44, 40) : across || down ? (122, 58, 48) : (164, 120, 78);
        var c = ClutterCloth(seed, px, py, x, y, color);
        return a == 12 || b == 12 ? RuinMix(c, (202, 186, 140), 0.5) : c;
    }

    /// <summary>Geknüpfter Teppich: Rand mit Zacken, innen Rauten.</summary>
    private static Texel FindRug(int seed, int px, int py, double x, double y, (int R, int G, int B) ground, (int R, int G, int B) figure)
    {
        int edge = System.Math.Min(System.Math.Min(px, 31 - px), System.Math.Min(py, 31 - py));
        double tuft = (Hashing.Unit(seed, px, py, 1) - 0.5) * 16 + ((px + py) % 2 == 0 ? 4 : -4) + Fbm(seed + 1, x, y, 16) * 14;
        int raute = System.Math.Abs(px % 16 - 8) + System.Math.Abs(py % 16 - 8);
        var color = edge is 0 or 1 ? figure : edge == 2 ? (208, 178, 116) : edge is 3 or 4 ? (px + py) % 4 < 2 ? (208, 178, 116) : figure
            : edge == 5 ? (208, 178, 116) : raute is 5 or 6 ? (204, 170, 104) : raute < 3 ? figure : ground;
        return Lit(color, tuft);
    }

    /// <summary>Von Sonne und Salz gebleichter Walknochen: hell, mit feinen Poren und Rissen.</summary>
    private static Texel FindWhaleBone(int seed, int px, int py, double x, double y)
    {
        var c = Lit((212, 207, 192), Fbm(seed + 1, x, y, 16) * 22 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 9);
        double age = Fbm(seed + 9, x, y, 16);
        if (age > 0.14) c = RuinMix(c, (158, 150, 124), System.Math.Min((age - 0.14) * 1.6, 0.45));
        else if (age < -0.26) c = RuinMix(c, (136, 144, 116), System.Math.Min((-age - 0.26) * 1.6, 0.35)); // Algen
        if (Hashing.Unit(seed, px, py, 3) < 0.035) return RuinMix(c, (120, 110, 90), 0.6);
        for (int i = 0; i < 3; i++)
        {
            double at = 5 + i * 10 + Hashing.Unit(seed, i, 0, 41) * 4, from = Hashing.Unit(seed, i, 0, 42) * 32, along = (x - from + 32) % 32;
            if (along < 13 && System.Math.Abs(y - at - Value(seed + 30 + i, x, 0.5, 8) * 1.6) < 0.55) return RuinMix(c, (112, 102, 84), 0.55);
        }
        return c;
    }

    /// <summary>Silbergraues, ausgewaschenes Holz mit tiefen Rillen.</summary>
    private static Texel FindDriftwood(int seed, int px, int py, double x, double y)
    {
        var c = Beam(seed, px, py, (138, 128, 114), 1.1);
        double groove = Value(seed + 5, x * 0.25, y, 2);
        if (groove < -0.45) c = RuinMix(c, (76, 68, 60), System.Math.Min((-groove - 0.45) * 1.7, 0.6));
        else if (groove > 0.5) c = RuinMix(c, (186, 180, 168), 0.35);
        double stain = Fbm(seed + 21, x, y, 16);
        return stain > 0.22 ? RuinMix(c, (92, 96, 74), System.Math.Min((stain - 0.22) * 1.5, 0.4)) : c;
    }

    /// <summary>Geteertes Holz: fast schwarz, an den Kanten graues Holz darunter.</summary>
    private static Texel FindTar(int seed, int px, int py, double x, double y)
    {
        double worn = Fbm(seed + 3, x * 0.6, y, 8);
        var c = Beam(seed, px, py, (64, 54, 48), 0.9);
        return worn > 0.24 ? RuinMix(c, (134, 122, 106), System.Math.Min((worn - 0.24) * 2.6, 0.7)) : c;
    }

    /// <summary>Verwitterte blaugrüne Bootsfarbe, unter der das Holz hervorkommt.</summary>
    private static Texel FindPaint(int seed, int px, int py, double x, double y)
    {
        double flake = Fbm(seed + 3, x * 0.7, y, 8) + Value(seed + 5, x * 0.3, y, 2) * 0.22;
        if (flake > 0.16) return Beam(seed, px, py, (136, 124, 108), 1);
        var c = Lit((74, 108, 112), Fbm(seed + 1, x, y, 16) * 22 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 14);
        return flake > 0.1 ? RuinMix(c, (48, 58, 58), 0.45) : c;
    }

    /// <summary>Seepocken und Algen auf nassem Holz oder Eisen.</summary>
    private static Texel FindBarnacles(int seed, int px, int py, double x, double y)
    {
        var c = Lit((92, 90, 70), Fbm(seed + 1, x, y, 8) * 30 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 18);
        var (d1, _, id, _, _) = Cells(seed, x, y, 4);
        if (Hashing.Unit(seed, id, 0, 5) > 0.55) return c;
        return d1 < 0.6 ? Rgb(66, 62, 52) : d1 < 1.7 ? Lit((202, 196, 174), (Hashing.Unit(seed, px, py, 6) - 0.5) * 18) : c;
    }

    /// <summary>Kesselblech: Nietreihen oben und unten, dazwischen eine senkrechte Naht.</summary>
    private static Texel FindRivets(int seed, int px, int py, double x, double y)
    {
        var c = Beaten(seed, px, py, FindBoiler, 0, 0.35);
        double run = Fbm(seed + 9, x, y * 0.3, 8);
        if (run > 0.16) c = RuinMix(c, (134, 78, 44), System.Math.Min((run - 0.16) * 2, 0.55));
        int row = py is >= 2 and <= 5 ? py - 2 : py is >= 26 and <= 29 ? py - 26 : -1, col = px % 6;
        if (row >= 0 && col < 4)
        {
            bool corner = (row is 0 or 3) && (col is 0 or 3);
            if (!corner) return RuinMix(c, row + col < 3 ? (172, 164, 156) : (38, 34, 32), row + col is 2 or 3 or 4 ? 0.3 : 0.55);
        }
        return py is 7 or 24 ? RuinMix(c, (34, 30, 28), 0.5) : c;
    }

    /// <summary>Helles Zifferblatt mit Teilstrichen im Kreis.</summary>
    private static Texel FindDial(int seed, int px, int py, double x, double y)
    {
        double dx = x - 16, dy = y - 16, r = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx) / System.Math.Tau * 24;
        var c = Lit((214, 204, 176), Fbm(seed + 1, x, y, 16) * 14 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8);
        double off = System.Math.Abs(a - System.Math.Round(a)) * r * System.Math.Tau / 24;
        bool major = ((int)System.Math.Round(a) + 24) % 3 == 0;
        if (r is > 9.5 and < 13.5 && off < (major ? 0.8 : 0.45) && (major || r > 11.3)) return RuinMix(c, (44, 34, 28), 0.85);
        return System.Math.Abs(r - 14.2) < 0.55 ? RuinMix(c, (70, 54, 40), 0.75) : c;
    }

    private static Texel FindLiquid(int seed, int px, int py, double x, double y, (int R, int G, int B) color)
    {
        double light = Fbm(seed + 1, x, y, 16) * 26 + (31 - y) * 0.5 - 8 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8;
        var c = Lit(color, light);
        return Hashing.Unit(seed, px, py, 3) < 0.02 ? RuinMix(c, (230, 238, 226), 0.55) : py < 2 ? RuinMix(c, (232, 236, 220), 0.35) : c;
    }

    /// <summary>Seekarte: Küste, Tiefenlinien, Windrose und Kurslinien.</summary>
    private static Texel FindChart(int seed, int px, int py, double x, double y)
    {
        var c = Lit((216, 202, 164), Fbm(seed + 1, x, y, 16) * 14 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8);
        double land = Fbm(seed + 3, x, y, 16) + (x - 16) / 60;
        if (land > 0.2) c = RuinMix(c, (166, 132, 80), 0.5);
        if (land is > 0.17 and <= 0.2) return RuinMix(c, (70, 52, 38), 0.8);
        if (land is > 0.06 and < 0.085) c = RuinMix(c, (92, 116, 124), 0.5);
        double dx = x - 9, dy = y - 21, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r < 5 && (System.Math.Abs(dx) < 0.6 || System.Math.Abs(dy) < 0.6 || r is > 3.2 and < 4)) return RuinMix(c, (132, 46, 40), 0.75);
        if (r >= 5 && (px + py == 30 || px - py == -12)) c = RuinMix(c, (84, 66, 50), 0.4);
        return px is 0 or 31 || py is 0 or 31 ? RuinMix(c, (118, 90, 56), 0.6) : c;
    }

    /// <summary>Bauplan: feine Linien eines Zahnrads und einer Säule auf blassem Papier.</summary>
    private static Texel FindPlan(int seed, int px, int py, double x, double y)
    {
        var c = Lit((206, 202, 180), Fbm(seed + 1, x, y, 16) * 12 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8);
        double dx = x - 11, dy = y - 12, r = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx) / System.Math.Tau * 10;
        bool tooth = System.Math.Abs(a - System.Math.Floor(a) - 0.5) < 0.25;
        bool ink = System.Math.Abs(r - (tooth ? 8.2 : 6.6)) < 0.55 || System.Math.Abs(r - 2.2) < 0.5 || r < 9.6 && (px == 11 || py == 12) && (px + py) % 3 != 0
            || px is 23 or 27 && py is > 4 and < 26 || py is 5 or 25 && px is > 21 and < 29 || py is 27 or 29 && px is > 3 and < 18 && Hashing.Unit(seed, px / 2, py, 4) < 0.7;
        return ink ? RuinMix(c, (52, 64, 92), 0.75) : c;
    }

    /// <summary>Weißes Geschirr mit blauem Rand und Ranken.</summary>
    private static Texel FindDelft(int seed, int px, int py, double x, double y)
    {
        var c = Lit((214, 214, 206), Fbm(seed + 1, x, y, 16) * 10 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 6);
        double vine = 16 + System.Math.Sin(x / 32 * System.Math.Tau * 2) * 4;
        bool blue = py is 3 or 4 or 28 || System.Math.Abs(y - vine) < 0.8 || px % 8 == 2 && py is > 18 and < 23 || px % 8 is 5 or 6 && py is 10 or 11 or 12;
        return blue ? RuinMix(c, (52, 78, 134), Hashing.Unit(seed, px, py, 5) < 0.15 ? 0.45 : 0.85) : c;
    }

    /// <summary>Bemaltes Holz, die Farbe abgegriffen.</summary>
    private static Texel FindToy(int seed, int px, int py, double x, double y, (int R, int G, int B) color)
    {
        double worn = Fbm(seed + 3, x, y, 8);
        if (worn > 0.34) return Beam(seed, px, py, (178, 146, 104), 0.7);
        return Lit(color, Fbm(seed + 1, x, y, 16) * 16 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 12);
    }

    private static Texel FindGrains(int seed, int px, int py, int size, (int R, int G, int B)[] kinds)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, px + 0.5, py + 0.5, size);
        var color = kinds[(int)(Hashing.Unit(seed, id, 0, 1) * kinds.Length)];
        return d2 - d1 < 0.55 ? Lit(color, -56) : Lit(color, 16 - d1 * 9 - (py + 0.5 - cy) * 5 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 10);
    }

    /// <summary>Taubes Gestein mit Erzadern in zwei Farben.</summary>
    private static Texel FindOre(int seed, int px, int py, double x, double y, (int R, int G, int B) rock, (double, double, double) a, (double, double, double) b)
    {
        var c = Lit(rock, Fbm(seed + 1, x, y, 8) * 34 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 20);
        double vein = Fbm(seed + 5, x, y, 8);
        return vein > 0.16 ? RuinMix(c, b, 0.75) : vein is < -0.12 and > -0.34 ? RuinMix(c, a, 0.7) : c;
    }

    /// <summary>Zusammengeknülltes Netz: helle Schnüre über Kreuz auf dunklem Grund.</summary>
    private static Texel FindNet(int seed, int px, int py, double x, double y)
    {
        double wx = x + Value(seed + 2, x, y, 8) * 2.4, wy = y + Value(seed + 3, x, y, 8) * 2.4;
        double a = Mod(wx + wy, 6.4), b = Mod(wx - wy, 6.4);
        double noise = (Hashing.Unit(seed, px, py, 4) - 0.5) * 20;
        return a < 1.4 && b < 1.4 ? Lit((186, 168, 126), noise) : a < 1.1 || b < 1.1 ? Lit((160, 142, 104), noise) : Lit((74, 70, 54), noise);

        static double Mod(double v, double m) => v - System.Math.Floor(v / m) * m;
    }

    private static Texel FindFur(int seed, int px, int py, double x, double y, (int R, int G, int B) light, (double, double, double) dark)
    {
        var c = Lit(light, Fbm(seed + 1, x, y, 16) * 26 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 18);
        int strand = Wrap(py + (int)(Hashing.Unit(seed, px, 0, 3) * 7), 32) % 7;
        return strand == 0 ? RuinMix(c, dark, 0.75) : strand == 1 ? RuinMix(c, dark, 0.3) : c;
    }

    /// <summary>Beschriftetes Schildchen.</summary>
    private static Texel FindLabel(int seed, int px, int py, double x, double y)
    {
        var c = Lit((222, 210, 176), Fbm(seed + 1, x, y, 8) * 12 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 8);
        if (px is 1 or 30 || py is 1 or 30) return RuinMix(c, (96, 66, 44), 0.6);
        return py is 9 or 10 or 17 or 18 or 24 && px is > 5 and < 27 && Hashing.Unit(seed, px / 3, py / 4, 3) < 0.75 ? RuinMix(c, (54, 40, 34), 0.75) : c;
    }

    /// <summary>Bunte geschliffene Steine.</summary>
    private static Texel FindGem(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, x, y, 8);
        (int R, int G, int B)[] kinds = [(158, 34, 50), (44, 118, 84), (52, 76, 154), (132, 70, 142)];
        double facet = (x - cx > 0 ? -18 : 16) + (y - cy > 0 ? -20 : 18);
        return d2 - d1 < 0.8 ? Rgb(214, 172, 80) : Lit(kinds[(int)(Hashing.Unit(seed, id, 0, 1) * kinds.Length)], facet + (d1 < 1 ? 34 : 0));
    }
}
