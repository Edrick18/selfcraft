using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Flora: Tropenpflanzen, Saguaro, Muscheln, Ranken, Papyrus und Gletschereis.</summary>
public static class FloraTests
{
    private const int Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;

    private static TerrainGenerator Gen(double mean) => new(4711) { MeanTemperature = (_, _) => mean };

    /// <summary>Was das Paket über eine Stichprobe von Säulen um die Weltmitte stellt: Block und eine Fundstelle dazu.</summary>
    private static Dictionary<ushort, (int X, int Z)> Sample(TerrainGenerator gen, int half, int step)
    {
        var found = new System.Collections.Concurrent.ConcurrentDictionary<ushort, (int, int)>();
        Parallel.For(-half / step, half / step, j =>
        {
            for (int i = -half / step; i < half / step; i++)
            {
                int x = C + i * step + (j & 3), z = C + j * step + (i & 3);
                if (gen.FloraAt(x, z) is var id && id != BlockIds.Air) found.TryAdd(id, (x, z));
            }
        });
        return found.ToDictionary(p => p.Key, p => p.Value);
    }

    [Test]
    public static void EveryBlockHasNameModelAndTile()
    {
        var mine = BlockRegistry.All.Where(d => FloraIds.Is(d.Id)).ToList();
        Assert.Equal(FloraIds.ShellForms * FloraIds.ShellColours, mine.Count(d => FloraIds.IsShell(d.Id)), "Muscheln in allen Formen und Farben");
        var listed = ItemCatalog.Listed.Where(i => FloraIds.Is(i.Id)).ToList();
        Assert.Equal(listed.Count, listed.Select(i => i.Name).Distinct().Count(), "jeder Name in der Gegenstandsliste nur einmal");
        foreach (var d in mine.Where(d => d.Render == RenderKind.Model))
        {
            var boxes = Models.Block(d.Id);
            Assert.True(boxes is { Count: > 0 and <= 140 }, $"{d.Name}: Modell mit {boxes?.Count} Teilen");
            for (int v = 0; v < FloraIds.Variants(d.Id); v++) Assert.True(Models.Flora(d.Id, v) is { Count: > 0 }, $"{d.Name}: Abwandlung {v}");
        }
        foreach (var d in mine.Where(d => !FloraIds.WorldOnly(d.Id) && (FloraIds.FacingBase(d.Id) is 0 || FloraIds.FacingBase(d.Id) == d.Id)))
            Assert.True(ItemCatalog.Listed.Any(i => i.Id == d.Id), $"{d.Name} steht in der Gegenstandsliste");
        foreach (var d in mine.Where(d => FloraIds.WorldOnly(d.Id)))
            Assert.True(!ItemCatalog.Listed.Any(i => i.Id == d.Id), $"{d.Name} nur in der Welt");
        Assert.True(ItemCatalog.Processes().Any(r => r.Input == FloraIds.Shell(ShellForm.Scallop, ShellColour.Plain) && r.Output == ItemIds.Lime), "die Mühle mahlt Muscheln zu Kalk");
        Assert.True(Recipes.All.Any(r => r.Output.Id == ItemIds.Rope && r.Id >= 16400 && r.Id < 16600), "Ranken geben ein Seil");
    }

    [Test]
    public static void DropsFollowThePlant()
    {
        var rng = new Random(3);
        List<ItemStack> Drop(ushort id, ushort tool = 0) => BlockDrops.Roll(id, tool == 0 ? null : ItemRegistry.Get(tool).Tool, rng);
        Assert.True(Enumerable.Range(0, 20).All(_ => Drop(FloraIds.SaguaroRipe).Any(s => s.Id == OrchardItems.SaguaroFruit)), "reife Saguaros geben Früchte");
        Assert.True(Enumerable.Range(0, 20).All(_ => Drop(FloraIds.Ribcage + 2).All(s => s.Id == ItemIds.Bone)), "Gerippe geben Knochen");
        Assert.True(Enumerable.Range(0, 20).All(_ => Drop(FloraIds.TreeFernTrunk).All(s => s.Id == ItemIds.Firewood)), "Baumfarn gibt Feuerholz");
        Assert.True(Drop(FloraIds.CowSkull + 3) is [{ } skull] && skull.Id == FloraIds.CowSkull, "der Schädel kommt ungedreht zurück");
        Assert.True(Drop((ushort)(FloraIds.WildVine + 2)) is [{ } vine] && vine.Id == FloraIds.WildVine, "die Ranke auch");
        Assert.True(Drop(FloraIds.TallFern).Count == 0, "Hochfarn braucht das Messer");
    }

