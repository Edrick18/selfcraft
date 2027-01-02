using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder der weiteren Böden: Sand und Kies je Gestein (<see cref="MoreSands"/>), alte Böden und Schädelbruchstein (<see cref="MoreEarth"/>).</summary>
public static partial class TextureAtlas
{
    /// <summary>
    /// Farben je Gestein in der Reihenfolge von <see cref="MoreSands.Kinds"/>: Grund, dunkle und helle Körner des Sands, wie viele davon (Anteil), dazu vier
    /// Farben der Kiesel.
    /// </summary>
    private readonly record struct Grit((int, int, int) Sand, (int, int, int) Dark, (int, int, int) Light, double Share, (int, int, int)[] Stones);

    private static readonly Grit[] Grits =
    [
        new((186, 168, 152), (92, 82, 78), (222, 206, 192), 0.13, [(168, 142, 130), (146, 130, 124), (186, 172, 160), (108, 100, 98)]), // Granit: rosa Feldspat, dunkler Glimmer
        new((196, 189, 168), (150, 142, 122), (220, 214, 196), 0.05, [(176, 170, 152), (158, 152, 136), (190, 184, 166), (140, 134, 122)]), // Kalkstein
        new((196, 160, 112), (150, 112, 74), (218, 188, 144), 0.06, [(178, 140, 96), (160, 122, 82), (190, 156, 112), (142, 106, 76)]), // Sandstein: ocker
        new((104, 107, 114), (66, 68, 76), (142, 146, 152), 0.10, [(92, 96, 104), (78, 82, 90), (112, 116, 122), (66, 70, 78)]), // Schiefer: blaugrau
        new((72, 70, 72), (42, 41, 44), (112, 108, 106), 0.10, [(66, 64, 67), (54, 53, 57), (82, 80, 82), (92, 84, 80)]), // Basalt: schwarz
        new((164, 158, 152), (88, 84, 84), (208, 202, 194), 0.16, [(150, 144, 140), (116, 112, 112), (180, 172, 164), (96, 92, 94)]), // Gneis: hell und dunkel gemischt
        new((220, 216, 210), (176, 172, 172), (238, 236, 232), 0.06, [(212, 208, 203), (194, 190, 188), (224, 220, 214), (172, 168, 170)]), // Marmor: fast weiß
        new((134, 129, 122), (84, 80, 78), (182, 176, 168), 0.13, [(124, 119, 113), (106, 102, 98), (144, 138, 130), (90, 86, 84)]), // Andesit
        new((226, 222, 206), (196, 190, 172), (240, 237, 226), 0.04, [(218, 214, 198), (204, 199, 182), (230, 226, 212), (150, 146, 138)]), // Kreide, hier und da ein Feuerstein
        new((178, 154, 124), (124, 92, 70), (206, 190, 164), 0.14, [(164, 116, 88), (150, 138, 122), (186, 158, 118), (120, 110, 106)]), // Konglomerat: bunt
        new((158, 128, 104), (120, 92, 74), (184, 156, 132), 0.05, [(146, 116, 94), (130, 100, 82), (160, 132, 110), (114, 90, 78)]), // Tonstein: braun
        new((148, 130, 108), (96, 78, 64), (190, 172, 148), 0.12, [(138, 116, 94), (112, 90, 72), (160, 142, 120), (92, 78, 68)]), // Hornstein
        new((126, 134, 122), (86, 92, 86), (178, 186, 174), 0.11, [(114, 124, 112), (96, 106, 98), (136, 144, 132), (82, 90, 84)]), // Phyllit: graugrün, glitzernd
        new((112, 120, 74), (62, 70, 48), (156, 166, 98), 0.18, [(86, 98, 66), (70, 80, 58), (112, 124, 74), (58, 64, 52)]), // Peridotit: olivgrün
        new((162, 92, 62), (112, 58, 42), (198, 136, 100), 0.10, [(152, 84, 58), (128, 66, 48), (178, 112, 80), (110, 62, 50)]), // Bauxit: ziegelrot
        new((112, 104, 88), (74, 68, 58), (142, 134, 116), 0.07, [(98, 92, 78), (84, 78, 66), (112, 105, 90), (72, 67, 58)]), // Schieferton: dunkel olivgrau
    ];

