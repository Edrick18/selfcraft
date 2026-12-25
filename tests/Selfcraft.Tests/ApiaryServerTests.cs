using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Imkerei auf dem laufenden Server und ihre reinen Regeln: Schwärme, Bestäubung.</summary>
public static class ApiaryServerTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private static ItemStack[] Many(ItemStack frame, int n) => [.. Enumerable.Repeat(frame, n)];

    /// <summary>Ein Stück Laub in Reichweite der Hand, darunter hängt der Schwarm.</summary>
    private static BlockPos Leaves(Game g)
    {
        g.Set((g.P(3, 4, 1), BlockIds.Leaves), (g.P(4, 4, 1), BlockIds.Leaves), (g.P(3, 4, 2), BlockIds.Leaves));
        return g.P(3, 3, 1);
    }

    // ---------------- Bestäubung ----------------

    [Test]
    public static void PollinationNumbers()
    {
        var plant = new BlockPos(0, 0, 0);
        double With(params (int X, int Y, int Z, ushort Id, int Strength)[] homes) => Pollination.Bonus(
            (x, y, z) => homes.Where(h => (h.X, h.Y, h.Z) == (x, y, z)).Select(h => h.Id).FirstOrDefault(BlockIds.Air), plant, at => homes.First(h => h.X == at.X && h.Z == at.Z).Strength);
        bool Is(double want, double got) => System.Math.Abs(want - got) < 1e-9;
        Assert.True(Is(0, With()), "ohne Bienen wie bisher");
        Assert.True(Is(0.1, With((3, 0, 0, BlockIds.SkepBees, 0))) && Is(0.1, With((-7, 5, 7, BlockIds.WildHive, 0))), "Korb und wilder Stock");
        Assert.True(Is(0, With((8, 0, 0, BlockIds.SkepBees, 0))) && Is(0, With((0, 6, 0, BlockIds.SkepBees, 0))) && Is(0, With((3, 0, 0, BlockIds.Skep, 0))), "zu weit fort oder leer");
        ushort hive = Hives.MagazineHive(0, 1, true);
        for (int n = 1; n <= 4; n++) Assert.True(Is(n * 0.05, With((2, 0, 2, hive, n))), "Stärke " + n);
        Assert.True(Is(0.15, With((2, 0, 2, hive, 1), (4, 0, 0, BlockIds.SkepFull, 0))), "zwei schwächere zählen zusammen");
        Assert.True(Is(Pollination.Most, With((2, 0, 2, hive, 4), (4, 0, 0, hive, 4))), "nie über die Grenze");
        Assert.True(Pollination.Takes(Farming.Wheat.FirstStage) && Pollination.Takes(BlockIds.BerryBushRipe) && Pollination.Takes(Pumpkins.FruitRipe) && !Pollination.Takes(BlockIds.TallGrass)
                    && !Pollination.Takes(Pumpkins.VineWithered), "welche Pflanzen");
    }

    [Test]
    public static void BeesMakeFieldsAndBushesBearMore()
    {
        using var g = new Game(flowers: 0);
        BlockPos field = g.P(1, 0, 1), bush = g.P(-1, 0, 1), fruit = g.P(0, 0, 2), hive = g.P(3, 0, -3);
        g.Set((field.Offset(0, -1, 0), BlockIds.Farmland), (field, Farming.Wheat.RipeStage), (bush.Offset(0, -1, 0), BlockIds.Dirt), (bush, BlockIds.BerryBushRipe), (fruit, Pumpkins.FruitRipe));
        const int times = 4000;
        double Of(BlockPos at, ushort id, ushort item) => g.Server.HarvestForTest(at, id, times).GetValueOrDefault(item);
        ushort wheat = Farming.Wheat.RipeStage;
        double grain = Of(field, wheat, ItemIds.Wheat), seeds = Of(field, wheat, ItemIds.WheatSeeds), berries = Of(bush, BlockIds.BerryBushRipe, ItemIds.Berries);
        Assert.True(grain is > 5.8 and < 6.2 && seeds is > 1.1 and < 1.3 && berries is > 2.9 and < 3.1, $"ohne Bienen wie bisher: {grain:0.00}, {seeds:0.00}, {berries:0.00}");
        Assert.True(System.Math.Abs(Of(fruit, Pumpkins.FruitRipe, ItemIds.Pumpkin) - 1) < 1e-6, "ein Kürbis");

        g.Set((hive, Hives.MagazineHive(0)));
        g.Server.SetHiveForTest(hive, 40_000, Many(Frames.Drawn, 8));
        double more = Of(field, wheat, ItemIds.Wheat) / 6, same = Of(field, wheat, ItemIds.WheatSeeds) / 1.2, bushes = Of(bush, BlockIds.BerryBushRipe, ItemIds.Berries) / 3;
        double pumpkins = Of(fruit, Pumpkins.FruitRipe, ItemIds.Pumpkin);
        Assert.True(more is > 1.16 and < 1.24 && bushes is > 1.16 and < 1.24 && pumpkins is > 1.16 and < 1.24, $"ein sehr starkes Volk: {more:0.00}, {bushes:0.00}, {pumpkins:0.00}");
        Assert.True(same is > 0.93 and < 1.07, $"Samen bleiben gleich viele: {same:0.00}");
        g.Server.SetHiveForTest(hive, 3_000);
        Assert.True(Of(field, wheat, ItemIds.Wheat) / 6 is > 1.02 and < 1.08, "ein schwaches Volk hilft wenig");

        // wirklich gepflückt
        g.Hold(default);
        g.Anna.UseBlock(bush);
        g.Wait(() => g.Have(ItemIds.Berries) is >= 2 and <= 5 && g.Block(bush) == BlockIds.BerryBush, "gepflückt");
    }

    // ---------------- Honigsorten ----------------

    [Test]
    public static void HoneySortsFollowTheFlowers()
    {
        // Reihen von Pflanzen neben dem Stock
        static int Sort(params (ushort Plant, int Count)[] rows) => Honey.At((x, y, z) =>
        {
            if (y != 0 || x is < 1 or > 7 || z < 0 || z >= rows.Length) return BlockIds.Air;
            return x <= rows[z].Count ? rows[z].Plant : BlockIds.Air;
        }, new BlockPos(0, 0, 0));
        Assert.Equal(Honey.Meadow, Sort((BlockIds.Flower0, 7)), "Mohn");
        Assert.Equal(Honey.Meadow, Sort(), "nichts");
        Assert.Equal(Honey.Heath, Sort((BlockIds.Heather, 6), (BlockIds.Flower0, 5)), "Heide überwiegt");
        Assert.Equal(Honey.Meadow, Sort((BlockIds.Heather, 6), (BlockIds.Flower0, 6)), "genau die Hälfte reicht nicht");
        Assert.Equal(Honey.Meadow, Sort((BlockIds.Heather, 4)), "zu wenige");
        Assert.Equal(Honey.Lavender, Sort((HealingHerbs.LavenderBlock, 7), (BlockIds.Heather, 3)), "Lavendel");
        Assert.Equal(Honey.Cornflower, Sort((DyeItems.Cornflower, 5)), "Kornblume");
        Assert.Equal(Honey.Blossom, Sort((BlockIds.BerryBush, 3), (BlockIds.GrapeVineRipe, 3), (BlockIds.Flower0, 5)), "Beeren und Reben zusammen");
        Assert.True(!Bees.IsFlower(BlockIds.BerryBush), "als Blumen zählen sie nicht");

        // Sorte im Rähmchen, unter dem Messer, in Eimer, Fass und Tank
        var heath = Frames.FullOf(Honey.Heath);
        Assert.True(heath != Frames.Full && Frames.Cut(heath) == S(ItemIds.Honeycomb, Frames.CombsPerFrame, 0, Honey.Heath) && Frames.Make(Frames.Of(heath) with { Honey = 0 }) == Frames.Drawn, "Rähmchen");
        ItemStack[] comb = [Frames.Make(new(0, 100, false))];
        double bank = 3 * Colony.LogCombSize;
        ItemStack[] slots = [comb[0], Frames.Full, Frames.Full, Frames.Full];
        Colony.Store(slots, 1, log: true, ref bank, Honey.Heath);
        Assert.True(Frames.Of(slots[0]) is { Honey: 3, Sort: Honey.Heath }, "gefüllt mit Heide");
        bank = Colony.LogCombSize;
        Colony.Store(slots, 1, log: true, ref bank, Honey.Lavender);
        Assert.True(Frames.Of(slots[0]) is { Honey: 4, Sort: Honey.Meadow }, "anderes dazu: Wiesenhonig");
        var bucket = Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 10), Honey.Heath);
        var barrel = new ItemStack[Barrels.Slots];
        Assert.True(Barrels.UseBucket(barrel, bucket)!.Value.Id == ItemIds.Bucket && Barrels.UseBucket(barrel, S(ItemIds.Bucket)) == bucket, "Fass: hinein und wieder heraus");
        Barrels.UseBucket(barrel, bucket);
        Barrels.UseBucket(barrel, Honey.With(bucket, Honey.Lavender));
        Assert.True(barrel[Barrels.LiquidSlot] == S(ItemIds.HoneyLiquid, 20) && Honey.LiquidName(bucket) == "Heidehonig" && Honey.LiquidName(barrel[Barrels.LiquidSlot]) == "Honig", "gemischt");
        var tank = new ItemStack[1];
        Stainless.UseBucket(tank, bucket);
        Assert.True(tank[0] == S(ItemIds.HoneyLiquid, 10, 0, Honey.Heath) && Stainless.UseBucket(tank, S(ItemIds.Bucket)) == bucket, "Tank");
        ItemStack[] tincture = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.TinctureLiquid, 4), ItemStack.Empty];
        Assert.True(Barrels.UseBucket(tincture, bucket) == Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 6), Honey.Heath) && tincture[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 4), "jede Sorte gilt für die Tinktur");

        // Marmelade merkt sich die Sorte, ihre Zutaten bleiben dieselben, gleich was sonst noch in der Vorratsliste steht
        for (int sort = 0; sort < Honey.Kinds; sort++)
        {
            var sweet = new[] { S(ItemIds.Berries, 2), S(ItemIds.Berries, 2), Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 5), sort), ItemStack.Empty };
            int mix = Cooking.Evaluate(sweet).Mix;
            var one = Cooking.Serve(Cooking.PackPot(MealKind.Jam, 2, 8000, mix)).Bowl;
            Assert.True(Cooking.Ingredients(mix).OrderBy(id => id).SequenceEqual(new[] { ItemIds.Berries, ItemIds.Berries, ItemIds.BucketHoney }.OrderBy(id => id)) && Cooking.HoneyIn(one) == sort,
                $"Zutaten der Marmelade mit {Honey.Name(sort)}: {string.Join(", ", Cooking.Ingredients(mix).Select(id => ItemRegistry.Get(id).Name))}");
        }
        ItemStack[] pot = [S(ItemIds.Berries, 2), S(ItemIds.Grapes, 2), bucket, ItemStack.Empty];
        var jam = Cooking.Evaluate(pot);
        var bowl = Cooking.Serve(Cooking.PackPot(jam.Meal!.Value, 2, 8000, jam.Mix)).Bowl;
        Assert.True(jam.Meal == MealKind.Jam && Cooking.HoneyIn(bowl) == Honey.Heath && Cooking.DishName(bowl).EndsWith("mit Heidehonig"), "Marmelade: " + Cooking.DishName(bowl));
        pot[2] = Honey.With(bucket, 0);
        var plain = Cooking.Serve(Cooking.PackPot(MealKind.Jam, 2, 8000, Cooking.Evaluate(pot).Mix)).Bowl;
        Assert.True(Cooking.HoneyIn(plain) == Honey.Meadow && !Cooking.DishName(plain).Contains("honig") && Cooking.NourishmentOf(plain).Satiety == Cooking.NourishmentOf(bowl).Satiety, "gewöhnliche Marmelade");
        Assert.True(ItemRegistry.Describe(S(ItemIds.Honeycomb, 1, 0, Honey.Lavender)).Contains("Lavendelhonig") && ItemRegistry.Describe(bucket) == "Eimer mit Heidehonig", "Namen");

        // eigene Farben
        ushort[] items = [ItemIds.Honeycomb, ItemIds.BucketHoney, ItemIds.HoneyLiquid];
        var looks = items.SelectMany(i => Enumerable.Range(0, Honey.Kinds).Select(n => Selfcraft.Core.Meshing.HiveLooks.IdOf(S(i, 1, 0, n)))).ToList();
        Assert.True(looks.Distinct().Count() == items.Length * Honey.Kinds && looks.All(l => Selfcraft.Core.Meshing.BodyIcons.Render(l).Any(b => b != 0)), "je Sorte ein Bild");
        Assert.True(looks.GroupBy(l => Convert.ToHexString(Selfcraft.Core.Meshing.BodyIcons.Render(l))).All(l => l.Count() == 1), "und jedes ist anders");
    }

    [Test]
    public static void HoneyKeepsItsSortFromTheFlowerToTheSpoon()
    {
        using var g = new Game(flowers: 0);
        BlockPos log = g.At, press = g.P(3, 0, -1), extractor = g.P(1, 0, -2), skep = g.P(-1, 0, 1);
        g.Set([.. Enumerable.Range(0, 12).SelectMany(i => new[] { (g.P(-4 + i, -1, 3), BlockIds.Dirt), (g.P(-4 + i, 0, 3), BlockIds.Heather) })]);
        g.Set((log, Hives.LogHive(0)), (press, BlockIds.FruitPress), (extractor, BlockIds.Extractor), (skep, BlockIds.SkepFull));
        g.Server.SetHiveForTest(log, 12_000, Many(Frames.Make(new(60, 100, false, Honey.Heath)), 4));
        g.Server.PassDaysForTest(20);
        Assert.True(g.Hive(log).Slots.Take(4).All(s => s == Frames.FullOf(Honey.Heath)), "voll mit Heidehonig");
        g.Server.SetHiveForTest(log, open: true);
        g.Wait(() => g.Line(log).Contains("Heidehonig"), "im Infofeld: " + g.Line(log));
        g.Hold(S(ItemRegistry.All.First(i => i.Tool?.Kind == ToolKind.Knife).Id));
        g.Anna.UseBlock(log, false, new PlaceSpot(0, 1, 0));
        g.Wait(() => g.Bag.Any(s => s.Id == ItemIds.Honeycomb && s.Extra == Honey.Heath), "Wabe mit Heidehonig");

        // der volle Korb daneben auch
        Assert.True(g.Server.HarvestForTest(skep, BlockIds.SkepFull, 1).ContainsKey(ItemIds.Honeycomb), "Korb");

        // vom Rähmchen durch die Schleuder in den Eimer; aus zwei Sorten wird Wiesenhonig
        g.Server.SetExtractorForTest(extractor, [Frames.FullOf(Honey.Heath), Frames.FullOf(Honey.Heath), default, default, default, S(ItemIds.Bucket)]);
        g.Server.SpinExtractorForTest(extractor, Extracting.Seconds);
        g.Wait(() => g.Server.ExtractorForTest(extractor)!.Value.Slots[Extracting.BucketSlot] is { Id: ItemIds.BucketHoney, Data: 1, Extra: Honey.Heath }, "Heidehonig im Eimer");
        g.Server.SetExtractorForTest(extractor, [Frames.FullOf(Honey.Heath), Frames.FullOf(Honey.Lavender), default, default, default, S(ItemIds.Bucket)]);
        g.Server.SpinExtractorForTest(extractor, Extracting.Seconds);
        g.Wait(() => g.Server.ExtractorForTest(extractor)!.Value.Slots[Extracting.BucketSlot] is { Id: ItemIds.BucketHoney, Data: 1, Extra: Honey.Meadow }, "gemischt im Eimer");

        // essen: Heidehonig wärmt
        g.Hold(S(ItemIds.Honeycomb, 2, 0, Honey.Heath));
        g.Server.SetSatietyForTest("Anna", 500);
        g.Server.SetBodyTemperatureForTest("Anna", 35);
        float before = g.Server.SatietyForTest("Anna");
        g.Anna.Eat();
        g.Wait(() => g.Have(ItemIds.Honeycomb) == 1, "gegessen");
        Assert.True(g.Server.BodyTemperatureForTest("Anna") > 35.45f && g.Server.SatietyForTest("Anna") > before + 60, $"wärmt auf {g.Server.BodyTemperatureForTest("Anna"):0.00}");
        g.Server.SetSatietyForTest("Anna", 500);
        g.Hold(S(ItemIds.Honeycomb, 1));
        g.Wait(() => { g.Anna.Eat(); return g.Have(ItemIds.Honeycomb) == 0; }, "noch eine, nach der kleinen Pause");
        Assert.True(g.Server.SatietyForTest("Anna") > 500 + Honey.CombSatiety + Honey.MeadowSatiety - 5, "Wiesenhonig sättigt mehr");
    }

    // ---------------- Schwärme ----------------

    [Test]
    public static void WinterStoresDecideHowStrongTheColonyIsInSpring()
    {
        using var g = new HiveServerTests.Game();
        var (rich, poor) = (g.At, g.P(-2, 0, 0));
        g.Set((rich, Hives.MagazineHive(0)), (poor, Hives.MagazineHive(0)));
        g.Server.AirTemperatureForTest = -4;
        ItemStack[] Some(ItemStack f, int n) => [.. Enumerable.Repeat(f, n), .. Enumerable.Repeat(Frames.Drawn, 8 - n)];
        g.Server.SetHiveForTest(rich, 10_000, Some(Frames.Full, 8));
        g.Server.SetHiveForTest(poor, 10_000, Some(Frames.Full, 1));
        Assert.True(g.Hive(rich).Note == HiveNote.TooCold && g.Hive(poor).Note == HiveNote.LowStores, "nur einer hat zu wenig");
        g.Wait(() => g.Line(poor).EndsWith("Vorrat knapp") && Hives.View(g.Anna.Displays[poor]) is { Resting: true, Strength: 2 }, "das Infofeld warnt, und keine fliegt");
        g.Server.PassDaysForTest(34);
        var (full, thin) = (g.Hive(rich), g.Hive(poor));
        Assert.True(full.Bees == 10_000 && full.Slots.Sum(s => Frames.Of(s).Honey) is > 620 and < 640, $"gezehrt, aber stark ({full.Bees:0})");
        Assert.True(thin.Bees is > 1_000 and < 3_500 && thin.Slots.All(s => Frames.Of(s).Honey == 0), $"zu viel genommen: schwach ({thin.Bees:0})");
        g.Server.PassDaysForTest(30);
        g.Hive(poor);
        g.Wait(() => !Hives.IsInhabited(g.Block(poor)) && g.Line(poor).StartsWith("Kein Volk"), "ganz ohne Honig stirbt es am Ende");
        Assert.True(g.Hive(rich).Bees == 10_000 && g.Hive(poor).Slots.Count(s => !s.IsEmpty) == 8, "das andere lebt, die leeren Waben bleiben");
    }

    [Test]
    public static void HoneyFeedsAHungryColony()
    {
        using var g = new HiveServerTests.Game();
        var (box, log) = (g.At, g.P(-2, 0, 0));
        g.Set((box, Hives.MagazineHive(0, open: true)), (log, Hives.LogHive(0, open: true)));
        g.Server.AirTemperatureForTest = -4;
        g.Server.SetHiveForTest(box, 10_000, [.. Enumerable.Repeat(Frames.Drawn, 4), Frames.Empty, Frames.Empty]);
        g.Server.SetHiveForTest(log, 6_000, []);
        var honey = Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 5), Honey.Heath);
        g.Hold(honey);
        g.Anna.UseBlock(box, false, new(1, 1, 0));
        g.Wait(() => g.Anna.Inventory[0] == Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 2), Honey.Heath), "drei Liter passen in vier Waben");
        Assert.True(g.Hive(box).Slots.Count(Frames.IsFull) == 4 && Honey.SortOf(g.Hive(box).Slots[0]) == Honey.Heath, "die Waben sind voll");
        g.Hold(S(ItemIds.Honeycomb, 3));
        g.Anna.UseBlock(box, false, new(4, 1, 0));
        g.Wait(() => g.Have(ItemIds.Honeycomb) == 2, "eine Wabe ins Rähmchen");
        Assert.Equal(50, Frames.Of(g.Hive(box).Slots[4]).Honey, "halb voll");
        g.Anna.UseBlock(log, false, new(2, 1, 0));
        g.Wait(() => g.Have(ItemIds.Honeycomb) == 1, "eine in die Klotzbeute");
        Assert.True(Frames.IsFull(g.Hive(log).Slots[2]) && Hives.IsOpen(g.Block(log)), "sie hängt, und die Klappe bleibt auf");
        g.Server.PassDaysForTest(10);
        Assert.Equal(6_000.0, g.Hive(log).Bees, "davon lebt es");
        // ohne Volk wird nicht gefüttert
        g.Server.SetHiveForTest(log, 0, []);
        g.Anna.UseBlock(log, false, new(2, 1, 0));
        g.Anna.UseBlock(box, false, new(4, 1, 0));
        g.Wait(() => g.Have(ItemIds.Honeycomb) == 0, "die zweite Wabe");
        int again = Frames.Of(g.Hive(box).Slots[4]).Honey; // die angebrochene Wabe war in zehn Tagen leer gefressen
        Assert.True(again is > 45 and < 55 && g.Hive(log).Slots.All(s => s.IsEmpty), $"nur dort, wo eines wohnt ({again})");
    }

    [Test]
    public static void SwarmNumbers()
    {
        var full = Many(Frames.Full, 24);
        Assert.True(Swarms.Crowded(full, 1, false, 19_500) && Swarms.Crowded(full, 3, false, 48_000) && Swarms.Crowded(full, 1, true, 14_500), "alles voll und stark");
        Assert.True(!Swarms.Crowded(full, 1, false, 18_000) && !Swarms.Crowded(full, 2, false, 19_500), "zu schwach für den Platz");
        var gap = Many(Frames.Full, 8);
        gap[3] = default;
        Assert.True(!Swarms.Crowded(gap, 1, false, 20_000), "ein entnommenes Rähmchen macht Platz");
        gap[3] = Frames.Drawn;
        Assert.True(!Swarms.Crowded(gap, 1, false, 20_000), "eine leere Wabe auch");
        double urge = 0;
        for (double h = 0; h < Swarms.UrgeDays * 24 - 1; h += 2) urge = Swarms.Urge(urge, true, 20, 2);
        Assert.True(urge > 0.95 && Swarms.Urge(urge, true, 20, 4) >= 1, "nach drei warmen Tagen");
        Assert.Equal(urge, Swarms.Urge(urge, true, 10, 48), "bei kühlem Wetter wartet es");
        Assert.True(Swarms.Urge(urge, false, 20, 24) < 1e-9, "mit Platz ist es nach einem Tag vergessen");
        Assert.True(Swarms.IsEmptyHome(BlockIds.Skep + 2) && Swarms.IsEmptyHome(Hives.LogHive(1)) && Swarms.IsEmptyHome(Hives.MagazineHive(0, 2, open: true)), "leere Stöcke");
        Assert.True(!Swarms.IsEmptyHome(BlockIds.SkepBees) && !Swarms.IsEmptyHome(Hives.LogHive(0, true)) && !Swarms.IsEmptyHome(Hives.TopFor(Hives.MagazineHive(0, 2))), "bewohnte nicht");
        Assert.True(!Bees.IsColony(BlockIds.BeeSwarm), "eine Traube ist kein Volk, das Körbe besiedelt");
        // der tiefste Ast in der Nähe
        ushort World(int x, int y, int z) => (x, y, z) is (3, 6, 0) or (5, 4, 1) or (0, 1, 1) ? BlockIds.Leaves : y < 0 ? BlockIds.Stone : BlockIds.Air;
        Assert.Equal(new BlockPos(5, 3, 1), Swarms.Branch(World, new BlockPos(0, 0, 0)) ?? default, "unter dem tieferen Laub");
        Assert.True(Swarms.Branch((_, y, _) => y < 0 ? BlockIds.Stone : BlockIds.Air, new BlockPos(0, 0, 0)) is null, "ohne Baum kein Platz");
    }

    [Test]
    public static void FullColonySwarmsAndIsCaughtInASkep()
    {
        using var g = new Game();
        var at = g.At;
        var branch = Leaves(g);
        g.Set((at, Hives.MagazineHive(0)));
        g.Server.SetHiveForTest(at, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(Swarms.UrgeDays * 0.6);
        Assert.Equal(HiveNote.Swarming, g.Hive(at).Note, "das Infofeld warnt");
        g.Wait(() => g.Line(at).EndsWith("will schwärmen"), g.Line(at));
        Assert.True(g.Hive(at).Bees > 19_000 && g.Block(branch) == BlockIds.Air, "noch sind alle da");
        g.Server.PassDaysForTest(Swarms.UrgeDays * 0.5);
        double left = g.Hive(at).Bees;
        Assert.True(left is > 9_000 and < 11_500, $"die Hälfte ist ausgezogen, {left:0} sind noch da");
        g.Wait(() => g.Block(branch) == BlockIds.BeeSwarm, "die Traube hängt unter dem Laub");
        Assert.True(g.Server.SwarmsForTest() is [{ Bees: > 9_000 and < 10_500 }], "mit der anderen Hälfte");

        g.Hold(default);
        g.Anna.UseBlock(branch);
        Thread.Sleep(300);
        g.Pump();
        Assert.True(g.Block(branch) == BlockIds.BeeSwarm, "ohne Korb geht es nicht");
        g.Hold(S(BlockIds.Skep, 2));
        g.Anna.UseBlock(branch);
        g.Wait(() => g.Have(BlockIds.SkepBees) == 1 && g.Have(BlockIds.Skep) == 1 && g.Block(branch) == BlockIds.Air, "gefangen");
        Assert.Equal(0, g.Server.SwarmsForTest().Length, "die Traube ist fort");
    }

    [Test]
    public static void RoomOrCoolWeatherPreventsSwarming()
    {
        using var g = new Game();
        BlockPos taller = g.At, robbed = g.P(-3, 0, 0), cool = g.P(6, 0, 0);
        var branch = Leaves(g);
        g.Set((taller, Hives.LogHive(0)), (robbed, Hives.MagazineHive(0)));
        g.Server.SetHiveForTest(robbed, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(2);
        Assert.Equal(HiveNote.Swarming, g.Hive(robbed).Note, "es will");
        // ein Magazin mit leeren Rähmchen aufgesetzt
        g.Hold(S(ItemIds.HiveMagazine));
        g.Anna.UseBlock(robbed);
        g.Wait(() => Hives.Magazines(g.Block(robbed)) == 2, "Magazin sitzt");
        g.Server.PassDaysForTest(2);
        Assert.True(g.Hive(robbed) is { Note: not HiveNote.Swarming, Bees: > 19_000 }, "mehr Platz: Alle bleiben");

        // Klotzbeute bei 12 Grad: zu kühl zum Schwärmen
        g.Server.AirTemperatureForTest = 12;
        g.Server.SetHiveForTest(taller, 15_000, Many(Frames.Full, 4));
        g.Server.PassDaysForTest(6);
        Assert.True(g.Hive(taller).Bees > 14_000 && g.Block(branch) == BlockIds.Air, "bei kühlem Wetter bleiben sie");
    }

    [Test]
    public static void SwarmMovesIntoAnEmptyHome()
    {
        using var g = new Game();
        BlockPos full = g.At, log = g.P(8, 0, 0), skep = g.P(-6, 0, 0);
        var branch = Leaves(g);
        g.Set((full, Hives.MagazineHive(0)), (log, Hives.LogHive(0)));
        g.Server.SetHiveForTest(log, 0);
        g.Server.SetHiveForTest(full, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(Swarms.UrgeDays + 0.2);
        Assert.True(g.Hive(full).Bees < 11_500, "ausgeschwärmt");
        g.Wait(() => Hives.IsInhabited(g.Block(log)), "die leere Klotzbeute ist bezogen");
        Assert.True(g.Hive(log).Bees is > 9_000 and < 11_000 && g.Block(branch) == BlockIds.Air, "gleich dorthin, nicht erst an den Ast");

        // hängt schon eine Traube, zieht sie in den Korb, den man hinstellt
        g.Server.SetHiveForTest(full, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(Swarms.UrgeDays + 0.1);
        g.Hive(full);
        g.Wait(() => g.Block(branch) == BlockIds.BeeSwarm, "die zweite hängt");
        g.Set((skep, BlockIds.Skep));
        Assert.True(g.Server.SkepForTest(skep) is not null, "der leere Korb steht");
        g.Server.PassDaysForTest(Swarms.SettleDays + 0.1);
        g.Wait(() => g.Block(skep) == BlockIds.SkepBees && g.Block(branch) == BlockIds.Air, "der Korb ist bezogen", 10);
    }

    [Test]
    public static void SwarmsLeaveAfterSomeDaysAndStayFew()
    {
        using var g = new Game();
        var branch = Leaves(g);
        BlockPos[] hives = [g.At, g.P(5, 0, 0), g.P(-3, 0, 0)];
        g.Set([.. hives.Select(h => (h, Hives.MagazineHive(0)))]);
        // drei auf einmal: höchstens zwei hängen, denn auch das Laub reicht für mehr
        g.Set([.. Enumerable.Range(-6, 12).Select(x => (g.P(x, 5, -5), BlockIds.Leaves))]);
        foreach (var h in hives) g.Server.SetHiveForTest(h, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(Swarms.UrgeDays + 0.1);
        foreach (var h in hives) Assert.True(g.Hive(h).Bees < 11_500, "ausgeschwärmt");
        Assert.Equal(Swarms.Limit, g.Server.SwarmsForTest().Length, "mehr hängen nicht in der Gegend");

        // ohne Laub darüber hält die Traube nicht
        var gone = g.Server.SwarmsForTest()[0].Pos;
        g.Set((gone.Offset(0, 1, 0), BlockIds.Air));
        g.Wait(() => g.Block(gone) == BlockIds.Air, "das Laub ist fort, der Schwarm auch");
        g.Server.PassDaysForTest(Swarms.HangDays);
        Assert.Equal(0, g.Server.SwarmsForTest().Length, "nach vier Tagen zieht er weiter");

        // lange fort: Was damals auszog, ist längst weg, im Stock lebt der Rest und wächst wieder
        g.Server.SetHiveForTest(g.At, 20_000, Many(Frames.Full, 8));
        g.Server.PassDaysForTest(Swarms.UrgeDays + Swarms.HangDays + 2);
        Assert.True(g.Hive(g.At).Bees is > 14_000 and < 20_000 && g.Block(branch) == BlockIds.Air, "nachgewachsen, keine alte Traube");
    }
}
