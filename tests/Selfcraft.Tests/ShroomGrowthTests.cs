using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Pilzzucht: Was aus der Brut wird – Anlauf, Schübe, Feuchte, Wärme, Dunkelheit und das Ende – auf jedem Boden.</summary>
public static class ShroomGrowthTests
{
    private static readonly Mushroom Bolete = ShroomFarmTests.Kind("bolete"), WineCap = ShroomFarmTests.Kind("wine_cap"), Field = ShroomFarmTests.Kind("field_mushroom"),
        Shiitake = ShroomFarmTests.Kind("shiitake"), Honey = ShroomFarmTests.Kind("honey_fungus"), Puffball = ShroomFarmTests.Kind("puffball");

    private static HostRhythm LogRhythm => ShroomFarm.RhythmOf(MyceliumHost.LaidLog);
    private static int LogDays => (int)LogRhythm.RunUp;
    private static int BedDays => (int)ShroomFarm.RhythmOf(MyceliumHost.StrawBed).RunUp;

    private static readonly MyceliumHost[] Laid = [MyceliumHost.LaidLog, MyceliumHost.StrawBed, MyceliumHost.Box];

    // ---------------- Zahlen und Texte ----------------

    [Test]
    public static void EveryKindRunsThroughItsRhythmOnEveryHostItLikes()
    {
        const long seed = 4711;
        foreach (var kind in Mushrooms.All)
        {
            Assert.True(kind.Diet != ShroomDiet.None && ShroomFarm.Where(kind).Length > 15, $"{kind.Key}: irgendwo lässt sie sich ziehen");
            foreach (var host in Laid.Where(h => ShroomFarm.Fits(kind, h)).Append(MyceliumHost.Ground))
            {
                var rhythm = ShroomFarm.RhythmOf(host);
                var life = ShroomFarm.LifeOf(seed, kind, host);
                Assert.True(rhythm.Rest > 0 ? life.RestDays == rhythm.Rest : life.RestDays >= ShroomFarm.WildRestLeast * rhythm.Share && life.RestDays <= ShroomFarm.WildRestMost * rhythm.Share, $"{kind.Key} auf {host}: ruht {life.RestDays} Tage");
                var m = Mycelium.Planted(kind, new BlockPos(3, 60, 3), host, life, 100, rhythm.RunUp, rhythm.Flushes);
                double day = 100, first = 0;
                int flushes = 0;
                for (; flushes < 8; day++)
                {
                    var turn = m.Next(life, day, 15, _ => true);
                    if (turn == MyceliumTurn.Spent) break;
                    if (turn != MyceliumTurn.Bear) continue;
                    if (flushes++ == 0) first = day - 100;
                    m.Bear(life, [new ShroomFruit(m.Pos)], day, 0);
                    m.Picked(m.Pos, day);
                }
                Assert.Equal(rhythm.RunUp, first, $"{kind.Key} auf {host}: Tage bis zum ersten Schub");
                Assert.Equal(rhythm.Flushes < 0 ? 8 : rhythm.Flushes, flushes, $"{kind.Key} auf {host}: Schübe");
            }
        }
    }

    /// <summary>Gleichgewicht: Ein Kasten macht je Tag etwa so satt wie ein Acker mit Möhren, ein Stamm rund ein Drittel davon, ein Strohbeet liegt nahe am Stamm.</summary>
    [Test]
    public static void ABoxFeedsLikeAFieldOfCarrotsAndALogAThirdOfIt()
    {
        const int daysPerMonth = 9; // die Vorgabe jeder Welt
        var carrot = Farming.Carrot;
        double field = carrot.RipeAvg / (carrot.GrowthMonths * daysPerMonth) * ItemRegistry.Get(ItemIds.Carrot).Food!.Satiety;
        double Share(HostRhythm r) => r.PerDay(15) * StuffItems.MushroomSatiety / field;
        double box = Share(ShroomFarm.RhythmOf(MyceliumHost.Box)), log = Share(ShroomFarm.RhythmOf(MyceliumHost.LaidLog)), bed = Share(ShroomFarm.RhythmOf(MyceliumHost.StrawBed)), bag = Share(ShroomFarm.BagRhythm);
        Assert.True(box is > 0.85 and < 1.15, $"Kasten {box:P0} vom Acker ({field:0} Sättigung je Tag)");
        Assert.True(log is > 0.25 and < 0.4, $"Stamm {log:P0}");
        Assert.True(bed > log && bed < 0.5, $"Strohbeet {bed:P0}");
        Assert.True(bag is > 0.85 and < 1.3, $"ein einzelner Zuchtsack {bag:P0}");
    }

