using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Hafen“: 0–13 Ladesäule, 14–23 Eisschollen, 24–33 Echolot, 34–39 Schleppnetz, ab 40 Symbole.</summary>
public static partial class TextureAtlas
{
    private static Texel? HarborTexel(int k, int x, int y) => k switch
    {
        < 14 => ShorePostTexel(k, x, y),
        < 24 => IceFloeTexel(k, x, y),
        < 34 => SounderTexel(k, x, y),
        >= NetHeap and <= 39 => BoatNetTexel(k, x, y),
        _ => null,
    };
}
