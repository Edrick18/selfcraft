using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln des Pakets Dyeing, 32 × 32, selbst gemalt: Färbepflanzen, Seide in allen Farben, die Brühen im Kessel, Seife und Kleinkram. Sie liegen bei denen der
/// Inhaltspakete (<see cref="ContentPack.TileCount"/>) und behalten ihre Farbe.
/// </summary>
public static class DyeingTiles
{
    /// <summary>Krapp, Waid, Wau: je fünf Stufen, mit durchsichtigem Grund.</summary>
    public const int Crops = 0;

    /// <summary>Seidenstoff und Seidenfaden, ungefärbt und in jedem Ton.</summary>
    public const int SilkCloth = 15, SilkThread = SilkCloth + DyeingIds.Hues;

    /// <summary>Sud je Färbepflanze, dünn und kräftig (die Küpe ist der des Waids); Seifenlauge, Lauge, Seifenmasse.</summary>
    public const int Baths = SilkThread + DyeingIds.Hues, Suds = Baths + 14, Lye = Suds + 1, SoapMass = Suds + 2;

    /// <summary>Seife je Duft; Tuch aus der Küpe, gelbgrün und grün.</summary>
    public const int Soap = Suds + 3, Airing = Soap + DyeingIds.Scents;

    public const int MadderRoot = Airing + 2, WoadLeaf = MadderRoot + 1, WeldSpike = MadderRoot + 2, Husk = MadderRoot + 3, OnionSkin = MadderRoot + 4, WoadBall = MadderRoot + 5, Soda = MadderRoot + 6,
        Worm = MadderRoot + 7, Cocoon = MadderRoot + 8, Eggs = MadderRoot + 9, CutLeaf = MadderRoot + 10;

    public const int Count = CutLeaf + 1;

    public static int Tile(int k) => ContentPacks.Of(ContentId.Dyeing).FirstTile + k;

    public static bool IsTile(int tile) => ContentPacks.Of(ContentId.Dyeing).FirstTile is var first && tile >= first && tile < first + Count;

    /// <summary>Kachel des Sudes (<paramref name="strength"/> 0 bis 3).</summary>
    public static int Bath(DyePlant plant, int strength) => Tile(Baths + ((int)plant - 1) * 2 + (strength >= 2 ? 1 : 0));

    public static int Silk(byte hue) => Tile(SilkCloth + (hue <= Shades.Count ? hue : 0));
    public static int Thread(byte hue) => Tile(SilkThread + (hue <= Shades.Count ? hue : 0));

    /// <summary>Dieselbe Seide in einer anderen Farbe; null: keine Seide dieses Pakets.</summary>
    public static int? Dyed(int tile, Dye d)
    {
        int k = tile - ContentPacks.Of(ContentId.Dyeing).FirstTile;
        return k is >= SilkCloth and < Baths ? tile - (k - SilkCloth) % DyeingIds.Hues + 1 + (int)d : null;
    }

    // ---------------- Malen ----------------

    private static byte B(double v) => (byte)System.Math.Clamp(v, 0, 255);

    private static Texel Lit(int rgb, double k, double add = 0) => (B((rgb >> 16 & 255) * k + add), B((rgb >> 8 & 255) * k + add), B((rgb & 255) * k + add), 255);

    private static int Mix(int a, int b, double t)
    {
        int C(int s) => (int)((a >> s & 255) + ((b >> s & 255) - (a >> s & 255)) * t);
        return C(16) << 16 | C(8) << 8 | C(0);
    }

    private static double U(int x, int y, int salt) => Hashing.Unit(25900 + salt, x, y, 7);

    private static int Rgb(Dye d) { var (r, g, b) = Dyes.Rgb(d); return r << 16 | g << 8 | b; }

