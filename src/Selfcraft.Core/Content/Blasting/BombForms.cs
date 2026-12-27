using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Blasting;

/// <summary>Kacheln (32 × 32) und Körper der Bomben und Pulver: eigene Entwürfe.</summary>
internal static class BombForms
{
    public const int ClothOre = 0, ClothStone = 1, ClothScrap = 2, Cord = 3, FuseTile = 4, Spark = 5, Iron = 6, PowderIcon = 7, OxideIcon = 8, TileCount = 9;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        double n = Noise(x, y, index), soft = Noise(x / 4, y / 4, index + 11);
        if (index is PowderIcon or OxideIcon)
        {
            // ein Häufchen aus Körnern, außen durchsichtig
            double dx = (x - 15.5) / 13.0, dy = (y - 24) / 11.0;
            bool inside = dx * dx + dy * dy <= 1 && y <= 27 + (int)(Noise(x, 1, index) * 2);
            if (!inside && !(y is >= 26 and <= 28 && Noise(x, y, index + 3) > 0.8 && x is > 2 and < 29)) return default;
            var grain = Shade(index == PowderIcon ? 0x45403A : 0x8E3F2A, 0.65 + 0.5 * n + (Noise(x / 2, y / 2, index + 5) > 0.82 ? 0.35 : 0) - dy * 0.12);
            return (grain.R, grain.G, grain.B, 255);
        }
        var c = index switch
        {
            ClothOre => Weave(0xB09355, x, y, n, soft),
            ClothStone => Weave(0x93584A, x, y, n, soft),
            ClothScrap => Weave(0x5C5B55, x, y, n, soft),
            Cord => Shade(0xCDBB86, (x + y) / 3 % 2 == 0 ? 0.72 + 0.2 * n : 0.95 + 0.15 * n),
            FuseTile => Shade(0x57452F, (y / 3) % 2 == 0 ? 0.7 + 0.3 * n : 1.05 + 0.2 * n),
            Spark => Shade(n > 0.55 ? 0xFFE9A0 : 0xFF8A20, 0.85 + 0.2 * soft),
            _ => Shade(0x8C8B86, x % 12 is 4 or 5 && y % 12 is 4 or 5 ? 1.35 : 0.75 + 0.35 * n),
        };
        return (c.R, c.G, c.B, 255);
    }

    private static (byte R, byte G, byte B) Weave(int rgb, int x, int y, double n, double soft) =>
        Shade(rgb, 0.78 + 0.18 * soft + 0.12 * n + ((x % 4 == 0) != (y % 4 == 0) ? -0.12 : 0));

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

    /// <summary>Ein verschnürtes Bündel mit Lunte; die Schrottbombe ist mit Eisen beschlagen, die brennende hat einen Funken an der Lunte.</summary>
    public static IReadOnlyList<ModelBox> Bomb(BombKind kind, bool lit, int tiles)
    {
        int cloth = tiles + ClothOre + (int)kind, cord = tiles + Cord, fuse = tiles + FuseTile, iron = tiles + Iron;
        var list = new List<ModelBox>
        {
            new(4, 0, 4, 12, 6, 12, cloth),
            new(5, 6, 5, 11, 8, 11, cloth),
            new(6.5f, 8, 6.5f, 9.5f, 9.5f, 9.5f, cord),            // Knoten
            new(3.8f, 2.5f, 3.8f, 12.2f, 3.5f, 12.2f, cord),        // Band ringsum
            new(7.4f, -0.02f, 3.8f, 8.6f, 6.2f, 12.2f, cord),       // Band darüber
            new(7.5f, 9.5f, 7.5f, 8.5f, 12, 8.5f, fuse),
        };
        if (kind == BombKind.Scrap)
        {
            list.Add(new(3.6f, 4, 5, 4.4f, 5.6f, 6.6f, iron));
            list.Add(new(11.6f, 4.2f, 9, 12.4f, 5.6f, 10.6f, iron));
            list.Add(new(9, 3.8f, 11.6f, 10.6f, 5.4f, 12.4f, iron));
            list.Add(new(5.4f, 4.4f, 3.6f, 6.8f, 5.8f, 4.4f, iron));
            list.Add(new(5.4f, 7.6f, 8.6f, 6.8f, 9, 10, iron));
        }
        if (lit) list.Add(new(6.8f, 11.4f, 6.8f, 9.2f, 13.8f, 9.2f, tiles + Spark));
        return list;
    }

    public static IReadOnlyList<ModelBox> Heap(int tile) =>
    [
        new(3.5f, 0, 3.5f, 12.5f, 1.6f, 12.5f, tile),
        new(5, 1.6f, 5, 11, 3, 11, tile),
        new(6.4f, 3, 6.4f, 9.6f, 4.2f, 9.6f, tile),
    ];
}
