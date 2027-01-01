using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Räume heizen mit Feuer und kühlen mit Eis (<see cref="Thermal"/>, <see cref="RoomHeat"/>).</summary>
public static partial class EstateTests
{
    /// <summary>Freistehender Raum am Boden: einfache Wände und Dach gegen draußen.</summary>
    private static HeatLink[] Bare(int x, int y, int z, double outdoor) => [new(2 * (x + z) * y * Thermal.Wall + x * z * Thermal.Roof, outdoor)];

    [Test]
    public static void FiresWarmSmallRoomsMoreThanBigOnes()
    {
        double Warmed(int x, int y, int z) => Thermal.Step(-20, 240, x * y * z, Bare(x, y, z, -20), [new(RoomHeat.CampfireWatts * Thermal.PowerPerWatt, Thermal.FireMax)]);
        double chamber = Warmed(3, 3, 3), hall = Warmed(8, 4, 8), barn = Warmed(12, 4, 12);
        Assert.True(chamber == Thermal.FireMax && hall < chamber && barn < hall && barn > -10, $"Feuerstelle bei −20 °C: Kammer {chamber:0}, Saal {hall:0}, Halle {barn:0}");
        double last = 0;
        foreach (var stove in Stoves.Kinds.OrderBy(s => s.Epoch))
        {
            Assert.True(RoomHeat.StoveWatts(stove) >= last, $"{stove.Name} heizt mindestens so gut wie der Herd davor");
            last = RoomHeat.StoveWatts(stove);
        }
        foreach (ushort id in new[] { BlockIds.Campfire, BlockIds.Torch, BlockIds.Granite, BlockIds.Air }) Assert.True(RoomHeat.Watts(id) == 0, $"{BlockRegistry.Get(id).Name} heizt nicht");
        // Alles, was einen Menschen in der Nähe wärmt, wärmt auch den Raum (der Kessel einmal, nicht je Hälfte)
        for (int id = 1; id < BlockRegistry.Count; id++)
            if (GameServer.IsHeatSource((ushort)id) && !Steam.IsBoilerRear((ushort)id)) Assert.True(RoomHeat.Watts((ushort)id) > 0, $"{BlockRegistry.Get((ushort)id).Name} wärmt nur den Spieler");

        // Eis kühlt kleine Räume stärker und nie unter sein Ziel
        double Cooled(double outdoor, double watts, int side) =>
            Thermal.Step(outdoor, 240, side * 3 * side, Bare(side, 3, side, outdoor), [new(-watts * Thermal.PowerPerWatt, RoomHeat.IceTarget)]);
        Assert.Equal(RoomHeat.IceTarget, Cooled(25, 100_000, 5), "viel Eis kühlt bis auf sein Ziel");
        Assert.True(Cooled(0, 100, 3) == 0 && Cooled(25, 25, 8) > Cooled(25, 25, 5), "Eis kühlt kleine Räume stärker, und nie unter sein Ziel");
    }

    [Test]
    public static void ThinWallsLetHeatThroughAndThermostatsHold()
    {
        double Cooled(double weight) => 20 - Thermal.Step(20, 0.25, 27, [new(weight, -10)], []);
        Assert.True(Cooled(36 * Thermal.DoubleWall) < 0.6 * Cooled(36 * Thermal.Wall), "die doppelte Wand hält halb so viel durch");
        Assert.True(Cooled(2 * Thermal.ShutDoor) < Cooled(2 * Thermal.OpenDoor) && Cooled(2 * Thermal.OpenDoor) < Cooled(Thermal.Vent * 2), "Tür zu, Tür offen, Klappe offen");
        Assert.Equal(21.0, Thermal.Step(-10, 100, 27, [new(36, -10)], [new(Thermal.HeaterPower, 21)]), "der Heizer hält seine Wunschtemperatur");
        Assert.Equal(35.0, Thermal.Step(35, 100, 27, [new(36, 35)], [new(Thermal.HeaterPower, 21)]), "im Sommer heizt er nicht");
        Assert.True(Thermal.Step(30, 10, 27, [new(1, Thermal.RockTemperature)], []) < 29, "Fels kühlt");
        Assert.True(Thermal.Step(-15, 10, 27, [new(1, Thermal.RockTemperature)], []) > -14, "Fels wärmt auch");
    }

