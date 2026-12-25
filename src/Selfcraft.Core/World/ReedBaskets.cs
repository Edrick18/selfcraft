using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Standkorb aus Schilf (<see cref="ReedBaskets"/>): 12350, der Bereich bis 12374 gehört ihm.</summary>
    public const ushort ReedBasket = 12350;
}

/// <summary>
/// Standkorb: der erste Behälter der Steinzeit, geflochten aus Schilfhalmen, ohne Säge, Nägel und Feuer. Acht Felder und die Menge Schilf wie im Vorbild; anders als
/// im Vorratsgefäß hält sich Essen darin nicht länger. Das Messer schneidet ihn wieder auf, die Hälfte der Halme ist danach noch zu gebrauchen.
/// </summary>
public static class ReedBaskets
{
    public const int Slots = 8, Stalks = 24, StalksBack = 12;

    public static IEnumerable<Recipe> Recipes() =>
    [
        new(3652, new ItemStack(BlockIds.ReedBasket, 1), [.. Enumerable.Repeat(ItemIds.ReedStalk, 8)]) { Shape = "# #/###/###", Amounts = [.. Enumerable.Repeat(Stalks / 8, 8)] },
        new(3653, new ItemStack(ItemIds.ReedStalk, StalksBack), [BlockIds.ReedBasket], ToolKind.Knife),
    ];
}

public static partial class BlockRegistry
{
    private static BlockDef ReedBasketBlock()
    {
        int weave = BagBlocks.Tile(BagBlocks.TileWicker);
        return new BlockDef(BlockIds.ReedBasket, "reed_basket", "Standkorb", RenderKind.Model, false, 0.5f, BlockIds.ReedBasket, weave, weave, weave)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Plant, Box = (2, 0, 2, 14, 11, 14), ItemTile = TileReedBasket };
    }
}
