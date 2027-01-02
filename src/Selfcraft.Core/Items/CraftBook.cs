using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Eine Zutat: ihr Platz im Rezept, wie viele Stück darin liegen müssen und was dafür gilt.</summary>
public sealed record CraftNeed(int Input, int Amount, ushort Want, ushort[] Variants);

/// <summary>Ein Rezept, wie es der Fertiger kennt.</summary>
public sealed record CraftRecipe(Recipe Recipe, ushort Output, CraftNeed[] Needs)
{
    public int Count => Recipe.Output.Count;

    /// <summary>Diese Zutat ist nur Hilfsmittel: Ein Stück davon kommt nach der Arbeit ins Lager zurück. 0: keine.</summary>
    public ushort Back { get; init; }

    /// <summary>Nicht im Raster, sondern an einer Maschine am Lager (<see cref="MachineBook"/>); null: der Fertiger macht es selbst.</summary>
    public MachineWay? Way { get; init; }
}

/// <summary>
/// Denkendes Lager: das Rezeptbuch der Fertiger, einmal gebaut und nach Ergebnis geordnet. Es kommt aus <see cref="Recipes.All"/>, neue
/// Rezepte sind also von selbst dabei; dazu kommt, was der Spieler von Hand in der Welt macht (<see cref="LogWork.CrafterRecipes"/>, <see cref="GroundWork.CrafterRecipes"/>). Nicht darin steht, was Ausrüstung in Werkstoff zerlegt oder Halbblöcke wieder zusammensetzt: Sonst
/// nähme ein Auftrag über Bleche die eingelagerten Stiefel auseinander.
/// </summary>
public static class CraftBook
{
    public static readonly IReadOnlyList<CraftRecipe> All = [.. Recipes.All.Where(r => !Dismantles(r)).Select(r => new CraftRecipe(r, r.Output.Id, Needs(r))), .. LogWork.CrafterRecipes(), .. GroundWork.CrafterRecipes(), .. Cooking.CrafterRecipes(), .. Content.LiquidBook.CrafterRecipes()];

    private static readonly Dictionary<ushort, CraftRecipe[]> ByOutput = All.GroupBy(r => r.Output).ToDictionary(g => g.Key, g => g.ToArray());

    /// <summary>Alle Rezepte, die das ergeben.</summary>
    public static CraftRecipe[] For(ushort item) => ByOutput.TryGetValue(item, out var list) ? list : [];

    public static bool CanMake(ushort item) => ByOutput.ContainsKey(item);

    /// <summary>
    /// Nutzt sich eine Zutat ab (Werkzeug, Rüstung), das Ergebnis aber nicht, werden Halbblöcke und Schornsteine wieder zum vollen Block, Holzblöcke wieder zu
    /// Brettern, ein Korb wieder zu Schilf oder Metall zu Bruch, oder kommt es darauf an, was in einem Rähmchen ist?
    /// </summary>
    public static bool Dismantles(Recipe r) => MetalItems.IsScrapRecipe(r.Id) || HiveItems.NeedsLook(r) || Shapes.IsSlab(r.Inputs[0]) || Shapes.IsChimney(r.Inputs[0]) || Boards.Is(r.Output.Id) || r.Inputs[0] == BlockIds.ReedBasket || ItemRegistry.Get(r.Output.Id).Durability == 0 && r.Inputs.Any(i => ItemRegistry.Get(i).Durability > 0);

    /// <summary>Zutaten, die nur eines zulassen, zuerst: Eine Auswahl nimmt ihnen dann nichts weg.</summary>
    private static CraftNeed[] Needs(Recipe r) => [.. r.Inputs
        .Select((want, i) => new CraftNeed(i, r.Amount(i), want, [.. Recipes.Variants(want, r.Strict(want)).Distinct()]))
        .OrderBy(n => n.Variants.Length)];

    /// <summary>
    /// Was sich mit diesen Dingen und Werkzeugen überhaupt erreichen lässt, auch über Zwischenschritte, ohne auf Mengen zu achten: eine
    /// billige Vorauswahl für <see cref="CraftPlanner.Fits"/>. <paramref name="machines"/>: die Maschinen, die am Lager hängen.
    /// </summary>
    public static List<ushort> Reachable(IEnumerable<ushort> items, IReadOnlySet<ToolKind> tools, IReadOnlySet<ContainerKind>? machines = null)
    {
        IReadOnlyList<CraftRecipe> all = machines is { Count: > 0 } ? [.. All, .. MachineBook.All.Where(r => MachineBook.Stands(r.Way!, machines))] : All;
        var have = new bool[ushort.MaxValue + 1];
        foreach (ushort id in items) have[id] = true;
        var made = new List<ushort>();
        var known = new bool[ushort.MaxValue + 1];
        for (bool more = true; more;)
        {
            more = false;
            foreach (var r in all)
            {
                if (known[r.Output] || !r.Recipe.Tools.All(tools.Contains)) continue;
                bool ok = true;
                foreach (var n in r.Needs)
                {
                    bool any = false;
                    foreach (ushort v in n.Variants) any |= have[v];
                    if (!any) { ok = false; break; }
                }
                if (!ok) continue;
                known[r.Output] = have[r.Output] = more = true;
                made.Add(r.Output);
            }
        }
        return made;
    }
}
