using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Paket Modes: der Fluchtstab der Landvermesser, ein Rundstab in roten und weißen Feldern.
public static partial class Models
{
    /// <summary>Aufrecht wie die Werkzeuge: unten die Spitze aus Eisen, darüber sechs Felder, am Griff eine Dosenlibelle zum Lotrechtstellen, oben eine Kappe.</summary>
    private static List<ModelBox>? PoleShape(ushort id)
    {
        if (id != PoleItems.Pole) return null;
        int first = ContentPacks.Of(ContentId.Modes).FirstTile;
        int red = first + ModeBlocks.TilePoleRed, white = first + ModeBlocks.TilePoleWhite;
        int iron = BlockRegistry.TileToolMetal0 + 2, brass = BlockRegistry.TileToolMetal0;
        var list = new List<ModelBox>();
        void Round(float y0, float y1, float r, int tile) // zwei Quader über Kreuz: rund genug für einen Stab
        {
            list.Add(new(-r, y0, -r * 0.6f, r, y1, r * 0.6f, tile));
            list.Add(new(-r * 0.6f, y0, -r, r * 0.6f, y1, r, tile));
        }
        Round(-11, -10.2f, 0.25f, iron);
        Round(-10.2f, -9.2f, 0.5f, iron);
        Round(-9.2f, -8, 0.95f, iron);
        for (int i = 0; i < 6; i++) Round(-8 + i * 2.7f, -5.3f + i * 2.7f, 0.8f, i % 2 == 0 ? red : white);
        Round(8.2f, 8.9f, 0.95f, iron);
        Round(8.9f, 9.3f, 0.6f, iron);
        list.Add(new(-1.05f, 1.6f, -1.05f, 1.05f, 2.3f, 1.05f, iron)); // Schelle
        list.Add(new(1.05f, 1.7f, -0.35f, 2, 2.2f, 0.35f, iron));      // Arm der Libelle
        list.Add(new(2, 1.5f, -0.9f, 3.8f, 2.3f, 0.9f, brass));        // Dose
        list.Add(new(2.3f, 2.3f, -0.6f, 3.5f, 2.55f, 0.6f, Clutter.Tile(Clutter.TileGlass))); // Glas
        return list;
    }
}