    /// <summary>Weicher Fleck 0 bis 1 über <paramref name="cell"/> Bildpunkte, an den Rändern nahtlos.</summary>
    private static double Soft(int x, int y, int cell, int salt)
    {
        int n = 32 / cell;
        double fx = (double)x / cell, fy = (double)y / cell;
        int ix = (int)fx, iy = (int)fy;
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double P(int a, int b) => U(a % n, b % n, salt);
        return (P(ix, iy) * (1 - tx) + P(ix + 1, iy) * tx) * (1 - ty) + (P(ix, iy + 1) * (1 - tx) + P(ix + 1, iy + 1) * tx) * ty;
    }

    private static readonly Lazy<Texel[][]> Plants = new(() => [.. Enumerable.Range(0, 15).Select(i => DyePlantArt.Paint(i / 5, i % 5))]);

    /// <summary>Farbe der Rohseide und des ungefärbten Stoffs.</summary>
    private const int RawSilk = 0xEDE3CC, PlainCloth = 0xEFE8D8;

    public static Texel Texel(int k, int x, int y)
    {
        if (k < SilkCloth) return Plants.Value[k][y * 32 + x];
        if (k < SilkThread) return Cloth(k == SilkCloth ? PlainCloth : Rgb((Dye)(k - SilkCloth - 1)), x, y);
        if (k < Baths) return Strand(k == SilkThread ? RawSilk : Rgb((Dye)(k - SilkThread - 1)), x, y);
        if (k < Suds) return Brew((DyePlant)((k - Baths) / 2 + 1), (k - Baths) % 2 == 1, x, y);
        if (k >= Soap && k < Airing) return Bar(k - Soap, x, y);
        switch (k)
        {
            case Suds: // Schaum: dicht an dicht runde Blasen
            {
                var (d, size) = Nearest(x, y, 5, 31);
                double rim = System.Math.Clamp(d / 3.2, 0, 1);
                return Lit(0xE9EEEA, 0.9 + rim * 0.06 - (rim > 0.82 ? 0.17 : 0) + (size - 0.5) * 0.05, d < 0.9 ? 12 : 0);
            }
            case Lye: return Lit(Mix(0x86896F, 0xA9AA8C, Soft(x, y, 8, 32)), 0.96 + U(x, y, 33) * 0.05);
            case SoapMass: return Lit(Mix(0xDCCDA2, 0xF0E6C8, Soft(x, y, 8, 34)), 0.95 + 0.07 * Soft(x, y, 4, 35) + U(x, y, 36) * 0.02);
            case Airing: return Linen(0xA9AE58, x, y);
            case Airing + 1: return Linen(0x5F8B70, x, y);
            case MadderRoot: // runzlige rotbraune Rinde
                return Lit(Mix(0x7A2E1E, 0xB0543A, Soft(x, y, 4, 40)), (y % 5 == 0 && U(x / 6, y / 5, 41) > 0.3 ? 0.72 : 1) * (0.92 + U(x / 3, y, 42) * 0.16));
            case WoadLeaf: // blaugrünes Blatt mit heller Rippe
            {
                double rib = System.Math.Abs(x - 15.5), vein = (y + (int)(rib * 0.8)) % 7;
                return Lit(rib < 1.4 ? 0xA9BD93 : vein < 1 ? 0x6D8C73 : Mix(0x45685A, 0x587E6B, Soft(x, y, 8, 43)), 0.95 + U(x, y, 44) * 0.1);
            }
            case WeldSpike: // dichte kleine Blüten
            {
                var (d, s) = Nearest(x, y, 4, 45);
                return Lit(d < 1.1 ? 0xD9CB62 : s > 0.45 ? 0xA9AE4C : 0x7F9443, 0.92 + U(x, y, 46) * 0.14);
            }
            case Husk: // grünschwarze, aufgesprungene Schale
                return Lit(Mix(0x3A3A22, 0x66602E, Soft(x, y, 8, 47)), (U(x / 2, y / 2, 48) < 0.16 ? 0.68 : 1) * (0.9 + U(x, y, 49) * 0.2));
            case OnionSkin: // papierdünn, mit Längsadern
                return Lit(Mix(0xB0642A, 0xDB9A4C, Soft(x, y, 8, 50)), (x % 5 == 0 ? 0.8 : x % 5 == 1 ? 1.1 : 1) * (0.95 + U(x, y / 5, 51) * 0.1));
            case WoadBall: // gestampftes, angetrocknetes Blatt
                return Lit(Mix(0x3E5248, 0x6F7F63, Soft(x, y, 4, 52)), 0.86 + U(x / 2, y / 2, 53) * 0.26);
            case Soda: return Lit(Mix(0xD3D1C6, 0xF3F1EA, Soft(x, y, 4, 54)), (x + y * 2 + (int)(U(x / 6, y / 6, 55) * 8)) % 11 == 0 ? 0.86 : 1);
            case Worm: // Ringe und die blassen Punkte an den Seiten
                return Lit(x % 8 == 0 ? 0xB9AE96 : Mix(0xE9E2CF, 0xF6F1E4, Soft(x, y, 8, 56)), y % 16 == 7 && x % 8 is 3 or 4 ? 0.62 : 0.97 + U(x, y, 57) * 0.04);
            case Cocoon: // kreuz und quer gesponnen
                return Lit(Mix(0xE4D9B8, 0xFBF6E6, Soft(x, y, 8, 58)), ((x + y) % 5 == 0 || (x - y + 64) % 7 == 0 ? 0.93 : 1.0) + U(x, y, 59) * 0.03);
            case Eggs: // gelbgraue Körnchen auf grobem Papier
            {
                var (d, s) = Nearest(x, y, 3, 60);
                return d < 1.15 ? Lit(Mix(0x6E6A5E, 0xA79A72, s), 1) : Lit(0xD9CBA6, 0.93 + U(x, y / 3, 61) * 0.1);
            }
            default: // CutLeaf: geschnittenes Maulbeerlaub
            {
                var (d, s) = Nearest(x, y, 6, 62);
                return Lit(d < 0.7 ? 0xA5BE74 : Mix(0x4F7A34, 0x7BA24B, s), 0.92 + U(x, y, 63) * 0.14);
            }
        }
    }

