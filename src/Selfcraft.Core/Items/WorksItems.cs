using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Fabrikbau: 2720–2759
    public const ushort ThomasMeal = WorksItemsFrom; // Thomasmehl: gemahlene Schlacke, düngt mit Phosphor
}

/// <summary>Gegenstände, Rezepte (1700–1739) und Kurztexte der Gruppe Fabrikbau (<see cref="Works"/>). Mengen vorläufig.</summary>
public static class WorksItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.ThomasMeal];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.ThomasMeal, "thomas_meal", "Thomasmehl", Modern.IconTile(ItemIds.ThomasMeal)),
    ];

    /// <summary>
    /// Schlacke je Guss und Schlackensteine daraus: eine Schlacke je Stein. Mit dem, was der Hochofen nebenher abwirft
    /// (eine Schlacke je Roheisen), soll man viel bauen können.
    /// </summary>
    public const int SlagPerCast = 4, BricksPerCast = 4;

    public static IEnumerable<Recipe> Recipes() =>
    [
        // ein Kreuz: der Mörtel in der Mitte, die Schlacke an seinen vier Seiten
        new(1700, new ItemStack(BlockIds.SlagBrick, BricksPerCast),
            [.. Enumerable.Repeat(ItemIds.Slag, SlagPerCast / 2), ItemIds.Mortar, .. Enumerable.Repeat(ItemIds.Slag, SlagPerCast / 2)]) { Shape = "_#_/###/_#_" },
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.SlagBrick => $"{SlagPerCast} Schlacke und ein Mörtel geben {BricksPerCast} Stück: dunkle, leicht glasige Mauersteine für Hallen und Schornsteine. Lässt sich meißeln",
        ItemIds.ThomasMeal => "Schlacke aus dem Hochofen, in der Mühle gemahlen; auf den Acker gestreut füllt es Phosphor auf",
        _ => "",
    };
}
