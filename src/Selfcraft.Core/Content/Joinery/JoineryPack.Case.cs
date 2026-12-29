using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Hohe Vitrine (Vintage Story „talldisplaycase“): ein ganzer Block Glas auf niedrigem Sockel. Sie zeigt vier Stücke wie die niedrige Vitrine
/// (<see cref="Shelves"/>), nur darf Hohes darin stehen.
/// </summary>
public sealed partial class JoineryPack
{
    private static IEnumerable<BlockDef> TallCaseBlocks() => Enumerable.Range(0, 4).Select(f =>
        new BlockDef((ushort)(JoineryIds.TallCase + f), "display_case_tall" + (f == 0 ? "" : "_" + f), "Hohe Vitrine", RenderKind.Model, true, 1.5f, JoineryIds.TallCase,
            BlockRegistry.TilePlanks, BlockRegistry.TilePlanks, BlockRegistry.TilePlanks)
        {
            Interactable = true, NeedsSupport = true, Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 16, 15),
        });

    // Vintage Story: ein Glasblock auf zwei Brettern. Die niedrige nimmt bei uns schon eine Scheibe Glas, darum braucht die hohe zwei
    private static IEnumerable<Recipe> TallCaseRecipes()
    {
        yield return new Recipe(16200, new ItemStack(JoineryIds.TallCase, 1), [ItemIds.Glass, ItemIds.Glass, Grid.AnyBoard], ToolKind.None)
        {
            Shape = "#/#/#", Amounts = [1, 1, 2],
        };
    }

    private static string? TallCaseSource(ushort id) => id == JoineryIds.TallCase
        ? $"Zeigt bis zu {Shelves.ShowPlaces} Stücke in einem hohen Glaskasten; ein einzelnes steht groß in der Mitte. Rechtsklick stellt hinein, mit leerer Hand holst du heraus" : null;
}
