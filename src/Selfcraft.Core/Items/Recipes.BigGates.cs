using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Große Holztore wie in Vintage Story (<c>doors.json</c>): Bretter eines Holzes und Nägel und Bänder, mit denselben Mengen je Feld.
/// Nummern ab <see cref="First"/>: je Holz vier. Eiche nimmt wie die anderen Eichenmöbel jedes Brett und steht darum hinter den übrigen.
/// </summary>
internal static class BigGateRecipes
{
    public const int First = 31000;

    public static IEnumerable<Recipe> All()
    {
        foreach (int wood in Enumerable.Range(1, BigGates.Woods - 1).Append(0))
        {
            ushort w = wood == 0 ? Recipes.AnyBoard : Boards.OfPlanks(Trees.AllPlanks.ElementAt(wood)), n = Recipes.AnyNails;
            Recipe Gate(GateSize size, string shape, ushort[] inputs, int[] amounts) =>
                // nicht gespiegelt: Beim 2×3- und 2×4-Tor unterscheidet sich sonst nur die Menge, und das kleinere nähme die Zutaten des größeren
                new(First + wood * BigGates.Sizes + (int)size, new ItemStack(BigGates.Item(wood, size), 1), inputs) { Shape = shape, Amounts = amounts, Unmirrored = true, ByAmount = true };
            yield return Gate(GateSize.Tall, "##_/##_/###", [w, w, w, w, w, w, n], [2, 2, 2, 2, 2, 2, 1]); // 12 Bretter, 1 Nägel
            yield return Gate(GateSize.Square, "#__/###/###", [n, w, w, w, w, w, w], [2, 2, 2, 2, 2, 2, 2]); // 12 Bretter, 2 Nägel
            yield return Gate(GateSize.Barn, "###/###/###", [w, w, w, w, w, w, n, w, w], [3, 3, 3, 3, 3, 3, 6, 3, 3]); // 24 Bretter, 6 Nägel
            yield return Gate(GateSize.Great, "###/###/###", [w, w, w, w, w, w, w, w, n], [4, 4, 4, 4, 4, 4, 4, 4, 10]); // 32 Bretter, 10 Nägel
        }
    }
}
