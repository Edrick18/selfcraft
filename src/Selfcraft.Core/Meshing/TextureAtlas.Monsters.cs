using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Monsterbeute: Dorn (Mitte, Spitze) und seine Hülle.</summary>
public static partial class TextureAtlas
{
    internal const int TileThorn = 0, TileThornTip = 1, TileThornBark = 2;

    private static Texel? MonsterTexel(int k, int x, int y) => k switch
    {
        TileThorn => ThornTexel(x, y, (150, 132, 98), (104, 84, 58)),
        TileThornTip => ThornTexel(x, y, (206, 190, 150), (160, 138, 100)),
        TileThornBark => ThornTexel(x, y, (74, 70, 52), (44, 46, 36)),
        _ => null,
    };

    /// <summary>Holzige Längsfasern zwischen zwei Tönen, dazu feine Sprenkel.</summary>
    private static Texel ThornTexel(int x, int y, (int R, int G, int B) light, (int R, int G, int B) dark)
    {
        uint fibre = (uint)(x * 73856093 ^ (y / 5) * 19349663 ^ 0x51ED27), speck = (uint)(x * 83492791 ^ y * 2654435761);
        fibre = (fibre ^ fibre >> 13) * 1274126177;
        speck = (speck ^ speck >> 15) * 2246822519;
        double t = (fibre >> 8 & 255) / 255.0 * 0.75 + (speck >> 8 & 255) / 255.0 * 0.25;
        byte Mix(int a, int b) => (byte)(a + (b - a) * t);
        return (Mix(light.R, dark.R), Mix(light.G, dark.G), Mix(light.B, dark.B), 255);
    }
}
