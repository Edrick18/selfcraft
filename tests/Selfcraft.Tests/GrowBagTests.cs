using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Zuchtsack: womit er gefüllt ist, was darin wächst, und dass das Wasser des Beregners alle Böden eines Regals erreicht.</summary>
public static class GrowBagTests
{
    private const int Day = 24 * 60;

    private static readonly Mushroom Oyster = ShroomFarmTests.Kind("oyster"), WineCap = ShroomFarmTests.Kind("wine_cap"), Shiitake = ShroomFarmTests.Kind("shiitake"), Bolete = ShroomFarmTests.Kind("bolete");

    private static ushort Wood => ItemIds.GrowBag;
    private static ushort Straw => ItemIds.GrowBag + 1;

    /// <summary>Jede Art, die auf Holz oder Stroh lebt, wächst in genau dem Sack mit dieser Füllung, die giftigen wie alle anderen.</summary>
    [Test]
    public static void EveryKindTakesTheFillingItLivesOn()
    {
        foreach (var kind in Mushrooms.All)
        {
            Assert.Equal(kind.Diet.HasFlag(ShroomDiet.DeadWood), GrowBags.WhyNot(Wood, kind) is null, $"{kind.Key} auf Holz");
            Assert.Equal(kind.Diet.HasFlag(ShroomDiet.Straw), GrowBags.WhyNot(Straw, kind) is null, $"{kind.Key} auf Stroh");
        }
        Assert.Equal("wächst nur im Zuchtsack mit Holz", GrowBags.WhyNot(Straw, Shiitake), "der andere Sack wäre richtig");
        Assert.Equal(ShroomFarm.Where(Bolete), GrowBags.WhyNot(Wood, Bolete), "Waldpilze brauchen ihren Baum");
        Assert.True(GrowBags.Ids.All(id => SpawnItems.Is(id) && ItemRegistry.Known(id)) && GrowBags.Ids.Distinct().Count() == 6, "alle sechs sind Gegenstände der Zucht");
    }

    /// <summary>Vier Tage Anlauf, vier Schübe im Abstand von vier Tagen, je vier bis acht Pilze, dann Kompost.</summary>
    [Test]
    public static void ABagBearsFourTimesAndTurnsToCompost()
    {
        var rhythm = ShroomFarm.BagRhythm;
        foreach (double luck in new[] { 0, 0.5, 0.9999 })
        {
            var bag = GrowBags.Plant(Straw, WineCap);
            Assert.True(GrowBags.IsLive(bag.Id) && GrowBags.IsStraw(bag.Id) && SpawnItems.KindOf(bag) == WineCap && GrowBags.InfoOf(bag).Stops == ShroomStop.Dry, "frisch beimpft ist er trocken");
            for (int flush = 1; flush <= rhythm.Flushes; flush++)
            {
                int days = 0;
                for (; days < 20 && GrowBags.FruitsIn(bag) == 0; days++) bag = GrowBags.Grow(GrowBags.Water(bag, 1), Day, 18, false, luck);
                Assert.Equal((int)(flush == 1 ? rhythm.RunUp : rhythm.Rest), days, $"Schub {flush}");
                Assert.True(GrowBags.FruitsIn(bag) >= rhythm.Least && GrowBags.FruitsIn(bag) <= rhythm.Most && GrowBags.Left(bag) == rhythm.Flushes - flush, $"Schub {flush}: {GrowBags.InfoOf(bag)}");
                Assert.True(GrowBags.Grow(bag, 9 * Day, 18, false, luck) is var later && GrowBags.FruitsIn(later) == GrowBags.FruitsIn(bag), "der Schub bleibt stehen, bis ihn jemand pflückt");
                bag = GrowBags.Picked(bag);
            }
            Assert.Equal(new ItemStack(ItemIds.Compost, rhythm.Compost), bag, "am Ende Kompost");
        }
    }

