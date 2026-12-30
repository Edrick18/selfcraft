using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Kacheln aus <see cref="WareTiles"/>: Bretterdächer, farbige Keramik.</summary>
public static partial class TextureAtlas
{
    private static Texel? WareTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileWares0;
        if (k < 0 || k >= WareTiles.Count) return null;
        if (k < WareTiles.Clay0) return InWood(RoofBoard(k, x, y), k, x, y, 2);
        if (WareTiles.Source(k) is var (plain, hue)) return InClay(plain, x, y, hue);
        if (k >= WareTiles.Lantern0) return k < WareTiles.Jar0 ? LanternMetal(k - WareTiles.Lantern0, x, y) : JarClay(k - WareTiles.Jar0, x, y);
        return ClayTexel(k, x, y);
    }

    /// <summary>Laternenmetalle mit eigenem Blech: Messing, Molybdochalkos, Wismut, Elektrum, Silber, Gold. Getrieben, mit weichen Dellen; die edlen poliert.</summary>
    private static Texel LanternMetal(int metal, int x, int y)
    {
        int seed = 9960 + metal;
        var (r, g, b) = metal switch { 0 => (168, 156, 62), 1 => (134, 108, 102), 2 => (184, 172, 180), 3 => (232, 224, 184), 4 => (214, 224, 238), _ => (246, 200, 52) };
        double v = Value(seed, x + 0.5, y + 0.5, 6) * 26 + (Hashing.Unit(seed, x / 7, y, 1) - 0.5) * 12 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 8;
        if (metal >= 3) v = v * 0.5 + System.Math.Max(0, 1 - System.Math.Abs((x + y) % 16 - 5) / 2.5) * 16; // Glanzstreifen
        if (x % 16 is 0 or 15 || y % 16 is 0 or 15) v -= 16;
        double tint = Value(seed + 20, x + 0.5, y + 0.5, 9);
        return metal switch
        {
            1 when tint > 0.2 => Rgb(r + v + 26, g + v - 2, b + v - 14), // Kupfer im Blei
            2 => Rgb(r + v + tint * 26, g + v - System.Math.Abs(tint) * 12, b + v - tint * 26), // Wismut läuft bunt an
            _ => Rgb(r + v, g + v, b + v),
        };
    }

    /// <summary>Ton der beiden Beutekrüge für Werkzeug (graublau, mit eingeritzten Kerben) und für den Hof (ockergelb, mit braunen Zickzackbändern).</summary>
    private static Texel JarClay(int kind, int x, int y)
    {
        int seed = 9970 + kind;
        double v = Value(seed, x + 0.5, y + 0.5, 7) * 16 + (Hashing.Unit(seed, x, y, 1) - 0.5) * 14;
        int px = x % 16, py = y % 16;
        bool mark = kind == 0 ? py is >= 5 and <= 10 && (px + py) % 8 < 2 : (py + System.Math.Abs(px % 8 - 4)) % 8 < 2;
        if (mark && kind == 1) return Rgb(128 + v, 74 + v, 40 + v);
        if (mark) v -= 48;
        return kind == 0 ? Rgb(112 + v, 122 + v, 136 + v) : Rgb(198 + v, 158 + v, 84 + v);
    }

    /// <summary>
    /// Zwei Dachbretter nebeneinander, die Maserung läuft die Schräge hinab: im Ton der Eiche, <see cref="InWood"/> färbt um. Ausgewaschene Rillen,
    /// ein Ast je Brett, Nägel oben und unten.
    /// </summary>
    private static Texel RoofBoard(int wood, int x, int y)
    {
        int board = x / 16, dx = x % 16, seed = 9900 + wood * 2 + board;
        double bend = Value(seed, 3.5, y + 0.5, 16) * 2.2, grain = Value(seed + 40, (x + bend) * 2.1, (y + 0.5) * 0.22, 4);
        double light = (Hashing.Unit(seed, 1, 1, 1) - 0.5) * 22 + grain * 26 + Fbm(seed + 80, x + 0.5, (y + 0.5) * 0.5, 8) * 12 + (Hashing.Unit(seed, x, y / 2, 2) - 0.5) * 12;
        double groove = Value(seed + 120, (x + bend) * 1.3, (y + 0.5) * 0.1, 4);
        if (groove > 0.45) light -= 34 * System.Math.Min(1, (groove - 0.45) * 4); // Risse vom Wetter
        // Ast mit Ringen
        double kx = dx - (5 + Hashing.Unit(seed, 2, 2, 3) * 6), ky = (y - (6 + Hashing.Unit(seed, 3, 3, 4) * 18)) * 0.62, r = System.Math.Sqrt(kx * kx + ky * ky);
        if (r < 1.3) light -= 52;
        else if (r < 2.3) light -= 24;
        else if (r < 3.1) light += 10;
        if (dx == 0) light -= 44;
        else if (dx == 15) light -= 30;
        else if (dx == 1) light += 12;
        if (y is 3 or 27 && dx is 3 or 12) return Rgb(74, 72, 70); // Nagel
        if (y is 4 or 28 && dx is 3 or 12) light -= 34; // Rostfahne darunter
        double f = 1 + light / 150;
        return Rgb(168 * f, 128 * f, 80 * f);
    }
}
