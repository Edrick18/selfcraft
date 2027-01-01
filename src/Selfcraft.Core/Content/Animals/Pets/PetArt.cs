using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Die Kacheln der Haustiersachen (32 × 32, selbst gemalt): Geflecht, Kissen, Bretter und Schindeln der Hütte, Stroh, Napf, Futter, Falle, Maus, Halsband je Farbe.</summary>
public static class PetArt
{
    public const int Wicker = 0, WickerRim = 1, Cushion = 2, Board = 3, BoardEnd = 4, Shingle = 5, Straw = 6, Turned = 7, Food = 8, TrapWood = 9, Cord = 10, Bow = 11, Bait = 12,
        Fur = 13, Pink = 14, Biscuit = 15, Ivory = 16, Hole = 17, Buckle = 18, Strap = 19;

    /// <summary>Nach dem ungefärbten Riemen je Farbe einer.</summary>
    public const int Count = Strap + 1 + Dyes.Count;

    private static int First => ContentPacks.Of((byte)ContentId.Animals)!.FirstTile;

    /// <summary>Der Riemen eines Halsbands in dieser Farbe; null: keine Kachel, die Farbe annimmt (<see cref="Wardrobe.Dyed(int, Dye)"/>).</summary>
    public static int? Dyed(int tile, Dye d) => tile == First + Strap ? tile + 1 + (int)d : null;

