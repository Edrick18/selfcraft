using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

// Nägel und Bänder (Items/Nails.cs)
public static partial class Models
{
    /// <summary>Zwei gelochte Bänder über Kreuz, davor drei Nägel mit breiten Köpfen.</summary>
    private static List<ModelBox>? BuildNails(ushort id)
    {
        if (Items.Nails.MetalOf(id) is not { } metal) return null;
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), hole = World.BlockRegistry.TileCharcoal;
        var list = new List<ModelBox>();
        void Strap(float z, float turn)
        {
            list.Add(new ModelBox(1.5f, 9.1f, z, 14.5f, 10.9f, z + 0.35f, face, RotZ: turn, Ox: 8, Oy: 10));
            foreach (float x in (float[])[2.6f, 7.6f, 12.6f]) list.Add(new ModelBox(x, 9.6f, z + 0.3f, x + 0.8f, 10.4f, z + 0.5f, hole, RotZ: turn, Ox: 8, Oy: 10));
        }
        Strap(7.2f, 38);
        Strap(7.75f, -38);
        foreach (float x in (float[])[3.2f, 7.6f, 12.0f])
        {
            list.Add(new ModelBox(x, 2.2f, 8.4f, x + 0.8f, 6.6f, 9.2f, edge));             // Schaft
            list.Add(new ModelBox(x + 0.2f, 1.2f, 8.6f, x + 0.6f, 2.2f, 9.0f, edge));      // Spitze
            list.Add(new ModelBox(x - 0.6f, 6.6f, 7.9f, x + 1.4f, 7.3f, 9.7f, face));      // Kopf
        }
        return MfFit(list, 12);
    }
}
