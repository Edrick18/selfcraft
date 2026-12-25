using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Halfter: Nasenriemen, Backenriemen, Genickstück und Ringe, daneben das aufgerollte Seil
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? HalterItem(ushort id)
    {
        if (id != ItemIds.Halter) return null;
        int strap = Draft.TileOf(Draft.HalterTiles), ring = Draft.TileOf(Draft.HalterTiles + 1), rope = Draft.TileOf(Draft.HalterTiles + 2);
        return
        [
            new ModelBox(3, 2, 5, 9, 3.2f, 6, strap), new ModelBox(3, 2, 10, 9, 3.2f, 11, strap), // Nasenriemen
            new ModelBox(3, 2, 6, 4, 3.2f, 10, strap), new ModelBox(8, 2, 6, 9, 3.2f, 10, strap),
            new ModelBox(8, 3.2f, 5, 9, 11, 6, strap), new ModelBox(8, 3.2f, 10, 9, 11, 11, strap), // Backenriemen
            new ModelBox(8, 11, 5, 9, 12, 11, strap), // Genickstück
            new ModelBox(7.6f, 3.2f, 4.7f, 9.4f, 4.8f, 6.3f, ring), new ModelBox(7.6f, 3.2f, 9.7f, 9.4f, 4.8f, 11.3f, ring),
            new ModelBox(10, 2, 4, 14, 3, 5, rope), new ModelBox(10, 2, 11, 14, 3, 12, rope), // Seil, aufgerollt
            new ModelBox(10, 2, 5, 11, 3, 11, rope), new ModelBox(13, 2, 5, 14, 3, 11, rope),
        ];
    }
}
