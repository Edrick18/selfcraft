using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Dyeing: Färbepflanzen, Färbekessel, Waidküpe, Wäscheleine. Seide und Seife stehen in <see cref="SilkTests"/> und <see cref="SoapTests"/>.</summary>
public static class DyeingTests
{
    internal static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    internal static void Hold(this Rig rig, ItemStack held, bool sneak = false)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (!held.IsEmpty) rig.Server.SetSlotForTest("Anna", 0, held);
        rig.Client.SelectSlot(0);
        rig.Stand(sneak);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == held.Id && rig.Client.Inventory[0].Count == held.Count, rig.Pump, "in der Hand");
    }

    internal static void UseDye(this Rig rig, BlockPos at, ItemStack held, bool sneak = false)
    {
        rig.Hold(held, sneak);
        rig.Client.UseBlock(at, sneak);
    }

    internal static ItemStack Full(ushort liquid) => Barrels.Bucket(liquid, Barrels.BucketLiters);

    internal static ItemStack S(int id, int count = 1, byte hue = 0) => new((ushort)id, count) { Hue = hue };

    internal static KettleView Kettle(this Rig rig, BlockPos at) => DyeWorks.Kettle(rig.Client.Displays.GetValueOrDefault(at));

    internal static void Sees(this Rig rig, Func<bool> what, string text) => Assert.Eventually(what, rig.Pump, text);

    internal static void Hears(this Rig rig, string part) => Assert.Eventually(() => rig.Chats.Any(c => c.Contains(part)), rig.Pump, $"sagt „{part}“");

    private static ItemStack Carried(Rig rig, Func<ItemStack, bool> which) => Enumerable.Range(0, rig.Client.Inventory.Size).Select(i => rig.Client.Inventory[i]).FirstOrDefault(s => !s.IsEmpty && which(s));

    internal static ItemStack TakesOut(this Rig rig, BlockPos at, Func<ItemStack, bool> which, string what)
    {
        rig.UseDye(at, ItemStack.Empty);
        rig.Sees(() => !Carried(rig, which).IsEmpty, what);
        return Carried(rig, which);
    }

    // ---------------- Listen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var pack = ContentPacks.Of(ContentId.Dyeing);
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        foreach (var d in BlockRegistry.All.Where(b => DyeingIds.Is(b.Id)))
        {
            Assert.True(ContentPacks.Owner(d.Id)!.Id == ContentId.Dyeing, $"{d.Key}: gehört dem Paket");
            if (!DyeingIds.IsWork(d.Id)) continue;
            Assert.True(Models.Item(DyeingIds.ItemOf(d.Id)).Indices.Count > 0, $"{d.Key}: Form in der Hand");
            Assert.True(made.Contains(DyeingIds.ItemOf(d.Id)), $"{d.Key}: Rezept");
            Assert.True(pack.Source(d.Id) is { Length: > 20 }, $"{d.Key}: Herkunft");
            if (DyeingIds.FacingBase(d.Id) != 0) Assert.True(Facings.Make(Facings.Base(d.Id), Facings.Of(d.Id)) == d.Id, $"{d.Key}: Richtung");
        }
        foreach (var d in ItemRegistry.All.Where(i => DyeingIds.IsItem(i.Id) && i.Id is not (DyeingIds.Lye or DyeingIds.SoapMass)))
            Assert.True(Models.Item(d.Id).Indices.Count > 0 && pack.Source(d.Id) is { Length: > 10 }, $"{d.Name}: Form und Herkunft");
        Assert.True(Enum.GetValues<ContainerKind>().All(k => !DyeingIds.IsKind(k)), "die Behälterarten 122 bis 127 gehören niemandem sonst");
    }

    [Test]
    public static void KettleStateSurvivesPacking()
    {
        foreach (var brew in Enum.GetValues<KettleBrew>())
            for (int liters = 0; liters <= DyeKettle.Liters; liters += 5)
            {
                var k = new KettleState { Brew = brew, Liters = liters, Plant = brew == KettleBrew.Dye ? DyePlant.OakBark : DyePlant.None, Charge = 24, Alum = true, Scent = 3 };
                Assert.Equal(k, KettleState.Unpack(k.Pack()), $"{brew} {liters} l");
            }
        var v = new WoadVat.State { Liters = WoadVat.Liters, Balls = WoadVat.BallsNeeded, Lye = true, Left = WoadVat.Charge, Step = WoadVat.VatStep.Airing };
        Assert.Equal(v, WoadVat.State.Unpack(v.Pack()), "Küpe");
    }

    [Test]
    public static void EveryColourCanBeReachedWithPlants()
    {
        // Von jedem Ton aus alle Pflanzen versuchen: Welche Farben kommen zusammen?
        var found = new HashSet<Dye?> { null };
        var open = new Queue<Dye?>(found);
        while (open.TryDequeue(out var now))
            foreach (var steps in DyeKettle.Plants.Select(p => p.Steps).Append(DyeKettle.WoadSteps))
                if (DyeKettle.Next(now, steps) is { } next && found.Add(next)) open.Enqueue(next);
        foreach (var d in Shades.All)
            if (d is not (Dye.White or Dye.Gray)) Assert.True(found.Contains(d), $"{Dyes.Adjective(d)} entsteht aus Pflanzen");
        // und jeder Ton hat Leinen und Kachel
        foreach (var d in Shades.All)
        {
            Assert.Equal(d, DyeingIds.LinenHue(DyeingIds.LinenOf(d)), $"{d}: Leinen hin und zurück");
            Assert.True(Models.GoodsTile(S(DyeingIds.LinenOf(d))) > 0, $"{d}: Kachel");
        }
    }

    [Test]
    public static void DeeperNeedsMorePlantsAlumAndAnotherBath()
    {
        KettleState Sud(int strength, bool alum) => new() { Brew = KettleBrew.Dye, Liters = 10, Plant = DyePlant.Madder, Charge = strength * DyeKettle.ChargePerStrength, Alum = alum };
        var linen = S(ItemIds.Linen, 4);
        Assert.Equal(Shades.Pink, DyeKettle.Dip(Sud(1, false), linen, 0, false).Dye, "blass ohne Beize");
        var pink = DyeGoods.Colored(linen, Shades.Pink);
        Assert.Equal(DyeKettle.DipStop.NeedsAlum, DyeKettle.Dip(Sud(2, false), pink, 1, false).Stop, "satt nur gebeizt");
        Assert.Equal(DyeKettle.DipStop.TooWeak, DyeKettle.Dip(Sud(1, true), pink, 1, false).Stop, "satt nur kräftig");
        Assert.Equal(Dye.Red, DyeKettle.Dip(Sud(2, true), pink, 1, false).Dye, "satt");
        var red = DyeGoods.Colored(linen, Dye.Red);
        Assert.Equal(DyeKettle.DipStop.PassDone, DyeKettle.Dip(Sud(3, true), red, DyeKettle.StepsPerBath, false).Stop, "der Gang ist zu Ende");
        Assert.Equal(Shades.DarkRed, DyeKettle.Dip(Sud(3, true), red, 0, false).Dye, "im zweiten Gang tief");
        Assert.Equal(Shades.DarkRed, DyeKettle.Dip(Sud(3, true), DyeGoods.Clean(red), DyeKettle.StepsPerBath, false).Dye, "gewaschen schon im ersten");
        Assert.Equal(Dye.Green, DyeKettle.Next(Dye.Blue, DyeKettle.Of(DyePlant.Weld)!.Steps), "Gelb über Blau");
    }

    [Test]
    public static void WetnessStaysOutOfTheWay()
    {
        var wool = S(WoolIds.Washed, 4) with { Extra = 2 };
        var wet = DyeGoods.Wet(DyeGoods.Clean(wool));
        Assert.True(DyeGoods.WetOf(wet) == DyeGoods.Soaked && DyeGoods.IsClean(wet), "nass und gewaschen");
        Assert.Equal(wool, DyeGoods.Plain(wet), "die Feinheit bleibt");
        Assert.Equal(Fleece.GradeOf(wool), Fleece.GradeOf(wet), "Feinheit auch nass");
        Assert.True(ItemRegistry.Describe(wet).Contains("nass"), "der Name sagt es: " + ItemRegistry.Describe(wet));
        Assert.Equal(0, DyeGoods.WetOf(S(ItemIds.Stick) with { Extra = 7 << 20 }), "ein Stock wird nicht nass");
    }

    // ---------------- Kessel ----------------

    [Test]
    public static void KettleBoilsPlantsAndDyesLinen()
    {
        using var rig = OnFloor();
        var at = rig.At(1, 1, 0);
        rig.Build([(rig.At(1, 0, 0), BlockIds.CampfireLit), (at, DyeingIds.Kettle)]);
        rig.UseDye(at, S(DyeingIds.Madder, 8));
        rig.Hears("Erst Wasser");
        rig.UseDye(at, Full(ItemIds.WaterLiquid));
        rig.Sees(() => rig.Kettle(at).State is { Brew: KettleBrew.Water, Liters: 10 }, "Wasser im Kessel");
        rig.UseDye(at, S(DyeingIds.Madder, 8));
        rig.Sees(() => rig.Kettle(at).Matter.Count == 8, "Krapp darin");
        rig.UseDye(at, S(ChemistryItems.Alum));
        rig.Sees(() => rig.Kettle(at).State.Alum, "Alaun darin");
        rig.Server.DyeingForTest(at, c => c.Temperature = 96);
        rig.Server.AdvanceDyeingForTest(at, DyeKettle.BoilSeconds + 1);
        rig.Sees(() => rig.Kettle(at).State is { Brew: KettleBrew.Dye, Plant: DyePlant.Madder, Strength: 2 }, "der Sud ist fertig");
        rig.UseDye(at, S(ItemIds.Linen, 4));
        rig.Sees(() => rig.Kettle(at).Goods.Count == 4, "Leinen eingelegt");
        rig.Server.DyeingForTest(at, c => c.Temperature = 96);
        rig.Server.AdvanceDyeingForTest(at, 2 * DyeKettle.DipSeconds + 1);
        rig.Sees(() => rig.Kettle(at).Goods.Id == ItemIds.LinenOf(Dye.Red), "rot nach zwei Stufen");
        int left = rig.Kettle(at).State.Charge;
        Assert.Equal(2 * DyeKettle.ChargePerStrength - 2 * DyeGoods.Load(S(ItemIds.Linen, 4)), left, "der Sud wird schwächer");
        var wet = rig.TakesOut(at, s => s.Id == ItemIds.LinenOf(Dye.Red), "rotes Leinen heraus");
        Assert.Equal((4, DyeGoods.Soaked), (wet.Count, DyeGoods.WetOf(wet)), "vier Stück, tropfnass");
        rig.UseDye(at, wet);
        rig.Hears("noch nass");
    }

    [Test]
    public static void SudFillsTheOldDyeBathBucket()
    {
        using var rig = OnFloor();
        var at = rig.At(1, 1, 0);
        rig.Build([(rig.At(1, 0, 0), BlockIds.Campfire), (at, DyeingIds.Kettle)]);
        rig.Server.DyeingForTest(at, c => c.Setting = new KettleState { Brew = KettleBrew.Dye, Liters = 10, Plant = DyePlant.Weld, Charge = 24, Alum = true }.Pack());
        rig.Sees(() => rig.Kettle(at).State.Liters == 10, "Sud");
        rig.UseDye(at, S(ItemIds.Bucket));
        rig.Sees(() => rig.Client.Inventory[0].Id == ItemIds.BucketDyeOf(Dye.Yellow), "gelbes Färbebad im Eimer");
        rig.Sees(() => rig.Kettle(at).State.Brew == KettleBrew.Empty, "der Kessel ist leer");
    }

    [Test]
    public static void KettleCoolsWithoutFireAndKeepsItsContents()
    {
        float hot = 15;
        for (int i = 0; i < 90 * 4; i++) hot = DyeKettle.Warmed(hot, true, 15, 10, 0.25);
        Assert.True(hot > DyeKettle.Boils, $"kocht nach anderthalb Minuten: {hot}");
        float cold = hot;
        for (int i = 0; i < 900; i++) cold = DyeKettle.Warmed(cold, false, 15, 10, 1);
        Assert.True(cold < 25, $"ohne Feuer kühlt er aus: {cold}");
        Assert.True(DyeKettle.Warmed(50, true, 15, 2, 5) > DyeKettle.Warmed(50, true, 15, 10, 5), "wenig Wasser wird schneller heiß");
    }

    [Test]
    public static void BreakingTheKettleDropsWhatLiesInIt()
    {
        using var rig = OnFloor();
        var at = rig.At(1, 1, 0);
        rig.Build([(rig.At(1, 0, 0), BlockIds.Campfire), (at, DyeingIds.Kettle)]);
        rig.Server.DyeingForTest(at, c => (c.Setting, c.Slots[0], c.Slots[1]) = (new KettleState { Brew = KettleBrew.Water, Liters = 10 }.Pack(), S(ItemIds.Linen, 3), S(DyeingIds.Madder, 5)));
        rig.Hold(ItemStack.Empty);
        rig.Client.RequestBreak(at);
        rig.Sees(() => rig.Client.Entities.Values.Any(e => e.Item.Id == ItemIds.Linen && e.Item.Count == 3) || !Carried(rig, s => s.Id == ItemIds.Linen).IsEmpty, "das Leinen fällt heraus");
        rig.Sees(() => rig.Client.Entities.Values.Any(e => e.Item.Id == DyeingIds.Madder) || !Carried(rig, s => s.Id == DyeingIds.Madder).IsEmpty, "der Krapp auch");
    }

    // ---------------- Küpe ----------------

    [Test]
    public static void WoadTurnsBlueInTheAir()
    {
        using var rig = OnFloor();
        var at = rig.At(1, 0, 0);
        rig.Server.AirTemperatureForTest = 18;
        rig.Build([(at, DyeingIds.Vat)]);
        VatView Vat() => DyeWorks.Vat(rig.Client.Displays.GetValueOrDefault(at));
        for (int liters = Barrels.BucketLiters; liters <= WoadVat.Liters; liters += Barrels.BucketLiters)
        {
            rig.UseDye(at, Full(ItemIds.WaterLiquid));
            rig.Sees(() => Vat().State.Liters == liters, $"{liters} l");
        }
        rig.UseDye(at, S(DyeingIds.WoadBall, WoadVat.BallsNeeded));
        rig.Sees(() => Vat().State.Balls == WoadVat.BallsNeeded, "Waid");
        rig.UseDye(at, S(ItemIds.Linen, 4));
        rig.Hears("nicht angesetzt");
        rig.UseDye(at, S(ItemIds.WoodAsh, WoadVat.AshNeeded));
        rig.Sees(() => Vat().State.Lye, "Lauge");
        rig.Server.AdvanceDyeingForTest(at, 0, WoadVat.FermentHours / 2);
        rig.Sees(() => !Vat().Ready && Vat().Percent is > 30 and < 70, $"gärt: {Vat().Percent}");
        rig.Server.AdvanceDyeingForTest(at, 0, WoadVat.FermentHours);
        rig.Sees(() => Vat().Ready && Vat().State.Left == WoadVat.Charge, "angesetzt");
        rig.UseDye(at, S(ItemIds.Linen, 4));
        rig.Sees(() => Vat().Goods.Count == 4, "eingetaucht");
        rig.Server.AdvanceDyeingForTest(at, WoadVat.DipSeconds + 0.3);
        rig.Sees(() => Vat().State.Step is WoadVat.VatStep.Airing or WoadVat.VatStep.Done, "an der Luft");
        rig.Server.AdvanceDyeingForTest(at, WoadVat.AirSeconds + 1);
        rig.Sees(() => Vat().State.Step == WoadVat.VatStep.Done && Vat().Goods.Id == DyeingIds.LinenOf(Shades.LightBlue), "hellblau");
        rig.UseDye(at, ItemStack.Empty, sneak: true);
        rig.Sees(() => Vat().State.Step == WoadVat.VatStep.Dipping, "noch einmal");
        rig.Server.AdvanceDyeingForTest(at, WoadVat.DipSeconds + 0.3);
        rig.Server.AdvanceDyeingForTest(at, WoadVat.AirSeconds + 1);
        rig.Sees(() => Vat().State.Step == WoadVat.VatStep.Done, "wieder fertig");
        rig.TakesOut(at, s => s.Id == ItemIds.LinenOf(Dye.Blue) && s.Count == 4, "blau heraus");
    }

    // ---------------- Leine ----------------

    [Test]
    public static void LinesJoinAndKeepPostsOnlyAtTheEnds()
    {
        using var rig = OnFloor();
        rig.Hold(S(DyeingIds.Line, 8));
        for (int x = 1; x <= 3; x++)
        {
            rig.Client.RequestPlace(rig.At(x, 0, 0));
            int here = x;
            rig.Sees(() => DyeingIds.IsLine(rig.Block(rig.At(here, 0, 0))), $"Leine {here}");
        }
        int axis = DyeingIds.LineAxis(rig.Block(rig.At(1, 0, 0)));
        if (axis != 0) return; // längs Z gespannt: Dann stehen sie nebeneinander, jede für sich
        rig.Sees(() => rig.Block(rig.At(1, 0, 0)) == DyeingIds.LineOf(0, false, true) && rig.Block(rig.At(2, 0, 0)) == DyeingIds.LineOf(0, true, true)
            && rig.Block(rig.At(3, 0, 0)) == DyeingIds.LineOf(0, true, false), "Pfosten nur außen");
        rig.Client.RequestBreak(rig.At(2, 0, 0));
        rig.Sees(() => rig.Block(rig.At(1, 0, 0)) == DyeingIds.LineOf(0, false, false) && rig.Block(rig.At(3, 0, 0)) == DyeingIds.LineOf(0, false, false), "wieder eigene Pfosten");
    }

    [Test]
    public static void WashingDriesOnTheLine()
    {
        using var rig = OnFloor();
        var at = rig.At(1, 0, 0);
        rig.Server.AirTemperatureForTest = 20;
        rig.Build([(at, DyeingIds.Line)]);
        rig.UseDye(at, DyeGoods.Wet(S(ItemIds.Linen, 4)));
        ItemStack[] Hung() => rig.Client.Displays.GetValueOrDefault(at) ?? [];
        rig.Sees(() => Hung().Length == WashLine.Places && Hung()[0].Count == System.Math.Min(4, WashLine.Most(ItemIds.Linen)), "hängt");
        Assert.Equal(DyeGoods.Soaked, DyeGoods.WetOf(Hung()[0]), "nass");
        rig.Server.AdvanceDyeingForTest(at, 0, 60); // auch bei schwacher Luft
        rig.Sees(() => DyeGoods.WetOf(Hung()[0]) == 0, "trocken");
        rig.TakesOut(at, s => s.Id == ItemIds.Linen && s.Extra == 0, "trockenes Leinen");
    }

    // ---------------- Pflanzen ----------------

    [Test]
    public static void DyePlantsGrowOnTheFieldAndInTheWild()
    {
        var rng = new System.Random(7);
        foreach (var crop in new[] { Farming.Madder, Farming.Woad, Farming.Weld })
        {
            Assert.True(ReferenceEquals(Farming.CropOf(crop.RipeStage), crop) && Farming.PlantedBy(crop.Seed) is not null, $"{crop.Name}: Aussaat");
            Assert.True(Enumerable.Range(0, crop.Stages).All(s => BlockRegistry.Exists((ushort)(crop.FirstStage + s))), $"{crop.Name}: alle Stufen");
            int got = Enumerable.Range(0, 200).Sum(_ => BlockDrops.Roll(crop.RipeStage, null, rng).Where(s => s.Id == crop.Produce).Sum(s => s.Count));
            Assert.True(System.Math.Abs(got / 200.0 - crop.RipeAvg) < 0.5, $"{crop.Name}: Ertrag {got / 200.0}");
        }
        int skins = Enumerable.Range(0, 100).Sum(_ => BlockDrops.Roll(Farming.Onion.RipeStage, null, rng).Where(s => s.Id == DyeingIds.OnionSkin).Sum(s => s.Count));
        Assert.True(skins > 100, $"Zwiebeln geben Schalen: {skins}");
    }
}
