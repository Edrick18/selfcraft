using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Strom, zweiter Teil: Türantrieb, Funkbrett, Geräte aus der Nähe, ihre Fenster und die Elektrowerkzeuge (Hof aus
/// <see cref="Electricity"/>).
/// </summary>
public partial class Probe
{
    private delegate Task PictureTask(string name, Vec3d from, Vec3d to, double wait = 0.8);

    private async Task ElectricDevices(GameSession s, Func<int, int, int, BlockPos> P, Action<Vec3d, Vec3d> look, Func<double, double, double, Vec3d> V,
        PictureTask picture, Func<Func<bool>, double, string, Task> expect)
    {
        var server = s.Server!;
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        BlockPos battery = P(-4, 0, -4), furnace = P(-1, 0, -4), fridge = P(0, 0, -4), stove = P(1, 0, -4), charger = P(3, 0, -4), radio = P(4, 0, -4),
            chest = P(-4, 0, 0), door = P(5, 0, -1), motor = P(8, 0, -2), dynamo = P(-10, 0, -5), steam = P(11, 0, -7);

        // ---------------- Arbeit für die Geräte ----------------
        server.PutInContainerForTest(furnace, ContainerRules.MachineInSlot, new ItemStack(ItemIds.CopperNugget, 60));
        ushort[] food = [ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.Carrot, ItemIds.Onion, ItemIds.Bread];
        for (int i = 0; i < food.Length; i++) server.PutInContainerForTest(fridge, i, new ItemStack(food[i], 6));
        server.PutInContainerForTest(charger, 0, new ItemStack(ItemIds.PowerDrill, 1, 400));
        server.PutInContainerForTest(charger, 1, new ItemStack(ItemIds.Chainsaw, 1, 250));
        server.PutInContainerForTest(stove, Stoves.PotInput(0), new ItemStack(ItemIds.CookingPot, 1));
        server.PutInContainerForTest(stove, Stoves.ContentFirst(0), new ItemStack(ItemIds.RawMeat, 2));
        server.PutInContainerForTest(stove, Stoves.ContentFirst(0) + 1, new ItemStack(ItemIds.RawPoultry, 2));
        await expect(() => Electrics.IsOn(At(furnace)) && Electrics.IsOn(At(fridge)) && Electrics.IsOn(At(charger)) && Electrics.IsOn(At(stove)) && Electrics.IsOn(At(radio)), 8,
            "Elektroofen, Kühlschrank, Ladestation, Elektroherd oder Funkbrett laufen nicht");
        await picture("strom_10_geraete_links", V(-1.6, 0, -1.6), V(-2.2, 0.8, -4));
        await picture("strom_11_geraete_rechts", V(1.6, 0, -1.6), V(2.2, 0.8, -4));

        // ---------------- Fenster ----------------
        async Task Window(BlockPos p, ContainerKind kind, Vec3d from, string name)
        {
            look(from, new Vec3d(p.X + 0.5, p.Y + 0.6, p.Z + 0.5));
            await Seconds(0.4);
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind && c.Pos == p, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"strom_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        await Window(furnace, ContainerKind.ElectricFurnace, V(-1, 0, -2), "elektroofen");
        await Window(fridge, ContainerKind.Fridge, V(0, 0, -2), "kuehlschrank");
        await Window(stove, ContainerKind.Stove, V(1, 0, -2), "elektroherd");
        await Window(charger, ContainerKind.Charger, V(3, 0, -2), "ladestation");
        await Window(battery, ContainerKind.Battery, V(-3, 0, -2), "akku");
        await Window(dynamo, ContainerKind.Generator, V(-8.4, 0, -6.4), "dynamo");
        await Window(steam, ContainerKind.Generator, V(12.6, 0, -5), "dampfgenerator");
        await Window(motor, ContainerKind.Motor, V(7, 0, -0.4), "motor");

        await expect(() => server.ContainerSlotsForTest(furnace)[ContainerRules.MachineOutSlot] is { IsEmpty: false }, 20, "Elektroofen macht keinen Barren");

        // ---------------- in der Hand ----------------
        (ushort Id, string Name)[] hand =
        [
            (ItemIds.PowerDrill, "bohrhammer"), (ItemIds.Chainsaw, "kettensaege"), (ItemIds.Coil, "spule"), (Cables.Kinds[0].First, "kupferkabel"),
            (Cables.Kinds[2].First, "starkstromkabel"), (ElectricLamps.Kinds[0].First, "gluehlampe"),
        ];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hand.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(hand[i].Id, 1));
        await Until(() => Enumerable.Range(0, hand.Length).All(i => s.Client.Inventory[i].Id == hand[i].Id), 4, "Werkzeuge im Gepäck");
        look(V(0, 0, 8), V(0, 0.8, -4));
        for (int i = 0; i < hand.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.9);
            Shot($"strom_hand_{i + 1}_{hand[i].Name}");
            if (!ElectricItems.IsPowered(hand[i].Id)) continue;
            // Bei der Arbeit: die Spitze sitzt am Fadenkreuz
            s.Player.SwingAtForTest = 0.45f;
            await Seconds(0.5);
            Shot($"strom_hand_{i + 1}_{hand[i].Name}_arbeit");
            s.Player.SwingAtForTest = null;
        }

        // Bohrhammer: drei Blöcke tief in gewachsenen Fels wäre Zufall des Geländes; hier nur, dass er arbeitet und Ladung kostet
        s.Client.SelectSlot(0);
        look(V(3.2, 0, 5), V(6, 0.6, 5));
        await Seconds(0.5);
        s.Client.RequestBreak(P(6, 1, 6));
        await expect(() => At(P(6, 1, 6)) == BlockIds.Air, 3, "Bohrhammer baut nicht ab");
        await expect(() => s.Client.Inventory[0] is { Id: ItemIds.PowerDrill, Data: > 0 }, 3, "Bohrhammer verbraucht keine Ladung");
        server.ClearInventoryForTest("Probe");

        // Funkbrett: sieht die Truhe am anderen Ende des Hauses ohne Leitung
        look(V(3.4, 0, -2), new Vec3d(radio.X + 0.5, radio.Y + 0.5, radio.Z + 0.5));
        await Seconds(0.4);
        s.Client.UseBlock(radio);
        await Until(() => s.Client.Terminal is { } t && t.Entries.Any(e => e.ItemId == ItemIds.Leather) && s.InventoryScreen.IsOpen, 5, "Funkbrett sieht die Truhe ohne Leitung");
        await Seconds(0.8);
        Note($"Funkbrett: {s.Client.Terminal!.Entries.Length} Sorten aus {s.Client.Terminal.Chests} Behältern");
        Shot("strom_fenster_funkbrett");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---------------- Türantrieb: auf, wenn der Spieler kommt, zu, wenn er geht ----------------
        look(V(-3, 0, -1), V(5, 1, -1));
        await expect(() => !Doors.IsOpen(At(door)), 5, "Tür geht nicht zu, wenn keiner da ist");
        Shot("strom_12_tuer_zu");
        look(V(3, 0, -1), V(5, 1, -1));
        await expect(() => Doors.IsOpen(At(door)), 4, "Tür geht nicht auf, wenn der Spieler kommt");
        await Seconds(0.4);
        Shot("strom_13_tuer_auf");
        look(V(-3, 0, -1), V(5, 1, -1));
        await expect(() => !Doors.IsOpen(At(door)), 6, "Tür bleibt offen, wenn der Spieler geht");
    }
}
