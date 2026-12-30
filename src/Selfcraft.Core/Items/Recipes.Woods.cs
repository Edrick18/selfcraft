using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rezepte der Möbel je Holzsorte (<see cref="WoodVariants"/>): aus dem Eichenrezept abgeleitet, statt „beliebiges Brett“ das Brett des Holzes, statt
/// „beliebiger Stamm“ sein Stamm. Liegen gemischte Bretter im Raster, bleibt es beim Eichenrezept. Nummern: 30000 + (Holz − 1) × 50 + Platz in
/// <see cref="Oak"/>; dort wird nur hinten angehängt.
/// </summary>
internal static class WoodRecipes
{
    public const int First = 30000, PerWood = 50;

    private static readonly int[] Oak = [44, 1230, 711, 14150, 14151, 14152, 14153, 14154, 14100, 14101, 14102, 14105, 14106, 14107, 14108, 14109, 12201, 12202, 12203, 12204, 12205, 2453];

    public static bool Is(int id) => id >= First && id < First + (WoodVariants.AllWoods - 1) * PerWood;

    /// <summary>Die Nummer des Eichenrezepts, aus dem dieses stammt; andere bleiben.</summary>
    public static int Base(int id) => Is(id) ? Oak[(id - First) % PerWood] : id;

    /// <summary>Alle Rezepte samt denen der übrigen Hölzer.</summary>
    public static Recipe[] With(Recipe[] all) =>
    [
        .. all,
        .. from wood in Enumerable.Range(1, WoodVariants.AllWoods - 1)
           from r in all
           let slot = System.Array.IndexOf(Oak, r.Id)
           where slot >= 0 && WoodVariants.In(r.Output.Id, wood) != r.Output.Id && (wood < WoodVariants.Woods || !r.Inputs.Contains(Recipes.AnyLog)) // alte Stämme gibt es nicht
           select Of(r, wood, First + (wood - 1) * PerWood + slot),
    ];

    private static Recipe Of(Recipe r, int wood, int id)
    {
        ushort board = Boards.Of(wood), log = wood < WoodVariants.Woods ? Trees.All.First(t => t.Planks == Boards.BlockOf(board)).Log : (ushort)0;
        return r with
        {
            Id = id,
            Output = r.Output with { Id = WoodVariants.In(r.Output.Id, wood) },
            Inputs = [.. r.Inputs.Select(i => i == Recipes.AnyBoard ? board : i == Recipes.AnyLog ? log : WoodVariants.In(i, wood))],
            Exact = r.Shape is null, // ohne Form zählte sonst jedes Brett als „beliebig“
        };
    }
}