    private static Texel LocalSand(int k, double x, double y)
    {
        int kind = k / MoreSands.Looks, v = k % MoreSands.Looks;
        // der Kies aller Gesteine hat dieselben Steine, nur in anderen Farben; der Sand dieselben Rippeln
        return kind < MoreSands.Count ? SandOf(Grits[kind], 28500 + v * 7919, x, y) : GravelOf(Grits[kind - MoreSands.Count], 28600 + v * 7919, x, y);
    }

    /// <summary>Sand wie der gewöhnliche, dazu mehr oder weniger Körner in den Farben des Gesteins.</summary>
    private static Texel SandOf(in Grit g, int seed, double x, double y)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        double ripple(double a, double b) => System.Math.Sin((b + Fbm(seed, a, b, 16) * 5 + a * 0.15) * System.Math.PI / 4) * 0.5 + Fbm(seed + 2, a, b, 8) * 0.3;
        double depth = 0.55 + g.Sand.Item1 / 420.0; // auf dunklem Sand fallen Licht und Schatten kleiner aus
        double light = (Relief(ripple, x, y) * 9 + ripple(x, y) * 4 + (Hashing.Unit(seed, px, py, 5) - 0.5) * 32 + Value(seed + 9, x, y, 2) * 8 + Value(seed + 10, x, y, 4) * 6) * depth;
        double pick = Hashing.Unit(seed, px, py, 6);
        return Tone(pick < g.Share ? g.Dark : pick > 1 - g.Share * 0.8 ? g.Light : g.Sand, light);
    }

    /// <summary>Kies: Steine wie im gewöhnlichen (<see cref="GravelHi"/>), in den Farben des Gesteins.</summary>
    private static Texel GravelOf(in Grit g, int seed, double x, double y)
    {
        var (id, own, light, big) = PebbleAt(seed, x, y, 0.3);
        double grit = (Hashing.Unit(seed, (int)x, (int)y, 4) - 0.5) * 12;
        if (id < 0) return Tone(((g.Stones[3].Item1 * 2 + 40) / 4, (g.Stones[3].Item2 * 2 + 36) / 4, (g.Stones[3].Item3 * 2 + 32) / 4), grit);
        var c = own < 0.36 ? g.Stones[0] : own < 0.66 ? g.Stones[1] : own < 0.87 ? g.Stones[2] : g.Stones[3];
        double spots = big && Hashing.Unit(seed, (int)x, (int)y, 8) < g.Share * 0.7 ? -16 : 0; // Einsprenglinge in den größeren Steinen
        return Tone(c, light * (0.6 + c.Item1 / 400.0) + spots);
    }

    /// <summary>
    /// Der Kiesel an dieser Stelle: Kennzahl (−1: Fuge zwischen den Steinen), eine Zahl 0 bis 1 für seine Farbe, sein Licht und ob es ein großer ist.
    /// <paramref name="fewer"/>: Anteil der großen Steine, die fehlen.
    /// </summary>
    private static (int Id, double Own, double Light, bool Big) PebbleAt(int seed, double x, double y, double fewer)
    {
        double wx = x + Value(seed + 1, x, y, 8) * 1.5, wy = y + Value(seed + 2, x, y, 8) * 1.5;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double size = 1.9 + Hashing.Unit(seed, id, 1, 30) * 1.7;
        bool there = Hashing.Unit(seed, id, 2, 30) >= fewer, big = there && d1 <= size && d2 - d1 >= 0.9;
        if (!big)
        {
            bool shade = there && d1 < size + 1;
            (d1, d2, id, cx, cy) = Cells(seed + 5, x, y, 4);
            if (shade || d2 - d1 < 0.7) return (-1, 0, 0, false);
            (id, size, wx, wy) = (id + 1000, 2, x, y);
        }
        double own = Hashing.Unit(seed, id, 0, 30);
        return (id, own, System.Math.Clamp((cx - wx + (cy - wy)) * 13 / size, -17, 19) + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 11 + (own * 17 % 1 - 0.5) * 12, big);
    }

    // ---------------- alte Böden ----------------

    private static Texel MoreEarthTexel(int k, int v, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 28700 + v * 7919;
        return k switch
        {
            < 9 => DirtyGravel(seed, x, y, k / 3, k % 3),
            9 => DirtyGravel(seed, x, y, 3, MoreEarth.Plain),
            10 => MudGravel(seed, x, y, (84, 68, 53), (112, 98, 82), 0.42),
            11 => MudGravel(seed, x, y, (70, 73, 56), (98, 98, 80), 0.68),
            12 => StrawFloor(seed, px, py),
            13 => Trampled(seed, x, y),
            14 => BonyGround(seed, x, y),
            MoreEarth.FireClayLook => FireClayGround(seed, x, y),
            _ => SkullCobble(MoreEarth.SkullRocks[k - 15], v, px, py),
        };
    }

    /// <summary>Kies, in dessen Fugen die Erde steht: rissig getrocknet, schlicht oder voller Steine, von staubig hell bis fast schwarz.</summary>
    private static Texel DirtyGravel(int seed, double x, double y, int wet, int type)
    {
        (int, int, int) soil = wet switch { 0 => (146, 128, 106), 1 => (112, 93, 74), 2 => (82, 67, 54), _ => (56, 47, 40) };
        double light = Rough(seed + 4, x, y) * 13 + Fbm(seed + 9, x, y, 16) * 11 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 17;
        if (type == MoreEarth.Cracked)
        {
            double wx = x + Fbm(seed + 18, x, y, 8) * 2.6, wy = y + Fbm(seed + 19, x, y, 8) * 2.6;
            var (d1, d2, _, cx, cy) = Cells(seed + 20, wx, wy, 8);
            if (d2 - d1 < 0.75) return Tone(soil, light * 0.4 - 38 + wet * 6);
            light += System.Math.Clamp((cx - wx + (cy - wy)) * 2.2, -8, 9);
            if (d2 - d1 < 1.7) light += 6;
        }
        var (id, own, lit, big) = PebbleAt(seed + 30, x, y, type == MoreEarth.Stony ? 0.12 : 0.78);
        bool stone = id >= 0 && (big || own < (type == MoreEarth.Stony ? 0.5 : type == MoreEarth.Plain ? 0.2 : 0.07));
        if (!stone) return Tone(soil, light);
        // die Steine tragen den Schmutz: halb in der Farbe der Erde, nass dunkler
        double k = wet switch { 0 => 1.0, 1 => 0.84, 2 => 0.68, _ => 0.52 };
        var c = own * 7 % 1 < 0.5 ? (142, 134, 124) : own * 7 % 1 < 0.8 ? (124, 117, 110) : (150, 134, 114);
        return Rgb((c.Item1 * 0.72 + soil.Item1 * 0.28) * k + lit * 0.8, (c.Item2 * 0.72 + soil.Item2 * 0.28) * k + lit * 0.8, (c.Item3 * 0.72 + soil.Item3 * 0.28) * k + lit * 0.8);
    }

    /// <summary>Matsch, aus dem Kiesel ragen; <paramref name="deep"/>: so viele der großen Steine sind ganz versunken. In den Mulden glänzt Wasser.</summary>
    private static Texel MudGravel(int seed, double x, double y, (int, int, int) mud, (int, int, int) stone, double deep)
    {
        double h(double a, double b) => Fbm(seed + 6, a, b, 16) * 0.8 + Fbm(seed + 7, a, b, 8) * 0.4;
        double light = Relief(h, x, y) * 24 + h(x, y) * 9 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 8;
        var (id, own, lit, big) = PebbleAt(seed + 30, x, y, deep);
        if (id >= 0 && big) return Tone(own < 0.5 ? stone : (stone.Item1 - 16, stone.Item2 - 15, stone.Item3 - 13), lit * 0.75);
        double low = -h(x, y) - 0.22;
        if (low > 0) return Tone(mud, light * 0.5 + (Relief(h, x, y) > 0.06 ? 30 : -7)); // Pfütze mit Glanz am Rand
        return Tone(mud, light);
    }

    /// <summary>Gestreutes Stroh: Halme kreuz und quer in vier Lagen, darunter dunkle Erde.</summary>
    private static Texel StrawFloor(int seed, int px, int py)
    {
        for (int layer = 0; layer < 5; layer++)
        {
            const int cell = 8;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = px / cell + dx, cy = py / cell + dy, wx = Wrap(cx, TileSize / cell), wy = Wrap(cy, TileSize / cell), s = seed + layer * 37;
                for (int n = 0; n < 2; n++)
                {
                    double ox = (cx + Hashing.Unit(s, wx, wy, 20 + n)) * cell, oy = (cy + Hashing.Unit(s, wx, wy, 30 + n)) * cell, turn = Hashing.Unit(s, wx, wy, 40 + n) * System.Math.PI;
                    double vx = System.Math.Cos(turn), vy = System.Math.Sin(turn), ax = px + 0.5 - ox, ay = py + 0.5 - oy, along = ax * vx + ay * vy, across = ax * vy - ay * vx;
                    if (System.Math.Abs(along) > 4.5 + Hashing.Unit(s, wx, wy, 50 + n) * 3 || System.Math.Abs(across) > 0.72) continue;
                    double own = Hashing.Unit(s, wx, wy, 60 + n), light = (own - 0.5) * 34 - layer * 13 + (across * (vx + vy) < 0 ? 7 : -7);
                    return own > 0.85 ? Tone((158, 146, 92), light) : Tone((196, 166, 98), light);
                }
            }
        }
        return Tone((88, 70, 48), (Hashing.Unit(seed, px, py, 3) - 0.5) * 18);
    }

    /// <summary>Festgetretene Erde: glatt und staubig, mit flachen Mulden von Füßen und Hufen und ein paar eingedrückten Steinchen.</summary>
    private static Texel Trampled(int seed, double x, double y)
    {
        double light = Fbm(seed + 1, x, y, 16) * 10 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 11 + Value(seed + 2, x, y, 4) * 4;
        // Tritte: längliche Mulden, oben links im Schatten, unten rechts am Rand hell
        for (int layer = 0; layer < 2; layer++)
        {
            var (_, _, id, cx, cy) = Cells(seed + 40 + layer, x, y, 16);
            double turn = Hashing.Unit(seed + layer, id, 0, 5) * System.Math.PI, c = System.Math.Cos(turn), s = System.Math.Sin(turn), ax = x - cx, ay = y - cy;
            double r = System.Math.Sqrt(System.Math.Pow((ax * c + ay * s) / 5.2, 2) + System.Math.Pow((ax * s - ay * c) / 2.7, 2));
            if (r < 1) light += -11 + (ax + ay) * 1.5;
            else if (r < 1.3) light += ax + ay > 0 ? 8 : -3;
        }
        var (pick, depth) = Fleck(seed + 60, x, y, 0.3, 1.2);
        if (depth > 0 && pick < 0.14) return Tone((136, 124, 110), light * 0.6);
        return Tone((118, 97, 76), light);
    }

    /// <summary>Feuerton: fette, helle Erde in weichen Schlieren, von feinen Trockenrissen durchzogen, mit rostigen Tupfen vom Bauxit.</summary>
    private static Texel FireClayGround(int seed, double x, double y)
    {
        double light = System.Math.Sin((y + Fbm(seed + 1, x, y, 16) * 9) * System.Math.PI / 8) * 5 + Fbm(seed + 2, x, y, 8) * 9 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 8;
        double crack = System.Math.Abs(Fbm(seed + 3, x, y, 16));
        if (crack < 0.022) return Tone((142, 124, 102), light);
        var (pick, depth) = Fleck(seed + 60, x, y, 0.3, 1.1);
        if (depth > 0 && pick < 0.12) return Tone((168, 112, 78), light * 0.7);
        return Tone((198, 182, 154), light);
    }

    /// <summary>Knochenerde: dunkle Erde, darin Röhrenknochen mit dicken Enden, Rippenstücke und Splitter.</summary>
    private static Texel BonyGround(int seed, double x, double y)
    {
        double light = Rough(seed + 4, x, y) * 15 + Fbm(seed + 9, x, y, 16) * 10 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 16;
        double shadow = 0;
        for (int layer = 0; layer < 2; layer++)
        {
            int cell = layer == 0 ? 16 : 8;
            int gx = (int)System.Math.Floor(x / cell), gy = (int)System.Math.Floor(y / cell), period = TileSize / cell;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = gx + dx, cy = gy + dy, wx = Wrap(cx, period), wy = Wrap(cy, period), s = seed + 70 + layer * 11;
                if (Hashing.Unit(s, wx, wy, 1) > (layer == 0 ? 0.85 : 0.4)) continue;
                double ox = (cx + 0.2 + Hashing.Unit(s, wx, wy, 2) * 0.6) * cell, oy = (cy + 0.2 + Hashing.Unit(s, wx, wy, 3) * 0.6) * cell, turn = Hashing.Unit(s, wx, wy, 4) * System.Math.PI;
                double half = layer == 0 ? 4 + Hashing.Unit(s, wx, wy, 5) * 2 : 1.6 + Hashing.Unit(s, wx, wy, 5) * 1.4, vx = System.Math.Cos(turn), vy = System.Math.Sin(turn);
                double ax = x - ox, ay = y - oy, along = ax * vx + ay * vy, across = ax * vy - ay * vx;
                if (layer == 0) across += along * along * (Hashing.Unit(s, wx, wy, 6) - 0.5) * 0.09; // manche sind gebogen wie Rippen
                double end = System.Math.Abs(along) / half, wide = layer == 0 ? end > 0.74 ? 1.75 : 1.0 : 0.8;
                if (end < 1 && System.Math.Abs(across) < wide)
                {
                    double lit = across * (vx + vy) < 0 ? 12 : -14;
                    return Tone((206, 194, 164), lit + (Hashing.Unit(seed, (int)x, (int)y, 7) - 0.5) * 14 - layer * 14 - (end > 0.9 ? 12 : 0));
                }
                if (end < 1.12 && System.Math.Abs(across) < wide + 0.9) shadow = -17;
            }
        }
        return Tone((92, 73, 57), light + shadow);
    }

    // ---------------- Schädelbruchstein ----------------

    /// <summary>Bruchstein des Gesteins, in dem Schädel sitzen: im ersten Bild zwei, im zweiten einer, im dritten ein seitlich gedrehter und ein halber.</summary>
    private static Texel SkullCobble(int rock, int v, int px, int py)
    {
        (double X, double Y, double Size, double Turn)[] skulls = _moreX > 0 ? WideSkulls : v switch
        {
            0 => [(9, 10, 1, -0.12), (22.5, 22, 0.94, 0.16)],
            1 => [(16, 15, 1.12, 0.05)],
            _ => [(22, 9, 0.95, 0.5), (8.5, 22, 1.02, -0.08)],
        };
        double shade = 0;
        foreach (var (cx, cy, size, turn) in skulls)
        {
            double c = System.Math.Cos(turn), s = System.Math.Sin(turn), ox = px + 0.5 - cx, oy = py + 0.5 - cy;
            (ox, oy) = (ox - SpanX * System.Math.Round(ox / SpanX), oy - SpanY * System.Math.Round(oy / SpanY));
            double ax = ox / size, ay = oy / size, x = ax * c + ay * s, y = ay * c - ax * s;
            double dome = System.Math.Sqrt(x * x / 34 + (y + 1.4) * (y + 1.4) / 27), jaw = System.Math.Max(System.Math.Abs(x) / 3.3, System.Math.Abs(y - 4) / 3.2);
            if (dome >= 1 && jaw >= 1)
            {
                if (System.Math.Min(dome, jaw) < 1.22) shade = -34; // die dunkle Mulde um den Schädel
                continue;
            }
            double light = -(x + y) * 2.6 + (Hashing.Unit(28800 + v, px, py, 2) - 0.5) * 14 + Value(28810 + v, px + 0.5, py + 0.5, 4) * 7;
            double eye = System.Math.Min(Reach(x + 2.3, y - 0.1, 1.75, 1.6), Reach(x - 2.3, y - 0.1, 1.75, 1.6)), nose = Reach(x, y - 2.5, 0.75, 1.1);
            if (eye < 1 || nose < 1) return Tone((46, 40, 35), light * 0.3);
            if (y > 4.3 && (System.Math.Abs(y - 4.6) < 0.5 || System.Math.Abs(x * 0.9 - System.Math.Round(x * 0.9)) > 0.36)) light -= 46; // Zahnreihe
            if (dome > 0.86 && jaw > 0.86) light -= 16;
            if (y < -1.5 && System.Math.Abs(x - System.Math.Sin(y * 1.9) * 0.8 - 1.4) < 0.45) light -= 22; // Naht im Schädeldach
            return Tone((204, 193, 166), light);
        }
        var stone = CobbleTexel(rock, v, px, py);
        return shade == 0 ? stone : Rgb(stone.R + shade, stone.G + shade, stone.B + shade);

        static double Reach(double x, double y, double wide, double tall) => System.Math.Sqrt(x * x / (wide * wide) + y * y / (tall * tall));
    }
}
