using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

// Nägel und Bänder (Items/Nails.cs)
public static partial class Models
{
    /// <summary>
    /// Zwei gelochte Bänder und daneben drei lose Nägel mit breitem Kopf und Spitze. Zusammen so breit, hoch und dick wie ein Stück aus der
    /// Schmiedevorlage (8 × 6 × 1), damit es am Boden so groß liegt, wie man es geschmiedet hat.
    /// </summary>
    private static List<ModelBox>? BuildNails(ushort id)
    {
        if (Items.Nails.MetalOf(id) is not { } metal) return null;
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), hole = MfTile(MaterialFormParts.DarkHole);
        var list = new List<ModelBox>();
        foreach (var (x, y0) in ((float, float)[])[(0, 0), (1.85f, 0.5f)])
        {
            list.Add(MfB(x, y0, 0, x + 1.45f, 6, 0.6f, face, edge));
            foreach (float at in (float[])[y0 + 0.8f, 4.5f])
                list.Add(MfB(x + 0.35f, at, 0.45f, x + 1.1f, at + 0.75f, 0.7f, hole));
        }
        // die Köpfe abwechselnd oben und unten; jeder Nagel eine Spur höher als der vorige, sonst flimmerten sie, wo sie sich berühren
        foreach (var (x, turn, z) in ((float, float, float)[])[(4.6f, -8, 0.02f), (6.2f, 184, 0.14f), (7.8f, 8, 0.26f)])
        {
            ModelBox Part(float hx, float y0, float y1, float z0, float z1, int tile, int top = -1) =>
                new(x - hx, y0, z + z0, x + hx, y1, z + z1, tile, RotZ: turn, Ox: x, Oy: 3, Oz: z, TopTile: top);
            list.Add(Part(0.55f, 1.4f, 4.6f, 0.05f, 0.8f, face));     // Schaft
            list.Add(Part(0.26f, 0.5f, 1.4f, 0.2f, 0.65f, edge));     // Spitze
            list.Add(Part(1.05f, 4.6f, 5.7f, 0, 0.95f, edge, face));  // breiter Kopf
        }
        return MfFit(list, 12);
    }
}
