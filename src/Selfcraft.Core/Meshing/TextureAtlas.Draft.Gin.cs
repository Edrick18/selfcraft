using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Göpel: Kacheln 0–9 ihres Bereichs (Draft.GinWood und folgende)
public static partial class TextureAtlas
{
    private static Texel? GinTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9840 + k * 37;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Draft.GinWood: // gebeilter Balken: Fasern längs (waagerecht), die sich ein wenig schlängeln, dazu feine Risse
            {
                int row = Wrap(py + (int)System.Math.Round(Value(seed + 5, x, y, 16) * 1.8), 32);
                double fibre = Hashing.Unit(seed, row, 0, 3) * 2 - 1, broad = Value(seed + 2, x, y, 8);
                bool crack = Hashing.Unit(seed, row, 0, 4) < 0.1 && Hashing.Unit(seed, Wrap(px, 32) / 8, row, 5) < 0.6;
                return Tone((136, 100, 64), fibre * 11 + broad * 9 + n * 5 - (crack ? 34 : 0));
            }
            case Draft.GinWoodEnd: // Stirnholz: Jahresringe und ein Riss
            {
                double dx = x - 15, dy = y - 17, d = System.Math.Sqrt(dx * dx + dy * dy) + Value(seed, x, y, 8) * 1.3;
                bool crack = System.Math.Abs(dx * 0.4 - dy) < 0.8 && dx > 0 && d < 13;
                return Tone((166, 128, 84), (d % 3.2 < 1.2 ? -22 : 4) + n * 7 - d * 0.6 - (crack ? 44 : 0));
            }
            case Draft.GinPeg: // helles, hartes Holz, von den Zähnen blank gerieben
            {
                double fibre = Hashing.Unit(seed, py / 2, 0, 3) * 2 - 1;
                return Tone((198, 160, 106), fibre * 9 + Value(seed, x, y, 8) * 8 + n * 5);
            }
            case Draft.GinBronze:
                return Tone((178, 126, 58), Value(seed, x, y, 8) * 14 + Value(seed + 1, x, y, 2) * 7 + n * 6);
            case Draft.GinLeather: // mit Naht an beiden Kanten
                return (py & 15) is 2 or 13 && (px & 3) < 2 ? Tone((188, 152, 102), n * 6) : Tone((106, 66, 38), Fbm(seed, x, y, 8) * 13 + n * 4);
            case Draft.GinStone: // Feldsteine mit dunklen Fugen
            {
                var (d1, d2, id, _, _) = Cells(seed, x, y, 8);
                if (d2 - d1 < 1.1) return Tone((74, 70, 66), n * 7);
                return Tone((128, 124, 118), (Hashing.Unit(seed, id, 0, 6) - 0.5) * 34 + Fbm(seed + 9, x, y, 4) * 11 + System.Math.Min(4, d2 - d1) * 2.4 + n * 5);
            }
            case Draft.GinRope: // gedrehtes Seil
            {
                int m = Wrap(px + py * 2, 8);
                return Tone((178, 148, 98), (m < 2 ? -46 : m < 4 ? 4 : m < 6 ? 18 : -8) + n * 8);
            }
            default:
                return null;
        }
    }
}
