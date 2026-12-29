using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Samen und Setzlinge aller Baumarten (<see cref="TreeSeeds"/>): Kennungen, Samen aus dem Laub, Klima, Pflanzen am Server. Der Wuchs selbst steht in <see cref="SaplingTests"/>.</summary>
public static class TreeSeedTests
{
    [Test]
    public static void EveryKindHasItsOwnNumbers()
    {
        // stehen in Spielständen: nie ändern, Neues nur hinten anfügen
        (TreeKind Kind, ushort Sapling, ushort Seedling, ushort Seed)[] fixedIds =
        [
            (TreeKind.Birch, 12450, 12465, 3372), (TreeKind.Pine, 12451, 12466, 3373), (TreeKind.Maple, 12452, 12467, 3374), (TreeKind.Larch, 12453, 12468, 3375),
            (TreeKind.Walnut, 12454, 12469, 3376), (TreeKind.Acacia, 12455, 12470, 3377), (TreeKind.BaldCypress, 12456, 12471, 3378), (TreeKind.MedCypress, 12457, 12472, 3379),
            (TreeKind.Redwood, 12458, 12473, 3380), (TreeKind.Kapok, 12459, 12474, 3381), (TreeKind.Ebony, 12460, 12475, 3382), (TreeKind.Purpleheart, 12461, 12476, 3383),
            (TreeKind.CrimsonKing, 12462, 12477, 3384), (TreeKind.GreenBamboo, 12463, 0, 12463), (TreeKind.BrownBamboo, 12464, 0, 12464),
            (TreeKind.Oak, BlockIds.Sapling, BlockIds.TreeSeedling, ItemIds.OakSeed),
        ];
        Assert.True(fixedIds.Select(f => f.Kind).Order().SequenceEqual(Enum.GetValues<TreeKind>()), "jede Baumart ist dabei");
        Assert.Equal((ushort)3376, ItemIds.Walnut, "die Walnuss ist der Samen der Walnuss");
        foreach (var (kind, sapling, seedling, seed) in fixedIds)
        {
            Assert.True(TreeSeeds.SaplingOf(kind) == sapling && TreeSeeds.SeedlingOf(kind) == seedling && TreeSeeds.SeedOf(kind) == seed, $"{kind}: Kennungen");
            Assert.True(BlockRegistry.Exists(sapling) && ItemRegistry.Exists(seed), $"{kind}: gibt es");
            Assert.True(TreeSeeds.IsSapling(sapling) && !TreeSeeds.IsSeedling(sapling) && TreeSeeds.KindOf(sapling) == kind, $"{kind}: Setzling erkannt");
            Assert.True(TreeSeeds.KindOf(seed) == kind, $"{kind}: Samen erkannt");
            var def = BlockRegistry.Get(sapling);
            Assert.True(def.Render == RenderKind.Plant && def.NeedsSupport && !def.Solid && def.Drop == sapling, $"{kind}: Setzling steht als Pflanze und lässt sich ausgraben");
            if (seedling == 0) continue;
            Assert.True(TreeSeeds.IsSeedling(seedling) && !TreeSeeds.IsSapling(seedling) && TreeSeeds.IsSeed(seed) && TreeSeeds.KindOf(seedling) == kind, $"{kind}: Keimling erkannt");
            Assert.True(BlockRegistry.Get(seedling).Drop == seed, $"{kind}: ausgegraben kommt der Samen wieder heraus");
        }
        foreach (ushort id in new ushort[] { 0, BlockIds.Dirt, BlockIds.TreeSproutFrom - 1, 12478, BlockIds.TreeSproutEnd, ItemIds.PeatPiece, ItemIds.TreeSeedsFrom - 1, 3385 })
            Assert.True(!TreeSeeds.Is(id) && TreeSeeds.KindOf(id) is null, $"{id}: kein Samen und kein Setzling");
        var names = TreeSeeds.Kinds.SelectMany(k => new[] { TreeSeedItems.SeedName(k), TreeSeedItems.SaplingName(k) }).Distinct().Count();
        Assert.Equal(2 * TreeSeeds.Seeded + 2, names, "jeder Name einmal");
    }

