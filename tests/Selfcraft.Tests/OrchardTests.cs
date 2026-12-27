using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Paket Orchard: die Weltentstehung bleibt bis auf die Bäume gleich, der Jahreslauf, Ernte, Stecklinge, Veredeln, Fällen, Speichern und das Olivenöl.</summary>
public static class OrchardTests
{
    private const ulong Dice = 12345;

    // ---------------- Weltentstehung ----------------

    [Test]
    public static void TheWorldStaysTheSameBesidesTheTrees()
    {
        int trees = 0;
        foreach (var (seed, mean) in new[] { (4711L, 10.0), (20261438L, 14.0), (99L, 26.0) })
        {
            var with = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean };
            var without = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, Orchards = false };
            var columns = new List<(int X, int Z)>();
            for (int cz = -40; cz <= 40 && columns.Count < 12; cz++)
            for (int cx = -40; cx <= 40 && columns.Count < 12; cx++)
                if (with.FruitTreesIn(cx, cz).Count > 0) columns.Add((cx, cz));
            Assert.True(columns.Count >= 12, $"Seed {seed}, {mean} °C: nur {columns.Count} Säulen mit Obstbäumen in 2560 Blöcken");
            // dazu Säulen ohne einen
            for (int cx = 0; cx < 4; cx++) columns.Add((cx, 1));
            foreach (var (cx, cz) in columns)
            {
                var standing = with.FruitTreesIn(cx, cz);
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    var a = with.Generate(pos);
                    var b = without.Generate(pos);
                    for (int y = 0; y < WorldConstants.ChunkSize; y++)
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    for (int x = 0; x < WorldConstants.ChunkSize; x++)
                    {
                        ushort now = a.Get(x, y, z), was = b.Get(x, y, z);
                        if (now == was) continue;
                        Assert.True(FruitTrees.IsPart(now) && (was == BlockIds.Air || !BlockRegistry.IsSolid(was) && !BlockRegistry.IsLiquid(was) && !Trees.IsLeaves(was)),
                            $"Seed {seed}, {pos} ({x},{y},{z}): aus {BlockRegistry.Get(was).Name} wurde {BlockRegistry.Get(now).Name}");
                    }
                }
                foreach (var tree in standing)
                {
                    trees++;
                    var variety = FruitTrees.Of(tree.Kind);
                    double here = mean - Climate.HeightCooling(tree.Ground + 1);
                    Assert.True(here >= variety.MinTemperature && here <= variety.MaxTemperature, $"{variety.Tree} bei {here:0.0} °C");
                    ushort At(int y)
                    {
                        var p = new BlockPos(tree.X, y, tree.Z);
                        var o = p.Chunk.Origin;
                        return with.Generate(p.Chunk).Get(p.X - o.X, p.Y - o.Y, p.Z - o.Z);
                    }
                    Assert.Equal(FruitTrees.Block(tree.Kind, FruitForm.Trunk), At(tree.Ground + 1), $"Seed {seed}: Stamm bei {tree.X},{tree.Ground + 1},{tree.Z}");
                    Assert.True(Soil.CanPlant(At(tree.Ground)), $"Seed {seed}: unter dem Stamm liegt {BlockRegistry.Get(At(tree.Ground)).Name}");
                }
            }
        }
        Assert.True(trees >= 36, $"{trees} Bäume geprüft");
    }

    // ---------------- Jahreslauf ----------------

    /// <summary>Jede Stufe, in der ein ausgewachsener Baum an diesem Ort in so vielen Jahren neu anfängt, mit dem Jahr.</summary>
    private static List<(int Year, FruitStage Stage)> Years(FruitKind kind, double mean, int years)
    {
        var v = FruitTrees.Of(kind);
        const int perYear = 108;
        double days = 36; // Anfang Mai
        var s = FruitCycle.Start(v, Dice, days / perYear, days / perYear, perYear, true);
        var seen = new List<(int, FruitStage)>();
        var last = s.Stage;
        for (double t = days; t < days + years * perYear; t += Farming.StepHours / 24)
        {
            FruitCycle.Step(v, Dice, mean, ref s, FruitCycle.Weather(mean, 70, t, perYear, true, false), Farming.StepHours);
            if (s.Stage == last) continue;
            seen.Add(((int)(t / perYear), s.Stage));
            last = s.Stage;
        }
        return seen;
    }

    [Test]
    public static void ApplesRestInWinterAndFruitAfterTheCold()
    {
        var home = Years(FruitKind.RedApple, 10, 4);
        for (int year = 1; year < 4; year++)
            foreach (var stage in new[] { FruitStage.Blossom, FruitStage.Unripe, FruitStage.Ripe, FruitStage.Dormant })
                Assert.True(home.Contains((year, stage)), $"Jahr {year}: {stage} fehlt ({string.Join(", ", home)})");
        // viel zu warm: kein kalter Winter, keine Blüte mehr
        var hot = Years(FruitKind.RedApple, 26, 4);
        Assert.True(!hot.Any(h => h.Year >= 1 && h.Stage is FruitStage.Blossom or FruitStage.Ripe), $"warm: {string.Join(", ", hot)}");
    }

    [Test]
    public static void EvergreensBloomOnceAYearAndFreeze()
    {
        var orange = Years(FruitKind.Orange, 27, 3);
        for (int year = 1; year < 3; year++)
            Assert.Equal(1, orange.Count(o => o.Year == year && o.Stage == FruitStage.Blossom), $"Jahr {year}: {string.Join(", ", orange)}");
        Assert.True(!orange.Any(o => o.Stage is FruitStage.Dormant or FruitStage.Dead), "keine Winterruhe");
        Assert.True(Years(FruitKind.Mango, 10, 1).Any(m => m.Stage == FruitStage.Dead), "Mango erfriert im gemäßigten Klima");
    }

    [Test]
    public static void TreesLiveThroughTheHarshWintersOfTheirColdestHome()
    {
        const int perYear = 108;
        foreach (var v in FruitTrees.All.Where(v => !v.Evergreen))
        {
            var s = FruitCycle.Start(v, Dice, 36.0 / perYear, 36.0 / perYear, perYear, true);
            for (double t = 36; t < 36 + 2 * perYear; t += Farming.StepHours / 24)
                FruitCycle.Step(v, Dice, v.MinTemperature, ref s, FruitCycle.Weather(v.MinTemperature, 64, t, perYear, true, true), Farming.StepHours);
            Assert.True(s.Stage != FruitStage.Dead, $"{v.Tree} erfriert bei {v.MinTemperature:0} °C Jahresmittel");
        }
    }

    [Test]
    public static void BreakingRipeFoliageDropsTheFruit()
    {
        using var g = new Game(flowers: 0);
        var root = Stand(g, g.P(3, 0, 0), FruitKind.Peach, FruitStage.Ripe);
        g.Wait(() => Around(root).Any(p => FruitTrees.IsRipe(g.Block(p))), "reifes Laub");
        var ripe = Around(root).First(p => FruitTrees.IsRipe(g.Block(p)));
        g.Server.SetBlocks((ripe, BlockIds.Air));
        ushort fruit = OrchardItems.Fruit(FruitKind.Peach);
        g.Wait(() => g.Loose(fruit) + g.Have(fruit) > 0, "die Früchte liegen");
    }

    [Test]
    public static void FrozenWoodIsOnlyFirewood()
    {
        using var g = new Game(flowers: 0);
        var root = Stand(g, g.P(3, 0, 0), FruitKind.Peach, FruitStage.Leaves);
        g.Server.AdvanceFruitForTest(root, 24, -40, 0.0);
        Assert.Equal(FruitStage.Dead, g.Server.FruitForTest(root)!.Value.State.Stage, "erfroren");
        g.Server.SetBlocks((root, BlockIds.Air));
        ushort cutting = OrchardItems.Cutting(FruitKind.Peach);
        g.Wait(() => g.Loose(ItemIds.Firewood) + g.Have(ItemIds.Firewood) > 0, "Feuerholz");
        Assert.Equal(0, g.Loose(cutting) + g.Have(cutting), "kein Steckling vom toten Baum");
    }

    [Test]
    public static void EveryVarietyHasItsBlocksAndItems()
    {
        foreach (var v in FruitTrees.All)
        {
            foreach (var form in Enum.GetValues<FruitForm>())
            {
                ushort id = FruitTrees.Block(v.Kind, form);
                Assert.True(FruitTrees.IsPart(id) && FruitTrees.KindOf(id) == v.Kind && FruitTrees.FormOf(id) == form && BlockRegistry.Get(id).Name == v.Block(form), $"{v.Tree} {form}");
                Assert.Equal(FruitTrees.IsWood(id), !FruitTrees.IsFoliage(id), $"{v.Tree} {form}: Holz oder Laub");
            }
            var fruit = ItemRegistry.Get(OrchardItems.Fruit(v.Kind));
            Assert.True(fruit.Food is { } food && food.Satiety == v.Satiety && Cooking.IsIngredient(fruit.Id), v.Fruit + ": essbar und für den Topf");
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == fruit.Id) && ItemCatalog.Listed.Any(x => x.Id == OrchardItems.Cutting(v.Kind)), v.Fruit + ": im Nachschlagewerk");
        }
        Assert.Equal("Rotapfel", FruitTrees.Of(FruitKind.RedApple).Fruit, "die Sortentabelle");
        Assert.True(Drinks.ByFruit(OrchardItems.Fruit(FruitKind.YellowApple)) is { Name: "Apfelsaft" } && Drinks.ByFruit(OrchardItems.Fruit(FruitKind.Olive)) is { Name: "Olivenöl" },
            "alle Äpfel geben Apfelsaft, Oliven Öl");
        Assert.Equal(5, Drinks.CanPress(new ItemStack(OrchardItems.Fruit(FruitKind.Olive), 16), new ItemStack(ItemIds.Bucket, 1)), "16 Oliven sind 5 Liter");
        Assert.True(Larder.CureOf(OrchardItems.Fruit(FruitKind.Olive)) is { Cured: ItemIds.PickledVegetables }, "Oliven in Lake");
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Ein ausgewachsener Baum auf Erde im Hof; er steht vor dem Spieler.</summary>
    private static BlockPos Stand(Game g, BlockPos root, FruitKind kind, FruitStage stage)
    {
        g.Server.SetBlocks((root.Offset(0, -1, 0), BlockIds.Dirt));
        g.Server.StandFruitTreeForTest(root, kind, stage);
        g.Wait(() => g.Block(root) == FruitTrees.Block(kind, FruitForm.Trunk), "der Baum steht");
        return root;
    }

    private static IEnumerable<BlockPos> Around(BlockPos root) =>
        from x in Enumerable.Range(-2, 5) from y in Enumerable.Range(0, 6) from z in Enumerable.Range(-2, 5) select root.Offset(x, y, z);

    [Test]
    public static void RipeFoliageIsHarvestedAndGraftsGrowTheirOwnSort()
    {
        using var g = new Game(flowers: 0);
        var root = Stand(g, g.P(3, 0, 0), FruitKind.RedApple, FruitStage.Ripe);
        g.Wait(() => Around(root).Any(p => FruitTrees.IsRipe(g.Block(p))), "reifes Laub");
        var ripe = Around(root).Where(p => FruitTrees.IsRipe(g.Block(p))).OrderBy(p => p.Y).ThenBy(p => p.X).First();
        g.Hold(ItemStack.Empty);
        g.Anna.UseBlock(ripe);
        g.Wait(() => g.Have(OrchardItems.Fruit(FruitKind.RedApple)) > 0, "Äpfel");
        g.Wait(() => g.Block(ripe) == FruitTrees.Block(FruitKind.RedApple, FruitForm.Leaves), "abgeerntet");
        int had = g.Have(OrchardItems.Fruit(FruitKind.RedApple));
        Assert.True(had is >= 4 and <= 8, $"{had} Äpfel von einem Block");
        g.Server.SetBlocks((ripe, FruitTrees.Block(FruitKind.RedApple, FruitForm.Ripe))); // wie ein alter Stand des Chunks
        g.Anna.UseBlock(ripe);
        g.Wait(() => g.Block(ripe) == FruitTrees.Block(FruitKind.RedApple, FruitForm.Leaves), "wieder kahl gepflückt");
        Assert.Equal(had, g.Have(OrchardItems.Fruit(FruitKind.RedApple)), "nur einmal je Jahr");

        // ein Gelbapfelreis an den Stamm, ein Orangenreis nicht (immergrün); die Seite, an der noch kein Ast sitzt
        var trunk = root.Offset(0, 1, 0);
        (byte Face, int Dx, int Dz) = new (byte, int, int)[] { (3, 0, 1), (4, 0, -1), (1, 1, 0), (2, -1, 0) }.First(f => !FruitTrees.IsWood(g.Block(trunk.Offset(f.Item2, 0, f.Item3))));
        var graft = trunk.Offset(Dx, 0, Dz);
        g.Hold(new ItemStack(OrchardItems.Cutting(FruitKind.Orange), 1));
        g.Anna.SendContent(new OrchardPlantMsg(trunk, Face));
        Pause(g, 0.5);
        Assert.Equal(1, g.Server.FruitForTest(trunk)!.Value.Limbs, "Laubwerfend und immergrün mischt sich nicht");
        g.Hold(new ItemStack(OrchardItems.Cutting(FruitKind.YellowApple), 1));
        g.Anna.SendContent(new OrchardPlantMsg(trunk, Face));
        g.Wait(() => g.Block(graft) == FruitTrees.Block(FruitKind.YellowApple, Dx != 0 ? FruitForm.GraftX : FruitForm.GraftZ), "das Edelreis sitzt");
        g.Wait(() => g.Have(OrchardItems.Cutting(FruitKind.YellowApple)) == 0, "verbraucht");
        bool free = !FruitTrees.IsWood(g.Block(graft.Offset(Dx, 0, Dz)));
        g.Server.SettleCuttingForTest(graft, true);
        var grown = g.Server.FruitForTest(graft)!.Value;
        Assert.True(grown.Kind == FruitKind.YellowApple && grown.Limbs == 2 && !grown.Rooting, $"angewachsen: {grown}");
        g.Server.AdvanceFruitForTest(graft, 24 * 12, 20, 0.4);
        Assert.Equal(free ? 2 : 1, g.Server.FruitForTest(graft)!.Value.Wood, "das Reis treibt weiter, wo Platz ist");

        // ein Reis auf dem Reis: fällt der Stamm darunter, fällt auch dieses
        var (side, ax, ay, az) = new (byte, int, int, int)[] { (0, 0, 1, 0), (1, 1, 0, 0), (2, -1, 0, 0), (3, 0, 0, 1), (4, 0, 0, -1) }
            .First(f => !FruitTrees.IsWood(g.Block(graft.Offset(f.Item2, f.Item3, f.Item4))));
        var above = graft.Offset(ax, ay, az);
        g.Hold(new ItemStack(OrchardItems.Cutting(FruitKind.PinkApple), 1));
        g.Anna.SendContent(new OrchardPlantMsg(graft, side));
        g.Wait(() => FruitTrees.IsWood(g.Block(above)), "das zweite Reis sitzt");
        g.Server.SetBlocks((trunk, BlockIds.Air));
        Assert.Equal(1, g.Server.FruitForTest(root)!.Value.Limbs, "beide Reiser sind weg");
        g.Wait(() => !FruitTrees.Is(g.Block(graft)) && !FruitTrees.IsWood(g.Block(above)), "nichts schwebt");
    }

    private static void Pause(Game g, double seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            g.Pump();
            Thread.Sleep(10);
        }
    }

    [Test]
    public static void CuttingsRootOrDieAndAFelledTrunkTakesTheTreeAlong()
    {
        using var g = new Game(flowers: 0);
        var soil = g.P(2, -1, 0);
        var at = soil.Offset(0, 1, 0);
        g.Server.SetBlocks((soil, BlockIds.Dirt));
        g.Hold(new ItemStack(OrchardItems.Cutting(FruitKind.Cherry), 3));
        g.Anna.SendContent(new OrchardPlantMsg(soil, 0));
        g.Wait(() => g.Block(at) == FruitTrees.Block(FruitKind.Cherry, FruitForm.Cutting), "der Steckling steckt");
        g.Wait(() => g.Have(OrchardItems.Cutting(FruitKind.Cherry)) == 2, "einer weniger");
        g.Server.SettleCuttingForTest(at, false);
        g.Wait(() => g.Block(at) == FruitTrees.DeadCutting, "nicht angewachsen");
        Assert.True(g.Server.FruitForTest(at) is null, "kein Baum mehr");

        g.Server.SetBlocks((at, BlockIds.Air));
        g.Anna.SendContent(new OrchardPlantMsg(soil, 0));
        g.Wait(() => g.Block(at) == FruitTrees.Block(FruitKind.Cherry, FruitForm.Cutting), "noch einer");
        g.Server.SettleCuttingForTest(at, true);
        g.Server.AdvanceFruitForTest(at, 24 * 40, 20, 0.4);
        var tree = g.Server.FruitForTest(at)!.Value;
        Assert.True(tree.Wood >= 4 && tree.Planted && tree.Touched, $"gewachsen: {tree}");
        g.Wait(() => g.Block(at) == FruitTrees.Block(FruitKind.Cherry, FruitForm.Trunk) && Around(at).Count(p => FruitTrees.IsFoliage(g.Block(p))) >= 3, "Stamm und Laub");

        // den Stamm unten abschlagen: alles fällt
        g.Server.SetBlocks((at, BlockIds.Air));
        g.Wait(() => Around(at).All(p => !FruitTrees.Is(g.Block(p))), "nichts bleibt hängen");
        g.Wait(() => g.Loose(ItemIds.Firewood) + g.Loose(OrchardItems.Cutting(FruitKind.Cherry)) > 0 || g.Have(ItemIds.Firewood) + g.Have(OrchardItems.Cutting(FruitKind.Cherry)) > 1,
            "das Holz liegt da");
        Assert.True(g.Server.FruitCountForTest().All == 0, "kein Baum gemerkt");
    }

    [Test]
    public static void TouchedTreesAreSavedAndWildOnesAreFoundAgain()
    {
        var dir = MechanicsTests.TempDir();
        BlockPos planted, wild;
        using (var g = new Game(dir, flowers: 0))
        {
            planted = Stand(g, g.P(3, 0, 2), FruitKind.Peach, FruitStage.Blossom);
            wild = g.P(-4, 0, -5);
            g.Server.SetBlocks((wild.Offset(0, -1, 0), BlockIds.Dirt));
            // wie aus der Weltentstehung: nur Holz, ohne dass der Server davon weiß
            var plan = FruitShape.Plan(FruitShape.Dice(4711, wild));
            g.Server.SetBlocks([.. plan.Select(w => (wild.Offset(w.Dx, w.Dy, w.Dz), FruitTrees.Block(FruitKind.Pear, w.Form)))]);
            g.Wait(() => g.Block(wild) == FruitTrees.Block(FruitKind.Pear, FruitForm.Trunk), "Birnholz");
            Assert.True(g.Server.FruitForTest(wild) is null, "noch unbekannt");
        }
        using (var g = new Game(dir, flowers: 0))
        {
            g.Wait(() => g.Server.FruitForTest(wild) is not null, "der wilde Baum wird beim Laden gefunden");
            var found = g.Server.FruitForTest(wild)!.Value;
            Assert.True(found.Kind == FruitKind.Pear && !found.Touched && !found.Planted, $"{found}");
            g.Wait(() => Around(wild).Any(p => FruitTrees.IsFoliage(g.Block(p))), "mit Laub");
            var saved = g.Server.FruitForTest(planted);
            Assert.True(saved is { Kind: FruitKind.Peach, Touched: true, Limbs: 1 }, $"der gemerkte Baum ist wieder da: {saved}");
            Assert.Equal(1, g.Server.FruitCountForTest().Touched, "nur er wird gespeichert");
        }
    }

    [Test]
    public static void OliveOilFillsTheLamp()
    {
        using var g = new Game(flowers: 0);
        var press = g.P(2, 0, 0);
        g.Server.SetBlocks((press, BlockIds.FruitPress));
        g.Server.PutInContainerForTest(press, Drinks.BucketSlot, Barrels.Bucket(OrchardItems.OliveOil, 3));
        g.Hold(new ItemStack(ItemIds.OilLampEmpty, 1));
        g.Anna.UseBlock(press);
        g.Wait(() => g.Have(BlockIds.OilLamp) == 1, "gefüllte Lampe");
    }
}
