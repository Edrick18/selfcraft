using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Fahrzeuge der Lorenbahn, die ersten beiden in der Reihenfolge von WagonKind
    public const ushort MineCart = RailItemsFrom, MineLoco = RailItemsFrom + 1;
}

/// <summary>Lore und Grubenlok (<see cref="Wagons"/>): Gegenstände, Rezepte (2625–2649) und Kurztexte; eingebunden über <see cref="RailItems"/>. Mengen vorläufig (Claude).</summary>
public static class WagonItems
{
    /// <summary>Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.MineCart, ItemIds.MineLoco];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.MineCart, "mine_cart", "Lore", Modern.IconTile(ItemIds.MineCart), Stack: 1),
        new(ItemIds.MineLoco, "mine_loco", "Grubenlok", Modern.IconTile(ItemIds.MineLoco), Stack: 1),
    ];

    public static IEnumerable<Recipe> WagonRecipes()
    {
        static Recipe R(int id, ushort output, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort fe = ItemIds.IronPlate, boiler = ItemIds.BoilerPlate, tube = ItemIds.SteelTube, gear = Items.Recipes.AnyGear;
        // Eine Wanne aus Blech, darunter die beiden Achsen mit dem Rahmen dazwischen
        yield return R(2625, ItemIds.MineCart, "#_#/###/#_#", (fe, 2), (fe, 2), (fe, 2), (fe, 2), (fe, 2), (BlockIds.Axle, 1), (BlockIds.Axle, 1));
        yield return R(2626, ItemIds.MineCart, "#_#/#_#", (boiler, 2), (boiler, 2), (BlockIds.Axle, 1), (BlockIds.Axle, 1));
        // Der Schornstein über dem Kessel, die Rohre darin, unten Achse, Räder, Achse
        yield return R(2627, ItemIds.MineLoco, "#__/###/###", (tube, 1), (boiler, 4), (tube, 4), (boiler, 4), (BlockIds.Axle, 1), (gear, 2), (BlockIds.Axle, 1));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt; leer für alles andere.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.MineCart => $"Kippkasten auf Schienen mit {ContainerRules.CartSlots} Fächern. Rechtsklick auf ein Gleis setzt sie darauf. Sie rollt bergab, lässt sich schieben und trägt auch dich",
        ItemIds.MineLoco => $"Kleine Dampflok für {Wagons.MaxCarts} Loren. Sie braucht Brennstoff, Wasser und Feuer. Mit umgelegtem Fahrhebel pendelt sie allein zwischen den Haltegleisen",
        _ => "",
    };
}
