using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Deko: Oberflächen von Travertin, Tuff (Reihenfolge wie <see cref="StoneRocks"/>) und den Metallblöcken.</summary>
public static partial class TextureAtlas
{
    internal static Texel StoneTexel(int k, int x, int y)
    {
        const int rock = Rocks.Grouped, n = StoneRocks.Count;
        if (k < StoneRocks.TileRawMore) return StoneRaw(k, 0, x + 0.5, y + 0.5);
        if (k < StoneRocks.TileStain0) return StoneRaw((k - StoneRocks.TileRawMore) / n, (k - StoneRocks.TileRawMore) % n + 1, x + 0.5, y + 0.5);
        if (k < StoneRocks.TileAshlar0) return StainedHi(12200 + k * 13, x, y, rock + k - StoneRocks.TileStain0);
        if (k < StoneRocks.TileAshlarMore) return AshlarTexel(rock + k - StoneRocks.TileAshlar0, 0, x, y);
        if (k < StoneRocks.TilePolished0) return AshlarTexel(rock + (k - StoneRocks.TileAshlarMore) / n, (k - StoneRocks.TileAshlarMore) % n + 1, x, y);
        if (k < StoneRocks.TilePolishedMore) return PolishedTexel(rock + k - StoneRocks.TilePolished0, 0, x, y);
        if (k < StoneRocks.TileMoss0) return PolishedTexel(rock + (k - StoneRocks.TilePolishedMore) / n, (k - StoneRocks.TilePolishedMore) % n + 1, x, y);
        if (k < StoneRocks.TileMossEnd)
        {
            int m = k - StoneRocks.TileMoss0, kind = m / (3 * n), rest = m % (3 * n);
            return MossyHi(rest / n, x, y, rock + rest % n, (MossKind)kind);
        }
        return k < StoneMetals.TilePlain0
            ? StoneMetal(StoneMetals.Riveted[k - StoneMetals.TileRiveted0].Metal, true, x, y)
            : StoneMetal(StoneMetals.Plain[k - StoneMetals.TilePlain0].Metal, false, x, y);
    }

    // ---------------- roh ----------------

    private static Texel StoneRaw(int i, int variant, double x, double y)
    {
        int seed = 12100 + i * 300 + variant * 7919;
        return i == 0 ? TravertineHi(seed, x, y) : TuffHi(seed, x, y);
    }

    /// <summary>Travertin: cremefarbene, liegende Lagen (in allen Abwandlungen gleich, sie laufen von Block zu Block weiter) voller liegender Poren.</summary>
    private static Texel TravertineHi(int seed, double x, double y)
    {
        const int common = 12100;
        double bed = y + Fbm(common + 1, x, y, 16) * 2.4 + Value(common + 3, x, y, 8) * 1.2, turn = bed * System.Math.PI / 16;
        double band = System.Math.Sin(turn * 3) * 0.5 + System.Math.Sin(turn * 5 + 2) * 0.35 + System.Math.Sin(turn * 8 + 1) * 0.25;
        double light = band * 15 + Rough(seed + 5, x, y) * 16 + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 12 + Fissure(seed + 60, x, y, 0.45) * 12
            + StonePore(seed + 30, (int)x, (int)y, 0.36);
        return Rgb(192 + light + band * 7, 174 + light + band * 2, 141 + light * 0.9);
    }

    /// <summary>Tuff: graugrüne, körnige Asche mit eckigen Brocken in drei Farben und kleinen Löchern.</summary>
    private static Texel TuffHi(int seed, double x, double y)
    {
        double light = Rough(seed + 5, x, y) * 18 + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 20 + Value(seed + 7, x, y, 8) * 8;
        double wx = x + Value(seed + 1, x, y, 2) * 1.2, wy = y + Value(seed + 2, x, y, 2) * 1.2;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double pick = Hashing.Unit(seed, id, 0, 3);
        if (pick < 0.45 && d2 - d1 > 2.2)
        {
            var c = pick < 0.16 ? (R: 98.0, G: 86.0, B: 76.0) : pick < 0.3 ? (R: 170.0, G: 163.0, B: 142.0) : (R: 108.0, G: 116.0, B: 94.0);
            double rim = d2 - d1 < 3.6 ? (cx - wx + (cy - wy) > 0 ? 13 : -13) : 0, l = light * 0.6 + rim;
            return Rgb(c.R + l, c.G + l, c.B + l);
        }
        var (hole, deep) = Fleck(seed + 40, x, y, 0.3, 1.2);
        if (deep > 0 && hole < 0.22) light -= 26;
        return Rgb(136 + light, 131 + light, 111 + light * 0.9);
    }

