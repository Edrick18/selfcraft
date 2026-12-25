using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Erzsuche: je Mittel zehn Oberflächen (<see cref="Prospecting"/>), ab 40 Symbole.</summary>
public static partial class TextureAtlas
{
    private static Texel? ProspectTexel(int k, int x, int y) => k switch
    {
        < Prospecting.HammerTiles + 10 => HammerTexel(k - Prospecting.HammerTiles, x, y),
        <= Prospecting.ChromiteTiles + 2 * Minerals.ChromiteSides => ChromiteTile(k - Prospecting.ChromiteTiles, x, y), // TextureAtlas.Chromite.cs
        < Prospecting.DrillTiles => null, // 17–19 sind frei
        < Prospecting.PanTiles => DrillTexel(k - Prospecting.DrillTiles, x, y),
        < Modern.GroupSurfaces => PanTexel(k - Prospecting.PanTiles, x, y),
        _ => null,
    };
}
