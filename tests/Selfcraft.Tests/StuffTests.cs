using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Stoffe aus der Natur (<see cref="StuffItems"/>): Seil, Harz, Pech, Rohrkolbenwurzel, Kompost, Leinöl, dazu Steinpilz und Fliegenpilz beim Essen (alle Arten: MushroomTests).</summary>
public static class StuffTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ItemStack Craft(params ItemStack[] cells)
    {
        var grid = new ItemStack[Recipes.GridSize];
        cells.CopyTo(grid, 0);
        return Recipes.Match(grid)?.Output ?? ItemStack.Empty;
    }

    [Test]
    public static void EveryStuffIsAnItemOfItsOwn()
    {
        foreach (ushort id in StuffItems.Ids)
        {
            Assert.True(StuffItems.Is(id) && ItemRegistry.Exists(id) && Modern.GroupOf(id) is null, $"{id}: ein Gegenstand, der zu keiner Gruppe der Moderne zählt");
            Assert.True(BodyIcons.Is(id) && Models.ItemForm(id) is { Count: > 0 }, $"{Name(id)}: ein Körper im Fach und am Boden");
            Assert.True(ItemCatalog.OtherUses(id).Length > 0, $"{Name(id)}: das Lexikon sagt, wofür es gut ist");
            Assert.True(ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any() || ItemCatalog.Source(id).Length > 0, $"{Name(id)}: das Lexikon sagt, woher es kommt");
        }
        Assert.Equal(StuffItems.Ids.Length + 2, StuffItems.Defs().Count(), "jede Nummer genau einmal, dazu das Leinöl im Fass und im Eimer");
        Assert.True(StuffItems.Recipes().All(r => r.Id is >= 3750 and < 3800), "Rezeptnummern im eigenen Bereich");
    }

    // ---------------- Seil ----------------

    [Test]
    public static void RopeIsTwistedFromReedOrVines()
    {
        var reed = new ItemStack(ItemIds.ReedStalk, 2);
        var vine = new ItemStack(ItemIds.VineStrand, 1);
        Assert.Equal(new ItemStack(ItemIds.Rope, 1), Craft(reed, reed, reed), "sechs Schilfhalme");
        Assert.Equal(new ItemStack(ItemIds.Rope, 1), Craft(vine, vine, vine), "drei Lianenstränge");
        Assert.True(Craft(vine, reed, vine).IsEmpty, "gemischt nicht");
        Assert.True(Craft(reed.WithCount(1), reed.WithCount(1), reed.WithCount(1)).IsEmpty, "drei Halme sind zu dünn");
    }

    [Test]
    public static void ACutVineFallsWithAllBelow()
    {
        using var rig = new Rig();
        rig.Build((rig.At(2, 4), BlockIds.Stone), (rig.At(2, 3), BlockIds.Vine), (rig.At(2, 2), BlockIds.Vine), (rig.At(2, 1), BlockIds.Vine), (rig.At(2), BlockIds.Vine));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(rig.At(2, 2));
        Assert.Eventually(() => rig.Block(rig.At(2, 2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air && rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "alles unter dem Schnitt fällt");
        Assert.Equal(BlockIds.Vine, rig.Block(rig.At(2, 3)), "darüber hängt sie weiter");
        Assert.Equal(3, rig.Settled(ItemIds.VineStrand), "je Stück ein Strang");
    }

    // ---------------- Harz ----------------

    [Test]
    public static void OnePineLogInAHundredCarriesResin()
    {
        int resin = 0, all = 0;
        for (int x = 0; x < 60; x++)
        for (int y = 60; y < 90; y++)
        for (int z = 0; z < 60; z++, all++)
        {
            ushort grown = WildStuffs.GrownLog(7, x, y, z, BlockIds.PineLog);
            Assert.True(grown is BlockIds.PineLog or BlockIds.ResinLog, "Kiefer bleibt Kiefer");
            Assert.Equal(grown, WildStuffs.GrownLog(7, x, y, z, BlockIds.PineLog), "dieselbe Stelle gibt immer dasselbe");
            if (grown == BlockIds.ResinLog) resin++;
        }
        Assert.True(resin > all * 0.008 && resin < all * 0.012, $"etwa jeder hundertste ({resin} von {all})");
        foreach (var d in Trees.All.Where(d => d.Kind is not (TreeKind.Pine or TreeKind.Acacia)))
            Assert.True(Enumerable.Range(0, 2000).All(i => WildStuffs.GrownLog(7, i, 70, 0, d.Log) == d.Log), $"{d.Name} trägt kein Harz");
        Assert.True(Enumerable.Range(0, 2000).All(i => WildStuffs.GrownLog(7, i, 70, 0, BlockIds.PineLeaves) == BlockIds.PineLeaves), "Laub auch nicht");
    }

    [Test]
    public static void ResinSitsOnTwoOppositeSidesOfTheTrunk()
    {
        for (int i = 0; i < 40; i++)
        {
            var sides = Enumerable.Range(0, 6).Where(f => WildStuffs.ResinCover(BlockIds.ResinLog, f, i, 70, 3) > 0).ToList();
            Assert.True(sides.SequenceEqual([2, 3]) || sides.SequenceEqual([4, 5]), $"von überall her zu sehen ({string.Join(',', sides)})");
            Assert.True(Enumerable.Range(0, 6).All(f => WildStuffs.ResinCover(BlockIds.PineLog, f, i, 70, 3) == 0), "der gewöhnliche Stamm ist blank");
        }
        Assert.True(Minerals.IsCoverTile(WildStuffs.ResinCover(BlockIds.ResinLog, 2, 1, 1, 1) + WildStuffs.ResinCover(BlockIds.ResinLog, 4, 1, 1, 1)), "liegt auf der Rinde, statt sie auszuschneiden");
        byte[] fresh = TextureAtlas.BuildTileRgba(StuffParts.Tile(StuffParts.ResinBark)), picked = TextureAtlas.BuildTileRgba(StuffParts.Tile(StuffParts.ResinScar));
        double Cover(byte[] tile) => Enumerable.Range(0, tile.Length / 4).Average(i => tile[i * 4 + 3] / 255.0);
        Assert.True(Cover(fresh) is > 0.1 and < 0.4 && Cover(picked) is > 0.03 and < 0.3, $"ein Fleck, keine ganze Fläche ({Cover(fresh):0.00}, {Cover(picked):0.00})");
    }

    [Test]
    public static void APineWithResinFallsLikeAnyOther()
    {
        var root = new BlockPos(16, 100, 16);
        for (int seed = 0; seed < 8; seed++)
        {
            double Coin(int x, int y, int z) => ((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (seed * 7919)) * 2654435761u >> 8) % 1000 / 1000.0;
            var shape = Trees.Shape(TreeKind.Pine, Trees.TrunkHeight(TreeKind.Pine, (ulong)seed), Coin).ToList();
            List<BlockPos> Fell(int every, int cut)
            {
                var w = new ChunkMap();
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                for (int y = 2; y <= 5; y++) w.PutChunk(new Chunk(new ChunkPos(x, y, z)));
                for (int x = 0; x < 33; x++)
                for (int z = 0; z < 33; z++) w.SetBlock(new BlockPos(x, root.Y - 1, z), Soil.Grass(2));
                int k = 0;
                foreach (var b in shape)
                    w.SetBlock(root.Offset(b.Dx, b.Dy, b.Dz), b.Id == BlockIds.PineLog && every > 0 && k++ % every == 0 ? k % 2 == 0 ? BlockIds.ResinLog : BlockIds.ResinLogPicked : b.Id);
                return Trees.Find(w, root.Offset(0, cut, 0));
            }
            foreach (int cut in new[] { 0, 2 })
            {
                var plain = Fell(0, cut).ToHashSet();
                Assert.True(plain.Count > 10, "die Kiefer fällt");
                foreach (int every in new[] { 1, 2, 5 })
                    Assert.True(plain.SetEquals(Fell(every, cut)), $"Kiefer {seed}, Schnitt bei {cut}, jeder {every}. Stamm mit Harz: fällt genauso");
            }
        }
        foreach (ushort id in new[] { BlockIds.ResinLog, BlockIds.ResinLogPicked })
        {
            Assert.True(Trees.IsLog(id) && Trees.DefOf(id)?.Kind == TreeKind.Pine && Trees.Drop(id) == BlockIds.PineLog, "gehört zur Kiefer und gibt gewöhnliches Kiefernholz");
            Assert.True(ItemCatalog.Listed.All(d => d.Id != id), "steht nur in der Welt");
        }
    }

    [Test]
    public static void ResinIsPickedByHandAndComesBack()
    {
        using var rig = new Rig();
        var log = rig.At(2, 1);
        rig.Build((rig.At(2), BlockIds.PineLog), (log, BlockIds.ResinLog), (rig.At(2, 2), BlockIds.PineLog), (rig.At(2, -1), Soil.Dirt(2)));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.UseBlock(rig.At(2));
        Assert.Equal(0, rig.Settled(ItemIds.Resin), "am gewöhnlichen Stamm gibt es nichts");
        rig.Client.UseBlock(log);
        Assert.Eventually(() => rig.Block(log) == BlockIds.ResinLogPicked && rig.Client.Inventory.CountOf(ItemIds.Resin) == 1, rig.Pump, "mit bloßer Hand ein Harz, die Wunde bleibt");
        rig.Client.UseBlock(log);
        Assert.Equal(1, rig.Settled(ItemIds.Resin), "zweimal geht nicht");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(log) is > 166 and <= 168, "nach sieben Tagen");
        rig.Server.SetBlockTimerForTest(log, 0);
        Assert.Eventually(() => rig.Block(log) == BlockIds.ResinLog, rig.Pump, "wieder da", timeoutMs: 5000);
        rig.Client.UseBlock(log);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Resin) == 2, rig.Pump, "und wieder abzusammeln");
        Assert.True(FireRules.FuelSeconds(ItemIds.Resin) == 6 && Heat.FuelTemperature(ItemIds.Resin) == 900, "brennt kurz und heiß");
    }

    // ---------------- Pech ----------------

    [Test]
    public static void ResinAndCharcoalBoilToPitch()
    {
        static Cooking.PotResult Pot(params (ushort Id, int Count)[] slots) => Cooking.Evaluate([.. slots.Select(s => new ItemStack(s.Id, s.Count))], 6);
        var one = Pot((ItemIds.Resin, 2), (ItemIds.Charcoal, 2));
        Assert.True(one is { Meal: null, Cooks: true } && one.Product == new ItemStack(ItemIds.Pitch, 2), $"zwei Harz, zwei Holzkohle, zwei Pech ({one})");
        Assert.True(Pot((ItemIds.Resin, 6), (ItemIds.Charcoal, 6)).Product.Count == 6 && Pot((ItemIds.Resin, 4), (ItemIds.Charcoal, 2), (ItemIds.Charcoal, 2)).Product.Count == 4, "mehr auf einmal, auch über Felder verteilt");
        Assert.True(!Pot((ItemIds.Resin, 2)).Cooks && !Pot((ItemIds.Charcoal, 2)).Cooks && !Pot((ItemIds.Resin, 3), (ItemIds.Charcoal, 3)).Cooks && !Pot((ItemIds.Resin, 4), (ItemIds.Charcoal, 2)).Cooks
            && !Pot((ItemIds.Resin, 2), (ItemIds.Charcoal, 2), (ItemIds.Carrot, 2)).Cooks, "ohne das andere, ungerade, ungleich oder mit Gemüse wird es nichts");
        Assert.True(!Pot((ItemIds.Carrot, 2), (ItemIds.Charcoal, 2)).Cooks && Pot((ItemIds.Carrot, 2), (ItemIds.Turnip, 2)).Cooks, "ein Eintopf bleibt ein Eintopf");
    }

    [Test]
    public static void PitchLiesBesideThePot()
    {
        using var rig = new Rig();
        var fire = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (fire, BlockIds.Campfire));
        rig.Stand();
        rig.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        rig.Server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        rig.Server.LightForTest(fire);
        void Boil(int resin, int pitch)
        {
            rig.Server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Resin, resin));
            rig.Server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.Charcoal, resin));
            Assert.Eventually(() => rig.Server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] == new ItemStack(ItemIds.Pitch, pitch), () =>
            {
                rig.Pump();
                rig.Server.SetFireTemperatureForTest(fire, 300);
                rig.Server.SetProgressForTest(fire, 0.9999);
                Thread.Sleep(50);
            }, $"{pitch} Pech");
        }
        Boil(4, 4);
        var slots = rig.Server.ContainerSlotsForTest(fire);
        Assert.True(slots[ContainerRules.InputSlot].Id == ItemIds.CookingPot && slots[Casting.ContentFirst].IsEmpty && slots[Casting.ContentFirst + 1].IsEmpty, "der Topf steht noch und ist leer");
        Boil(2, 6);
    }

    // ---------------- Rohrkolbenwurzel ----------------

    [Test]
    public static void ACattailLeavesStubbleAndThenItsRoot()
    {
        using var rig = new Rig();
        var plant = rig.At(2);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (plant, BlockIds.Cattail), (rig.At(2, -1, 1), Soil.Dirt(2)), (rig.At(2, 0, 1), BlockIds.Reed));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == BlockIds.CattailCut, rig.Pump, "die Stoppeln bleiben stehen");
        Assert.True(rig.Settled(ItemIds.ReedStalk) == 1 && rig.Total(ItemIds.CattailRoot) == 0, "erst die Halme, noch keine Wurzel");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(plant) is > 166 and <= 168, "treibt nach sieben Tagen wieder aus");
        rig.Server.SetBlockTimerForTest(plant, 0);
        double temp = rig.Server.TemperatureForTest(plant);
        if (temp > WildStuffs.CattailMinTemp) Assert.Eventually(() => rig.Block(plant) == BlockIds.Cattail, rig.Pump, "wieder gewachsen", timeoutMs: 5000);
        else Assert.Eventually(() => rig.Server.BlockTimerHoursLeftForTest(plant) is > 11, rig.Pump, "in der Kälte wartet er");
        if (rig.Block(plant) == BlockIds.Cattail)
        {
            rig.Client.RequestBreak(plant);
            Assert.Eventually(() => rig.Block(plant) == BlockIds.CattailCut, rig.Pump, "noch einmal geschnitten");
        }
        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == BlockIds.Air, rig.Pump, "beim zweiten Mal ist die Pflanze weg");
        Assert.Equal(1, rig.Settled(ItemIds.CattailRoot), "und die Wurzel heraus");
        rig.Client.RequestBreak(rig.At(2, 0, 1));
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == BlockIds.Air, rig.Pump, "Schilf geht wie bisher ganz weg");
    }

    [Test]
    public static void TheScytheLeavesStubbleToo()
    {
        using var rig = new Rig();
        for (int z = -1; z <= 1; z++) rig.Build((rig.At(2, -1, z), Soil.Dirt(2)), (rig.At(2, 0, z), z == 1 ? BlockIds.CattailCut : BlockIds.Cattail));
        rig.Hold(Metals.Scythe(Metal.Iron), 1);
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.CattailCut && rig.Block(rig.At(2, 0, -1)) == BlockIds.CattailCut, rig.Pump, "der ganze Schwung wird zu Stoppeln");
        Assert.True(rig.Settled(ItemIds.CattailRoot) == 0 && rig.Block(rig.At(2, 0, 1)) == BlockIds.CattailCut, "was schon Stoppel ist, bleibt stehen");
    }

    [Test]
    public static void TheRightButtonPicksUpLooseThings()
    {
        using var rig = new Rig();
        var stone = rig.At(2);
        var stick = rig.At(2, 0, 1);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (rig.At(2, -1, 1), Soil.Dirt(2)), (stone, BlockIds.LooseStones), (stick, BlockIds.LooseSticks));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.UseBlock(stone);
        Assert.Eventually(() => rig.Block(stone) == BlockIds.Air, rig.Pump, "der Stein ist aufgehoben");
        Assert.Equal(1, rig.Settled(ItemIds.StoneChunk), "und liegt im Inventar");
        rig.Client.UseBlock(stick, sneak: true);
        rig.Client.UseBlock(stick);
        Assert.Eventually(() => rig.Block(stick) == BlockIds.Air, rig.Pump, "der Stock auch");
        Assert.Equal(1, rig.Settled(ItemIds.Stick), "einer, auch nach dem Klick beim Schleichen");
    }

    [Test]
    public static void FlowersStayWhereGrassGivesWayToABlock()
    {
        using var rig = new Rig();
        var flower = rig.At(2);
        var grass = rig.At(2, 0, 1);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (rig.At(2, -1, 1), Soil.Dirt(2)), (flower, BlockIds.Flower0), (grass, BlockIds.TallGrass));
        rig.Hold(BlockIds.Planks, 2);
        rig.Client.RequestPlace(flower);
        rig.Place(grass, -1, BlockIds.Planks, "im hohen Gras steht der Block");
        Assert.True(rig.Block(flower) == BlockIds.Flower0 && rig.Settled(BlockIds.Planks) == 1, "die Blume bleibt stehen, ein Brett ist übrig");
    }

    [Test]
    public static void TheRootIsEmergencyFood()
    {
        Assert.True(Cooking.Single(ItemIds.CattailRoot) == (ItemIds.CookedCattailRoot, 150, 30), "gart wie Fleisch, eins zu eins");
        Assert.True(ItemRegistry.Get(ItemIds.CattailRoot).Food is null && ItemRegistry.Get(ItemIds.CookedCattailRoot).Food is { Satiety: 100, Group: FoodGroup.Vegetable }, "nur gegart essbar, zählt als Gemüse");
        Assert.True(!Farming.IsPerishable(ItemIds.CattailRoot) && Farming.Perish(ItemIds.CookedCattailRoot) == (48, 18, 0.5), "roh hält sie sich, gegart knapp drei Tage");
        foreach (ushort cut in new[] { BlockIds.CattailCut, BlockIds.CattailCutInWater })
        {
            Assert.True(BlockIds.IsReed(cut) && BlockRegistry.Get(cut) is { Solid: false, NeedsSupport: true }, "steht wie die Pflanze");
            Assert.True(WildStuffs.CutTo(WildStuffs.GrownFrom(cut)) == cut, "hin und zurück am selben Ort");
            for (int v = 0; v < Models.CutCattailVariants; v++)
            {
                var boxes = Models.CutCattail(cut, v);
                Assert.True(boxes.Count is > 5 and <= 40 && boxes.Min(b => b.Y0) == (cut == BlockIds.CattailCut ? 0 : -16) && boxes.Max(b => b.Y1) is > 0.5f and < 7, $"Stoppeln {v}: kurz und auf dem Grund");
            }
        }
        Assert.Equal(0, WildStuffs.CutTo(BlockIds.Reed), "Schilf lässt keine Stoppeln");
    }

    // ---------------- Kompost ----------------

    [Test]
    public static void RotTurnsToCompostInADryBarrel()
    {
        static ItemStack S(ushort id, int count = 1) => new(id, count);
        Assert.Equal((BrewStand.Runs, 16, 0), Barrels.StandOf([S(ItemIds.Rot, 64), default, default, default]), "64 Verdorbenes geben 16");
        Assert.Equal((BrewStand.NeedsItems, 0, 1), Barrels.StandOf([S(ItemIds.Rot, 3), default, default, default]), "drei sind zu wenig");
        Assert.Equal(BrewStand.NeedsDry, Barrels.StandOf([S(ItemIds.Rot, 64), default, S(ItemIds.WaterLiquid, 5), default]).Stand, "im Wasser verfault es nur");
        Assert.True(Nutrients.Apply(new SoilNutrients(0, 0, 0), ItemIds.Compost) == new SoilNutrients(40, 8, 8), "N 40 P 8 K 8");
        Assert.True(Recipes.All.First(r => r.Id == 17) is { Output: { Id: ItemIds.Fertilizer, Count: 2 }, Inputs.Length: 4 }, "der gemischte Dünger bleibt, wie er war");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Compost).Any(p => p.Verb == "kompostieren" && p.Input == ItemIds.Rot), "steht im Lexikon");

        using var rig = new Rig();
        var barrel = rig.At(2);
        var field = rig.At(1, -1, 1);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (barrel, BlockIds.Barrel), (field, Soil.Farmland(Soil.DefaultTier)));
        rig.Stand();
        rig.Server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.Rot, 64));
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel)?.Input.Count == 64, rig.Pump, "das Verdorbene liegt darin");
        BrewingTests.Ripen(rig.Server, barrel, StuffItems.CompostHours - 48, rig.Pump);
        Assert.True(rig.Server.BarrelForTest(barrel) is { Input.Count: 64, Output.IsEmpty: true }, "nach 18 Tagen noch nicht");
        rig.Server.PassDaysForTest(2.1);
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel) is { Input.IsEmpty: true, Output: { Id: ItemIds.Compost, Count: 16 } }, rig.Pump, "nach 20 Tagen 16 Kompost");

        rig.Hold(ItemIds.Compost, 1);
        rig.Client.UseBlock(field);
        Assert.Eventually(() => rig.Server.SoilDetailsAt(field) is { Pending.N: > 35 } && rig.Client.Inventory[0].IsEmpty, rig.Pump, "der Acker nimmt ihn an");
    }

    // ---------------- Leinöl ----------------

    [Test]
    public static void LinseedIsPressedToLampOil()
    {
        Assert.Equal(2, Drinks.CanPress(new ItemStack(ItemIds.FlaxGrain, Drinks.PressFruit), new ItemStack(ItemIds.Bucket, 1)), "ein voller Korb gibt zwei Liter");
        Assert.Equal(0, Drinks.CanPress(new ItemStack(ItemIds.FlaxGrain, 14), new ItemStack(ItemIds.Bucket, 1)), "vierzehn sind zu wenig");
        Assert.Equal(0, Drinks.CanPress(new ItemStack(ItemIds.FlaxGrain, 40), Barrels.Bucket(ItemIds.GrapeJuiceLiquid, 2)), "nicht in den Traubensaft");
        Assert.True(Barrels.Bucket(ItemIds.LinseedOil, 3) is { Id: ItemIds.BucketLinseedOil, Data: 3 } && Barrels.LiquidName(ItemIds.LinseedOil) == "Leinöl", "Eimer und Name");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == ItemIds.BucketLinseedOil) && ItemCatalog.Listed.All(d => d.Id != ItemIds.LinseedOil), "im Lexikon steht der Eimer");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.BucketLinseedOil).Any(p => p.Input == ItemIds.FlaxGrain) && ItemCatalog.ProcessesFor(BlockIds.OilLamp).Any(p => p.Input == ItemIds.BucketLinseedOil && p.Verb == "füllen"), "Pressen und Füllen auch");

        using var rig = new Rig();
        BlockPos press = rig.At(2), barrel = rig.At(1, 0, 1);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(1, -1, 1), BlockIds.Stone), (press, BlockIds.FruitPress), (barrel, BlockIds.Barrel));
        rig.Hold(ItemIds.FlaxGrain, 40);
        rig.Client.UseBlock(press);
        Assert.Eventually(() => rig.Server.PressForTest(press)?.Fruit is { Id: ItemIds.FlaxGrain, Count: Drinks.PressFruit }, rig.Pump, "die Leinsamen liegen im Korb");
        rig.Hold(ItemIds.Bucket, 1);
        rig.Client.UseBlock(press);
        Assert.Eventually(() => rig.Server.PressForTest(press)?.Bucket.Id == ItemIds.Bucket, rig.Pump, "der Eimer steht darunter");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Server.PressForTest(press) is { Bucket: { Id: ItemIds.BucketLinseedOil, Data: 2 }, Fruit.Count: Drinks.PressFruit - 2 * StuffItems.GrainPerLiter },
            () => { rig.Client.Grind(press); Thread.Sleep(80); rig.Pump(); }, "gedreht: zwei Liter Öl, der Rest bleibt", 40_000);

        // Eine Lampe an der Presse, eine am Fass
        rig.Hold(ItemIds.OilLampEmpty, 3);
        rig.Client.UseBlock(press);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.OilLamp) == 1 && rig.Client.Inventory.CountOf(ItemIds.OilLampEmpty) == 2, rig.Pump, "eine Lampe gefüllt");
        Assert.True(rig.Server.PressForTest(press)?.Bucket is { Id: ItemIds.BucketLinseedOil, Data: 1 }, "ein Liter ist weg");
        rig.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.LinseedOil, 1));
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel)?.Liquid.Id == ItemIds.LinseedOil, rig.Pump, "Öl im Fass");
        rig.Client.UseBlock(barrel);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.OilLamp) == 2 && rig.Server.BarrelForTest(barrel) is { Liquid.IsEmpty: true }, rig.Pump, "der letzte Liter aus dem Fass füllt die zweite");
        rig.Client.UseBlock(barrel);
        Assert.Equal(1, rig.Settled(ItemIds.OilLampEmpty), "am leeren Fass bleibt sie leer");
    }

    // ---------------- Pilze ----------------

    [Test]
    public static void ThePorcinoIsFoodAndGoesIntoThePot()
    {
        ushort shroom = StuffItems.Porcino;
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == shroom) && ItemRegistry.Get(shroom).Food is { Satiety: 80, Group: FoodGroup.Vegetable }, "ein Lebensmittel, das im Lexikon steht");
        Assert.True(Farming.Perish(shroom) == (432, 72, 1), "hält fast drei Wochen");
        static ItemStack S(ushort id, int count = 2) => new(id, count);
        var water = Barrels.Bucket(ItemIds.WaterLiquid, 6);
        Assert.True(Cooking.Evaluate([S(shroom), water]) is { Meal: MealKind.Soup, Servings: 2 }, "Pilzsuppe");
        var stew = Cooking.Evaluate([S(shroom), S(shroom), S(ItemIds.Carrot)]);
        Assert.True(stew is { Meal: MealKind.VegetableStew, Servings: 2 }, "Eintopf mit Pilzen");
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 8000, stew.Mix);
        using var table = ShroomLore.Enter(ShroomLoreTests.AsInTable);
        Assert.True(Cooking.DishName(bowl).Contains("Steinpilz") && Cooking.NourishmentOf(bowl).Satiety == 2 * StuffItems.MushroomInPot + 150, Cooking.DishName(bowl));
        Assert.True(Cooking.Shrooms(bowl).Count() == 2 && Cooking.Shrooms(bowl).All(m => m.Id == shroom), "beide Pilze stecken in der Portion");
    }

    [Test]
    public static void MushroomsStandInTheGrassAsBodies()
    {
        foreach (ushort id in new[] { StuffItems.Porcino, StuffItems.FlyAgaric })
        {
            var shapes = new HashSet<string>();
            for (int v = 0; v < Models.MushroomPatches; v++)
            {
                var boxes = Models.MushroomPatch(id, v);
                Assert.True(boxes.Count is >= 9 and <= 60, $"{Name(id)} {v}: ein Körper, aber sparsam ({boxes.Count} Quader)");
                Assert.True(boxes.All(b => b.X0 >= 0 && b.Z0 >= 0 && b.X1 <= 16 && b.Z1 <= 16 && b.Y0 >= -0.5f && b.Y1 <= 12), $"{Name(id)} {v}: bleibt in seinem Block");
                shapes.Add(string.Join(";", boxes.Select(b => $"{b.X0:0.0} {b.Y1:0.0}")));
            }
            Assert.Equal(Models.MushroomPatches, shapes.Count, $"{Name(id)}: jede Gruppe steht anders");

            var map = new ChunkMap();
            for (int x = -1; x <= 1; x++)
            for (int y = 2; y <= 4; y++)
            for (int z = -1; z <= 1; z++) map.PutChunk(new Chunk(new ChunkPos(x, y, z)));
            map.SetBlock(new BlockPos(5, 100, 5), id);
            var mesh = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            Assert.True(mesh.VertexCount > 0 && mesh.Layers.All(l => (int)l != BlockRegistry.Get(id).TileSide), $"{Name(id)}: keine gekreuzten Bilder mehr");
        }
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Pitch).All(p => p.Verb == "kochen"), "Pech wird gekocht, nicht gebraten");
    }

    [Test]
    public static void PoisonWorksOverTenSeconds()
    {
        const float harm = 6.5f; // so viel wie der Fliegenpilz der Vorlage
        var v = new Vitals(new WorldSettings());
        float full = v.Health;
        v.ApplyPoison(harm, Mushrooms.EffectSeconds);
        var hurt = new List<(float Amount, DamageCause Cause)>();
        var calm = new VitalsInput(0, false, 20);
        for (int i = 0; i < 20 * 5; i++) v.Tick(0.05, calm, hurt);
        Assert.True(v.Health < full - 2 && v.Health > full - 4.5f, $"nach fünf Sekunden die Hälfte ({v.Health} von {full})");
        for (int i = 0; i < 20 * 8; i++) v.Tick(0.05, calm, hurt);
        Assert.True(hurt.Count == 10 && hurt.All(h => h.Cause == DamageCause.Poison) && Math.Abs(hurt.Sum(h => h.Amount) - 6.5) < 0.01, $"zehn Stiche, zusammen 6,5 ({hurt.Count}, {hurt.Sum(h => h.Amount)})");
        Assert.True(v.PoisonPool == 0, "dann ist es vorbei");

        // Zwei Pilze auf einmal bringen einen Angeschlagenen um
        var weak = new Vitals(new WorldSettings()) { Health = 8 };
        weak.ApplyPoison(harm, 10);
        weak.ApplyPoison(harm, 10);
        hurt.Clear();
        for (int i = 0; i < 20 * 12; i++) weak.Tick(0.05, calm, hurt);
        Assert.True(weak.IsDead && Vitals.CauseText(hurt[^1].Cause).Contains("Pilz"), "tot, und das Spiel sagt woran");
        weak.Respawn();
        Assert.True(!weak.IsDead && weak.PoisonPool == 0, "nach dem Aufwachen ist das Gift weg");
    }

    [Test]
    public static void ToadstoolsHurtRawAndCooked()
    {
        using var rig = new Rig();
        rig.Build((rig.At(2, -1), Soil.Grass(Soil.DefaultTier)), (rig.At(2), StuffItems.FlyAgaric), (rig.At(3, -1), Soil.Grass(Soil.DefaultTier)), (rig.At(3), StuffItems.Porcino));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        foreach (int x in new[] { 2, 3 }) rig.Client.RequestBreak(rig.At(x));
        Assert.Eventually(() => rig.Total(StuffItems.FlyAgaric) == 1 && rig.Total(StuffItems.Porcino) == 1, rig.Pump, "beide gepflückt, je einer");

        // Welche Art harmlos ist und welche nimmt und berauscht, ist in jeder Welt anders
        var truth = rig.Server.ShroomsForTest;
        ushort good = Mushrooms.All.First(m => truth.Effect(m) == new ShroomEffect(0, 0)).Id, bad = Mushrooms.All.First(m => truth.Effect(m) == new ShroomEffect(6.5f, 0.4f)).Id;
        float Life() => rig.Client.Stats?.Health ?? -1;
        rig.Hold(good, 1);
        rig.Server.SetSatietyForTest("Anna", 500);
        rig.Client.Eat();
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty && rig.Server.SatietyForTest("Anna") > 560, rig.Pump, "der harmlose macht satt");
        float before = Life();
        Assert.True((rig.Client.Stats?.Drunk ?? 0) < 0.01f, "und sonst nichts");

        rig.Hold(bad, 1);
        Assert.Eventually(() => { rig.Client.Eat(); return rig.Client.Inventory[0].IsEmpty; }, rig.Pump, "der giftige geht genauso hinunter");
        Assert.Eventually(() => rig.Client.Stats is { Drunk: > 0.3f } && Life() < before - 1, rig.Pump, "er steigt zu Kopf und tut weh", timeoutMs: 8000);

        // Im Eintopf wirkt er mit jedem Bissen
        int mix = Cooking.Mix([bad, bad, ItemIds.Carrot]);
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 8000, mix);
        Assert.True(Cooking.Effect(bowl, truth) is var both && Math.Abs(both.Harm - 13) < 0.01 && Math.Abs(both.High - 0.8) < 0.01, "zwei je Portion");
        var (_, half) = Cooking.EatFrom(bowl, Cooking.NourishmentOf(bowl).Satiety / 2);
        Assert.True(Math.Abs(Cooking.ShareEaten(bowl, half) - 0.5f) < 0.05f && Math.Abs(Cooking.ShareEaten(half, Cooking.EatFrom(half, 1500).Bowl) - 0.5f) < 0.05f, "das Gift verteilt sich auf die Bissen");
    }
}
