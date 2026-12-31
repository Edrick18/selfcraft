using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Getränke: Weinrebe, Obstpresse, Tonbecher und Säfte (Teil 1), Gärung, Wein und Rausch (Teil 2), Keimkorn, Malz und Bier (Teil 3), Destille und Wodka (Teil 4), Bienen, Honig und Met (Teil 5).</summary>
public static class DrinkTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    [Test]
    public static void PressNumbersAndLiquids()
    {
        var bucket = S(ItemIds.Bucket);
        Assert.Equal(10, Drinks.CanPress(S(ItemIds.Grapes, Drinks.PressFruit), bucket), "voller Korb, voller Eimer");
        Assert.Equal(5, Drinks.CanPress(S(ItemIds.Berries, 16), bucket), "sechzehn Früchte geben fünf Liter");
        Assert.Equal(3, Drinks.CanPress(S(ItemIds.Berries, 11), bucket), "nur ganze Liter");
        Assert.Equal(0, Drinks.CanPress(S(ItemIds.Grapes, 3), bucket), "zu wenig");
        Assert.True(Drinks.ByFruit(ItemIds.Grapes) is { } grape && grape.FruitFor(10) == 32 && Enumerable.Range(1, 40).All(n => grape.FruitFor(grape.LitersFrom(n)) <= n), "nie mehr verbraucht, als da ist");
        Assert.Equal(0, Drinks.CanPress(S(ItemIds.Grapes, 40), ItemStack.Empty), "ohne Eimer");
        var half = Barrels.Bucket(ItemIds.GrapeJuiceLiquid, 6);
        Assert.Equal(4, Drinks.CanPress(S(ItemIds.Grapes, 40), half), "nur bis der Eimer voll ist");
        Assert.Equal(0, Drinks.CanPress(S(ItemIds.Berries, 40), half), "Säfte mischen sich nicht");
        Assert.Equal(0, Drinks.CanPress(S(ItemIds.Grapes, 40), Barrels.Bucket(ItemIds.WaterLiquid, 3)), "nicht in Wasser pressen");

        foreach (var d in Drinks.All.Where(d => d.Fruit != 0 && d.Cup != 0))
        {
            var full = Barrels.Bucket(d.Liquid, 7);
            Assert.True(full.Id == d.Bucket && Barrels.LiquidIn(full.Id) == d.Liquid && Barrels.LitersIn(full) == 7, d.Name + ": Eimer");
            Assert.True(Barrels.IsLiquid(d.Liquid) && Barrels.IsBucket(d.Bucket) && Barrels.LiquidName(d.Liquid) == d.Name, d.Name + ": Flüssigkeit");
            var cup = ItemRegistry.Get(d.Cup);
            Assert.True(cup.Food is { Satiety: Drinks.CupSatiety, Group: FoodGroup.Fruit }, d.Name + ": Becher ist trinkbar");
            Assert.True(Farming.IsPerishable(d.Cup), d.Name + ": Saft verdirbt im Becher");
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == d.Cup) && !ItemCatalog.Listed.Any(x => x.Id == d.Liquid || x.Id == d.Bucket), d.Name + ": im Nachschlagewerk");
            Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.FruitPress && p.Input == d.Fruit && p.Output == d.Cup), d.Name + ": Weg im Buch");
        }
        Assert.True(ItemCatalog.Listed.Any(x => x.Id == BlockIds.GrapeVine) && ItemCatalog.Listed.Any(x => x.Id == BlockIds.FruitPress), "Rebe und Presse");
        Assert.True(!ItemCatalog.Listed.Any(x => x.Id is BlockIds.GrapeVineRipe or BlockIds.FruitPressHalf or BlockIds.FruitPressDown), "Zustände nicht");
        Assert.Equal(BlockIds.FruitPress, BlockRegistry.Get(BlockIds.FruitPressDown + 2).Drop, "abgebaut gibt jede Stellung die Presse");
        Assert.True(BlockDrops.Roll(BlockIds.GrapeVineRipe, null, new Random(1)).Any(x => x.Id == BlockIds.GrapeVine), "die Rebe kann man versetzen");

        // Tonbecher: formen und brennen wie die Schüssel
        Assert.True(Workpieces.All.Any(r => r.Output.Id == ItemIds.RawCup), "Vorlage zum Formen");
        Assert.Equal(ItemIds.Cup, FireRules.Fired(ItemIds.RawCup), "gebrannt");
    }

    [Test]
    public static void WineNumbersAndSobering()
    {
        Assert.Equal(7.0, Drinks.WineHours / 24, "Vintage Story: Obstwein sieben Tage");
        var wines = Drinks.All.Where(d => d.Alcohol > 0 && !d.Distilled && d.Liquid is not (ItemIds.BeerLiquid or ItemIds.MeadLiquid)).ToList();
        Assert.Equal(12 + Core.Content.GrainBrews.Count, wines.Count, "je Saft ein Wein, je Mehl ein Bier");
        foreach (var juice in Drinks.All.Where(d => d.Fruit != 0 && d.Cup != 0))
        {
            var wine = Drinks.ByLiquid(juice.Ferments)!;
            Assert.True(wine is { Fruit: 0, Ferments: 0, Alcohol: > 0 }, juice.Name + ": wird zu Wein");
            var full = Barrels.Bucket(wine.Liquid, 4);
            Assert.True(full.Id == wine.Bucket && Barrels.LiquidIn(full.Id) == wine.Liquid && Barrels.LiquidName(wine.Liquid) == wine.Name, wine.Name + ": Eimer");
            Assert.True(ItemRegistry.Get(wine.Cup).Food is { Satiety: Drinks.FermentedSatiety } && Farming.ShelfLifeDays(wine.Cup) == 142, wine.Name + ": hält 142 Tage");
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == wine.Cup) && !ItemCatalog.Listed.Any(x => x.Id == wine.Liquid || x.Id == wine.Bucket), wine.Name + ": im Nachschlagewerk");
            Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Barrel && p.Output == wine.Cup), wine.Name + ": Weg im Buch");
        }
        Assert.True(Drinks.ByFruit(0) is null, "leere Hand ist keine Frucht");

        // der Rausch verfliegt von selbst, ohne Schaden; Wiederbeleben macht nüchtern
        var v = new Vitals(new WorldSettings()) { Drunk = Drinks.FermentedAlcohol };
        var damage = new List<(float Amount, DamageCause Cause)>();
        for (int i = 0; i < 60; i++) v.Tick(1, new VitalsInput(0, false, 20), damage);
        Assert.True(v.Drunk is > 0.12f and < 0.13f && damage.Count == 0, $"nach einer Minute halb nüchtern ({v.Drunk})");
        for (int i = 0; i < 70; i++) v.Tick(1, new VitalsInput(0, false, 20), damage);
        Assert.Equal(0f, v.Drunk, "nach gut zwei Minuten nüchtern");
        v.Drunk = 1;
        v.Respawn();
        Assert.Equal(0f, v.Drunk, "wiederbelebt: nüchtern");
    }

    [Test]
    public static void JuiceTurnsIntoWineAndGoesToTheHead()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var one = feet.Offset(2, 0, 0);
            var two = feet.Offset(-2, 0, 0);
            server.SetBlocks((one.Offset(0, -1, 0), BlockIds.Stone), (one, BlockIds.Barrel), (two.Offset(0, -1, 0), BlockIds.Stone), (two, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(one) == BlockIds.Barrel && a.World.GetBlock(two) == BlockIds.Barrel, Pump, "Fässer");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
            }
            ItemStack Tank(BlockPos p) => server.BarrelForTest(p)!.Value.Liquid;
            void Pour(BlockPos p, int before)
            {
                Hold(Barrels.Bucket(ItemIds.GrapeJuiceLiquid, 10));
                a.UseBlock(p, false);
                Assert.Eventually(() => Tank(p).Count == before + 10, Pump, "gegossen");
                Thread.Sleep(200); // ein paar Takte, damit die Gärung beginnt
            }
            void Still(BlockPos p, double days, string what)
            {
                server.PassDaysForTest(days);
                Thread.Sleep(250);
                Pump();
                Assert.Equal(ItemIds.GrapeJuiceLiquid, Tank(p).Id, what);
            }

            // sieben Tage, dann ist es Wein
            Pour(one, 0);
            Still(one, 6.9, "nach knapp sieben Tagen noch Saft");
            server.PassDaysForTest(0.2);
            Assert.Eventually(() => Tank(one) is { Id: ItemIds.GrapeWineLiquid, Count: 10 }, Pump, "Wein");

            // frischer Saft dazu verlängert: 10 l nach 6 Tagen und 10 l neue zählen wie 3 Tage
            Pour(two, 0);
            Still(two, 6, "noch Saft");
            Pour(two, 10);
            Still(two, 3.8, "erst 6,8 Tage im Mittel");
            server.PassDaysForTest(0.4);
            Assert.Eventually(() => Tank(two) is { Id: ItemIds.GrapeWineLiquid, Count: 20 }, Pump, "alles Wein");

            // schöpfen und trinken: auch satt, und es steigt zu Kopf
            Hold(S(ItemIds.Cup));
            a.UseBlock(one, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupGrapeWine) == 1 && Tank(one).Count == 9, Pump, "ein Becher Wein");
            a.SendChat("/satt 1500");
            Hold(S(ItemIds.CupGrapeWine));
            Assert.Eventually(() => a.Stats is { Satiety: > 1400, Drunk: 0 }, Pump, "satt und nüchtern");
            a.Eat();
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Cup) == 1 && a.Inventory.CountOf(ItemIds.CupGrapeWine) == 0
                                    && a.Stats is { Drunk: > 0.2f and <= 0.25f }, Pump, "angeheitert");
            for (int i = 0; i < 4; i++)
            {
                Hold(S(ItemIds.CupGrapeWine));
                Thread.Sleep(900); // die Essenspause
                a.Eat();
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupGrapeWine) == 0, Pump, "noch einer");
            }
            Assert.Eventually(() => a.Stats is { Drunk: > 0.95f and <= 1f }, Pump, "mehr geht nicht");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void MaltNumbers()
    {
        foreach (var grain in Drinks.Grains)
            Assert.True(Barrels.For(ItemIds.WaterLiquid, grain) is { OutItem: ItemIds.SoakedGrain, ItemsPerLiter: 4, OutPerLiter: 4 }, ItemRegistry.Get(grain).Name + " keimt im Fass");

        // Würze nur, wenn das Malz für die ganze Flüssigkeit reicht
        ItemStack[] barrel = [S(ItemIds.Malt, 9), ItemStack.Empty, S(ItemIds.WaterLiquid, 10)];
        Assert.True(!Barrels.Convert(barrel), "neun Malz reichen nicht für zehn Liter");
        barrel[Barrels.InputSlot] = S(ItemIds.Malt, 12);
        Assert.True(!Barrels.Mix(barrel), "Maischen braucht Zeit");
        Assert.True(Barrels.Convert(barrel) && barrel[Barrels.LiquidSlot] is { Id: ItemIds.WortLiquid, Count: 10 } && barrel[Barrels.InputSlot].Count == 2, "Würze");

        Assert.True(Drinks.ByLiquid(ItemIds.WortLiquid) is { Cup: 0, Per: 5, Hours: 336, Ferments: ItemIds.BeerLiquid }, "Würze: 14 Tage, 5 zu 1");
        Assert.True(Drinks.ByLiquid(ItemIds.BeerLiquid) is { Cup: ItemIds.CupBeer, Alcohol: > 0 }, "Bier steigt zu Kopf");
        Assert.True(ItemRegistry.Get(ItemIds.CupBeer).Food is { Satiety: Drinks.FermentedSatiety, Group: FoodGroup.Grain }, "Bier zählt als Getreide");
        Assert.True(Drinks.ByCup(0) is null, "nichts ist kein Becher");

        Assert.True(Baking.IsRaw(ItemIds.SoakedGrain) && Baking.Fits(ItemIds.Malt), "Keimkorn darrt im Ofen");
        Assert.Equal(16, ContainerRules.SlotLimit(ContainerKind.Oven, ItemIds.SoakedGrain, Baking.FirstSlot), "ein Schub je Platz");
        Assert.Equal(1, ContainerRules.SlotLimit(ContainerKind.Oven, ItemIds.Dough, Baking.FirstSlot), "Teig wie bisher einzeln");

        foreach (ushort id in new[] { ItemIds.SoakedGrain, ItemIds.Malt, ItemIds.CupBeer })
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == id), ItemRegistry.Get(id).Name + " steht im Nachschlagewerk");
        Assert.True(!ItemCatalog.Listed.Any(x => x.Id is ItemIds.WortLiquid or ItemIds.BeerLiquid or ItemIds.BucketWort or ItemIds.BucketBeer), "Flüssigkeiten nicht");
        Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Oven && p.Input == ItemIds.SoakedGrain && p.Output == ItemIds.Malt), "Darren im Buch");
        Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Barrel && p.Output == ItemIds.CupBeer), "Bier im Buch");
    }

    [Test]
    public static void FromGrainToBeer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var barrel = feet.Offset(2, 0, 0);
            var oven = feet.Offset(-2, 0, 0);
            server.SetBlocks((barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel), (oven.Offset(0, -1, 0), BlockIds.Stone), (oven, BlockIds.ClayOven));
            Assert.Eventually(() => a.World.GetBlock(barrel) == BlockIds.Barrel && a.World.GetBlock(oven) == BlockIds.ClayOven, Pump, "Fass und Ofen");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
            }
            (ItemStack Input, ItemStack Output, ItemStack Liquid) Barrel() => server.BarrelForTest(barrel)!.Value;

            // Körner im Wasser keimen lassen: 1 l je vier
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 10));
            a.UseBlock(barrel, false);
            Assert.Eventually(() => Barrel().Liquid.Count == 10, Pump, "Wasser im Fass");
            server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.Rye, 8));
            Thread.Sleep(250);
            Assert.True(Barrel() is { Input.Count: 8, Output.IsEmpty: true, Liquid.Count: 10 }, "Keimen dauert, verbraucht ist noch nichts");
            server.PassDaysForTest(Barrels.SproutHours / 24 + 0.01);
            Assert.Eventually(() => Barrel() is { Output: { Id: ItemIds.SoakedGrain, Count: 8 }, Liquid.Count: 8 }, Pump, "Keimkorn");

            // im Ofen darren: ein Schub von höchstens 16 je Platz
            Hold(S(ItemIds.SoakedGrain, 20));
            a.UseBlock(oven, true);
            Assert.Eventually(() => a.Inventory[0].Count == 4 && server.ContainerSlotsForTest(oven)[Baking.FirstSlot].Count == 16, Pump, "eingeschoben");
            server.HeatOvenForTest(oven);
            Assert.Eventually(() => server.ContainerSlotsForTest(oven)[Baking.FirstSlot] is { Id: ItemIds.Malt, Count: 16 }, Pump, "Malz", 30000);

            // Würze ansetzen und 14 Tage warten
            server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.Malt, 8));
            Thread.Sleep(250);
            server.PassDaysForTest(Barrels.MashHours / 24 + 0.01);
            Assert.Eventually(() => Barrel() is { Liquid: { Id: ItemIds.WortLiquid, Count: 8 } }, Pump, "Würze");
            Hold(S(ItemIds.Cup));
            a.UseBlock(barrel, false);
            Thread.Sleep(200);
            Assert.True(Barrel().Liquid.Count == 8 && a.Inventory[0].Id == ItemIds.Cup, "Würze trinkt man nicht");
            server.PassDaysForTest(13.9);
            Thread.Sleep(250);
            Assert.Equal(ItemIds.WortLiquid, Barrel().Liquid.Id, "noch Würze");
            server.PassDaysForTest(0.2);
            Assert.Eventually(() => Barrel().Liquid is { Id: ItemIds.BeerLiquid, Count: 1 }, Pump, "aus acht Litern Würze ein Liter Bier");

            // schöpfen und trinken
            a.UseBlock(barrel, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupBeer) == 1 && Barrel().Liquid.IsEmpty, Pump, "ein Becher Bier");
            a.SendChat("/satt 100");
            Hold(S(ItemIds.CupBeer));
            Assert.Eventually(() => a.Stats is { Satiety: < 110 }, Pump, "hungrig");
            a.Eat();
            Assert.Eventually(() => a.Stats is { Satiety: > 170, Drunk: > 0.2f } && a.Inventory.CountOf(ItemIds.Cup) == 1, Pump, "Bier getrunken");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void StillNumbers()
    {
        Assert.Equal(10, Distilling.LitersToNext(0, true), "mit Kühlwasser 10 zu 1");
        Assert.Equal(20, Distilling.LitersToNext(0, false), "ohne die Hälfte");
        Assert.Equal(6, Distilling.LitersToNext(4, true), "angefangen");
        Assert.Equal(12, Distilling.LitersToNext(4, false), "angefangen ohne Wasser");

        var vodka = Drinks.ByCup(ItemIds.CupVodka)!;
        Assert.True(vodka is { Distilled: true, Fruit: 0, Ferments: 0 } && vodka.Alcohol > Drinks.FermentedAlcohol, "Wodka ist gebrannt und stärker");
        Assert.True(!Farming.IsPerishable(ItemIds.CupVodka), "verdirbt nicht");
        Assert.True(!ItemRegistry.Describe(S(ItemIds.CupVodka), 0).Contains("Getreide"), "nährt nicht");
        var full = Barrels.Bucket(ItemIds.VodkaLiquid, 3);
        Assert.True(full.Id == ItemIds.BucketVodka && Barrels.LiquidIn(full.Id) == ItemIds.VodkaLiquid, "im Eimer");

        Assert.True(ItemCatalog.Listed.Any(x => x.Id == BlockIds.Still) && ItemCatalog.Listed.Any(x => x.Id == ItemIds.CupVodka), "im Nachschlagewerk");
        Assert.True(!ItemCatalog.Listed.Any(x => x.Id is BlockIds.StillBoiling or ItemIds.VodkaLiquid or ItemIds.BucketVodka), "Zustände nicht");
        Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Still && p.Input == ItemIds.CupBeer && p.Output == ItemIds.CupVodka), "Weg im Buch");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.Still), "Rezept");
        Assert.Equal(BlockIds.Still, BlockRegistry.Get(BlockIds.StillBoiling + 2).Drop, "abgebaut gibt sie die Destille");
        Assert.Equal(ContainerKind.Still, ContainerRules.KindOf(BlockIds.StillBoiling + 3), "Behälter in jeder Stellung");
    }

    [Test]
    public static void FromBeerToVodka()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var fire = feet.Offset(2, 0, 0);
            var still = fire.Offset(0, 1, 0);
            var stone = feet.Offset(-2, 0, 0);
            server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (stone.Offset(0, -1, 0), BlockIds.Stone), (stone, BlockIds.Stone),
                (still, BlockIds.Air), (stone.Offset(0, 1, 0), BlockIds.Air));
            server.LightCampfireForTest(fire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
            }
            (ItemStack Kettle, ItemStack Cool, ItemStack Spirit) Parts() => server.StillForTest(still)!.Value;

            // nur auf der Feuerstelle
            Hold(S(BlockIds.Still));
            a.RequestPlace(stone.Offset(0, 1, 0));
            Thread.Sleep(250);
            Pump();
            Assert.Equal(BlockIds.Air, a.World.GetBlock(stone.Offset(0, 1, 0)), "nicht auf Stein");
            Hold(S(BlockIds.Still));
            a.RequestPlace(still);
            Assert.Eventually(() => ContainerRules.KindOf(a.World.GetBlock(still)) == ContainerKind.Still, Pump, "auf der Feuerstelle");

            // Wasser ins Kühlfass, Bier in den Kessel, dann brennt sie
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 10));
            a.UseBlock(still, false);
            Assert.Eventually(() => Parts().Cool.Count == 10, Pump, "Kühlwasser");
            Hold(Barrels.Bucket(ItemIds.GrapeJuiceLiquid, 10));
            a.UseBlock(still, false);
            Thread.Sleep(200);
            Assert.True(Parts().Kettle.IsEmpty && a.Inventory[0].Id == ItemIds.BucketGrapeJuice, "Saft brennt man nicht");
            Hold(Barrels.Bucket(ItemIds.BeerLiquid, 10));
            a.UseBlock(still, false);
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(still)) == BlockIds.StillBoiling, Pump, "sie brennt");
            Assert.Eventually(() => Parts() is { Spirit: { Id: ItemIds.VodkaLiquid, Count: 1 }, Kettle.IsEmpty: true, Cool.Count: 9 }, Pump,
                "aus zehn Litern Bier ein Liter Wodka", 30000);
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(still)) == BlockIds.Still, Pump, "leerer Kessel: sie ruht");

            // schöpfen und trinken: steigt kräftig zu Kopf, nährt aber keine Gruppe
            Hold(S(ItemIds.Cup));
            a.UseBlock(still, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupVodka) == 1 && Parts().Spirit.IsEmpty, Pump, "ein Becher Wodka");
            a.SendChat("/satt 500");
            Hold(S(ItemIds.CupVodka));
            Assert.Eventually(() => a.Stats is { Satiety: < 510, Drunk: 0 }, Pump, "nüchtern");
            var before = a.Stats!.Nutrients.ToArray();
            a.Eat();
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Cup) == 1 && a.Stats is { Drunk: > 0.7f, Satiety: > 560 }, Pump, "beschwipst");
            Assert.True(a.Stats!.Nutrients.Zip(before).All(p => p.First <= p.Second + 0.01f), "keine Nährwerte");

            // ohne Kühlwasser doppelt so viel Bier
            Hold(S(ItemIds.Bucket));
            a.UseBlock(still, false);
            Assert.Eventually(() => Parts().Cool.IsEmpty && a.Inventory[0].Id == ItemIds.BucketWater, Pump, "Wasser abgelassen");
            server.LightCampfireForTest(fire);
            Hold(Barrels.Bucket(ItemIds.BeerLiquid, 10));
            a.UseBlock(still, false);
            Assert.Eventually(() => Parts().Kettle.IsEmpty, Pump, "durchgelaufen", 30000);
            Assert.True(Parts().Spirit.IsEmpty, "noch nichts in der Vorlage");
            Hold(Barrels.Bucket(ItemIds.BeerLiquid, 10));
            a.UseBlock(still, false);
            Assert.Eventually(() => Parts().Spirit.Count == 1, Pump, "erst nach zwanzig Litern", 30000);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void WildVinesGrowAtForestEdges()
    {
        // in einem milden Klima tauchen beim Erzeugen wilde Reben auf, mit und ohne Trauben
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 14 };
        var found = new HashSet<ushort>();
        for (int x = -1500; x < 1500 && found.Count < 2; x += 1)
        for (int z = -200; z < 200; z++)
        {
            ushort id = gen.WildCropAt(x, z, 70);
            if (id is BlockIds.GrapeVine or BlockIds.GrapeVineRipe) found.Add(id);
        }
        Assert.Equal(2, found.Count, "Reben mit und ohne Trauben");
    }

    [Test]
    public static void FromTheVineToTheCup()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var vine = feet.Offset(2, 0, 0);
            var press = feet.Offset(-2, 0, 0);
            var barrel = feet.Offset(0, 0, 2);
            server.SetBlocks((vine.Offset(0, -1, 0), BlockIds.Stone), (vine, BlockIds.GrapeVineRipe),
                (press.Offset(0, -1, 0), BlockIds.Stone), (press, BlockIds.FruitPress),
                (barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(vine) == BlockIds.GrapeVineRipe && a.World.GetBlock(press) == BlockIds.FruitPress
                                    && a.World.GetBlock(barrel) == BlockIds.Barrel, Pump, "aufgestellt");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                if (!stack.IsEmpty) server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
            }
            (ItemStack Fruit, ItemStack Bucket, double Progress) Press() => server.PressForTest(press)!.Value;
            void Click(BlockPos pos, bool sneak = false) { a.UseBlock(pos, sneak); Thread.Sleep(150); Pump(); }

            // pflücken: die Rebe bleibt stehen
            Hold(default);
            Click(vine);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Grapes) >= 3 && a.World.GetBlock(vine) == BlockIds.GrapeVine, Pump, "geerntet");

            // Korb füllen: höchstens 32
            Hold(S(ItemIds.Grapes, 24));
            Click(press);
            Assert.Eventually(() => a.Inventory[0].IsEmpty && Press().Fruit is { Id: ItemIds.Grapes, Count: 24 }, Pump, "24 im Korb");
            Hold(S(ItemIds.Grapes, 12));
            Click(press);
            Assert.Eventually(() => a.Inventory[0].Count == 4 && Press().Fruit.Count == Drinks.PressFruit, Pump, "voll");
            Hold(S(ItemIds.Berries, 4));
            Click(press);
            Assert.Equal(4, a.Inventory[0].Count, "andere Früchte passen nicht dazu");

            // Eimer darunter; mit Wasser nicht
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 3));
            Click(press);
            Assert.True(Press().Bucket.IsEmpty, "kein Wasser unter die Presse");
            Hold(S(ItemIds.Bucket));
            Click(press);
            Assert.Eventually(() => a.Inventory[0].IsEmpty && Press().Bucket.Id == ItemIds.Bucket, Pump, "Eimer darunter");
            Assert.Eventually(() => a.Displays.TryGetValue(press, out var seen) && seen[0].Count == Drinks.PressFruit && seen[1].Id == ItemIds.Bucket, Pump, "zu sehen");

            // ein Klick mit leerer Hand nimmt jetzt nichts heraus (dafür hält man die Taste)
            Click(press);
            Assert.True(Press().Fruit.Count == Drinks.PressFruit && a.Inventory.CountOf(ItemIds.Grapes) == 0, "bleibt liegen");

            // drehen, bis der Saft läuft: die Spindel geht sichtbar herunter
            var states = new HashSet<ushort>();
            Assert.Eventually(() => Press().Bucket.Id == ItemIds.BucketGrapeJuice, () =>
            {
                a.Grind(press);
                Thread.Sleep(80);
                Pump();
                states.Add(Facings.Base(a.World.GetBlock(press)));
            }, "gepresst", 40000);
            Assert.Equal(10, Barrels.LitersIn(Press().Bucket), "zehn Liter");
            Assert.True(Press().Fruit.IsEmpty, "Korb leer");
            Assert.True(states.Contains(BlockIds.FruitPressHalf) && states.Contains(BlockIds.FruitPressDown), "Zwischenstellungen");
            Assert.Eventually(() => a.World.GetBlock(press) == BlockIds.FruitPress, Pump, "Spindel wieder oben");

            // Becher aus dem Eimer darunter, dann den Eimer nehmen
            Hold(S(ItemIds.Cup, 2));
            Click(press);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupGrapeJuice) == 1 && a.Inventory.CountOf(ItemIds.Cup) == 1 && Barrels.LitersIn(Press().Bucket) == 9, Pump, "ein Becher");
            Hold(default);
            Click(press);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BucketGrapeJuice) == 1 && Press().Bucket.IsEmpty, Pump, "Eimer genommen");

            // ins Fass gießen und dort schöpfen
            Hold(Barrels.Bucket(ItemIds.GrapeJuiceLiquid, 9));
            Click(barrel);
            Assert.Eventually(() => server.BarrelForTest(barrel)!.Value.Liquid is { Id: ItemIds.GrapeJuiceLiquid, Count: 9 }, Pump, "im Fass");
            Hold(S(ItemIds.Cup));
            Click(barrel);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupGrapeJuice) == 1 && server.BarrelForTest(barrel)!.Value.Liquid.Count == 8, Pump, "vom Fass");

            // trinken: satter, der Becher bleibt
            a.SendChat("/satt 100");
            Hold(S(ItemIds.CupGrapeJuice));
            Assert.Eventually(() => a.Stats is { Satiety: < 200 }, Pump, "hungrig");
            a.Eat();
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Cup) == 1 && a.Inventory.CountOf(ItemIds.CupGrapeJuice) == 0 && a.Stats is { Satiety: > 250 }, Pump, "getrunken");

            // abbauen: Eimer und Früchte fallen heraus
            Hold(S(ItemIds.Berries, 8));
            Click(press);
            server.ClearInventoryForTest("Anna");
            a.RequestBreak(press);
            Assert.Eventually(() => a.World.GetBlock(press) == BlockIds.Air, Pump, "abgebaut");
            bool Back(ushort id, int n) => a.Inventory.CountOf(id) == n || a.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == id);
            Assert.Eventually(() => Back(ItemIds.Berries, 8) && Back(BlockIds.FruitPress, 1), Pump, "alles fällt heraus");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void VinesRipenInSummer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = System.Net.IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, RandomTicksPerChunk = 3000,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var vine = feet.Offset(2, 0, 0);
            server.SetBlocks((vine.Offset(0, -1, 0), Soil.Grass(2)), (vine, BlockIds.GrapeVine));
            Assert.Eventually(() => a.World.GetBlock(vine) == BlockIds.GrapeVine, Pump, "Rebe steht");
            a.SendChat("/monat 7");
            a.SendChat("/zeit 12");
            Assert.Eventually(() => a.World.GetBlock(vine) == BlockIds.GrapeVineRipe, Pump, "Trauben im Juli", 60000);
        }
        finally { Directory.Delete(dir, true); }
    }
    // ---------------- Teil 5: Bienen, Honig, Met ----------------

    [Test]
    public static void BeeNumbers()
    {
        Assert.Equal(10.0, Bees.SwarmDays(5, 0), "mit fünf Blumen zehn Tage");
        Assert.Equal(8.0, Bees.SwarmDays(10, 0), "je zwei Blumen über sechs ein Tag weniger");
        Assert.Equal(1.0, Bees.SwarmDays(60, 0), "nie unter einem Tag");
        Assert.True(Bees.FlowersNeeded(0) == 5 && Bees.FlowersNeeded(2) == 11, "je weiterem Volk drei Blumen mehr");
        Assert.Equal(2, Drinks.CanPress(S(ItemIds.Honeycomb, 7), S(ItemIds.Bucket)), "drei Waben je Liter");

        var honey = Drinks.ByFruit(ItemIds.Honeycomb)!;
        var mead = Drinks.ByLiquid(honey.Ferments)!;
        Assert.True(honey is { Cup: 0, Per: 1 } && honey.Hours == 24 * 14 && mead.Cup == ItemIds.CupMead, "Honig wird in vierzehn Tagen eins zu eins Met");
        Assert.True(mead is { Alcohol: > 0, NoNutrition: true }, "Met steigt zu Kopf und nährt nicht");
        Assert.True(ItemRegistry.Get(ItemIds.CupMead).Food is { Satiety: Drinks.FermentedSatiety }, "Becher Met ist trinkbar");

        var full = BlockDrops.Roll((ushort)(BlockIds.SkepFull + 2), null, new Random(1));
        Assert.True(full.Any(x => x.Id == ItemIds.Honeycomb && x.Count == 3) && !full.Any(x => x.Id == BlockIds.SkepFull), "Ernte: drei Waben, der Korb ist hin");
        var reeds = Enumerable.Range(0, 400).Select(n => BlockDrops.Roll(BlockIds.SkepFull, null, new Random(n)).Where(x => x.Id == ItemIds.ReedStalk).Sum(x => x.Count)).ToList();
        int woven = Recipes.All.Single(r => r.Output.Id == BlockIds.Skep) is var r ? r.Inputs.Select((x, n) => x == ItemIds.ReedStalk ? r.Amounts![n] : 0).Sum() : 0;
        Assert.True(woven == 16 && reeds.Min() == Bees.ReedBackMin && reeds.Max() == Bees.ReedBackMax && Math.Abs(reeds.Average() - 6) < 0.3, "aus 16 Halmen geflochten, im Mittel sechs bleiben");
        Assert.True(BlockDrops.Roll((ushort)(BlockIds.SkepBees + 1), null, new Random(1)).Any(x => x.Id == BlockIds.SkepBees), "ein Volk zieht mit um");
        Assert.True(BlockDrops.Roll((ushort)(BlockIds.WildHive + 3), null, new Random(1)).Any(x => x.Id == ItemIds.Honeycomb && x.Count == 3), "wilder Stock");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.Skep) && Recipes.All.Any(r => r.Output.Id == BlockIds.OilLamp && r.Inputs.Contains(ItemIds.Beeswax)),
            "Korb aus Schilf und Ton, Wachs für die Lampe");
        Assert.True(!Flames.Burns(BlockIds.SkepBees) && Flames.Of(BlockIds.SkepBees).Single().Look == FireLook.Bees, "Bienen schwirren, brennen aber nicht");
        Assert.True(ItemCatalog.Listed.Any(x => x.Id == BlockIds.Skep) && !ItemCatalog.Listed.Any(x => x.Id is BlockIds.WildHive or BlockIds.SkepFull),
            "im Nachschlagewerk nur der leere Korb");

        // wilde Stöcke nur dort, wo es warm, feucht und bewaldet ist
        var mild = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 14 };
        var hot = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 40 };
        int found = 0;
        for (int x = -600; x < 600; x += 3)
        for (int z = -600; z < 600; z += 3)
        {
            int h = mild.SurfaceHeight(x, z);
            if (!mild.HasTree(x, z, h)) continue;
            Assert.True(hot.HiveAt(x, z, h, 6, TreeKind.Oak) is null, "in der Hitze keine");
            if (mild.HiveAt(x, z, h, 6, TreeKind.Oak) is not var (pos, facing)) continue;
            var (dx, dz) = Facings.Dir(facing);
            Assert.True(pos.X + dx == x && pos.Z + dz == z && pos.Y > h && pos.Y <= h + 6, "der Stock hängt am Stamm");
            found++;
        }
        Assert.True(found > 0, "in 1,2 km Umkreis gibt es wilde Stöcke");
    }

    [Test]
    public static void FromSkepToMead()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var skep = feet.Offset(3, 0, 0);
            var log = feet.Offset(3, 1, 3);
            var barrel = feet.Offset(-2, 0, 0);
            var press = feet.Offset(0, 0, -2);
            server.SetBlocks((skep.Offset(0, -1, 0), BlockIds.Stone), (skep, BlockIds.Air), (log, BlockIds.Log), (log.Offset(0, 0, -1), (ushort)(BlockIds.WildHive + 2)),
                (barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel), (press.Offset(0, -1, 0), BlockIds.Stone), (press, BlockIds.FruitPress));

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
            }
            bool Back(ushort id) => a.Inventory.CountOf(id) > 0 || a.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == id);

            Hold(S(BlockIds.Skep));
            a.RequestPlace(skep);
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(skep)) == BlockIds.Skep, Pump, "Korb steht");

            // die Blumen, die hier von selbst wachsen, zuerst wegräumen
            var wild = new List<(BlockPos, ushort)>();
            Assert.Eventually(() => a.World.HasChunk(skep.Offset(-7, 0, -7).Chunk) && a.World.HasChunk(skep.Offset(7, 0, 7).Chunk), Pump, "Umgebung geladen");
            for (int dy = -Bees.RangeV; dy <= Bees.RangeV; dy++)
            for (int dz = -Bees.RangeH; dz <= Bees.RangeH; dz++)
            for (int dx = -Bees.RangeH; dx <= Bees.RangeH; dx++)
                if (Bees.IsFlower(a.World.GetBlock(skep.Offset(dx, dy, dz)))) wild.Add((skep.Offset(dx, dy, dz), BlockIds.Air));
            server.SetBlocks([.. wild]);

            // ohne Blumen zieht niemand ein, auch nach Wochen nicht
            server.SkepForTest(skep);
            server.PassDaysForTest(12);
            Assert.True(server.SkepForTest(skep)!.Value is { Progress: 0, Text: var none } && none.StartsWith("Leerer Korb: zu wenige Blumen"), "zu wenige Blumen");

            var flowers = new List<(BlockPos, ushort)>();
            for (int i = 0; i < 12; i++) flowers.Add((feet.Offset(-5 + i % 6, 0, 4 + i / 6), BlockIds.Flower0));
            server.SetBlocks([.. flowers]);
            server.PassDaysForTest(10.1);
            server.SkepForTest(skep);
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(skep)) == BlockIds.SkepBees, Pump, "das Volk ist eingezogen");

            server.PassDaysForTest(7.1);
            server.SkepForTest(skep);
            Assert.Eventually(() => Facings.Base(a.World.GetBlock(skep)) == BlockIds.SkepFull, Pump, "der Korb ist voll");
            Assert.Equal("Der Korb ist voll.", server.SkepForTest(skep)!.Value.Text, "sagt, wie es um den Korb steht");

            Hold(default);
            a.RequestBreak(skep);
            Assert.Eventually(() => a.World.GetBlock(skep) == BlockIds.Air && Back(ItemIds.Honeycomb), Pump, "Waben geerntet");

            // Waben in die Presse: Honig im Eimer, Wachs fällt ab
            Hold(S(ItemIds.Honeycomb, 9));
            a.UseBlock(press, false);
            Assert.Eventually(() => server.PressForTest(press)!.Value.Fruit.Count == 9, Pump, "Waben im Korb");
            Hold(S(ItemIds.Bucket));
            a.UseBlock(press, false);
            Assert.Eventually(() => server.PressForTest(press)!.Value.Bucket.Id == ItemIds.Bucket, Pump, "Eimer darunter");
            Assert.Eventually(() => server.PressForTest(press)!.Value.Bucket.Id == ItemIds.BucketHoney, () => { a.Grind(press); Thread.Sleep(80); Pump(); }, "gepresst", 40000);
            Assert.True(server.PressForTest(press)!.Value is { Bucket.Data: 3, Fruit.IsEmpty: true }, "drei Liter Honig");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Beeswax) == 9, Pump, "neun Stück Wachs dazu");

            // ins Fass, vierzehn Tage, Met in den Becher und trinken
            Hold(Barrels.Bucket(ItemIds.HoneyLiquid, 3));
            a.UseBlock(barrel, false);
            Assert.Eventually(() => server.BarrelForTest(barrel)!.Value.Liquid is { Id: ItemIds.HoneyLiquid, Count: 3 }, Pump, "Honig im Fass");
            server.PassDaysForTest(0.1);
            server.PassDaysForTest(14.1);
            Assert.Eventually(() => server.BarrelForTest(barrel)!.Value.Liquid is { Id: ItemIds.MeadLiquid, Count: 3 }, Pump, "drei Liter Met");
            Hold(S(ItemIds.Cup));
            a.UseBlock(barrel, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CupMead) == 1, Pump, "ein Becher Met");
            a.SendChat("/satt 500");
            Hold(S(ItemIds.CupMead));
            Assert.Eventually(() => a.Stats is { Satiety: < 510, Drunk: 0 }, Pump, "nüchtern");
            var before = a.Stats!.Nutrients.ToArray();
            a.Eat();
            Assert.Eventually(() => a.Stats is { Drunk: > 0, Satiety: > 550 }, Pump, "Met steigt zu Kopf und sättigt");
            Assert.True(a.Stats!.Nutrients.Zip(before).All(x => x.First <= x.Second), "nährt aber keine Gruppe");

            // fällt der Stamm, fällt auch der wilde Stock
            Hold(default);
            Grip.Axe(server, a, Pump);
            a.RequestBreak(log);
            Assert.Eventually(() => a.World.GetBlock(log.Offset(0, 0, -1)) == BlockIds.Air, Pump, "der Stock ist mit heruntergekommen");
        }
        finally { Directory.Delete(dir, true); }
    }
}
