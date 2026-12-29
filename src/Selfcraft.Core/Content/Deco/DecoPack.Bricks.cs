using System.Collections.Generic;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Teil „Bricks“ von Bauen und Deko: Treppen, Halbblöcke und Schornsteine der farbigen Ziegelmauern direkt aus Ziegeln und Mörtel, so wie in Vintage Story
// (brickstairs.json, brickslabs.json, chimney.json). Die Bauteile selbst gehören zu Shapes; aus den Mauern geschnitten kosten sie mit dem Hammer das Übliche.
public sealed partial class DecoPack
{
    /// <summary>Die Farbtöne mit Bauteilen (Stelle in <see cref="OreIds.ColoredBricks"/>): alle außer dem Klinker.</summary>
    internal static readonly int[] ShapedBrickColors = [0, 1, 2, 4, 5, 6];

    private const int BrickShapeRecipe = 110;

    private IEnumerable<Recipe> BrickRecipes()
    {
        const ushort mortar = ItemIds.Mortar;
        int r = FirstRecipe + BrickShapeRecipe;
        foreach (int color in ShapedBrickColors)
        {
            ushort brick = OreIds.ColoredBricks[color];
            int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == OreIds.BrickWall(color));
            yield return new Recipe(r++, new ItemStack(Shapes.Stair(m), 4), [brick, brick, brick, mortar, brick, brick, brick, brick]) { Shape = "##_/###/###" };
            yield return new Recipe(r++, new ItemStack(Shapes.Slab(m), 4), [brick, mortar, brick, brick, brick, brick]) { Shape = "###/###" };
            yield return new Recipe(r++, new ItemStack(Shapes.Chimney(m), 1), [brick, mortar, brick, mortar, brick, brick, brick]) { Shape = "_#_/###/###" };
        }
    }
}
