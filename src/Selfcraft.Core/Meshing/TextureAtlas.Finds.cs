using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Vintage-Treue 8, Teil 5: roter Ton, Quarz, Goldnugget und kristallisiertes Erz.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) FindsPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileRedClay:
                // Roter Ton: rotbraun, fleckig mit helleren Schlieren (Vintage Story „redclay“)
                return Shade(168, 88, 62, n * 8 + n2 * 7 + (n2 > 0.7 ? 10 : 0));
            case BlockRegistry.TileRedClayBall:
            {
                double dx = (x - 7.5) / 5.6, dy = (y - 8.5) / 4.9;
                double d = dx * dx + dy * dy + Hashing.Unit(23, x, y, 9) * 0.12;
                if (d > 1) return Clear;
                return Shade(170, 90, 64, n * 8 - (dx + dy) * 14);
            }
            case BlockRegistry.TileQuartz:
                return Crystals(x, y, n, (226, 228, 232), (255, 255, 255), 0);
            case BlockRegistry.TileGoldNugget:
            {
                double dx = (x + 0.5 - 8) / 3.6, dy = (y + 0.5 - 9.5) / 2.8;
                double d = dx * dx + dy * dy + Hashing.Unit(261, x, y, 47) * 0.3;
                if (d > 1) return Clear;
                return Shade(232, 184, 52, n * 8 - (dx + dy) * 26 + (dx < -0.3 && dy < -0.2 ? 30 : 0));
            }
            case >= BlockRegistry.TileCrystalOre0 and < BlockRegistry.TileCrystalOre0 + 3:
            {
                int kind = tile - BlockRegistry.TileCrystalOre0;
                // Kupfer grün wie Malachit, Zinnstein dunkelbraun glänzend, Eisen rotbraun wie Roteisenstein
                var (c, hi) = kind switch
                {
                    0 => ((46, 150, 104), (140, 224, 180)),
                    1 => ((60, 44, 38), (176, 160, 150)),
                    _ => ((126, 48, 40), (210, 120, 104)),
                };
                return Crystals(x, y, n, c, hi, kind + 1);
            }
            default:
                return (255, 0, 255, 255);
        }
    }

    /// <summary>Ein Büschel Kristalle auf einem Sockel: schräge Säulen mit heller Kante und Spitze.</summary>
    private static (byte R, byte G, byte B, byte A) Crystals(int x, int y, double n, (int R, int G, int B) c, (int R, int G, int B) hi, int salt)
    {
        foreach (var (bx, top, lean, w) in new[] { (7.5, 2.5, 0.0, 1.8), (4.5, 6.0, -1.5, 1.4), (11.0, 5.0, 1.5, 1.5), (9.0, 8.5, 0.6, 1.1) })
        {
            double t = (14 - (y + 0.5)) / (14 - top);
            if (t < 0 || t > 1) continue;
            double cx = bx + lean * t;
            double half = w * (t > 0.8 ? (1 - t) / 0.2 : 1);
            double dx = x + 0.5 - cx;
            if (System.Math.Abs(dx) > half) continue;
            bool edge = dx < -half + 0.7;
            return edge ? Shade(hi.R, hi.G, hi.B, n * 6) : Shade(c.R, c.G, c.B, n * 10 + (dx > 0 ? -12 : 6) + Hashing.Unit(270 + salt, x, y, 3) * 8);
        }
        if (y >= 13 && y <= 14 && x >= 3 && x <= 12) return Shade(118, 112, 106, n * 10);
        return Clear;
    }
}