    [Test]
    public static void TheHotLandsGrowTheirPlants()
    {
        var found = Sample(Gen(28), 5000, 9);
        foreach (var (id, name) in new (ushort, string)[]
                 {
                     (FloraIds.TreeFernTrunk, "Baumfarn"), (FloraIds.TallFern, "Hochfarn"), (FloraIds.Rafflesia, "Rafflesie"), (FloraIds.SilverTorch, "Silberkerze"),
                     (FloraIds.SaguaroStem, "Saguaro"), (FloraIds.Papyrus, "Papyrus"), (FloraIds.PapyrusInWater, "Papyrus im Wasser"),
                 })
            Assert.True(found.ContainsKey(id), $"{name} kommt vor");
        Assert.True(found.Keys.Count(FloraIds.IsCroton) >= 3, "mehrere Krotonfarben");
        Assert.True(found.Keys.Any(id => id >= FloraIds.CowSkull && id < FloraIds.CowSkull + 4), "Kuhschädel");
        Assert.True(found.Keys.Any(id => id >= FloraIds.Ribcage && id < FloraIds.Ribcage + 4), "Gerippe");
        var shells = found.Keys.Where(FloraIds.IsShell).Select(FloraIds.ShellOf).ToList();
        Assert.True(shells.Select(s => s.Form).Distinct().Count() == FloraIds.ShellForms && shells.Select(s => s.Colour).Distinct().Count() == FloraIds.ShellColours, "warme Strände: alle Formen und Farben");
    }

    [Test]
    public static void CoolLandsKeepOnlyWhiteShells()
    {
        var found = Sample(Gen(7), 3000, 7);
        var sea = found.Keys.Where(FloraIds.IsShell).Select(FloraIds.ShellOf).ToList();
        Assert.True(sea.Count > 0 && sea.Any(s => s.Colour == ShellColour.Plain), "weiße Muscheln am kühlen Strand");
        Assert.True(!found.Keys.Any(id => FloraIds.IsCroton(id) || id is FloraIds.TallFern or FloraIds.Papyrus or FloraIds.TreeFernTrunk || FloraIds.IsSaguaro(id)), "keine Tropen im Kühlen");
    }

    [Test]
    public static void TallPlantsStandInOnePiece()
    {
        var gen = Gen(28);
        var found = Sample(gen, 5000, 9);
        foreach (var (first, crown) in new[] { (FloraIds.TreeFernTrunk, FloraIds.TreeFernCrown), (FloraIds.SaguaroStem, FloraIds.SaguaroTop) })
        {
            var (x, z) = found[first];
            int y = gen.SurfaceHeight(x, z) + 1;
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort At(int py)
            {
                var p = new BlockPos(x, py, z);
                if (!chunks.TryGetValue(p.Chunk, out var c)) chunks[p.Chunk] = c = gen.Generate(p.Chunk);
                return c.Get(x & 31, py & 31, z & 31);
            }
            Assert.Equal(first, At(y), "das unterste Glied");
            int height = 1;
            while (FloraIds.IsColumn(At(y + height))) height++;
            Assert.True(height is >= 2 and <= 6, $"Höhe {height}");
            ushort top = At(y + height - 1);
            Assert.True(crown == FloraIds.TreeFernCrown ? top is FloraIds.TreeFernCrown or FloraIds.TreeFernCrownYoung
                : top is FloraIds.SaguaroTop or FloraIds.SaguaroBloom or FloraIds.SaguaroRipe, $"oben die Krone, nicht {BlockRegistry.Get(top).Name}");
        }
    }

    [Test]
    public static void VinesAndGlacierIceAreGenerated()
    {
        var gen = Gen(27);
        bool vine = false;
        for (int r = 0; r < 12 && !vine; r++)
        for (int k = 0; k < 8 && !vine; k++)
        {
            int x = C + (r + 1) * 260 * (k % 3 - 1), z = C + (r + 1) * 260 * (k / 3 - 1);
            int h = gen.SurfaceHeight(x, z);
            for (int cy = h >> 5; cy <= (h + 20) >> 5 && !vine; cy++)
            {
                var chunk = gen.Generate(new ChunkPos(x >> 5, cy, z >> 5));
                for (int i = 0; i < 32 * 32 * 32 && !vine; i++) vine = FloraIds.IsWildVine(chunk.Get(i & 31, i >> 10, (i >> 5) & 31));
            }
        }
        Assert.True(vine, "Ranken in feucht-warmen Wäldern");

        var cold = Gen(-16);
        int glacier = 0, mountains = 0;
        for (int dz = -5000; dz <= 5000; dz += 80)
        for (int dx = -5000; dx <= 5000; dx += 80)
        {
            if (cold.SurfaceHeight(C + dx, C + dz) < Sea + 24) continue;
            mountains++;
            if (cold.TopAt(C + dx, C + dz) == FloraIds.GlacierIce) glacier++;
        }
        Assert.True(mountains > 0 && glacier > mountains / 10 && glacier < mountains, $"Gletschereis auf {glacier} von {mountains} Bergsäulen");
        var mild = Gen(5);
        Assert.True(Enumerable.Range(0, 2000).All(i => mild.TopAt(C + i % 45 * 110, C + i / 45 * 110) != FloraIds.GlacierIce), "kein Gletschereis im Gemäßigten");
    }

