using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>
/// Die Kacheln des Obstgartens, 32 × 32, selbst gemalt: Rinde, Schnittfläche, Bast, kahle und tote Zweige, die Haut der zwölf Früchte, je Sorte Laub (auch mit Blüten,
/// jungen und reifen Früchten) und die Spiegel von Saft, Wein und Öl.
/// </summary>
public static class OrchardArt
{
    public const int Bark = 0, BarkEnd = 1, Wrap = 2, Bare = 3, Dead = 4, Skins = 5, Leaves = Skins + FruitTrees.Count, LeafKinds = 4,
        JuiceSurface = Leaves + FruitTrees.Count * LeafKinds, WineSurface = JuiceSurface + 9, OilSurface = WineSurface + 9, BrandySurface = OilSurface + 1,
        Mulberry = BrandySurface + 12, Count = Mulberry + 1 + LeafKinds; // Haut und Laub der Maulbeere (Paket Dyeing), hinten angehängt

    /// <summary>Haut der Frucht.</summary>
    public static int Skin(FruitKind kind) => kind == FruitKind.Mulberry ? Mulberry : Skins + (int)kind;

    /// <summary>Die Atlaskachel der Schale dieser Frucht, -1 für alles andere (Obstpresse, Pastete).</summary>
    public static int SkinOf(ushort id) => OrchardItems.FruitOf(id) is { } kind ? ContentPacks.Of(ContentId.Orchard).FirstTile + Skin(kind) : -1;

    /// <summary>Laub der Sorte: 0 nur Blätter, 1 mit Blüten, 2 mit jungen, 3 mit reifen Früchten.</summary>
    public static int Leaf(FruitKind kind, int look) => (kind == FruitKind.Mulberry ? Mulberry + 1 : Leaves + (int)kind * LeafKinds) + look;

    private readonly record struct Look(int Leaf, int Blossom, int Unripe, int Ripe, double Fruit, int Fruits, bool Long);