    [Test]
    public static void FoodSpoilsByTemperatureAlone()
    {
        Assert.True(Farming.PerishRate(20) == 1 && Farming.PerishRate(10) == 1 && Farming.PerishRate(5) == 0.5 && Farming.PerishRate(0) == 0 && Farming.PerishRate(-20) == 0, "ab 10 °C voll, gefroren gar nicht");
        var w = new Blocks();
        for (int x = -2; x <= 2; x++)
        for (int y = -1; y <= 3; y++)
        for (int z = -2; z <= 2; z++)
            w.Map[Core.Offset(x, y, z)] = y is -1 or 3 || System.Math.Abs(x) == 2 || System.Math.Abs(z) == 2 ? BlockIds.Granite : BlockIds.Air;
        var dark = Rooms.Find(w, Core);
        Assert.True(dark is { IsCellar: true, SkylightShare: 0, OtherWalls: 0 } && dark.SoilWeight == 1, "dunkler Steinkeller");
    }

    [Test]
    public static void ACampfireHeatsTheWholeRoom()
    {
        using var g = new Game(fireSpeed: 10); // Feuer und Luft im Zeitraffer
        g.Server.AirTemperatureForTest = -10;
        var o = g.At.Offset(0, 1, 2);
        var door = o.Offset(2, 0, 5);
        void Door(bool open) => g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, open, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, open, true)));
        BlockPos fire = o, chest = o.Offset(4, 0, 0);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (fire, BlockIds.Campfire), (chest, BlockIds.Chest)]);
        Door(false);
        g.Stand(o.Offset(4, 0, 4));
        double Air() => g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).Plant;
        double Store() => g.Server.StoreClimateAt(chest)!.Value.Temperature;
        g.Ticks(30);
        // nur Annas Körperwärme macht es eine Spur wärmer als draußen
        Assert.True(g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).IsRoom && Air() is > -10.5 and < -8.5 && System.Math.Abs(Store() - Air()) < 0.5, $"ohne Feuer fast wie draußen: {Air():0.0}, Truhe {Store():0.0}");

        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        const double want = Thermal.FireMax;
        Assert.True(g.Within(60, () => Air() > -8), "es wird wärmer");
        Assert.True(Air() < want - 3, "aber nicht auf einen Schlag");
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.3), $"am Ende {want:0.0} °C, hier {Air():0.0}");
        Assert.True(System.Math.Abs(Store() - Air()) < 1.5, $"auch in der Truhe ({Store():0.0} °C)");
        Assert.True(g.Within(100, () => g.Anna.Stats is { } s && System.Math.Abs(s.Temperature - want) < 1), $"der Spieler sieht die Luft im Raum: {g.Anna.Stats?.Temperature}");
        g.Anna.UseBlock(chest);
        Assert.True(g.Within(60, () => g.Anna.Container is { Kind: ContainerKind.Chest } c && c.Info.Contains("Essen verdirbt mit")), $"die Truhe sagt es: {g.Anna.Container?.Info}");

        // Tür auf: Die Wärme zieht schnell hinaus, der Raum bleibt ein Raum. Tür zu: Er wird wieder warm
        Door(true);
        Assert.True(g.Within(20 * 12, () => Air() < want - 10), $"Tür offen: {Air():0.0}");
        Assert.True(g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).IsRoom && g.Server.RoomFacesForTest(o.Offset(2, 1, 2))!.Value.Air > 100, "offene Tür zählt als Öffnung");
        Door(false);
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.3), $"wieder warm: {Air():0.0}");

        // Feuer aus: Es hält eine Weile
        g.Build((fire, BlockIds.Air));
        g.Ticks(20);
        Assert.True(Air() > want - 4, $"kurz danach noch {Air():0.0} °C");
        Assert.True(g.Within(20 * 30, () => Air() < want - 10), "dann kühlt er aus");
    }

    [Test]
    public static void LavaHeatsTheRoomToo()
    {
        Assert.True(RoomHeat.Watts(ModeBlocks.Lava) > RoomHeat.CampfireWatts
            && RoomHeat.Watts(ModeBlocks.HotWater) is > 0 and < RoomHeat.CampfireWatts, "Lava heizt mehr als eine Feuerstelle, Thermalwasser weniger");
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = -10;
        var o = g.At.Offset(0, 1, 2);
        // Lava in der Ecke, gefasst zwischen zwei Wänden und zwei Steinen
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (o.Offset(1, 0, 0), BlockIds.Stone), (o.Offset(0, 0, 1), BlockIds.Stone), (o, ModeBlocks.Lava)]);
        g.Stand(o.Offset(4, 0, 4));
        double Air() => g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).Plant;
        Assert.True(g.Within(20 * 30, () => Air() > 10), $"Lava wärmt den Raum: {Air():0.0} °C");
    }

    /// <summary>Kosten: Ein Raum wird gemerkt und höchstens alle zehn Sekunden neu gesucht; die Ausgabe sagt, was eine Suche kostet.</summary>
    [Test]
    public static void RoomsAreNotSearchedEveryTick()
    {
        using var g = new Game();
        var huts = Enumerable.Range(0, 4).Select(i => g.At.Offset(i % 2 * 9, 1, 2 + i / 2 * 9)).ToList();
        g.Build([.. huts.SelectMany(h => Hall(h, 5, 3, 5, BlockIds.Planks, BlockIds.Planks).Append((h, BlockIds.Campfire)))]);
        var rooms = huts.Select(h => h.Offset(2, 1, 2)).ToList();
        var big = g.At.Offset(-14, 1, 2);
        g.Build([.. Hall(big, 11, 7, 11, BlockIds.Planks, BlockIds.Planks)]);
        rooms.Add(big.Offset(5, 1, 5));
        foreach (var m in rooms) Assert.True(g.Server.ClimateAtForTest(m).IsRoom, "Raum");

        var before = g.Server.RoomCostForTest;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            foreach (var m in rooms) g.Server.ClimateAtForTest(m);
            g.Ticks(5);
        }
        var after = g.Server.RoomCostForTest;
        int searches = after.Searches - before.Searches;
        // Gesucht wird nicht nur in den fünf Räumen, auch vor ihren Wänden und wo Anna steht. So viele Plätze sind es höchstens, wie schon einmal gesucht wurde;
        // jeder darf alle zehn Sekunden einmal wieder. Ohne Gedächtnis wären es zwanzigmal so viele
        Assert.True(searches <= before.Searches * (watch.Elapsed.TotalSeconds / 10 + 1), $"{searches} Suchen in {watch.Elapsed.TotalSeconds:0} s, vorher {before.Searches}");
        Console.WriteLine($"Raumsuche: {after.Searches} Mal, im Mittel {after.Milliseconds / after.Searches:0.00} ms");
    }

    [Test]
    public static void IceMeltsAsFastAsItCools()
    {
        var (barrel, bucket) = (IceVessels.Barrel, IceVessels.Bucket);
        Assert.Equal(RoomHeat.IceHours, IceVessels.RoomHours(barrel, 25, 1), "warm läuft das Eis voll");
        Assert.True(System.Math.Abs(IceVessels.RoomHours(barrel, 5, 0.2) - 5 * RoomHeat.IceHours) < 1e-9, "wo wenig zu kühlen ist, hält es länger");
        Assert.True(System.Math.Abs(IceVessels.RoomHours(bucket, 25, 1) - RoomHeat.IceHours * RoomHeat.IceWatts / RoomHeat.BucketWatts) < 1e-9, "der Eimer trägt weniger");
        Assert.True(double.IsPositiveInfinity(IceVessels.RoomHours(barrel, -5, 0)), "bei Frost schmilzt nichts");
    }

    [Test]
    public static void IceInBarrelAndBucketCoolsTheWholeRoom()
    {
        using var g = new Game(fireSpeed: 100);
        g.Server.AirTemperatureForTest = 24;
        var o = g.At.Offset(0, 1, 2);
        BlockPos tub = o, pail = o.Offset(1, 0, 0), chest = o.Offset(4, 0, 0), door = o.Offset(2, 0, 5), middle = o.Offset(2, 1, 2);
        // große Halle aus Holz: kein Keller, das Eis allein macht die Kälte
        g.Build([.. Hall(o, 8, 4, 5, BlockIds.Planks, BlockIds.Planks), (tub, BlockIds.Barrel), (pail, BlockIds.StandingBucket), (chest, BlockIds.Chest)]);
        g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, false, true)));
        g.Stand(o.Offset(4, 0, 4));
        double Air() => g.Server.ClimateAtForTest(middle).Plant;
        g.Ticks(30);
        g.Put(tub, Barrels.LiquidSlot, ItemIds.WaterLiquid, 50);
        g.Put(pail, 0, ItemIds.WaterLiquid, 10);
        g.Ticks(30);
        Assert.True(Air() is > 23.9 and < 25, $"Wasser allein kühlt nicht: {Air():0.0}");

        double loss = g.Server.RoomFacesForTest(middle)!.Value.Walls * Thermal.PerHour * Thermal.CellsPerTile; // Grad mal Blöcke je Stunde und Grad
        double want = 24 - (RoomHeat.BucketWatts * Thermal.PowerPerWatt - Thermal.BodyHeat) / loss; // Anna steht mit drin
        Assert.True(want is > 3 and < 20, $"mit dem Eimer erreichbar {want:0.0} °C");
        g.Server.PutInContainerForTest(tub, Barrels.LiquidSlot, ItemStack.Empty);
        g.Server.PutInContainerForTest(pail, 0, ItemStack.Empty);
        g.Put(pail, IceVessels.Bucket.Ice, ItemIds.IceLump, 40);
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.3), $"am Ende {want:0.0} °C, hier {Air():0.0}");
        Assert.True(System.Math.Abs(g.Server.StoreClimateAt(chest)!.Value.Temperature - want) < 1.5, "auch in der Truhe");

        g.Put(tub, Barrels.IceSlot, ItemIds.IceLump, 50);
        Assert.True(g.Within(100, () => g.Info(tub).Contains("Raum: ")), $"das Fass sagt, wie warm der Raum ist: {g.Info(tub)}");
        Assert.True(g.Within(20 * 30, () => Air() < RoomHeat.IceTarget + 0.3), $"mit dem Fass dazu bis ans Ziel: {Air():0.0}");

        // Eis weg: Es wird wieder warm
        g.Server.PutInContainerForTest(tub, Barrels.IceSlot, ItemStack.Empty);
        g.Server.PutInContainerForTest(pail, IceVessels.Bucket.Ice, ItemStack.Empty);
        Assert.True(g.Within(20 * 30, () => Air() > 20), $"dann wird es warm: {Air():0.0}");
    }

    // ---------------- Zweitprüfung: Keller, Einbauten, tief im Fels ----------------

    /// <summary>Ein Block Fels tief unter der Oberfläche, darin ausgehoben, was <paramref name="air"/> sagt.</summary>
    private static (BlockPos, ushort)[] Dug(BlockPos o, Func<int, int, int, bool> air)
    {
        var parts = new List<(BlockPos, ushort)>();
        for (int y = -2; y <= 9; y++)
            for (int z = -2; z <= 11; z++)
                for (int x = -2; x <= 11; x++) parts.Add((o.Offset(x, y, z), air(x, y, z) ? BlockIds.Air : BlockIds.Granite));
        return [.. parts];
    }

    [Test]
    public static void ACellarUnderAHeatedRoomStaysCold()
    {
        using var g = new Game(fireSpeed: 100);
        var o = new BlockPos(g.At.X, 26, g.At.Z + 3);
        BlockPos cellar = o.Offset(1, 0, 1), room = o.Offset(1, 4, 1), fire = o.Offset(0, 3, 0);
        // unten 3 × 2 × 3, darüber eine Holzdecke als Boden der geheizten Stube
        g.Build(Dug(o, (x, y, z) => x is >= 0 and < 3 && z is >= 0 and < 3 && y is 0 or 1 or 3 or 4 or 5));
        g.Build([.. Enumerable.Range(0, 9).Select(i => (o.Offset(i % 3, 2, i / 3), BlockIds.Planks)), (fire, BlockIds.Campfire)]);
        g.Stand(g.At);
        double Cellar() => g.Server.ClimateAtForTest(cellar).Air;
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        foreach (var (outdoor, want) in new[] { (30.0, 5.0), (8.0, 5.0), (3.0, 3.0), (-15.0, -15.0) })
        {
            g.Server.AirTemperatureForTest = outdoor;
            Assert.True(g.Within(20 * 20, () => System.Math.Abs(Cellar() - want) < 1.5), $"draußen {outdoor}: Keller {Cellar():0.0} °C statt {want}, Stube {g.Server.ClimateAtForTest(room).Air:0.0}");
        }
        Assert.True(g.Server.ClimateAtForTest(room).Air > 15, "die Stube darüber ist warm");
    }

    [Test]
    public static void ThingsInsideARoomDoNotCoolIt()
    {
        using var g = new Game();
        var o = g.At.Offset(0, 1, 3);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks)]);
        var mid = o.Offset(2, 2, 2);
        var bare = g.Server.RoomFacesForTest(mid)!.Value;
        g.Build((o.Offset(1, 0, 1), BlockIds.BoardFence), (o.Offset(3, 0, 0), BlockIds.BoardFence), (o.Offset(3, 0, 3), BlockIds.Planks), (o.Offset(3, 1, 3), BlockIds.Planks));
        g.Ticks(5);
        var full = g.Server.RoomFacesForTest(mid)!.Value;
        Assert.True(full.Air == 0 && full.Walls <= bare.Walls + 0.01, $"Zaunpfosten und Pfeiler im Raum: leer {bare}, möbliert {full}");
        // als Wand hält ein Zaun weiter keine Wärme
        g.Build((o.Offset(5, 0, 2), BlockIds.BoardFence));
        g.Ticks(5);
        Assert.True(g.Server.RoomFacesForTest(mid)!.Value.Air >= Thermal.Fence, "Zaun in der Außenwand");
    }

    [Test]
    public static void DeepUnderRockNobodyFreezesOrBoils()
    {
        using var g = new Game(fireSpeed: 100);
        g.Server.AirTemperatureForTest = -20;
        var o = new BlockPos(g.At.X, 26, g.At.Z + 3);
        BlockPos hall = o.Offset(4, 1, 4), hole = o.Offset(10, 0, 10);
        g.Build(Dug(o, (x, y, z) => x is >= 0 and < 9 && z is >= 0 and < 9 && y is >= 0 and < 3 || x == 10 && z == 10 && y is 0 or 1));
        g.Stand(hole);
        Assert.True(g.Within(20 * 20, () => System.Math.Abs(g.Server.ClimateAtForTest(hall).Air - Thermal.RockTemperature) < 1), $"ein Saal tief im Fels: {g.Server.ClimateAtForTest(hall).Air:0.0}");
        g.Ticks(100);
        // das kleine Loch ist ein Keller: so kalt wie draußen, vom eigenen Körper nicht zum Backofen; der Körper spürt den Fels
        Assert.True(g.Server.ClimateAtForTest(hole).Air < 10 && g.Server.BodyForTest("Anna") is { } b && b.Felt is > 10 and < 20, $"Loch {g.Server.ClimateAtForTest(hole).Air:0.0}, Körper {g.Server.BodyForTest("Anna")}");

        // Höhlen und Gänge, die kein Raum sind: ebenfalls etwa 15 °C
        g.Server.AirTemperatureForTest = null;
        var tunnel = new BlockPos(g.At.X, 20, g.At.Z + 3);
        g.Build([.. Enumerable.Range(-2, 24).SelectMany(x => new[] { (tunnel.Offset(x, -1, 0), BlockIds.Granite), (tunnel.Offset(x, 0, 0), BlockIds.Air), (tunnel.Offset(x, 1, 0), BlockIds.Air), (tunnel.Offset(x, 2, 0), BlockIds.Granite) })]);
        g.Stand(tunnel.Offset(9, 0, 0));
        Assert.True(g.Within(100, () => g.Server.BodyForTest("Anna") is { InRoom: false } b && System.Math.Abs(b.Felt - Thermal.RockTemperature) < 0.5), $"im Gang: {g.Server.BodyForTest("Anna")}");
    }

    [Test]
    public static void AStoneHutInSummerDoesNotChillItsOwner()
    {
        using var g = new Game();
        g.Server.AirTemperatureForTest = 22;
        var o = g.At.Offset(0, 1, 3);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Granite, BlockIds.Granite)]);
        g.Stand(o.Offset(2, 0, 2));
        Assert.True(g.Within(100, () => g.Server.BodyForTest("Anna") is { InRoom: true } b && b.Felt >= Vitals.ComfortMin), $"Steinhütte: {g.Server.BodyForTest("Anna")}");
        Assert.True(g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).Air < 8, "für Vorräte bleibt sie ein Keller");
    }
}