    [Test]
    public static void ShellsAreRipeSaguarosAreHarvestedByRightClick()
    {
        using var rig = new Rig();
        ushort shell = FloraIds.Shell(ShellForm.Conch, ShellColour.Turquoise);
        var spot = rig.At(2);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (spot, shell), (rig.At(3, -1, 1), Soil.Dirt(2)), (rig.At(3, 0, 1), FloraIds.SaguaroStem), (rig.At(3, 1, 1), FloraIds.SaguaroRipe));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.UseBlock(spot);
        Assert.Eventually(() => rig.Block(spot) == BlockIds.Air && rig.Client.Inventory.CountOf(shell) == 1, rig.Pump, "Muschel aufgehoben");

        var top = rig.At(3, 1, 1);
        rig.Client.UseBlock(top);
        Assert.Eventually(() => rig.Block(top) == FloraIds.SaguaroTop && rig.Client.Inventory.CountOf(OrchardItems.SaguaroFruit) > 0, rig.Pump, "Früchte geerntet");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(top) is > 110 and <= 120, "blüht in fünf Tagen wieder");
        rig.Server.SetBlockTimerForTest(top, 0);
        if (rig.Server.TemperatureForTest(top) >= GameServer.FloraGrowTemperature)
            Assert.Eventually(() => rig.Block(top) == FloraIds.SaguaroBloom, rig.Pump, "er blüht wieder", timeoutMs: 5000);
        else Assert.Eventually(() => rig.Server.BlockTimerHoursLeftForTest(top) is > 11, rig.Pump, "in der Kälte wartet er");

        // unten abgeschlagen fällt die ganze Säule
        rig.Client.RequestBreak(rig.At(3, 0, 1));
        Assert.Eventually(() => rig.Block(rig.At(3, 0, 1)) == BlockIds.Air && rig.Block(top) == BlockIds.Air, rig.Pump, "der Saguaro fällt ganz");
    }

    [Test]
    public static void PapyrusLeavesStubbleAndVinesHangAndFall()
    {
        using var rig = new Rig();
        var plant = rig.At(2);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (plant, FloraIds.Papyrus), (rig.At(1, 1, 2), Soil.Dirt(2)));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == FloraIds.PapyrusCut, rig.Pump, "die Stoppeln bleiben stehen");
        Assert.Equal(1, rig.Settled(ItemIds.ReedStalk), "ein Halm");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(plant) is > 125 and <= 132, "treibt wieder aus");

        // eine Ranke an die Wand (sie liegt im Süden der Ranke) und eine zweite darunter, die nur an der oberen hängt
        var high = rig.At(1, 1, 1);
        var low = rig.At(1, 0, 1);
        rig.Hold(FloraIds.WildVine, 5);
        rig.Place(high, 5, (ushort)(FloraIds.WildVine + 2), "an der Wand");
        rig.Place(low, 2, (ushort)(FloraIds.WildVine + 2), "unter der Ranke");
        rig.Client.RequestBreak(rig.At(1, 1, 2));
        Assert.Eventually(() => rig.Block(high) == BlockIds.Air && rig.Block(low) == BlockIds.Air, rig.Pump, "ohne Wand fallen beide");
    }

    [Test]
    public static void PlantedPapyrusHasToSproutFirst()
    {
        using var rig = new Rig();
        var plant = rig.At(2);
        var pool = rig.At(2, 0, 2);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (rig.At(2, -1, 2), Soil.Dirt(2)), (rig.At(2, 0, 1), BlockIds.Stone), (rig.At(1, 0, 2), BlockIds.Stone),
            (rig.At(3, 0, 2), BlockIds.Stone), (rig.At(2, 0, 3), BlockIds.Stone), (pool, BlockIds.Water));
        rig.Hold(FloraIds.Papyrus, 2);
        rig.Place(plant, 2, FloraIds.PapyrusCut, "gesetzt erst als Wurzelstock, sonst gäbe Setzen, Schneiden, Ausgraben endlos Halme");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(plant) is > 125 and <= 132, "treibt erst aus");

        // ins Wasser gesetzt stünde er in einem trockenen Loch
        rig.Client.RequestPlace(pool, 2);
        Assert.Equal(1, rig.Settled(FloraIds.Papyrus), "er bleibt in der Hand");
        Assert.Equal(BlockIds.Water, rig.Block(pool), "das Wasser bleibt");

        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == BlockIds.Air, rig.Pump, "ausgegraben");
        Assert.Equal(2, rig.Settled(FloraIds.Papyrus), "die Pflanze kommt zurück");
        Assert.Equal(0, rig.Total(ItemIds.ReedStalk), "aber noch kein Halm");
    }

    [Test]
    public static void CactiOfThePackDoNotBurn()
    {
        foreach (ushort id in new[] { FloraIds.SaguaroStem, FloraIds.SaguaroRipe, FloraIds.SilverTorch })
            Assert.True(!Blazes.Burnable(id), BlockRegistry.Get(id).Name + " ist saftig wie die übrigen Kakteen");
        Assert.True(Blazes.Burnable(FloraIds.TreeFernTrunk), "der Baumfarn ist Holz");
    }
}
