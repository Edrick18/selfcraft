using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Grasnarbe von oben, von der Seite und an ihrem Rand, dazu die Wiesenblumen, das Gebüsch und die Flächen der Kristalle. Gemeinsam ist ihnen das Licht: Halme sind am
/// Fuß dunkel und zur Spitze hell, einen Bildpunkt breit, und stehen in Lagen hintereinander. Die mittlere Farbe der Narbe (<see cref="GrassTop"/>) ist festgelegt, nach ihr
/// richten sich hohes Gras, Fernland und Shader.
/// </summary>
public static partial class TextureAtlas
{
    private static double Unit(int seed, int a, int b, int salt) => Hashing.Unit(seed, a, b, salt);

    /// <summary>
    /// Grasnarbe von oben: ruhig und fein. Weiche Tonstufen, darauf kurze Halme von zwei, drei Bildpunkten, kaum heller oder dunkler als der Grund. Kräftige Striche wiederholten
    /// sich auf jedem Block und gaben ein Muster; die großen Farbflächen kommen im Shader dazu.
    /// </summary>
    private static Texel GrassTop(int seed, double x, double y)
    {
        double tone = 6.4 + Fbm(seed + 3, x, y, 16) * 5 + Fbm(seed + 4, x, y, 4) * 5 + (Unit(seed, (int)x, (int)y, 28) - 0.5) * 9;
        double lit = 0;
        const int cell = 2, p = TileSize / cell;
        int ix = (int)System.Math.Floor(x / cell), iy = (int)System.Math.Floor(y / cell);
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        {
            int cx = ix + dx, cy = iy + dy, wx = Wrap(cx, p), wy = Wrap(cy, p);
            if (Unit(seed, wx, wy, 29) < 0.3) continue;
            double ox = (cx + Unit(seed, wx, wy, 20)) * cell, oy = (cy + Unit(seed, wx, wy, 22)) * cell;
            double angle = Unit(seed, wx, wy, 24) * System.Math.Tau, len = 1.5 + Unit(seed, wx, wy, 26) * 2;
            double vx = System.Math.Cos(angle) * len, vy = System.Math.Sin(angle) * len;
            double t = System.Math.Clamp(((x - ox) * vx + (y - oy) * vy) / (len * len), 0, 1);
            double qx = ox + vx * t - x, qy = oy + vy * t - y;
            if (qx * qx + qy * qy >= 0.28) continue;
            double own = (Unit(seed, wx, wy, 27) - 0.4) * 19 * (0.5 + 0.5 * t); // mehr hellere als dunklere
            if (System.Math.Abs(own) > System.Math.Abs(lit)) lit = own;
        }
        return Rgb(70 + tone + lit, 124 + (tone + lit) * 1.1, 44 + (tone + lit) * 0.55);
    }

    /// <summary>
    /// Ein Vorhang hängender Halme: je Spalte einer, oben angewachsen. Gibt an der Stelle <paramref name="y"/> unter der Wurzel zurück, wie hell er ist (Anteil des Rasentons), oder
    /// null, wo er schon zu Ende ist oder fehlt. Büschel von einigen Spalten reichen tiefer als andere.
    /// </summary>
    private static double? Hanging(int seed, int x, double y, double shortest, double longest, double gaps)
    {
        if (y < 0 || Unit(seed, x, 0, 9) < gaps) return null;
        double clump = Value(seed + 1, x + 0.5, 0, 8) * 0.3 + Value(seed + 2, x + 0.5, 0, 4) * 0.25;
        double length = shortest + (longest - shortest) * System.Math.Clamp(0.45 + clump + (Unit(seed, x, 0, 4) - 0.5) * 0.9, 0, 1);
        if (y >= length) return null;
        double t = y / length;
        return 0.84 + 0.17 * t + (Unit(seed, x, 1, 10) - 0.5) * 0.1;
    }

    private static Texel Turf(double light) => Rgb(75 * light, 130 * light, 47 * light);