    /// <summary>Abstand zum nächsten verstreuten Punkt (Raster <paramref name="cell"/>, nahtlos nur ungefähr) und dessen Würfelwurf.</summary>
    private static (double Distance, double Dice) Nearest(int x, int y, int cell, int salt)
    {
        double best = 99, dice = 0;
        int cx = x / cell, cy = y / cell;
        for (int i = cx - 1; i <= cx + 1; i++)
        for (int j = cy - 1; j <= cy + 1; j++)
        {
            double px = (i + 0.2 + 0.6 * U(i, j, salt)) * cell, py = (j + 0.2 + 0.6 * U(i, j, salt + 100)) * cell, d = System.Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
            if (d < best) (best, dice) = (d, U(i, j, salt + 200));
        }
        return (best, dice);
    }

    /// <summary>Seidenstoff: feiner Köper, darüber ein breiter weicher Glanz in Falten.</summary>
    private static Texel Cloth(int rgb, int x, int y)
    {
        double sheen = System.Math.Sin((x + 2.6 * Soft(x, y, 8, 20)) * System.Math.PI / 8) * 0.5 + System.Math.Sin((x * 2 + y) * System.Math.PI / 16) * 0.28;
        double k = 0.97 + sheen * 0.1 + ((x + y) % 2 == 0 ? 0.012 : -0.012) + (U(x, y / 6, 21) - 0.5) * 0.03;
        return Lit(rgb, k, System.Math.Max(0, sheen - 0.35) * 34);
    }

    /// <summary>Feine Fäden nebeneinander, glänzend.</summary>
    private static Texel Strand(int rgb, int x, int y)
    {
        double lane = (y + 0.6 * System.Math.Sin(x * System.Math.PI / 16)) % 3 / 3, shine = System.Math.Sin(x * System.Math.PI / 8 + y * 0.2);
        return Lit(rgb, 0.86 + 0.18 * System.Math.Sin(lane * System.Math.PI) + 0.06 * shine + (U(x / 5, y, 22) - 0.5) * 0.05, shine > 0.6 ? 9 : 0);
    }

