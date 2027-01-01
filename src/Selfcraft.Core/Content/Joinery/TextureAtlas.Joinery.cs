using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Pakets Joinery (32 × 32, von oben nach unten): alte und verbrannte Bretter.</summary>
public static partial class TextureAtlas
{
    internal static Texel JoineryTexel(int index, int x, int y) => index switch
    {
        0 => OldPlank(13100, x, y, (146, 124, 98), 0.35),
        1 => OldPlank(13130, x, y, (112, 104, 92), 1),
        2 => BurntPlank(13160, x, y, 4, (136, 96, 64), 0.34, false),
        3 => BurntPlank(13190, x, y, 4, (66, 56, 48), 0.12, true),
        4 => BurntPlank(13220, x, y, 8, (66, 54, 46), 0.0, false),
        5 => BurntPlank(13250, x, y, 8, (52, 48, 46), 0.06, true),
        6 => Web(x, y),
        7 => BarIcon(BarDoorIcon, x, y),
        8 => BarIcon(BarHatchIcon, x, y),
        9 => CinnamonClump(x, y),
        10 => DeerClump(x, y),
        11 => HartClump(x, y),
        12 => CinnamonLeaf(x, y),
        13 => DeerLeaf(x, y),
        14 => HartLeaf(x, y),
        15 => Spike(x, y),
        16 => StickEnd(x, y),
        17 => FreshWood(x, y),
        _ => default,
    };

    // ---------------- Farne ----------------

    /// <summary>
    /// Liegt der Punkt an einem gebogenen Wedel, der bei (x0, y0) in Richtung <paramref name="angle"/> losgeht? Dann wie weit vom Fuß
    /// (<paramref name="along"/>, Bildpunkte) und wie weit neben der Rippe (<paramref name="across"/>, mit Vorzeichen).
    /// </summary>
    private static bool OnFrond(double x, double y, double x0, double y0, double angle, double length, double droop, double reach, out double along, out double across)
    {
        const int steps = 24;
        double px = x0, py = y0, dx = System.Math.Cos(angle), dy = System.Math.Sin(angle), seg = length / steps;
        for (int s = 0; s < steps; s++)
        {
            double a = (x - px) * dx + (y - py) * dy, c = (x - px) * -dy + (y - py) * dx;
            if (a > -0.3 && a < seg + 0.3 && System.Math.Abs(c) < reach)
            {
                along = s * seg + a;
                across = c;
                return true;
            }
            px += dx * seg;
            py += dy * seg;
            dy += droop * 0.05;
            double n = System.Math.Sqrt(dx * dx + dy * dy);
            (dx, dy) = (dx / n, dy / n);
        }
        (along, across) = (0, 0);
        return false;
    }

    private static double Part(double v) => v - System.Math.Floor(v);

    /// <summary>Zimtfarn: eine Vase aus Wedeln mit runden Fiedern, in der Mitte drei zimtbraune Sporenwedel.</summary>
    private static Texel CinnamonClump(int x, int y)
    {
        const int seed = 13400;
        double px = x + 0.5, py = y + 0.5, n = (Hashing.Unit(seed, x, y, 0) - 0.5) * 16;
        foreach (var (bx, top, lean) in ((double, double, double)[])[(13.6, 6, -0.09), (17.2, 3, 0.02), (19.6, 9, 0.14)])
        {
            double up = 31.5 - py, sx = bx + lean * up;
            if (py > top && System.Math.Abs(px - sx) < (py < top + 13 ? 1.4 - System.Math.Max(0, top + 3 - py) * 0.3 : 0.55))
                return py < top + 13 ? Rgb(120 + n, 74 + n * 0.6, 44 + n * 0.3) : Rgb(104 + n, 80 + n, 40);
        }
        for (int k = 0; k < 6; k++)
        {
            double spread = (k - 2.5) / 2.5, angle = -System.Math.PI / 2 + spread * 0.82 + (Hashing.Unit(seed, k, 0, 1) - 0.5) * 0.2;
            double length = 25 + Hashing.Unit(seed, k, 1, 1) * 6 - System.Math.Abs(spread) * 3;
            if (!OnFrond(px, py, 16 + spread * 1.5, 31.5, angle, length, 0.25 + System.Math.Abs(spread) * 0.8, 5, out double a, out double c)) continue;
            double t = a / length, side = System.Math.Abs(c);
            if (side < 0.55 && t < 0.95) return Rgb(122 + n, 108 + n, 46);
            if (t < 0.2) continue;
            double width = 4.6 * System.Math.Sin(System.Math.PI * System.Math.Clamp(t * 0.9 + 0.08, 0, 1));
            double leaflet = Part((a + side * 0.45) / 3.1) - 0.5, edge = side / System.Math.Max(0.1, width);
            if (edge >= 1 || System.Math.Abs(leaflet) * 2.3 > System.Math.Sqrt(1 - edge * edge * edge)) continue;
            double shade = (c > 0 ? 10 : -8) - edge * 12 + t * 16 + n * 0.6;
            return Rgb(96 + shade * 0.8, 152 + shade, 52 + shade * 0.4);
        }
        return default;
    }

