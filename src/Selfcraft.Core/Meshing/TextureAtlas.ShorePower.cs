using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Ladesäule (<see cref="ShorePower"/>): seefester Lack, Zierleisten, Kabelgummi, Leuchtring, Steckdose und Gussfuß.</summary>
public static partial class TextureAtlas
{
    private static Texel? ShorePostTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 14200 + k * 173;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1, cloud = Value(seed + 1, x, y, 16);
        switch (k)
        {
            case ShorePower.TileCase: // blaugrauer Lack, vom Salz stellenweise blind, unten rinnt Rost aus einer Niete
            {
                double salt = Fbm(seed + 2, x, y, 8) > 0.42 ? 17 : 0, run = Hashing.Unit(seed + 3, px, 0, 1) < 0.1 ? -9 * Hashing.Unit(seed + 4, px, py / 6, 1) : 0;
                return Rgb(70 + cloud * 7 + n * 4 + salt, 104 + cloud * 8 + n * 4 + salt + run, 124 + cloud * 8 + n * 4 + salt + run * 1.4);
            }
            case ShorePower.TileTrim: // helles Aluminium, längs gebürstet
            {
                double brush = (Hashing.Unit(seed + 2, px, py / 7, 1) - 0.5) * 20;
                return Rgb(186 + brush + n * 4 + cloud * 6, 190 + brush + n * 4 + cloud * 6, 194 + brush + n * 4 + cloud * 6);
            }
            case ShorePower.TileCable: // geriffeltes Gummi in Signalorange, damit niemand darüber fällt; in den Rillen Schmutz
            {
                int rib = Wrap(py, 4);
                double light = rib switch { 0 => -34, 1 => 4, 2 => 16, _ => 0 };
                return Rgb(204 + light + n * 6 + cloud * 8, 104 + light * 0.8 + n * 5 + cloud * 6, 34 + light * 0.4 + n * 4);
            }
            case ShorePower.TileLampFree: return ShorePostGlass(seed, px, py, (150, 164, 168), 0);
            case ShorePower.TileLampLoading: return ShorePostGlass(seed, px, py, (255, 172, 40), 1);
            case ShorePower.TileLampFull: return ShorePostGlass(seed, px, py, (96, 240, 120), 1);
            case ShorePower.TileSocket: // drei Kontakte in schwarzem Einsatz mit hellem Ring
            {
                double dx = (x - 16) / 16, dy = (y - 16) / 16, r = System.Math.Sqrt(dx * dx + dy * dy);
                if (r is > 0.78 and < 0.94) return Rgb(168 + n * 8, 172 + n * 8, 176 + n * 8);
                foreach (var (cx, cy) in ((double, double)[])[(-0.34, 0.22), (0.34, 0.22), (0, -0.36)])
                    if ((dx - cx) * (dx - cx) + (dy - cy) * (dy - cy) < 0.028) return Rgb(196 + n * 10, 150 + n * 8, 84 + n * 6);
                return Rgb(38 + n * 5 + cloud * 5, 40 + n * 5 + cloud * 5, 44 + n * 5 + cloud * 5);
            }
            case ShorePower.TileFoot: // Grauguss: narbig, in den Vertiefungen rostig
            {
                double pit = Fbm(seed + 2, x, y, 8);
                return pit > 0.38 ? Rgb(108 + n * 10, 78 + n * 8, 58 + n * 6) : Rgb(78 + pit * 26 + n * 9, 80 + pit * 26 + n * 9, 84 + pit * 26 + n * 9);
            }
            default: return null;
        }
    }

    /// <summary>Glas des Leuchtrings: senkrecht geriffelt; brennt es, strahlt jede Rippe in der Mitte fast weiß.</summary>
    private static Texel ShorePostGlass(int seed, int px, int py, (int R, int G, int B) c, double glow)
    {
        double rib = 1 - System.Math.Abs(Wrap(px, 4) - 1.5) / 1.5, v = (Hashing.Unit(seed, px, py, 3) - 0.5) * 8;
        if (glow <= 0) return Tone(c, rib * 26 - 14 + v);
        double core = rib * 0.5;
        return Rgb(c.R + (255 - c.R) * core + v, c.G + (255 - c.G) * core + v, c.B + (255 - c.B) * core + v);
    }
}
