using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 5: Kraftweg mit gerichteten Achsen, Winkelgetriebe und Handmühle.</summary>
public static class PowerTrainTests
{
    [Test]
    public static void PortsModelsAndRecipes()
    {
        // Achse leitet nur an ihren Enden; nebeneinanderliegende Achsen sind nicht verbunden
        Assert.True(PowerNet.Links(BlockIds.Axle, 0, BlockIds.Axle) && PowerNet.Links(BlockIds.Axle, 1, BlockIds.Axle), "Achsen in einer Reihe verbunden");
        Assert.True(!PowerNet.Links(BlockIds.Axle, 4, BlockIds.Axle) && !PowerNet.Links(BlockIds.AxleZ, 0, BlockIds.AxleZ), "Achsen nebeneinander nicht verbunden");
        Assert.True(PowerNet.Links(BlockIds.AxleY, 2, BlockIds.AxleY) && !PowerNet.Links(BlockIds.Axle, 2, BlockIds.AxleY), "senkrechte Achse nur oben und unten");
        // Handmühle nur von oben oder unten (Vintage Story)
        Assert.True(PowerNet.Links(BlockIds.AxleY, 2, BlockIds.Millstone) && PowerNet.Links(BlockIds.AxleY, 3, BlockIds.Millstone), "Mühle über und unter der Achse");
        Assert.True(!PowerNet.Links(BlockIds.Axle, 0, BlockIds.Millstone) && !PowerNet.Links(BlockIds.TripHammer, 4, BlockIds.Millstone), "Mühle nicht von der Seite");
        // Rad und Rotor geben die Kraft nur entlang ihrer Achse ab
        Assert.True(PowerNet.Links(BlockIds.WaterWheel, 0, BlockIds.Axle) && !PowerNet.Links(BlockIds.WaterWheel, 4, BlockIds.AxleZ), "Wasserrad nur an der Achse");
        // Alles bewegt sich, Teil 3: das Sägewerk nur von hinten (nach Norden gesetzt: Rückseite im Norden)
        Assert.True(PowerNet.Links(BlockIds.AxleZ, 4, BlockIds.Sawmill) && !PowerNet.Links(BlockIds.AxleY, 3, BlockIds.Sawmill), "Sägewerk nur von hinten");

        // Winkelgetriebe: 12 Ausrichtungen, je zwei Seiten im rechten Winkel
        var pairs = new HashSet<(int, int)>();
        for (int i = 0; i < PowerNet.GearCount; i++)
        {
            var id = (ushort)(BlockIds.AngledGear + i);
            var (a, b) = PowerNet.GearDirs(id);
            Assert.True(PowerNet.AxisOf(a) != PowerNet.AxisOf(b), $"Getriebe {i}: rechter Winkel");
            Assert.Equal(id, PowerNet.Gear(b, a), $"Getriebe {i}: Kennung aus den Seiten");
            Assert.True(pairs.Add((a, b)), $"Getriebe {i}: jede Ausrichtung einmal");
            Assert.True(Mechanics.IsMechanical(id) && !Mechanics.IsTicked(id) && PowerNet.Spins(id), $"Getriebe {i}: gehört zum Kraftnetz, dreht");
            Assert.True(PowerNet.Links(id, a, BlockIds.LargeGear) && PowerNet.Links(id, b, BlockIds.LargeGear), $"Getriebe {i}: verbindet beide Seiten");
            int other = Enumerable.Range(0, 6).First(d => d != a && d != b);
            Assert.True(!PowerNet.Links(id, other, BlockIds.LargeGear), $"Getriebe {i}: sonst keine Seite");
        }
        foreach (var axle in new[] { BlockIds.Axle, BlockIds.AxleY, BlockIds.AxleZ })
            Assert.True(Mechanics.IsMechanical(axle) && !Mechanics.IsTicked(axle) && BlockRegistry.Get(axle).Drop == BlockIds.Axle, "Achse: Kraftnetz, gibt die Achse");

        // Blickrichtung beim Setzen
        float east = new[] { 0f, MathF.PI / 2, MathF.PI, -MathF.PI / 2 }.First(y => Doors.FacingFromYaw(y) == 1);
        Assert.Equal(BlockIds.Axle, PowerNet.AxleFor(east, 0), "nach Osten: Achse Ost–West");
        Assert.Equal(BlockIds.AxleY, PowerNet.AxleFor(east, -1.2), "steil nach unten: senkrecht");
        Assert.Equal(BlockIds.AxleZ, PowerNet.AxleFor(0, 0.3), "nach Norden: Achse Nord–Süd");

        // Modelle: Achse quer durch den Block, 4 Pixel dick; Getriebe-Räder zur Seite ihres Anschlusses; Läuferstein über dem Bodenstein
        Assert.Equal(1, Models.Spinning(BlockIds.Axle).Count, "Achse: ein drehender Teil");
        var rod = Models.Bounds(Models.Spinning(BlockIds.Axle)[0].Boxes, Models.Spinning(BlockIds.Axle)[0].Dir);
        Assert.True(Near(rod.X0, -0.5f) && Near(rod.X1, 0.5f) && Near(rod.Y1, 0.125f) && Near(rod.Z0, -0.125f), $"Achse X reicht von Rand zu Rand ({rod})");
        var rodY = Models.Bounds(Models.Spinning(BlockIds.AxleY)[0].Boxes, Models.Spinning(BlockIds.AxleY)[0].Dir);
        Assert.True(Near(rodY.Y0, -0.5f) && Near(rodY.Y1, 0.5f) && Near(rodY.X1, 0.125f), $"senkrechte Achse ({rodY})");
        var gearId = PowerNet.Gear(1, 2);
        var wheels = Models.Spinning(gearId);
        Assert.True(wheels.Count == 2 && PowerNet.PortSign(gearId, wheels[0].Dir) == -PowerNet.PortSign(gearId, wheels[1].Dir), "Getriebe: zwei gegenläufige Räder");
        var west = Models.Bounds(wheels[0].Boxes, wheels[0].Dir);
        var up = Models.Bounds(wheels[1].Boxes, wheels[1].Dir);
        Assert.True(Near(west.X0, -0.5f) && west.X1 < 0 && System.Math.Abs(west.Y1) <= 0.45f, $"Rad nach Westen ({west})");
        Assert.True(Near(up.Y1, 0.5f) && up.Y0 > 0 && System.Math.Abs(up.X0) <= 0.45f, $"Rad nach oben ({up})");
        var quern = Models.Bounds(Models.Block(BlockIds.Millstone)!);
        Assert.True(quern.X0 >= 0 && quern.Z0 >= 0 && quern.X1 <= 1 && quern.Z1 <= 1 && Near(quern.Y0, 0) && Near(quern.Y1, 12.9f / 16f), $"Brett, Bottich und Rumpf im Block ({quern})");
        var runner = Models.Spinning(BlockIds.Millstone);
        var rb = Models.Bounds(runner[0].Boxes, runner[0].Dir);
        Assert.True(runner.Count == 2 && runner[0].Dir == 2 && Near(rb.Y0, 4.15f / 16f - 0.5f) && rb.Y1 < 0.5f && rb.X1 <= 0.5f, $"Läuferstein dreht senkrecht ({rb})");
        var spindle = Models.Bounds(runner[1].Boxes, runner[1].Dir);
        Assert.True(Near(spindle.Y1, 0.5f), $"die Spindel reicht bis zur Achse darüber ({spindle})");

        // Rezepte wie in Vintage Story (ohne die Werkzeuge): Achse aus Stamm und Fett, Getriebe aus Stöcken, Harz, Stamm und Fett, Mühle aus Felsblöcken und Stöcken
        bool Made(ushort output, params ushort[] inputs) =>
            ItemCatalog.RecipesFor(output).Any(r => inputs.All(i => r.Inputs.Contains(i)) && r.Inputs.All(i => i == 0 || inputs.Contains(i)));
        Assert.True(Made(BlockIds.Axle, BlockIds.Log, ItemIds.Tallow), "Achse aus Stamm und Fett");
        Assert.True(Made(BlockIds.AngledGear, ItemIds.Stick, BlockIds.Log, ItemIds.Tallow, ItemIds.Resin), "Winkelgetriebe");
        Assert.True(Made(BlockIds.Millstone, BlockIds.Granite, ItemIds.Stick), "Handmühle aus Felsblöcken und Stöcken");
        Recipes.CheckDistinct();
        Assert.Equal(1, ItemCatalog.Listed.Count(d => PowerNet.IsGear(d.Id)), "ein Winkelgetriebe in der Liste");
        Assert.Equal(1, ItemCatalog.Listed.Count(d => PowerNet.IsAxle(d.Id)), "eine Achse in der Liste");
    }

