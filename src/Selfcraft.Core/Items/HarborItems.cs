using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Hafen: 2680–2719. Bis 2689 Antrieb und Landstrom, bis 2699 Netz, danach Eis und Echolot
}

/// <summary>Gegenstände, Rezepte (1660–1699) und Kurztexte rund um Hafen und Bootsgeräte (<see cref="Harbor"/>). Mengen und Werte vorläufig.</summary>
public static class HarborItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Sounder];

    private static int Icon(ushort id) => Modern.IconTile(id);

    public static IEnumerable<ItemDef> Defs() => [SounderItems.Def()];

    // Rezepte: 1660–1669 Antrieb und Landstrom, 1670–1679 Netz, ab 1680 Eis und Echolot
    public static IEnumerable<Recipe> Recipes() =>
    [
        // Ladesäule, wie sie dasteht: oben die Leuchte, in der Mitte die Spulen zwischen Stahl und dem langen Kabel, unten der Fuß
        new(1660, new ItemStack(BlockIds.ShorePost, 1), [ElectricLamps.Kinds[0].First, ItemIds.SteelPlate, ItemIds.Coil, ItemIds.CopperWire, ItemIds.SteelPlate])
            { Shape = "_#_/###/_#_", Amounts = [1, 1, 2, 8, 2] },
        SounderItems.Recipe(),
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.ShorePost => $"Steht am Steg und hängt am Stromnetz; lädt mit bis zu {ShorePower.Watts:0} W ein Boot mit Akku, das höchstens {ShorePower.Reach:0} Blöcke daneben liegt",
        ItemIds.Sounder => SounderItems.Help,
        _ => "",
    };
}