    /// <summary>Boden und Stufe stehen im Infofeld; was eine Art bewirkt, darf keiner dieser Texte verraten.</summary>
    [Test]
    public static void TheTextsSayWhereAndHowLongButNotWhatAKindDoes()
    {
        foreach (var alike in Mushrooms.All.GroupBy(k => (k.Diet, k.Wood)))
            Assert.Equal(1, alike.Select(ShroomFarm.Where).Distinct().Count(), $"{alike.Key}: Arten vom selben Boden haben denselben Text");
        Assert.Equal("wächst nur in der Erde neben lebenden Bäumen", ShroomFarm.Where(Bolete), "Steinpilz");
        Assert.Equal("wächst nur im Grasboden unter freiem Himmel und im Strohbeet", ShroomFarm.Where(WineCap), "Riesenträuschling");
        Assert.Equal("wächst nur auf liegenden Stämmen von Laubbäumen", ShroomFarm.Where(Shiitake), "Shiitake");
        foreach (var kind in Mushrooms.All)
        {
            string name = SpawnItems.NameOf(kind);
            Assert.Equal($"{name} breitet sich aus, noch 12 Tage · noch 4 Schübe", ShroomFarm.Text(new(kind.Id, ShroomStage.Spreading, 11.2f, 0, 4, 0)), "Anlauf");
            Assert.Equal($"{name}: ein Pilz, noch 1 Tag · noch ein Schub", ShroomFarm.Text(new(kind.Id, ShroomStage.Bearing, 0.4f, 0, 1, 1)), "trägt");
            Assert.Equal($"{name}: 5 Pilze", ShroomFarm.Text(new(kind.Id, ShroomStage.Bearing, 0, 0, -1, 5)), "vergeht nie");
            Assert.Equal($"{name} ruht, noch 6 Tage\nSteht still: zu kalt, zu trocken, zu hell", ShroomFarm.Text(new(kind.Id, ShroomStage.Resting, 6, ShroomStop.Cold | ShroomStop.Dry | ShroomStop.Bright, 0, 0)), "ruht");
        }
        Assert.Equal("", ShroomFarm.Text(default), "nichts");
    }

    // ---------------- in der Welt ----------------

    private static BlockPos[] Around(BlockPos at, int r) => [.. from z in Enumerable.Range(-r, 2 * r + 1) from x in Enumerable.Range(-r, 2 * r + 1) select at.Offset(x, 0, z)];

