using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rezepte der Zäune und Zauntore: Nummern 3930–3999. Der Flechtzaun steht bei den Steinzeit-Rezepten (102), sein Tor bei den Toren (1232).
///
/// <para>Anordnung und Mengen wie in Vintage Story; das Holz des Zauns ist das der Bretter oder Stämme. Den Eisenzaun kann man dort nicht herstellen. Er
/// folgt hier dem Muster des Bretterzauns, Eisenblech statt Bretter und Nägel und Bänder statt Stöcke: Mit <see cref="Forging"/> gerechnet steckt in jedem Stück ein guter Barren,
/// so viel wie in einem Block des Fallgatters, und im Tor so viel wie in der eisernen Falltür.</para>
/// </summary>
public static class FenceItems
{
    /// <summary>Rezeptnummern: 3930 Bretterzaun, 3942 sein Tor, 3954 grober Zaun, 3964 sein Tor, dahinter die übrigen.</summary>
    public const int BoardRecipe = 3930, BoardGateRecipe = BoardRecipe + Fences.BoardWoods, RoughRecipe = BoardGateRecipe + Fences.BoardWoods,
        RoughGateRecipe = RoughRecipe + Fences.RoughWoods, OtherRecipe = RoughGateRecipe + Fences.RoughWoods;

    internal static IEnumerable<Recipe> Recipes()
    {
        const ushort stick = ItemIds.Stick, cane = ItemIds.BambooStakes, stone = ItemIds.StoneChunk, plate = ItemIds.IronPlate;
        ushort nails = Nails.Of(Metal.Iron);

        static Recipe R(int id, int output, int count, string shape, params ushort[] parts) => new(id, new ItemStack((ushort)output, count), parts) { Shape = shape, Exact = true };

        for (int w = 0; w < Fences.BoardWoods; w++)
        {
            ushort board = (ushort)(ItemIds.Board0 + w);
            yield return R(BoardRecipe + w, BlockIds.BoardFence + w, 8, "###/###", board, stick, board, board, stick, board);
            yield return R(BoardGateRecipe + w, BlockIds.BoardGate + w * Gates.FenceGateStates, 1, "###/###", stick, board, stick, stick, board, stick);
        }
        for (int w = 0; w < Fences.RoughWoods; w++)
        {
            ushort log = Fences.LogOf(w);
            yield return new(RoughRecipe + w, new ItemStack((ushort)(BlockIds.RoughFence + w), 8), [stick, log, stick, log], ToolKind.Axe) { Shape = "T#_/###", Exact = true };
            yield return new(RoughGateRecipe + w, new ItemStack((ushort)(BlockIds.RoughGate + w * Gates.FenceGateStates), 2), [log, stick, log, stick, log, stick, log, stick], ToolKind.Axe)
                { Shape = "T##/###/###", Exact = true };
        }
        yield return R(OtherRecipe, BlockIds.BambooFence, 8, "###/###", cane, cane, cane, cane, cane, cane);
        yield return R(OtherRecipe + 1, BlockIds.BambooGate, 1, "###/###", stick, cane, stick, stick, cane, stick);
        yield return R(OtherRecipe + 2, BlockIds.StoneFence, 1, "###/###", stone, stone, stone, stone, stone, stone);
        yield return R(OtherRecipe + 3, BlockIds.IronFence, 8, "###/###", plate, nails, plate, plate, nails, plate);
        yield return R(OtherRecipe + 4, BlockIds.IronGate, 1, "###/###", nails, plate, nails, nails, plate, nails);
    }
}