    /// <summary>
    /// Die bewachsene Seite einer ein- oder zweiblockhohen Grasstufe: drei Lagen Halme hängen übereinander, jede kommt dunkel unter der darüber hervor und endet hell. Dazwischen
    /// sieht man in den Schatten, am Fuß hier und da Erde. Grüne Punkte färben sich nach Klima und Jahreszeit.
    /// </summary>
    private static Texel GrassBank(double x, double y)
    {
        var raw = GrassBankRaw(x, y);
        double level = BankLevels.Value[(int)x & TileSize - 1];
        return Rgb(raw.R * level, raw.G * level, raw.B * level);
    }

    /// <summary>
    /// Ausgleich je Spalte der Stufenseite: Liegt eine Gegend der Kachel im Mittel dunkler, zieht sie aus der Ferne eine senkrechte Naht durch jeden Block, und der Hang sieht aus wie
    /// gemauert. Nachbarspalten dürfen sich weiter unterscheiden, sonst gäbe es keine Halme.
    /// </summary>
    private static readonly Lazy<double[]> BankLevels = new(() =>
    {
        var columns = new double[TileSize];
        for (int x = 0; x < TileSize; x++)
        for (int y = 0; y < TileSize; y++) columns[x] += GrassBankRaw(x + 0.5, y + 0.5).G / (double)TileSize;
        double all = columns.Average();
        return [.. Enumerable.Range(0, TileSize).Select(x => all / (Enumerable.Range(x - 2 + TileSize, 5).Average(i => columns[i % TileSize]) * 0.7 + columns[x] * 0.3))];
    });

    private static Texel GrassBankRaw(double x, double y)
    {
        const int seed = 4243;
        int px = (int)x, py = (int)y;
        if (Hanging(seed, px, py, 7, 17, 0.06) is { } first) return Turf(first + 0.03);
        if (Hanging(seed + 20, px, py - 8 - Value(seed + 21, x, 0, 8) * 2, 6, 14, 0.08) is { } second) return Turf(second - 0.04);
        if (Hanging(seed + 40, px, py - 18 - Value(seed + 41, x, 0, 8) * 2, 6, 14, 0.1) is { } third) return Turf(third - 0.08);
        // Erde nur in Flecken am Fuß; ein durchgehender Streifen zöge eine braune Linie durch jeden Hang
        if (y > 22 && Value(seed + 62, x, y, 8) * 0.7 + Value(seed + 63, x, y, 4) * 0.5 > 0.2)
        {
            var s = SoilHi(seed, x, y, SoilColor(Soil.DefaultTier), Soil.DefaultTier);
            return Rgb(s.Item1 * 0.72, s.Item2 * 0.72, s.Item3 * 0.72);
        }
        return Turf(0.7 + (Unit(seed, px, py / 2, 7) - 0.5) * 0.1);
    }

    /// <summary>
    /// Halme, die über die Kante eines Grasblocks hängen (oben angewachsen, unten frei): jede Spalte ein eigener mit eigener Länge, an der Wurzel im Ton der Narbe, zur Spitze hell.
    /// </summary>
    private static Texel GrassFringe(int seed, double x, double y)
    {
        int px = (int)x;
        if (Unit(seed, px, 0, 9) < 0.14) return Clear;
        double length = 9 + Unit(seed, px, 0, 4) * 13 + Value(seed, x, 0, 8) * 5 + (Unit(seed, px, 0, 5) < 0.2 ? 7 : 0);
        if (y >= System.Math.Min(length, 31)) return Clear;
        double t = y / length;
        return Turf(0.95 + 0.1 * t + (Unit(seed, px, 1, 10) - 0.5) * 0.12);
    }

    /// <summary>Grasboden von der Seite über Erde: überhängende Halme ungleicher Länge, darunter ihr Schatten.</summary>
    private static Texel GrassSide(int tile, double x, double y, (int R, int G, int B) c, int tier)
    {
        const int seed = 4242;
        int px = (int)x, py = (int)y;
        if (Hanging(seed, px, py, 5, 15, 0.05) is { } blade) return Turf(blade + 0.05);
        if (Hanging(seed + 20, px, py, 4, 11, 0) is { } behind) return Turf(behind - 0.16);
        var soil = SoilHi(tile * 101, x, y, c, tier);
        double shadow = Hanging(seed, px, py - 2, 5, 15, 0) is not null ? 0.62 : Hanging(seed, px, py - 4, 5, 15, 0) is not null ? 0.8 : 1;
        // Wurzeln ziehen sich noch ein Stück in die Erde
        if (py < 20 && Unit(seed, px, py / 3, 12) < 0.1) return Rgb(soil.Item1 * shadow + 20, soil.Item2 * shadow + 16, soil.Item3 * shadow + 9);
        return Rgb(soil.Item1 * shadow, soil.Item2 * shadow, soil.Item3 * shadow);
    }

