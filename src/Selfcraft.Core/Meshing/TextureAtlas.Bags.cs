using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Taschen und Rucksäcke“ (<see cref="BagBlocks"/>): Geflecht, Fell, Leinen, Leder, Stahlrohr und Kunstfaser.</summary>
public static partial class TextureAtlas
{
    private static Texel? BagsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9800 + k * 211;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case BagBlocks.TileWicker: return BasketWeave(seed, px, py, (170, 147, 98));
            case BagBlocks.TileWickerRim: // Rand und Henkel: ein Bund, mit einem Halm schräg umwickelt
            {
                int turn = Wrap(px + py, 8);
                double round = turn < 6 ? 0.1 - System.Math.Abs(turn - 2.5) * 0.045 : -0.24;
                return Faded((146, 119, 76), 1 + round + (Hashing.Unit(seed, Wrap(px + py, 32) / 8, py / 8, 2) - 0.5) * 0.16 + n * 0.05, 0.1);
            }
            case BagBlocks.TileFur: return Pelt(seed, px, py, (144, 108, 76));
            case BagBlocks.TileLinen: return Woven(seed, px, py, LinenColor);
            case BagBlocks.TileLeather: return ChairLeather(px, py, (156, 106, 66));
            case BagBlocks.TileLeatherDark: return ChairLeather(px + 11, py + 5, (120, 80, 50));
            case BagBlocks.TileStrap: // Riemen: glatt gegriffen, an den Rändern dunkler
                return Tone((124, 82, 50), Fbm(seed, x, y, 8) * 9 + n * 4 + ((py & 7) == 0 || (px & 7) == 0 ? -7 : 2));
            case BagBlocks.TileSeam: // Leder mit heller Sattlernaht
                return (px + py & 7) < 4 && (py & 3) == 1 ? Tone((196, 176, 136), n * 7) : ChairLeather(px + 3, py + 9, (132, 88, 56));
            case BagBlocks.TileWood:
            {
                double line = y + Value(seed + 1, x, y, 16) * 2.2;
                double fibre = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(line * 1.6), 51), 0, 4) - 0.5) * 24;
                return Rgb(140 + fibre + n * 4, 108 + fibre * 0.9 + n * 4, 74 + fibre * 0.7 + n * 3);
            }
            case BagBlocks.TileBrass: // Beschlag aus Bronze, an den Kanten blank
                return Tone((166, 128, 68), Value(seed, x, y, 8) * 12 + n * 5 + ((px + py & 7) == 0 ? 16 : 0));
            case BagBlocks.TileTube: // Stahlrohr: gebürstet, mit einem Licht der Länge nach
                return Tone((142, 147, 152), (Hashing.Unit(seed, px, 0, 3) - 0.5) * 18 + ((px & 3) == 1 ? 16 : (px & 3) == 3 ? -14 : 0) + n * 3);
            case BagBlocks.TileSynthetic: return Ripstop(seed, px, py, (82, 104, 98));
            case BagBlocks.TileSyntheticDark: return Ripstop(seed, px, py, (54, 60, 62));
            case BagBlocks.TileWebbing: // Gurtband: Fischgrat
                return Tone((66, 66, 62), ((px + (py & 7) * ((py & 8) == 0 ? 1 : -1) & 3) < 2 ? 9 : -7) + n * 4);
            case BagBlocks.TileReed: // Halme nebeneinander, mit Knoten
            {
                int stalk = px / 4, knot = Wrap(py + (int)(Hashing.Unit(seed, stalk, 0, 2) * 32), 16);
                double round = (px & 3) switch { 0 => -0.1, 1 => 0.09, 2 => 0.04, _ => -0.14 };
                double tone = (Hashing.Unit(seed, stalk, 0, 3) - 0.5) * 0.2 + (knot == 0 ? -0.2 : knot == 1 ? 0.12 : 0);
                return Faded((164, 156, 98), 1 + round + tone + n * 0.04, 0.12);
            }
            case BagBlocks.TileYarn: // Garn, dicht gewickelt
            {
                int m = Wrap(px + py * 3, 8);
                return Tone((186, 194, 192), (m < 2 ? -34 : m < 5 ? 10 : 0) + n * 6);
            }
            case BagBlocks.TileCanvas: return Woven(seed, px, py, (104, 116, 78), twill: true); // Leinen, mit Rainfarn und Eisen grün gefärbt
            case BagBlocks.TileCopper: // Kupferblech mit Hammerschlägen, in den Vertiefungen angelaufen
            {
                var dent = Cells(seed, x, y, 8);
                return Tone((158, 104, 74), 12 - dent.D1 * 5 + Value(seed, x, y, 16) * 8 + n * 4);
            }
            case BagBlocks.TileInside: // Schatten im Inneren
                return Tone((52, 42, 33), Fbm(seed, x, y, 8) * 7 + n * 4);
            case BagBlocks.TileReflect: // Leuchtstreifen, bei Tag nur hellgrau
                return Tone((196, 200, 192), ((px + py & 3) == 0 ? -14 : 4) + n * 4);
            default: return null;
        }
    }

    /// <summary>Korbgeflecht: Flechthalme über und unter senkrechten Staken, Reihe für Reihe versetzt.</summary>
    private static Texel BasketWeave(int seed, int x, int y, (double R, double G, double B) c)
    {
        int row = y / 4, inRow = y & 3, at = Wrap(x + (row & 1) * 8, 16);
        if (at is 7 or 8 && inRow is 0 or 3) return Faded((c.R * 0.72, c.G * 0.72, c.B * 0.68), 1 + (Hashing.Unit(seed, x, y, 5) - 0.5) * 0.1, 0.1); // die Stake schaut durch
        double over = System.Math.Abs(at - 7.5) / 8; // 0 mitten auf der Stake, 1 dahinter
        double k = 0.13 - over * 0.3 + inRow switch { 0 => -0.02, 1 => 0.08, 2 => 0, _ => -0.2 };
        k += (Hashing.Unit(seed, row, x / 16, 2) - 0.5) * 0.2 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.09;
        return Faded(c, 1 + k, 0.12 + Fbm(seed + 4, x + 0.5, y + 0.5, 16) * 0.2);
    }

    /// <summary>Kunstfasertuch mit eingewebten dickeren Fäden, die ein Netz aus Kästchen bilden; matt beschichtet.</summary>
    private static Texel Ripstop(int seed, int x, int y, (double R, double G, double B) c)
    {
        double k = (x & 7) == 0 || (y & 7) == 0 ? 0.13 : (x & 7) == 1 || (y & 7) == 1 ? -0.06 : 0;
        k += ((x + y & 1) == 0 ? 0.02 : -0.02) + Fbm(seed, x + 0.5, y + 0.5, 16) * 0.12 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.05;
        return Faded(c, 1 + k, 0.06);
    }
}