    /// <summary>Fallen aus dem Laub, so oft wie gesagt, und nur die eigenen; auch der Bambus gibt etwas, aber keine Stöcke.</summary>
    [Test]
    public static void LeavesGiveTheSeedsOfTheirKind()
    {
        var rng = new Random(11);
        foreach (var kind in Enum.GetValues<TreeKind>().Where(k => k != TreeKind.Oak))
        {
            const int n = 40000;
            var drops = Enumerable.Range(0, n).SelectMany(_ => BlockDrops.Roll(Trees.Def(kind).Leaves, null, rng)).ToList();
            double seeds = drops.Where(d => d.Id == TreeSeeds.SeedOf(kind)).Sum(d => d.Count) / (double)n, want = TreeSeeds.PerLeaf(kind);
            Assert.True(System.Math.Abs(seeds - want) < want * 0.2, $"{kind}: {seeds:0.0000} Samen je Laubblock, soll {want:0.0000}");
            bool cane = kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo;
            Assert.True(drops.All(d => d.Id == TreeSeeds.SeedOf(kind) || d.Id == ItemIds.Stick && !cane), $"{kind}: sonst nur Stöcke");
        }
    }

    /// <summary>
    /// Jedes Holz wächst überall nach, auch weit weg von seiner Heimat: Kapok steht wild erst ab 27 °C im Jahresmittel, gepflanzt wächst er auch am kühlen Startort.
    /// Es zählt nur, ob es gerade warm genug ist: Im Winter wartet der Samen, im Sommer wird er ein Baum. Nur die Lärche keimt auch bei leichtem Frost.
    /// </summary>
    [Test]
    public static void AKapokGrowsAtTheCoolStartInSummer()
    {
        using var rig = new Rig();
        var ground = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 10; x++)
        for (int z = -6; z <= 6; z++)
        {
            ground.Add((rig.At(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 18; y++) ground.Add((rig.At(x, y, z), BlockIds.Air));
        }
        rig.Build([.. ground]);
        BlockPos spot = rig.At(3), larch = rig.At(3, 0, 3);
        double mean = rig.Server.Climate.MeanTemperature(spot.X, spot.Z), wild = Trees.Range(TreeKind.Kapok).Min;
        Assert.True(mean < wild - 10, $"kühler Startort: {mean:0.0} °C im Jahresmittel, wild steht Kapok ab {wild:0} °C");

        // Januar, zu einer Stunde, in der es für Kapok zu kalt und für die Lärche warm genug ist
        double cool = TreeSeeds.LeastTemperature(TreeKind.Larch), warm = TreeSeeds.LeastTemperature(TreeKind.Kapok);
        Assert.True(cool == -3 && Enum.GetValues<TreeKind>().All(k => k == TreeKind.Larch || TreeSeeds.LeastTemperature(k) == 5), "−3 °C für die Lärche, 5 °C für alle anderen");
        rig.Client.SendChat("/monat 1");
        double now = 99;
        foreach (int hour in new[] { 13, 10, 7, 4 })
        {
            int told = rig.Chats.Count(c => c.Contains(" Uhr."));
            rig.Client.SendChat($"/zeit {hour}");
            Assert.Eventually(() => rig.Chats.Count(c => c.Contains(" Uhr.")) > told, rig.Pump, $"{hour} Uhr");
            now = rig.Server.TemperatureForTest(spot);
            if (now >= cool && now < warm) break;
        }
        Assert.True(now >= cool && now < warm, $"Wintertag zwischen −3 und 5 °C, hier {now:0.0} °C");

        rig.Hold(TreeSeeds.SeedOf(TreeKind.Larch), 1);
        rig.Client.UseBlock(larch.Offset(0, -1, 0), sneak: true);
        Assert.Eventually(() => rig.Block(larch) == TreeSeeds.SeedlingOf(TreeKind.Larch), rig.Pump, "Lärche gepflanzt");
        rig.Server.SetBlockTimerForTest(larch, 0);
        Assert.Eventually(() => rig.Block(larch) == TreeSeeds.SaplingOf(TreeKind.Larch), rig.Pump, "die Lärche keimt im Winter", timeoutMs: 6000);
        rig.Client.RequestBreak(larch);
        Assert.Eventually(() => rig.Block(larch) == BlockIds.Air, rig.Pump, "Lärche wieder ausgegraben");

        rig.Hold(TreeSeeds.SeedOf(TreeKind.Kapok), 1);
        rig.Client.UseBlock(spot.Offset(0, -1, 0), sneak: true);
        Assert.Eventually(() => rig.Block(spot) == TreeSeeds.SeedlingOf(TreeKind.Kapok), rig.Pump, "gepflanzt");
        rig.Settled(BlockIds.Dirt);
        Assert.True(!rig.Chats.Any(c => c.Contains("Kapok")), "das Spiel hat nichts dagegen");

        rig.Server.SetBlockTimerForTest(spot, 0);
        Assert.Eventually(() => rig.Server.BlockTimerHoursLeftForTest(spot) is > 11 and <= 12, rig.Pump, "zu kalt, sieht später wieder nach", timeoutMs: 6000);
        Assert.Equal(TreeSeeds.SeedlingOf(TreeKind.Kapok), rig.Block(spot), "im Winter keimt er nicht");

        rig.Client.SendChat("/monat 7"); // damit ist auch der Zeitgeber um
        Assert.Eventually(() => rig.Server.TemperatureForTest(spot) >= warm, rig.Pump, "Sommer");
        Assert.Eventually(() => rig.Block(spot) == TreeSeeds.SaplingOf(TreeKind.Kapok), rig.Pump, "gekeimt", timeoutMs: 6000);
        rig.Server.SetBlockTimerForTest(spot, 0);
        Assert.Eventually(() => rig.Block(spot) == BlockIds.KapokLog, rig.Pump, "ein Kapokbaum", timeoutMs: 8000);
        rig.Settled(BlockIds.KapokLog);
        var tree = Trees.Find(rig.Client.World, spot);
        Assert.True(tree.Count > 12 && tree.All(p => rig.Block(p) is BlockIds.KapokLog or BlockIds.KapokLeaves || rig.Block(p) == Nature.Branchy(TreeKind.Kapok)), $"ganz aus Kapok ({tree.Count} Blöcke)");
    }

    /// <summary>Samen stecken, keimen, wachsen, fällen: am Server, mit Birke, Walnuss und Bambus.</summary>
    [Test]
    public static void PlantedSeedsGrowIntoTheirKind()
    {
        using var rig = new Rig();
        var ground = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 14; x++)
        for (int z = -7; z <= 7; z++)
        {
            ground.Add((rig.At(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 15; y++) ground.Add((rig.At(x, y, z), BlockIds.Air));
        }
        BlockPos birch = rig.At(3), nut = rig.At(2, 0, 2), slab = rig.At(1, 0, -3), stone = rig.At(2, 0, -2), cane = rig.At(3, 0, -3);
        ground.RemoveAll(g => g.Item1 == stone.Offset(0, -1, 0) || g.Item1 == slab.Offset(0, -1, 0));
        ground.AddRange([(stone.Offset(0, -1, 0), BlockIds.Granite), (slab.Offset(0, -1, 0), BlockIds.Granite)]);
        rig.Build([.. ground]);

        rig.Hold(TreeSeeds.SeedOf(TreeKind.Birch), 3);
        rig.Client.UseBlock(birch.Offset(0, -1, 0));
        rig.Settled(BlockIds.Dirt);
        Assert.Equal(BlockIds.Air, rig.Block(birch), "ohne Umschalt wird nichts gepflanzt");
        rig.Client.UseBlock(birch.Offset(0, -1, 0), sneak: true);
        Assert.Eventually(() => rig.Block(birch) == TreeSeeds.SeedlingOf(TreeKind.Birch) && rig.Client.Inventory[0].Count == 2, rig.Pump, "gesteckt");
        rig.Client.UseBlock(slab.Offset(0, -1, 0), sneak: true);
        rig.Settled(TreeSeeds.SeedOf(TreeKind.Birch));
        Assert.True(!TreeSeeds.IsSeedling(rig.Block(slab)), "in Granit wurzelt nichts, dort liegt der Samen höchstens");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(birch) is >= 24 and <= 48, "keimt in 1 bis 2 Tagen");
        rig.Server.SetBlockTimerForTest(birch, 0);
        Assert.Eventually(() => rig.Block(birch) == TreeSeeds.SaplingOf(TreeKind.Birch), rig.Pump, "gekeimt", timeoutMs: 6000);
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(birch) is >= 10 * 24 and <= 18 * 24, "Baum in 10 bis 18 Tagen");

        // Walnuss: gesteckt lässt sie sich wieder ausgraben
        rig.Hold(ItemIds.Walnut, 1);
        rig.Client.UseBlock(nut.Offset(0, -1, 0), sneak: true);
        Assert.Eventually(() => rig.Block(nut) == TreeSeeds.SeedlingOf(TreeKind.Walnut), rig.Pump, "Walnuss gesteckt");
        rig.Client.RequestBreak(nut);
        Assert.Eventually(() => rig.Total(ItemIds.Walnut) == 1, rig.Pump, "wieder ausgegraben");

        // Bambussetzling: ein Block, den man setzt, aber nur auf Erde
        ushort bamboo = TreeSeeds.SaplingOf(TreeKind.BrownBamboo);
        rig.Hold(bamboo, 2);
        rig.Client.RequestPlace(stone, -1);
        rig.Place(cane, -1, bamboo, "auf Gras gesetzt");
        Assert.Equal(BlockIds.Air, rig.Block(stone), "auf Granit nicht");

        // der Baum: Birkenholz und Birkenlaub, mit einem Schnitt gefällt, und das Laub gibt beim Fällen wieder Samen
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Server.SetBlockTimerForTest(birch, 0);
        Assert.Eventually(() => rig.Block(birch) == BlockIds.BirchLog, rig.Pump, "eine Birke", timeoutMs: 8000);
        rig.Settled(BlockIds.BirchLog);
        var tree = Trees.Find(rig.Client.World, birch);
        Assert.True(tree.Count > 12 && tree.All(p => rig.Block(p) is BlockIds.BirchLog or BlockIds.BirchLeaves || rig.Block(p) == Nature.Branchy(TreeKind.Birch)), $"ganz aus Birke ({tree.Count} Blöcke)");
        rig.Hold(ItemIds.FlintAxe, 1);
        rig.Client.RequestBreak(birch);
        Assert.Eventually(() => tree.All(p => rig.Block(p) == BlockIds.Air), rig.Pump, "gefällt", timeoutMs: 8000);
    }