    /// <summary>Hirschfarn: flache Rosette aus schmalen, gleichmäßig gekämmten Wedeln, zwei dünne Sporenwedel aufrecht.</summary>
    private static Texel DeerClump(int x, int y)
    {
        const int seed = 13420;
        double px = x + 0.5, py = y + 0.5, n = (Hashing.Unit(seed, x, y, 0) - 0.5) * 12;
        foreach (var (turn, length) in ((double, double)[])[(-0.2, 28), (0.13, 24)])
        {
            if (!OnFrond(px, py, 16, 31.5, -System.Math.PI / 2 + turn, length, 0.12, 2.6, out double a, out double c)) continue;
            if (System.Math.Abs(c) < 0.55) return Rgb(78 + n, 62 + n, 36);
            if (a > 6 && System.Math.Abs(c) < 2.4 - a / length && Part((a - System.Math.Abs(c) * 0.8) / 2.6) < 0.34) return Rgb(128 + n, 114 + n, 44);
        }
        for (int k = 0; k < 8; k++)
        {
            double spread = (k - 3.5) / 3.5, angle = -System.Math.PI / 2 + spread * 1.42 + (Hashing.Unit(seed, k, 0, 1) - 0.5) * 0.16;
            double length = 17 + Hashing.Unit(seed, k, 1, 1) * 6 + System.Math.Abs(spread) * 2;
            if (!OnFrond(px, py, 16 + spread * 2, 31, angle, length, 0.55 + System.Math.Abs(spread) * 0.35, 4, out double a, out double c)) continue;
            double t = a / length, side = System.Math.Abs(c);
            if (side < 0.5) return Rgb(70 + n, 84 + n, 38);
            if (side > 0.6 + 2.9 * System.Math.Sin(System.Math.PI * System.Math.Clamp(t * 0.92 + 0.06, 0, 1)) || Part((a - side * 0.55) / 1.9) > 0.56) continue;
            double shade = (c > 0 ? 14 : -6) - side * 3 + t * 8 + n;
            return Rgb(38 + shade * 0.6, 98 + shade, 42 + shade * 0.5);
        }
        return default;
    }

