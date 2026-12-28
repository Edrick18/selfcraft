using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 7, Teil 4: Kleinkram nach Vintage Story (Öllampe aus Ton, einfache Tür, Eisentür).</summary>
public static class SmallThingsTests
{
    [Test]
    public static void CementationMakesBlisterSteelLikeVintageStory()
    {
        // Vintage-Treue 7, Teil 4c: 160 Stunden, 40 Holzkohle für 16 Barren, 36 bleiben übrig, heraus kommt Blasenstahl
        Assert.True(Smithing.CementHours == 160 && Smithing.CementMinTemperature == 1000, "160 Stunden ab 1000 °C");
        Assert.True(Smithing.CementPackNeeded(16) == 40 && Smithing.CementPackUsed(16) == 4, "16 Barren: 40 Holzkohle, 4 verbraucht");
        Assert.True(Smithing.CementPackNeeded(1) == 3 && Smithing.CementPackUsed(1) == 1, "ein Barren: 3 Holzkohle, eine verbraucht");
        Assert.True(Heat.CarriesHeat(ItemIds.BlisterSteel) && Forging.IsSmithable(ItemIds.BlisterSteel), "Blasenstahl glüht und lässt sich schmieden");
        Assert.True(Forging.SmithMetal(ItemIds.BlisterSteel) == Metal.Steel, "geschmiedet wie Stahl");
        Assert.True(Forging.For(ItemIds.BlisterSteel).Single().FromBlister, "eine Vorlage aus Blasenstahl, die auch das Hammerwerk über dem Amboss schlägt (Teil E)");
        var r = Forging.For(ItemIds.BlisterSteel).Single();
        var start = SmithPiece.Start(r, 7);
        Assert.True(start.Volume > Forging.VoxelsPerIngot && !start.Matches(), "auf dem Amboss liegt der Barren mit Schlacke");
        var p = start.Copy();
        foreach (var m in SmithSolver.Plan(start)) p.Apply(m.Mode, m.X, m.Y, m.Dir);
        Assert.True(p.Matches(), "Schlacke abschlagen ergibt den Barren");
        Assert.True(ItemCatalog.Processes().Any(x => x.Station == ContainerKind.Coffin && x.Output == ItemIds.BlisterSteel), "Handbuch nennt Blasenstahl");
    }

