using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Vorrats: je Teil zwanzig Oberflächen (<see cref="Larder"/>), ab 40 Symbole.</summary>
public static partial class TextureAtlas
{
    private static Texel? LarderTexel(int k, int x, int y) => k switch
    {
        < Larder.SmokeTiles => SaltTexel(k - Larder.SaltTiles, x, y),
        < Modern.GroupSurfaces => SmokeTexel(k - Larder.SmokeTiles, x, y),
        _ => null,
    };
}
