using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

// Nägel und Bänder (Items/Nails.cs)
public static partial class Models
{
    /// <summary>Ein gelochtes Band und die Nägel daran, wie sie vom Amboss kommen.</summary>
    private static List<ModelBox>? BuildNails(ushort id)
    {
        if (Items.Nails.MetalOf(id) is not { } metal) return null;
        return MfFit(StruckMetal(id, ToolMaterials.SurfaceTile(metal), ToolMaterials.EdgeTile(metal)), 12);
    }
}