    /// <summary>Beide Seiten jeder Grenze: Luft, Wasser und die Zeit, in der niemand in der Nähe ist.</summary>
    [Test]
    public static void OnlyWarmWetTimeCounts()
    {
        var wet = GrowBags.Water(GrowBags.Plant(Wood, Oyster), 1);
        int Grown(ItemStack bag, double air, int days = 1, bool kept = false) => GrowBags.Grow(bag, days * Day, air, kept, 0).Data / Day;
        foreach (var (air, grows) in new[] { (ShroomFarm.BagColdest - 0.1, 0), (ShroomFarm.BagColdest, 1), (ShroomFarm.BagWarmest, 1), (ShroomFarm.BagWarmest + 0.1, 0) })
            Assert.Equal(grows, Grown(wet, air), $"bei {air:0.0} °C");
        Assert.Equal(ShroomStop.Cold, GrowBags.InfoOf(GrowBags.Grow(wet, Day, 10, false, 0)).Stops, "zu kalt");
        Assert.True(ShroomFarm.Text(GrowBags.InfoOf(GrowBags.Grow(wet, Day, 30, false, 0))).EndsWith("Steht still: zu warm"), "zu warm");
        Assert.Equal(0, Grown(GrowBags.Plant(Wood, Oyster), 18), "trocken wächst nichts");
        Assert.True(GrowBags.Grow(wet, 9 * Day, 18, false, 0) is var dry && GrowBags.Moisture(dry) == 0 && dry.Data == (int)(ShroomFarm.BagWetDays * Day), "das Wasser reicht drei Tage");
        Assert.True(GrowBags.FruitsIn(GrowBags.Grow(wet, 9 * Day, 18, true, 0)) > 0, "wo der Beregner lief, wächst er weiter, während niemand in der Nähe ist");
        Assert.Equal(0, Grown(GrowBags.Plant(Wood, Oyster), 18, 3, kept: true), "wo er nie lief, nicht");
        Assert.True(Enumerable.Range(1, 40).Aggregate(GrowBags.Plant(Wood, Oyster), (b, _) => GrowBags.Water(b, 0.05)) is var soaked && GrowBags.Moisture(soaked) == 1 && SpawnItems.KindOf(soaked) == Oyster
            && GrowBags.Left(soaked) == ShroomFarm.BagRhythm.Flushes, "mehr als voll geht nicht, und das Wasser verdrängt nichts");
    }

    /// <summary>Keimfrei macht nur der Dampf: Feuerstelle und jeder andere Herd nehmen ihn nicht an.</summary>
    [Test]
    public static void OnlyTheSteamStoveTakesARawBag()
    {
        foreach (ushort bag in new[] { ItemIds.GrowBagRaw, (ushort)(ItemIds.GrowBagRaw + 1) })
        {
            foreach (var stove in Stoves.Kinds)
                Assert.Equal(stove.Steam, new BlockContainer(default, ContainerKind.Stove) { Station = stove }.AcceptsHere(Stoves.PotInputA, bag), $"{stove.Name}");
            Assert.True(!ContainerRules.Accepts(ContainerKind.Campfire, ContainerRules.InputSlot, bag), "über Feuer nicht");
            Assert.True(Cooking.Single(bag) is var steamed && steamed.Output == bag + 2 && steamed.MeltPoint <= Stoves.SteamTemperature, "der Dampf ist heiß genug");
        }
    }

