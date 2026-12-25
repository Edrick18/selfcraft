using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Nichts darf verloren gehen: beim Beenden, beim Umschalt+Klick am Feuer und in nicht geladenen Chunks.</summary>
public static class QuitLossTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static GameClient Connect(GameServer server) => GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));

    /// <summary>Von zehn Stöcken liegt einer im Raster, neun hängen am Mauszeiger.</summary>
    private static void HoldSticks(GameServer server, GameClient a, Action pump)
    {
        server.ClearInventoryForTest("Anna");
        server.SetSlotForTest("Anna", 0, S(ItemIds.Stick, 10));
        Assert.Eventually(() => a.Inventory[0] is { Id: ItemIds.Stick, Count: 10 }, pump, "zehn Stöcke");
        a.ClickSlot(SlotArea.Inventory, 0, 0);
        a.ClickSlot(SlotArea.Grid, 0, 1);
        Assert.Eventually(() => a.Cursor is { Id: ItemIds.Stick, Count: 9 } && a.Grid[0] is { Id: ItemIds.Stick, Count: 1 }, pump,
            "Raster und Mauszeiger belegt");
    }

    /// <summary>Noch eine Weile laufen lassen: Etwas Doppeltes läge beim Spieler und würde auch noch aufgesammelt.</summary>
    private static void Settle(Action pump)
    {
        for (int i = 0; i < 50; i++)
        {
            pump();
            Thread.Sleep(20);
        }
    }

    [Test]
    public static void GridAndCursorSurviveQuitting()
    {
        // false: Der Server hält an, während der Spieler noch da ist. true: wie das Spiel (erst trennen, gleich danach anhalten).
        foreach (bool disconnectFirst in new[] { false, true })
        {
            string dir = MechanicsTests.TempDir();
            try
            {
                using (var server = new GameServer(MechanicsTests.Options(dir)))
                {
                    server.Start();
                    using var a = Connect(server);
                    void Pump() => a.Poll(_ => { });
                    HoldSticks(server, a, Pump);
                    if (disconnectFirst) a.Dispose();
                    server.Stop();
                }

                using (var server = new GameServer(MechanicsTests.Options(dir)))
                {
                    server.Start();
                    using var a = Connect(server);
                    void Pump() => a.Poll(_ => { });
                    Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Stick) >= 10, Pump, "zehn Stöcke nach dem Neustart");
                    Settle(Pump);
                    Assert.Equal(10, a.Inventory.CountOf(ItemIds.Stick), "genau zehn, keiner doppelt");
                    Assert.True(a.Cursor.IsEmpty && a.Grid.All(x => x.IsEmpty), "Raster und Mauszeiger leer");
                }
            }
            finally { Directory.Delete(dir, true); }
        }
    }

    [Test]
    public static void LeftoversOfAFullInventorySurviveTheRestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            ushort filler = ItemIds.Charcoal;
            int full = (Luggage.Size - Inventory.BagSlots) * ItemRegistry.MaxStack(filler);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = Connect(server);
                void Pump() => a.Poll(_ => { });
                HoldSticks(server, a, Pump);
                Luggage.Wear(server, a, Pump);
                foreach (int i in Luggage.Slots(a.Inventory)) server.SetSlotForTest("Anna", i, S(filler, ItemRegistry.MaxStack(filler)));
                Assert.Eventually(() => a.Inventory.CountOf(filler) == full, Pump, "Inventar voll");
                server.Stop();
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = Connect(server);
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.Inventory.CountOf(filler) == full, Pump, "Inventar noch voll");
                Assert.Equal(0, a.Inventory.CountOf(ItemIds.Stick), "die Stöcke passen nicht hinein");

                // Ein Feld frei: Die Reste aus Raster und Mauszeiger liegen noch da und werden aufgesammelt
                server.SetSlotForTest("Anna", Luggage.Size - 1, ItemStack.Empty);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Stick) >= 10, Pump, "beide Reste aufgesammelt");
                Settle(Pump);
                Assert.Equal(10, a.Inventory.CountOf(ItemIds.Stick), "genau zehn, keiner doppelt");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void OnlyAFilledVesselIsLocked()
    {
        var forge = new BlockContainer(default, ContainerKind.Forge);
        forge.Slots[Casting.CrucibleSlot] = S(ItemIds.Crucible);
        Assert.True(!forge.VesselLocked(Casting.CrucibleSlot), "der leere Tiegel ist frei");
        forge.Slots[Casting.ContentFirst] = S(ItemIds.CopperNugget, 4);
        Assert.True(forge.VesselLocked(Casting.CrucibleSlot), "mit Inhalt bleibt er stehen");
        Assert.True(!forge.VesselLocked(Casting.ContentFirst), "der Inhalt geht heraus");
    }

    [Test]
    public static void ShiftClickLeavesTheFilledPotInTheFire()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = Connect(server);
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var fire = feet.Offset(2, 0, 0);
            server.ClearInventoryForTest("Anna");
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire));
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle");
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
            server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Wheat, 2));
            a.UseBlock(fire);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire, Pump, "Fenster offen");

            a.ClickSlot(SlotArea.Container, ContainerRules.InputSlot, 2);
            a.ClickSlot(SlotArea.Container, Casting.ContentFirst, 2); // kommt nach dem Topf an: dann ist auch der erste Klick verarbeitet
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Wheat) == 2, Pump, "Zutaten herausgenommen");
            Assert.Equal(0, a.Inventory.CountOf(ItemIds.CookingPot), "der volle Topf bleibt im Feuer");
            Assert.True(server.ContainerSlotsForTest(fire)[ContainerRules.InputSlot].Id == ItemIds.CookingPot, "Topf noch da");

            a.ClickSlot(SlotArea.Container, ContainerRules.InputSlot, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CookingPot) == 1, Pump, "der leere Topf geht heraus");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void MeltingLeavesWhatDoesNotMelt()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = Connect(server);
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var fire = feet.Offset(2, 0, 0);
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.CampfireLit));
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer");
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
            // Zutaten unter einem Tiegel, wie sie ein Spielstand noch enthalten kann
            server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.Crucible));
            server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Wheat, 2));
            server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.CopperNugget, 4));
            server.LightForTest(fire);
            server.SetFireTemperatureForTest(fire, 1200);
            Assert.Eventually(() => server.ContainerSlotsForTest(fire) is { Length: > 0 } s && s[ContainerRules.InputSlot].Id == ItemIds.CrucibleMolten,
                Pump, "Kupfer geschmolzen", 30000);
            var slots = server.ContainerSlotsForTest(fire);
            Assert.True(slots[Casting.ContentFirst] is { Id: ItemIds.Wheat, Count: 2 }, "der Dinkel bleibt");
            Assert.True(slots[Casting.ContentFirst + 1].IsEmpty, "das Kupfer ist im Tiegel");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AnUnloadedNestKeepsItsEggs()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            // Ohne Spieler entlädt der Server nach ein paar Sekunden alle Chunks
            var nest = new BlockPos(server.Info.SpawnX + 3, server.Info.SpawnY, server.Info.SpawnZ);
            bool HasEgg() => server.ContainerSlotsForTest(nest) is { Length: > 0 } s && s[0].Id == ItemIds.Egg;
            Assert.Eventually(HasEgg, () =>
            {
                server.SetBlocks((nest.Offset(0, -1, 0), BlockIds.Stone), (nest, BlockIds.Henbox));
                server.PutInContainerForTest(nest, 0, S(ItemIds.Egg));
            }, "Ei im Nest");

            // Wie eine Henne, die sich ihr Nest gemerkt hat: im entladenen Chunk nachsehen
            Assert.Eventually(() => server.ContainerSlotsForTest(nest).Length == 0, () => Thread.Sleep(100), "Chunk entladen", 30000);
            Assert.Equal(1, server.ContainerCount, "das Nest bleibt gemerkt");
            Assert.Eventually(HasEgg, () => server.SetBlocks((nest, BlockIds.Henbox)), "das Ei liegt noch darin");
        }
        finally { Directory.Delete(dir, true); }
    }
}
