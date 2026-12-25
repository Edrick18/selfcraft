namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände (2840–2879), Rezepte (1820–1859) und Kurztexte des Vorrats (<see cref="World.Larder"/>). Jeder Teil hat seine eigene Datei und seine
/// eigenen Nummern: Salz und Gepökeltes 2840–2859 und 1820–1839, Geräuchertes 2860–2869 und 1840–1849, Getrocknetes 2870–2879 und 1850–1859.
/// </summary>
public static partial class LarderItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole (mit den Blöcken höchstens 24, je Teil 12).</summary>
    public static readonly ushort[] Ids = [.. SaltIds, .. SmokeIds, .. DryIds];

    public static IEnumerable<ItemDef> Defs() => [.. SaltDefs(), .. SmokeDefs(), .. DryDefs()];

    public static IEnumerable<Recipe> Recipes() => [.. SaltRecipes(), .. SmokeRecipes(), .. DryRecipes()];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => SaltHelp(id) ?? SmokeHelp(id) ?? DryHelp(id) ?? "";
}