    /// <summary>Jede Art, die im Sack wächst, ist daran zu sehen, stößt im Regal aber weder an den Nachbarsack noch an das Brett darüber und bleibt im Block.</summary>
    [Test]
    public static void FruitsOnTheShelfTouchNeitherNeighbourNorBoard()
    {
        var bad = new List<string>();
        MeshData Alone(ItemStack bag, int place)
        {
            var m = new MeshData();
            Models.EmitShelved(m, Rack, [.. Enumerable.Range(0, Shelves.ShelfPlaces).Select(i => i == place ? bag : ItemStack.Empty)], 1, 0);
            return m;
        }
        (float Low, float High) Along(MeshData m, int axis) =>
            (Enumerable.Range(0, m.VertexCount).Min(i => m.Positions[i * 3 + axis]) * 16, Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + axis]) * 16);
        static float Middle((float Low, float High) x) => (x.Low + x.High) / 2;
        foreach (ushort sterile in new[] { Wood, Straw })
        foreach (var kind in Mushrooms.All.Where(k => GrowBags.WhyNot(sterile, k) is null))
        {
            var planted = GrowBags.Water(GrowBags.Plant(sterile, kind), 1);
            var plain = Enumerable.Range(0, Shelves.ShelfPlaces).Select(i => Alone(planted, i)).ToArray();
            // die Seite, an der die Säcke eines Bodens nebeneinander stehen
            int side = MathF.Abs(Middle(Along(plain[0], 0)) - Middle(Along(plain[2], 0))) > 4 ? 0 : 2;
            float next = MathF.Abs(Middle(Along(plain[0], side)) - Middle(Along(plain[1], side))), storey = Along(plain[0], 1).Low - Along(plain[Shelves.PlacesPerBoard], 1).Low;
            for (int n = ShroomFarm.BagRhythm.Least; n <= ShroomFarm.BagRhythm.Most; n++)
            {
                var bag = GrowBags.Grow(planted, 40 * Day, 18, kept: true, (n - ShroomFarm.BagRhythm.Least + 0.5) / (ShroomFarm.BagRhythm.Most - ShroomFarm.BagRhythm.Least + 1));
                Assert.Equal(n, GrowBags.FruitsIn(bag), "Größe des Schubs");
                for (int place = 0; place < Shelves.ShelfPlaces; place++)
                {
                    var m = Alone(bag, place);
                    string where = $"{kind.Key}, {n} Pilze, Platz {place}";
                    if (m.VertexCount < plain[place].VertexCount + n * 24 * 2) bad.Add($"{where}: kaum etwas zu sehen");
                    var (low, high) = Along(m, side);
                    float at = Middle(Along(plain[place], side));
                    if (at - low > next / 2 || high - at > next / 2) bad.Add($"{where}: ragt {MathF.Max(at - low, high - at):0.0} zur Seite, Platz ist {next / 2:0.0}");
                    if (Along(m, 1) is var tall && (tall.High - Along(plain[place], 1).Low > storey - 1 || tall.Low < Along(plain[place], 1).Low - 0.01f)) bad.Add($"{where}: {tall.Low:0.0} bis {tall.High:0.0} hoch");
                    if (Along(m, 2 - side) is var deep && (deep.Low < 0 || deep.High > 16)) bad.Add($"{where}: {deep.Low:0.0} bis {deep.High:0.0} tief");
                }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}: {string.Join("; ", bad.Take(8))}");
    }

    // ---------------- Am Server ----------------

    /// <summary>Oben links und unten rechts im Regal, wie der Blick sie trifft (<see cref="Shelves.PlaceAt"/>); dessen Rücken zeigt nach Norden.</summary>
    private static readonly PlaceSpot Top = new(2, 12, 6), Low = new(13, 4, 6);

    private static ushort Rack => Shelves.Board + 4;

    /// <summary>Von der leeren Hand bis zum Korb: hinstellen, beimpfen, wachsen lassen, pflücken.</summary>
    [Test]
    public static void OnTheShelfItIsSpawnedGrowsAndIsPicked()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 18; // mitten in der Spanne, in der die Säcke wachsen
        BlockPos rack = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rack, Rack));
        ItemStack On(int place) => rig.Server.ContainerSlotsForTest(rack)[place];
        void Use(PlaceSpot spot, ItemStack held, Func<bool> done, string what)
        {
            rig.Server.ClearInventoryForTest("Anna");
            if (!held.IsEmpty) rig.Server.SetSlotForTest("Anna", 0, held);
            rig.Client.SelectSlot(0);
            rig.Stand();
            Assert.Eventually(() => rig.Client.Inventory[0].Id == held.Id, rig.Pump, what + ": in der Hand");
            rig.Client.UseBlock(rack, spot: spot);
            Assert.Eventually(done, rig.Pump, what);
        }
        int top = Shelves.PlaceAt(Rack, Top), low = Shelves.PlaceAt(Rack, Low);
        Assert.True(top == 0 && low == 7, $"zwei Plätze auf zwei Böden: {top}, {low}");
        Use(Top, new(Wood, 1), () => On(top).Id == Wood, "oben einer mit Holz");
        Use(Low, new(Straw, 1), () => On(low).Id == Straw, "unten einer mit Stroh");
        var wait = System.Diagnostics.Stopwatch.StartNew();
        Use(Low, SpawnItems.Of(Shiitake), () => wait.Elapsed.TotalSeconds > 0.8, "Holzpilze nicht ins Stroh");
        Assert.True(On(low).Id == Straw && rig.Client.Inventory[0].Count == 1, "der Sack nimmt sie nicht, die Brut bleibt in der Hand");
        Use(Top, SpawnItems.Of(Shiitake, 2), () => SpawnItems.KindOf(On(top)) == Shiitake && rig.Client.Inventory[0].Count == 1, "eine Portion ins Holz");
        Use(Low, SpawnItems.Of(WineCap), () => SpawnItems.KindOf(On(low)) == WineCap && rig.Client.Inventory[0].IsEmpty, "und eine ins Stroh");

        rig.Server.PassDaysForTest(2);
        Assert.Eventually(() => GrowBags.InfoOf(On(top)).Stops == ShroomStop.Dry, rig.Pump, "ohne Wasser steht er still");
        Assert.Equal(0, On(top).Data, "und es zählt kein Tag");
        for (int d = 0; d < 6 && GrowBags.FruitsIn(On(top)) == 0; d++)
        {
            foreach (int place in new[] { top, low }) rig.Server.PutInContainerForTest(rack, place, GrowBags.Water(On(place), 1));
            var before = On(top);
            rig.Server.PassDaysForTest(1);
            Assert.Eventually(() => On(top).Data >= before.Data + Day || GrowBags.FruitsIn(On(top)) > 0, rig.Pump, $"Tag {d + 1} zählt: {GrowBags.InfoOf(On(top))}, {rig.Server.StoreClimateAt(rack)}");
        }
        int fruits = GrowBags.FruitsIn(On(top));
        Assert.True(fruits is >= 4 and <= 8 && GrowBags.FruitsIn(On(low)) is >= 4 and <= 8, $"beide tragen: {GrowBags.InfoOf(On(top))}, {GrowBags.InfoOf(On(low))}");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(rack, out var shown) && GrowBags.FruitsIn(shown[top]) == fruits, rig.Pump, "man sieht sie im Regal");
        Use(Top, ItemStack.Empty, () => rig.Client.Inventory.CountOf(Shiitake.Id) == fruits, "ein Griff pflückt alle");
        Assert.True(GrowBags.InfoOf(On(top)) is { Stage: ShroomStage.Resting, Left: 3 }, "der Sack bleibt stehen und ruht");
        Use(Top, ItemStack.Empty, () => On(top).IsEmpty && GrowBags.IsLive(rig.Client.Inventory[0].Id), "ohne Pilze nimmt man ihn mit, so wie er ist");
    }

    /// <summary>Tiefer Winter: Ein Klimagerät, frisch angeschlossen, hält den Raum von selbst in der Spanne, in der die Säcke wachsen.</summary>
    [Test]
    public static void AClimateUnitKeepsTheBagsGrowingInWinter()
    {
        using var g = new EstateTests.Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = -10;
        var (o, unit, _) = EstateTests.Chamber(g, BlockIds.Granite, 1);
        var rack = o.Offset(3, 0, 0);
        g.Build((rack, Rack));
        g.Server.PutInContainerForTest(rack, 0, GrowBags.Water(GrowBags.Plant(Wood, Oyster), 1));
        ItemStack Bag() => g.Server.ContainerSlotsForTest(rack)[0];
        double Air() => g.Server.StoreClimateAt(rack)!.Value.Temperature;
        Assert.True(Estate.StartTarget >= ShroomFarm.BagColdest && Estate.StartTarget <= ShroomFarm.BagWarmest, "auch ohne es einzustellen");
        Assert.True(g.Within(20 * 60, () => Air() >= ShroomFarm.BagColdest && Air() <= ShroomFarm.BagWarmest), $"am Regal {Air():0.0} °C");
        Assert.True(g.Within(20 * 60, () => GrowBags.InfoOf(Bag()).Stops == ShroomStop.None && Bag().Data > 0), $"der Sack wächst: {GrowBags.InfoOf(Bag())}");
        g.Server.SetBatteryForTest(unit.Offset(-2, 0, 0), 0);
        Assert.True(g.Within(20 * 120, () => GrowBags.InfoOf(Bag()).Stops == ShroomStop.Cold), $"ohne Strom wird es zu kalt: {Air():0.0} °C");
    }

    /// <summary>Unter einem Dach: Vom obersten Regal läuft das Wasser durch alle Böden bis auf den Grund, auch auf ein Beet darunter; was hinter einer Wand steht, bleibt trocken.</summary>
    [Test]
    public static void TheSprinklerReachesEveryShelfBelowIt()
    {
        using var rig = new Rig();
        var (_, sprinkler, battery, _) = ControlsTests.Garden(rig);
        rig.Server.AirTemperatureForTest = 18;
        BlockPos[] racks = [.. new[] { 1, 0, -1, -2 }.Select(dy => sprinkler.Offset(2, dy, 3))];
        var far = sprinkler.Offset(4, 0, 4);
        var wall = far.Offset(-1, 1, -1);
        var roof = from x in Enumerable.Range(-1, 7) from z in Enumerable.Range(-5, 11) select (sprinkler.Offset(x, 2, z), BlockIds.Stone);
        // in der Testwelt hängt hier das Laub einer Birke: Es finge das Wasser ab
        var free = from x in Enumerable.Range(1, 5) from z in Enumerable.Range(1, 5) select (sprinkler.Offset(x, 1, z), BlockIds.Air);
        rig.Build([.. free]);
        rig.Build([.. roof, .. racks.Select(p => (p, Rack)), (far, Rack), (wall, BlockIds.Stone)]);
        foreach (var p in racks.Append(far))
            for (int i = 0; i < Shelves.ShelfPlaces; i++) rig.Server.PutInContainerForTest(p, i, GrowBags.Plant(Wood, Oyster));
        double Wet(BlockPos p) => rig.Server.ContainerSlotsForTest(p).Take(Shelves.ShelfPlaces).Min(GrowBags.Moisture); // die Felder dahinter sind leer
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "läuft");
        Assert.Eventually(() => racks.All(p => Wet(p) > 0.15), rig.Pump, "alle vier Regale mit beiden Böden werden nass", 40000);
        Assert.True(racks.Max(Wet) - racks.Min(Wet) < 0.05, "unten so viel wie oben");
        Assert.Equal(0.0, Wet(far), "hinter der Wand kommt nichts an");
        rig.Build((wall, BlockIds.Air));
        Assert.True(!Controls.Shadowed(rig.Client.World, sprinkler, 4, 4), "jetzt ist der Weg frei");
        rig.Server.SetBatteryForTest(battery, 1); // sie ist inzwischen leer
        Assert.Eventually(() => Wet(far) > 0, rig.Pump, "ohne die Wand schon", 30000);
    }
}
