using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die Zahlen der Ofenfenster (Temperatur, Feuerzustand, was am Bauwerk fehlt, Schmelze) kommen als Felder der Nachricht und stehen
/// nicht mehr im Text der Zustandszeile.
/// </summary>
public static class GaugesTests
{
    [Test]
    public static void GaugesTravelWithTheContainerMessage()
    {
        var gauges = new ContainerGauges(HeatState.Burning, 1186.5f, 800, true, 0.25f, 3, 2, 1, 24, 6);
        var msg = new ContainerMsg(ContainerKind.Smelter, new BlockPos(1, 2, 3), new ItemStack[2], true, 0.5f, 0.25f, "", "text", 1, 2, gauges);
        var back = (ContainerMsg)Protocol.Decode(Protocol.Encode(msg).AsSpan(4));
        Assert.Equal(gauges, back.Gauges, "alle Zahlen kommen an");
        Assert.True(back.Equals(msg), "die Nachricht ist gleich");
        Assert.True(!msg.Equals(msg with { Gauges = default }), "andere Zahlen sind eine andere Nachricht");
        Assert.Equal(6, back.Gauges.MeltUnits, "Einheiten im Schmelzofen");
        Assert.Equal(HeatState.None, default(ContainerGauges).Heat, "ohne Angabe gibt es nichts zu zeigen");
    }

    [Test]
    public static void FurnaceWindowsGetNumbersNotText()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Koksofen mit einer fehlenden Mauer: unvollständig, keine Hitze, und im Text steht keine Temperatur
            var center = feet.Offset(3, 1, 0);
            var door = center.Offset(-1, 0, 0);
            var cells = new List<BlockPos>();
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0 || dz != 0) cells.Add(center.Offset(dx, dy, dz));
            var walls = cells.Where(p => p != door).ToList();
            server.SetBlocks([(center, BlockIds.Air), (door, BlockIds.CokeOvenDoor), .. walls.Skip(1).Select(p => (p, BlockIds.FireBrickWall))]);
            Assert.Eventually(() => server.FurnaceGaugesForTest(door) is { Incomplete: true, Heat: HeatState.None }, Pump, "fehlende Mauer: unvollständig");
            a.UseBlock(door);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.CokeOven } c && c.Gauges.Incomplete, Pump, "das Fenster bekommt es als Feld");
            a.CloseInventory();

            // geschlossen: vollständig, aus, Raumtemperatur; der Text sagt nichts über Grad
            server.SetBlocks((walls[0], BlockIds.FireBrickWall));
            Assert.Eventually(() => server.FurnaceGaugesForTest(door) is { Incomplete: false, Heat: HeatState.Out }, Pump, "geschlossen und aus");
            var cold = server.FurnaceGaugesForTest(door)!.Value;
            Assert.True(cold.Temperature >= (float)Heat.Ambient - 0.5f && cold.Temperature < 100, $"kalt: {cold.Temperature} °C");
            string info = server.FurnaceInfoForTest(door) ?? "";
            Assert.True(!info.Contains("Glut:") && !info.Contains("Aus:") && !info.Contains("Feuer:"), $"im Text steht keine Temperatur mehr: {info}");

            // heiß und brennend: die Zahl kommt an, auch beim Fenster
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 64));
            a.SendChat("/gib fire_drill 1");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "Feuerbohrer bekommen");
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FireDrill));
            Pump();
            a.Ignite(door, false);
            a.Ignite(door, true);
            Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, Pump, "Koksofen brennt");
            server.SetCokeOvenForTest(door, 1150, 0.5);
            Assert.Eventually(() => server.FurnaceGaugesForTest(door) is { Heat: HeatState.Burning } g && System.Math.Abs(g.Temperature - 1150) < 30,
                Pump, "brennt mit etwa 1150 °C");
            a.UseBlock(door);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.CokeOven } c && c.Gauges.Heat == HeatState.Burning
                                    && System.Math.Abs(c.Gauges.Temperature - 1150) < 60, Pump, "das Fenster sieht die Temperatur");
            a.CloseInventory();

            // Rennofen und Lehmbackofen haben kein Fenster und damit keine solchen Zahlen: Was fehlt, steht im Infofeld (HandFedTests)
            var bloomery = feet.Offset(-4, 1, 0);
            var oven = feet.Offset(0, 1, 4);
            server.SetBlocks((bloomery, BlockIds.Bloomery), (oven, BlockIds.ClayOven));
            string Line() => BlockInfo.StateText(a.World, bloomery, a.World.GetBlock(bloomery));
            Assert.Eventually(() => a.World.GetBlock(oven) == BlockIds.ClayOven && Line() == "Kein Kamin auf dem Ofen.", Pump, "ohne Kamin unvollständig");
            server.SetBlockForTest(bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney);
            Assert.Eventually(() => Line() == "", Pump, "mit Kamin vollständig");
            a.SelectSlot(9);
            a.UseBlock(bloomery);
            a.UseBlock(oven);
            for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(20); }
            Assert.True(a.Container is null, "kein Fenster an beiden Öfen");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