    [Test]
    public static void SeedsHaveTheirPlaceInTheGame()
    {
        foreach (var kind in Enum.GetValues<TreeKind>())
        {
            ushort seed = TreeSeeds.SeedOf(kind), sapling = TreeSeeds.SaplingOf(kind), seedling = TreeSeeds.SeedlingOf(kind);
            string what = TreeSeedItems.SeedName(kind);
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == seed), $"{what}: steht in der Liste");
            Assert.True(seed == sapling || !ItemCatalog.Listed.Any(d => d.Id == sapling || d.Id == seedling), $"{what}: Setzling und Keimling nicht extra");
            Assert.True(ItemCatalog.Source(seed).Contains("Laub") && ItemCatalog.Source(seed).Contains("Tagen"), $"{what}: sagt, woher er kommt und wie lange er wächst");
            Assert.True(ItemCatalog.Source(seed).Contains(kind == TreeKind.Larch ? "mindestens −3 °C" : "mindestens 5 °C"), $"{what}: sagt, wie warm es sein muss");
            Assert.True(Bags.Fits(BagUse.Herbs, seed) && Bags.Fits(BagUse.Herbs, sapling), $"{what}: passt in die Saatguttasche");
            Assert.True(Decor.Pottable(seed) && Decor.PlantOf(sapling) == seed && (seedling == 0 || Decor.PlantOf(seedling) == seed), $"{what}: passt in den Topf");
            Assert.True(kind == TreeKind.Walnut || ItemCategories.Of(seed) == ItemCategory.Farming, $"{what}: gehört zum Acker");
        }
        Assert.True(ItemRegistry.Get(ItemIds.Walnut).Food is { Satiety: TreeSeedItems.WalnutSatiety, Group: FoodGroup.Protein } && Farming.ShelfLifeDays(ItemIds.Walnut) >= 365, "Walnüsse kann man essen, und sie halten sich");
    }

    /// <summary>Jede Kachel ist gemalt, keine zwei sind gleich; Setzling und Keimling stehen frei, die Haut der Samen deckt.</summary>
    [Test]
    public static void EveryTileIsPaintedAndDifferent()
    {
        var seen = new Dictionary<string, int>();
        for (int k = 0; k < TreeSeeds.TileCount; k++)
        {
            int tile = BlockRegistry.TileTreeSprout0 + k, solid = 0, foot = 0;
            var text = new System.Text.StringBuilder();
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var c = TextureAtlas.PixelHi(tile, x, y);
                text.Append((char)(c.A == 0 ? 0 : 1 + c.R + c.G * 256 % 60000)).Append((char)c.B);
                if (c.A == 0) continue;
                solid++;
                if (y == TextureAtlas.TileSize - 1) foot++;
            }
            Assert.True(seen.TryAdd(text.ToString(), k), $"Kachel {k}: wie Kachel {(seen.TryGetValue(text.ToString(), out int other) ? other : -1)}");
            if (k >= TreeSeeds.SaplingKinds + TreeSeeds.Seeded) Assert.Equal(TextureAtlas.TileSize * TextureAtlas.TileSize, solid, $"Haut {k}: ohne Löcher");
            else Assert.True(solid is > 40 and < 700 && foot is > 0 and < 12, $"Pflanze {k}: {solid} Punkte, {foot} am Boden");
        }
    }
}