    /// <summary>
    /// Der Rand der Wiese auf dem Boden daneben (<see cref="TurfEdges"/>): Halme und kleine Büschel greifen von den Seiten, an denen Gras steht, auf Erde, Sand, Kies und Fels über,
    /// zur Mitte hin immer dünner. Der Rest ist durchsichtig.
    /// </summary>
    private static Texel TurfEdge(int shape, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, near = 99;
        for (int side = 0; side < 4; side++)
            if ((TurfEdges.Sides[shape] >> side & 1) != 0)
                near = System.Math.Min(near, side switch { 0 => 32 - x, 1 => 32 - y, 2 => x, _ => y }); // +u, +v, −u, −v
        const int seed = 91400;
        // der Saum schwankt in Zungen; an den Ecken trifft er immer gleich breit auf den Nachbarn
        double reach = 5 + (Value(seed + 1, x, y, 8) * 4.5 + Value(seed + 2, x, y, 4) * 2.5);
        var turf = GrassTop(seed, x, y);
        if (near < reach) return turf;
        double loose = (near - reach) / 7;
        if (loose >= 1 || Unit(seed + 5, px, py, 1) > 0.42 * (1 - loose) * (1 - loose)) return turf with { A = 0 };
        return Rgb(turf.R * 0.94, turf.G * 0.94, turf.B * 0.94);
    }

    // ---------------- Gebüsch ----------------

    /// <summary>Gebüsch: mehrere runde Ballen aus kleinen Blättern bis zum Boden, jeder oben hell und unten im Schatten.</summary>
    private static Texel Shrub(int seed, double x, double y)
    {
        double ex = (x - 16) / 15.5, ey = (y - 17.5) / 15;
        if (ex * ex + ey * ey + Fbm(seed + 5, x, y, 8) * 0.5 > 1 || y > 31.5) return Clear;
        var leaf = LeafCutout(seed, x, y, (60, 110, 45), (82, 64, 44), WoodKind.Leaves);
        if (leaf.Item4 == 0) return Clear;
        var (_, _, _, cx, cy) = Cells(seed + 40, x + Fbm(seed + 41, x, y, 8) * 2, y, 8);
        double light = 1.0 + (cy - y) * 0.045 + (cx - x) * 0.02 + (16 - y) * 0.011;
        return Rgb(leaf.Item1 * light, leaf.Item2 * light, leaf.Item3 * light);
    }

    // ---------------- Wiesenblumen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> FlowerTiles = new();

    /// <summary>Wiesenblumen: viele dünne Stängel mit kleinen Blüten verschiedener Höhe, darunter ein Schopf feiner Halme.</summary>
    private static Texel Flowers(int seed, double x, double y, int kind) =>
        FlowerTiles.GetOrAdd(seed * 8 + kind, _ => new FlowerSheet(seed, kind).Px)[(int)y * TileSize + (int)x];

    /// <summary>Eine Kachel mit Blumen, von hinten nach vorn gemalt; Höhen zählen vom Boden.</summary>
    private sealed class FlowerSheet
    {
        public readonly Texel[] Px = new Texel[TileSize * TileSize];
        private readonly int _seed;
        private int _rolls;

        private double Roll() => Hashing.Unit(_seed, _rolls++, 0, 70);

        public FlowerSheet(int seed, int kind)
        {
            _seed = seed;
            // Anzahl der Stängel und Höhe von bis
            var (stems, low, high) = kind switch { 0 => (6, 13, 27), 1 => (7, 13, 28), 2 => (7, 11, 25), 3 => (8, 9, 22), 4 => (9, 16, 30), _ => (5, 14, 27) };
            for (int i = 0; i < 8; i++) Blade(4 + 24 * Roll(), 4 + Roll() * 8, 0.86);
            foreach (int k in Enumerable.Range(0, stems).OrderBy(i => Hashing.Unit(seed, i, 1, 71)))
            {
                double foot = 16 + ((k + 0.5) / stems - 0.5) * 17 + (Roll() - 0.5) * 2, height = low + (high - low) * Roll();
                double lean = (foot - 16) * 0.55 + (Roll() - 0.5) * 4;
                int x = Stem(foot, lean, height, kind is 4 or 5 ? 0 : 2);
                Bloom(kind, x, (int)height, lean);
            }
            for (int i = 0; i < 9; i++) Blade(3 + 26 * Roll(), 3 + Roll() * 7, 1);
        }