    [Test]
    public static void ClayOilLampAndDoorsFollowVintageStory()
    {
        // Öllampe: aus zwei Klumpen Ton geformt, in der Grube gebrannt, mit Talg gefüllt; leuchtet mit Stärke 11
        var form = Workpieces.Making(ItemIds.RawOilLamp).Single();
        Assert.True(form.Kind == WorkKind.Clay && form.Cost == 2, "Öllampe aus zwei Klumpen Ton");
        Assert.Equal(ItemIds.OilLampEmpty, FireRules.Fired(ItemIds.RawOilLamp), "in der Brenngrube gebrannt");
        Assert.True(FireRules.GroundLayout(ItemIds.RawOilLamp) == (4, 1), "roh am Boden abstellbar (für die Brenngrube)");
        var lamps = Recipes.All.Where(r => r.Output.Id == BlockIds.OilLamp).ToList();
        var lamp = lamps.Single(r => r.Inputs.Contains(ItemIds.Tallow));
        Assert.True(lamp.Inputs.Length == 2 && lamp.Inputs.Contains(ItemIds.OilLampEmpty), "leere Lampe und ein Talg");
        Assert.True(lamps.Count == 2 && lamps.Any(r => r.Inputs.Contains(ItemIds.Beeswax)), "oder mit Bienenwachs (Getränke, Teil 5)");
        Assert.Equal(11, (int)BlockRegistry.Get(BlockIds.OilLamp).LightEmission, "Lichtstärke 11 wie in Vintage Story");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.RawOilLamp).Any(p => p.Station == ContainerKind.ClayForming), "Weg zur Lampe im Nachschlagewerk");

        // Einfache Tür: 3 Stöcke, 2 Stämme und das Beil; eigene Zustände hinten angehängt
        var crude = Recipes.All.Single(r => r.Output.Id == BlockIds.CrudeDoor);
        Assert.True(crude.Tool == ToolKind.Axe && crude.Inputs.Count(i => i == ItemIds.Stick) == 3 && crude.Inputs.Count(i => i == Recipes.AnyLog) == 2,
            "einfache Tür aus 3 Stöcken und 2 Stämmen mit dem Beil");
        for (int i = 0; i < Doors.States; i++)
        {
            ushort id = (ushort)(BlockIds.CrudeDoor + i);
            Assert.True(Doors.IsDoor(id) && Doors.Base(id) == BlockIds.CrudeDoor && BlockRegistry.Get(id).Id == id, $"Zustand {i} der einfachen Tür");
        }
        Assert.True(Doors.Base(BlockIds.IronDoor + 5) == BlockIds.IronDoor && Doors.Base(BlockIds.WoodDoor + 5) == BlockIds.WoodDoor, "alte Türen unverändert");
        Assert.True(!Doors.IsDoor(BlockIds.CrudeDoor + Doors.States), "danach keine Tür mehr");
        Assert.Equal(0.08, Doors.CrudeFallChance, "fällt mit 8 % aus den Angeln");

        // Eisentür aus 6 Eisenplatten, Holztür aus 6 Brettern
        var iron = Recipes.All.Single(r => r.Output.Id == BlockIds.IronDoor);
        Assert.True(iron.Inputs.Length == 6 && iron.Inputs.All(i => i == ItemIds.IronPlate), "Eisentür aus 6 Eisenplatten");
        var wood = Recipes.All.Single(r => r.Output.Id == BlockIds.WoodDoor);
        Assert.True(wood.Inputs.Length == 6 && wood.Inputs.All(i => i == Recipes.AnyBoard), "Holztür aus 6 Brettern");
    }

    [Test]
    public static void BarrelMakesSlakedLimeAndMortar()
    {
        // Fass und Eimer aus dem Raster wie in Vintage Story
        var barrel = Recipes.All.Single(r => r.Output.Id == BlockIds.Barrel);
        Assert.True(barrel.Inputs.Count(i => i == ItemIds.Stick) == 4 && barrel.Inputs.Count(i => i == Recipes.AnyBoard) == 3, "Fass aus 4 Stöcken und 3 Brettern");
        var bucket = Recipes.All.Single(r => r.Output.Id == ItemIds.Bucket);
        Assert.True(bucket.Inputs.Count(i => i == Recipes.AnyBoard) == 5 && bucket.Inputs.Count(i => i == ItemIds.Cordage) == 1, "Eimer aus 5 Brettern und Zwirn");
        Assert.True(Barrels.Liters == 50 && Barrels.BucketLiters == 10, "Fass 50 l, Eimer 10 l");
        Assert.True(!Recipes.All.Any(r => r.Output.Id == ItemIds.Mortar), "Mörtel nicht mehr im Raster");

        // Branntkalk aus 2 Kalk bei 825 °C
        Assert.True(Cooking.Single(ItemIds.Lime) is { Output: ItemIds.Quicklime, MeltPoint: 825 } && Cooking.InputPer(ItemIds.Lime) == 2, "2 Kalk geben 1 Branntkalk");
        Assert.True(Cooking.Single(BlockIds.Limestone).Output == 0, "Kalkstein selbst brennt nicht mehr");

        // Löschkalk: 1 Branntkalk je Liter, nur für die ganze Flüssigkeit
        ItemStack[] Slots(ItemStack input, ItemStack liquid) => [input, ItemStack.Empty, liquid];
        var few = Slots(new ItemStack(ItemIds.Quicklime, 9), new ItemStack(ItemIds.WaterLiquid, 10));
        Assert.True(!Barrels.Mix(few), "9 Branntkalk reichen nicht für 10 l");
        var lime = Slots(new ItemStack(ItemIds.Quicklime, 12), new ItemStack(ItemIds.WaterLiquid, 10));
        Assert.True(Barrels.Mix(lime) && lime[Barrels.LiquidSlot] == new ItemStack(ItemIds.SlakedLime, 10) && lime[Barrels.InputSlot].Count == 2,
            "10 Branntkalk und 10 l Wasser geben 10 l Löschkalk, 2 bleiben");

        // Mörtel: 1 Sand je Liter Löschkalk gibt 4 Mörtel; das Ergebnisfeld begrenzt
        var mortar = Slots(new ItemStack(BlockIds.Sand, 10), new ItemStack(ItemIds.SlakedLime, 4));
        Assert.True(Barrels.Mix(mortar) && mortar[Barrels.OutputSlot] == new ItemStack(ItemIds.Mortar, 16) && mortar[Barrels.InputSlot].Count == 6
                    && mortar[Barrels.LiquidSlot].IsEmpty, "4 Sand und 4 l Löschkalk geben 16 Mörtel");
        var full = Slots(new ItemStack(BlockIds.Sand, 64), new ItemStack(ItemIds.SlakedLime, 24));
        Assert.True(Barrels.Mix(full) && full[Barrels.OutputSlot].Count == 64 && full[Barrels.LiquidSlot].Count == 8, "höchstens ein voller Stapel Mörtel");
        foreach (ushort rock in new[] { BlockIds.Limestone, Rocks.Chalk, Rocks.Marble })
            Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, rock) is { Output: ItemIds.Lime, OutputCount: 3 }, $"{BlockRegistry.Get(rock).Name}: drei Kalk je Block");
        foreach (ushort meal in new[] { ItemIds.Cassava, ItemIds.Sunflower })
            Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, meal) is { Output: var flour, OutputCount: 1 } && Breads.IsFlour(flour), $"{ItemRegistry.Get(meal).Name} zu Mehl");
        Assert.True(!Barrels.Mix(Slots(new ItemStack(BlockIds.Sand, 8), new ItemStack(ItemIds.WaterLiquid, 5))), "Sand in Wasser tut nichts");

        // Eimer am Fass: gießen, voll, fremde Flüssigkeit, schöpfen
        var tank = Slots(ItemStack.Empty, new ItemStack(ItemIds.WaterLiquid, 45));
        Assert.True(Barrels.UseBucket(tank, Barrels.Bucket(ItemIds.WaterLiquid, 10)) is { Id: ItemIds.BucketWater, Data: 5 } && tank[Barrels.LiquidSlot].Count == 50,
            "bis 50 l gießen, 5 l bleiben im Eimer");
        Assert.True(Barrels.UseBucket(tank, Barrels.Bucket(ItemIds.WaterLiquid, 3)) is null, "volles Fass nimmt nichts");
        Assert.True(Barrels.UseBucket(Slots(ItemStack.Empty, new ItemStack(ItemIds.SlakedLime, 4)), Barrels.Bucket(ItemIds.WaterLiquid, 3)) is null, "kein Wasser in Löschkalk");
        var scoop = Slots(ItemStack.Empty, new ItemStack(ItemIds.SlakedLime, 14));
        Assert.True(Barrels.UseBucket(scoop, new ItemStack(ItemIds.Bucket, 1)) is { Id: ItemIds.BucketSlakedLime, Data: 10 } && scoop[Barrels.LiquidSlot].Count == 4,
            "leerer Eimer schöpft 10 l");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Mortar).Any(p => p.Station == ContainerKind.Barrel), "Mörtel im Nachschlagewerk am Fass");
    }

    [Test]
    public static void BucketFillsAtWaterAndBarrelMixes()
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
            server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var water = feet.Offset(2, -1, 0);
            var barrel = feet.Offset(-2, 0, 0);
            server.SetBlockForTest(water, BlockIds.Water);
            server.SetBlockForTest(barrel.Offset(0, -1, 0), BlockIds.Stone);
            server.SetBlockForTest(barrel, BlockIds.Barrel);
            Assert.Eventually(() => a.World.GetBlock(barrel) == BlockIds.Barrel && a.World.GetBlock(water) == BlockIds.Water, Pump, "Wasser und Fass");
            a.SendChat("/gib bucket 1");
            Assert.Eventually(() => SlotOf(ItemIds.Bucket) >= 0, Pump, "Eimer");

            // Am Wasser schöpfen, ins Fass gießen
            a.SelectSlot(SlotOf(ItemIds.Bucket));
            Pump();
            a.UseBlock(water);
            Assert.Eventually(() => a.Inventory.Snapshot().Any(x => x is { Id: ItemIds.BucketWater, Data: 10 }), Pump, "Eimer mit 10 l Wasser");
            a.UseBlock(barrel);
            Assert.Eventually(() => SlotOf(ItemIds.Bucket) >= 0 && server.BarrelForTest(barrel)?.Liquid == new ItemStack(ItemIds.WaterLiquid, 10), Pump, "10 l im Fass, Eimer leer");

            // Branntkalk hinein: Löschkalk; herausschöpfen, wieder hinein; Sand: Mörtel
            server.PutInContainerForTest(barrel, Barrels.InputSlot, new ItemStack(ItemIds.Quicklime, 10));
            Assert.Eventually(() => server.BarrelForTest(barrel) is { Liquid: { Id: ItemIds.SlakedLime, Count: 10 }, Input.IsEmpty: true }, Pump, "Löschkalk");
            a.UseBlock(barrel);
            Assert.Eventually(() => a.Inventory.Snapshot().Any(x => x is { Id: ItemIds.BucketSlakedLime, Data: 10 }) && server.BarrelForTest(barrel)?.Liquid.IsEmpty == true,
                Pump, "Löschkalk im Eimer");
            a.UseBlock(barrel);
            Assert.Eventually(() => server.BarrelForTest(barrel)?.Liquid.Count == 10, Pump, "Löschkalk wieder im Fass");
            server.PutInContainerForTest(barrel, Barrels.InputSlot, new ItemStack(BlockIds.Sand, 4));
            Assert.Eventually(() => server.BarrelForTest(barrel) is { Output: { Id: ItemIds.Mortar, Count: 16 }, Liquid.Count: 6 }, Pump, "16 Mörtel");

        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void CrudeDoorOpensAndSometimesFallsOff()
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
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var spot = feet.Offset(3, 0, 0); // auf eigenem Boden: Über Baum oder Hang gesucht, läge die obere Hälfte außer Reichweite
            server.SetBlocks((spot.Offset(0, -1, 0), BlockIds.Planks), (spot, Doors.Make(BlockIds.CrudeDoor, 0, false, false)), (spot.Offset(0, 1, 0), Doors.Make(BlockIds.CrudeDoor, 0, false, true)));
            Assert.Eventually(() => Doors.IsDoor(a.World.GetBlock(spot.Offset(0, 1, 0))), Pump, "einfache Tür steht");

            // Hält sie, geht sie wie jede Tür auf (beide Hälften)
            server.SetCrudeDoorFallChanceForTest(0);
            a.UseBlock(spot);
            Assert.Eventually(() => Doors.IsOpen(a.World.GetBlock(spot)) && Doors.IsOpen(a.World.GetBlock(spot.Offset(0, 1, 0))), Pump, "Tür offen");

            // Fällt sie aus den Angeln, sind beide Hälften weg und die Tür liegt am Boden
            server.SetCrudeDoorFallChanceForTest(1);
            a.UseBlock(spot.Offset(0, 1, 0));
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && a.World.GetBlock(spot.Offset(0, 1, 0)) == BlockIds.Air, Pump, "Tür aus den Angeln");
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.CrudeDoor) == 1
                                    || a.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == BlockIds.CrudeDoor), Pump, "die Tür liegt da");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
