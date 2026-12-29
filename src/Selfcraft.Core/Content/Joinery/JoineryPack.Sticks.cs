using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Stocklage (Vintage Story „stickslayer“): neun Stöcke flach nebeneinander auf dem Boden, man geht darüber hinweg; abgebaut gibt sie die neun
/// Stöcke zurück. Angespitzte Pfähle (Vintage Story „palisadestakes“): schräg in den Boden gerammte Spitzen als Sperre; dort gibt es kein
/// Rezept, bei uns werden sie mit dem Beil gespitzt.
/// </summary>
public sealed partial class JoineryPack
{
    private static IEnumerable<BlockDef> StickBlocks()
    {
        for (int f = 0; f < 4; f++) // nur drei Pixel hoch und ohne Widerstand (Vintage Story: ein Pixel)
            yield return new BlockDef((ushort)(JoineryIds.StickLayer + f), "stick_layer" + (f == 0 ? "" : "_" + f), "Stocklage", RenderKind.Model, false, 1.5f,
                JoineryIds.StickLayer, BlockRegistry.TileLogSide, BlockRegistry.TileLogSide, BlockRegistry.TileLogSide)
            {
                Material = BlockMaterial.Wood, NeedsSupport = true, Box = (0, 0, 0, 16, 3, 16),
            };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(JoineryIds.Stakes + f), "sharpened_stakes" + (f == 0 ? "" : "_" + f), "Angespitzte Pfähle", RenderKind.Model, true, 1.2f,
                JoineryIds.Stakes, BlockRegistry.TileLogSide, BlockRegistry.TileLogSide, BlockRegistry.TileLogSide)
            {
                Material = BlockMaterial.Wood, NeedsSupport = true,
            };
    }

    private static IEnumerable<Recipe> StickRecipes()
    {
        const ushort stick = ItemIds.Stick;
        yield return new Recipe(16204, new ItemStack(JoineryIds.StickLayer, 1), [stick, stick, stick, stick, stick, stick, stick, stick, stick], ToolKind.None) { Shape = "###/###/###" };
        yield return new Recipe(16205, new ItemStack(JoineryIds.Stakes, 2), [stick, stick, Grid.AnyLog, Grid.AnyLog], ToolKind.Axe) { Shape = "##T/##" };
    }

    private static string? StickSource(ushort id) => id switch
    {
        JoineryIds.StickLayer => "Neun Stöcke flach auf den Boden gelegt; abgebaut gibt die Lage die Stöcke zurück",
        JoineryIds.Stakes => "Mit dem Beil gespitzte Pfähle, schräg eingerammt: eine Sperre vor Zaun und Tor",
        _ => null,
    };
}
