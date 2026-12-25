namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände (2760–2799), Rezepte (1740–1779) und Kurztexte der Erzsuche (<see cref="World.Prospecting"/>). Jedes Mittel hat seine eigene
/// Datei und seine eigenen Nummern: Geologenhammer 2760–2769 und 1740–1749, Handbohrer 2780–2789 und 1760–1769, Waschpfanne 2790–2799 und
/// 1770–1779. Frei sind 2770–2779 und 1750–1759.
/// </summary>
public static partial class ProspectItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole.</summary>
    public static readonly ushort[] Ids = [.. HammerIds, .. DrillIds, .. PanIds];

    public static IEnumerable<ItemDef> Defs() => [.. HammerDefs(), .. DrillDefs(), .. PanDefs()];

    public static IEnumerable<Recipe> Recipes() => [.. HammerRecipes(), .. DrillRecipes(), .. PanRecipes()];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => HammerHelp(id) ?? DrillHelp(id) ?? PanHelp(id) ?? "";
}