    private static Texel Linen(int rgb, int x, int y) =>
        Lit(rgb, ((x / 2 + y / 2) % 2 == 0 ? 1.03 : 0.96) + (U(x, y / 3, 23) - 0.5) * 0.08 + (Soft(x, y, 8, 24) - 0.5) * 0.2);

    /// <summary>Der Sud: trüb, mit Schlieren; der dünne lässt das Wasser durchscheinen. Auf der Küpe schwimmt ein kupfrig blauer Schaum.</summary>
    private static Texel Brew(DyePlant plant, bool strong, int x, int y)
    {
        if (plant == DyePlant.Woad)
        {
            double scum = Soft(x, y, 8, 25) * 0.7 + Soft(x, y, 4, 26) * 0.3;
            return strong && scum > 0.56 ? Lit(Mix(0x2C3F6B, 0x7C5A6E, (scum - 0.56) * 3), 0.95 + U(x, y, 27) * 0.12) : Lit(Mix(0x6E7A33, 0xA3A348, Soft(x, y, 8, 28)), 0.95 + U(x, y, 29) * 0.06);
        }
        var steps = DyeKettle.Of(plant)!.Steps;
        int tone = Rgb(steps[strong ? steps.Length - 1 : 0]);
        if (plant is DyePlant.Madder or DyePlant.Berries && !strong) tone = Mix(tone, 0x9C5A4A, 0.3);
        int dark = Mix(tone, 0x2A1C14, strong ? 0.42 : 0.3), light = Mix(tone, 0xB9A184, strong ? 0.05 : 0.18);
        double swirl = Soft(x, y, 8, 30 + (int)plant) * 0.65 + Soft(x, y, 4, 40 + (int)plant) * 0.35;
        return Lit(Mix(dark, light, swirl), 0.97 + U(x, y, 30) * 0.05);
    }

    /// <summary>Ein Stück Seife: glatt, mit Schlieren und den Krümeln seiner Kräuter.</summary>
    private static Texel Bar(int scent, int x, int y)
    {
        int rgb = SoapWorks.Scents[scent].Rgb;
        double k = 0.95 + 0.09 * Soft(x, y, 8, 64 + scent) + (U(x, y, 68) - 0.5) * 0.03;
        if (scent > 0 && U(x / 2, y / 2, 69 + scent) > 0.93) return Lit(scent == 1 ? 0x7C6A9E : scent == 2 ? 0x8A9A5A : 0x9A6430, k);
        return Lit(rgb, k);
    }
}

/// <summary>Malt die Färbepflanzen mit Stängeln, Blättern und Blüten auf durchsichtigen Grund.</summary>
internal static class DyePlantArt
{
    private sealed class Sheet(int seed)
    {
        public readonly Texel[] Pixels = new Texel[32 * 32];

        private void Put(int x, int y, int rgb, double k)
        {
            if (x is < 0 or > 31 || y is < 0 or > 31) return;
            k *= 0.94 + Hashing.Unit(25970, x, y, seed) * 0.12;
            Pixels[y * 32 + x] = ((byte)System.Math.Min(255, (rgb >> 16 & 255) * k), (byte)System.Math.Min(255, (rgb >> 8 & 255) * k), (byte)System.Math.Min(255, (rgb & 255) * k), 255);
        }

        public void Line(double x0, double y0, double x1, double y1, double wide, int rgb)
        {
            int n = (int)(System.Math.Max(System.Math.Abs(x1 - x0), System.Math.Abs(y1 - y0)) * 2) + 1;
            for (int i = 0; i <= n; i++)
            {
                double x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n;
                for (double w = -(wide - 1) / 2; w <= (wide - 1) / 2 + 0.01; w += 1) Put((int)System.Math.Floor(x + w), (int)System.Math.Floor(y), rgb, w < 0 ? 0.9 : 1.05);
            }
        }

