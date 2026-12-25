using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Zugtiere: je Teil zehn Oberflächen (<see cref="Draft"/>), ab 40 Symbole.</summary>
public static partial class TextureAtlas
{
    private static Texel? DraftTexel(int k, int x, int y) => k switch
    {
        < Draft.PlowTiles => GinTexel(k - Draft.GinTiles, x, y),
        < Draft.WorksTiles => PlowTexel(k - Draft.PlowTiles, x, y),
        < Draft.HalterTiles => DraftWorksTexel(k - Draft.WorksTiles, x, y),
        < Modern.GroupSurfaces => HalterTexel(k - Draft.HalterTiles, x, y),
        _ => null,
    };
}
