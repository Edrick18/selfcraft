using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln des Pakets Hearth (<see cref="HearthTiles"/>): die Muster des Parketts über 32 oder 64 Bildpunkte, grau um <see cref="HearthTiles.Neutral"/>. Jedes Muster sagt nur, in welchem
/// Stab ein Punkt liegt und wo darin; Fugen, Maserung und die Unterschiede von Stab zu Stab sind für alle gleich gemalt.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Ein Punkt in einem Stab: welcher, wie weit längs und quer, und wie viel heller oder dunkler sein Holz ist.</summary>
    private readonly record struct Stave(int Id, double Along, double Across, double Tone = 0);

    private static Texel? HearthTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileHearth0;
        if (k < 0 || k >= HearthTiles.Count) return null;
        var pattern = ParquetPattern.Star;
        while (Parquet.FirstTile(pattern) > k) pattern--;
        int size = Parquet.Patterns[(int)pattern].Size, part = k - Parquet.FirstTile(pattern);
        double v = ParquetGrey(pattern, part % size * 32 + x, part / size * 32 + y, size * 32);
        return Rgb(v, v, v);
    }

    private static double ParquetGrey(ParquetPattern pattern, int x, int y, int size)
    {
        int seed = 15600 + (int)pattern * 97;
        Stave At(int px, int py) => StaveAt(pattern, (px + size) % size, (py + size) % size);
        var here = At(x, y);
        bool left = At(x - 1, y).Id != here.Id, up = At(x, y - 1).Id != here.Id;
        if (left || up) return HearthTiles.Neutral - 74 + Hashing.Unit(seed, x, y, 3) * 10; // Fuge
        double own = Hashing.Unit(seed, here.Id, 5, 11) - 0.5, cut = Hashing.Unit(seed, here.Id, 9, 17) * 40;
        int across = (int)System.Math.Floor(here.Across + 64), along = (int)System.Math.Floor(here.Along + 64 + cut);
        // Maserung: feine Striche längs, breitere Bänder quer, hin und wieder eine dunkle Pore
        double fine = Hashing.Unit(seed + here.Id, across, along / 7, 23) - 0.5, band = System.Math.Sin(across * 1.3 + here.Id * 2.1 + System.Math.Sin(along * 0.13 + here.Id) * 0.9);
        double pore = Hashing.Unit(seed + 1 + here.Id, across, along / 3, 29) > 0.955 ? -16 : 0;
        bool lit = At(x - 1, y - 1).Id != here.Id || At(x - 2, y).Id != here.Id || At(x, y - 2).Id != here.Id; // Fase: die Kante fängt Licht
        return HearthTiles.Neutral + here.Tone + own * 34 + fine * 15 + band * 5 + pore + (lit ? 9 : 0);
    }

    private static Stave StaveAt(ParquetPattern pattern, int x, int y)
    {
        switch (pattern)
        {
            case ParquetPattern.Herringbone: // Stäbe 8 × 32, im rechten Winkel ineinander
            {
                int i = x / 8, j = y / 8, k = (i - j + 8) % 8;
                return k < 4 ? new(100 + j * 8 + (i - k + 8) % 8, k * 8 + x % 8, y % 8, 5) : new(200 + i * 8 + (j - (7 - k) + 8) % 8, (7 - k) * 8 + y % 8, x % 8, -5);
            }
            case ParquetPattern.Strip: // Schiffsboden: schmale Reihen, die Stöße versetzt
            {
                int row = y / 8, at = (x + row * 23 + row / 2 * 9) % 64, cut = 27 + row * 5 % 11;
                return new(row * 2 + (at < cut ? 0 : 1), at < cut ? at : at - cut, y % 8, (row & 1) == 0 ? 3 : -3);
            }
            case ParquetPattern.Cube: // Würfel: Felder aus vier Stäben, abwechselnd längs und quer
            {
                int i = x / 16, j = y / 16;
                return (i + j) % 2 == 0 ? new(i * 8 + j * 16 + y % 16 / 4, x % 16, y % 4, 7) : new(50 + i * 8 + j * 16 + x % 16 / 4, y % 16, x % 4, -7);
            }
            case ParquetPattern.Panel: // Tafel: Rahmen auf Gehrung, darin ein schräges Geflecht
            {
                if (Framed(x, y, 7) is { } frame) return frame with { Tone = -16 };
                int u = x + y, v = x - y + 64, a = u % 32, b = v % 32;
                bool first = a < 11, second = b < 11;
                if (first && second) (first, second) = ((u / 32 + v / 32) % 2 == 0, (u / 32 + v / 32) % 2 != 0);
                return first ? new(300 + u / 32 * 20 + (v + 16) / 64, v * 0.7, a * 0.7, -4) : second ? new(400 + v / 32 * 20 + (u + 16) / 64, u * 0.7, b * 0.7, -8)
                    : new(500 + u / 32 * 20 + v / 32, x, y, 14);
            }
            default: // Dielenstern: Rand, dunkle Ader, darin ein achtstrahliger Stern auf Dielen, die den Kanten folgen
            {
                if (Framed(x, y, 6) is { } frame) return frame with { Tone = -6 };
                int edge = System.Math.Min(System.Math.Min(x, 63 - x), System.Math.Min(y, 63 - y));
                if (edge < 8) return new(900, x, y, -66);
                double dx = x - 31.5, dy = y - 31.5;
                for (int n = 0; n < 8; n++)
                {
                    bool straight = n % 2 == 0;
                    double angle = n * System.Math.PI / 4, far = straight ? 23.5 : 20, along = dx * System.Math.Cos(angle) + dy * System.Math.Sin(angle), side = -dx * System.Math.Sin(angle) + dy * System.Math.Cos(angle);
                    if (along < 0 || along > far || System.Math.Abs(side) > System.Math.Min(along * 0.4143, (far - along) * 0.42)) continue;
                    return new(600 + n * 2 + (side < 0 ? 0 : 1), along, side, side < 0 ? 26 : -46);
                }
                bool wide = System.Math.Abs(dx) > System.Math.Abs(dy);
                int ring = (int)(System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) / 6), way = wide ? dx > 0 ? 0 : 1 : dy > 0 ? 2 : 3;
                return new(700 + ring * 4 + way, wide ? dy : dx, (wide ? dx : dy) % 6, 4);
            }
        }
    }

    /// <summary>Der Rahmen eines großen Felds, an den Ecken auf Gehrung geschnitten; null im Inneren.</summary>
    private static Stave? Framed(int x, int y, int wide)
    {
        int l = x, r = 63 - x, t = y, b = 63 - y, edge = System.Math.Min(System.Math.Min(l, r), System.Math.Min(t, b));
        return edge >= wide ? null : edge == t ? new(1, x, t) : edge == b ? new(2, x, b) : edge == l ? new(3, y, l) : new(4, y, r);
    }
}
