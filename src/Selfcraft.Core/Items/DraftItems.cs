namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände (2800–2839), Rezepte (1780–1819) und Kurztexte der Zugtiere (<see cref="World.Draft"/>). Jeder Teil hat seine eigene Datei und seine
/// eigenen Nummern: Göpel 2800–2809 und 1780–1789, Pflug 2810–2819 und 1790–1799, Schöpfrad und Pochwerk 2820–2829 und 1800–1809, Halfter
/// 2830–2839 und 1810–1819.
/// </summary>
public static partial class DraftItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole (mit den Blöcken höchstens 24).</summary>
    public static readonly ushort[] Ids = [.. HalterIds, .. GinIds, .. PlowIds, .. WorksIds];

    public static IEnumerable<ItemDef> Defs() => [.. GinDefs(), .. PlowDefs(), .. WorksDefs(), .. HalterDefs()];

    public static IEnumerable<Recipe> Recipes() => [.. GinRecipes(), .. PlowRecipes(), .. WorksRecipes(), .. HalterRecipes()];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => GinHelp(id) ?? PlowHelp(id) ?? WorksHelp(id) ?? HalterHelp(id) ?? "";
}