    [Test]
    public static void AxlesGearsAndHandQuern()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            void Hold(ushort id) { a.SelectSlot(SlotOf(id)); Pump(); Thread.Sleep(30); Pump(); }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunks");

            // Bühne: Steinboden, darüber Luft; Dampfmaschine mit Wasser darunter
            var o = feet.Offset(1, 0, -2);
            var stage = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 7; x++)
            for (int z = -2; z <= 6; z++)
            {
                stage.Add((o.Offset(x, -1, z), BlockIds.Stone));
                for (int y = 0; y <= 3; y++) stage.Add((o.Offset(x, y, z), BlockIds.Air));
            }
            var engine = o;
            var mill = o.Offset(3, 1, 0);
            var hammer = o.Offset(4, 1, 0);
            var saw = o.Offset(1, 0, 1);
            stage.Add((o.Offset(0, -1, 0), BlockIds.Water));
            stage.Add((engine, Facings.Make(BlockIds.SteamEngine, 1))); // Rückseite nach Osten zur Achse
            stage.Add((o.Offset(1, 0, 0), BlockIds.Axle));
            stage.Add((o.Offset(2, 0, 0), BlockIds.Axle));
            stage.Add((o.Offset(3, 0, 0), BlockIds.Planks)); // trägt die Mühle, bis das Getriebe kommt
            stage.Add((mill, BlockIds.Millstone));
            stage.Add((hammer, BlockIds.TripHammer));
            stage.Add((saw, BlockIds.Sawmill));
            server.SetBlocks(stage.ToArray());
            Assert.Eventually(() => a.World.GetBlock(saw) == BlockIds.Sawmill && a.World.GetBlock(mill) == BlockIds.Millstone, Pump, "Bühne steht");
            server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 10));
            server.LightForTest(engine);
            Assert.Eventually(() => server.PowerAt(engine).Supply == Mechanics.SteamEnginePower, Pump, "Dampfmaschine läuft");
            Assert.Equal(Mechanics.SteamEnginePower, server.PowerAt(o.Offset(2, 0, 0)).Supply, "Kraft läuft die Achse entlang");
            Assert.Equal(0, server.PowerAt(saw).Supply, "Sägewerk neben der Achse bekommt nichts (Achse leitet nur an den Enden)");
            Assert.Equal(0, server.PowerAt(mill).Supply, "Mühle noch nicht angeschlossen");

            // Winkelgetriebe von Hand setzen: es greift in die Achse (Westen) und die Mühle darüber (oben)
            foreach (var cmd in new[] { "angled_gear 2", "axle 4" }) a.SendChat("/gib " + cmd);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.AngledGear) == 2 && a.Inventory.CountOf(BlockIds.Axle) == 4, Pump, "Getriebe und Achsen");
            float east = new[] { 0f, MathF.PI / 2, MathF.PI, -MathF.PI / 2 }.First(y => Doors.FacingFromYaw(y) == 1);
            server.SetBlocks((o.Offset(3, 0, 0), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(o.Offset(3, 0, 0)) == BlockIds.Air, Pump, "Platz für das Getriebe");
            a.SendMove(a.StartPosition, east, 0);
            Hold(BlockIds.AngledGear);
            a.RequestPlace(o.Offset(3, 0, 0));
            Assert.Eventually(() => a.World.GetBlock(o.Offset(3, 0, 0)) == PowerNet.Gear(1, 2), Pump, "Getriebe verbindet Westen und oben");
            Assert.Eventually(() => server.PowerAt(mill).Supply == Mechanics.SteamEnginePower, Pump, "Mühle bekommt Kraft von unten");
            Assert.Equal(0, server.PowerAt(hammer).Supply, "Hammerwerk neben der Mühle nicht (Mühle nur oben und unten)");

            // Achsen setzen: nach Osten geschaut Ost–West, steil nach unten senkrecht; ein Getriebe ohne Nachbarn richtet sich später ein
            var spotA = o.Offset(3, 0, 3);
            var spotB = o.Offset(2, 0, 3);
            Hold(BlockIds.Axle);
            a.RequestPlace(spotA);
            Assert.Eventually(() => a.World.GetBlock(spotA) == BlockIds.Axle, Pump, "Achse Ost–West");
            a.SendMove(a.StartPosition, east, -1.3f);
            Thread.Sleep(50);
            a.RequestPlace(spotA.Offset(0, 1, 0));
            Assert.Eventually(() => a.World.GetBlock(spotA.Offset(0, 1, 0)) == BlockIds.AxleY, Pump, "Achse senkrecht");
            server.SetBlocks((spotA.Offset(0, 1, 0), BlockIds.Air));
            Hold(BlockIds.AngledGear);
            a.SendMove(a.StartPosition, east, 0);
            Thread.Sleep(50);
            a.RequestPlace(spotB.Offset(0, 0, 1)); // ohne Kraftteile daneben: Blickrichtung (Osten) und unten
            Assert.Eventually(() => a.World.GetBlock(spotB.Offset(0, 0, 1)) == PowerNet.Gear(0, 3), Pump, "Getriebe nach Blick");
            server.SetBlocks((spotB, BlockIds.AxleZ));
            Assert.Eventually(() => a.World.GetBlock(spotB.Offset(0, 0, 1)) == PowerNet.Gear(0, 5), Pump, "Getriebe greift in die neue Achse im Norden");

            // Handmühle von Hand: rechte Maustaste oben halten mahlt (hier: das Spiel meldet das Halten alle 0,25 s)
            var hand = o.Offset(0, 0, 5); // frei: Blöcke an den Seiten bremsen die Handmühle (Vintage-Treue 6)
            server.SetBlocks((hand, BlockIds.Millstone));
            Assert.Eventually(() => a.World.GetBlock(hand) == BlockIds.Millstone, Pump, "zweite Mühle");
            server.PutInContainerForTest(hand, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 5));
            Thread.Sleep(1200);
            Assert.True(server.ContainerSlotsForTest(hand)[ContainerRules.MachineOutSlot].IsEmpty, "ohne Kraft und Hand mahlt sie nicht");
            var until = DateTime.UtcNow.AddSeconds(5.2);
            while (DateTime.UtcNow < until)
            {
                a.Grind(hand);
                Thread.Sleep((int)(PowerNet.HandPingSeconds * 1000));
                Pump();
            }
            var ground = server.ContainerSlotsForTest(hand)[ContainerRules.MachineOutSlot];
            Assert.True(ground is { Id: ItemIds.Flour, Count: > 0 }, $"von Hand gemahlen ({ground.Count} Mehl)");
            Thread.Sleep(2500);
            Assert.Equal(ground.Count, server.ContainerSlotsForTest(hand)[ContainerRules.MachineOutSlot].Count, "losgelassen: steht still");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static bool Near(float a, float b) => System.Math.Abs(a - b) < 0.002f;
}
