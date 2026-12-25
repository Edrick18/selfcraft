using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Räume heizen mit Feuer, die Sonne auf dem Vorrat und der Keller (<see cref="RoomHeat"/>).</summary>
public static partial class EstateTests
{
    [Test]
    public static void FiresWarmSmallRoomsMoreThanBigOnes()
    {
        double chamber = RoomHeat.HeatGoal(-10, RoomHeat.CampfireWatts, 27, false), parlour = RoomHeat.HeatGoal(-10, RoomHeat.CampfireWatts, 75, false),
            hall = RoomHeat.HeatGoal(-10, RoomHeat.CampfireWatts, 256, false);
        Assert.True(chamber > parlour && parlour > hall && hall > 3, $"Feuerstelle bei −10 °C: Kammer +{chamber:0}, Stube +{parlour:0}, Saal +{hall:0}");
        Assert.True(-10 + chamber is > 14 and <= RoomHeat.FireTarget, "eine Kammer wird mit einer Feuerstelle behaglich");
        Assert.True(RoomHeat.HeatGoal(30, 500, 27, false) == 0 && RoomHeat.HeatGoal(15, 5000, 27, false) == RoomHeat.FireTarget - 15, "im Sommer heizt es nicht, und nie über das Ziel");
        Assert.True(RoomHeat.HeatGoal(-20, 200, 2744, true) == Vitals.HeatedHouseMinimum + 20, "der Herd der Eisenzeit wärmt auch den größten Raum");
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

        Assert.Equal(RoomHeat.IceTarget, 25 - RoomHeat.ChillGoal(25, 100_000, 27), "viel Eis kühlt bis auf sein Ziel");
        Assert.True(RoomHeat.ChillGoal(0, 100, 27) == 0 && RoomHeat.ChillGoal(25, 60, 27) > RoomHeat.ChillGoal(25, 60, 256), "Eis kühlt kleine Räume stärker, und nie unter sein Ziel");
        Assert.True(RoomHeat.Air(5, 100, 0) == RoomHeat.FireTarget && RoomHeat.Air(30, 100, 0) == 30 && RoomHeat.Air(20, 0, 100) == RoomHeat.IceTarget && RoomHeat.Air(-9, 0, 5) == -9, "Luft im Raum");
    }