    /// <summary>Farbe des Riemens, auch für die Figur: 0 ungefärbtes Leder, sonst 1 + <see cref="Dye"/>.</summary>
    public static (byte R, byte G, byte B) StrapColor(int hue)
    {
        if (hue is <= 0 or > Dyes.Count) return (132, 86, 52);
        var (r, g, b) = Dyes.Rgb((Dye)(hue - 1));
        // etwas kräftiger als auf Tuch, sonst sieht man das Band im Fell nicht
        int mid = (r + g + b) / 3;
        byte Vivid(int c) => (byte)System.Math.Clamp(mid + (c - mid) * 1.5, 0, 255);
        return (Vivid(r), Vivid(g), Vivid(b));
    }

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        var c = index switch
        {
            Wicker => Weave(x, y),
            WickerRim => Braid(x, y),
            Cushion => Cloth(x, y),
            Board => Plank(x, y, 0xA57E50),
            BoardEnd => Shade(0xB48E5E, ((int)(System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 22) * (y - 22)) + Noise(x / 3, y / 3, 1)) % 5 == 0 ? 0.78 : 0.95) + 0.1 * Noise(x, y, 2)),
            Shingle => Shade(0x6E5238, (x % 11 == 0 ? 0.62 : 0.84 + 0.28 * Noise(x / 11 * 11, y / 16, 3)) + 0.16 * (Noise(x, y / 5, 4) - 0.5)),
            Straw => Strands(x, y),
            Turned => Shade(0x8C5E38, 0.9 + 0.12 * System.Math.Sin(y * 0.9 + Noise(x / 8, 0, 5) * 2) + 0.1 * Noise(x, y / 2, 6)),
            Food => Lumps(x, y),
            TrapWood => Plank(x, y, 0xBE9A68),
            Cord => Shade(0xB5A070, ((x + y) % 5 is 0 ? 0.62 : 0.9) + 0.18 * Noise(x, y, 7)),
            Bow => Shade(0x77532F, 0.85 + 0.25 * Noise(x / 2, y / 7, 8)),
            Bait => Shade(0xE0BC55, (Noise(x / 4, y / 4, 9) > 0.82 ? 0.78 : 0.95) + 0.1 * Noise(x, y, 10)),
            Fur => Shade(0x857468, 0.82 + 0.32 * Noise(x, y / 3, 11)),
            Pink => Shade(0xC99A90, 0.9 + 0.16 * Noise(x, y, 12)),
            Biscuit => Shade(0xB07A40, (Noise(x / 2, y / 2, 13) > 0.86 ? 0.68 : 0.92) + 0.18 * Noise(x, y, 14)),
            Ivory => Shade(0xDCD0B2, (Noise(x / 7, y / 2, 15) > 0.84 ? 0.84 : 0.94) + 0.1 * Noise(x, y, 16)),
            Hole => Shade(0x241A12, 0.85 + 0.3 * Noise(x, y, 17)),
            Buckle => Shade(0xB9913F, (x < 3 || y < 3 ? 1.25 : 0.9) + 0.14 * Noise(x, y, 18)),
            _ => Leather(x, y, index - Strap),
        };
        return (c.R, c.G, c.B, 255);
    }

    private static (byte R, byte G, byte B) Leather(int x, int y, int hue)
    {
        var (r, g, b) = StrapColor(hue);
        double f = 0.9 + 0.16 * Noise(x / 2, y / 2, 20) + 0.08 * Noise(x, y, 21);
        if (y is < 2 or > 29) f *= 0.72; // Kante
        if (y is 5 or 26 && x % 5 < 3) return Shade(0xD8C9A4, 0.95); // Naht
        return Shade(r << 16 | g << 8 | b, f);
    }

    private static (byte R, byte G, byte B) Weave(int x, int y)
    {
        bool over = (x / 4 + y / 4) % 2 == 0;
        int across = over ? y % 4 : x % 4;
        double round = across == 0 ? 0.62 : across == 3 ? 0.82 : 1.05;
        return Shade(over ? 0xB58B52 : 0x9A7242, round * (0.9 + 0.18 * Noise(x, y, 22)));
    }

    private static (byte R, byte G, byte B) Braid(int x, int y)
    {
        int s = (x + (y < 16 ? y : 31 - y)) % 8;
        return Shade(0xA67C46, (s == 0 ? 0.58 : s == 7 ? 0.8 : 1.04) * (0.9 + 0.18 * Noise(x, y, 23)));
    }

    private static (byte R, byte G, byte B) Cloth(int x, int y)
    {
        double thread = (x + y) % 2 == 0 ? 1 : 0.93;
        bool stripe = y % 16 is 3 or 4 or 11 or 12;
        return Shade(stripe ? 0x8E5B45 : 0xC9B996, thread * (0.9 + 0.12 * Noise(x / 5, y / 5, 24) + 0.05 * Noise(x, y, 25)));
    }

    private static (byte R, byte G, byte B) Plank(int x, int y, int rgb)
    {
        double grain = 0.88 + 0.14 * Noise(x / 9, y, 26) + 0.08 * Noise(x / 2, y, 27);
        double kx = x - 21, ky = (y - 13) * 1.8, knot = System.Math.Sqrt(kx * kx + ky * ky);
        if (knot < 2) return Shade(rgb, 0.55);
        if (knot < 4) grain *= 0.85;
        return Shade(rgb, grain);
    }

    private static (byte R, byte G, byte B) Strands(int x, int y)
    {
        int a = (x + y * 2) % 7, b = (x * 2 - y + 64) % 9;
        double f = a == 0 ? 0.68 : b == 0 ? 1.18 : 0.92;
        return Shade(0xC9AE62, f * (0.86 + 0.26 * Noise(x / 2, y / 2, 28)));
    }

    private static (byte R, byte G, byte B) Lumps(int x, int y)
    {
        double cell = Noise(x / 5, y / 5, 29), edge = x % 5 == 0 || y % 5 == 0 ? 0.66 : 1;
        return Shade(cell > 0.7 ? 0xA9633F : cell > 0.35 ? 0x8A4A33 : 0xB98657, edge * (0.88 + 0.2 * Noise(x, y, 30)));
    }

    private static (byte R, byte G, byte B) Shade(int rgb, double f) =>
        ((byte)System.Math.Clamp((rgb >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb & 255) * f, 0, 255));

    private static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) % 1024 / 1023.0;
        }
    }
}
