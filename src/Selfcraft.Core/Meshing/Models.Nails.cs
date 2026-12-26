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
        foreach (var (x, y0) in ((float, float)[])[(0, 0), (1.6f, 0.5f)])
        {
            list.Add(MfB(x, y0, 0, x + 1.1f, 6, 0.5f, face, edge));
            foreach (float at in (float[])[y0 + 0.8f, 4.7f])
                list.Add(MfB(x + 0.3f, at, 0.4f, x + 0.8f, at + 0.5f, 0.58f, hole));
        }
        // die Köpfe abwechselnd oben und unten; jeder Nagel eine Spur höher als der vorige, sonst flimmerten sie, wo sie sich berühren
        foreach (var (x, turn, z) in ((float, float, float)[])[(4.1f, -7, 0.02f), (5.65f, 184, 0.1f), (7.1f, 8, 0.18f)])
        {
            ModelBox Part(float hx, float y0, float y1, float z0, float z1, int tile, int top = -1) =>
                new(x - hx, y0, z + z0, x + hx, y1, z + z1, tile, RotZ: turn, Ox: x, Oy: 3, Oz: z, TopTile: top);
            list.Add(Part(0.38f, 1.2f, 4.9f, 0.05f, 0.62f, face));     // Schaft
            list.Add(Part(0.18f, 0.5f, 1.2f, 0.15f, 0.52f, edge));     // Spitze
            list.Add(Part(0.72f, 4.9f, 5.6f, 0, 0.82f, edge, face));   // breiter Kopf
        }
        return MfFit(list, 12);
    }
}
