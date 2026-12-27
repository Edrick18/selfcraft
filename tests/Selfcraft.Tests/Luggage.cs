using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>
/// Gibt einem Spieler im Test Platz: Ohne Taschen hat er nur die zehn Felder der Schnellleiste (<see cref="Inventory"/>). In allen vier Taschenplätzen
/// steckt danach der größte Rucksack (die feste Erztasche ist größer, nimmt aber nur Erz), die Felder beginnen bei <see cref="Inventory.FirstContent"/>.
/// </summary>
internal static class Luggage
{
    /// <summary>So viele Felder hat das Inventar danach.</summary>
    public static readonly int Size = Inventory.FirstContent + Inventory.BagSlots * Bags.Of(ItemIds.SyntheticPack)!.Slots;

    public static void Wear(GameServer server, GameClient who, Action pump, string name = "Anna")
    {
        for (int i = 0; i < Inventory.BagSlots; i++) server.WearBagForTest(name, i, ItemIds.SyntheticPack);
        Assert.Eventually(() => who.Inventory.Size == Size, pump, "vier Rucksäcke");
    }

    /// <summary>Ein Inventar mit vier leeren Rucksäcken.</summary>
    public static Inventory Pack()
    {
        var inv = new Inventory();
        for (int i = 0; i < Inventory.BagSlots; i++) inv.SwapBag(Inventory.FirstBag + i, new ItemStack(ItemIds.SyntheticPack, 1));
        return inv;
    }

    /// <summary>Alle Felder, in die von allein etwas kommt: ohne die Taschenplätze.</summary>
    public static IEnumerable<int> Slots(Inventory inv) => Enumerable.Range(0, inv.Size).Where(i => !inv.IsBagSlot(i));
}