    /// <summary>Gibt Anna etwas in die Hand und benutzt den Block.</summary>
    private static void Use(Rig rig, BlockPos pos, ItemStack held, Func<bool> done, string what)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (!held.IsEmpty) rig.Server.SetSlotForTest("Anna", 0, held);
        rig.Client.SelectSlot(0);
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0] is var now && now.Id == held.Id && now.Count == held.Count && now.Extra == held.Extra, rig.Pump, "in der Hand");
        rig.Client.UseBlock(pos, false);
        Assert.Eventually(done, rig.Pump, what);
    }

    private static ShroomInfo Info(Rig rig, BlockPos pos) => rig.Server.FarmForTest(pos)?.Info ?? default;

    /// <summary>Die Pilze dieser Stelle, die wirklich in der Welt stehen.</summary>
    private static List<BlockPos> Standing(Rig rig, BlockPos spot, Mushroom kind) =>
        [.. rig.Server.MyceliaForTest(spot, 0).Where(m => m.Pos == spot).SelectMany(m => m.Fruits).Select(f => f.Pos).Where(p => Mushrooms.Of(rig.Server.BlockForTest(p)) == kind)];

    private static void LayBed(Rig rig, BlockPos earth, Mushroom kind)
    {
        var bed = earth.Offset(0, 1, 0);
        rig.Build((earth, BlockIds.Dirt), (bed, BlockIds.Air));
        Use(rig, earth, new(ItemIds.DryGrass, 16), () => rig.Block(bed) == ShroomBeds.Bed(4), "die erste Lage");
        for (int n = 2; n <= 4; n++)
        {
            rig.Client.UseBlock(bed, false);
            Assert.Eventually(() => rig.Block(bed) == ShroomBeds.Bed(n * 4), rig.Pump, $"Lage {n}");
        }
        Use(rig, bed, SpawnItems.Of(kind), () => Info(rig, bed).Stage == ShroomStage.Spreading, "Brut darauf: Das Geflecht breitet sich aus");
    }

    /// <summary>Beet: Es wird nass gehalten, trägt viermal und zerfällt zu zwei Kompost, der liegen bleibt.</summary>
    [Test]
    public static void ABedBearsFourTimesAndTurnsToCompost()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos bed = rig.At(2);
        LayBed(rig, rig.At(2, -1), WineCap);
        Assert.True(rig.Server.FarmForTest(bed) is { Moisture: < Farming.MinMoisture, Info.Stops: ShroomStop.Dry }, "frisch ausgelegt ist es trocken");
        var rhythm = ShroomFarm.RhythmOf(MyceliumHost.StrawBed);
        int runUp = (int)rhythm.RunUp;
        rig.Server.PassShroomDaysForTest(20, 0);
        Assert.True(Info(rig, bed) is { Stage: ShroomStage.Spreading } still && still.Days > runUp - 0.1f, $"trocken geschieht nichts: {Info(rig, bed)}");
        Use(rig, bed, new(ItemIds.BucketWater, 1, 10), () => rig.Client.Inventory[0].Id == ItemIds.Bucket && rig.Server.FarmForTest(bed)!.Value.Moisture > 0.98, "ein ganzer Eimer macht es nass");
        Assert.True(Info(rig, bed) is { Stops: ShroomStop.None } && ShroomBeds.LookOf(rig.Server.BlockForTest(bed)).Wet, "man sieht es");

        rig.Server.PassShroomDaysForTest(runUp / 2 + 1, 1);
        Assert.Equal(2, ShroomBeds.LookOf(rig.Server.BlockForTest(bed)).Web, "nach der halben Zeit feines Geflecht");
        rig.Server.PassShroomDaysForTest(runUp - runUp / 2 - 2, 1);
        Assert.True(Info(rig, bed) is { Stage: ShroomStage.Spreading, Days: <= 1.01f }, $"am Tag davor noch nichts: {Info(rig, bed)}");
        int picked = 0;
        for (int flush = 1; flush <= rhythm.Flushes; flush++)
        {
            int days = 0;
            for (; days < 30 && Info(rig, bed).Stage != ShroomStage.Bearing; days++) rig.Server.PassShroomDaysForTest(1, 1);
            var info = Info(rig, bed);
            Assert.True(info.Fruits >= rhythm.Least && info.Fruits <= rhythm.Most && info.Left == rhythm.Flushes - flush, $"Schub {flush} nach {days} Tagen: {info}");
            Assert.True(flush == 1 ? days == 1 : days >= 10 * rhythm.Share && days <= 20 * rhythm.Share + 1, $"Schub {flush}: {days} Tage");
            Assert.Eventually(() => rig.Client.Displays.TryGetValue(bed, out var shown) && ShroomBeds.FruitsIn(shown, ShroomBeds.BedSlots).Select(f => f.Spot).Distinct().Count() == info.Fruits
                && shown.Length == ShroomBeds.BedSlots + 1 + info.Fruits, rig.Pump, "jeder steht an seinem Platz auf dem Beet");
            picked += info.Fruits;
            int before = rig.Total(WineCap.Id);
            Use(rig, bed, ItemStack.Empty, () => rig.Client.Inventory.CountOf(WineCap.Id) == info.Fruits, "ein Griff pflückt alle");
        }
        Assert.True(picked >= rhythm.Flushes * rhythm.Least && picked <= rhythm.Flushes * rhythm.Most, $"zusammen {picked}");
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => rig.Block(bed) == BlockIds.GroundStorage && rig.Server.ContainerSlotsForTest(bed).Where(x => x.Id == ItemIds.Compost).Sum(x => x.Count) == 2, rig.Pump, "zwei Kompost liegen da");
        Assert.True(rig.Server.FarmForTest(bed) is null && rig.Server.MyceliaForTest(bed, 0).Count == 0, "die Stelle ist vergessen");
    }

    [Test]
    public static void ABrokenBedDropsItsMushroomsAndCompost()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos bed = rig.At(2);
        LayBed(rig, rig.At(2, -1), WineCap);
        rig.Server.PassShroomDaysForTest(BedDays, 1);
        int fruits = Info(rig, bed).Fruits;
        Assert.True(fruits >= 2, "trägt");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(bed);
        Assert.Eventually(() => rig.Block(bed) == BlockIds.Air && rig.Total(WineCap.Id) == fruits, rig.Pump, $"alle {fruits} fallen herunter");
        rig.Server.PassShroomDaysForTest(30, 1);
        Assert.True(rig.Server.FarmForTest(bed) is null && rig.Server.KeptMyceliaForTest() == 0, "nichts bleibt zurück");
    }

    /// <summary>Kasten: Er braucht Dunkelheit, trägt dreimal, und die leere Hand nimmt am Ende vier Kompost heraus.</summary>
    [Test]
    public static void TheBoxWantsDarknessAndKeepsItsCompost()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 12;
        BlockPos box = rig.At(2), lid = rig.At(2, 1);
        var walls = new[] { rig.At(3), rig.At(2, 0, 1), rig.At(2, 0, -1) };
        rig.Build([(rig.At(2, -1), BlockIds.Stone), (box, BlockIds.ShroomBox), .. walls.Select(p => (p, BlockIds.Stone))]);
        void Fill()
        {
            Use(rig, box, new(ItemIds.Compost, 4), () => rig.Client.Inventory[0].IsEmpty, "Kompost");
            Use(rig, box, new(ItemIds.Manure, 4), () => rig.Client.Inventory[0].IsEmpty, "Mist");
            Use(rig, box, SpawnItems.Of(Field), () => rig.Client.Inventory[0].IsEmpty, "Brut");
        }
        Fill();
        Assert.True(rig.Server.FarmForTest(box) is null, "ohne Erde darüber wächst nichts");
        foreach (int left in new[] { 2, 1, 0 })
            Use(rig, box, ItemStack.Empty, () => rig.Server.ContainerSlotsForTest(box).Count(x => !x.IsEmpty) == left, "die leere Hand nimmt das Oberste wieder heraus");
        Fill();
        Use(rig, box, new(BlockIds.Dirt, 1), () => Info(rig, box).Stage == ShroomStage.Spreading, "Erde darüber");
        Assert.True(Info(rig, box).Stops.HasFlag(ShroomStop.Bright), "unter freiem Himmel ist es zu hell");
        rig.Server.PassShroomDaysForTest(12, 1);
        Assert.Equal(ShroomStage.Spreading, Info(rig, box).Stage, "da wächst nichts");
        rig.Build((lid, BlockIds.Stone), (rig.At(1), BlockIds.Stone), (rig.At(1, 1), BlockIds.Stone));
        Assert.Equal(ShroomStop.None, Info(rig, box).Stops, "zugemauert ist es dunkel, und die fünf Grad im Keller genügen ihm");
        int days = 0, flushes = 0;
        for (; flushes < 3; flushes++)
        {
            for (days = 0; days < 20 && Info(rig, box).Stage != ShroomStage.Bearing; days++) rig.Server.PassShroomDaysForTest(1, 1);
            var info = Info(rig, box);
            var rhythm = ShroomFarm.RhythmOf(MyceliumHost.Box);
            Assert.True(info.Fruits >= rhythm.Least && info.Fruits <= rhythm.Most && days == (int)(flushes == 0 ? rhythm.RunUp : rhythm.Rest), $"Schub {flushes + 1}: {info.Fruits} Pilze nach {days} Tagen");
            rig.Build((rig.At(1), BlockIds.Air));
            Use(rig, box, ItemStack.Empty, () => rig.Client.Inventory.CountOf(Field.Id) == info.Fruits, "gepflückt");
            rig.Build((rig.At(1), BlockIds.Stone));
        }
        rig.Server.TendMyceliaForTest();
        rig.Build((rig.At(1), BlockIds.Air));
        Assert.True(rig.Server.ContainerSlotsForTest(box) is var slots && slots[ShroomBeds.BoxCompost] == new ItemStack(ItemIds.Compost, 4) && slots.Count(x => !x.IsEmpty) == 1, "die Füllung ist Kompost");
        Use(rig, box, ItemStack.Empty, () => rig.Client.Inventory.CountOf(ItemIds.Compost) == 4 && rig.Block(box) == BlockIds.ShroomBox, "vier Kompost, der Kasten bleibt");
    }

    private static void SealLog(Rig rig, BlockPos at, Mushroom kind)
    {
        ushort laid = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ), notched = ShroomLogs.Of(laid);
        rig.Build([.. Around(at.Offset(0, -1, 0), 2).Select(p => (p, Soil.Grass(Soil.DefaultTier))), .. Around(at, 1).Select(p => (p, BlockIds.Air)), .. Around(at.Offset(0, 1, 0), 1).Select(p => (p, BlockIds.Air))]);
        rig.Build((at, notched));
        rig.Server.SetShapedForTest(at, notched, ShroomLogs.Shape(LaidLogs.AlongZ, ShroomLogs.Notches.Length));
        Use(rig, at, SpawnItems.Of(kind), () => rig.Client.Inventory[0].IsEmpty, "Brut in die Kerben");
        Use(rig, at, new(ItemIds.Beeswax, 1), () => Info(rig, at).Stage == ShroomStage.Spreading, "versiegelt");
    }

    /// <summary>Am Stamm sitzen Baumpilze ringsum an der Rinde, andere obenauf und daneben; nach fünf Schüben ist er verbraucht.</summary>
    [Test]
    public static void ALogBearsOnItsFreeSidesAndRotsAway()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos at = rig.At(3);
        foreach (var kind in new[] { Shiitake, Honey })
        {
            rig.Server.SetBlocks((at, BlockIds.Air));
            SealLog(rig, at, kind);
            int flushes = 0;
            for (; flushes < 9; flushes++)
            {
                int days = 0;
                for (; days < 40 && rig.Server.FarmForTest(at) is { Info.Fruits: 0 }; days++) rig.Server.PassShroomDaysForTest(1, 1);
                var stand = Standing(rig, at, kind);
                if (stand.Count == 0) break;
                Assert.True(stand.Count <= 5 && (flushes == 0 ? days == LogDays : days >= 10 * LogRhythm.Share && days <= 20 * LogRhythm.Share + 1), $"{kind.Key}, Schub {flushes + 1}: {stand.Count} Pilze nach {days} Tagen");
                foreach (var p in stand)
                {
                    Assert.True(System.Math.Abs(p.X - at.X) + System.Math.Abs(p.Z - at.Z) + (p.Y - at.Y) == 1, $"{kind.Key}: gleich am Stamm");
                    if (!kind.OnTrunk) continue;
                    var (dx, dz) = Facings.Dir(Mushrooms.Side(rig.Server.BlockForTest(p)));
                    Assert.Equal(at, p.Offset(dx, 0, dz), $"{kind.Key}: an der Rinde");
                }
                rig.Server.ClearInventoryForTest("Anna");
                rig.Server.SetBlocks([.. stand.Select(p => (p, BlockIds.Air))]);
                rig.Server.TendMyceliaForTest();
            }
            Assert.Equal(LogRhythm.Flushes, flushes, $"{kind.Key}: Schübe");
            Assert.True(rig.Server.BlockForTest(at) == BlockIds.GroundStorage && rig.Server.ContainerSlotsForTest(at).Where(x => x.Id == ItemIds.Compost).Sum(x => x.Count) == 2, $"{kind.Key}: Kompost statt des Stamms");
        }
    }

    [Test]
    public static void AFelledLogLetsItsShelvesFall()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos at = rig.At(3);
        SealLog(rig, at, Shiitake);
        rig.Server.PassShroomDaysForTest(LogDays, 1);
        int fruits = Info(rig, at).Fruits;
        Assert.True(fruits >= 1, "trägt");
        rig.Hold(ItemIds.StoneAxe, 1);
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air && rig.Total(Shiitake.Id) == fruits, rig.Pump, $"alle {fruits} fallen herunter");
        Assert.True(rig.Server.FarmForTest(at) is null, "die Stelle ist weg");
    }

    /// <summary>In der Erde: neben einem lebenden Baum, der mit ihr lebt und stirbt; Arten der Wiese unter freiem Himmel.</summary>
    [Test]
    public static void SpawnInTheEarthLivesWithItsTree()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos o = rig.At(4, -1), by = o.Offset(-2, 0, 0), far = o.Offset(-3, 0, 1), tree = o.Offset(0, 1, 0);
        rig.Build([.. Enumerable.Range(1, 5).SelectMany(y => Around(o.Offset(0, y, 0), 7)).Select(p => (p, BlockIds.Air)), .. Around(o, 7).Select(p => (p, Soil.Grass(Soil.DefaultTier)))]); // Platz für die Pilze, auch wo der Start am Hang liegt
        rig.Build([.. Enumerable.Range(0, 5).Select(y => (tree.Offset(0, y, 0), BlockIds.Log))]);
        var world = rig.Client.World;
        Assert.True(ShroomFarm.WhyNot(world, by, Bolete) is null, "zwei Blöcke neben dem Stamm");
        Assert.Equal(ShroomFarm.Where(Bolete), ShroomFarm.WhyNot(world, far, Bolete), "drei sind zu weit");
        Assert.Equal(ShroomFarm.Where(Shiitake), ShroomFarm.WhyNot(world, by, Shiitake), "Shiitake lebt nicht in der Erde");
        Assert.True(ShroomFarm.WhyNot(world, by, Puffball) is null && ShroomFarm.WhyNot(world, tree, Bolete) == "", "Wiesenpilze in jedem offenen Grasboden; ein Stamm ist kein Boden");

        rig.Server.SetSlotForTest("Anna", 0, SpawnItems.Of(Bolete, 3));
        var wait = System.Diagnostics.Stopwatch.StartNew();
        Use(rig, far, SpawnItems.Of(Bolete, 3), () => wait.Elapsed.TotalSeconds > 0.6, "zu weit weg");
        Assert.True(rig.Client.Inventory[0].Count == 3 && rig.Server.FarmForTest(far) is null, "der Boden nimmt sie nicht an");
        Use(rig, by, SpawnItems.Of(Bolete, 3), () => rig.Client.Inventory[0].Count == 2 && Info(rig, by) is { Stage: ShroomStage.Spreading, Left: -1 }, "eine Portion in die Erde");
        var second = by.Offset(0, 0, 1);
        rig.Client.WatchShrooms(second, 1);
        Assert.Eventually(() => rig.Client.WatchedShrooms is { } told && told.Pos == second && told.Info.Stops == ShroomStop.Crowded, rig.Pump, "so nah lebt schon eine Stelle derselben Art, das Infofeld sagt es");
        rig.Client.WatchShrooms(by, 1);
        Assert.Eventually(() => rig.Client.WatchedShrooms is { } told && told.Pos == by && told.Info is { Stage: ShroomStage.Spreading, Days: > 107 }, rig.Pump, "und hier, wie lange es dauert");

        rig.Server.PassShroomDaysForTest(107, 1);
        Assert.Equal(ShroomStage.Spreading, Info(rig, by).Stage, "nach 107 Tagen noch nichts");
        rig.Server.PassShroomDaysForTest(1, 1);
        var stand = Standing(rig, by, Bolete);
        Assert.True(Info(rig, by).Stage == ShroomStage.Bearing && stand.Count >= 1, $"am 108. stehen Pilze: {Info(rig, by)}");
        rig.Hold(ItemIds.StoneAxe, 1);
        rig.Client.RequestBreak(tree);
        Assert.Eventually(() => rig.Block(tree.Offset(0, 4, 0)) == BlockIds.Air, rig.Pump, "gefällt");
        Assert.True(rig.Server.FarmForTest(by) is null && rig.Server.MyceliaForTest(by, 0).Count == 0, "mit dem Baum stirbt das Geflecht");
        Assert.True(stand.All(p => Mushrooms.Of(rig.Server.BlockForTest(p)) == Bolete), "die Pilze, die schon stehen, bleiben stehen");
    }

    /// <summary>Beide Seiten der Grenze: Dem Kasten genügen die 5 °C eines Kellers, Stroh braucht mehr; darunter ruht beides.</summary>
    [Test]
    public static void FiveDegreesAreEnoughForTheBoxOnly()
    {
        foreach (var (air, box, others) in new[] { (4.8, false, false), (5.0, true, false), (5.2, true, true) })
            foreach (var host in Enum.GetValues<MyceliumHost>())
                Assert.Equal(host == MyceliumHost.Box ? box : others, ShroomFarm.IsWarm(host, air), $"{host} bei {air} °C");
        Assert.True(ShroomFarm.IsWarm(MyceliumHost.Box, Farming.CellarTemperature), "so kühl ist ein Keller");

        using var rig = new Rig();
        BlockPos box5 = rig.At(2, 0, 2), bed = rig.At(3, 0, -2);
        LayBed(rig, bed.Offset(0, -1, 0), WineCap);
        rig.Build([.. Around(box5, 1).Select(p => (p, BlockIds.Stone)), .. Around(box5.Offset(0, 1, 0), 1).Select(p => (p, BlockIds.Stone)), .. Around(box5.Offset(0, -1, 0), 1).Select(p => (p, BlockIds.Stone))]);
        rig.Build((box5, BlockIds.ShroomBox));
        foreach (var (slot, item) in new[] { (ShroomBeds.BoxCompost, new ItemStack(ItemIds.Compost, 4)), (ShroomBeds.BoxManure, new(ItemIds.Manure, 4)), (ShroomBeds.BoxSpawn, SpawnItems.Of(Field)), (ShroomBeds.BoxEarth, new(BlockIds.Dirt, 1)) })
            rig.Server.PutInContainerForTest(box5, slot, item);
        rig.Server.PlantFarmForTest(Field.Id, box5, MyceliumHost.Box);
        double Left(BlockPos p) => Info(rig, p).Days;
        double boxDays = Left(box5), bedDays = Left(bed);
        foreach (var (air, counts) in new[] { (4.8, (0, 0)), (5.0, (2, 0)), (5.2, (2, 2)) })
        {
            rig.Server.AirTemperatureForTest = air;
            rig.Server.PassShroomDaysForTest(2, 1);
            var (b, s) = (boxDays - Left(box5), bedDays - Left(bed));
            Assert.True(System.Math.Abs(b - counts.Item1) < 1.1 && System.Math.Abs(s - counts.Item2) < 1.1 && b > 1 == counts.Item1 > 0 && s > 1 == counts.Item2 > 0, $"zwei Tage bei {air} °C: Kasten {b:0.0}, Beet {s:0.0}, {Info(rig, box5)}");
            (boxDays, bedDays) = (Left(box5), Left(bed));
        }
    }

    [Test]
    public static void FrostTakesTheMushroomsAndTheSpawnSurvives()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        BlockPos bed = rig.At(2);
        LayBed(rig, rig.At(2, -1), WineCap);
        rig.Server.PassShroomDaysForTest(BedDays, 1);
        Assert.Equal(ShroomStage.Bearing, Info(rig, bed).Stage, "trägt");
        rig.Server.AirTemperatureForTest = -2;
        rig.Server.TendMyceliaForTest();
        Assert.True(Info(rig, bed) is { Stage: ShroomStage.Resting, Fruits: 0, Left: 3 } info && info.Stops.HasFlag(ShroomStop.Cold), $"erfroren, ein Schub ist verloren: {Info(rig, bed)}");
        rig.Server.PassShroomDaysForTest(40, 1);
        Assert.Equal(ShroomStage.Resting, Info(rig, bed).Stage, "im Winter ruht es");
        rig.Server.AirTemperatureForTest = 4;
        rig.Server.PassShroomDaysForTest(30, 1);
        Assert.Equal(ShroomStage.Resting, Info(rig, bed).Stage, "bei vier Grad auch");
        rig.Server.AirTemperatureForTest = 8;
        rig.Server.PassShroomDaysForTest(20, 1);
        Assert.Equal(ShroomStage.Bearing, Info(rig, bed).Stage, "im Frühling geht es weiter");
        rig.Server.PassShroomDaysForTest(60, 1);
        Assert.True(Info(rig, bed).Left < 3, "wer nicht pflückt, verliert die Schübe");
    }

    /// <summary>Im Winter ruht der Kasten auch im Keller; ein geheizter Raum hält ihn am Leben, auch ein Feuer, das mittags nur brennt, wenn jemand da ist.</summary>
    [Test]
    public static void AHeatedRoomKeepsTheBoxGrowingInWinter()
    {
        using var g = new EstateTests.Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = -5;
        BlockPos o = g.At.Offset(0, 1, 2), fire = o, box = o.Offset(3, 0, 3);
        var room = from y in Enumerable.Range(-1, 5) from z in Enumerable.Range(-1, 6) from x in Enumerable.Range(-1, 6)
                   select (o.Offset(x, y, z), x is -1 or 4 || z is -1 or 4 || y is -1 or 3 ? BlockIds.Planks : BlockIds.Air);
        // Feuer macht auch hell: Ein Verschlag hält das Licht vom Kasten ab, die Wärme kommt trotzdem hin
        g.Build([.. room, (fire, BlockIds.Campfire), (box.Offset(-1, 0, 0), BlockIds.Planks), (box.Offset(0, 0, -1), BlockIds.Planks), (box, BlockIds.ShroomBox)]);
        g.Stand(o.Offset(2, 0, 2));
        void Give(ItemStack held)
        {
            g.Server.ClearInventoryForTest("Anna");
            g.Server.SetSlotForTest("Anna", 0, held);
            g.Anna.SelectSlot(0);
            Assert.True(g.Within(100, () => g.Anna.Inventory[0].Id == held.Id && g.Anna.Inventory[0].Count == held.Count), "in der Hand");
            g.Anna.UseBlock(box);
            Assert.True(g.Within(100, () => g.Anna.Inventory[0].IsEmpty), $"{ItemRegistry.Get(held.Id).Name} in den Kasten");
        }
        Give(new(ItemIds.Compost, 4));
        Give(new(ItemIds.Manure, 4));
        Give(SpawnItems.Of(Field));
        Give(new(BlockIds.Dirt, 1));
        ShroomInfo Now() => g.Server.FarmForTest(box)!.Value.Info;
        Assert.True(Now().Stops.HasFlag(ShroomStop.Cold), "ohne Feuer ist es zu kalt");
        g.Server.PassShroomDaysForTest(5, 1);
        Assert.True(Now().Days > ShroomFarm.RhythmOf(MyceliumHost.Box).RunUp - 0.1, $"kein Tag zählt: {Now()}");
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        Assert.True(g.Within(20 * 60, () => !Now().Stops.HasFlag(ShroomStop.Cold)), "das Feuer heizt den Raum über fünf Grad");
        Assert.Equal(ShroomStop.None, Now().Stops, "und hinter dem Verschlag bleibt es dunkel genug");
        float before = Now().Days;
        double start = g.Server.TotalDays;
        while (g.Server.TotalDays - start < 2.2) // in kleinen Schritten, wie jemand, der dabeibleibt
        {
            g.Server.PassDaysForTest(0.05);
            g.Ticks(4);
            g.Server.TendMyceliaForTest();
        }
        Assert.True(before - Now().Days >= 1.9f, $"zwei warme Mittage zählen: vorher {before:0.0}, jetzt {Now().Days:0.0}");
    }

    /// <summary>Ein Beet, das man allein lässt, holt nach; im Spielstand bleiben Feuchte, Schübe und stehende Pilze.</summary>
    [Test]
    public static void FarmsSurviveSavingAndCatchUp()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos bed, log;
            ShroomInfo before, logBefore;
            using (var g = new EstateTests.Game(dir))
            {
                bed = g.At.Offset(2, 1, 0);
                log = g.At.Offset(2, 1, 4);
                g.Build([.. Around(bed.Offset(0, -1, 0), 2).Select(p => (p, BlockIds.Dirt)), .. Around(log.Offset(0, -1, 0), 1).Select(p => (p, BlockIds.Dirt)),
                    .. Around(log, 1).Select(p => (p, BlockIds.Air)), (bed, ShroomBeds.Bed(16))]);
                g.Server.PutInContainerForTest(bed, ShroomBeds.BedStraw, new(ItemIds.DryGrass, 16));
                ushort notched = ShroomLogs.Of(LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongX));
                g.Build((log, notched));
                g.Server.SetShapedForTest(log, notched, ShroomLogs.Shape(LaidLogs.AlongX, 6));
                g.Stand(g.At.Offset(0, 1, 2));
                foreach (var (pos, item) in new[] { (bed, SpawnItems.Of(WineCap)), (log, SpawnItems.Of(Shiitake)), (log, new ItemStack(ItemIds.Beeswax, 1)) })
                {
                    g.Server.SetSlotForTest("Anna", 0, item);
                    g.Anna.SelectSlot(0);
                    Assert.True(g.Within(100, () => g.Anna.Inventory[0].Id == item.Id), "in der Hand");
                    g.Anna.UseBlock(pos);
                    Assert.True(g.Within(100, () => g.Anna.Inventory[0].IsEmpty), "eingesetzt");
                }
                g.Server.PassShroomDaysForTest(LogDays, 1);
                (before, logBefore) = (g.Server.FarmForTest(bed)!.Value.Info, g.Server.FarmForTest(log)!.Value.Info);
                Assert.True(before.Fruits > 0 && logBefore.Fruits > 0, $"beide tragen: {before}, {logBefore}");
            }
            using (var g = new EstateTests.Game(dir))
            {
                Assert.True(g.Within(600, () => g.Server.FarmForTest(bed) is not null && g.Server.FarmForTest(log) is not null && g.Anna.World.HasChunk(log.Chunk)), "geladen");
                g.Server.TendMyceliaForTest();
                var (now, logNow) = (g.Server.FarmForTest(bed)!.Value, g.Server.FarmForTest(log)!.Value);
                Assert.True(now.Info.Kind == WineCap.Id && now.Info.Fruits == before.Fruits && now.Info.Left == before.Left && now.Moisture > 0.1, $"wie vorher: {before}, {now}");
                Assert.True(logNow.Info.Kind == Shiitake.Id && logNow.Info.Fruits == logBefore.Fruits, $"auch am Stamm: {logBefore}, {logNow}");
                Assert.Equal(logBefore.Fruits, (byte)Around(log, 1).Count(p => Mushrooms.Of(g.Server.BlockForTest(p)) == Shiitake), "und sie stehen in der Welt");
                g.Server.PassDaysForTest(60);
                g.Server.TendMyceliaForTest();
                Assert.True(g.Server.FarmForTest(bed) is { Info.Fruits: 0 }, "die alten Pilze sind vergangen, auch wenn niemand dabei war");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
