using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Vorrat, Teil Salz: Siedepfanne, Lake, Pökeln und Einlegen im Fass.</summary>
public static class CuringTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Barrel(ItemStack raw = default, ItemStack done = default, ItemStack tank = default, ItemStack salt = default) => [raw, done, tank, salt];

    // ---------------- Zahlen ----------------

    [Test]
    public static void NumbersOfCuringAndPickling()
    {
        foreach (var c in Larder.Cures)
        {
            var (raw, cured) = (ItemRegistry.Get(c.Raw), ItemRegistry.Get(c.Cured));
            string what = $"{raw.Name} → {cured.Name}";
            Assert.True(c.Salt > 0 != c.Brine > 0, what + ": entweder trocken oder in Lake");
            Assert.True(ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, c.Raw), what + ": darf ins Fass");
            Assert.True(ContainerRules.SlotLimit(ContainerKind.Barrel, c.Raw, Barrels.InputSlot) is >= 24 and <= 64, what + ": Menge");
            Assert.True(Barrels.All.All(r => r.Item != c.Raw || r.Liquid == Selfcraft.Core.Content.PantryIds.VinegarLiquid), what + ": kommt keinem alten Fassrezept in die Quere");
            double fresh = Farming.ShelfLifeDays(c.Raw), keeps = Farming.ShelfLifeDays(c.Cured);
            Assert.True(keeps >= (c.Salt > 0 ? 108 : 27) && (keeps > fresh || c.Raw == ItemIds.Soybean), $"{what}: hält {keeps:0} statt {fresh:0} Tage");
            Assert.True(cured.Food is { Satiety: > 0 }, what + ": essbar ohne Feuer");
            Assert.True(ItemCatalog.ProcessesFor(c.Cured).Any(p => p.Station == ContainerKind.Barrel && p.Input == c.Raw), what + ": im Nachschlagewerk");
        }
        float roast = ItemRegistry.Get(ItemIds.CookedMeat).Food!.Satiety, fried = ItemRegistry.Get(ItemIds.FriedFillet).Food!.Satiety;
        Assert.True(LarderItems.CuredMeatSatiety < roast && LarderItems.CuredMeatSatiety > roast / 2, "Pökelfleisch sättigt etwas weniger als Braten");
        Assert.True(LarderItems.CuredFishSatiety < fried && LarderItems.CuredFishSatiety > fried / 2, "Pökelfisch etwas weniger als gebratener");
        Assert.True(!ContainerRules.Accepts(ContainerKind.Barrel, Larder.BarrelSaltSlot, ItemIds.RawMeat) && !ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, ItemIds.Salt)
                    && ContainerRules.Accepts(ContainerKind.Barrel, Larder.BarrelSaltSlot, ItemIds.Salt), "Salz hat sein eigenes Feld");
        // Topf und Brot
        Assert.True(Larder.Cures.All(c => Cooking.IsIngredient(c.Cured) && Sandwiches.IsTopping(c.Cured) && Sandwiches.ToppingTile(c.Cured) >= 0), "in den Eintopf und aufs Brot");
        var stew = Cooking.Evaluate([S(ItemIds.CuredMeat, 2), S(ItemIds.CuredMeat, 2), S(ItemIds.Sauerkraut, 2), S(ItemIds.Turnip, 2)]);
        Assert.Equal(MealKind.MeatStew, stew.Meal, "Eintopf im Winter");
        Assert.Equal("Fischeintopf mit Rübe", Cooking.DishName(new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0,
            Cooking.Mix([ItemIds.CuredFish, ItemIds.RawFillet, ItemIds.Turnip]))), "Pökelfisch ist Fisch");
    }

    [Test]
    public static void SaltTurnsTheWholeBarrelIntoBrineOrNothing()
    {
        var short1 = Barrel(tank: S(ItemIds.WaterLiquid, 11), salt: S(ItemIds.Salt, 5));
        Assert.True(!Larder.MixBrine(short1) && short1[Barrels.LiquidSlot].Id == ItemIds.WaterLiquid && short1[Larder.BarrelSaltSlot].Count == 5, "zu wenig Salz: nichts geschieht");
        Assert.True(Larder.CureText(short1, 0).Contains("fehlen 1 Salz"), Larder.CureText(short1, 0));
        var enough = Barrel(tank: S(ItemIds.WaterLiquid, 11), salt: S(ItemIds.Salt, 8));
        Assert.True(Larder.MixBrine(enough) && enough[Barrels.LiquidSlot] == S(ItemIds.BrineLiquid, 11) && enough[Larder.BarrelSaltSlot].Count == 2, "11 l brauchen 6 Salz");
        Assert.True(!Larder.MixBrine(enough), "Lake bleibt Lake");
        Assert.True(!Larder.MixBrine(Barrel(tank: S(ItemIds.MilkLiquid, 10), salt: S(ItemIds.Salt, 20))), "Milch wird keine Lake");
        // Eimer: Lake hinein und heraus; ein Rest Meerwasser bleibt Meerwasser, ein leerer Eimer nicht
        var bucket = Barrels.UseBucket(enough, S(ItemIds.Bucket))!.Value;
        Assert.True(bucket.Id == ItemIds.BucketBrine && Barrels.LitersIn(bucket) == 10 && Barrels.LiquidIn(bucket.Id) == ItemIds.BrineLiquid, "Eimer Lake");
        var nearly = Barrel(tank: S(ItemIds.WaterLiquid, Barrels.Liters - 4));
        var rest = Barrels.UseBucket(nearly, Larder.SeaBucket(10))!.Value;
        Assert.True(Larder.IsSeaWater(rest) && Barrels.LitersIn(rest) == 6, "Rest Meerwasser");
        var gone = Barrels.UseBucket(Barrel(), Larder.SeaBucket(10))!.Value;
        Assert.Equal(S(ItemIds.Bucket), gone, "leer ist es ein gewöhnlicher Eimer");
        Assert.True(!Larder.IsSeaWater(Barrels.Bucket(ItemIds.WaterLiquid, 10)), "gewöhnliches Wasser ist süß");
    }

    [Test]
    public static void TheBarrelKnowsWhatIsMissing()
    {
        CureStand Stand(ItemStack[] slots) => Larder.StandOf(slots).Stand;
        Assert.Equal(CureStand.None, Stand(Barrel()), "leer");
        Assert.Equal((CureStand.NeedsSalt, 7), Larder.StandOf(Barrel(S(ItemIds.RawMeat, 6), salt: S(ItemIds.Salt, 5))), "je Stück zwei Salz");
        Assert.Equal(CureStand.Runs, Stand(Barrel(S(ItemIds.RawMeat, 6), salt: S(ItemIds.Salt, 12))), "trocken und genug");
        Assert.Equal(CureStand.NeedsDry, Stand(Barrel(S(ItemIds.RawFillet, 6), tank: S(ItemIds.BrineLiquid, 20), salt: S(ItemIds.Salt, 12))), "Fisch nicht in Lake");
        Assert.Equal((CureStand.NeedsBrine, 9), Larder.StandOf(Barrel(S(ItemIds.Cabbage, 9), tank: S(ItemIds.WaterLiquid, 20))), "Wasser ist keine Lake");
        Assert.Equal((CureStand.NeedsBrine, 2), Larder.StandOf(Barrel(S(ItemIds.Carrot, 9), tank: S(ItemIds.BrineLiquid, 7))), "zu wenig Lake");
        Assert.Equal(CureStand.Runs, Stand(Barrel(S(ItemIds.Carrot, 9), S(ItemIds.PickledVegetables, 5), S(ItemIds.BrineLiquid, 9))), "zum selben dazu");
        Assert.Equal(CureStand.Blocked, Stand(Barrel(S(ItemIds.Carrot, 9), S(ItemIds.Sauerkraut, 5), S(ItemIds.BrineLiquid, 9))), "anderes liegt im Weg");
        Assert.Equal(CureStand.Blocked, Stand(Barrel(S(ItemIds.Carrot, 9), S(ItemIds.PickledVegetables, 60), S(ItemIds.BrineLiquid, 9))), "kein Platz mehr");

        var slots = Barrel(S(ItemIds.RawPoultry, 6), S(ItemIds.CuredMeat, 3), salt: S(ItemIds.Salt, 15));
        Larder.Finish(slots, 0);
        Assert.True(slots[0].IsEmpty && slots[1] is { Id: ItemIds.CuredMeat, Count: 9 } && slots[2].IsEmpty && slots[3] == S(ItemIds.Salt, 3), "12 Salz für 6 Stück");
        var kraut = Barrel(S(ItemIds.Cabbage, 8), tank: S(ItemIds.BrineLiquid, 20), salt: S(ItemIds.Salt, 4));
        Larder.Finish(kraut, 0);
        Assert.True(kraut[0].IsEmpty && kraut[1] is { Id: ItemIds.Sauerkraut, Count: 8 } && kraut[2] == S(ItemIds.BrineLiquid, 12) && kraut[3].Count == 4, "8 l Lake für 8 Kohl");
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Was beim Anschauen dasteht, aus dem, was der Server allen meldet.</summary>
    [Test]
    public static void LookingAtBarrelAndPanTellsWhatIsGoingOn()
    {
        string Tub(ItemStack raw = default, ItemStack done = default, ItemStack tank = default, ItemStack salt = default, ItemStack making = default) =>
            Larder.ContentText(BlockIds.Barrel, [raw, done, tank, salt, making])!;
        Assert.Equal("Leer", Larder.ContentText(BlockIds.Barrel, null), "ohne Meldung");
        Assert.Equal("20 l Lake", Tub(tank: S(ItemIds.BrineLiquid, 20)), "Lake");
        Assert.Equal("Pökelfleisch, noch 2 Tage", Tub(S(ItemIds.RawMeat, 4), salt: S(ItemIds.Salt, 8), making: S(ItemIds.CuredMeat, 48)), "Restzeit");
        Assert.Equal("Pökelfleisch, noch 1 Stunde", Tub(S(ItemIds.RawMeat, 4), salt: S(ItemIds.Salt, 8), making: S(ItemIds.CuredMeat, 1)), "gleich fertig");
        Assert.Equal("Zum Pökeln fehlen 3 Salz", Tub(S(ItemIds.RawMeat, 4), salt: S(ItemIds.Salt, 5)), "was fehlt");
        Assert.Equal("12 Sauerkraut, 8 l Lake", Tub(done: S(ItemIds.Sauerkraut, 12), tank: S(ItemIds.BrineLiquid, 8)), "fertig");
        Assert.True(!Tub(S(ItemIds.RawMeat, 4), salt: S(ItemIds.Salt, 8)).Contains("Tag"), "ohne Restzeit vom Server keine geratene");
        Assert.Equal("Leer", Larder.ContentText(Larder.CopperPan, null), "Pfanne ohne Meldung");
        Assert.Equal("12 l Meerwasser, 3 Salz", Larder.ContentText(Larder.CopperPan + 1, [S(ItemIds.WaterLiquid, 12), S(ItemIds.Salt, 3)]), "Pfanne siedet");
        Assert.Equal("3 Salz", Larder.ContentText(Larder.BronzePan, [default, S(ItemIds.Salt, 3)]), "trocken gekocht");
        Assert.Equal(null, Larder.ContentText(BlockIds.Chest, null), "andere Blöcke haben ihre eigene Zeile");

        using var rig = new Rig();
        var meat = CuringTests.Tub(rig, 2, S(ItemIds.RawMeat, 4), S(ItemIds.Salt, 8));
        var milk = CuringTests.Tub(rig, 4, S(ItemIds.PickledVegetables), tank: S(ItemIds.MilkLiquid, 26));
        string Seen(BlockPos at) => Larder.ContentText(rig.Block(at), rig.Client.Displays.GetValueOrDefault(at))!;
        Assert.Eventually(() => Seen(meat) == "Pökelfleisch, noch 20 Tage", rig.Pump, "frisch eingesalzen");
        Assert.Eventually(() => Seen(milk).StartsWith("Quark, noch "), rig.Pump, "Milch im Fass");
        Days(rig, 18);
        Assert.Eventually(() => Seen(meat) == "Pökelfleisch, noch 2 Tage", rig.Pump, "achtzehn Tage später: " + Seen(meat));
        Days(rig, 2.05);
        Assert.Eventually(() => Seen(meat) == "4 Pökelfleisch", rig.Pump, "fertig: " + Seen(meat));
        rig.Server.PutInContainerForTest(meat, Barrels.OutputSlot, ItemStack.Empty);
        Assert.Eventually(() => Seen(meat) == "Leer", rig.Pump, "ausgeräumt");
    }

    /// <summary>Ein Fass (auf Stein) mit diesem Inhalt.</summary>
    private static BlockPos Tub(Rig rig, int x, ItemStack raw, ItemStack salt = default, ItemStack tank = default)
    {
        var at = rig.At(x);
        rig.Build((at.Offset(0, -1, 0), BlockIds.Stone), (at, BlockIds.Barrel));
        rig.Server.PutInContainerForTest(at, Larder.BarrelSaltSlot, salt);
        rig.Server.PutInContainerForTest(at, Barrels.LiquidSlot, tank);
        rig.Server.PutInContainerForTest(at, Barrels.InputSlot, raw);
        return at;
    }

    private static ItemStack[] In(GameServer server, BlockPos at) => server.ContainerSlotsForTest(at);

    private static void Days(Rig rig, double days)
    {
        Wait(rig); // das Fass hat gesehen, was darin liegt
        rig.Server.PassDaysForTest(days);
        Wait(rig);
    }

    private static void Wait(Rig rig)
    {
        for (int i = 0; i < 20; i++) { rig.Pump(); Thread.Sleep(10); }
    }

    /// <summary>Warten, bis der Server wieder einmal nach Verdorbenem gesehen hat (alle zwei Sekunden, das erste Mal zählt nichts).</summary>
    private static void AfterSpoiling(Rig rig)
    {
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.ElapsedMilliseconds < 2150; Thread.Sleep(10)) rig.Pump();
    }

    private static double Progress(GameServer server, BlockPos at) => server.CuringForTest(at)!.Value.Progress;

    [Test]
    public static void MeatCuresInTwentyDaysAndDoesNotRotMeanwhile()
    {
        using var rig = new Rig();
        AfterSpoiling(rig);
        int tomorrow = (int)((rig.Server.TotalDays + 1) * Farming.MinutesPerDay); // dann wäre es verdorben
        var salted = Tub(rig, 2, S(ItemIds.RawMeat, 8) with { Data = tomorrow }, S(ItemIds.Salt, 20));
        var fish = Tub(rig, -2, S(ItemIds.RawFillet, 5) with { Data = tomorrow }, S(ItemIds.Salt, 10));
        var plain = Tub(rig, 4, S(ItemIds.RawMeat, 4) with { Data = tomorrow });
        Days(rig, Larder.MeatDays - 1);
        Assert.True(In(rig.Server, salted) is [{ Id: ItemIds.RawMeat, Count: 8 }, { IsEmpty: true }, _, { Count: 20 }, ..], $"noch nicht fertig, das Salz ist noch da: {string.Join(", ", In(rig.Server, salted))}");
        Assert.True(Progress(rig.Server, salted) is > 0.93 and < 0.97, $"{Progress(rig.Server, salted):0.00}");
        Days(rig, 1.05);
        Assert.True(In(rig.Server, salted) is [{ IsEmpty: true }, { Id: ItemIds.CuredMeat, Count: 8 }, _, { Count: 4 }, ..], $"acht Stück für 16 Salz: {string.Join(", ", In(rig.Server, salted))}");
        Assert.True(In(rig.Server, fish) is [{ IsEmpty: true }, { Id: ItemIds.CuredFish, Count: 5 }, _, { IsEmpty: true }, ..], "Fisch ebenso");
        Assert.Eventually(() => In(rig.Server, plain)[0].Id == ItemIds.Rot, rig.Pump, "ohne Salz verdorben");
        // hält viele Jahre
        Days(rig, 107);
        Thread.Sleep(2500); // einmal nach Verdorbenem gesehen
        Assert.Equal(ItemIds.CuredMeat, In(rig.Server, salted)[1].Id, "nach einem Jahr noch gut");
    }

    [Test]
    public static void VegetablesPickleInBrineMadeInTheBarrel()
    {
        using var rig = new Rig();
        var tub = Tub(rig, 2, ItemStack.Empty);
        foreach (int liters in new[] { 10, 20 })
        {
            rig.Server.ClearInventoryForTest("Anna");
            rig.Server.SetSlotForTest("Anna", 0, Larder.SeaBucket(10)); // im Fass ist auch Meerwasser nur Wasser
            rig.Client.SelectSlot(0);
            rig.Stand();
            Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketWater, rig.Pump, "Eimer");
            rig.Client.UseBlock(tub);
            Assert.Eventually(() => In(rig.Server, tub)[Barrels.LiquidSlot] == S(ItemIds.WaterLiquid, liters), rig.Pump, liters + " l");
        }
        rig.Server.PutInContainerForTest(tub, Barrels.InputSlot, S(ItemIds.Cabbage, 12));
        rig.Server.PutInContainerForTest(tub, Larder.BarrelSaltSlot, S(ItemIds.Salt, 9));
        Days(rig, 1);
        Assert.True(In(rig.Server, tub) is [{ Id: ItemIds.Cabbage }, _, { Id: ItemIds.WaterLiquid }, { Count: 9 }, ..] && Progress(rig.Server, tub) == 0, "neun Salz reichen nicht für 20 l");
        rig.Server.PutInContainerForTest(tub, Larder.BarrelSaltSlot, S(ItemIds.Salt, 11));
        Days(rig, Larder.PickleDays - 0.1);
        Assert.True(In(rig.Server, tub) is [{ Id: ItemIds.Cabbage, Count: 12 }, { IsEmpty: true }, { Id: ItemIds.BrineLiquid, Count: 20 }, { Count: 1 }, ..], "Lake, der Kohl liegt darin");
        Days(rig, 0.15);
        Assert.True(In(rig.Server, tub) is [{ IsEmpty: true }, { Id: ItemIds.Sauerkraut, Count: 12 }, { Id: ItemIds.BrineLiquid, Count: 8 }, { Count: 1 }, ..], "Sauerkraut, ein Liter je Kohl ist weg");
    }

    [Test]
    public static void VinegarAndBrineDoNotGetInEachOthersWay()
    {
        using var rig = new Rig();
        ushort vinegar = Selfcraft.Core.Content.PantryIds.VinegarLiquid, pickles = Selfcraft.Core.Content.PantryIds.VinegarPickles;
        var sour = Tub(rig, 2, S(ItemIds.Cabbage, 8), tank: S(vinegar, 4));
        var swap = Tub(rig, -2, S(ItemIds.Cabbage, 8), tank: S(vinegar, 4));
        Days(rig, 1);
        Assert.True(Progress(rig.Server, sour) is > 0.45 and < 0.55, $"nach einem von zwei Tagen: {Progress(rig.Server, sour):0.00}");
        var slots = In(rig.Server, sour);
        Assert.Equal("", Larder.CureText(slots, 0.5), "in Essig fehlt keine Lake");
        Assert.True(Barrels.BrewText(slots, 0.5).StartsWith("8 ", System.StringComparison.Ordinal), Barrels.BrewText(slots, 0.5));
        // Essig gegen Lake getauscht: Das Einlegen beginnt von vorn
        rig.Server.PutInContainerForTest(swap, Barrels.LiquidSlot, S(ItemIds.BrineLiquid, 8));
        Days(rig, 0.5);
        Assert.True(Progress(rig.Server, swap) < 0.1, $"in der Lake von vorn: {Progress(rig.Server, swap):0.00}");
        Assert.True(In(rig.Server, swap)[Barrels.InputSlot] is { Id: ItemIds.Cabbage, Count: 8 }, $"der Kohl ist noch roh: {In(rig.Server, swap)[Barrels.InputSlot]}");
        Days(rig, 0.6);
        Assert.True(In(rig.Server, sour) is [{ IsEmpty: true }, { Count: 8 } done, { IsEmpty: true }, ..] && done.Id == pickles, "Essiggemüse, der Essig ist verbraucht");
    }

    [Test]
    public static void LaterPiecesTakeTheirTimeAndEarlyOnesComeBackRaw()
    {
        using var rig = new Rig();
        var tub = Tub(rig, 2, S(ItemIds.RawMeat, 4), S(ItemIds.Salt, 16));
        Days(rig, Larder.MeatDays / 2);
        rig.Server.PutInContainerForTest(tub, Barrels.InputSlot, S(ItemIds.RawMeat, 8)); // vier dazu
        Wait(rig);
        Assert.True(Progress(rig.Server, tub) is > 0.24 and < 0.27, $"halbe Zeit für die Hälfte der Stücke: {Progress(rig.Server, tub):0.00}");
        rig.Server.PutInContainerForTest(tub, Barrels.InputSlot, S(ItemIds.RawMeat, 5));
        Wait(rig);
        Assert.True(Progress(rig.Server, tub) is > 0.24 and < 0.27, "wegnehmen ändert nichts am Rest");
        rig.Server.PutInContainerForTest(tub, Barrels.InputSlot, ItemStack.Empty);
        Wait(rig);
        rig.Server.PutInContainerForTest(tub, Barrels.InputSlot, S(ItemIds.RawMeat, 5));
        Wait(rig);
        Assert.True(Progress(rig.Server, tub) < 0.02, "ganz neu hineingelegt beginnt es von vorn");
        // Abbauen mittendrin: das Fleisch ist roh, das Salz ist noch da
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(tub);
        Assert.Eventually(() => rig.Block(tub) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(5, rig.Settled(ItemIds.RawMeat), "Fleisch");
        Assert.Equal(16, rig.Total(ItemIds.Salt), "Salz");
        Assert.Equal(0, rig.Total(ItemIds.CuredMeat), "nichts Gepökeltes");
    }

    /// <summary>Ein Stück mehr, als das Salz oder die Lake reicht: Es steht still und geht danach weiter. In der Pause verdirbt das Rohe.</summary>
    [Test]
    public static void TooMuchInTheBarrelPausesInsteadOfStartingOver()
    {
        using var rig = new Rig();
        AfterSpoiling(rig);
        int Stamp(double days) => (int)((rig.Server.TotalDays + days) * Farming.MinutesPerDay);
        void Is(BlockPos at, double progress, string what) => Assert.True(System.Math.Abs(Progress(rig.Server, at) - progress) < 0.02, $"{what}: {Progress(rig.Server, at):0.00} statt {progress:0.00}");
        void Put(BlockPos at, int slot, ItemStack s) => rig.Server.PutInContainerForTest(at, slot, s);

        var meat = Tub(rig, 2, S(ItemIds.RawMeat, 4) with { Data = Stamp(100) }, S(ItemIds.Salt, 8));
        var kraut = Tub(rig, -2, S(ItemIds.Cabbage, 8) with { Data = Stamp(100) }, tank: S(ItemIds.BrineLiquid, 8));
        var rots = Tub(rig, 4, S(ItemIds.RawMeat, 3) with { Data = Stamp(0.3) }, S(ItemIds.Salt, 6));
        Days(rig, 7);
        Is(meat, 0.35, "sieben von zwanzig Tagen");
        Is(kraut, 0.5, "sieben von vierzehn Tagen");
        AfterSpoiling(rig);
        Assert.Equal(ItemIds.RawMeat, In(rig.Server, rots)[0].Id, "im Salz nicht verdorben");

        // eines dazu, das Salz reicht nur für vier: Fünf Stück teilen sich den Fortschritt von vieren, und die Uhr steht
        Put(meat, Barrels.InputSlot, S(ItemIds.RawMeat, 5) with { Data = Stamp(100) });
        Put(kraut, Barrels.LiquidSlot, S(ItemIds.BrineLiquid, 7));
        Put(rots, Larder.BarrelSaltSlot, S(ItemIds.Salt, 5));
        Days(rig, 2);
        Is(meat, 0.28, "angehalten, nicht gelöscht");
        Is(kraut, 0.5, "ebenso ohne genug Lake");
        Assert.True(In(rig.Server, meat) is [{ Id: ItemIds.RawMeat, Count: 5 }, { IsEmpty: true }, _, { Count: 8 }, ..], "noch alles da");
        Assert.True(Larder.CureText(In(rig.Server, meat), Progress(rig.Server, meat)) == "Angehalten: Zum Pökeln fehlen 2 Salz.", Larder.CureText(In(rig.Server, meat), Progress(rig.Server, meat)));
        Assert.Eventually(() => In(rig.Server, rots)[0].Id == ItemIds.Rot, rig.Pump, "in der Pause verdirbt das Fleisch");
        Wait(rig);
        Assert.Equal(0.0, Progress(rig.Server, rots), "Verdorbenes pökelt nicht weiter");

        // nachgefüllt: Es fehlt nur noch der Rest
        Put(meat, Larder.BarrelSaltSlot, S(ItemIds.Salt, 10));
        Put(kraut, Barrels.LiquidSlot, S(ItemIds.BrineLiquid, 8));
        Days(rig, 5.6);
        Is(meat, 0.56, "geht weiter");
        Is(kraut, 0.9, "auch das Kraut");
        Days(rig, 9.2);
        Assert.True(In(rig.Server, meat) is [{ IsEmpty: true }, { Id: ItemIds.CuredMeat, Count: 5 }, _, { IsEmpty: true }, ..], "fertig nach dem Rest der Zeit");
        Assert.True(In(rig.Server, kraut) is [{ IsEmpty: true }, { Id: ItemIds.Sauerkraut, Count: 8 }, { IsEmpty: true }, _, ..], "Sauerkraut");
    }

    /// <summary>Lake beim Fleisch hält das Pökeln nur an; Milch braucht das Fass für sich.</summary>
    [Test]
    public static void WrongLiquidPausesButMilkStartsOver()
    {
        using var rig = new Rig();
        var tub = Tub(rig, 2, S(ItemIds.RawMeat, 4) with { Data = (int)((rig.Server.TotalDays + 100) * Farming.MinutesPerDay) }, S(ItemIds.Salt, 8));
        Days(rig, Larder.MeatDays / 2);
        rig.Server.PutInContainerForTest(tub, Barrels.LiquidSlot, S(ItemIds.BrineLiquid, 10));
        Days(rig, 1);
        Assert.True(Progress(rig.Server, tub) is > 0.49 and < 0.52, $"Lake im Trockenfass: angehalten, {Progress(rig.Server, tub):0.00}");
        rig.Server.PutInContainerForTest(tub, Barrels.LiquidSlot, S(ItemIds.MilkLiquid, 10));
        Wait(rig);
        Assert.True(Progress(rig.Server, tub) < 0.1, $"der Quark beginnt von vorn: {Progress(rig.Server, tub):0.00}");
        rig.Server.PutInContainerForTest(tub, Barrels.LiquidSlot, ItemStack.Empty);
        Wait(rig);
        Assert.True(Progress(rig.Server, tub) < 0.02, $"und danach auch das Pökeln: {Progress(rig.Server, tub):0.00}");
    }

    [Test]
    public static void HalfCuredMeatIsStillHalfCuredAfterLoading()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos tub = default, pan = default;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                tub = MechanicsTests.Area(a, Pump);
                pan = tub.Offset(2, 1, 0);
                server.SetBlocks((tub.Offset(0, -1, 0), BlockIds.Stone), (tub, BlockIds.Barrel), (pan.Offset(0, -2, 0), BlockIds.Stone), (pan.Offset(0, -1, 0), BlockIds.Campfire), (pan, Larder.CopperPan));
                Assert.Eventually(() => a.World.GetBlock(tub) == BlockIds.Barrel && a.World.GetBlock(pan) == Larder.CopperPan, Pump, "Fass und Pfanne");
                server.PutInContainerForTest(tub, Larder.BarrelSaltSlot, S(ItemIds.Salt, 12));
                server.PutInContainerForTest(tub, Barrels.InputSlot, S(ItemIds.RawMeat, 6));
                server.PutInContainerForTest(pan, Larder.PanWaterSlot, S(ItemIds.WaterLiquid, 7));
                server.PutInContainerForTest(pan, Larder.PanSaltSlot, S(ItemIds.Salt, 3));
                Assert.Eventually(() => server.CuringForTest(tub)!.Value.Salt == 12, Pump, "gefüllt");
                Thread.Sleep(200);
                server.PassDaysForTest(Larder.MeatDays / 2);
                Assert.Eventually(() => Progress(server, tub) > 0.49, Pump, "halb fertig");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(tub.Chunk) && a.World.GetBlock(tub) == BlockIds.Barrel, Pump, "geladen");
                Assert.True(In(server, tub) is [{ Id: ItemIds.RawMeat, Count: 6 }, { IsEmpty: true }, _, { Id: ItemIds.Salt, Count: 12 }, ..], "Inhalt");
                Thread.Sleep(200);
                Assert.True(Progress(server, tub) is > 0.49 and < 0.55, $"noch halb fertig: {Progress(server, tub):0.00}");
                Assert.Equal((7, 3), server.SaltPanForTest(pan)!.Value, "Meerwasser und Salz in der Pfanne");
                server.PassDaysForTest(Larder.MeatDays / 2 + 0.05);
                Assert.Eventually(() => In(server, tub) is [{ IsEmpty: true }, { Id: ItemIds.CuredMeat, Count: 6 }, _, { IsEmpty: true }, ..], Pump, "fertig");
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    [Test]
    public static void TwoPlayersAtOneBarrelGetEveryPieceOnce()
    {
        using var rig = new Rig();
        using var ben = GameClient.Connect("127.0.0.1", rig.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        void Pump() { rig.Pump(); ben.Poll(_ => { }); }
        var tub = Tub(rig, 2, ItemStack.Empty, S(ItemIds.Salt, 14));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.ClearInventoryForTest("Ben");
        rig.Server.SetSlotForTest("Anna", 1, S(ItemIds.RawMeat, 4));
        rig.Server.SetSlotForTest("Ben", 1, S(ItemIds.RawMeat, 3));
        rig.Stand();
        ben.SendMove(new Vec3d(tub.X + 0.5, tub.Y, tub.Z + 2.5), 0, 0);
        rig.Client.SelectSlot(0);
        ben.SelectSlot(0);
        Assert.Eventually(() => rig.Client.Inventory[1].Count == 4 && ben.Inventory[1].Count == 3, Pump, "Fleisch bei beiden");
        rig.Client.UseBlock(tub);
        ben.UseBlock(tub);
        Assert.Eventually(() => rig.Client.Container?.Kind == ContainerKind.Barrel && ben.Container?.Kind == ContainerKind.Barrel, Pump, "beide haben das Fass offen");
        rig.Client.ClickSlot(SlotArea.Inventory, 1, 2);
        ben.ClickSlot(SlotArea.Inventory, 1, 2);
        Assert.Eventually(() => rig.Client.Container!.Slots[Barrels.InputSlot].Count == 7 && ben.Container!.Slots[Barrels.InputSlot].Count == 7, Pump, "beide sehen sieben Stück");
        rig.Server.PassDaysForTest(0.01);
        for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); }
        rig.Server.PassDaysForTest(Larder.MeatDays - 1);
        Assert.Eventually(() => rig.Client.Container!.Progress > 0.7 && ben.Container!.Progress > 0.7, Pump, "beide sehen die Restzeit laufen");
        Assert.True(Larder.CureText(ben.Container!.Slots, ben.Container.Progress) == "Pökelfleisch in 1,0 Spieltagen.", Larder.CureText(ben.Container!.Slots, ben.Container.Progress));
        rig.Server.PassDaysForTest(1.05);
        Assert.Eventually(() => rig.Client.Container!.Slots[Barrels.OutputSlot].Count == 7 && ben.Container!.Slots[Barrels.OutputSlot].Count == 7, Pump, "fertig");
        // beide greifen im selben Augenblick zu
        rig.Client.ClickSlot(SlotArea.Container, Barrels.OutputSlot, 2);
        ben.ClickSlot(SlotArea.Container, Barrels.OutputSlot, 2);
        rig.Client.ClickSlot(SlotArea.Container, Barrels.OutputSlot, 0);
        ben.ClickSlot(SlotArea.Container, Barrels.OutputSlot, 0);
        for (int i = 0; i < 50; i++) { Pump(); Thread.Sleep(10); }
        rig.Client.CloseInventory();
        ben.CloseInventory();
        for (int i = 0; i < 40; i++) { Pump(); Thread.Sleep(10); }
        int total = rig.Client.Inventory.CountOf(ItemIds.CuredMeat) + ben.Inventory.CountOf(ItemIds.CuredMeat) + rig.Server.LooseItemCount(ItemIds.CuredMeat) + In(rig.Server, tub)[1].Count;
        Assert.Equal(7, total, "kein Stück doppelt, keines verloren");
        Assert.Equal(0, rig.Client.Inventory.CountOf(ItemIds.RawMeat) + ben.Inventory.CountOf(ItemIds.RawMeat) + In(rig.Server, tub)[0].Count, "nichts Rohes übrig");
        Assert.True(In(rig.Server, tub)[Larder.BarrelSaltSlot].IsEmpty, "14 Salz verbraucht");
    }

    // ---------------- Siedepfanne ----------------

    [Test]
    public static void SeaWaterBoilsDownToSaltOverTheFire()
    {
        using var rig = new Rig();
        var fire = rig.At(2);
        var pan = fire.Offset(0, 1, 0);
        rig.Build((fire.Offset(0, -1, 0), BlockIds.Stone), (rig.At(4), BlockIds.Stone), (fire, BlockIds.Campfire));
        rig.Hold(Larder.CopperPan, 2);
        rig.Client.RequestPlace(rig.At(4, 1), 0);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Siedepfanne gehört auf eine Feuerstelle")), rig.Pump, "nur auf der Feuerstelle");
        rig.Place(pan, 0, Larder.CopperPan, "auf der Feuerstelle");

        void Bucket(ItemStack bucket)
        {
            rig.Server.ClearInventoryForTest("Anna");
            rig.Server.SetSlotForTest("Anna", 0, bucket);
            rig.Client.SelectSlot(0);
            rig.Stand();
            Assert.Eventually(() => rig.Client.Inventory[0].Id == bucket.Id && rig.Client.Inventory[0].Data == bucket.Data, rig.Pump, "in der Hand");
            rig.Client.UseBlock(pan);
        }
        (int Water, int Salt) Pan() => rig.Server.SaltPanForTest(pan)!.Value;

        Bucket(Barrels.Bucket(ItemIds.WaterLiquid, 10));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("gehört Meerwasser")), rig.Pump, "Süßwasser gibt nichts");
        Assert.Equal((0, 0), Pan(), "nichts hineingegossen");
        Bucket(Larder.SeaBucket(10));
        Assert.Eventually(() => Pan().Water == 10 && rig.Client.Inventory[0].Id == ItemIds.Bucket, rig.Pump, "zehn Liter");
        Bucket(Larder.SeaBucket(10));
        Assert.Eventually(() => Pan().Water == 20, rig.Pump, "zwanzig Liter");
        Bucket(Larder.SeaBucket(10));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("ist voll")), rig.Pump, "mehr fasst Kupfer nicht");
        Wait(rig);
        Assert.Equal((20, 0), Pan(), "ohne Feuer geschieht nichts");
        rig.Hold(ItemIds.Bucket, 1);
        rig.Client.UseBlock(pan);
        Assert.Eventually(() => Pan().Water == 10 && Larder.IsSeaWater(rig.Client.Inventory[0]), rig.Pump, "wieder herausgeschöpft: Meerwasser");

        rig.Server.SetBlockForTest(fire, BlockIds.CampfireLit);
        rig.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Firewood, 32));
        Assert.Eventually(() => rig.Block(pan) == Larder.CopperPan + 1, rig.Pump, "sie siedet");
        Assert.Eventually(() => Pan() == (0, 5), rig.Pump, "zehn Liter, fünf Salz");
        Assert.Eventually(() => rig.Block(pan) == Larder.CopperPan, rig.Pump, "leer gekocht");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(pan);
        rig.Client.UseBlock(pan);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Salt) == 5 && Pan() == (0, 0), rig.Pump, "Salz in der Hand");
        Assert.Equal(5, rig.Settled(ItemIds.Salt), "und nicht zweimal");

        // abbauen: Pfanne und Salz fallen heraus, das Wasser läuft aus
        rig.Server.PutInContainerForTest(pan, Larder.PanSaltSlot, S(ItemIds.Salt, 2));
        rig.Server.PutInContainerForTest(pan, Larder.PanWaterSlot, S(ItemIds.WaterLiquid, 9));
        rig.Client.RequestBreak(pan);
        Assert.Eventually(() => rig.Block(pan) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.True(rig.Settled(Larder.CopperPan) == 1 && rig.Total(ItemIds.Salt) is >= 7 and <= 8 && rig.Total(ItemIds.WaterLiquid) == 0, "Pfanne, Salz, kein Wasser");
    }

    [Test]
    public static void OnlyTheSeaIsSalty()
    {
        using var rig = new Rig();
        var gen = new TerrainGenerator(4711) { MeanTemperature = rig.Server.Climate.MeanTemperature };
        foreach (var kind in new[] { FishWater.Sea, FishWater.Lake })
        {
            BlockPos? found = null;
            for (int r = 1; r < 120 && found is null; r++)
            for (int k = -r; k < r && found is null; k++)
            foreach (var (dx, dz) in new[] { (k, -r), (r, k), (-k, r), (-r, -k) })
            {
                int x = rig.O.X + dx * 24, z = rig.O.Z + dz * 24;
                var g = gen.GroundAt(x, z);
                if (!g.Flooded || g.Water - g.Height < 3 || g.Water > WorldConstants.SeaLevel != (kind == FishWater.Lake) || gen.IsRiver(x, z)) continue;
                if (kind == FishWater.Sea && new[] { -16, 16 }.Any(d => !gen.GroundAt(x + d, z).Flooded || !gen.GroundAt(x, z + d).Flooded)) continue;
                found = new BlockPos(x, g.Water, z);
                break;
            }
            var water = found!.Value;
            Assert.True(rig.Server.RunCommand(FormattableString.Invariant($"/tp {water.X + 0.5:0.0} {water.Y + 1.2:0.0} {water.Z + 0.5:0.0} Anna")).Contains("ist jetzt bei"), "versetzt");
            Assert.Eventually(() => rig.Client.World.HasChunk(water.Chunk) && (rig.Server.PositionForTest("Anna")!.Value - water.Center).Length < 3, rig.Pump, "am Wasser", 60000);
            while (BlockRegistry.IsLiquid(rig.Block(water.Offset(0, 1, 0)))) water = water.Offset(0, 1, 0);
            rig.Client.World.Tide = rig.Server.TideForTest; // bei Ebbe liegt das Wasser tiefer; das Gestell ruft nur die Nachrichten ab
            while (!Waters.IsWet(rig.Client.World, water)) water = water.Offset(0, -1, 0);
            rig.Server.ClearInventoryForTest("Anna");
            rig.Server.SetSlotForTest("Anna", 0, S(ItemIds.Bucket));
            rig.Client.SelectSlot(0);
            Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.Bucket, rig.Pump, "leerer Eimer");
            rig.Client.UseBlock(water);
            Assert.Eventually(() => rig.Client.Inventory[0] is { Id: ItemIds.BucketWater, Data: 10 }, rig.Pump, $"geschöpft ({kind})");
            Assert.Equal(kind == FishWater.Sea, Larder.IsSeaWater(rig.Client.Inventory[0]), $"{kind}: salzig?");
            Assert.Equal(kind == FishWater.Sea ? "Eimer mit Meerwasser" : "Eimer mit Wasser", ItemRegistry.Describe(rig.Client.Inventory[0]).Split(" (")[0], "Name");
        }
    }
}
