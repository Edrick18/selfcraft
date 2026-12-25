using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Beim Umladen aus dem Lager darf nichts verschwinden, auch wenn das Ziel nicht alles nimmt und die Truhe, aus der es kam,
/// nach ihrer Regel nichts davon (mehr) annähme.
/// </summary>
public static class StorageLossTests
{
    private static int Count(GameServer server, BlockPos pos, ushort id) =>
        server.ContainerSlotsForTest(pos).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    /// <summary>Feuerstein in einer Truhe, deren Regel ihn nicht annimmt (von Hand hineingelegt).</summary>
    private static void FlintInFoodChest(GameServer server, BlockPos chest, int count)
    {
        server.SetContainerSettingForTest(chest, (int)ItemCategory.Food, 0);
        server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, count));
    }

    [Test]
    public static void GrabberAtStoragePortWithBlockedTargetLosesNothing()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = MechanicsTests.Area(a, Pump);
            var chest = o.Offset(1, 0, 0);
            var terminal = o.Offset(2, 0, 0);
            var port = o.Offset(3, 0, 0);
            var grabber = o.Offset(4, 0, 0);
            var target = o.Offset(5, 0, 0);
            server.SetBlocks((chest, BlockIds.Chest), (terminal, BlockIds.Terminal4), (port, BlockIds.StoragePort),
                (grabber, (ushort)(BlockIds.Grabber + 1)), (target, BlockIds.Stone),
                (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
            Assert.Eventually(() => a.World.GetBlock(target) == BlockIds.Stone && a.World.GetBlock(grabber) == (ushort)(BlockIds.Grabber + 1), Pump,
                "aufgebaut");
            FlintInFoodChest(server, chest, 5);
            server.SetContainerSettingForTest(grabber, ItemIds.Flint, 0);
            Assert.Eventually(() => server.PowerAt(grabber) is { Supply: > 0 }, Pump, "Greifer hat Kraft");
            Thread.Sleep(2000); // mehrere Griffe gegen die Wand
            Assert.Equal(5, Count(server, chest, ItemIds.Flint), "alles noch in der Truhe");

            // frei: jetzt kommt alles an, nichts doppelt
            server.SetBlocks((target, BlockIds.Chest));
            Assert.Eventually(() => Count(server, target, ItemIds.Flint) == 5, Pump, "alle fünf kommen an", 30000);
            Assert.Equal(0, Count(server, chest, ItemIds.Flint), "nichts bleibt zurück");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void GrabberFromChestIntoItsOwnStorageLosesNothing()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = MechanicsTests.Area(a, Pump);
            var chest = o.Offset(3, 0, 0);
            var grabber = o.Offset(4, 0, 0);
            var port = o.Offset(5, 0, 0);
            var terminal = o.Offset(6, 0, 0);
            var sorted = port.Offset(0, -1, 0);
            server.SetBlocks((chest, BlockIds.Chest), (grabber, (ushort)(BlockIds.Grabber + 1)), (port, BlockIds.StoragePort),
                (terminal, BlockIds.Terminal4), (chest.Offset(0, 0, -1), BlockIds.StoragePipe), (grabber.Offset(0, 0, -1), BlockIds.StoragePipe),
                (port.Offset(0, 0, -1), BlockIds.StoragePipe),
                (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest && a.World.GetBlock(grabber) == (ushort)(BlockIds.Grabber + 1), Pump,
                "aufgebaut");
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 5));
            Assert.Eventually(() => server.PowerAt(grabber) is { Supply: > 0 }, Pump, "Greifer hat Kraft");
            Thread.Sleep(2000); // aus der Truhe über den Zugang zurück in dieselbe Truhe
            Assert.Equal(5, Count(server, chest, ItemIds.Flint), "im Kreis gehoben, nichts verloren");

            // eine Truhe nur für Feuerstein dazu: dorthin wandern jetzt alle
            server.SetBlocks((sorted, BlockIds.Chest));
            server.SetContainerSettingForTest(sorted, (int)ItemCategory.Single, ItemIds.Flint);
            Assert.Eventually(() => Count(server, sorted, ItemIds.Flint) == 5 && Count(server, chest, ItemIds.Flint) == 0, Pump,
                "alle fünf in der Feuersteintruhe", 30000);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void FullOutputChestLosesNothing()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var terminal = MechanicsTests.Area(a, Pump);
            var chest = terminal.Offset(1, 0, 0);
            var output = terminal.Offset(-1, 0, 0);
            server.SetBlocks((terminal, BlockIds.Terminal3), (chest, BlockIds.Chest), (output, BlockIds.OutputChest));
            Assert.Eventually(() => a.World.GetBlock(output) == BlockIds.OutputChest, Pump, "Kontor steht");
            FlintInFoodChest(server, chest, 20);
            int max = ItemRegistry.MaxStack(ItemIds.Flint), sticks = ItemRegistry.MaxStack(ItemIds.Stick);
            for (int i = 0; i < ContainerRules.ChestSlots; i++)
                server.PutInContainerForTest(output, i, new ItemStack(ItemIds.Stick, sticks));

            // voll mit anderem: nichts verlässt das Lager
            server.SetContainerSettingForTest(output, ItemIds.Flint, 10);
            Thread.Sleep(2500);
            Assert.Equal(20, Count(server, chest, ItemIds.Flint), "volle Ausgabetruhe: alles bleibt im Lager");

            // Platz für drei: nur die drei gehen
            server.PutInContainerForTest(output, 0, new ItemStack(ItemIds.Flint, max - 3));
            server.SetContainerSettingForTest(output, ItemIds.Flint, max + 10);
            Assert.Eventually(() => Count(server, output, ItemIds.Flint) == max, Pump, "Feld aufgefüllt");
            Thread.Sleep(1500);
            Assert.Equal(17, Count(server, chest, ItemIds.Flint), "nur drei verlassen die Truhe");

            // ein Feld frei: der Vorrat wird voll
            server.PutInContainerForTest(output, 1, ItemStack.Empty);
            Assert.Eventually(() => Count(server, output, ItemIds.Flint) == max + 10, Pump, "Vorrat voll");
            Assert.Equal(7, Count(server, chest, ItemIds.Flint), "der Rest im Lager");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void StoragePortStockLosesNothing()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var terminal = MechanicsTests.Area(a, Pump);
            var chest = terminal.Offset(1, 0, 0);
            var port = terminal.Offset(-1, 0, 0);
            var buffer = port.Offset(0, -1, 0);
            server.SetBlocks((terminal, BlockIds.Terminal4), (chest, BlockIds.Chest), (port, BlockIds.StoragePort), (buffer, BlockIds.Hopper),
                (buffer.Offset(0, -1, 0), BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(buffer) == BlockIds.Hopper, Pump, "Lagerhaus steht");
            FlintInFoodChest(server, chest, 20);
            int max = ItemRegistry.MaxStack(ItemIds.Flint), sticks = ItemRegistry.MaxStack(ItemIds.Stick);
            server.PutInContainerForTest(buffer, 0, new ItemStack(ItemIds.Flint, max - 3));
            for (int i = 1; i < ContainerRules.HopperSlots; i++)
                server.PutInContainerForTest(buffer, i, new ItemStack(ItemIds.Stick, sticks));

            // Vorrat größer als der Platz im Trichter: nur drei passen noch hinein
            server.SetContainerSettingForTest(port, ItemIds.Flint, max + 10);
            Assert.Eventually(() => Count(server, buffer, ItemIds.Flint) == max, Pump, "Trichter aufgefüllt");
            Thread.Sleep(1500);
            Assert.Equal(17, Count(server, chest, ItemIds.Flint), "nur drei verlassen die Truhe");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ShiftClickAtTerminalTakesOnlyWhatFits()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            long Stored() => a.Terminal?.Entries.Where(e => e.ItemId == ItemIds.Flint).Sum(e => e.Count) ?? -1;
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var terminal = feet.Offset(0, 1, 2);
            var chest = terminal.Offset(1, 0, 0);
            server.SetBlocks((terminal, BlockIds.Terminal1), (chest, BlockIds.Chest));
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest && a.World.GetBlock(terminal) == BlockIds.Terminal1, Pump, "Lager steht");
            FlintInFoodChest(server, chest, 20);

            // erst mit leerer Hand öffnen, dann das Inventar bis auf vier Feuersteine füllen
            server.ClearInventoryForTest("Anna");
            a.UseBlock(terminal);
            Assert.Eventually(() => Stored() == 20, Pump, "Lagerbrett offen");
            int max = ItemRegistry.MaxStack(ItemIds.Flint), sticks = ItemRegistry.MaxStack(ItemIds.Stick);
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Flint, max - 4));
            Luggage.Wear(server, a, Pump);
            foreach (int i in Luggage.Slots(a.Inventory).Skip(1))
                server.SetSlotForTest("Anna", i, new ItemStack(ItemIds.Stick, sticks));
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == max - 4
                && a.Inventory.CountOf(ItemIds.Stick) == (Luggage.Size - Inventory.BagSlots - 1) * sticks, Pump, "Inventar voll bis auf vier");

            a.TerminalClick(ItemIds.Flint, 0, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == max && Stored() == 16, Pump, "vier ins Inventar");
            Assert.Equal(16, Count(server, chest, ItemIds.Flint), "der Rest bleibt in der Truhe");

            // Inventar ganz voll: nichts rührt sich
            a.TerminalClick(ItemIds.Flint, 0, 2);
            a.TerminalClick(ItemIds.Flint, 0, 0);
            Assert.Eventually(() => a.Cursor is { Id: ItemIds.Flint, Count: 16 }, Pump, "alle sechzehn noch da");
        }
        finally { Directory.Delete(dir, true); }
    }
}