        /// <summary>Ein spitz zulaufendes Blatt vom Fuß (x | y) in Richtung <paramref name="angle"/> (Grad, 90 nach oben), am Ende <paramref name="bend"/> Bildpunkte abgesenkt.</summary>
        public void Leaf(double x, double y, double angle, double length, double width, int rgb, int rib, double bend = 0, double widest = 0.55)
        {
            double a = angle * System.Math.PI / 180, dx = System.Math.Cos(a), dy = -System.Math.Sin(a);
            int n = (int)(length * 2) + 1;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, half = width / 2 * (t < widest ? System.Math.Sqrt(t / widest) : System.Math.Sqrt((1 - t) / (1 - widest)));
                double cx = x + dx * length * t, cy = y + dy * length * t + bend * t * t;
                for (double w = -half; w <= half; w += 0.5)
                    Put((int)System.Math.Floor(cx - dy * w), (int)System.Math.Floor(cy + dx * w), System.Math.Abs(w) < 0.5 && width > 2.4 ? rib : rgb, w * dx > 0 ? 0.86 : 1.04);
            }
        }

        public void Dot(double x, double y, double r, int rgb)
        {
            for (int j = (int)(y - r); j <= y + r; j++)
            for (int i = (int)(x - r); i <= x + r; i++)
                if ((i + 0.5 - x) * (i + 0.5 - x) + (j + 0.5 - y) * (j + 0.5 - y) <= r * r + 0.1) Put(i, j, rgb, i < x && j < y ? 1.12 : 0.94);
        }
    }

    public static Texel[] Paint(int kind, int stage)
    {
        var s = new Sheet(kind * 10 + stage);
        double U(int i, int salt) => Hashing.Unit(25980 + salt, i, kind, stage);
        if (kind == 0) Madder(s, stage, U);
        else if (kind == 1) Woad(s, stage, U);
        else Weld(s, stage, U);
        return s.Pixels;
    }

    /// <summary>Krapp: dünne, kantige Triebe, in Abständen ein Kranz lanzettlicher Blätter; oben gelbgrüne Blütchen, reif rotschwarze Beeren.</summary>
    private static void Madder(Sheet s, int stage, Func<int, int, double> u)
    {
        int stems = stage == 0 ? 2 : stage == 1 ? 3 : 5;
        double high = new double[] { 7, 13, 19, 25, 28 }[stage];
        int green = 0x5E8038, pale = 0x86A255, stalk = 0x7C8B4A;
        for (int i = 0; i < stems; i++)
        {
            double foot = 16 + (i - (stems - 1) / 2.0) * 2.2, h = high * (0.72 + 0.28 * u(i, 1)), lean = (i - (stems - 1) / 2.0) * (2.2 + u(i, 2) * 1.4);
            double px = foot, py = 31.5;
            int whorls = System.Math.Max(1, (int)(h / 5));
            for (int w = 1; w <= whorls; w++)
            {
                double t = (double)w / whorls, x = foot + lean * t * (0.6 + 0.6 * t), y = 31.5 - h * t;
                s.Line(px, py, x, y, 1, stalk);
                (px, py) = (x, y);
                double len = (w == whorls ? 3.2 : 4.6) * (stage == 0 ? 0.8 : 1);
                foreach (double a in (double[])[12, 168, 52, 128]) s.Leaf(x, y, a + (u(i * 9 + w, 3) - 0.5) * 16, len, 1.9, a is 12 or 168 ? green : pale, pale, 0.7);
                if (stage >= 3 && w >= whorls - 1)
                    for (int k = 0; k < 3; k++)
                    {
                        double bx = x + (u(i * 9 + w, 4 + k) - 0.5) * 7, by = y - 1 - u(i * 9 + w, 7 + k) * 2.4;
                        s.Dot(bx, by, stage == 4 ? 1.15 : 0.7, stage == 4 ? (k == 0 ? 0x8C2A22 : 0x33202A) : 0xD6CF76);
                    }
            }
        }
    }

    /// <summary>Waid: eine dichte Rosette langer blaugrüner Blätter; zuletzt Stängel mit leuchtend gelben Rispen.</summary>
    private static void Woad(Sheet s, int stage, Func<int, int, double> u)
    {
        int deep = 0x3F6658, mid = 0x557F6B, rib = 0xA4BA94;
        int leaves = new[] { 4, 6, 8, 9, 9 }[stage];
        double length = new[] { 6.0, 10, 14.5, 15, 15 }[stage];
        if (stage >= 3)
            for (int i = 0; i < (stage == 3 ? 2 : 3); i++)
            {
                double h = (stage == 3 ? 21 : 27) + u(i, 1) * 3, x = 16 + (i - 1) * 3.4, top = 31 - h;
                s.Line(16 + (i - 1) * 0.8, 31, x, top, 1, 0x7E9460);
                for (int k = 0; k < (stage == 3 ? 5 : 11); k++)
                {
                    double t = u(i * 20 + k, 2), side = (u(i * 20 + k, 3) - 0.5) * 9 * (0.35 + t), by = top + t * 9;
                    s.Line(x, by + 2.5, x + side, by, 1, 0x93A35A);
                    s.Dot(x + side, by, stage == 3 ? 0.75 : 1.2, k % 3 == 0 ? 0xF0D85A : 0xD9B93A);
                }
                s.Leaf(x - 0.4, top + 13, 58, 5, 2, mid, rib);
                s.Leaf(x + 0.4, top + 16, 122, 5, 2, deep, rib);
            }
        for (int i = 0; i < leaves; i++)
        {
            double t = leaves == 1 ? 0.5 : (double)i / (leaves - 1), a = 14 + 152 * t + (u(i, 5) - 0.5) * 9;
            s.Leaf(16 + (0.5 - t) * -3, 31, a, length * (0.84 + 0.2 * u(i, 6)), stage == 0 ? 2.6 : 4.2, i % 2 == 0 ? deep : mid, rib, System.Math.Abs(t - 0.5) * 5, 0.62);
        }
    }

    /// <summary>Wau: schmale Blätter am Fuß, darüber schlanke hohe Ähren mit gelbgrünen Blüten.</summary>
    private static void Weld(Sheet s, int stage, Func<int, int, double> u)
    {
        int green = 0x5F8A3E, light = 0x86A950, rib = 0xA8C06C;
        int leaves = stage == 0 ? 5 : 8;
        for (int i = 0; i < leaves; i++)
        {
            double t = (double)i / (leaves - 1);
            s.Leaf(16, 31.5, 16 + 148 * t, (stage == 0 ? 6 : 8.5) * (0.85 + u(i, 1) * 0.3), 1.9, i % 2 == 0 ? green : light, rib, System.Math.Abs(t - 0.5) * 3);
        }
        if (stage == 0) return;
        int spikes = stage < 3 ? 3 : 4;
        double high = new double[] { 0, 12, 19, 26, 30 }[stage];
        for (int i = 0; i < spikes; i++)
        {
            double h = high * (0.74 + 0.26 * u(i, 2)), x0 = 16 + (i - (spikes - 1) / 2.0) * 1.6, x1 = 16 + (i - (spikes - 1) / 2.0) * 6.2, top = 31 - h;
            s.Line(x0, 31, x1, top, 1, light);
            for (int k = 1; k < 6; k++) s.Leaf(x0 + (x1 - x0) * k / 8.0, 31 - h * k / 8.0, k % 2 == 0 ? 36 : 144, 4, 1.4, green, rib);
            if (stage < 2) continue;
            double flower = h * (stage == 2 ? 0.3 : 0.55);
            for (double d = 0; d < flower; d += 1)
            {
                double t = d / h, cx = x1 + (x0 - x1) * t, cy = top + d, half = System.Math.Min(1.7, 0.4 + d * 0.28);
                for (double w = -half; w <= half; w += 1)
                    s.Dot(cx + w, cy, 0.6, stage == 4 ? (u((int)(d * 7 + w * 3 + i * 50), 3) > 0.45 ? 0xD8C64E : 0xAEB04A) : u((int)(d * 7 + w * 3 + i * 50), 3) > 0.6 ? 0xC9C25C : 0x8FA64A);
            }
        }
    }
}
