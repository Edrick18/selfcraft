using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Beerensträucher im Spiel: pflücken, schneiden, pflanzen, düngen, speichern, nachholen, Tiere und Bienen. Die Regeln selbst: <see cref="BerryBushTests"/>.</summary>
public static class BerryBushServerTests
{
    private const BushTraits Good = BushTraits.RichYield | BushTraits.StrongRoots;

    private static BerryKind Blue => BerryBushes.Kinds[0];

    private static BushState At(Game g, BlockPos pos) => (g.Server.BushForTest(pos) ?? throw new Exception("kein Strauch")).State;

    private static readonly BlockPos Off = new(2, 0, 0);

    /// <summary>Ein Strauch auf Erde neben dem Spieler.</summary>
    private static BlockPos Plant(Game g, BerryKind kind, BushStage stage, BushHealth health = BushHealth.Healthy, BushTraits traits = BushTraits.None, bool planted = false, BlockPos? where = null, ushort? soil = null)
    {
        var o = where ?? Off;
        var pos = g.P(o.X, o.Y, o.Z);
        g.Server.SetBlocks((pos.Offset(0, -1, 0), soil ?? Soil.Dirt(1)), (pos, BerryBushes.BlockOf(kind, stage, health)));
        g.Server.SetBushForTest(pos, stage, health, traits, planted);
        g.Wait(() => g.Block(pos) == BerryBushes.BlockOf(kind, stage, health), $"{kind.Bush} steht");
        return pos;
    }

    private static void Tend(Game g, BlockPos pos, double seconds)
    {
        g.Anna.TendBush(pos, false);
        Sleep(g, seconds);
        g.Anna.TendBush(pos, true);
    }