    /// <summary>Poren des Travertins: kurze, liegende Löcher in Feldern von 8 × 4 Pixeln, darunter eine helle Kante.</summary>
    private static double StonePore(int seed, int x, int y, double share)
    {
        x = (x % TileSize + TileSize) % TileSize;
        y = (y % TileSize + TileSize) % TileSize;
        int cx = x / 8, cy = y / 4;
        if (Hashing.Unit(seed, cx, cy, 1) >= share) return 0;
        int length = 2 + (int)(Hashing.Unit(seed, cx, cy, 2) * 4), start = (int)(Hashing.Unit(seed, cx, cy, 3) * (8 - length)), row = 1 + (int)(Hashing.Unit(seed, cx, cy, 4) * 2);
        int u = x % 8 - start, v = y % 4 - row;
        if (u < 0 || u >= length) return 0;
        return v == 0 ? -34 : v == 1 ? 13 : v == -1 && length > 3 && u > 0 && u < length - 1 ? -22 : 0;
    }

    // ---------------- behauen und poliert (DressedRock) ----------------

    private static (double R, double G, double B) DressedStone(int i, int seed, double x, double y, double cloud, double fine, double depth)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        if (i == 0)
        {
            double bed = y + Fbm(seed, x, y, 16) * 2.2 + Value(seed + 9, x, y, 8);
            double band = (System.Math.Sin(bed * System.Math.PI / 8) * 8 + System.Math.Sin(bed * System.Math.PI / 4 + 1.5) * 5) * depth;
            double light = band + cloud * 5 + fine * 3 + StonePore(seed + 3, px, py, 0.24) * 0.7;
            return (201 + light + band * 0.3, 189 + light, 163 + light * 0.9);
        }
        var clast = Cells(seed + 1, x, y, 4);
        double kind = Hashing.Unit(seed, clast.Id, 2, 3), g = cloud * 7 + fine * 4 + (Hashing.Unit(seed, px, py, 6) - 0.5) * 8;
        if (Hashing.Unit(seed, px, py, 5) < 0.04) g -= 18;
        g += kind < 0.2 ? -22 * depth : kind > 0.82 ? 18 * depth : 0;
        return (140 + g, 140 + g, 127 + g * 0.9);
    }

    // ---------------- Metallblöcke ----------------

    private static Texel StoneMetal(Metal m, bool riveted, int px, int py)
    {
        int seed = 12400 + (int)m * 17 + (riveted ? 1 : 0);
        double x = px + 0.5, y = py + 0.5;
        var c = m == Metal.Lead ? (R: 122, G: 126, B: 140) : MetalColor(m); // wie Barren und Blech desselben Metalls; Blei hat keinen Werkzeugwerkstoff
        double light = (Hashing.Unit(seed, py, px / 7, 1) - 0.5) * 9 + (Hashing.Unit(seed, py, 0, 2) - 0.5) * 7 + Value(seed + 3, x, y, 16) * 9
            + (Hashing.Unit(seed, px, py, 4) - 0.5) * 5;
        light += (riveted ? 10 : 24) * System.Math.Max(0, 1 - System.Math.Abs(x + y - 22) / 13) - 9 * System.Math.Max(0, 1 - System.Math.Abs(x + y - 46) / 14);
        int far = TileSize - 1;
        if (px == 0 || py == 0) light += 26;
        else if (px == far || py == far) light -= 40;
        else if (px == 1 || py == 1) light += 11;
        else if (px == far - 1 || py == far - 1) light -= 18;
        if (riveted) // kleine Nietköpfe ringsum am Blechrand
            foreach (var (rx, ry) in (ReadOnlySpan<(int, int)>)[(4, 4), (12, 4), (20, 4), (28, 4), (4, 12), (28, 12), (4, 20), (28, 20), (4, 28), (12, 28), (20, 28), (28, 28)])
            {
                double dx = x - rx, dy = y - ry, d = System.Math.Sqrt(dx * dx + dy * dy);
                if (d <= 1.6) light += 8 - (dx + dy) * 14;
                else if (d <= 2.8 && dx + dy > 0) light -= 24;
            }
        double k = 1 + light / 150;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }
}
