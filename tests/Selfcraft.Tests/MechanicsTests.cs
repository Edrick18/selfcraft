using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Meilenstein 5: Kraft, Maschinen, Wasser, Fördern, Hochofen, Hebel, Lagerhaus, Kohle und Brot.</summary>
public static class MechanicsTests
{
    [Test]
    public static void CoalBreadRecipesAndTiles()
    {
        // Steinkohle liegt als flaches, weites Flöz: das nächste beim Start wirklich erzeugen
        var gen = new TerrainGenerator(4711);
        const int n = WorldConstants.ChunkSize;
        int c = WorldConstants.WorldCenter, coal = 0;
        var seam = gen.DepositsNear(c, c, 1600).Where(d => d.Ore == BlockIds.CoalOre)
            .OrderBy(d => (long)(d.X - c) * (d.X - c) + (long)(d.Z - c) * (d.Z - c)).First();
        Assert.True(seam.Form == DepositForm.Seam && seam.RadiusH >= 11 && seam.Thick <= 2, "Flöz: weit und flach, es fällt mit den Schichten ein");
        for (int cz = (seam.Z - 8) >> 5; cz <= (seam.Z + 8) >> 5; cz++)
        for (int cx = (seam.X - 8) >> 5; cx <= (seam.X + 8) >> 5; cx++)
        for (int cy = (seam.Y - seam.RadiusV) >> 5; cy <= (seam.Y + seam.RadiusV) >> 5; cy++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
            for (int ly = 0; ly < n; ly++)
            for (int lz = 0; lz < n; lz++)
            for (int lx = 0; lx < n; lx++)
                if (chunk.Get(lx, ly, lz) == BlockIds.CoalOre) coal++;
        }
        Assert.True(coal > 100, $"Steinkohle im Flöz ({coal})");

        var rng = new Random(1);
        Assert.True(BlockDrops.Roll(BlockIds.CoalOre, ItemRegistry.Tool(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)), rng).Count == 0, "Kohle nicht mit Kupfer");
        Assert.True(BlockDrops.Roll(BlockIds.CoalOre, ItemRegistry.Tool(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe)), rng).Any(s => s.Id == ItemIds.Coal),
            "Kohle mit Bronze");
        Assert.True(FireRules.FuelSeconds(ItemIds.Coal) > FireRules.FuelSeconds(ItemIds.Charcoal), "Steinkohle brennt länger als Holzkohle");
        Assert.Equal(ItemIds.Bread, FireRules.Cooked(ItemIds.Dough), "Teig wird am Feuer zu Brot");
        // Teig: Mehl und ein Liter aus dem Eimer, der Rest bleibt darin; Meerwasser geht nicht
        ItemStack[] Bowl(ItemStack bucket)
        {
            var grid = new ItemStack[Recipes.GridSize];
            (grid[0], grid[4]) = (new ItemStack(ItemIds.Flour, 3), bucket);
            return grid;
        }
        var water = Barrels.Bucket(ItemIds.WaterLiquid, 10);
        Assert.True(Recipes.Match(Bowl(water), out _, out int[] take)?.Output == new ItemStack(ItemIds.Dough, 1) && take.Sum() == 2, "1 Mehl und Wasser: 1 Teig");
        Assert.True(IceCream.Remainder(water) == Barrels.Bucket(ItemIds.WaterLiquid, 9) && IceCream.Remainder(Barrels.Bucket(ItemIds.WaterLiquid, 1)) == new ItemStack(ItemIds.Bucket, 1), "ein Liter weniger, zuletzt der leere Eimer");
        Assert.True(Recipes.Match(Bowl(Larder.SeaBucket(10))) is null && Recipes.Match(Bowl(ItemStack.Empty)) is null, "nicht mit Meerwasser, nicht ohne Wasser");
        // Vom offenen Feuer kommt verkohltes Brot, aus dem Ofen der Laib (Vintage Story: 210 und 300)
        Assert.True(ItemRegistry.Get(ItemIds.Bread).Food is { Satiety: 210 } && ItemRegistry.Get(ItemIds.Loaf).Food is { Satiety: 300 }, "verkohlt 210, der Laib 300");
        Recipes.CheckDistinct();
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Flour).Any(p => p.Station == ContainerKind.Mill && !p.NeedsFire), "Mehl aus der Mühle im Nachschlagewerk");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.PigIron).Any(p => p.Station == ContainerKind.BlastFurnace), "Hochofen im Nachschlagewerk");
        Assert.True(ItemCatalog.Listed.All(d => !Facings.Has(d.Id) || d.Id == Facings.Base(d.Id)), "gedrehte Blöcke nur einmal in der Liste");
        Assert.True(ItemCatalog.RecipesFor(BlockIds.Conveyor).Any() && ItemCatalog.RecipesFor(BlockIds.BeltRoller).Any() && ItemCatalog.RecipesFor(BlockIds.Terminal4).Any(),
            "Förderband, Bandrolle und Lagerhaus herstellbar");

        // Neue Kacheln sind gezeichnet (kein Magenta).
        for (int t = BlockRegistry.TileAxle; t < BlockRegistry.TileCount; t++)
        {
            if (t == BlockRegistry.TileFree263) continue; // frei, seit es kein Raseneisenerz mehr gibt
            var (r, g, b, _) = TextureAtlas.Pixel(t, 7, 9);
            var (r2, g2, b2, _) = TextureAtlas.Pixel(t, 3, 3);
            Assert.True(!(r == 255 && g == 0 && b == 255) && !(r2 == 255 && g2 == 0 && b2 == 255), $"Kachel {t} ist gezeichnet");
        }
        // Pfeil der Förderband-Oberseite zeigt nach Norden (Bildoberkante = −Z).
        static int Light(int tile, int x, int y) { var (r, g, b, _) = TextureAtlas.Pixel(tile, x, y); return r + g + b; }
        Assert.True(Light(BlockRegistry.TileConveyor0, 5, 4) > Light(BlockRegistry.TileConveyor0 + 2, 5, 4) + 60, "Pfeilspitze oben beim Band nach Norden");
        Assert.True(Light(BlockRegistry.TileConveyor0 + 2, 5, 11) > Light(BlockRegistry.TileConveyor0, 5, 11) + 60, "Pfeilspitze unten beim Band nach Süden");
        Assert.True(System.Math.Abs(Rotors.HeightFactor(WorldConstants.SeaLevel + 20) - System.Math.Pow(1.01, 10)) < 1e-9, "Wind ab 10 über dem Meer je Block +1 %");
        Assert.True(System.Math.Abs(Rotors.HeightFactor(WorldConstants.SeaLevel - 4) - 0.5) < 1e-9, "4 unter dem Meer halber Wind");
    }

    [Test]
    public static void WaterWheelDrivesMachinesAndSharesPower()
    {
        string dir = TempDir();
        try
        {
            BlockPos wheel, mill;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = Area(a, Pump);
                wheel = o;
                Stream(server, wheel);
                // Vintage-Treue 5: Achse entlang X, Winkelgetriebe nach oben, darauf die Handmühle (nimmt Kraft nur von oben oder unten),
                // auf der Mühle das Hammerwerk (ohne Amboss darunter steht es still und braucht keine Kraft, Amboss-Umbau Teil E)
                var axle = o.Offset(1, 0, 0);
                var gear = o.Offset(2, 0, 0);
                mill = o.Offset(2, 1, 0);
                var hammer = o.Offset(2, 2, 0);
                server.SetBlocks((axle, BlockIds.Axle), (mill, BlockIds.Millstone), (hammer, BlockIds.TripHammer), (gear, PowerNet.Gear(1, 2)));
                Assert.Eventually(() => a.World.GetBlock(hammer) == BlockIds.TripHammer, Pump, "Maschinen stehen");

                server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 20));
                // Vintage-Treue 6: Mühle 4 (VS 0,1), Achse und Getriebe je 0,02 Widerstand; das Hammerwerk ohne Amboss will nichts
                Assert.Eventually(() => server.PowerAt(mill) is { Supply: Rotors.SmallWaterMax, Ratio: 1 } p && System.Math.Abs(p.Demand - 4.04) < 0.01,
                    Pump, "Wasserrad in fließendem Wasser gibt 6, Mühle, Achse und Getriebe brauchen 4,04: alles läuft voll");
                Assert.Eventually(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Flour, Count: 20 },
                    Pump, "Weizen zu Mehl", 30000);
                Assert.Eventually(() => server.PowerAt(mill) is { Ratio: 1 } p && p.Demand < 0.1, Pump, "fertig: nur noch der Widerstand von Achse und Getriebe");

                // Ohne Quelle läuft die Rinne leer und alles steht still; stehendes Wasser treibt kein Rad (Vintage Story).
                var source = wheel.Offset(0, -1, -3);
                server.SetBlocks((source, BlockIds.Stone));
                Assert.Eventually(() => server.PowerAt(mill) is { Supply: 0 }, Pump, "Wasser weg: keine Kraft");
                server.SetBlocks((wheel.Offset(0, -1, -1), BlockIds.Water), (wheel.Offset(0, -1, 0), BlockIds.Water), (wheel.Offset(0, -1, 1), BlockIds.Water));
                Thread.Sleep(800);
                Assert.Equal(0, server.PowerAt(mill).Supply, "stehendes Wasser unter dem Rad gibt keine Kraft");
                server.SetBlocks((wheel.Offset(0, -1, -1), BlockIds.Air), (wheel.Offset(0, -1, 0), BlockIds.Air), (wheel.Offset(0, -1, 1), BlockIds.Air),
                    (source, BlockIds.Water));

                // Windrotor mit zwei Segelsätzen hoch oben und frei
                var wind = o.Offset(0, 6, 4);
                ushort windId = Rotors.Make(RotorKind.WindSmall, 0, 2);
                server.SetBlocks((wind, windId));
                Assert.Eventually(() => a.World.GetBlock(wind) == windId && server.PowerAt(wind).Supply > 0
                                        && server.PowerAt(wind).Supply == Rotors.Power(a.World, wind, windId), Pump, "Windrotor gibt Kraft nach Segeln und Höhe");
                Thread.Sleep(300);
            }

            // Nach dem Neustart: Inhalt da, Kraftnetz wieder erkannt.
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(mill.Chunk), Pump, "Chunk nach Neustart");
                Assert.True(server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Flour, Count: 20 }, "Mehl nach dem Neustart noch da");
                Assert.Eventually(() => server.PowerAt(mill).Supply == Rotors.SmallWaterMax, Pump, "Kraftnetz nach dem Neustart wieder da");
            }
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void SteamEngineGetsWaterFromPumpAndIrrigates()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var w = Area(a, Pump);
            // Wasser in einem Becken, Pumpe östlich davon; ein Windrotor treibt sie über eine Achse und ein Winkelgetriebe von oben (Teil 3).
            var water = w;
            var pump = w.Offset(1, 0, 0);
            server.SetBlocks((w.Offset(0, -1, 0), BlockIds.Stone), (w.Offset(-1, 0, 0), BlockIds.Stone), (w.Offset(0, 0, -1), BlockIds.Stone),
                (w.Offset(0, 0, 1), BlockIds.Stone), (pump, Facings.Make(BlockIds.Pump, 1)), (w.Offset(1, 1, 0), PowerNet.Gear(3, 4)), (w.Offset(1, 1, 1), BlockIds.AxleZ),
                (w.Offset(1, 1, 2), Rotors.Make(RotorKind.WindSmall, 1, 2)), (water, BlockIds.Water));
            var pipe = w.Offset(2, 0, 0);
            var engine = w.Offset(3, 0, 0);
            var mill = w.Offset(4, 1, 0); // Handmühle über einem Winkelgetriebe hinter der Dampfmaschine: Kraft von unten
            // Schritt 6, Teil 4: Wasser nur an Anschlüssen. Die Pumpe gibt nach Osten ins Rohr; die Dampfmaschine (nach Osten) nimmt es an
            // ihrem Stutzen im Süden über zwei Rohre um die Ecke; fünf Rieselrohre in einer Reihe nach Norden reichen es einander weiter.
            var irrigators = Enumerable.Range(1, 5).Select(k => w.Offset(2, 0, -k)).ToArray();
            var irrigator = irrigators[0];
            var field = w.Offset(4, 0, -2);
            server.SetBlocks([(pipe, BlockIds.WaterPipe), (engine, Facings.Make(BlockIds.SteamEngine, 1)), (w.Offset(4, 0, 0), PowerNet.Gear(1, 2)),
                (mill, BlockIds.Millstone), (w.Offset(2, 0, 1), BlockIds.WaterPipe), (w.Offset(3, 0, 1), BlockIds.WaterPipe),
                .. irrigators.Select(p => (p, BlockIds.Irrigator))]);
            Assert.Eventually(() => a.World.GetBlock(irrigators[^1]) is BlockIds.Irrigator or BlockIds.IrrigatorWet, Pump, "aufgebaut");

            Assert.Eventually(() => a.World.GetBlock(irrigator) == BlockIds.IrrigatorWet, Pump, "Pumpe füllt das Rieselrohr");
            Assert.True(Farming.IsHydrated(a.World, field), "Acker in der Nähe des Rieselrohrs ist bewässert");
            Assert.True(!Farming.IsHydrated(a.World, field.Offset(4, 0, 0)), "weiter weg nicht");
            Assert.Eventually(() => irrigators.All(p => a.World.GetBlock(p) == BlockIds.IrrigatorWet), Pump,
                $"kalte Dampfmaschine braucht nichts: 60 l/min reichen für fünf Rieselrohre ({server.WaterAt(pump)})");
            var share = server.WaterAt(pump)!.Value;
            Assert.True(Math.Abs(share.Supply - WaterNet.PumpFlow * server.PowerAt(pump).Ratio) < 1e-6 && share.Demand == 5 * WaterNet.IrrigatorUse,
                $"Pumpe fördert nach ihrer Kraft, die Rieselrohre brauchen je 10 l/min ({share})");
            Assert.True(server.WaterAt(engine) is { Got: 0 } && server.WaterAt(w.Offset(2, 0, 1)) is not null, "Dampfmaschine hängt am Netz");

            Assert.Equal(0, server.PowerAt(engine).Supply, "kalte Dampfmaschine gibt nichts");
            server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 10));
            server.LightForTest(engine);
            Assert.Eventually(() => a.World.GetBlock(engine) == Facings.Make(BlockIds.SteamEngineLit, 1), Pump, "Dampfmaschine brennt");
            Assert.Eventually(() => server.PowerAt(engine).Supply == Mechanics.SteamEnginePower, Pump, "mit Feuer und Wasser gibt sie volle Kraft");
            // Die brennende Dampfmaschine verdampft 20 l/min. Sie ist näher als das dritte Rieselrohr (bei gleichem Abstand zuerst), so
            // reicht es danach nur noch für zwei weitere; das fernste bleibt trocken.
            Assert.Eventually(() => a.World.GetBlock(irrigators[4]) == BlockIds.Irrigator, Pump, $"fernstes Rieselrohr trocknet ({server.WaterAt(pump)})");
            Assert.True(irrigators.Take(4).All(p => a.World.GetBlock(p) == BlockIds.IrrigatorWet), "die vier näheren bleiben nass");
            Assert.True(server.WaterAt(engine) is { Got: WaterNet.SteamEngineUse } && server.WaterAt(pump) is { Demand: 70 }, $"Dampfmaschine bekommt 20 l/min ({server.WaterAt(engine)})");
            server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Bone, 5));
            Assert.Eventually(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.BoneMeal, Count: 5 }, Pump, "Mühle an der Dampfmaschine mahlt Knochen (1 : 1 wie in Vintage Story)");

            // Pumpe ohne Wasser: Rohre trocknen aus.
            server.SetBlocks((water, BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(irrigator) == BlockIds.Irrigator && server.PowerAt(engine).Supply == 0, Pump, "ohne Wasser: trocken, Dampfmaschine steht");

            // Anschlüsse: Rohre treffen die Dampfmaschine nur am Stutzen, das Rieselrohr nicht von unten; die Pumpe dreht den Auslauf zum Rohr
            ushort east = Facings.Make(BlockIds.SteamEngine, 1);
            Assert.True(WaterNet.FeedDir(east) == 4 && WaterNet.Connects(BlockIds.WaterPipe, 5, east) && !WaterNet.Connects(BlockIds.WaterPipe, 1, east),
                "Dampfmaschine nach Osten: Stutzen im Süden, nicht an der Seite");
            Assert.True(WaterNet.Connects(BlockIds.WaterPipe, 3, BlockIds.Irrigator) && !WaterNet.Connects(BlockIds.WaterPipe, 2, BlockIds.Irrigator)
                && WaterNet.Connects(BlockIds.Irrigator, 0, BlockIds.IrrigatorWet), "Rieselrohr: von oben und von der Seite, nicht von unten");
            Assert.True(WaterNet.Ports(Facings.Make(BlockIds.Pump, 2)) == 1 << 4 && PowerNet.Ports(Facings.Make(BlockIds.Pump, 2)) == 1 << 2,
                "Pumpe nach Süden: Auslauf im Süden, Kraft von oben");
            var lone = w.Offset(0, 4, 0);
            server.SetBlocks((lone.Offset(0, 0, 1), BlockIds.WaterPipe));
            Assert.Eventually(() => WaterNet.PumpFor(a.World, lone, 1) == Facings.Make(BlockIds.Pump, 2), Pump, "nichts im Osten: Auslauf zum Rohr im Süden");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void HoppersChutesConveyorsAndGrabbersMoveItems()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = Area(a, Pump);
            TestSite.ClearSky(server, a, a.StartPosition.ToBlockPos(), Pump);

            // Truhe → Trichter → Truhe
            var top = o;
            var hopper = o.Offset(0, -1, 0);
            var bottom = o.Offset(0, -2, 0);
            server.SetBlocks((top, BlockIds.Chest), (hopper, BlockIds.Hopper), (bottom, BlockIds.Chest));
            Assert.Eventually(() => a.World.GetBlock(bottom) == BlockIds.Chest, Pump, "Trichter steht");
            server.PutInContainerForTest(top, 0, new ItemStack(ItemIds.Flint, 6));
            Assert.Eventually(() => Count(server, bottom, ItemIds.Flint) == 6 && Count(server, top, ItemIds.Flint) == 0, Pump, "Trichter füllt um");

            // Truhe → Trichter → Rutsche nach Osten → (fällt vorn hinaus) zwei Förderbänder eine Stufe tiefer → Truhe; ein Windrad treibt die Bänder.
            var e = o.Offset(0, 0, 4);
            var feed = e.Offset(0, -1, 0);
            var chute = e.Offset(0, -2, 0);
            var belt1 = e.Offset(1, -3, 0);
            var belt2 = e.Offset(2, -3, 0);
            var end = e.Offset(3, -3, 0);
            var wind = belt2.Offset(0, 0, 1);
            ushort windId = Rotors.Make(RotorKind.WindSmall, 1, 2);
            // Förderband als Bahn: das erste Stück ist ein stilles Band, die Rolle dahinter hat die Welle zum Windrad und treibt beide
            server.SetBlocks((e, BlockIds.Chest), (feed, BlockIds.Hopper), (chute, (ushort)(BlockIds.Chute + 1)), (belt1, (ushort)(BlockIds.Conveyor + 1)),
                (belt2, (ushort)(BlockIds.BeltRoller + 1)), (end, BlockIds.Chest), (wind, windId));
            Assert.Eventually(() => a.World.GetBlock(wind) == windId, Pump, "Band steht");
            Assert.Eventually(() => server.PowerAt(belt2) is { Supply: > 0, Ratio: 1 }, Pump, "Rolle hat Kraft");
            server.PutInContainerForTest(e, 0, new ItemStack(ItemIds.Stick, 5));
            Assert.Eventually(() => Count(server, end, ItemIds.Stick) == 5, Pump, "über Trichter, Rutsche und Band in die Truhe", 20000);
            Assert.Equal(0, server.LooseItemCount(ItemIds.Stick), "nichts bleibt liegen");

            // Greifer mit Filter: nur Feuerstein von West nach Ost.
            var g = o.Offset(4, 0, 0);
            var from = g;
            var grabber = g.Offset(1, 0, 0);
            var to = g.Offset(2, 0, 0);
            // Teil 3: der Greifer nimmt Kraft nur von oben, über ein Winkelgetriebe vom Windrad
            server.SetBlocks((from, BlockIds.Chest), (grabber, (ushort)(BlockIds.Grabber + 1)), (to, BlockIds.Chest),
                (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
            Assert.Eventually(() => a.World.GetBlock(to) == BlockIds.Chest, Pump, "Greifer steht");
            server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.Flint, 3));
            server.PutInContainerForTest(from, 1, new ItemStack(ItemIds.Stick, 3));
            server.SetContainerSettingForTest(grabber, ItemIds.Flint, 0);
            Assert.Eventually(() => Count(server, to, ItemIds.Flint) == 3, Pump, "Greifer hebt den Feuerstein hinüber");
            Thread.Sleep(600);
            Assert.Equal(3, Count(server, from, ItemIds.Stick), "Stöcke bleiben (Filter)");

            // Schritt 6: der Arm greift auch, was lose hinter ihm am Boden liegt
            server.SetBlocks((from, BlockIds.Air), (from.Offset(0, -1, 0), BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(from) == BlockIds.Air, Pump, "Truhe weg, Stein darunter");
            server.DropItemForTest(new Vec3d(from.X + 0.5, from.Y + 0.3, from.Z + 0.5), new ItemStack(ItemIds.Flint, 2));
            server.DropItemForTest(new Vec3d(from.X + 0.5, from.Y + 0.3, from.Z + 0.5), new ItemStack(ItemIds.Stick, 1));
            Assert.Eventually(() => Count(server, to, ItemIds.Flint) == 5, Pump, "zwei lose Feuersteine vom Boden in die Truhe");
            Thread.Sleep(600);
            Assert.True(Count(server, to, ItemIds.Stick) == 0 && server.LooseItemCount(ItemIds.Stick) == 1, "den losen Stock lässt der Filter liegen");

            // am Ende eines Bands: was oben auf dem (stillen) Bandstück hinter ihm liegt, greift der Arm ebenfalls (Oberkante 13 Pixel)
            server.SetBlocks((from, (ushort)(BlockIds.Conveyor + 1)));
            Assert.Eventually(() => a.World.GetBlock(from) == (ushort)(BlockIds.Conveyor + 1), Pump, "Band hinter dem Greifer");
            server.DropItemForTest(new Vec3d(from.X + 0.5, from.Y + Belt.Surface + 0.02, from.Z + 0.5), new ItemStack(ItemIds.Flint, 1));
            Assert.Eventually(() => Count(server, to, ItemIds.Flint) == 6, Pump, "Feuerstein vom Bandende in die Truhe");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>
    /// Schritt 6: Die Rutsche ist eine schräge Rinne ohne Fächer und ohne Kraft. Was obenauf fällt, rutscht auf dem Boden hinab, wird
    /// schneller und geht unten in die nächste, tiefere Rutsche und in eine Truhe davor; vor einer Wand wartet es am Ende, ist sie weg,
    /// fällt es hinaus. Ein Trichter darüber füllt sie aus einer Truhe.
    /// </summary>
    [Test]
    public static void ChutesSlideByGravity()
    {
        Assert.Equal(ContainerKind.None, ContainerRules.KindOf(Facings.Make(BlockIds.Chute, 2)), "keine Fächer mehr");
        Assert.True(Recipes.All.Any(r => r.Output is { Id: BlockIds.Chute, Count: 2 } && r.Inputs.All(i => i == 0 || Recipes.Accepts(i, ItemIds.Board0))),
            "2 Rutschen aus Brettern");
        Assert.True(Math.Abs(Chutes.Floor(-0.5) - 10 / 16.0) < 1e-9 && Math.Abs(Chutes.Floor(0.5) - 3 / 16.0) < 1e-9 && Chutes.Acceleration > 1, "Boden fällt von 10 auf 3 Pixel");
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = Area(a, Pump);
            ClientEntity? Loose(ushort id) => a.Entities.Values.FirstOrDefault(x => x.Kind == EntityKind.Item && x.ItemId == id);

            // zwei Rutschen als Treppe nach Osten, dahinter eine Truhe
            var c1 = o;
            var c2 = o.Offset(1, -1, 0);
            var chest = o.Offset(2, -1, 0);
            ushort east = Facings.Make(BlockIds.Chute, 1);
            server.SetBlocks((c1, east), (c2, east), (chest, BlockIds.Chest));
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest, Pump, "Rutschen stehen");
            server.DropItemForTest(new Vec3d(c1.X + 0.3, c1.Y + 1.6, c1.Z + 0.5), new ItemStack(ItemIds.Stick, 1));
            Assert.Eventually(() => Loose(ItemIds.Stick) is { } s && s.Position.Y < c1.Y + 0.8 && s.Position.Y > c1.Y + 0.1
                                    && Math.Abs(s.Position.Y - c1.Y - Chutes.Floor(s.Position.X - c1.X - 0.5)) < 0.05, Pump, "liegt in der Rinne auf dem Boden");
            Assert.Eventually(() => Loose(ItemIds.Stick) is { } s && s.Position.X > c2.X && s.Position.Y < c2.Y + 1, Pump, "eine Stufe tiefer in der zweiten Rutsche");
            Assert.Eventually(() => Count(server, chest, ItemIds.Stick) == 1, Pump, "unten in die Truhe");
            Assert.Equal(0, server.LooseItemCount(ItemIds.Stick), "nichts bleibt liegen");

            // vor einer Wand wartet es am Ende; ohne Wand fällt es hinaus
            var c3 = o.Offset(0, 0, 3);
            var wall = c3.Offset(1, 0, 0);
            server.SetBlocks((c3, east), (wall, BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(wall) == BlockIds.Stone, Pump, "Wand steht");
            server.DropItemForTest(new Vec3d(c3.X + 0.5, c3.Y + 1.6, c3.Z + 0.5), new ItemStack(ItemIds.Flint, 1));
            Assert.Eventually(() => Loose(ItemIds.Flint) is { } f && f.Position.X > c3.X + 0.8 && f.Position.Y < c3.Y + 0.5, Pump, "am unteren Ende vor der Wand");
            for (int i = 0; i < 40; i++) { Pump(); Thread.Sleep(10); }
            Assert.True(Loose(ItemIds.Flint) is { } still && still.Position.X < c3.X + 1 && still.Position.Y > c3.Y, "bleibt liegen, solange die Wand steht");
            server.SetBlocks((wall, BlockIds.Air));
            Assert.Eventually(() => Loose(ItemIds.Flint) is { } f && f.Position.X > wall.X && f.Position.Y < c3.Y - 1, Pump, "ohne Wand fällt es vorn hinaus");

            // Truhe → Trichter → Rutsche → Truhe davor eine Stufe tiefer
            var c4 = o.Offset(0, 0, 6);
            var hopper = c4.Offset(0, 1, 0);
            var top = c4.Offset(0, 2, 0);
            var below = c4.Offset(1, -1, 0);
            server.SetBlocks((c4, east), (hopper, BlockIds.Hopper), (top, BlockIds.Chest), (below, BlockIds.Chest));
            Assert.Eventually(() => a.World.GetBlock(below) == BlockIds.Chest, Pump, "Trichter über der Rutsche");
            server.PutInContainerForTest(top, 0, new ItemStack(ItemIds.Flint, 3));
            Assert.Eventually(() => Count(server, below, ItemIds.Flint) == 3, Pump, "aus dem Trichter durch die Rutsche in die Truhe darunter");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>
    /// Hochofen-Weg B, Teil 3: Frischherd mit Gebläse am Wasserrad. Holzkohle allein bleibt unter 1400 °C; mit Wind wird Roheisen je nach
    /// Ziel zu Blasenstahl (Stahl) oder, doppelt so lange, zur Luppe (Schmiedeeisen). Das Ziel wählt man im Fenster.
    /// </summary>
    [Test]
    public static void FineryForgeMakesSteelAndWroughtIron()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var wheel = Area(a, Pump);
            var blower = wheel.Offset(1, 0, 0);
            var finery = wheel.Offset(2, 0, 0);
            server.SetBlocks((finery, BlockIds.FineryForge), (blower, Facings.Make(BlockIds.BlastFurnace, 1)));
            Assert.Eventually(() => server.FurnaceInfoForTest(finery) is { } t && t.Contains("kein Gebläse"), Pump, "Düse vom Herd weg zählt nicht");
            server.SetBlocks((blower, Facings.Make(BlockIds.BlastFurnace, 3)));
            Assert.Eventually(() => server.FurnaceInfoForTest(finery) is { } t && t.Contains("Gebläse: ") && t.Contains("Ziel Schmiedeeisen"), Pump, "Gebläse bläst hinein");

            server.PutInContainerForTest(finery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 32));
            server.PutInContainerForTest(finery, ContainerRules.InputSlot, new ItemStack(ItemIds.PigIron, 2));
            server.LightForTest(finery);
            Assert.Eventually(() => a.World.GetBlock(finery) == BlockIds.FineryForgeLit, Pump, "Frischherd brennt");
            int Glow() => (int)server.FurnaceGaugesForTest(finery)!.Value.Temperature;
            Assert.Eventually(() => Glow() > 1250, Pump, "Holzkohle heizt auf", timeoutMs: 15000);
            Thread.Sleep(600);
            Assert.True(Glow() < Mechanics.FineryWorkTemperature && server.ContainerSlotsForTest(finery)[ContainerRules.OutputSlot].IsEmpty,
                $"ohne Wind zu kalt ({Glow()} °C), nichts gefrischt");

            // Ziel Stahl im Fenster wählen (dafür neben den Herd gehen), dann bläst das Gebläse
            a.SendMove(new Vec3d(finery.X + 0.5, finery.Y, finery.Z + 2.5), 0, 0);
            Pump();
            a.UseBlock(finery);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.Finery, Setting: 0 }, Pump, "Fenster offen, Ziel Schmiedeeisen");
            a.ContainerSetting(SettingKey.FineryTarget, 1);
            Assert.Eventually(() => a.Container is { Setting: 1 } && a.Container.Info.Contains("Ziel Stahl"), Pump, "Ziel Stahl");
            Stream(server, wheel);
            Assert.Eventually(() => server.ContainerSlotsForTest(finery)[ContainerRules.OutputSlot] is { Id: ItemIds.BlisterSteel, Count: 1 }, Pump,
                "Roheisen zu Blasenstahl gefrischt", timeoutMs: 40000);
            Assert.True(Glow() >= Mechanics.FineryWorkTemperature, $"mit Wind heiß genug ({Glow()} °C)");

            // Stahl herausnehmen, Ziel Schmiedeeisen: aus dem zweiten Roheisen wird eine Luppe
            a.ClickSlot(SlotArea.Container, ContainerRules.OutputSlot, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BlisterSteel) == 1, Pump, "Blasenstahl im Inventar");
            a.ContainerSetting(SettingKey.FineryTarget, 0);
            Assert.Eventually(() => server.ContainerSlotsForTest(finery)[ContainerRules.OutputSlot] is { Id: ItemIds.Bloom, Count: 1 }, Pump,
                "Roheisen zur Luppe gefrischt", timeoutMs: 60000);
            Assert.True(server.ContainerSlotsForTest(finery)[ContainerRules.InputSlot].IsEmpty, "beide Roheisen verbraucht");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void BlastFurnaceSawAndWireDrawer()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var wheel = Area(a, Pump);

            // Hochofen-Weg B, Teil 2: Hochofen als Bauwerk. Gebläse östlich vom Rad (Rückseite nach Westen), Herd dahinter, ringsum
            // Feuerziegelmauer, der Abstich gegenüber dem Gebläse, darüber zwei Lagen Schacht um einen leeren Kern
            var blast = wheel.Offset(1, 0, 0);
            var hearth = wheel.Offset(2, 0, 0);
            var tap = hearth.Offset(1, 0, 0);
            var furnace = new List<(BlockPos, ushort)>();
            for (int dy = 0; dy <= 2; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var p = hearth.Offset(dx, dy, dz);
                ushort id = dx == 0 && dz == 0 ? (dy == 0 ? BlockIds.BlastHearth : BlockIds.Air)
                    : p == blast ? Facings.Make(BlockIds.BlastFurnace, 3)
                    : p == tap ? BlockIds.FireBrickWall // erst ohne Abstich
                    : BlockIds.FireBrickWall;
                furnace.Add((p, id));
            }
            server.SetBlocks([.. furnace]);
            Assert.Eventually(() => server.FurnaceInfoForTest(hearth) is { } t && t.Contains("kein Abstich"), Pump, "ohne Abstich nicht fertig");
            server.SetBlocks((tap, BlockIds.TapHole), (blast, Facings.Make(BlockIds.BlastFurnace, 1)));
            Assert.Eventually(() => server.FurnaceInfoForTest(hearth) is { } t && t.Contains("an keiner Seite ein Gebläse"), Pump,
                "Gebläse mit der Düse vom Herd weg zählt nicht");
            server.SetBlocks((blast, Facings.Make(BlockIds.BlastFurnace, 3)));
            Assert.Eventually(() => server.FurnaceInfoForTest(hearth) is { } t && t.Contains("Gebläse: "), Pump, "Hochofen fertig");
            Assert.True(!ContainerRules.Accepts(ContainerKind.BlastFurnace, ContainerRules.FuelSlot, ItemIds.Charcoal)
                        && ContainerRules.Accepts(ContainerKind.BlastFurnace, ContainerRules.FuelSlot, ItemIds.Coke)
                        && ContainerRules.Accepts(ContainerKind.BlastFurnace, ContainerRules.BlastFluxSlot, BlockIds.Limestone), "nur Koks, Kalkstein als Zuschlag");
            server.PutInContainerForTest(hearth, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coke, 16));
            int[] ore = ContainerRules.InputSlots(ContainerKind.BlastFurnace); // drei Eisenerze gemischt, zusammen 64 Brocken
            server.PutInContainerForTest(hearth, ore[0], new ItemStack(ItemIds.IronOreChunk, 41));
            server.PutInContainerForTest(hearth, ore[1], new ItemStack(ItemIds.LimoniteChunk, 14));
            server.PutInContainerForTest(hearth, ore[2], new ItemStack(ItemIds.MagnetiteChunk, 9));
            server.PutInContainerForTest(hearth, ContainerRules.BlastFluxSlot, new ItemStack(BlockIds.Limestone, 3));
            server.LightForTest(hearth);
            Assert.Eventually(() => a.World.GetBlock(hearth) == BlockIds.BlastHearthLit, Pump, "Herd brennt");
            Assert.True(Flames.BlastFurnaceTop(a.World.GetBlock, hearth) is { Look: FireLook.Flame, X: 8, Y: 48, Z: 8, Smoke: true },
                "Gichtflamme mit Rauch oben auf dem zwei Lagen hohen Schacht");

            // Ohne Kraft für das Gebläse bleibt Koks bei 1340 °C: kein Roheisen
            int Glow() => (int)server.FurnaceGaugesForTest(hearth)!.Value.Temperature;
            Assert.Eventually(() => Glow() > 1300, Pump, "Koks heizt auf", timeoutMs: 15000);
            Thread.Sleep(600);
            Assert.True(Glow() < Mechanics.BlastWorkTemperature && server.ContainerSlotsForTest(hearth)[ContainerRules.OutputSlot].IsEmpty,
                $"ohne Wind zu kalt ({Glow()} °C), kein Roheisen");

            // Mit dem Wasserrad bläst das Gebläse: heißer, je zehn Erzbrocken ein Roheisen und eine Schlacke
            Stream(server, wheel);
            Assert.Eventually(() => server.ContainerSlotsForTest(hearth)[ContainerRules.OutputSlot] is { Id: ItemIds.PigIron, Count: 6 }, Pump,
                "je zehn Erzbrocken ein Roheisen", timeoutMs: 20000);
            Assert.True(Glow() >= Mechanics.BlastWorkTemperature, $"mit Wind heiß genug ({Glow()} °C)");
            Assert.True(server.ContainerSlotsForTest(hearth)[ContainerRules.BlastSlagSlot] is { Id: ItemIds.Slag, Count: 6 }, "je Roheisen eine Schlacke");
            Assert.Equal(1, server.ContainerSlotsForTest(hearth)[ContainerRules.BlastFluxSlot].Count, "zwei Kalkstein für sechs Roheisen");
            Thread.Sleep(400);
            Assert.Equal(4, ore.Sum(i => server.ContainerSlotsForTest(hearth)[i].Count), "vier Brocken reichen nicht für ein siebtes");

            // Das Schlackenfeld ist voll: Er arbeitet weiter, die überzählige Schlacke läuft ab
            int heap = ItemRegistry.MaxStack(ItemIds.Slag);
            server.PutInContainerForTest(hearth, ContainerRules.BlastSlagSlot, new ItemStack(ItemIds.Slag, heap - 1));
            server.PutInContainerForTest(hearth, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coke, 16));
            server.PutInContainerForTest(hearth, ContainerRules.InputSlot, new ItemStack(ItemIds.IronOreChunk, 34));
            Assert.Eventually(() => server.ContainerSlotsForTest(hearth)[ContainerRules.OutputSlot] is { Id: ItemIds.PigIron, Count: 9 }, Pump,
                "volles Schlackenfeld hält den Hochofen nicht an", timeoutMs: 20000);
            Assert.True(server.ContainerSlotsForTest(hearth)[ContainerRules.BlastSlagSlot] is { Id: ItemIds.Slag } full && full.Count == heap, "eine passte noch, der Rest ist weg");

            // Alles bewegt sich, Teil 3: Maschinen geben keine Kraft weiter; statt des Gebläses eine Achse, dahinter das Sägewerk,
            // dann an seiner Stelle die Drahtzieherei, beide mit der Rückseite nach Westen
            server.SetBlocks([.. furnace.Select(f => (f.Item1, BlockIds.Air))]);
            var saw = wheel.Offset(2, 0, 0);
            server.SetBlocks((blast, BlockIds.Axle), (saw, Facings.Make(BlockIds.Sawmill, 3)));
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(saw)) == BlockIds.Sawmill, Pump, "Sägewerk steht");
            server.PutInContainerForTest(saw, ContainerRules.MachineInSlot, new ItemStack(BlockIds.Log, 2));
            Assert.Eventually(() => server.ContainerSlotsForTest(saw)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Board0, Count: 4 * Boards.PerLog },
                Pump, "Stämme zu Brettern");
            var wire = saw;
            server.SetBlocks((wire, Facings.Make(BlockIds.WireDrawer, 3)));
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(wire)) == BlockIds.WireDrawer, Pump, "Drahtzieherei steht");
            server.PutInContainerForTest(wire, ContainerRules.MachineInSlot, new ItemStack(Metals.Ingot(Metal.Copper), 2));
            Assert.Eventually(() => server.ContainerSlotsForTest(wire)[ContainerRules.MachineOutSlot] is { Id: ItemIds.CopperWire, Count: 6 },
                Pump, "Kupfer zu Draht");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void LeverOpensDoorsAndConveyorFacesAwayFromPlayer()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var spot = FreeSpots(a.World, feet).First(p => a.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air
                                                           && a.World.GetBlock(p.Offset(1, 0, 0)) == BlockIds.Air);
            var lever = spot.Offset(1, 0, 0);
            server.SetBlocks((spot, Doors.Make(BlockIds.WoodDoor, 0, false, false)), (spot.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, false, true)),
                (lever, BlockIds.Lever));
            Assert.Eventually(() => a.World.GetBlock(lever) == BlockIds.Lever, Pump, "Hebel steht");
            a.UseBlock(lever);
            Assert.Eventually(() => a.World.GetBlock(lever) == BlockIds.LeverOn && Doors.IsOpen(a.World.GetBlock(spot)) && Doors.IsOpen(a.World.GetBlock(spot.Offset(0, 1, 0))),
                Pump, "Hebel an: Tür offen");
            a.UseBlock(lever);
            Assert.Eventually(() => a.World.GetBlock(lever) == BlockIds.Lever && !Doors.IsOpen(a.World.GetBlock(spot)), Pump, "Hebel aus: Tür zu");

            // Förderband zeigt vom Spieler weg (Blick nach Norden: Band nach Norden).
            var place = FreeSpots(a.World, feet).First(p => p != spot && p != lever && a.World.GetBlock(p) == BlockIds.Air);
            Give(a, BlockIds.Conveyor, 1);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Conveyor) == 1, Pump, "Band bekommen");
            a.SelectSlot(SlotOf(BlockIds.Conveyor));
            a.SendMove(a.StartPosition, 0, 0);
            Pump();
            a.RequestPlace(place);
            Assert.Eventually(() => a.World.GetBlock(place) == BlockIds.Conveyor, Pump, "Band nach Norden gelegt");
            Assert.True(BlockInfo.StateText(a.World, place, a.World.GetBlock(place)).StartsWith("Zeigt nach Norden"), "Anzeige nennt die Richtung");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void WarehousePortKeepsStockAndAlarmWarns()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var chat = new List<string>();
            void Pump() => a.Poll(ev => { if (ev is ClientEvent.Chat c) chat.Add(c.Text); });
            var t = Area(a, Pump);
            var chest = t.Offset(1, 0, 0);
            var port = t.Offset(-1, 0, 0);
            var alarm = t.Offset(0, 0, 1);
            var feeder = port.Offset(0, 1, 0);
            var buffer = port.Offset(0, -1, 0);
            server.SetBlocks((t, BlockIds.Terminal3), (chest, BlockIds.Chest), (port, BlockIds.StoragePort), (alarm, BlockIds.StorageAlarm),
                (feeder, BlockIds.Hopper), (buffer, BlockIds.Hopper));
            Assert.Eventually(() => a.World.GetBlock(buffer) == BlockIds.Hopper, Pump, "Lagerhaus steht");
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 20));
            server.PutInContainerForTest(feeder, 0, new ItemStack(ItemIds.Stick, 5));
            Thread.Sleep(1500);
            Assert.Equal(5, Count(server, feeder, ItemIds.Stick), "mit Stufe 3 nimmt der Lagerzugang nichts an");

            server.SetBlocks((t, BlockIds.Terminal4));
            Assert.Eventually(() => Count(server, chest, ItemIds.Stick) == 5, Pump, "Lagerhaus: der Trichter liefert über den Lagerzugang ins Lager");

            server.SetContainerSettingForTest(port, ItemIds.Flint, 4);
            Assert.Eventually(() => Count(server, buffer, ItemIds.Flint) == 4 && Count(server, chest, ItemIds.Flint) == 16, Pump,
                "Lagerzugang hält 4 Feuerstein im Trichter darunter vorrätig");

            server.SetContainerSettingForTest(alarm, ItemIds.Flint, 100);
            Assert.Eventually(() => a.World.GetBlock(alarm) == BlockIds.StorageAlarmOn && chat.Any(s => s.Contains("Lagermelder")), Pump,
                "Lagermelder schlägt an und meldet sich im Chat");
            server.SetContainerSettingForTest(alarm, ItemIds.Flint, 10);
            Assert.Eventually(() => a.World.GetBlock(alarm) == BlockIds.StorageAlarm, Pump, "genug da: Melder aus");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>
    /// Lagerzugang und Lagermelder an der Leitung (wie Bus und Melder an einem Kabel in Modpacks): an einer Leitung mit Lagerhaus-Platte
    /// nimmt der Zugang an, was ein Trichter in seinen Block gibt, und hält Vorrat nur im Behälter vor seiner Seite; der Melder an der
    /// Leitung leuchtet an derselben Seite auf und meldet sich im Chat.
    /// </summary>
    [Test]
    public static void WarehousePartsOnPipe()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var chat = new List<string>();
            void Pump() => a.Poll(ev => { if (ev is ClientEvent.Chat c) chat.Add(c.Text); });
            var t = Area(a, Pump);
            // Leitung von West nach Ost: Zugang (nach unten) – Lagerhaus (nach oben) – Truhe; der Melder an einer Leitung im Süden
            var port = t.Offset(-1, 0, 0);
            var chest = t.Offset(1, 0, 0);
            var alarm = t.Offset(0, 0, 1);
            var feeder = port.Offset(0, 1, 0);
            var buffer = port.Offset(0, -1, 0);
            var beside = port.Offset(0, 0, 1); // Trichter an der Seite des Zugangs: bekommt keinen Vorrat
            ushort portPart = StorageParts.MakeFor(BlockIds.StoragePort, 3), alarmPart = StorageParts.MakeFor(BlockIds.StorageAlarm, 4);
            server.SetBlocks((t, StorageParts.Make(4, 2)), (chest, BlockIds.Chest), (port, portPart), (alarm, alarmPart),
                (feeder, BlockIds.Hopper), (buffer, BlockIds.Hopper), (beside, BlockIds.Hopper));
            Assert.Eventually(() => a.World.GetBlock(beside) == BlockIds.Hopper, Pump, "Lager an der Leitung steht");
            Assert.True(ContainerRules.KindOf(portPart) == ContainerKind.StoragePort && ContainerRules.KindOf(alarmPart) == ContainerKind.StorageAlarm
                && Mechanics.IsTicked(portPart) && Mechanics.IsTicked(alarmPart), "Zugang und Melder an der Leitung arbeiten wie die Blöcke");
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 20));
            server.PutInContainerForTest(feeder, 0, new ItemStack(ItemIds.Stick, 5));
            Assert.Eventually(() => Count(server, chest, ItemIds.Stick) == 5, Pump, "der Trichter liefert über den Zugang an der Leitung ins Lager");

            server.SetContainerSettingForTest(port, ItemIds.Flint, 4);
            Assert.Eventually(() => Count(server, buffer, ItemIds.Flint) == 4 && Count(server, chest, ItemIds.Flint) == 16, Pump,
                "Zugang hält 4 Feuerstein im Trichter vor seiner Seite vorrätig");
            Thread.Sleep(1200);
            Assert.Equal(0, Count(server, beside, ItemIds.Flint), "der Trichter an der Seite bekommt nichts");

            server.SetContainerSettingForTest(alarm, ItemIds.Flint, 100);
            Assert.Eventually(() => a.World.GetBlock(alarm) == StorageParts.MakeFor(BlockIds.StorageAlarmOn, 4) && chat.Any(s => s.Contains("Lagermelder")), Pump,
                "Melder an der Leitung leuchtet an derselben Seite und meldet sich");
            server.SetContainerSettingForTest(alarm, ItemIds.Flint, 10);
            Assert.Eventually(() => a.World.GetBlock(alarm) == alarmPart, Pump, "genug da: Melder aus");
        }
        finally { Cleanup(dir); }
    }

    // ---------------- Hilfen ----------------

    /// <summary>
    /// Ein freier Bauplatz hoch über dem Start (in geladenen Chunks). Frei sind etwa elf Blöcke nach Osten und Süden, dahinter ragen Birken bis hier herauf:
    /// Wer mehr Platz braucht, räumt ihn mit <see cref="TestSite.Clear"/>.
    /// </summary>
    internal static BlockPos Area(GameClient a, Action pump)
    {
        var feet = a.StartPosition.ToBlockPos();
        var o = feet.Offset(3, 14, 3);
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.World.HasChunk(o.Chunk) && a.World.HasChunk(o.Offset(6, -4, 6).Chunk)
                                 && a.World.HasChunk(o.Offset(0, 8, 6).Chunk), pump, "Bauplatz geladen");
        return o;
    }

    /// <summary>
    /// Kleines Wasserrad (Achse X) an <paramref name="wheel"/>; darunter eine Rinne quer zur Achse mit einer Quelle am Ende,
    /// das Wasser fließt unter den drei unteren Schaufelfeldern entlang.
    /// </summary>
    internal static void Stream(GameServer server, BlockPos wheel)
    {
        var list = new List<(BlockPos, ushort)> { (wheel, BlockIds.WaterWheel) };
        for (int dz = -4; dz <= 4; dz++)
        {
            list.Add((wheel.Offset(0, -2, dz), BlockIds.Stone));
            list.Add((wheel.Offset(-1, -1, dz), BlockIds.Stone));
            list.Add((wheel.Offset(1, -1, dz), BlockIds.Stone));
        }
        list.Add((wheel.Offset(0, -1, -4), BlockIds.Stone));
        list.Add((wheel.Offset(0, -1, 4), BlockIds.Stone));
        list.Add((wheel.Offset(0, -1, -3), BlockIds.Water));
        server.SetBlocks(list.ToArray());
    }

    private static int Count(GameServer server, BlockPos pos, ushort id) =>
        server.ContainerSlotsForTest(pos).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    internal static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    internal static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    internal static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
    };

    private static void Give(GameClient a, ushort id, int count) => a.SendChat($"/gib {ItemRegistry.Get(id).Key} {count}");

    private static IEnumerable<BlockPos> FreeSpots(ChunkMap world, BlockPos feet)
    {
        for (int r = 2; r <= 3; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r || (dx + dz) % 2 != 0) continue;
            for (int dy = -2; dy <= 2; dy++)
            {
                var p = feet.Offset(dx, dy, dz);
                if (world.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
