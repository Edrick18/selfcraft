using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Rgb3 = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Wasserwelt (<see cref="Waterlife"/>): Kräuter und Algen als Flächen mit Lücken, dazu Schalen, Schwamm, Korallen und nasses Holz. Alles matt
/// und eher dunkel, das Wasser darüber nimmt ohnehin Farbe weg. Hohe Pflanzen gehen oben und unten ohne Naht ineinander über.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Farben der Korallen, je Wuchs drei (<see cref="Waterlife.CoralColors"/>).</summary>
    private static readonly Rgb3[] CoralColor =
    [
        (170, 138, 86), (166, 116, 108), (112, 123, 138), // Geweih: ocker, altrosa, graublau
        (120, 121, 76), (134, 84, 67), (170, 151, 114),   // Hirn: oliv, braunrot, sandfarben
        (112, 84, 118), (148, 82, 55), (166, 142, 78),    // Fächer: violett, rostrot, gelb
        (120, 91, 64), (109, 122, 100), (154, 110, 102),  // Teller: braun, graugrün, altrosa
    ];

    private static Texel? WaterlifeTexel(int k, int x, int y) => k switch
    {
        Waterlife.TilePondweed => PondweedStem(x, y, false),
        Waterlife.TilePondweedTip => PondweedStem(x, y, true),
        Waterlife.TileHornwort => NeedleStem(x, y),
        Waterlife.TileWaterweed => WeedTuft(k, x, y, (66, 100, 54), 5, 3.4, 3, 1),
        Waterlife.TileStonewort => WeedTuft(k, x, y, (106, 120, 80), 7, 2.8, 5, -1),
        Waterlife.TileEelgrass => Ribbons(k, x, y, (92, 122, 64), 7, 1.25, 0.3),
        Waterlife.TileWrack => Branched(WrackTwigs, k, x, y, (104, 88, 44), true),
        Waterlife.TileKelp => KelpFronds(x, y, false),
        Waterlife.TileKelpTip => KelpFronds(x, y, true),
        Waterlife.TileKelpStem => Streaked(k, x, y, (124, 106, 58), 22),
        Waterlife.TileRedAlgae => Branched(RedTwigs, k, x, y, (116, 50, 54), false),
        Waterlife.TileSponge => Pitted(k, x, y, (164, 138, 84), 0.17),
        Waterlife.TileSpongeInside => Pitted(k, x, y, (70, 56, 38), 0.1),
        Waterlife.TileAnemone => Tentacles(x, y),
        Waterlife.TileAnemoneFoot => Streaked(k, x, y, (128, 90, 74), 16),
        Waterlife.TileMussel => Shell(k, x, y, (44, 49, 62), (84, 90, 104)),
        Waterlife.TileRiverMussel => Shell(k, x, y, (92, 85, 54), (134, 124, 88)),
        Waterlife.TileSnail => SnailHouse(x, y),
        Waterlife.TileStarfish => Pitted(k, x, y, (156, 90, 56), -0.16),
        Waterlife.TileUrchin => Pitted(k, x, y, (92, 62, 78), 0.12),
        Waterlife.TileUrchinSpines => Spines(x, y),
        Waterlife.TileSunkenWood => SunkenWood(x, y),
        Waterlife.TileCrowfoot => FloatingThreads(x, y),
        Waterlife.TileCrowfootBloom => Pitted(k, x, y, (224, 221, 204), 0.06),
        Waterlife.TileRiverGrass => Ribbons(k, x, y, (86, 120, 58), 8, 1.5, 0.12),
        Waterlife.TileWaterMoss => MossShoots(x, y),
        Waterlife.TileMossStone => MossStone(x, y),
        Waterlife.TileCrab => Pitted(k, x, y, (112, 92, 60), 0.14),
        Waterlife.TileCrabCooked => Pitted(k, x, y, (168, 78, 48), -0.12),
        Waterlife.TileMusselMeat => Streaked(k, x, y, (196, 158, 112), 24),
        Waterlife.TileMusselCooked => Streaked(k, x, y, (178, 118, 62), 34),
        Waterlife.TileKelpDry => Streaked(k, y, x, (62, 62, 38), 26),
        Waterlife.TileFrogMeat => Streaked(k, x, y, (206, 168, 150), 18),
        Waterlife.TileFrogFried => Streaked(k, x, y, (164, 106, 58), 36),
        Waterlife.TileJelly => Pitted(k, x, y, (158, 168, 174), 0.05),
        >= Waterlife.TileCoral0 and < Waterlife.TileSurfaceEnd => CoralTexel(k, (CoralForm)((k - Waterlife.TileCoral0) / Waterlife.CoralColors), x, y),
        _ => LaterWaterTexel(k, x, y),
    };

    /// <summary>Farbe, um <paramref name="v"/> heller oder dunkler; Blau geht weniger mit, damit Grün und Braun warm bleiben.</summary>
    private static Texel WaterTone(Rgb3 c, double v) => Rgb(c.R + v, c.G + v, c.B + v * 0.75);

    private static double WaterGrit(int k, int x, int y, double spread) => (Hashing.Unit(6400 + k, x, y, 2) - 0.5) * spread;

    // ---------------- Kräuter ----------------

    /// <summary>
    /// Laichkraut: ein Stängel mit länglichen Blättern abwechselnd links und rechts, schräg nach oben. Die Spitze hat zur Oberkante hin kürzere Blätter.
    /// </summary>
    private static Texel PondweedStem(int x, int y, bool tip)
    {
        double px = x + 0.5, py = y + 0.5, best = -1, shade = 0;
        double Stem(double at) => 16 + 1.6 * System.Math.Sin(at * System.Math.Tau / TileSize);
        for (int i = -1; i <= 4; i++)
        {
            double at = i * 8 + 6, side = (i & 1) == 0 ? 1 : -1, size = tip ? System.Math.Clamp(at / 24, 0.35, 1) : 1;
            if (tip && at < 10) continue;
            double dx = (px - Stem(at)) * side, dy = at - py, length = 13.5 * size, wide = 2.5 * size;
            double along = dx * 0.8 + dy * 0.6, across = dy * 0.8 - dx * 0.6;
            if (along < 0 || along > length) continue;
            double half = wide * System.Math.Sin(System.Math.PI * System.Math.Pow(along / length, 0.8)) + 0.35;
            if (System.Math.Abs(across) > half) continue;
            best = 1;
            shade = (System.Math.Abs(across) < 0.5 ? 16 : 0) - 14 * System.Math.Abs(across) / half + 10 * along / length + (i & 1) * 6;
        }
        // die Spitze: ein junges, aufrechtes Blatt statt eines stumpfen Stiels
        double up = (12 - py) / 11.5, bud = up is > 0 and < 1 ? 2.1 * System.Math.Sin(System.Math.PI * System.Math.Pow(up, 0.75)) + 0.3 : 0;
        if (tip && best < 0 && System.Math.Abs(px - Stem(py)) < bud)
        {
            best = 1;
            shade = System.Math.Abs(px - Stem(py)) < 0.5 ? 18 : 8 + 8 * up;
        }
        bool stem = System.Math.Abs(px - Stem(py)) < 0.85 && (!tip || y > 9);
        if (best < 0 && !stem) return Clear;
        return WaterTone(stem && best < 0 ? (112, 104, 62) : (88, 104, 52), shade + WaterGrit(1, x, y, 12));
    }

    /// <summary>Hornblatt: dichte Quirle feiner, gegabelter Nadeln um den Stängel, wie eine Flaschenbürste.</summary>
    private static Texel NeedleStem(int x, int y)
    {
        double dx = System.Math.Abs(x + 0.5 - 16 - 1.2 * System.Math.Sin((y + 0.5) * System.Math.Tau / TileSize));
        int whorl = (int)System.Math.Floor((y + dx * 0.55) / 4) & 7;
        double length = 8.5 + 4 * Hashing.Unit(6421, whorl, 0, 0), step = (y + dx * 0.55) % 4;
        bool needle = dx < length && step < (dx < 3 ? 2.6 : 1.5) && Hashing.Unit(6422, x, y, 0) > 0.1 + 0.3 * dx / length;
        if (!needle && dx > 0.9) return Clear;
        return WaterTone((56, 86, 50), 16 * dx / length - 8 + WaterGrit(2, x, y, 18));
    }

    /// <summary>
    /// Büschel aus <paramref name="stems"/> Stängeln mit kurzen Blättchen oder Ästchen bis <paramref name="reach"/> Bildpunkte, alle
    /// <paramref name="every"/> eines; <paramref name="up"/> −1: sie zeigen nach oben, 1: nach unten.
    /// </summary>
    private static Texel WeedTuft(int k, int x, int y, Rgb3 c, int stems, double reach, int every, int up)
    {
        double px = x + 0.5, py = y + 0.5;
        for (int i = 0; i < stems; i++)
        {
            double u = Hashing.Unit(6430 + k, i, 0, 0), high = 13 + 18 * Hashing.Unit(6430 + k, i, 1, 0), rise = TileSize - py;
            if (rise > high) continue;
            double root = (i + 0.5) * TileSize / stems, at = root + (u - 0.5) * 8 * rise / TileSize + 1.1 * System.Math.Sin(rise * 0.35 + u * 9), dx = System.Math.Abs(px - at);
            double wide = reach * System.Math.Min(1, (high - rise) / 6 + 0.35);
            if (dx < 0.6 || dx < wide && ((py + up * dx * 0.8 + 40 + i) % every) < every * 0.42)
                return WaterTone(c, 22 * rise / TileSize - 16 + (dx < 0.6 ? -4 : 6) + (u - 0.5) * 18 + WaterGrit(k, x, y, 14));
        }
        return Clear;
    }

    /// <summary>Schmale Bänder vom unteren Rand, verschieden hoch, oben spitz, leicht gebogen (<paramref name="bend"/>).</summary>
    private static Texel Ribbons(int k, int x, int y, Rgb3 c, int count, double half, double bend)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < count; i++)
        {
            double u = Hashing.Unit(6440 + k, i, 0, 0), high = 19 + 13 * Hashing.Unit(6440 + k, i, 1, 0);
            if (rise > high) continue;
            double t = rise / TileSize, at = (i + 0.5) * TileSize / count + (u - 0.5) * TileSize * bend * t * t * 2 + 0.8 * System.Math.Sin(rise * 0.3 + u * 7);
            double wide = half * System.Math.Min(1, (high - rise) / 5 + 0.25), dx = px - at;
            if (System.Math.Abs(dx) > wide) continue;
            // am Fuß dunkel und braun, zur Spitze heller; eine Kante im Schatten
            double old = System.Math.Clamp((rise - high + 5) / 5, 0, 1) * (u > 0.6 ? 26 : 8);
            return WaterTone((c.R + old, c.G, c.B), 34 * t - 20 + (dx > wide * 0.35 ? -9 : 3) + (u - 0.5) * 20 + WaterGrit(k, x, y, 9));
        }
        return Clear;
    }

    /// <summary>Tang: vom Stiel (den zeichnet das Modell) stehen lange, gewellte Blätter ab, jedes an einer kleinen Luftblase.</summary>
    private static Texel KelpFronds(int x, int y, bool tip)
    {
        double px = x + 0.5, py = y + 0.5, tone = double.NaN;
        for (int i = -2; i <= 5; i++)
        {
            double at = i * 8 + 7, side = (i & 1) == 0 ? 1 : -1, u = Hashing.Unit(6451, i & 3, tip ? 1 : 0, 0), size = tip ? System.Math.Clamp((at + 4) / 26, 0.4, 1) : 1;
            if (tip && at < 6) continue;
            double dx = (px - 16) * side, dy = at - py, length = (15 + 3 * u) * size, turn = tip ? 1.12 : 0.72 + 0.2 * u;
            double along = dx * System.Math.Cos(turn) + dy * System.Math.Sin(turn), across = dy * System.Math.Cos(turn) - dx * System.Math.Sin(turn);
            if ((along - 1.6) * (along - 1.6) + across * across < 2.2) { tone = 20; continue; }
            if (along < 1.5 || along > length) continue;
            double half = 2.9 * size * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Clamp(along / length, 0.02, 0.98)), 0.7) + 0.45 * System.Math.Sin(along * 1.5 + i);
            if (System.Math.Abs(across) > half) continue;
            tone = (System.Math.Abs(across) < 0.55 ? 26 : 0) - 16 * System.Math.Abs(across) / half + 8 * System.Math.Sin(along * 1.5 + i) + (i & 1) * 7 - 4;
        }
        if (double.IsNaN(tone)) return Clear;
        return WaterTone((130, 114, 56), tone + WaterGrit(7, x, y, 9));
    }

    /// <summary>Flutender Hahnenfuß: viele lange Fäden nebeneinander, an denen in Abständen feine Haarbüschel sitzen.</summary>
    private static Texel FloatingThreads(int x, int y)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 7; i++)
        {
            double u = Hashing.Unit(6461, i, 0, 0), high = 24 + 8 * Hashing.Unit(6461, i, 1, 0);
            if (rise > high) continue;
            double at = (i + 0.5) * TileSize / 7.0 + 1.5 * System.Math.Sin(rise * 0.24 + u * 8), dx = System.Math.Abs(px - at), step = (rise + dx * -1.3 + 60 + i * 2) % 7;
            bool hair = dx < 2.6 && step < 2.6 && Hashing.Unit(6462, x, y, i) > 0.3;
            if (dx > 0.62 && !hair) continue;
            return WaterTone((72, 106, 52), 24 * rise / TileSize - 14 + (hair ? 5 : -5) + (u - 0.5) * 16 + WaterGrit(20, x, y, 14));
        }
        return Clear;
    }

    /// <summary>Quellmoos: dichte, dunkle Triebe mit schuppigen Blättchen.</summary>
    private static Texel MossShoots(int x, int y)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 9; i++)
        {
            double u = Hashing.Unit(6471, i, 0, 0), high = 14 + 17 * Hashing.Unit(6471, i, 1, 0);
            if (rise > high) continue;
            double at = (i + 0.5) * TileSize / 9.0 + (u - 0.5) * 9 * rise / TileSize, dx = System.Math.Abs(px - at);
            if (dx > 1.1 + 0.9 * System.Math.Abs(System.Math.Sin(rise * 0.9 + i)) * System.Math.Min(1, (high - rise) / 6 + 0.3)) continue;
            return WaterTone((48, 72, 40), 22 * rise / high - 14 + (u - 0.5) * 14 + WaterGrit(23, x, y, 14));
        }
        return Clear;
    }

    // ---------------- Verzweigtes ----------------

    private readonly record struct Twig(double X0, double Y0, double X1, double Y1, double Half, int Level);

    /// <summary>Strauch aus sich gabelnden Ästen vom unteren Rand herauf, in Bildpunkten.</summary>
    private static Twig[] Grown(int seed, int roots, int levels, double first, double shrink, double spread, double half)
    {
        var list = new List<Twig>();
        void Grow(double x, double y, double turn, double length, int level, int n)
        {
            double u = Hashing.Unit(seed, n, level, 0), a = turn + (u - 0.5) * 0.35, x1 = x + System.Math.Sin(a) * length, y1 = y - System.Math.Cos(a) * length;
            list.Add(new(x, y, x1, y1, half * System.Math.Pow(0.82, level), level));
            if (level + 1 >= levels || y1 < 2) return;
            double open = spread * (0.75 + 0.5 * Hashing.Unit(seed, n, level, 1));
            Grow(x1, y1, a - open, length * shrink, level + 1, n * 2 + 1);
            Grow(x1, y1, a + open, length * shrink, level + 1, n * 2 + 2);
        }
        for (int r = 0; r < roots; r++) Grow(16 + (r - (roots - 1) / 2.0) * 5, TileSize, (r - (roots - 1) / 2.0) * 0.45, first, 0, r * 97 + 1);
        return list.ToArray();
    }

    private static readonly System.Lazy<Twig[]> WrackTwigs = new(() => Grown(6481, 3, 4, 9.5, 0.82, 0.36, 1.75));
    private static readonly System.Lazy<Twig[]> RedTwigs = new(() => Grown(6482, 4, 5, 8.5, 0.78, 0.42, 0.95));
    private static readonly System.Lazy<Twig[]> FanTwigs = new(() => Grown(6483, 3, 6, 8, 0.86, 0.33, 1.05));

    private static (double Off, Twig At) Nearest(Twig[] twigs, double px, double py)
    {
        double best = double.MaxValue;
        Twig at = default;
        foreach (var t in twigs)
        {
            double dx = t.X1 - t.X0, dy = t.Y1 - t.Y0, s = System.Math.Clamp(((px - t.X0) * dx + (py - t.Y0) * dy) / (dx * dx + dy * dy), 0, 1);
            double ox = px - t.X0 - s * dx, oy = py - t.Y0 - s * dy, off = System.Math.Sqrt(ox * ox + oy * oy) - t.Half;
            if (off < best) (best, at) = (off, t);
        }
        return (best, at);
    }

    /// <summary>Verzweigte Alge; mit <paramref name="bladders"/> sitzen an den Gabeln Luftblasen.</summary>
    private static Texel Branched(System.Lazy<Twig[]> twigs, int k, int x, int y, Rgb3 c, bool bladders)
    {
        var (off, at) = Nearest(twigs.Value, x + 0.5, y + 0.5);
        double bx = x + 0.5 - at.X1, by = y + 0.5 - at.Y1;
        bool bladder = bladders && at.Level is 1 or 2 && bx * bx + by * by < 5.2;
        if (off > 0 && !bladder) return Clear;
        return WaterTone(c, (bladder ? 24 - (bx + by) * 5 : 0) + at.Level * 7 - 14 + (off > -0.5 ? -8 : 4) + WaterGrit(k, x, y, 14));
    }

    // ---------------- Tiere ----------------

    /// <summary>Raue Haut mit dunklen Poren; bei negativem <paramref name="pores"/> sitzen stattdessen helle Warzen darauf.</summary>
    private static Texel Pitted(int k, int x, int y, Rgb3 c, double pores)
    {
        double v = (Fbm(6500 + k * 7, x, y, 8) - 0.5) * 34 + WaterGrit(k, x, y, 12);
        if (Hashing.Unit(6501 + k, x / 2, y / 2, 0) < System.Math.Abs(pores)) v += pores > 0 ? -32 : 34;
        return WaterTone(c, v);
    }

    private static Texel Streaked(int k, int x, int y, Rgb3 c, double spread) =>
        WaterTone(c, (Hashing.Unit(6510 + k, x / 2, 0, 0) - 0.5) * spread + (Value(6511 + k, x * 2, y, 8) - 0.5) * spread + WaterGrit(k, x, y, 8));

    /// <summary>Muschelschale: Zuwachsringe um das Schloss an der unteren Ecke, zum Rand heller.</summary>
    private static Texel Shell(int k, int x, int y, Rgb3 dark, Rgb3 pale)
    {
        double d = System.Math.Sqrt((x - 3) * (x - 3) * 0.8 + (31 - y) * (31 - y)), ring = 0.5 + 0.5 * System.Math.Sin(d * 1.25 + 1.4 * Value(6521 + k, x, y, 8));
        double t = System.Math.Clamp(d / 40 + (ring - 0.5) * 0.3, 0, 1);
        return WaterTone((dark.R + (pale.R - dark.R) * t, dark.G + (pale.G - dark.G) * t, dark.B + (pale.B - dark.B) * t), WaterGrit(k, x, y, 12));
    }

    private static Texel SnailHouse(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx) / System.Math.Tau;
        double band = (d / 6.5 - turn + 4) % 1;
        return WaterTone((150, 126, 92), (band < 0.22 ? -40 : 18 * band) + WaterGrit(16, x, y, 14));
    }

    /// <summary>Fangarme: feine Fäden, die unten aus der Mitte kommen, oben mit hellen Spitzen.</summary>
    private static Texel Tentacles(int x, int y)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 11; i++)
        {
            double u = Hashing.Unit(6531, i, 0, 0), high = 21 + 10 * Hashing.Unit(6531, i, 1, 0) - System.Math.Abs(i - 5) * 1.6;
            if (rise > high) continue;
            double t = rise / TileSize, at = 16 + (i - 5) * (1.1 + 1.9 * t) + 1.3 * System.Math.Sin(rise * 0.4 + u * 6) * t;
            if (System.Math.Abs(px - at) > 0.8) continue;
            double tip = System.Math.Clamp((rise - high + 5) / 5, 0, 1);
            return WaterTone((138 + 48 * tip, 100 + 62 * tip, 86 + 50 * tip), (u - 0.5) * 18 + WaterGrit(13, x, y, 10));
        }
        return Clear;
    }

    /// <summary>Stacheln des Seeigels: gerade Strahlen aus der Mitte der Kachel.</summary>
    private static Texel Spines(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx) / System.Math.Tau * 26 + 26;
        int n = (int)System.Math.Floor(turn);
        double off = System.Math.Abs(turn - n - 0.5) / 26 * System.Math.Tau * d;
        if (d > 11 + 5 * Hashing.Unit(6541, n % 26, 0, 0) || off > 0.62) return Clear;
        return WaterTone((62, 40, 56), d * 2.6 - 10 + WaterGrit(25, x, y, 12));
    }

    // ---------------- Holz, Stein, Korallen ----------------

    /// <summary>Holz, das lange im Wasser liegt: dunkel, längs gerissen, mit grünem Aufwuchs in Flecken.</summary>
    private static Texel SunkenWood(int x, int y)
    {
        double grain = Value(6551, x, y * 5, 8) + 0.5 * Value(6552, x, y * 3, 4), v = (grain - 0.75) * 44 + WaterGrit(19, x, y, 12);
        double grown = Fbm(6553, x, y, 16);
        return grown > 0.56 ? WaterTone((84, 97, 60), v * 0.6 + (grown - 0.56) * 70) : WaterTone((103, 87, 65), v);
    }

    private static Texel MossStone(int x, int y)
    {
        double v = (Fbm(6561, x, y, 8) - 0.5) * 40 + WaterGrit(26, x, y, 12);
        return Fbm(6562, x, y, 16) > 0.5 ? WaterTone((58, 80, 46), v * 0.8) : WaterTone((92, 93, 85), v);
    }

    private static Texel CoralTexel(int k, CoralForm form, int x, int y)
    {
        var c = CoralColor[k - Waterlife.TileCoral0];
        switch (form)
        {
            case CoralForm.Staghorn: // lauter kleine Kelche, jeder mit hellem Rand
            {
                double cup = Hashing.Unit(6571, (x + (y / 3 & 1)) / 3, y / 3, 0);
                bool mouth = (x + (y / 3 & 1)) % 3 == 1 && y % 3 == 1;
                return WaterTone(c, (cup - 0.5) * 20 + (mouth ? -26 : 5) + (Value(6572 + k, x, y, 8) - 0.5) * 18);
            }
            case CoralForm.Brain: // gewundene Furchen
            {
                double maze = System.Math.Sin((Value(6573, x, y, 8) * 1.7 + Value(6574, x, y, 4) * 0.55) * 11);
                return WaterTone(c, maze * 17 - (maze < -0.45 ? 18 : 0) + WaterGrit(k, x, y, 10));
            }
            case CoralForm.Fan: // ein flaches Netz: Äste, dazwischen feine Maschen
            {
                // unten schmal, oben rund und ausgefranst: So sieht die Fläche von Weitem wie ein Fächer aus und nicht wie eine Fahne
                double fx = x + 0.5 - 16, fy = TileSize - y, reach = System.Math.Sqrt(fx * fx + fy * fy);
                if (reach > 31 - 0.13 * System.Math.Abs(fx) - 3.4 * Hashing.Unit(6577, (int)(System.Math.Atan2(fx, fy) * 9 + 32), 0, 0) || System.Math.Abs(fx) > 3 + fy * 1.15) return Clear;
                var (off, at) = Nearest(FanTwigs.Value, x + 0.5, y + 0.5);
                bool mesh = off < 3.1 && ((x + y) % 4 == 0 || (x - y + 64) % 5 == 0);
                if (off > 0 && !mesh) return Clear;
                return WaterTone(c, (off > 0 ? 12 : -10) + at.Level * 4 + WaterGrit(k, x, y, 14));
            }
            default: // Teller: Zuwachsstreifen vom Rand nach innen
            {
                double ring = System.Math.Sin(System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)) * 1.1 + 2.2 * Value(6575 + k, x, y, 8));
                return WaterTone(c, ring * 11 + (Hashing.Unit(6576, x / 2, y / 2, k) < 0.15 ? 18 : 0) + WaterGrit(k, x, y, 12));
            }
        }
    }
}
