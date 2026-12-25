using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Industrie, Gruppe „Lorenbahn“ (<see cref="Rails"/>): Gegenstände (3320–3359), Rezepte und Kurztexte. Rezeptnummern 2600–2649.</summary>
public static class RailItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [.. WagonItems.Ids];

    public static IEnumerable<ItemDef> Defs() => [.. WagonItems.Defs()];

    public static IEnumerable<Recipe> Recipes() => [.. TrackRecipes(), .. WagonItems.WagonRecipes()];

    /// <summary>So viele Gleise geben zwei Schienenprofile (vorläufig, Claude): eine Strecke soll lang werden dürfen.</summary>
    public const int RailsPerPair = 8;

    /// <summary>Gleise: Rezeptnummern 2600–2624 (die Fahrzeuge haben 2625–2649).</summary>
    private static IEnumerable<Recipe> TrackRecipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        yield return R(2600, Rails.Rail, RailsPerPair, "###", (ItemIds.RailProfile, 1), (Items.Recipes.AnyPlanks, 2), (ItemIds.RailProfile, 1));
        yield return R(2601, Rails.Rail, RailsPerPair, "###", (ItemIds.RailProfile, 1), (ItemIds.Stick, 8), (ItemIds.RailProfile, 1));
        yield return R(2602, Rails.Switch, 1, "#_#/_#_/_#_", (Rails.Rail, 1), (Rails.Rail, 1), (ItemIds.IronPlate, 1), (Rails.Rail, 1));
        yield return R(2603, Rails.Halt, 2, "#/#/#", (ItemIds.IronPlate, 1), (Items.Recipes.AnyPlanks, 2), (Rails.Rail, 2));
        yield return R(2604, Rails.Buffer, 1, "###/_#_", (Items.Recipes.AnyPlanks, 2), (ItemIds.IronPlate, 1), (Items.Recipes.AnyPlanks, 2), (Rails.Rail, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Rails.Rail => "Schienen auf Holzschwellen. Es liegt auf festem Boden und richtet sich nach seinen Nachbarn: gerade, im Bogen oder als Steigung zu einem Gleis eine Stufe höher. Mit Gleisen in der Hand auf ein liegendes geklickt, geht die Strecke weiter.",
        Rails.Switch => "Hier teilt sich die Strecke. Rechtsklick auf den Hebel stellt die Weiche um.",
        Rails.Halt => "Gleis mit Haltetafel: Hier halten Züge zum Laden und Entladen.",
        Rails.Buffer => "Fester Balken am Ende einer Strecke.",
        _ => WagonItems.Help(id),
    };
}
