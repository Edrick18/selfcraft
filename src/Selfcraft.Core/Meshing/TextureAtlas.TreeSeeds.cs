using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Setzlinge, Keimlinge und die Haut der Samen aller Baumarten (<see cref="TreeSeeds"/>). Setzling und Keimling stehen als zwei gekreuzte Flächen im Boden; ihre Farben
/// kommen aus Laub und Rinde der Art, der Wuchs ist der des großen Baums: Nadelbäume in Quirlen, Zypressen als Säule, Akazien als Schirm, Bambus als Büschel aus Halmen.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Lazy<Texel[]?[]> TreeSprouts = new(() => [.. Enumerable.Range(0, TreeSeeds.SaplingKinds + TreeSeeds.Seeded).Select(k =>
        k < TreeSeeds.SaplingKinds ? new SproutSheet(TreeSeeds.Kinds[k], 13000 + k * 40).Sapling() : new SproutSheet(TreeSeeds.Kinds[k - TreeSeeds.SaplingKinds], 13600 + k * 40).Seedling())]);

    private static Texel TreeSproutTexel(int k, int x, int y) =>
        k < TreeSeeds.SaplingKinds + TreeSeeds.Seeded ? TreeSprouts.Value[k]![y * TileSize + x] : SeedSkin(TreeSeeds.Kinds[k - TreeSeeds.SaplingKinds - TreeSeeds.Seeded], x, y);

    /// <summary>Mittlere Farbe einer Kachel, ohne die durchsichtigen Stellen.</summary>
    private static (double R, double G, double B) MeanColor(int tile)
    {
        double r = 0, g = 0, b = 0;
        int n = 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
            if (Drawn(tile, x, y) is { A: > 128 } c) (r, g, b, n) = (r + c.R, g + c.G, b + c.B, n + 1);
        return n == 0 ? (90, 110, 60) : (r / n, g / n, b / n);
    }

    /// <summary>Ein Blatt Papier, auf das ein junger Baum gezeichnet wird: 32 × 32 Punkte, unten der Boden.</summary>
    private sealed class SproutSheet(TreeKind kind, int seed)
    {
        private readonly Texel[] _px = new Texel[TileSize * TileSize];
        private readonly (double R, double G, double B) _leaf = MeanColor(BlockRegistry.Get(Trees.Def(kind).Leaves).TileSide), _bark = MeanColor(BlockRegistry.Get(Trees.Def(kind).Log).TileSide);
        private int _rolls;

        private double Roll() => Hashing.Unit(seed, _rolls++, 0, 0);

        private void Dot(int x, int y, (double R, double G, double B) c, double light)
        {
            if (x < 0 || y < 0 || x >= TileSize || y >= TileSize) return;
            double k = 1 + light / 100;
            _px[y * TileSize + x] = Rgb(c.R * k, c.G * k, c.B * k);
        }

        /// <summary>Holz oder Halm von a nach b, links hell, rechts dunkel.</summary>
        private void Wood(double x0, double y0, double x1, double y1, double width, (double R, double G, double B)? color = null)
        {
            var c = color ?? _bark;
            int steps = (int)(System.Math.Max(System.Math.Abs(x1 - x0), System.Math.Abs(y1 - y0)) * 2) + 1;
            bool upright = System.Math.Abs(y1 - y0) >= System.Math.Abs(x1 - x0);
            for (int i = 0; i <= steps; i++)
            {
                double x = x0 + (x1 - x0) * i / steps, y = y0 + (y1 - y0) * i / steps;
                for (int w = 0; w < (int)System.Math.Round(width); w++)
                {
                    int px = (int)System.Math.Floor(x - (upright ? width / 2 : 0)) + (upright ? w : 0), py = (int)System.Math.Floor(y) + (upright ? 0 : w);
                    Dot(px, py, c, (width < 1.5 ? -6 : w == 0 ? 12 : -16) + (Hashing.Unit(seed, px, py, 3) - 0.5) * 18);
                }
            }
        }

        /// <summary>Ein Blatt: eine Ellipse mit heller Oberkante, dunklem Rand unten und Mittelrippe, um <paramref name="angle"/> gedreht.</summary>
        private void Leaf(double cx, double cy, double a, double b, double angle, double light)
        {
            double ca = System.Math.Cos(angle), sa = System.Math.Sin(angle);
            int r = (int)System.Math.Ceiling(System.Math.Max(a, b)) + 1;
            for (int y = (int)cy - r; y <= cy + r; y++)
            for (int x = (int)cx - r; x <= cx + r; x++)
            {
                double dx = x + 0.5 - cx, dy = y + 0.5 - cy, u = (dx * ca + dy * sa) / a, v = (-dx * sa + dy * ca) / b, d = u * u + v * v;
                if (d > 1) continue;
                double shade = light - (dx + dy) * 3.2 - (d > 0.55 ? 13 : 0) + (Hashing.Unit(seed, x, y, 4) - 0.5) * 12;
                if (b > 1.4 && System.Math.Abs(v) < 0.24 && u > -0.8) shade += 9;
                Dot(x, y, _leaf, shade);
            }
        }

        /// <summary>Ein Zweig mit Nadeln zu beiden Seiten.</summary>
        private void Needles(double x0, double y0, double x1, double y1, double length, double light)
        {
            int n = (int)(System.Math.Abs(x1 - x0) + System.Math.Abs(y1 - y0)) + 1;
            for (int i = 0; i <= n; i++)
            {
                double x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n, taper = length * (1 - 0.55 * i / n);
                for (int k = 0; k <= (int)System.Math.Round(taper); k++)
                {
                    if (k > 0 && Hashing.Unit(seed, (int)x, k, i) < 0.24) continue;
                    double tone = light + (Hashing.Unit(seed, (int)x, (int)y, 5 + k) - 0.5) * 20;
                    Dot((int)(x + k * 0.35 * System.Math.Sign(x1 - x0)), (int)(y + k), _leaf, tone - k * 7);
                    if (k == 1) Dot((int)x, (int)(y - 1), _leaf, tone + 11);
                }
            }
        }

        public Texel[] Sapling()
        {
            switch (kind)
            {
                case TreeKind.Pine: Fir(5, 8.5, 5, 2.6, 0.24); break;
                case TreeKind.Larch: Fir(2, 7.5, 4, 1.5, 0.2); break;
                case TreeKind.Redwood: Fir(3, 9, 3.4, 2.4, 0.36); break;
                case TreeKind.BaldCypress: Fir(4, 11, 4.6, 1.7, 0.05); break;
                case TreeKind.MedCypress: Column(2.9, 1, 28); break;
                case TreeKind.Ebony: Column(5.6, 6, 25); break;
                case TreeKind.Acacia: Umbrella(); break;
                case TreeKind.GreenBamboo or TreeKind.BrownBamboo: Canes(); break;
                case TreeKind.Birch: Bush(3, 9, 6.4, 1.9, 1.35, 5, 0.5); break;
                case TreeKind.Walnut: Bush(7, 6, 10, 2.7, 1.5, 5, 0.12); break;
                case TreeKind.Kapok: Bush(5, 5, 9, 3.1, 1.3, 6, 0.3, bare: 15); break;
                case TreeKind.Purpleheart: Bush(4, 8, 7.4, 2.4, 1.6, 4, 0.75); break;
                case TreeKind.CrimsonKing: Bush(5, 6, 8.6, 2.9, 2.3, 4, 0.45); break;
                default: Bush(5, 7, 8.6, 2.8, 2.2, 4, 0.5); break;
            }
            return _px;
        }

        /// <summary>Junger Laubbaum: Stamm mit <paramref name="boughs"/> Zweigen im Wechsel, daran Blätter der Größe <paramref name="a"/> × <paramref name="b"/>.</summary>
        private void Bush(double top, int boughs, double reach, double a, double b, int leaves, double rise, double bare = 21)
        {
            double lean = (Roll() - 0.5) * 2;
            Wood(16, 31.5, 16 + lean, top + 3, 2);
            Wood(16 + lean, top + 6, 16 + lean, top + 1, 1);
            for (int i = 0; i < boughs; i++)
            {
                double at = boughs == 1 ? 0 : i / (double)(boughs - 1), y = bare + (top + 3 - bare) * at, x = 16 + lean * (1 - at * 0.5), side = i % 2 == 0 ? -1 : 1;
                double length = reach * (1 - 0.5 * at) * (0.82 + 0.36 * Roll()), ex = x + side * length, ey = y - length * rise;
                Wood(x, y, ex, ey, 1);
                for (int n = 0; n < leaves; n++)
                {
                    double t = (n + 1.0) / leaves, lx = x + (ex - x) * t, ly = y + (ey - y) * t, up = n % 2 == 0 ? -1 : 1;
                    Leaf(lx, ly + up * b * 0.75, a * (0.85 + 0.3 * Roll()), b * (0.9 + 0.25 * Roll()), side * (0.5 * up + (Roll() - 0.5) * 0.6), 4 + (1 - y / 31) * 9 + (Roll() - 0.5) * 14);
                }
            }
            for (int n = 0; n < 4; n++) Leaf(16 + lean + (n - 1.5) * a * 0.75, top + 1.5 + System.Math.Abs(n - 1.5) * 0.9, a, b, (n - 1.5) * 0.5 - 1.57, 12 + (Roll() - 0.5) * 12);
        }

        /// <summary>Junger Nadelbaum: ein gerader Trieb mit Quirlen, unten am breitesten; <paramref name="droop"/> lässt die Zweige hängen.</summary>
        private void Fir(double top, double reach, double apart, double needle, double droop)
        {
            Wood(16, 31.5, 16, top + 2, 2);
            for (double y = 27.5; y > top + 2; y -= apart)
            {
                double at = (27.5 - y) / (25.5 - top), length = reach * (1 - 0.86 * at) + 1;
                foreach (int side in (int[])[-1, 1])
                {
                    double l = length * (0.84 + 0.32 * Roll()), from = y - Roll() * 1.4;
                    Needles(16, from, 16 + side * l, from + l * droop - 1.2, needle * (1 - 0.35 * at), 2 + at * 12);
                }
                Needles(15, y - apart * 0.4, 17, y - apart * 0.4, needle * 0.8, 8 + at * 10);
            }
            Needles(16, top + 3, 16, top, 1, 16);
        }

        /// <summary>Schlanke Säule, fast bis zum Boden dicht belaubt.</summary>
        private void Column(double half, double top, double bottom)
        {
            Wood(16, 31.5, 16, bottom - 3, 2);
            for (int y = (int)top; y <= bottom; y++)
            {
                double at = (y - top) / (bottom - top), wide = half * System.Math.Pow(System.Math.Sin(System.Math.PI * (0.06 + 0.86 * System.Math.Pow(at, 0.8))), 0.6);
                for (int x = 3; x < 29; x++)
                {
                    double off = System.Math.Abs(x + 0.5 - 16), edge = wide + (Hashing.Unit(seed, x / 2, y / 2, 6) - 0.5) * 1.8;
                    if (off > edge || Hashing.Unit(seed, x, y, 7) < 0.06 + 0.12 * off / wide) continue;
                    double tuft = Value(seed + 7, x, y * 0.7, 4) * 20;
                    Dot(x, y, _leaf, 8 + tuft - (x + 0.5 - 16) * 14 / half - at * 10 + (Hashing.Unit(seed, x, y, 8) - 0.5) * 20);
                }
            }
        }

        /// <summary>Junge Akazie: gegabelter Stamm, die Krone in flachen Schirmen.</summary>
        private void Umbrella()
        {
            Wood(16, 31.5, 15, 20, 2);
            Wood(15, 20, 9, 11, 1);
            Wood(15, 21, 21.5, 8, 1);
            Wood(18.5, 14, 25, 13, 1);
            foreach (var (cx, cy, wide) in ((double, double, double)[])[(9, 10.5, 7), (21, 6.5, 8), (25, 13, 5)])
                for (int n = 0; n < wide * 5; n++)
                {
                    double t = Roll() * 2 - 1, h = Roll();
                    Leaf(cx + t * wide, cy - h * 2.6 * (1 - t * t) + 0.8, 1.5, 1, (Roll() - 0.5) * 1.2, 14 - (1 - h) * 24 + (Roll() - 0.5) * 12);
                }
        }

        /// <summary>Junger Bambus: drei Halme mit Knoten, daran schmale, hängende Blätter.</summary>
        private void Canes()
        {
            foreach (var (x, top, lean) in ((double, double, double)[])[(11, 11, -2.2), (17, 3, 0.6), (21.5, 14, 2.4)])
            {
                Wood(x, 31.5, x + lean, top, 2);
                for (double y = 27 - Roll() * 2; y > top + 1; y -= 5)
                {
                    double at = (31.5 - y) / (31.5 - top), kx = x + lean * at;
                    Dot((int)(kx - 1), (int)y, _bark, 34);
                    Dot((int)kx, (int)y, _bark, 22);
                    Dot((int)(kx - 1), (int)y + 1, _bark, -30);
                    Dot((int)kx, (int)y + 1, _bark, -36);
                    if (at < 0.42) continue;
                    foreach (int side in (int[])[-1, 1])
                    {
                        double l = 2.6 + Roll() * 1.3;
                        Leaf(kx + side * (l + 0.6), y - 1.2 + Roll() * 1.6, l, 0.95, side * (0.35 + Roll() * 0.4), 6 + (Roll() - 0.5) * 18);
                    }
                }
                Leaf(x + lean - 2, top + 0.6, 2.7, 0.95, -0.5, 14);
                Leaf(x + lean + 2, top + 0.4, 2.7, 0.95, 0.5, 8);
                Leaf(x + lean, top - 1.6, 2.4, 0.9, -1.4, 18);
            }
        }

        /// <summary>Gesteckter Samen, der gerade keimt: die leere Schale am Boden, ein dünner Trieb und die ersten Blätter oder Nadeln.</summary>
        public Texel[] Seedling()
        {
            var shell = SeedTone(kind);
            (double, double, double) shoot = (_leaf.R * 0.55 + 74, _leaf.G * 0.55 + 62, _leaf.B * 0.55 + 28);
            bool needles = kind is TreeKind.Pine or TreeKind.Larch or TreeKind.Redwood or TreeKind.BaldCypress or TreeKind.MedCypress;
            double top = needles ? 21 : 18;
            Wood(16, 31.5, 16.4, top, 1, shoot);
            for (int y = 28; y < 32; y++)
            for (int x = 12; x < 19; x++)
            {
                double dx = (x + 0.5 - 14.8) / 2.9, dy = (y + 0.5 - 30.4) / 2.1, d = dx * dx + dy * dy;
                if (d <= 1) Dot(x, y, shell, 8 - dx * 10 - dy * 16 + (Hashing.Unit(seed, x, y, 9) - 0.5) * 18);
            }
            if (needles)
                for (int i = 0; i < 9; i++)
                {
                    double angle = -System.Math.PI * (0.02 + 0.96 * i / 8), l = 5.6 + (i % 3) * 0.8;
                    for (double t = 0.4; t < l; t += 0.5) Dot((int)(16.4 + System.Math.Cos(angle) * t), (int)(top + System.Math.Sin(angle) * t * 0.9), _leaf, 14 - i * 1.6 + t);
                }
            else
            {
                Leaf(12.8, top + 0.6, 3.6, 1.9, 0.32, 16);
                Leaf(20, top + 0.4, 3.6, 1.9, -0.32, 8);
                Leaf(14.9, top - 3, 2.3, 1.3, 1.05, 22);
                Leaf(18, top - 3.2, 2.3, 1.3, -1.05, 16);
            }
            return _px;
        }
    }

    // ---------------- Haut der Samen ----------------

    private static (double R, double G, double B) SeedTone(TreeKind kind) => kind switch
    {
        TreeKind.Birch => (164, 140, 88),
        TreeKind.Pine => (126, 92, 60),
        TreeKind.Maple => (172, 146, 92),
        TreeKind.Larch => (142, 108, 72),
        TreeKind.Walnut => (156, 122, 80),
        TreeKind.Acacia => (110, 78, 50),
        TreeKind.BaldCypress => (120, 122, 88),
        TreeKind.MedCypress => (122, 100, 74),
        TreeKind.Redwood => (128, 84, 58),
        TreeKind.Kapok => (118, 88, 58),
        TreeKind.Ebony => (178, 134, 74),
        TreeKind.Purpleheart => (106, 68, 60),
        _ => (126, 62, 56),
    };

    /// <summary>Womit die Körper der Samen bezogen sind: Schuppen bei den Zapfen, Platten bei den Zypressen, Adern auf den Flügeln, Furchen auf Nüssen und Schoten.</summary>
    private static Texel SeedSkin(TreeKind kind, int px, int py)
    {
        int seed = 14400 + (int)kind * 20;
        double x = px + 0.5, y = py + 0.5, light = Fbm(seed, x, y, 16) * 9 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 14;
        var c = SeedTone(kind);
        switch (kind)
        {
            case TreeKind.Pine or TreeKind.Larch or TreeKind.Birch:
            {
                // Schuppen in versetzten Reihen: oben im Schatten der nächsten, unten eine helle, abstehende Kante
                int high = kind == TreeKind.Birch ? 4 : 8, wide = kind == TreeKind.Birch ? 4 : 8, row = py / high;
                double u = ((x + (row % 2) * wide / 2.0) % wide / wide - 0.5) * 2, v = y % high / high, arc = 1 - 0.55 * u * u;
                light += v > arc ? -34 : v > arc - 0.24 ? 20 : -16 + v * 26;
                if (System.Math.Abs(u) > 0.88) light -= 16;
                break;
            }
            case TreeKind.Redwood or TreeKind.BaldCypress or TreeKind.MedCypress:
            {
                var (d1, d2, _, _, _) = Cells(seed + 3, x, y, 8);
                light += d2 - d1 < 1.1 ? -34 : 10 - d1 * 3.4;
                if (d1 < 0.9) light += 16; // der Nabel jeder Platte
                break;
            }
            case TreeKind.Maple or TreeKind.CrimsonKing:
            {
                double vein = System.Math.Abs((x * 0.55 + y + Value(seed + 3, x, y, 8) * 1.6) % 4 - 2);
                light += vein < 0.55 ? -20 : 6;
                break;
            }
            case TreeKind.Walnut:
            {
                double furrow = System.Math.Abs(Value(seed + 3, x, y, 8) + Value(seed + 4, x, y, 4) * 0.5);
                light += furrow < 0.09 ? -26 : 5;
                if (px % 16 is 7 or 8) light += px % 16 == 7 ? 16 : -20; // die Naht
                break;
            }
            case TreeKind.Ebony:
                light = light * 0.7 + Value(seed + 3, x, y, 16) * 12 + (Hashing.Unit(seed, px, py, 2) < 0.04 ? -24 : 0);
                break;
            default:
            {
                // Schoten: lange Streifen, dazwischen die Beulen der Kerne
                light += System.Math.Sin((y + Value(seed + 3, x, y, 16) * 2) * System.Math.PI / 2) * 6 + System.Math.Cos(x * System.Math.PI / 4) * 8;
                if (Value(seed + 5, x * 0.4, y, 4) > 0.42) light -= 14;
                break;
            }
        }
        double k = 1 + light / 100;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }
}