        private void Dot(int x, int y, double r, double g, double b)
        {
            if ((uint)x < TileSize && (uint)y < TileSize) Px[(TileSize - 1 - y) * TileSize + x] = Rgb(r, g, b);
        }

        private void Green(int x, int y, double light) => Dot(x, y, 78 * light, 117 * light, 56 * light);

        private void Blade(double foot, double length, double light)
        {
            double lean = (foot - 16) * 0.3 + (Roll() - 0.5) * 5;
            for (int y = 0; y < length; y++)
            {
                double t = y / length;
                Green((int)System.Math.Floor(foot + lean * t * t), y, (0.66 + 0.5 * t) * light);
            }
        }

        /// <summary>Ein Stängel, einen Bildpunkt breit, mit einigen schmalen Blättern; gibt zurück, in welcher Spalte er endet.</summary>
        private int Stem(double foot, double lean, double height, int leaves)
        {
            int x = (int)System.Math.Floor(foot);
            for (int y = 0; y < height; y++)
            {
                double t = y / height;
                x = (int)System.Math.Floor(foot + lean * t * t);
                Green(x, y, 0.66 + 0.34 * t);
            }
            for (int i = 0; i < leaves; i++)
            {
                double t = 0.25 + 0.4 * Roll();
                int way = Roll() < 0.5 ? -1 : 1, at = (int)(height * t), from = (int)System.Math.Floor(foot + lean * t * t);
                for (int k = 1; k <= 3; k++) Green(from + way * k, at + k - (k == 3 ? 1 : 0), 0.82 + 0.1 * k);
            }
            return x;
        }

