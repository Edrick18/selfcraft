using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Halfter: Kacheln 0–9 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? HalterTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9880 + k * 37;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case 0: // Lederriemen: glatt, mit heller Naht an beiden Kanten
                return (py & 7) is 1 or 6 && (px & 3) < 2 ? Tone((186, 150, 100), n * 6) : Tone((112, 70, 40), Fbm(seed, x, y, 8) * 12 + n * 4);
            case 1: // Bronzering
                return Tone((176, 124, 58), Value(seed, x, y, 4) * 18 + n * 6);
            case 2: // gedrehtes Seil
            {
                int m = Wrap(px + py * 2, 8);
                return Tone((176, 146, 96), (m < 2 ? -44 : m < 4 ? 4 : m < 6 ? 18 : -8) + n * 8);
            }
            default:
                return null;
        }
    }
}
