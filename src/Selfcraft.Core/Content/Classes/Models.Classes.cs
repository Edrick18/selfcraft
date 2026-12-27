using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Wächterwaffen: die geschmiedete Klinge und der eiserne Rundschild, beide in den dunklen Flächen des Pakets
/// (<see cref="Content.Classes.ClassTiles"/>), so erkennt man sie vom gewöhnlichen Eisen.
/// </summary>
public static partial class Models
{
    private static int ClassTile(int index) => ContentPacks.Of(ContentId.Classes).FirstTile + index;

    private static List<ModelBox>? ClassTool(ushort id)
    {
        if (id != ItemIds.GuardBlade || ItemRegistry.Tool(id) is not { } tool) return null;
        int dark = ClassTile(Content.Classes.ClassTiles.Surface), bright = ClassTile(Content.Classes.ClassTiles.Edge);
        return SmithedBody(tool, ToolStyle.Forged, dark, bright, BlockRegistry.TileToolWood, bright, -1);
    }

    private static List<ModelBox> ClassShield(ushort id, List<ModelBox> boxes)
    {
        if (id != ItemIds.GuardShield) return boxes;
        int plate = ToolMaterials.SurfaceTile(Items.Metal.Iron), light = ToolMaterials.EdgeTile(Items.Metal.Iron);
        return [.. boxes.Select(b => b.Tile == plate ? b with { Tile = ClassTile(Content.Classes.ClassTiles.Surface) } : b.Tile == light ? b with { Tile = ClassTile(Content.Classes.ClassTiles.Edge) } : b)];
    }
}