        private void Bloom(int kind, int x, int y, double lean)
        {
            double own = 1 + (Roll() - 0.5) * 0.16;
            void P(int dx, int dy, (double R, double G, double B) c, double light) => Dot(x + dx, y + dy, c.R * light * own, c.G * light * own, c.B * light * own);
            switch (kind)
            {
                case 0: // Mohn: eine Schale aus dünnen Blättern, oben durchscheinend hell, am Grund dunkel
                {
                    var red = (196.0, 52.0, 40.0);
                    bool small = Roll() < 0.3;
                    if (small) { P(0, 0, (88, 108, 58), 1); P(0, 1, red, 0.9); P(0, 2, red, 1.05); break; } // Knospe
                    for (int dx = -1; dx <= 1; dx++) P(dx, 0, red, 0.62);
                    for (int dx = -2; dx <= 2; dx++) P(dx, 1, red, dx == 0 ? 0.5 : 0.82);
                    for (int dx = -2; dx <= 2; dx++) P(dx, 2, red, 1.0 + (dx < 0 ? 0.1 : 0));
                    for (int dx = -1; dx <= 2; dx++) if (dx != 1) P(dx, 3, red, 1.16);
                    P(0, 1, (46, 34, 38), 1);
                    break;
                }
                case 1: // Kornblume: ein Kranz gezackter Röhren um eine violette Mitte
                {
                    var blue = (92.0, 118.0, 204.0);
                    P(0, -1, (96, 112, 66), 1);
                    foreach (var (dx, dy, l) in new[] { (-2, 1, 0.95), (2, 1, 0.85), (-1, 2, 1.12), (1, 2, 1.05), (0, 3, 1.16), (-2, 3, 1.1), (2, 3, 1.0), (-1, 0, 0.78), (1, 0, 0.74), (0, 2, 0.94), (-1, 1, 0.86), (1, 1, 0.8) }) P(dx, dy, blue, l);
                    P(0, 1, (86, 62, 142), 1);
                    P(0, 0, (78, 84, 120), 0.9);
                    break;
                }
                case 2: // Margerite, schräg von der Seite: schmale weiße Strahlen um eine gelbe Scheibe
                {
                    var white = (232.0, 231.0, 220.0);
                    for (int dx = -2; dx <= 2; dx++) P(dx, 1, white, dx is -2 or 2 ? 0.93 : 1);
                    P(-1, 2, white, 1.02); P(1, 2, white, 1); P(0, 2, white, 1.03);
                    P(-1, 0, white, 0.8); P(1, 0, white, 0.76); P(0, 0, white, 0.82);
                    P(0, 1, (222, 178, 52), 1);
                    if (Roll() < 0.6) P(lean < 0 ? -1 : 1, 1, (204, 156, 42), 1);
                    break;
                }
                case 3: // Hahnenfuß: kleine glänzende Schalen
                {
                    var gold = (232.0, 192.0, 52.0);
                    P(-1, 0, gold, 0.76); P(0, 0, gold, 0.7); P(1, 0, gold, 0.72);
                    P(-1, 1, gold, 1.02); P(0, 1, gold, 0.9); P(1, 1, gold, 0.96);
                    P(Roll() < 0.5 ? -1 : 0, 2, gold, 1.1); P(1, 2, gold, 1.04);
                    break;
                }
                case 4: // Lavendel: eine schlanke Ähre aus Quirlen, unten dunkler
                {
                    int whorls = 4 + (int)(Roll() * 3);
                    for (int i = 0; i < whorls; i++)
                    {
                        int at = -2 - (whorls - 1 - i) * 2;
                        double l = 0.76 + 0.32 * i / (whorls - 1.0);
                        int drift = (int)System.Math.Floor(-lean * 0.06 * (whorls - 1 - i) * 0.5);
                        P(drift, at + 2, (142, 112, 184), l);
                        P(drift + (i % 2 == 0 ? -1 : 1), at + 2, (128, 98, 172), l);
                        P(drift, at + 3, (116, 90, 156), l);
                        if (i < whorls - 1) P(drift + (i % 2 == 0 ? 1 : -1), at + 3, (150, 120, 190), l);
                    }
                    P(0, 2, (168, 140, 204), 1.05);
                    break;
                }
                default: // Schafgarbe: flache Dolden aus Pünktchen auf kurzen Strahlen
                {
                    int half = 2 + (int)(Roll() * 2);
                    for (int dx = -half + 1; dx < half; dx += 2) P(dx, -1, (86, 116, 66), 0.95);
                    for (int dx = -half; dx <= half; dx++)
                    {
                        if (Roll() < 0.9) P(dx, 0, (206, 202, 182), 0.9 + Roll() * 0.12);
                        if (System.Math.Abs(dx) < half && Roll() < 0.8) P(dx, 1, (234, 231, 216), 0.94 + Roll() * 0.1);
                    }
                    break;
                }
            }
        }
    }

    // ---------------- Kristalle ----------------

    /// <summary>
    /// Eine Kristallfläche: schmale Facetten mit heller Kante, zur Wurzel hin trüber, darin schräge Sprünge und Schlieren. Wie durchsichtig sie ist und wie sie glänzt, sagt der Shader
    /// (<c>BlockMaterials.Glass</c>).
    /// </summary>
    private static Texel Facets(int seed, double x, double y, (int R, int G, int B) c)
    {
        double at = x + Value(seed, x, y, 16) * 1.2, wide = TileSize / 4.0;
        int band = Wrap((int)System.Math.Floor(at / wide), 4);
        double t = at / wide - System.Math.Floor(at / wide);
        double light = new[] { 14, -10, 6, -20 }[band];
        if (t < 0.14) light += 40;                                       // die Kante fängt das Licht
        else if (t > 0.9) light -= 10;
        double crack = Wrap((int)System.Math.Floor(x * 0.5 + y + Value(seed + 7, x, y, 8) * 3), 32);
        if (crack is 9 or 23) light += 20;
        light += Fbm(seed + 3, x, y, 8) * 12 + (Unit(seed, (int)x, (int)y, 5) < 0.02 ? 34 : 0) - y * 0.5;
        return Tone(c, light);
    }

    private static Texel CrystalHi(int seed, double x, double y, bool amethyst) => Facets(seed, x, y, amethyst ? (160, 108, 214) : (214, 224, 238));
}