    private static void Sleep(Game g, double seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until) { g.Pump(); Thread.Sleep(10); }
    }

    [Test]
    public static void PickingTakesHoldingAndEmptiesTheBush()
    {
        using var g = new Game(flowers: 0);
        var pos = Plant(g, Blue, BushStage.Ripe);
        g.Hold(ItemStack.Empty);
        Tend(g, pos, 0.05);
        Sleep(g, 0.4);
        Assert.True(g.Have(ItemIds.Berries) == 0 && At(g, pos).Stage == BushStage.Ripe, "zu kurz gehalten: nichts");
        Tend(g, pos, 0.7);
        g.Wait(() => g.Have(ItemIds.Berries) > 0, "Heidelbeeren");
        Assert.True(g.Have(ItemIds.Berries) is >= 3 and <= 8, $"{g.Have(ItemIds.Berries)} Beeren von einem gesunden Strauch");
        g.Wait(() => g.Block(pos) == BerryBushes.BlockOf(Blue, BushStage.Empty), "er ist leer");
        int had = g.Have(ItemIds.Berries);
        Tend(g, pos, 0.7);
        Sleep(g, 0.4);
        Assert.Equal(had, g.Have(ItemIds.Berries), "am leeren gibt es nichts");

        // Pflückzeit nach Eigenschaft: 0,675 s mit einzelnen, 0,325 s mit Beeren in Trauben
        foreach (var (trait, seconds, works) in new[] { (BushTraits.SingleBerries, 0.35, false), (BushTraits.Clusters, 0.35, true) })
        {
            g.Server.SetBushForTest(pos, BushStage.Ripe, BushHealth.Healthy, trait, false);
            had = g.Have(ItemIds.Berries);
            Tend(g, pos, seconds);
            Sleep(g, 0.5);
            Assert.Equal(works, g.Have(ItemIds.Berries) > had, $"{trait} nach {seconds} s");
        }

        // jede Art gibt ihre eigene Beere, der karge Strauch gar nichts
        foreach (var kind in BerryBushes.Kinds)
        {
            var at = Plant(g, kind, BushStage.Ripe, BushHealth.Lush);
            g.Hold(ItemStack.Empty);
            Tend(g, at, 0.7);
            g.Wait(() => g.Have(BerryItems.BerryOf(kind)) > 0, kind.Name);
        }
        var barren = Plant(g, Blue, BushStage.Ripe, BushHealth.Barren);
        g.Hold(ItemStack.Empty);
        Tend(g, barren, 0.7);
        g.Wait(() => g.Block(barren) == BerryBushes.BlockOf(Blue, BushStage.Empty), "auch der karge wird leer");
        Assert.True(g.Bag.All(s => s.IsEmpty), "und gibt nichts");
    }

    [Test]
    public static void ACuttingInheritsTheTraitsOnceAYearAndGrowsUp()
    {
        using var g = new Game(flowers: 0);
        var pos = Plant(g, Blue, BushStage.Blossom, traits: Good);
        g.Hold(new(ItemIds.FlintKnife, 1));
        Tend(g, pos, 1);
        Sleep(g, 0.4);
        Assert.True(g.Bag.All(s => s.IsEmpty || s.Id == ItemIds.FlintKnife), "nach einer Sekunde noch kein Steckling");
        Tend(g, pos, 2.2);
        var cutting = BerryItems.CuttingOf(Blue, Good);
        g.Wait(() => g.Bag.Any(s => s.Id == cutting.Id && s.Extra == cutting.Extra), "Steckling mit den Eigenschaften seines Strauchs");
        Assert.True(At(g, pos).Stage == BushStage.Blossom, "der Strauch blüht weiter");
        Assert.True(g.Server.BushForTest(pos)!.Value.CuttingMonths is > 11.9 and <= 12, "der nächste erst in einem Jahr");
        string said = "";
        g.Anna.TendBush(pos, false);
        Assert.Eventually(() => said.Contains("12 Monaten"), () => g.Anna.Poll(e => { if (e is ClientEvent.Chat c) said += c.Text; }), "Absage: " + said, 10000);
        g.Server.PassDaysForTest(12 * 9 + 0.5);
        g.Wait(() => g.Server.BushForTest(pos)!.Value.CuttingMonths == 0, "nach einem Jahr wieder");

        // auf Erde gepflanzt, wird er jung und wächst heran, die Eigenschaften bleiben
        var ground = g.P(-2, -1, 0);
        var plant = g.P(-2, 0, 0);
        g.Set((ground, Soil.Dirt(3)), (g.P(-2, -1, 2), BlockIds.Stone));
        g.Hold(cutting);
        g.Anna.UseBlock(g.P(-2, -1, 2));
        Sleep(g, 0.4);
        Assert.True(g.Block(g.P(-2, 0, 2)) == BlockIds.Air && g.Have(cutting.Id) == 1, "auf Stein geht es nicht");
        g.Anna.UseBlock(ground);
        g.Wait(() => g.Block(plant) == BerryBushes.BlockOf(Blue, BushStage.Cutting) && g.Have(cutting.Id) == 0, "gepflanzt");
        Assert.True(g.Server.BushForTest(plant) is { Planted: true, Touched: true, State.Traits: Good }, "gemerkt, mit Eigenschaften");
        g.Server.PassDaysForTest(4.1 * 9);
        g.Wait(() => g.Block(plant) == BerryBushes.BlockOf(Blue, BushStage.Young), "jung nach zwei bis vier Monaten");
        g.Server.AdvanceBushForTest(plant, 4.1 * 9 * 24, 15);
        Assert.True(At(g, plant) is { Stage: not (BushStage.Young or BushStage.Cutting), Traits: Good }, "trägt nach weiteren zwei bis vier Monaten");
    }

    [Test]
    public static void ADugUpCuttingComesBackWhole()
    {
        using var g = new Game(flowers: 0);
        var pos = Plant(g, BerryBushes.Kinds[4], BushStage.Cutting, traits: Good, planted: true);
        g.Hold(ItemStack.Empty);
        g.Anna.RequestBreak(pos);
        ushort id = BerryItems.CuttingOf(BerryBushes.Kinds[4], Good).Id;
        g.Wait(() => g.Block(pos) == BlockIds.Air && g.Have(id) + g.Loose(id) == 1, "Steckling zurück");
        g.WalkTo(pos);
        g.Wait(() => g.Bag.Any(s => s.Id == id && BerryItems.TraitsOf(s) == Good), "mit seinen Eigenschaften");

        // ein ausgewachsener gibt sich selbst nie her, reif fallen die Beeren
        var bush = Plant(g, Blue, BushStage.Ripe, BushHealth.Lush, where: new(3, 0, 1));
        g.Hold(ItemStack.Empty);
        g.Anna.RequestBreak(bush);
        g.Wait(() => g.Block(bush) == BlockIds.Air && g.Have(ItemIds.Berries) + g.Loose(ItemIds.Berries) > 0, "Beeren");
        Assert.True(g.Server.BushForTest(bush) is null, "der Strauch ist vergessen");
        Assert.True(!g.Bag.Any(s => BerryItems.CuttingKind(s.Id) is not null || BerryBushes.IsAny(s.Id)), "kein Strauch in der Tasche");

        // nimmt man ihm den Boden, fällt der Steckling mit seinen Eigenschaften
        var low = Plant(g, Blue, BushStage.Cutting, traits: Good, planted: true, where: new(1, 0, 2));
        g.Anna.RequestBreak(low.Offset(0, -1, 0));
        ushort blue = BerryItems.CuttingOf(Blue, Good).Id;
        g.Wait(() => g.Block(low) == BlockIds.Air && g.Have(blue) + g.Loose(blue) == 1, "er fällt");
        g.WalkTo(low.Offset(0, -1, 0));
        g.Wait(() => g.Bag.Any(s => s.Id == blue && BerryItems.TraitsOf(s) == Good), $"Eigenschaften bleiben auch dann: {string.Join(", ", g.Bag.Where(s => !s.IsEmpty))}, am Boden {g.Loose(blue)}");
    }

    [Test]
    public static void PlantedBushesFeedOnTheSoilAndCanBeFertilized()
    {
        using var g = new Game(flowers: 0);
        var pos = Plant(g, Blue, BushStage.Ripening, planted: true);
        var ground = pos.Offset(0, -1, 0);
        SoilNutrients Now() => g.Server.SoilNutrientsAt(ground) ?? throw new Exception("kein Boden");

        // der Zustand folgt dem Boden: vier Stufen
        foreach (var (level, health, drain) in new[] { (5.0, BushHealth.Barren, 1.0), (20, BushHealth.Poor, 4), (60, BushHealth.Healthy, 7), (95, BushHealth.Lush, 10) })
        {
            g.Server.SetBushForTest(pos, BushStage.Ripening, BushHealth.Healthy, BushTraits.None, true);
            g.Server.SetSoilNutrients(ground, new(level, level, level));
            g.Server.AdvanceBushForTest(pos, 3.5, 15);
            Assert.Equal(health, At(g, pos).Health, $"bei {level}");
            // nur der Schritt zählt, in dem er reif wird: Was über der natürlichen Höhe liegt, verliert der Boden ohnehin nach und nach
            g.Server.AdvanceBushForTest(pos, At(g, pos).Left - 14, 15);
            var before = Now();
            for (int i = 0; i < 9 && At(g, pos).Stage == BushStage.Ripening; i++)
            {
                before = Now();
                g.Server.AdvanceBushForTest(pos, 3.5, 15);
            }
            var after = Now();
            Assert.True(At(g, pos).Stage == BushStage.Ripe, $"bei {level}: reif");
            Assert.True(System.Math.Abs(before.N - after.N - drain) < 0.3 && System.Math.Abs(before.P - after.P - drain) < 0.3 && System.Math.Abs(before.K - after.K - drain) < 0.3,
                $"bei {level}: {before} und {after}, soll je {drain} weniger");
        }

        // Dünger wirkt auf dem Strauch
        g.Server.SetSoilNutrients(ground, new(40, 40, 40));
        g.Hold(new(ItemIds.BoneMeal, 1));
        g.Anna.UseBlock(pos);
        g.Wait(() => g.Have(ItemIds.BoneMeal) == 0, "Knochenmehl auf dem Strauch");
        g.Server.AdvanceBushForTest(pos, 9 * 24, 15);
        Assert.True(Now() is var fed && fed.P > 50 && fed.P > fed.N + 10, $"Phosphor steigt: {fed}");
        g.Anna.WatchSoil(null, 1);
        g.Anna.WatchSoil(pos, 1);
        g.Wait(() => g.Anna.Soil?.Pos == ground && g.Anna.Bush is { Planted: true } b && b.Pos == pos, "Auskunft über Boden und Strauch");

        // der wilde nimmt keinen
        var wild = Plant(g, Blue, BushStage.Empty, where: new(2, 0, 2));
        g.Hold(new(ItemIds.BoneMeal, 1));
        string said = "";
        g.Anna.UseBlock(wild);
        Assert.Eventually(() => said.Contains("wilder Strauch"), () => g.Anna.Poll(e => { if (e is ClientEvent.Chat c) said += c.Text; }), "Absage", 10000);
        g.Pump();
        Assert.Equal(1, g.Have(ItemIds.BoneMeal), "und behält es");
    }

    [Test]
    public static void OnlyTouchedBushesAreSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos pos, planted;
            BushState left, right;
            using (var g = new Game(dir, flowers: 0))
            {
                pos = Plant(g, Blue, BushStage.Ripe, BushHealth.Poor, Good);
                planted = Plant(g, BerryBushes.Kinds[7], BushStage.Cutting, traits: BushTraits.LongHold, planted: true, where: new(3, 0, 3));
                Assert.Equal(2, g.Server.BushCountForTest().Touched, "nur die zwei");
                g.Hold(new(ItemIds.FlintKnife, 1));
                Tend(g, pos, 2.2);
                g.Wait(() => g.Server.BushForTest(pos)!.Value.CuttingMonths > 0, "geschnitten");
                (left, right) = (At(g, pos), At(g, planted));
            }
            using (var g = new Game(dir, flowers: 0))
            {
                Assert.True(g.Server.BushForTest(pos) is { Touched: true, Planted: false, CuttingMonths: > 11.5 } a && a.State == left, $"der wilde wie vorher: {At(g, pos)} und {left}");
                Assert.True(g.Server.BushForTest(planted) is { Touched: true, Planted: true } b && b.State == right, $"der Steckling wie vorher: {At(g, planted)} und {right}");
                Assert.Equal(2, g.Server.BushCountForTest().Touched, "keiner dazu");
                g.Wait(() => BerryBushes.KindOf(g.Block(pos)) == Blue && BerryBushes.KindOf(g.Block(planted)) == BerryBushes.Kinds[7], "beide stehen");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>War lange niemand da, rechnet der Server nach: gleich, ob in einem Stück oder in vielen, auch der Boden.</summary>
    [Test]
    public static void CatchingUpGivesTheSameInOneGoAndInPieces()
    {
        (BushState Wild, BushState Own, SoilNutrients Soil) Run(params double[] days)
        {
            using var g = new Game(flowers: 0);
            g.Server.AirTemperatureForTest = null;
            var wild = Plant(g, Blue, BushStage.Empty);
            var own = Plant(g, BerryBushes.Kinds[7], BushStage.Empty, planted: true, where: new(3, 0, 3));
            g.Server.SetSoilNutrients(own.Offset(0, -1, 0), new(70, 60, 50));
            foreach (double d in days)
            {
                g.Server.PassDaysForTest(d);
                At(g, wild);
                At(g, own);
            }
            return (At(g, wild), At(g, own), g.Server.SoilNutrientsAt(own.Offset(0, -1, 0))!.Value);
        }
        static bool Same(BushState a, BushState b) => a with { Left = 0 } == b with { Left = 0 } && System.Math.Abs(a.Left - b.Left) < 0.1;
        var once = Run(150);
        var often = Run([.. Enumerable.Repeat(2.5, 60)]);
        Assert.True(Same(once.Wild, often.Wild), $"wild: {once.Wild} und {often.Wild}");
        Assert.True(Same(once.Own, often.Own), $"gepflanzt: {once.Own} und {often.Own}");
        Assert.True(System.Math.Abs(once.Soil.N - often.Soil.N) < 0.1 && System.Math.Abs(once.Soil.P - often.Soil.P) < 0.1 && System.Math.Abs(once.Soil.K - often.Soil.K) < 0.1, $"Boden: {once.Soil} und {often.Soil}");
        Assert.True(once.Own.Round > 0, "in 150 Tagen ist etwas geschehen");
    }

    [Test]
    public static void FrostTakesTheFruitInTheOpenButNotInTheGreenhouse()
    {
        using var g = new Game(flowers: 0);
        var pos = Plant(g, Blue, BushStage.Ripe);
        // daneben ein Gewächshaus: Wände aus Brettern, Dach aus Glas
        var house = new List<(BlockPos, ushort)>();
        for (int dz = 0; dz <= 4; dz++)
        for (int dx = 6; dx <= 10; dx++)
        for (int dy = 0; dy <= 3; dy++)
            if (dy == 3 || dx is 6 or 10 || dz is 0 or 4) house.Add((g.P(dx, dy, dz), dy == 3 ? Glazing.Block : BlockIds.Planks));
        g.Set([.. house]);
        var under = Plant(g, Blue, BushStage.Ripe, where: new(8, 0, 2));
        g.Wait(() => g.Server.ClimateAtForTest(under) is { IsRoom: true, Greenhouse: true }, "das Gewächshaus gilt");
        g.Server.AirTemperatureForTest = -4;
        g.Server.PassDaysForTest(0.3);
        g.Wait(() => g.Block(pos) == BerryBushes.BlockOf(Blue, BushStage.Empty), "erfroren");
        Sleep(g, 1.5);
        Assert.True(At(g, under).Stage == BushStage.Ripe, "unter Glas sind es fünf Grad mehr: Die Beeren hängen noch");
        g.Server.AirTemperatureForTest = -6;
        g.Server.PassDaysForTest(0.3);
        g.Wait(() => g.Block(pos) == BerryBushes.BlockOf(Blue, BushStage.Dormant), "Winterruhe");
        g.Server.AirTemperatureForTest = 16;
        g.Server.PassDaysForTest(0.3);
        g.Wait(() => g.Block(pos) == BerryBushes.BlockOf(Blue, BushStage.Empty), "ausgetrieben");
    }

    [Test]
    public static void HungryAnimalsEatRipeBerriesAndGiveUpBehindAFence()
    {
        using var g = new Game(flowers: 0);
        // ein Schwein im Pferch: der Strauch drinnen wird leer gefressen
        var pen = g.P(6, 0, 0);
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -4; dz <= 4; dz++)
        for (int dx = -4; dx <= 4; dx++)
            if (System.Math.Abs(dx) == 4 || System.Math.Abs(dz) == 4) blocks.Add((pen.Offset(dx, 0, dz), BlockIds.WattleFence));
        g.Set([.. blocks]);
        var inside = Plant(g, Blue, BushStage.Ripe, where: new(8, 0, 2));
        int pig = g.Server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, pen.Center);
        g.Wait(() => g.Block(inside) == BerryBushes.BlockOf(Blue, BushStage.Empty), "das Schwein frisst die Beeren", 60);
        Assert.True(g.Server.AnimalForTest(pig) is { Tame: false } ate && System.Math.Abs(ate.Portions - 0.1) < 1e-6, "eine Zehntelportion, und zahm wird es davon nicht");
        Assert.True(g.Server.BushForTest(inside) is { Touched: true }, "gefressen heißt berührt");

        // draußen vor dem Zaun: Es versucht es ein paar Sekunden und lässt es dann, der Strauch bleibt voll. Der kleine Strauch passt gerade zwischen Zaun und Hofrand
        var outside = Plant(g, Blue, BushStage.Ripe, where: new(6, 0, 6));
        int second = g.Server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, pen.Offset(0, 0, 1).Center);
        g.Wait(() => g.Server.BushGoalForTest(second).Goal == outside, "es will hin", 40);
        g.Wait(() => g.Server.BushGoalForTest(second) is { Goal: null, GaveUp: true }, "es gibt auf", 40);
        Assert.True(At(g, outside).Stage == BushStage.Ripe, "der Strauch vor dem Zaun bleibt voll");
    }

    [Test]
    public static void BeesNearbyMeanMoreBerries()
    {
        using var g = new Game(flowers: 40);
        var pos = Plant(g, Blue, BushStage.Ripe, where: new(4, 0, 0));
        double without = g.Server.HarvestForTest(pos, g.Block(pos), 3000).GetValueOrDefault(ItemIds.Berries);
        g.Set((g.At, BlockIds.Skep));
        g.Server.SetHiveForTest(g.At, 20_000);
        double with = g.Server.HarvestForTest(pos, g.Block(pos), 3000).GetValueOrDefault(ItemIds.Berries);
        Assert.True(System.Math.Abs(without - 5.5) < 0.15, $"ohne Bienen {without:0.00}");
        Assert.True(with > without * 1.1, $"mit Bienen {with:0.00} statt {without:0.00}");
        Assert.True(BerryBushes.Kinds.All(k => !GameServer.Mowable(BerryBushes.BlockOf(k, BushStage.Ripe))), "die Sense lässt Sträucher stehen");
    }
}
