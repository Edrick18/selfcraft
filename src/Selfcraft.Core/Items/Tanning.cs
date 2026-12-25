using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rüstungs-Baukasten, Schritt 3: Leder. Rohfell allein ist noch kein Leder; es wird im Fass gegerbt, und zwar in zwei Schritten:
/// Aus Wasser und Eichensamen (den Eicheln) setzt man Gerbbrühe an, und Rohfell in der Gerbbrühe wird zu Leder. Beides geht mit dem
/// Holzeimer und dem Fass wie Löschkalk und Mörtel (<see cref="Barrels.All"/>) und geschieht sofort. Aus dem Leder werden die acht
/// Lederteile der Rüstung (<see cref="ArmorForm.Leather"/>). Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class Tanning
{
    /// <summary>So viele Eicheln braucht ein Liter Gerbbrühe (vorläufig, von Claude gesetzt; Eicheln fallen selten aus dem Laub).</summary>
    public const int AcornsPerLiter = 1;

    /// <summary>
    /// So viele Rohfelle gerbt ein Liter Gerbbrühe, und so viel Leder kommt dabei heraus (vorläufig, von Claude gesetzt). Ein Leder kostet
    /// so ein halbes Eichensamen: Eicheln fallen nur zu 2 % aus Laub, ein voller Satz (16 Leder) braucht 8.
    /// </summary>
    public const int HidesPerLiter = 2;

    /// <summary>Wie viel Leder das Lederteil an dieser Stelle braucht (vorläufig, von Claude gesetzt; ein voller Satz sind 16).</summary>
    public static int LeatherFor(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm => 2,
        ArmorSpot.Chest => 4,
        ArmorSpot.Shoulders => 2,
        ArmorSpot.UpperArms => 1,
        ArmorSpot.Forearms => 1,
        ArmorSpot.Thighs => 3,
        ArmorSpot.Knees => 1,
        ArmorSpot.Shins => 2,
        _ => 0, // Visier und Zier gibt es nicht aus Leder
    };

    /// <summary>Leder, Gerbbrühe und der Eimer damit.</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        yield return new ItemDef(ItemIds.Leather, "leather", "Leder", BlockRegistry.TileLeather);
        yield return new ItemDef(ItemIds.TanLiquid, "tan_liquid", "Gerbbrühe (Liter)", BlockRegistry.TileTanLiquid);
        yield return new ItemDef(ItemIds.BucketTan, "bucket_tan", "Eimer mit Gerbbrühe", BlockRegistry.TileBucketTan, Stack: 1);
    }
}