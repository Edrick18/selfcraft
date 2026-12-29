using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Gittertür und Gitterfalltür (Vintage Story „barred“ Metalltüren): wie die Eisentür und die eiserne Falltür, nur aus Stäben. Man sieht und hört
/// hindurch und sie lassen Wärme und Rauch ziehen.
/// </summary>
public sealed partial class JoineryPack
{
    private static IEnumerable<BlockDef> BarBlocks() =>
    [
        .. BlockRegistry.DoorStates(JoineryIds.BarDoor, "bar_door", "Gittertür", BlockRegistry.TileGateIron, Tile(TileBarDoorIcon), BlockMaterial.Stone, 8f),
        .. Enumerable.Range(0, Gates.HatchStates).Select(i =>
        {
            ushort id = (ushort)(JoineryIds.BarHatch + i);
            var f = Gates.Frame(new ChunkMap(), default, id);
            return new BlockDef(id, i == 0 ? "bar_hatch" : $"bar_hatch_{i}", "Gitterfalltür", RenderKind.Model, Gates.SolidBoxes(id).Count > 0, 6f, JoineryIds.BarHatch,
                BlockRegistry.TileGateIron, BlockRegistry.TileGateIron, BlockRegistry.TileGateIron)
            {
                Interactable = true, Material = BlockMaterial.Stone, ItemTile = Tile(TileBarHatchIcon), Box = (f.X0, f.Y0, f.Z0, f.X1, f.Y1, f.Z1),
            };
        }),
    ];

    // Vintage Story: die Gittertür aus acht Stäben, die Falltür aus vier Stäben und zwei Nägeln; zwei Stäbe sind ein Barren
    private static IEnumerable<Recipe> BarRecipes()
    {
        ushort iron = Metals.Ingot(Metal.Iron), nails = Nails.Of(Metal.Iron);
        yield return new Recipe(16201, new ItemStack(JoineryIds.BarDoor, 1), [iron, iron, iron, iron], ToolKind.Chisel) { Shape = "##T/##", Amounts = [1, 1, 1, 1] };
        yield return new Recipe(16202, new ItemStack(JoineryIds.BarHatch, 1), [iron, iron, nails, nails], ToolKind.Chisel) { Shape = "##T/##", Amounts = [1, 1, 1, 1] };
    }

    private static string? BarSource(ushort id) => id switch
    {
        JoineryIds.BarDoor => "Eisentür aus Stäben: Man sieht und hört hindurch, Wärme und Rauch ziehen durch. Rechtsklick öffnet und schließt sie",
        JoineryIds.BarHatch => "Luke aus Stäben: hält wie die eiserne Falltür, lässt aber Blick, Regen und Luft durch. Rechtsklick öffnet und schließt sie",
        _ => null,
    };
}
