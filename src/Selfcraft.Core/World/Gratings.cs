using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>
/// Roste für Zementations- und Bienenkorbofen: aus Feuerziegeln (<see cref="OreIds.FireGrating"/>) und in den drei Stufen der Schamottesteine (Vintage
/// Story, refractorybrickgrating). Jeder gilt, wo ein Rost verlangt wird.
/// </summary>
public static class Gratings
{
    public const ushort First = Lanterns.End, End = First + OreIds.RefractoryTiers;

    private const int RecipesFrom = 43126;

    /// <summary>Stufe 0 ist der Feuerziegelrost.</summary>
    public static ushort Of(int tier) => tier == 0 ? OreIds.FireGrating : (ushort)(First + tier - 1);

    public static bool Is(ushort id) => id == OreIds.FireGrating || id is >= First and < End;

    public static int TierOf(ushort id) => id is >= First and < End ? id - First + 1 : 0;

    /// <summary>So viel länger hält im Zementationsofen die Kohle, wenn alle Roste mindestens diese Stufe haben; zu dem, was die Mauern bringen.</summary>
    public static double FuelBonus(int tier) => 0.05 * tier;

    private static int TileOf(int tier) => ContentPacks.Of(ContentId.Ores).FirstTile + OreTiles.Wall0 + tier - 1;

    internal static IEnumerable<BlockDef> Defs() => Enumerable.Range(1, OreIds.RefractoryTiers).Select(tier =>
    {
        int tile = TileOf(tier);
        return new BlockDef(Of(tier), $"refractory_grating_{tier}", $"Schamotterost (Stufe {tier})", RenderKind.Model, true, 1.8f, Of(tier), tile, tile, tile)
        { Material = BlockMaterial.Stone, ItemTile = tile };
    });

    internal static IReadOnlyList<ModelBox> Body(ushort id) => Models.GratingOf(TileOf(TierOf(id)));

    /// <summary>Sechs Steine und Mörtel geben drei, wie beim Feuerziegelrost.</summary>
    internal static IEnumerable<Recipe> Recipes() => Enumerable.Range(1, OreIds.RefractoryTiers).Select(tier =>
    {
        ushort brick = OreIds.Refractory(tier);
        return new Recipe(RecipesFrom + tier - 1, new ItemStack(Of(tier), 3), [brick, brick, brick, ItemIds.Mortar, brick, brick, brick]) { Shape = "#_#/###/#_#" };
    });

    public static string? Help(ushort id) => TierOf(id) is > 0 and var tier
        ? $"Aus sechs Schamottesteinen und Mörtel. Gilt überall, wo ein Feuerziegelrost verlangt wird. Haben im Zementationsofen alle Roste mindestens diese Stufe, hält die Kohle {100 * FuelBonus(tier):0} % länger, "
          + "zusätzlich zu dem, was Schamottemauern bringen"
        : null;
}