    /// <summary>Hirschzunge: ungeteilte, glänzende Zungen mit welligem Rand und heller Mittelrippe.</summary>
    private static Texel HartClump(int x, int y)
    {
        const int seed = 13440;
        double px = x + 0.5, py = y + 0.5, n = (Hashing.Unit(seed, x, y, 0) - 0.5) * 9;
        for (int i = 0; i < 6; i++)
        {
            int k = (i * 5) % 6; // außen und innen gemischt übereinander
            double spread = (k - 2.5) / 2.5, angle = -System.Math.PI / 2 + spread * 1.12 + (Hashing.Unit(seed, k, 0, 1) - 0.5) * 0.18;
            double length = 21 + Hashing.Unit(seed, k, 1, 1) * 7 - System.Math.Abs(spread) * 2;
            if (!OnFrond(px, py, 16 + spread * 2, 31.5, angle, length, 0.3 + System.Math.Abs(spread) * 0.75, 4.5, out double a, out double c)) continue;
            double t = a / length, side = System.Math.Abs(c);
            if (t < 0.16)
            {
                if (side < 0.6) return Rgb(96 + n, 92 + n, 42);
                continue;
            }
            double width = 3.2 * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Clamp((t - 0.1) * 1.08, 0.04, 1)), 0.6) + 0.35 * System.Math.Sin(a * 1.25 + k);
            if (side >= width) continue;
            if (side < 0.45) return Rgb(104 + n, 136 + n, 54);
            double shade = (c > 0 ? 18 : -14) + (side > width - 0.9 ? -22 : 0) + (k % 2) * 12 + (System.Math.Abs(c - 1.4) < 0.5 ? 20 : 0) + n;
            return Rgb(66 + shade * 0.7, 138 + shade, 48 + shade * 0.4);
        }
        return default;
    }

    // Einzelne Wedel für Hand und Topf: Stiel in Zeile 16, Spitze in Zeile 30, die Spalten 11 bis 21 (wie die Wedel des Adlerfarns)

    private static Texel CinnamonLeaf(int x, int y)
    {
        if (y is < 16 or > 30 || x is < 11 or > 21) return default;
        int row = y - 16, d = x < 15 ? 15 - x : x - 16;
        double n = (Hashing.Unit(13460, x, y, 0) - 0.5) * 18;
        if (x is 15 or 16 && row <= 13) return Rgb(130 + n, 112 + n, 46);
        int r = row - (x < 15 ? 0 : 1), lobe = (r + 30) % 3;
        double length = 5.4 - System.Math.Max(0, r - 4) * 0.36;
        if (r < 2 || r > 14 || d > length || lobe == 2 && (d > 1.5 || r > 12) || lobe == 0 && d > length - 1) return default;
        return Rgb(96 + n + d * 2, 152 + n - d * 2, 52 + n * 0.4);
    }

    private static Texel DeerLeaf(int x, int y)
    {
        if (y is < 16 or > 30 || x is < 11 or > 21) return default;
        int row = y - 16, d = x < 15 ? 15 - x : x - 16;
        double n = (Hashing.Unit(13470, x, y, 0) - 0.5) * 14;
        if (x is 15 or 16 && row <= 14) return Rgb(72 + n, 86 + n, 38);
        if (row < 2 || (row + (x < 15 ? 0 : 1)) % 2 == 1 || d > 5.2 - System.Math.Abs(row - 6) * 0.34) return default;
        return Rgb(40 + n + (x < 15 ? 0 : 8), 100 + n + (x < 15 ? 0 : 12), 42 + n * 0.5);
    }

    private static Texel HartLeaf(int x, int y)
    {
        if (y is < 16 or > 30 || x is < 11 or > 21) return default;
        int row = y - 16;
        ReadOnlySpan<double> half = [1, 1.5, 2.6, 3.4, 4, 4.5, 4.8, 5.1, 5.1, 4.8, 4.4, 3.8, 3, 2, 1];
        double side = System.Math.Abs(x + 0.5 - 16), width = half[row] + (row is > 3 and < 12 && row % 3 == 0 ? 0.6 : 0), n = (Hashing.Unit(13480, x, y, 0) - 0.5) * 10;
        if (side > width) return default;
        if (side < 0.6) return Rgb(104 + n, 136 + n, 54);
        double shade = (x < 16 ? 12 : -10) + (side > width - 1 ? -22 : 0) + (x == 14 ? 18 : 0) + n;
        return Rgb(66 + shade * 0.7, 138 + shade, 48 + shade * 0.4);
    }

    private static Texel Spike(int x, int y)
    {
        double n = Hashing.Unit(13490, x, y, 0);
        double v = (n - 0.5) * 44 + ((x + y * 2) % 4 == 0 ? -24 : 0);
        return Rgb(118 + v, 72 + v * 0.6, 44 + v * 0.3);
    }

    // ---------------- Stocklage und Pfähle ----------------

    /// <summary>Stirnholz der Stöcke: je acht mal acht Bildpunkte ein Jahresring mit Mark und Rinde, passend zu Stöcken von vier Pixeln.</summary>
    private static Texel StickEnd(int x, int y)
    {
        double n = (Hashing.Unit(13500, x, y, 0) - 0.5) * 16, dx = x % 8 + 0.5 - 4, dy = y % 8 + 0.5 - 4;
        double d = System.Math.Sqrt(dx * dx + dy * dy);
        if (d < 0.9) return Rgb(104 + n, 74 + n, 44);
        if (d > 3.3) return Rgb(92 + n, 66 + n, 42);
        return d is > 2.0 and < 2.5 ? Rgb(168 + n, 130 + n, 82) : Rgb(190 + n, 152 + n * 0.9, 100 + n * 0.6);
    }

    /// <summary>Frisch angespitztes Holz: helle Beilfacetten mit ein paar Fasern.</summary>
    private static Texel FreshWood(int x, int y)
    {
        double n = (Hashing.Unit(13510, x, y, 0) - 0.5) * 14, facet = (Hashing.Unit(13511, x / 5, y / 3, 0) - 0.5) * 28;
        double grain = Hashing.Unit(13512, x / 6, y, 0) < 0.16 ? -26 : 0;
        return Rgb(198 + n + facet + grain, 160 + n + facet + grain, 108 + n * 0.7 + facet * 0.7 + grain);
    }

    // ---------------- Symbole der Gittertüren ----------------

    /// <summary>Wo im Symbol der Gittertür Eisen ist.</summary>
    private static bool BarDoorIcon(int x, int y)
    {
        if (y is < 1 or > 30) return false;
        if (x is >= 5 and <= 7) return y is 5 or 6 or 24 or 25; // Angelbänder
        if (x is < 8 or > 23) return false;
        return x is 8 or 9 or 22 or 23 || y is 1 or 2 or 29 or 30 || y is 15 or 16 || y is 23 // Rahmen und Bänder
            || x is 12 or 13 or 17 or 18 || x is >= 19 and <= 21 && y is >= 17 and <= 20; // Stäbe und Schloss
    }

    /// <summary>Die Gitterfalltür schräg von oben: hinten schmaler als vorn.</summary>
    private static bool BarHatchIcon(int x, int y)
    {
        if (y is 6 or 7) return x is >= 9 and <= 11 or >= 20 and <= 22; // Angeln
        if (y is < 8 or > 26) return false;
        int left = 6 - (System.Math.Min(y, 24) - 8) / 4, right = 31 - left;
        if (x < left || x > right) return false;
        if (y >= 25) return true; // Stärke des Rahmens
        if (x < left + 2 || x > right - 2 || y <= 9 || y >= 23 || y is 15 or 16) return true;
        double u = (x + 0.5 - left) / (right - left + 1);
        if (System.Math.Abs(u - 0.27) < 0.045 || System.Math.Abs(u - 0.5) < 0.045 || System.Math.Abs(u - 0.73) < 0.045) return true;
        return y is >= 19 and <= 20 && x is >= 13 and <= 18; // Griff
    }

    /// <summary>Geschmiedetes Eisen nach einer Maske: oben und links heller Grat, unten und rechts dunkle Kante.</summary>
    private static Texel BarIcon(Func<int, int, bool> mask, int x, int y)
    {
        if (!mask(x, y)) return default;
        bool Solid(int ax, int ay) => ax is >= 0 and < 32 && ay is >= 0 and < 32 && mask(ax, ay);
        double v = 98 + (Hashing.Unit(13310, x, y, 0) - 0.5) * 20;
        if (!Solid(x - 1, y) || !Solid(x, y - 1)) v += 52;
        else if (!Solid(x + 1, y) || !Solid(x, y + 1)) v -= 42;
        return Rgb(v, v + 2, v + 10);
    }

    /// <summary>Fäden des Netzes, von (x0, y0) nach (x1, y1).</summary>
    private static readonly (double X0, double Y0, double X1, double Y1)[] WebThreads = SpinWeb();

    private static (double, double, double, double)[] SpinWeb()
    {
        const int seed = 13300, spokes = 8;
        var threads = new List<(double, double, double, double)>();
        const double cx = 15, cy = 14;
        double Angle(int i) => (i + (Hashing.Unit(seed, i, 0, 1) - 0.5) * 0.45) * System.Math.PI * 2 / spokes;
        (double X, double Y) At(int i, double r) => (cx + System.Math.Cos(Angle(i)) * r, cy + System.Math.Sin(Angle(i)) * r);
        for (int i = 0; i < spokes; i++)
        {
            var (x, y) = At(i, 26); // bis an den Rand: die Ankerfäden
            threads.Add((cx, cy, x, y));
        }
        // Ringe: Sehnen von Speiche zu Speiche, jede etwas zur Mitte durchhängend, ein paar gerissen
        double[] radii = [4, 8.4, 12.8];
        for (int ring = 0; ring < radii.Length; ring++)
            for (int i = 0; i < spokes; i++)
            {
                if (ring > 0 && Hashing.Unit(seed, i, ring, 2) < 0.14) continue;
                double r = radii[ring] + (Hashing.Unit(seed, i, ring, 3) - 0.5) * 1.6;
                var (ax, ay) = At(i, r);
                var (bx, by) = At((i + 1) % spokes, radii[ring] + (Hashing.Unit(seed, (i + 1) % spokes, ring, 3) - 0.5) * 1.6);
                double mx = (ax + bx) / 2 + (cx - (ax + bx) / 2) * 0.16, my = (ay + by) / 2 + (cy - (ay + by) / 2) * 0.16;
                threads.Add((ax, ay, mx, my));
                threads.Add((mx, my, bx, by));
            }
        return [.. threads];
    }

    private static Texel Web(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, near = 9;
        foreach (var (x0, y0, x1, y1) in WebThreads)
        {
            double dx = x1 - x0, dy = y1 - y0, len = dx * dx + dy * dy;
            double t = len > 0 ? System.Math.Clamp(((px - x0) * dx + (py - y0) * dy) / len, 0, 1) : 0;
            near = System.Math.Min(near, System.Math.Sqrt((px - x0 - dx * t) * (px - x0 - dx * t) + (py - y0 - dy * t) * (py - y0 - dy * t)));
        }
        if (near > 0.47) return default;
        double shine = (Hashing.Unit(13301, x, y, 0) - 0.5) * 44;
        return Rgb(188 + shine, 192 + shine, 198 + shine);
    }

    /// <summary>
    /// Verwitterte Bretter, vier Lagen zu acht Zeilen: ausgebleicht, mit Trockenrissen, rostigen Nagelköpfen an versetzten Stößen; je älter, desto grauer,
    /// mit ausgebrochenen Kanten und grünlichen Flecken.
    /// </summary>
    private static Texel OldPlank(int seed, int x, int y, (int R, int G, int B) c, double age)
    {
        int board = y / 8, row = y % 8;
        var (along, length, piece) = Butts(seed, board, Hashing.Unit(seed, board, 0, 1), x);
        // ausgebrochene Unterkante: an ein paar Stellen klafft die Fuge weiter
        int gap = Hashing.Unit(seed, x / 3, board, 2) < 0.1 + age * 0.16 ? 2 : 1;
        if (row >= 8 - gap) return Lit((52, 42, 34), (Hashing.Unit(seed, x, y, 3) - 0.5) * 24);
        if (along == 0) return Lit((58, 47, 38), (Hashing.Unit(seed, x, y, 4) - 0.5) * 20);
        if ((along == 2 || along == length - 3) && row == 3) return Lit((96, 66, 48), (Hashing.Unit(seed, board * 2 + piece, along, 5) - 0.5) * 30); // rostiger Nagel
        if ((along == 2 || along == length - 3) && row == 4) return Lit((58, 40, 30), 0);
        var t = Beam(seed + board * 7 + piece * 311, x, y + board * 3, c, 1.2, age < 0.5);
        double light = (row == 0 ? 14 : row == 7 - gap ? -16 : 0) + BoardTone(seed, board, piece) * 15;
        // ausgebleichte Stellen
        light += System.Math.Max(0, Fbm(seed + 8, x, y, 16)) * 26;
        // Risse längs der Faser
        if (Hashing.Unit(seed, (x + board * 5) / 6, y, 7) < 0.035 + age * 0.06) light -= 38;
        double k = System.Math.Max(0.3, 1 + light / 140);
        double r = t.R * k, g = t.G * k, b = t.B * k;
        if (age > 0.5 && Fbm(seed + 20, x, y, 8) > 0.34 && Hashing.Unit(seed, x, y, 9) < 0.75) (r, g, b) = (r * 0.82 + 4, g * 0.95 + 8, b * 0.72); // Stockflecken, Moos
        return Rgb(r, g, b);
    }

    /// <summary>
    /// Verbrannte Bretter, <paramref name="height"/> Zeilen breit: angesengt mit schwarzen Zungen von den Kanten her (<paramref name="scorch"/>), oder verkohlt
    /// mit den Rissfeldern der Kohle (<paramref name="cracked"/>) und hellen Ascheflecken.
    /// </summary>
    private static Texel BurntPlank(int seed, int x, int y, int height, (int R, int G, int B) c, double scorch, bool cracked)
    {
        int board = y / height, row = y % height;
        var (along, _, piece) = Butts(seed, board, Hashing.Unit(seed, board, 0, 1), x);
        if (row == height - 1) return Lit((22, 18, 16), (Hashing.Unit(seed, x, y, 3) - 0.5) * 16);
        if (along == 0 && (height > 4 || board % 2 == 0)) return Lit((26, 21, 18), 0);
        var t = Beam(seed + board * 7 + piece * 311, x, y + board * 3, c, cracked ? 0.6 : 1.1, false);
        double light = (row == 0 ? 12 : row == height - 2 ? -12 : 0) + BoardTone(seed, board, piece) * 12;
        double r = t.R, g = t.G, b = t.B;
        if (scorch > 0 && Fbm(seed + 11, x * 0.8, y, 8) + (row is 0 ? 0.12 : 0) > 0.5 - scorch) (r, g, b) = (r * 0.45 + 10, g * 0.42 + 8, b * 0.42 + 8);
        if (cracked)
        {
            // Kohle reißt quer zur Faser in Schollen: schwarze Risse, daneben ein Grat mit Asche, die Schollen verschieden hell
            bool Crack(int at)
            {
                // drei oder vier Risse je Brett, nie dicht beieinander; auf schmalen Brettern nur zwei, sonst sähe es nach Ziegeln aus
                int v = Wrap(at, TileSize), c = (int)(Hashing.Unit(seed, board, 0, 13) * (height > 4 ? 6 : 14)), apart = height > 4 ? 7 : 14;
                for (int i = 1; c < v; i++) c += apart + (int)(Hashing.Unit(seed, board, i, 13) * 6);
                return c == v;
            }
            int shift = row >= height / 2 && Hashing.Unit(seed, board, 0, 12) < 0.7 ? 1 : 0; // die Risse knicken in der Mitte des Bretts
            if (Crack(x + shift) || height > 4 && row == 3 && Hashing.Unit(seed, x / 7, board, 17) < 0.45)
                return Lit((14, 11, 10), (Hashing.Unit(seed, x, y, 14) - 0.5) * 12);
            int scale = 0;
            for (int at = 0; at <= x; at++)
                if (Crack(at)) scale++;
            light += (Hashing.Unit(seed, scale, board, 15) - 0.5) * 34;
            if (Crack(x + shift - 1) || row == 0) light += height > 4 ? 36 : 24; // Grat
            if (row == height - 2) light -= 16;
            if (Hashing.Unit(seed, x / 2, y, 16) < (height > 4 ? 0.06 : 0.035)) (r, g, b) = (r + 52, g + 50, b + 50); // Asche
        }
        double k = System.Math.Max(0.3, 1 + light / 130);
        return Rgb(r * k, g * k, b * k);
    }
}