    /// <summary>Tageslicht und Keller wie in Vintage Story: Die Zahlen kommen aus dessen Formeln (Raumtemperatur, Bodengewicht, Verderb-Kurve).</summary>
    [Test]
    public static void SunSpoilsFoodAndCellarsKeepIt()
    {
        var w = new Blocks();
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= 6; z++) w.Map[Core.Offset(x, -1, z)] = BlockIds.Granite;
        Assert.Equal(15, RoomHeat.SunAt(w, Core), "unter freiem Himmel");
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++) w.Map[Core.Offset(x, 3, z)] = BlockIds.Granite;
        Assert.Equal(11, RoomHeat.SunAt(w, Core), "unter dem Vordach, vier Schritte bis ins Freie");
        void Walls(ushort roof)
        {
            for (int x = -2; x <= 2; x++)
            for (int y = 0; y <= 3; y++)
            for (int z = -2; z <= 2; z++)
                w.Map[Core.Offset(x, y, z)] = y == 3 ? roof : System.Math.Abs(x) == 2 || System.Math.Abs(z) == 2 ? BlockIds.Granite : BlockIds.Air;
        }
        Walls(BlockIds.Granite);
        Assert.Equal(0, RoomHeat.SunAt(w, Core), "ringsum zu");
        var dark = Rooms.Find(w, Core);
        Assert.True(dark is { IsCellar: true, SkylightShare: 0, OtherWalls: 0 } && dark.SoilWeight == 1, "dunkler Steinkeller");
        Assert.Equal(0.0, RoomHeat.SunWarmth(0, dark), "im Dunkeln wärmt nichts");

        // Freier Himmel: 0,6 je Lichtstufe über elf, höchstens zehn davon
        Assert.True(System.Math.Abs(RoomHeat.SunWarmth(15, default) - 6) < 1e-9, "in der prallen Sonne sechs Grad wärmer");
        Assert.True(RoomHeat.SunWarmth(11, default) is > 0 and < 1 && RoomHeat.SunWarmth(7, default) == 0, "im Schatten fast nichts, im Dunkeln nichts");
        var open = new RoomInfo(true, true, 27, 1, 54, 0); // Keller mit Glasdach
        Assert.True(System.Math.Abs(open.SoilWeight - 0.6) < 1e-9 && System.Math.Abs(RoomHeat.SunWarmth(15, open) - 15) < 1e-9, "unter Glas wird aus dem Keller ein Treibhaus");
        var hall = new RoomInfo(true, false, 400, 0, 100, 0);
        Assert.True(System.Math.Abs(RoomHeat.SunWarmth(15, hall) - 1) < 1e-9, "großer Raum ohne Himmel");

        // Verderben: 5 °C → 26 %, 20 °C → 75 %, Grenzen 10 % und 240 %
        Assert.True(System.Math.Abs(Farming.PerishRate(5) - 0.257) < 0.001 && System.Math.Abs(Farming.PerishRate(20) - 0.7505) < 0.001, $"{Farming.PerishRate(5):0.000} und {Farming.PerishRate(20):0.000}");
        Assert.True(Farming.PerishRate(-20) == 0.1 && Farming.PerishRate(60) == 2.4, "Grenzen");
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
        Assert.True(g.Server.ClimateAtForTest(o.Offset(2, 1, 2)).IsRoom && System.Math.Abs(Air() + 10) < 0.01 && System.Math.Abs(Store() + 10) < 0.01, $"ohne Feuer wie draußen: {Air():0.0}, Truhe {Store():0.0}");

        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        double want = -10 + RoomHeat.HeatGoal(-10, RoomHeat.CampfireWatts, g.Server.RoomCellsForTest(o.Offset(2, 1, 2)), false);
        Assert.True(g.Within(60, () => Air() > -10), "es wird wärmer");
        Assert.True(Air() < want - 3, "aber nicht auf einen Schlag");
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.1), $"am Ende {want:0.0} °C, hier {Air():0.0}");
        Assert.True(System.Math.Abs(Store() - Air()) < 0.5, $"auch in der Truhe ({Store():0.0} °C)");
        Assert.True(g.Within(100, () => g.Anna.Stats is { } s && System.Math.Abs(s.Temperature - want) < 0.5), $"der Spieler sieht die Luft im Raum: {g.Anna.Stats?.Temperature}");
        Assert.True(System.Math.Abs(g.Server.PlaceTemperatureForTest(o.Offset(2, 1, 2)) - want) < 1, "der Fühler am Steuerkasten auch");
        g.Anna.UseBlock(chest);
        Assert.True(g.Within(60, () => g.Anna.Container is { Kind: ContainerKind.Chest } c && c.Info.Contains("Essen verdirbt mit")), $"die Truhe sagt es: {g.Anna.Container?.Info}");

        // Tür auf: Es ist kein Raum mehr. Tür zu: Er wird neu warm, von vorn
        Door(true);
        Assert.True(g.Within(20 * 12, () => System.Math.Abs(Air() + 10) < 0.01), $"Tür offen: {Air():0.0}");
        Door(false);
        Assert.True(g.Within(20 * 12, () => Air() > -9.9), "Tür zu");
        Assert.True(Air() < want - 3, $"muss erst wieder warm werden ({Air():0.0} °C)");
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.1), "wieder warm");

        // Feuer aus: Es hält eine Weile
        g.Build((fire, BlockIds.Air));
        g.Ticks(20);
        Assert.True(Air() > want - 3, $"kurz danach noch {Air():0.0} °C");
        Assert.True(g.Within(20 * 30, () => Air() < want - 5), "dann kühlt er aus");
    }

    [Test]
    public static void IceMeltsAsFastAsItCools()
    {
        double Hours(double natural, int cells, int barrels) => RoomHeat.MeltHours(RoomHeat.ChillGoal(natural, barrels * RoomHeat.IceWatts, cells), cells, 1.0 / barrels);
        Assert.True(System.Math.Abs(Hours(25, 784, 1) - RoomHeat.IceHours) < 1e-9, "im großen Saal arbeitet das Eis mit voller Leistung");
        Assert.True(Hours(25, 27, 1) is > 1 and < 1.5, $"eine warme Kammer braucht fast alles ({Hours(25, 27, 1):0.00} h)");
        Assert.True(Hours(Farming.CellarTemperature, 27, 1) > 5 * Hours(25, 27, 1), "im Keller hält es viel länger");
        Assert.True(System.Math.Abs(Hours(25, 27, 2) - 2 * Hours(25, 27, 1)) < 1e-9, "zwei Fässer teilen sich die Arbeit");
        double all = RoomHeat.IceWatts + RoomHeat.BucketWatts;
        double barrel = IceVessels.RoomHours(IceVessels.Barrel, 25, 27, all), bucket = IceVessels.RoomHours(IceVessels.Bucket, 25, 27, all);
        Assert.True(System.Math.Abs(bucket / barrel - RoomHeat.IceWatts / RoomHeat.BucketWatts) < 1e-9, $"der Eimer trägt den kleineren Teil: {barrel:0.00} und {bucket:0.00} h");
        double used = RoomHeat.IceHours * RoomHeat.IceWatts * (1 / barrel + 1 / bucket);
        Assert.True(System.Math.Abs(used - RoomHeat.ChillGoal(25, all, 27) * Estate.WattsPerDegree * Estate.RoomSize(27)) < 1e-6, "zusammen schmilzt so viel, wie die beiden kühlen");
        Assert.True(IceVessels.RoomHours(IceVessels.Bucket, 25, 784, RoomHeat.BucketWatts) is > 2.3 and < 2.5, "allein mit voller Leistung hält ein Klumpen im Eimer länger als im Fass");
        Assert.True(double.IsPositiveInfinity(Hours(RoomHeat.IceTarget, 27, 1)) && double.IsPositiveInfinity(Hours(-5, 27, 1)), "wo nichts zu kühlen ist, schmilzt nichts weg");
    }

    [Test]
    public static void IceInBarrelAndBucketCoolsTheWholeRoom()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = 24;
        var o = g.At.Offset(0, 1, 2);
        BlockPos tub = o, pail = o.Offset(1, 0, 0), chest = o.Offset(4, 0, 0), door = o.Offset(2, 0, 5), middle = o.Offset(2, 1, 2);
        void Door(bool open) => g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, open, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, open, true)));
        // große Halle aus Holz: kein Keller, das Eis allein macht die Kälte
        g.Build([.. Hall(o, 8, 4, 5, BlockIds.Planks, BlockIds.Planks), (tub, BlockIds.Barrel), (pail, BlockIds.StandingBucket), (chest, BlockIds.Chest)]);
        Door(false);
        g.Stand(o.Offset(4, 0, 4));
        double Air() => g.Server.ClimateAtForTest(middle).Plant;
        double Store() => g.Server.StoreClimateAt(chest)!.Value.Temperature;
        g.Ticks(30);
        g.Put(tub, Barrels.LiquidSlot, ItemIds.WaterLiquid, 50);
        g.Put(pail, 0, ItemIds.WaterLiquid, 10);
        g.Ticks(30);
        Assert.True(System.Math.Abs(Air() - 24) < 0.01 && Store() > 23.5, $"Wasser allein kühlt nicht: {Air():0.0}, Truhe {Store():0.0}");

        int cells = g.Server.RoomCellsForTest(middle);
        double want = 24 - RoomHeat.ChillGoal(24, RoomHeat.IceWatts, cells);
        g.Server.PutInContainerForTest(tub, Barrels.LiquidSlot, ItemStack.Empty);
        g.Server.PutInContainerForTest(pail, 0, ItemStack.Empty);
        g.Put(tub, Barrels.IceSlot, ItemIds.IceLump, 50);
        Assert.True(want is > 10 and < 20, $"{cells} freie Blöcke, erreichbar {want:0.0} °C");
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.1), $"am Ende {want:0.0} °C, hier {Air():0.0}");
        Assert.True(System.Math.Abs(Store() - want) < 0.5, $"auch in der Truhe ({Store():0.0} °C)");
        Assert.True(g.Within(100, () => g.Anna.Stats is { } s && System.Math.Abs(s.Temperature - want) < 0.5), $"der Spieler merkt es: {g.Anna.Stats?.Temperature}");
        Assert.True(g.Server.IceVesselForTest(tub) is { Lumps: > 0, Hours: var hours } && System.Math.Abs(hours - RoomHeat.IceHours) < 0.01, $"volle Leistung: {g.Server.IceVesselForTest(tub)}");
        Assert.True(g.Info(tub).Contains(" Eis") && g.Info(tub).Contains("reicht noch") && g.Info(tub).Contains("Raum: "), g.Info(tub));

        // ein Feuer dagegen: beides zählt
        var fire = o.Offset(7, 0, 0);
        g.Build((fire, BlockIds.Campfire));
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        g.Ticks(40);
        Assert.True(System.Math.Abs(Air() - want) < 0.5, $"bei 24 °C draußen heizt ein Feuer nicht zusätzlich ({Air():0.0} °C)");
        g.Build((fire, BlockIds.Air));

        // offene Tür: Es ist kein Raum mehr, das Eis schmilzt wie im Freien
        Door(true);
        Assert.True(g.Within(20 * 12, () => System.Math.Abs(Air() - 24) < 0.01 && g.Info(tub).Contains("Kein geschlossener Raum")), $"Tür offen: {Air():0.0}, {g.Info(tub)}");
        Door(false);
        Assert.True(g.Within(20 * 40, () => System.Math.Abs(Air() - want) < 0.1), "wieder kühl");

        // ein Eimer dazu: Die beiden addieren sich; der Eimer allein kühlt schwächer
        double both = 24 - RoomHeat.ChillGoal(24, RoomHeat.IceWatts + RoomHeat.BucketWatts, cells), alone = 24 - RoomHeat.ChillGoal(24, RoomHeat.BucketWatts, cells);
        g.Put(pail, IceVessels.Bucket.Ice, ItemIds.IceLump, 10);
        Assert.True(both < want - 1 && g.Within(20 * 30, () => System.Math.Abs(Air() - both) < 0.1), $"mit Fass und Eimer {both:0.0} °C, hier {Air():0.0}");
        g.Server.PutInContainerForTest(tub, Barrels.IceSlot, ItemStack.Empty);
        Assert.True(alone > want + 1 && g.Within(20 * 60, () => System.Math.Abs(Air() - alone) < 0.1), $"nur mit dem Eimer {alone:0.0} °C, hier {Air():0.0}");
        g.Put(tub, Barrels.IceSlot, ItemIds.IceLump, 50);
        g.Server.PutInContainerForTest(pail, IceVessels.Bucket.Ice, ItemStack.Empty);
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(Air() - want) < 0.1), "wieder das Fass allein");

        // Eis weg: Es wird langsam wieder warm
        g.Server.PutInContainerForTest(tub, Barrels.IceSlot, ItemStack.Empty);
        g.Ticks(20);
        Assert.True(Air() < want + 3, $"kurz danach noch {Air():0.0} °C");
        Assert.True(g.Within(20 * 60, () => Air() > want + 6), "dann wird es warm");
    }
}
