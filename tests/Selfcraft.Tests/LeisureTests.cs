using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Leisure: Springbrunnen, Glasbecken, Schneemann und Eisfiguren, Feuerwerk, Sonnenuhr, Windspiel, Vogelbad.</summary>
public static class LeisureTests
{
    private const int Top = 2;

    private static IEnumerable<BlockDef> Blocks => BlockRegistry.All.Where(d => LeisureIds.Is(d.Id));

    private static Rig OnFloor(ushort floor = BlockIds.Stone)
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 12) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), floor)]);
        return rig;
    }

    private static void Use(this Rig rig, BlockPos at, ushort hand, int count = 1, bool sneak = false)
    {
        rig.Put(hand, count, sneak);
        rig.Client.UseBlock(at, sneak);
    }

    private static void Put(this Rig rig, ushort hand, int count = 1, bool sneak = false)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (hand == ItemIds.BucketWater) rig.Server.SetSlotForTest("Anna", 0, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.BucketLiters));
        else if (hand != 0) rig.Server.SetSlotForTest("Anna", 0, new ItemStack(hand, count));
        rig.Client.SelectSlot(0);
        rig.Stand(sneak);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == hand && (hand == 0 || rig.Client.Inventory[0].Count == count), rig.Pump, "in der Hand");
    }

    private static void Becomes(this Rig rig, BlockPos at, ushort id, string what) => Assert.Eventually(() => rig.Block(at) == id, rig.Pump, what);

    private static void Says(this Rig rig, string part) => Assert.Eventually(() => rig.Chats.Any(c => c.Contains(part)), rig.Pump, $"sagt „{part}“");

    private static bool Shows(this Rig rig, BlockPos at, Func<ItemStack[], bool> what) => rig.Client.Displays.TryGetValue(at, out var shown) && what(shown);

    // ---------------- Listen und Formen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        var pack = ContentPacks.Of(ContentId.Leisure);
        foreach (var b in Blocks)
        {
            ushort item = LeisureIds.ItemOf(b.Id);
            Assert.True(b.Name.Length > 2 && item != 0, $"{b.Key}: Name und Gegenstand");
            Assert.True(ContentPacks.Owner(b.Id)!.Id == ContentId.Leisure, $"{b.Key}: gehört dem Paket");
            bool snow = LeisureIds.IsBall(b.Id) || LeisureIds.IsSnowman(b.Id);
            if (!snow) Assert.True(made.Contains(item), $"{b.Name}: Rezept");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            if (LeisureIds.FacingBase(b.Id) != 0)
                Assert.True(Facings.Has(b.Id) && Facings.Make(Facings.Base(b.Id), Facings.Of(b.Id)) == b.Id && Facings.Of(b.Id) == LeisureIds.Facing(b.Id), $"{b.Key}: Richtung");
            if (!LeisureIds.IsSnowman(b.Id))
                Assert.True((LeisureIds.Joins(b.Id) ? Models.Connected(b.Id, LeisureIds.IsBasin(b.Id) ? LeisureShapes.InPool : 0) : LeisureIds.IsBall(b.Id) ? Models.LeisureBall(b.Id) : Models.Block(b.Id)) is { Count: > 0 }, $"{b.Key}: Form");
            if (item != b.Id) continue;
            Assert.True(Models.Item(b.Id).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.True(pack.Explains(b.Id) && pack.Source(b.Id) is { Length: > 20 }, $"{b.Name}: Kurztext");
        }
        foreach (var d in ItemRegistry.All.Where(d => LeisureIds.IsItem(d.Id)))
        {
            Assert.True(made.Contains(d.Id) || LeisureIds.IsLive(d.Id), $"{d.Name}: Rezept");
            Assert.True(Models.Item(d.Id).Indices.Count > 0 && pack.Source(d.Id) is { Length: > 20 }, $"{d.Name}: Form und Herkunft");
        }
        var names = listed.Where(id => LeisureIds.Is(id) || LeisureIds.IsItem(id)).Select(id => ItemRegistry.Get(id).Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count(), "kein Name doppelt: " + string.Join(", ", names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)));
        Console.WriteLine($"  {Blocks.Count()} Blöcke, {names.Count} Dinge zum Anfassen, {pack.Recipes().Count()} Rezepte");
    }

    /// <summary>Alles, was das Spiel zusammensetzt, ohne zwei Flächen in einer Ebene: Becken in jeder Nachbarschaft, Zierat, Schneemänner, Windspiele, Rad, Vogel.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        void Look(string name, IReadOnlyList<ModelBox> boxes)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            found.AddRange(FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")]).Take(1).Select(h => $"{name}: {h}"));
        }
        foreach (ushort id in (ushort[])[LeisureIds.Basin, LeisureIds.Basin + 3, LeisureIds.Basin + 20, LeisureIds.Column, LeisureIds.Bowl, LeisureIds.Bowl + 3, LeisureIds.Nozzle, LeisureIds.Nozzle + 4, LeisureIds.Spout, LeisureIds.Spout + 80, LeisureIds.Tank, LeisureIds.Cord])
            foreach (int mask in Neighbourhoods(id)) Look($"{BlockRegistry.Get(id).Name} {mask}", Models.Connected(id, mask));
        for (int k = 0; k < 3; k++) foreach (var (part, _, _) in Models.ChimeParts((ChimeKind)k)) Look($"Windspiel {k}", part);
        for (int k = 0; k < 3; k++) foreach (var part in Models.BathBird(k)) Look($"Vogel {k}", part);
        for (int f = 0; f < LeisureIds.TankFrames; f++) Look("Deckel", Models.TankLid(f));
        Look("Feuerrad", Models.FireWheel());
        foreach (double melt in (double[])[0, 0.35, 0.8]) Look($"Schneemann {melt}", Models.SnowmanShape(SnowmanLook.Plain with { Melt = melt }));
        ushort[] decor = [LeisureIds.TankChest, LeisureIds.TankTower, LeisureIds.TankRoot, LeisureIds.TankJar];
        foreach (ushort d in decor) Look(ItemRegistry.Get(d).Name, Models.TankDecorAt(d, 8, 3, 8, 6.6f, 8.5f));
        Look("Boden", Models.TankInside(new TankView(BlockIds.Gravel, [0, 0, 0, 0], [0, 0, 0], 1, 0, true), 0, 5));
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')])) Console.WriteLine("    " + g.First());
        Assert.True(found.Count == 0, $"{found.Count} flimmernde Paare: " + string.Join("; ", found.Take(6)));
    }

    /// <summary>Masken, die in der Welt vorkommen: 300 gewürfelte Nachbarschaften.</summary>
    private static IEnumerable<int> Neighbourhoods(ushort id)
    {
        var rng = new Random(7);
        ushort[] others = LeisureIds.IsTank(id) ? [0, id] : LeisureIds.IsCord(id) ? [0, id, LeisureIds.Rocket] : LeisureIds.IsSpout(id) ? [0, BlockIds.WaterPipe] : [0, LeisureIds.Basin, LeisureIds.Basin, LeisureIds.Column];
        var seen = new HashSet<int>();
        for (int i = 0; i < 300; i++)
        {
            var near = new Dictionary<(int, int, int), ushort>();
            int mask = LeisureShapes.Mask(id, (x, y, z) => near.TryGetValue((x, y, z), out ushort there) ? there : near[(x, y, z)] = others[rng.Next(others.Length)]);
            if (seen.Add(mask)) yield return mask;
        }
    }

    // ---------------- Springbrunnen ----------------

    [Test]
    public static void AFountainRunsOnPumpedWaterAndFreezes()
    {
        using var rig = new Rig();
        ControlsTests.Garden(rig); // Becken, Windpumpe und Rohr bis Feld 5
        ushort basin = LeisureIds.Basin, column = LeisureIds.Column, bowl = LeisureIds.Bowl, nozzle = LeisureIds.Nozzle;
        var heart = rig.At(6, 0, 3);
        rig.Build([(rig.At(5, 0, 1), BlockIds.WaterPipe), (rig.At(5, 0, 2), BlockIds.WaterPipe), .. from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(0, 3) let p = heart.Offset(x, 0, z) where (x, z) != (0, 1) select (p, basin),
            (heart.Offset(0, 0, 1), column), (heart.Offset(0, 1, 1), column), (heart.Offset(0, 2, 1), bowl)]);
        var (corner, top) = (heart.Offset(1, 0, 2), heart.Offset(0, 2, 1));
        Assert.Eventually(() => rig.Block(corner) == LeisureIds.With(basin, FountainState.Running) && rig.Block(top) == LeisureIds.With(bowl, FountainState.Running), rig.Pump, "Wasser steigt durch die Säule in die Schale, das ganze Becken läuft");
        // ein Speier an der Säule und eine Düse im Becken
        rig.Build((heart.Offset(0, 0, 1), nozzle));
        Assert.Eventually(() => rig.Block(heart.Offset(0, 0, 1)) == LeisureIds.With(nozzle, FountainState.Running), rig.Pump, "die Düse sprüht");
        rig.Put(0);
        rig.Client.SendMove(new Vec3d(heart.X + 0.5, heart.Y, heart.Z - 1.5), 0, 0);
        rig.Client.UseBlock(heart.Offset(0, 0, 1));
        rig.Becomes(heart.Offset(0, 0, 1), LeisureIds.With(LeisureIds.With(nozzle, FountainState.Running), JetShape.Crown), "Rechtsklick: nächstes Wasserbild");
        rig.Server.AirTemperatureForTest = -8;
        Assert.Eventually(() => rig.Block(corner) == LeisureIds.With(basin, FountainState.Frozen) && LeisureIds.StateOf(rig.Block(heart.Offset(0, 0, 1))) == FountainState.Frozen, rig.Pump, "bei Frost steht Eis");
        rig.Server.AirTemperatureForTest = 15;
        Assert.Eventually(() => rig.Block(corner) == LeisureIds.With(basin, FountainState.Running), rig.Pump, "getaut läuft er wieder");
        rig.Build((rig.At(5, 0, 1), BlockIds.Air));
        Assert.Eventually(() => rig.Block(corner) == LeisureIds.With(basin, FountainState.Filled), rig.Pump, "ohne Zufluss steht das Wasser still im Becken");
        var body = Bulk.Boxes(rig.Client.World, corner.X, corner.Y, corner.Z, rig.Block(corner));
        Assert.True(body.Any(b => b.Y1 >= 8) && body.Count < 5, "zwei Ränder und ein Boden, in der Mitte watet man");
    }

    [Test]
    public static void ABucketFillsAndEmptiesAPoolAndAWallHoldsASpout()
    {
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = 15;
        ushort basin = LeisureIds.Basin + 4, full = LeisureIds.With(basin, FountainState.Filled);
        rig.Build((rig.At(2), basin), (rig.At(3), basin), (rig.At(3, 0, 1), basin));
        rig.Use(rig.At(2), ItemIds.BucketWater);
        Assert.Eventually(() => rig.Block(rig.At(3, 0, 1)) == full, rig.Pump, "ein Eimer füllt das ganze Becken");
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.Bucket, rig.Pump, "der Eimer ist leer");
        rig.Use(rig.At(3), ItemIds.Bucket);
        rig.Becomes(rig.At(2), basin, "ausgeschöpft");
        // Speier an der Wand: fällt mit ihr, das Stück bleibt
        rig.Build((rig.At(3, 1, -1), BlockIds.Planks), (rig.At(3, 0, -1), BlockIds.Stone));
        rig.Put(LeisureIds.Spout, 1);
        rig.Client.RequestPlace(rig.At(2, 1, -1), 1);
        Assert.Eventually(() => LeisureIds.IsSpout(rig.Block(rig.At(2, 1, -1))), rig.Pump, "der Speier sitzt an der Wand");
        rig.Client.RequestBreak(rig.At(3, 1, -1));
        rig.Becomes(rig.At(2, 1, -1), BlockIds.Air, "ohne Wand fällt er");
        Assert.Equal(1, rig.Settled(LeisureIds.Spout), "und liegt da");
        foreach (var (part, drop) in ((ushort, ushort)[])[(full, basin), ((ushort)(LeisureIds.Spout + 6), LeisureIds.Spout), ((ushort)(LeisureIds.Nozzle + 7), LeisureIds.Nozzle)])
            Assert.Equal(drop, BlockRegistry.Get(part).Drop, "gibt das trockene Stück");
    }

    // ---------------- Glasbecken ----------------

    [Test]
    public static void AnAquariumGrowsTogetherAndKeepsFish()
    {
        using var rig = OnFloor();
        ushort tank = LeisureIds.Tank;
        var (a, b) = (rig.At(2), rig.At(3));
        rig.Build((a, tank), (b, tank));
        ushort minnow = Fishes.All.OrderBy(f => f.Length).First().Item, big = Fishes.All.OrderByDescending(f => f.Length).First().Item;
        rig.Use(a, minnow);
        rig.Says("Erst Wasser hinein");
        rig.Use(a, ItemIds.BucketWater);
        Assert.Eventually(() => rig.Server.LeisureForTest(b) is { Setting: LeisureRules.TankFull / 2 } && rig.Shows(a, s => Math.Abs(LeisureRules.View(s).Water - 0.5) < 0.01), rig.Pump, "ein Eimer steht in beiden Blöcken halb hoch");
        rig.Use(b, ItemIds.BucketWater);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.View(s).Water == 1), rig.Pump, "zwei Eimer: voll");
        rig.Use(a, BlockIds.Gravel, 2);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.View(s).Ground == BlockIds.Gravel) && rig.Client.Inventory[0].Count == 1, rig.Pump, "Kies am Boden");
        rig.Use(a, LeisureIds.TankChest);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.View(s).Decor[0] == LeisureIds.TankChest), rig.Pump, "die Truhe steht darin");
        rig.Use(a, minnow);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.View(s) is { Fed: false } v && v.Animals[0] == minnow), rig.Pump, "der Fisch schwimmt darin, hungrig");
        rig.Use(a, big);
        rig.Says("Blöcke lang sein");
        rig.Use(b, ItemIds.Worm);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.View(s).Fed), rig.Pump, "gefüttert im Nachbarblock, satt ist das ganze Becken");
        // trüb, dann Wasserwechsel
        rig.Server.SetLeisureForTest(a, progress: 0.9);
        rig.Server.SetLeisureForTest(b, progress: 0.9);
        Assert.Eventually(() => rig.Shows(a, s => LeisureRules.TankLine(LeisureRules.View(s), true).Contains("trüb")), rig.Pump, "trübes Wasser steht dran");
        rig.Use(a, ItemIds.BucketWater);
        Assert.Eventually(() => rig.Server.LeisureForTest(a) is { Progress: > 0.4 and < 0.5 }, rig.Pump, "ein Eimer auf zwei Blöcke: halb so trüb");
        // der Kescher holt ihn auch vom Nachbarblock aus wieder heraus
        rig.Use(b, ItemIds.ButterflyNet);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(minnow) == 1, rig.Pump, "wieder gefangen");
        // abgebaut fällt der Zierat heraus, das Wasser sinkt in das andere Becken
        rig.Client.RequestBreak(a);
        rig.Becomes(a, BlockIds.Air, "abgebaut");
        Assert.Eventually(() => rig.Total(LeisureIds.TankChest) == 1 && rig.Total(BlockIds.Gravel) == 1, rig.Pump, "Truhe und Kies sind wieder da");
    }

    [Test]
    public static void ATerrariumStaysDryAndFrogsAreCaughtAlive()
    {
        using var rig = OnFloor();
        var at = rig.At(2);
        rig.Build((at, LeisureIds.Tank + 2));
        ushort moth = (ushort)(ItemIds.Butterfly0 + 1);
        rig.Use(at, moth);
        Assert.Eventually(() => rig.Shows(at, s => LeisureRules.View(s).Animals[0] == moth), rig.Pump, "ein Falter sitzt darin");
        rig.Use(at, ItemIds.BucketWater);
        rig.Says("Er will es trocken");
        int frog = rig.Server.SpawnAnimalForTest(EntityKind.Frog, 0, rig.At(1, 0, 1).Center);
        Assert.Eventually(() => rig.Client.Entities.ContainsKey(frog), rig.Pump, "ein Frosch");
        rig.Put(ItemIds.ButterflyNet);
        for (int i = 0; i < 40 && rig.Client.Entities.TryGetValue(frog, out var e); i++)
        {
            rig.Client.SendMove(e.Position + new Vec3d(-0.8, 0, 0), 0, 0);
            rig.Client.Attack(frog);
            long until = rig.Server.TickForTest + 12;
            Assert.Eventually(() => rig.Server.TickForTest >= until || !rig.Client.Entities.ContainsKey(frog), rig.Pump, "ein Schlag");
        }
        Assert.Eventually(() => rig.Client.Inventory.CountOf(LeisureIds.LiveFrog) == 1, rig.Pump, "mit dem Kescher lebend gefangen");
        rig.Use(at, LeisureIds.LiveFrog);
        Assert.Eventually(() => rig.Shows(at, s => LeisureRules.View(s).Animals[1] == LeisureIds.LiveFrog), rig.Pump, "zieht dazu");
        rig.Use(rig.At(1, -1), LeisureIds.LiveFrog);
        Assert.Eventually(() => rig.Client.Entities.Values.Any(e => e.Kind == EntityKind.Frog) && rig.Client.Inventory[0].IsEmpty, rig.Pump, "ein anderer wird freigelassen");
    }

    // ---------------- Schnee und Eis ----------------

    [Test]
    public static void ASnowmanIsRolledStackedDressedAndMelts()
    {
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = -5;
        rig.Build([.. Enumerable.Range(1, 6).Select(x => (rig.At(x), SnowLayers.From)), .. Enumerable.Range(1, 6).Select(x => (rig.At(x, 0, 1), BlockIds.Air))]);
        rig.Use(rig.At(1), ThrownItems.Snowball, 2, sneak: true);
        rig.Becomes(rig.At(1), LeisureIds.Ball, "eine kleine Kugel liegt da");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "ein Schneeball ist verbraucht");
        for (int x = 1; x < 5; x++)
        {
            rig.Use(rig.At(x), 0);
            rig.Becomes(rig.At(x + 1), (ushort)(LeisureIds.Ball + x), $"rollt nach {x + 1} und wächst");
            Assert.True(rig.Block(rig.At(x)) == BlockIds.Air, "und lässt eine Spur im Schnee");
        }
        var at = rig.At(5);
        rig.Use(at, (ushort)(LeisureIds.Ball + 5));
        rig.Says("nicht größer");
        rig.Use(at, (ushort)(LeisureIds.Ball + 3));
        Assert.Eventually(() => LeisureIds.IsSnowman(rig.Block(at)) && LeisureIds.IsSnowmanTop(rig.Block(at.Offset(0, 1, 0))), rig.Pump, "aufgesetzt: zwei Blöcke hoch");
        rig.Use(at, ItemIds.Charcoal);
        rig.Says("fehlt noch der Kopf");
        rig.Use(at.Offset(0, 1, 0), LeisureIds.Ball + 1);
        Assert.Eventually(() => rig.Shows(at, s => Snowmen.View(s) is { Low: 4, Middle: 3, Head: 1 }), rig.Pump, "der Kopf");
        ushort hat = ItemRegistry.All.First(d => Snowmen.IsHat(d.Id)).Id, scarf = ItemRegistry.All.First(d => Snowmen.IsScarf(d.Id)).Id, nose = ItemRegistry.All.First(d => Snowmen.SlotFor(d.Id) == Snowmen.Nose).Id;
        foreach (ushort thing in (ushort[])[hat, scarf, nose, ItemIds.Charcoal, ItemIds.Charcoal, ItemIds.Stick, ItemIds.Stick])
        {
            rig.Use(at, thing);
            Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, $"{ItemRegistry.Get(thing).Name} angenommen");
        }
        Assert.Eventually(() => rig.Shows(at, s => Snowmen.View(s) is { Nose: true, Coal: 2, Arms: 2 } v && v.Hat == hat && v.Scarf == scarf), rig.Pump, "geschmückt");
        rig.Server.SetLeisureForTest(at, progress: 0.4);
        rig.Use(at, ThrownItems.Snowball);
        Assert.Eventually(() => rig.Server.LeisureForTest(at) is { Progress: < 0.3 }, rig.Pump, "ein Schneeball bessert ihn aus");
        // bei Wärme schmilzt er und lässt zurück, was er trug
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.AirTemperatureForTest = 20;
        rig.Server.SetLeisureForTest(at, progress: 0.9999, timer: 0.001);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air && rig.Block(at.Offset(0, 1, 0)) == BlockIds.Air, rig.Pump, "geschmolzen", 20_000);
        Assert.Eventually(() => rig.Total(hat) == 1 && rig.Total(scarf) == 1 && rig.Total(nose) == 1 && rig.Total(ItemIds.Stick) == 2, rig.Pump, "Hut, Schal, Nase und Arme liegen da");
        Assert.True(Snowmen.MeltPerHour(-3, false, false) == 0 && Snowmen.MeltPerHour(10, true, false) > Snowmen.MeltPerHour(10, false, false) && Snowmen.MeltPerHour(-3, false, true) < 0, "Frost hält ihn, Regen zehrt, Neuschnee bessert");
    }

    [Test]
    public static void IceFiguresAndBallsMeltStepByStep()
    {
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = -5;
        ushort bear = (ushort)(LeisureIds.Ice + (int)IceShape.Bear * 12);
        var (figure, ball) = (rig.At(3), rig.At(3, 0, 2));
        rig.Build((figure, (ushort)(bear + 2)), (ball, LeisureIds.Ball + 1));
        rig.Server.SetBlockTimerForTest(figure, 0);
        rig.Server.SetBlockTimerForTest(ball, 0);
        Assert.Eventually(() => rig.Server.BlockTimerHoursLeftForTest(figure) is > 1, rig.Pump, "bei Frost wird nur später nachgesehen");
        Assert.True(rig.Block(figure) == bear + 2 && rig.Block(ball) == LeisureIds.Ball + 1, "und nichts schmilzt");
        rig.Server.AirTemperatureForTest = 12;
        foreach (int left in (int[])[6, 10])
        {
            rig.Server.SetBlockTimerForTest(figure, 0);
            rig.Becomes(figure, (ushort)(bear + left), "eine Stufe kleiner, gleiche Richtung");
        }
        rig.Server.SetBlockTimerForTest(figure, 0);
        rig.Becomes(figure, BlockIds.Air, "fort");
        rig.Server.SetBlockTimerForTest(ball, 0);
        rig.Becomes(ball, LeisureIds.Ball, "die Kugel auch");
    }

    // ---------------- Feuerwerk ----------------

    [Test]
    public static void ACordLightsARowAndNothingGetsHurt()
    {
        using var rig = OnFloor();
        rig.Server.WeatherForce = Selfcraft.Core.Time.WeatherForce.Clear;
        var heard = new List<FireworkMsg>();
        void Pump() => rig.Client.Poll(e =>
        {
            if (e is ClientEvent.ContentNews { Msg: FireworkMsg f }) lock (heard) heard.Add(f);
        });
        ushort rocket = LeisureIds.RocketOf(BurstShape.Willow, 2);
        // Schnur im Haus aus Holz und Laub: nichts davon darf brennen
        var built = (from z in (int[])[-1, 1] from x in Enumerable.Range(2, 6) where (x, z) != (3, 1) select (Pos: rig.At(x, 0, z), Id: z < 0 ? BlockIds.Planks : BlockIds.Leaves)).ToArray();
        rig.Build([.. built, (rig.At(2), LeisureIds.Cord), (rig.At(3), LeisureIds.Cord), (rig.At(4), rocket), (rig.At(3, 0, 1), LeisureIds.Cord), (rig.At(3, 0, 2), LeisureIds.Banger)]);
        float health = rig.Server.HealthForTest("Anna");
        int hen = rig.Server.SpawnChickenForTest(rig.At(7, 0, 3).Center, 0);
        Assert.Eventually(() => rig.Client.Entities.ContainsKey(hen), Pump, "ein Huhn daneben");
        var start = rig.Client.Entities[hen].Position;
        rig.Server.LightFireworkForTest(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) is LeisureIds.CordLit or BlockIds.Air, Pump, "die Schnur glimmt");
        Assert.Eventually(() => rig.Block(rig.At(4)) == BlockIds.Air && rig.Block(rig.At(3, 0, 2)) == BlockIds.Air, Pump, "beide Enden gehen los", 20_000);
        Assert.Eventually(() => heard.Any(f => f is { Act: FireworkAct.Rocket, Color: 2, Shape: BurstShape.Willow, Rise: > 20 }) && heard.Any(f => f.Act == FireworkAct.Bang) && heard.Any(f => f.Act == FireworkAct.Spark), Pump, "die Rakete in ihrer Farbe und Form, der Böller, die Funken");
        Assert.Eventually(() => rig.Client.Entities.TryGetValue(hen, out var h) && (h.Position - start).Length > 2, Pump, "das Huhn rennt davon", 20_000);
        Assert.True(built.All(p => rig.Block(p.Pos) == p.Id) && rig.Server.HealthForTest("Anna") >= health - 0.01f, "Bretter, Laub und Anna sind heil");
        // eine Fontäne brennt ab und verschwindet
        rig.Build((rig.At(5), (ushort)(LeisureIds.Fount + 1)));
        rig.Server.LightFireworkForTest(rig.At(5), 0.1);
        Assert.Eventually(() => heard.Any(f => f is { Act: FireworkAct.Fountain, Color: 1 }), Pump, "sie sprüht");
        Assert.True(rig.Server.BurningFireworksForTest == 1 && rig.Server.SaveFireworks() is { } saved && saved.ToJsonString().Contains("burns"), "steht im Spielstand");
        Assert.Eventually(() => rig.Block(rig.At(5)) == BlockIds.Air && rig.Server.BurningFireworksForTest == 0, Pump, "abgebrannt", 40_000);
    }

    [Test]
    public static void RainPutsTheFuseOutAndTheSaltsGiveTheTrueColours()
    {
        Assert.Equal(LeisureIds.Colors, Fireworks.Colors.Length, "acht Farben");
        for (int c = 0; c < LeisureIds.Colors; c++)
            Assert.True(ItemRegistry.Exists(Fireworks.Colors[c].Salt) && Recipes.All.Any(r => r.Output.Id == LeisureIds.Star + c && r.Inputs.Contains(Fireworks.Colors[c].Salt) && r.Inputs.Contains(ItemIds.Gunpowder)), $"{Fireworks.Colors[c].Name}: Salz im Sternsatz");
        foreach (var act in (FireworkAct[])[FireworkAct.Candle, FireworkAct.Battery])
        {
            var shots = Fireworks.Shots(act, 3, 99).ToList();
            double total = act == FireworkAct.Candle ? Fireworks.CandleSeconds : Fireworks.BatterySeconds;
            Assert.True(shots.Count == (act == FireworkAct.Candle ? Fireworks.CandleShots : Fireworks.BatteryShots) && shots.All(s => s.At >= 0 && s.At < total) && shots.SequenceEqual(Fireworks.Shots(act, 3, 99)), $"{act}: jedes Spiel sieht dasselbe");
        }
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = 15;
        rig.Server.WeatherForce = Selfcraft.Core.Time.WeatherForce.Rain;
        rig.Build((rig.At(2), LeisureIds.Banger));
        rig.Put(BlockIds.Torch);
        rig.Chats.Clear();
        Assert.Eventually(() => rig.Client.Weather.Raining, rig.Pump, "es regnet");
        rig.Client.Ignite(rig.At(2), false);
        long until = rig.Server.TickForTest + 40;
        Assert.Eventually(() => rig.Server.TickForTest >= until, rig.Pump, "halten");
        rig.Client.Ignite(rig.At(2), true);
        rig.Says("Im Regen");
        Assert.True(rig.Block(rig.At(2)) == LeisureIds.Banger, "er liegt noch da");
    }

    // ---------------- Garten ----------------

    [Test]
    public static void GardenPiecesTellTimeRingAndHoldWater()
    {
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = 15;
        rig.Server.WeatherForce = Selfcraft.Core.Time.WeatherForce.Clear;
        rig.Server.SetTimeOfDayForTest(10.6);
        rig.Build((rig.At(2), LeisureIds.Sundial), (rig.At(3), LeisureIds.Birdbath), (rig.At(4, 2), BlockIds.Planks));
        rig.Use(rig.At(2), 0);
        rig.Says("Der Schatten steht bei 10");
        rig.Use(rig.At(3), ItemIds.BucketWater);
        rig.Becomes(rig.At(3), LeisureIds.Birdbath + 1, "ein Liter genügt dem Vogelbad");
        Assert.Eventually(() => Barrels.LitersIn(rig.Client.Inventory[0]) == Barrels.BucketLiters - 1, rig.Pump, "der Rest bleibt im Eimer");
        rig.Server.AirTemperatureForTest = -6;
        rig.Becomes(rig.At(3), LeisureIds.Birdbath + 2, "gefroren");
        rig.Put(LeisureIds.Chime + 1, 2);
        rig.Place(rig.At(4, 1), 3, LeisureIds.Chime + 1, "hängt unter dem Brett");
        rig.Client.RequestPlace(rig.At(5, 1), 3);
        rig.Says("Ein Windspiel hängt");
        rig.Client.RequestBreak(rig.At(4, 2));
        rig.Becomes(rig.At(4, 1), BlockIds.Air, "ohne Halt fällt es");
    }
}