    // Laubgrün, Blüten, junge und reife Früchte, Halbmesser und Zahl der Früchte je Kachel, längliche Blätter
    private static readonly Look[] Looks =
    [
        new(0x4E8A36, 0xF6C8D8, 0xB8C24A, 0xE8707E, 3.3, 6, false),  // Rosenapfel
        new(0x45802F, 0xFBEFF0, 0xB2B43C, 0xC82828, 3.3, 6, false),  // Rotapfel
        new(0x548E34, 0xFBF4E4, 0xB6C83A, 0xF0C42C, 3.3, 6, false),  // Gelbapfel
        new(0x3E7C34, 0xFAE0EA, 0xC8B43C, 0xB4122C, 2.4, 9, false),  // Kirsche
        new(0x2F6E38, 0xE8D47C, 0x9CB044, 0xF09A24, 3.4, 5, true),   // Mango
        new(0x7A9468, 0xEEE8C0, 0xA2B048, 0x4A2A50, 2.0, 10, true),  // Olive
        new(0x2E6B2A, 0xFFFFF4, 0x86A82C, 0xF28614, 3.2, 6, false),  // Orange
        new(0x55903A, 0xF590B0, 0xC0BC52, 0xF0864A, 3.1, 6, true),   // Pfirsich
        new(0x3F7A32, 0xFFFFFF, 0xA8B83E, 0xC4C23C, 3.0, 6, false),  // Birne
        new(0x296A2C, 0xD8D27C, 0x86A038, 0x94B846, 4.4, 3, false),  // Brotfrucht
        new(0x356F30, 0xEFE8B0, 0xA8AC50, 0xC8364A, 2.3, 10, true),  // Litschi
        new(0x44802E, 0xE8542A, 0xC08A38, 0xB41C30, 3.6, 5, true),   // Granatapfel
        new(0x3F7C36, 0xD9DDA0, 0xB9C48A, 0x3A1830, 2.1, 11, false), // Maulbeere
    ];

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        switch (index)
        {
            case Bark:
            {
                double ridge = Noise(x / 3, y / 9, 3), fine = Noise(x, y / 2, 4);
                double light = 0.82 + 0.3 * ridge + 0.14 * fine - (x % 7 == (int)(Noise(0, y / 6, 5) * 2) ? 0.22 : 0);
                return Shade(0x6A4A32, light);
            }
            case BarkEnd:
            {
                double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r > 14) return Shade(0x6A4A32, 0.9 + 0.2 * Noise(x, y, 6));
                return Shade(0xB8905C, 0.94 + (((int)(r / 2.6) & 1) == 0 ? 0.08 : -0.08) + 0.1 * Noise(x, y, 7));
            }
            case Wrap:
            {
                bool cross = (x + y * 2) % 9 < 2;
                return Shade(0xCDB883, (cross ? 0.72 : 1.0) + 0.14 * Noise(x, y / 2, 8));
            }
            case Bare:
                return Twig(x + 0.5, y + 0.5) ? Shade(0x5E4532, 0.86 + 0.3 * Noise(x, y, 15)) : default; // verzweigte Zweige, der Rest ist Luft
            case Dead:
                return Shade(0x84786A, 0.8 + 0.3 * Noise(x / 2, y / 6, 16) + 0.12 * Noise(x, y, 17));
        }
        if (index >= Skins && index < Leaves) return SkinTexel((FruitKind)(index - Skins), x, y);
        if (index >= Leaves && index < JuiceSurface) return LeafTexel((FruitKind)((index - Leaves) / LeafKinds), (index - Leaves) % LeafKinds, x, y);
        if (index >= JuiceSurface && index < WineSurface) return Surface(OrchardItems.Juices[index - JuiceSurface].Color, x, y, index);
        if (index >= WineSurface && index < OilSurface) return Surface(OrchardItems.Juices[index - WineSurface].WineColor, x, y, index);
        if (index == Mulberry) return SkinTexel(FruitKind.Mulberry, x, y);
        if (index > Mulberry) return LeafTexel(FruitKind.Mulberry, index - Mulberry - 1, x, y);
        if (index >= BrandySurface) return Surface(OrchardItems.Brandies[index - BrandySurface].Color, x, y, index);
        return index == OilSurface ? Surface((184, 170, 50), x, y, index) : default;
    }

    // die kahlen Zweige als zusammenhängende Gabeln, von unten aus der Mitte: von, bis, Dicke
    private static readonly (double X0, double Y0, double X1, double Y1, double Width)[] Twigs =
    [
        (16, 32, 15, 20, 2.8),
        (15, 23, 7, 16, 2), (7, 16, 0, 13, 1.3), (9, 18, 8, 9, 1.4), (8, 9, 4, 3, 1.1), (8, 12, 12, 7, 1),
        (15, 20, 23, 15, 2), (23, 15, 32, 13, 1.3), (23, 15, 25, 7, 1.4), (25, 7, 29, 2, 1.1), (25, 10, 21, 6, 1),
        (15, 20, 16, 11, 2), (16, 11, 12, 1, 1.3), (16, 11, 21, 2, 1.3), (16, 15, 11, 12, 1), (13, 4, 9, 1, 1),
        (15, 27, 6, 25, 1.4), (6, 25, 0, 28, 1), (6, 25, 3, 20, 1),
        (16, 28, 25, 24, 1.4), (25, 24, 32, 27, 1), (25, 24, 29, 19, 1),
    ];

    private static bool Twig(double x, double y)
    {
        foreach (var (x0, y0, x1, y1, width) in Twigs)
        {
            double dx = x1 - x0, dy = y1 - y0, t = System.Math.Clamp(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1);
            double ox = x - x0 - t * dx, oy = y - y0 - t * dy, most = width / 2 + 0.05;
            if (ox * ox + oy * oy <= most * most) return true;
        }
        return false;
    }

    private static (byte, byte, byte, byte) Surface((byte R, byte G, byte B) c, int x, int y, int seed)
    {
        if (y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15)
            return ((byte)System.Math.Min(255, c.R + 70), (byte)System.Math.Min(255, c.G + 70), (byte)System.Math.Min(255, c.B + 70), 255);
        double light = 0.92 + 0.12 * Noise(x / 5, y / 4, seed) + 0.08 * Noise(x, y, seed + 1) - ((x - y + 64) % 19 < 2 ? 0.06 : 0);
        return Shade(c.R << 16 | c.G << 8 | c.B, light);
    }

    private static (byte, byte, byte, byte) SkinTexel(FruitKind kind, int x, int y)
    {
        var look = Looks[(int)kind];
        double dx = x - 12, dy = y - 11, shine = System.Math.Max(0, 1 - (dx * dx + dy * dy) / 40.0);
        double light = 0.86 + 0.2 * Noise(x / 3, y / 3, 30 + (int)kind) + 0.06 * Noise(x, y, 31) + 0.45 * shine - (y > 24 ? 0.12 : 0);
        int color = look.Ripe;
        switch (kind)
        {
            case FruitKind.PinkApple when Noise(x / 2, y / 5, 33) > 0.6: color = 0xF4D0A0; break;          // blasse Streifen
            case FruitKind.RedApple when Noise(x / 2, y / 6, 34) > 0.68: color = 0xE89A34; break;
            case FruitKind.Peach when x + y * 0.4 > 22 + 3 * Noise(x / 4, y / 4, 35): color = 0xF6C454; break; // Sonnenbacke
            case FruitKind.Mango when x - y > 6: color = 0xC8402C; break;
            case FruitKind.Mango when y - x > 10: color = 0x7EA038; break;
            case FruitKind.Pear when Hashing.Unit(36, x, y, 0) > 0.9: color = 0x8A6A2C; break;             // Lentizellen
            case FruitKind.Orange when Hashing.Unit(37, x, y, 0) > 0.86: light *= 0.84; break;             // Poren
            case FruitKind.Breadfruit when (x % 5 == 0) != (y % 5 == 0): light *= 0.78; break;             // Schuppen
            case FruitKind.Lychee when Hashing.Unit(38, x / 2, y / 2, 0) > 0.55: light *= 0.74; break;     // Höcker
            case FruitKind.Olive when y < 9 + 4 * Noise(x / 3, 0, 39): color = 0x5A5A2A; break;
            case FruitKind.Cherry when x % 16 == 0: light *= 0.8; break;
            case FruitKind.Mulberry: // aus vielen kleinen Kügelchen
                if ((x + y / 4 % 2 * 2) % 4 == 0 || y % 4 == 0) light *= 0.66; else if ((x + y / 4 % 2 * 2) % 4 == 2 && y % 4 == 2) light *= 1.5;
                break;
        }
        return Shade(color, light);
    }

    private static (byte, byte, byte, byte) LeafTexel(FruitKind kind, int stage, int x, int y)
    {
        var look = Looks[(int)kind];
        int seed = 100 + (int)kind * 8;
        if (stage > 0)
        {
            // Früchte und Blüten liegen vorn, gleichmäßig über die Kachel verteilt und über den Rand hinweg
            int count = stage == 1 ? 9 : look.Fruits;
            for (int i = 0; i < count; i++)
            {
                double cx = (i % 3 * 32.0 / 3 + 3 + 6 * Hashing.Unit(seed, i, stage, 1)) % 32, cy = (i / 3 * 32.0 / System.Math.Max(1, (count + 2) / 3) + 3 + 6 * Hashing.Unit(seed, i, stage, 2)) % 32;
                double dx = Wrapped(x + 0.5 - cx), dy = Wrapped(y + 0.5 - cy);
                if (stage == 1)
                {
                    double r = System.Math.Sqrt(dx * dx + dy * dy), petal = 1.9 + 1.3 * System.Math.Abs(System.Math.Cos(2.5 * System.Math.Atan2(dy, dx) + i));
                    if (r < 1.1) return Shade(0xF4C63C, 1);
                    if (r < petal) return Shade(look.Blossom, 0.92 + 0.16 * Noise(x, y, seed + 3) - r * 0.02);
                    continue;
                }
                double size = stage == 2 ? look.Fruit * 0.62 : look.Fruit;
                double tall = kind is FruitKind.Mango or FruitKind.Pear or FruitKind.Olive ? 1.35 : 1;
                double wide = kind == FruitKind.Pear && dy < 0 ? 0.62 : 1; // Birnenform: oben schmal
                double far = System.Math.Sqrt(dx * dx / (wide * wide) + dy * dy / (tall * tall));
                if (kind == FruitKind.Pomegranate && dy < -size && dy > -size - 2 && System.Math.Abs(dx) < 1.6 && ((int)(x + 0.5) & 1) == 0) return Shade(0x8C3A20, 1);
                if (kind == FruitKind.Cherry && dy < -size && dy > -size - 4 && System.Math.Abs(dx - dy * 0.3 - size * 0.3) < 0.8) return Shade(0x6E7A2A, 1);
                if (far > size) continue;
                double shine = dx < -size * 0.2 && dy < -size * 0.2 && far < size * 0.75 ? 0.35 : 0;
                int color = stage == 2 ? look.Unripe : look.Ripe;
                return Shade(color, 1.06 - 0.3 * far / size + shine + 0.08 * Noise(x, y, seed + 4));
            }
        }
        // Blätter: viele kleine Ellipsen, dazwischen Luft
        double best = -1;
        int at = 0;
        for (int i = 0; i < 70; i++)
        {
            double cx = 32 * Hashing.Unit(seed, i, 0, 0), cy = 32 * Hashing.Unit(seed, i, 1, 0), turn = System.Math.PI * Hashing.Unit(seed, i, 2, 0);
            double dx = Wrapped(x + 0.5 - cx), dy = Wrapped(y + 0.5 - cy);
            double a = dx * System.Math.Cos(turn) + dy * System.Math.Sin(turn), b = -dx * System.Math.Sin(turn) + dy * System.Math.Cos(turn);
            double length = look.Long ? 4.6 : 3.6, width = look.Long ? 1.7 : 2.4;
            double d = a * a / (length * length) + b * b / (width * width);
            if (d > 1) continue;
            // spätere Blätter liegen oben
            (best, at) = (System.Math.Abs(b) < 0.5 ? 1.16 : 1.0 - 0.18 * d, i);
        }
        if (best < 0) return default;
        double tone = 0.72 + 0.5 * Hashing.Unit(seed, at, 3, 0);
        return Shade(look.Leaf, best * tone);
    }

    private static double Wrapped(double d) => d > 16 ? d - 32 : d < -16 ? d + 32 : d;

    private static double Noise(int x, int y, int seed) => Hashing.Unit(9100 + seed, x, y, 0);

    private static (byte, byte, byte, byte) Shade(int rgb, double light)
    {
        static byte C(double v) => (byte)System.Math.Clamp(v, 0, 255);
        return (C((rgb >> 16 & 255) * light), C((rgb >> 8 & 255) * light), C((rgb & 255) * light), 255);
    }
}
