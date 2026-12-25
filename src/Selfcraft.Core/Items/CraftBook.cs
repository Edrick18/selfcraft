using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Eine Zutat: ihr Platz im Rezept, wie viele Stück darin liegen müssen und was dafür gilt.</summary>
public sealed record CraftNeed(int Input, int Amount, ushort Want, ushort[] Variants);

/// <summary>Ein Rezept des Werkbankrasters, wie es der Fertiger kennt: Bretter sind je Holzart ein eigenes, damit das Ergebnis feststeht.</summary>
public sealed record CraftRecipe(Recipe Recipe, ushort Output, CraftNeed[] Needs)
{
    public int Count => Recipe.Output.Count;
}

/// <summary>
/// Denkendes Lager: das Rezeptbuch der Fertiger, einmal gebaut und nach Ergebnis geordnet. Es kommt aus <see cref="Recipes.All"/>, neue
/// Rezepte sind also von selbst dabei. Nicht darin steht, was Ausrüstung in Werkstoff zerlegt oder Halbblöcke wieder zusammensetzt: Sonst
/// nähme ein Auftrag über Bleche die eingelagerten Stiefel auseinander.
/// </summary>
public static class CraftBook
{
    public static readonly IReadOnlyList<CraftRecipe> All = [.. Recipes.All.Where(r => !Dismantles(r)).SelectMany(Concrete)];

    private static readonly Dictionary<ushort, CraftRecipe[]> ByOutput = All.GroupBy(r => r.Output).ToDictionary(g => g.Key, g => g.ToArray());

    /// <summary>Alle Rezepte, die das ergeben.</summary>
    public static CraftRecipe[] For(ushort item) => ByOutput.TryGetValue(item, out var list) ? list : [];

    public static bool CanMake(ushort item) => ByOutput.ContainsKey(item);

    /// <summary>
    /// Nutzt sich eine Zutat ab (Werkzeug, Rüstung), das Ergebnis aber nicht, werden Halbblöcke und Schornsteine wieder zum vollen Block, oder kommt es darauf
    /// an, was in einem Rähmchen ist?
    /// </summary>
    public static bool Dismantles(Recipe r) => HiveItems.NeedsLook(r) || Shapes.IsSlab(r.Inputs[0]) || Shapes.IsChimney(r.Inputs[0]) || ItemRegistry.Get(r.Output.Id).Durability == 0 && r.Inputs.Any(i => ItemRegistry.Get(i).Durability > 0);

    private static IEnumerable<CraftRecipe> Concrete(Recipe r)
    {
        if (r.Output.Id != Recipes.AnyPlanks || !r.Inputs.Contains(Recipes.AnyLog)) return [new CraftRecipe(r, r.Output.Id, Needs(r, 0))];
        // Bretter haben die Holzart des Stamms (wie in Recipes.Match): je Holzart ein Rezept, nur mit deren Stamm
        return Trees.All.Where(t => Trees.PlanksOf(t.Log) != 0).Select(t => new CraftRecipe(r, Trees.PlanksOf(t.Log), Needs(r, t.Log)));
    }

    /// <summary>Zutaten, die nur eines zulassen, zuerst: Eine Auswahl nimmt ihnen dann nichts weg.</summary>
    private static CraftNeed[] Needs(Recipe r, ushort log) => [.. r.Inputs
        .Select((want, i) => new CraftNeed(i, r.Amount(i), want, want == Recipes.AnyLog && log != 0 ? [log] : [.. Recipes.Variants(want, r.Exact).Distinct()]))
        .OrderBy(n => n.Variants.Length)];

    /// <summary>
    /// Was sich mit diesen Dingen und Werkzeugen überhaupt erreichen lässt, auch über Zwischenschritte, ohne auf Mengen zu achten: eine
    /// billige Vorauswahl für <see cref="CraftPlanner.Fits"/>.
    /// </summary>
    public static List<ushort> Reachable(IEnumerable<ushort> items, IReadOnlySet<ToolKind> tools)
    {
        var have = new bool[ushort.MaxValue + 1];
        foreach (ushort id in items) have[id] = true;
        var made = new List<ushort>();
        var known = new bool[ushort.MaxValue + 1];
        for (bool more = true; more;)
        {
            more = false;
            foreach (var r in All)
            {
                if (known[r.Output] || r.Recipe.Tool != ToolKind.None && !tools.Contains(r.Recipe.Tool)) continue;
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
