using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Schleppnetzes (Gruppe „Hafen“, 34–39): der Fang im Netz.</summary>
public static partial class TextureAtlas
{
    /// <summary>Fisch an Fisch, dicht gepackt.</summary>
    internal const int NetHeap = 34;

    private static Texel? BoatNetTexel(int k, int px, int py)
    {
        double n = Hashing.Unit(981, px, py, k) - 0.5;
        switch (k)
        {
            case NetHeap:
            {
                // Reihen von Leibern, jede versetzt: dunkler Rücken, helle Flanke, silbriger Bauch, dazwischen Schatten; vorn ein Auge
                const int high = 8, length = 16;
                int row = py / high, inRow = py % high, along = Wrap(px + row * 7 + (int)(Hashing.Unit(982, row, 0, k) * 3), length), fish = (px + row * 7) / length;
                double t = (along + 0.5) / length, body = System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.72)) * 0.5 * high;
                double off = inRow - (high - 1) / 2.0;
                if (System.Math.Abs(off) > body + 0.2) return Tone((52, 58, 62), n * 8);
                if (along == 3 && inRow == 3) return (22, 24, 26, 255);
                if (along == 2 && inRow == 3) return Tone((226, 222, 198), 0);
                double shade = (Hashing.Unit(983, fish, row, k) - 0.5) * 26 + ((px + py) % 3 == 0 ? 10 : -4);
                return off < -body * 0.35 ? Tone((112, 128, 132), shade + n * 8) : off < body * 0.45 ? Tone((188, 198, 200), shade + n * 10) : Tone((224, 230, 228), shade * 0.6 + n * 6);
            }
            default:
                return null;
        }
    }
}
