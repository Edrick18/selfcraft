using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Kitchen = Selfcraft.Tests.PantryTests.Kitchen;

namespace Selfcraft.Tests;

/// <summary>Paket Pantry: wilder Kaffee, Kakao und Zuckerrohr in der Welt, ihr Wuchs, Ernte, Fällen, Frost, Speichern; dazu die Zuckerrübe auf dem Acker.</summary>
public static class PantryPlantsTests
{
    private const double Month = 9 * 24;

    // ---------------- Weltentstehung ----------------

    [Test]
    public static void TheWorldStaysTheSameBesidesThePlants()
    {
        var seen = new Dictionary<PantryPlant, int>();
        foreach (var (seed, mean) in new[] { (4711L, 24.0), (20261438L, 29.0), (99L, 32.0) })
        {
            var with = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean };
            var without = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, PantryWild = false };
            var columns = new List<(int X, int Z)>();
            for (int cz = -60; cz <= 60 && columns.Count < 10; cz++)
            for (int cx = -60; cx <= 60 && columns.Count < 10; cx++)
                if (with.PantryPlantsIn(cx, cz).Count > 0) columns.Add((cx, cz));
            Assert.True(columns.Count >= 10, $"Seed {seed}, {mean} °C: nur {columns.Count} Säulen mit Kaffee, Kakao oder Rohr in 3840 Blöcken");
            for (int cx = 0; cx < 4; cx++) columns.Add((cx, 1)); // dazu Säulen ohne
            foreach (var (cx, cz) in columns)
            {
                int changed = 0;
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
                        changed++;
                        Assert.True(PantryIds.IsPlant(now) && (was == BlockIds.Air || !BlockRegistry.IsSolid(was) && !BlockRegistry.IsLiquid(was) && !Trees.IsLeaves(was)),
                            $"Seed {seed}, {pos} ({x},{y},{z}): aus {BlockRegistry.Get(was).Name} wurde {BlockRegistry.Get(now).Name}");
                    }
                }
                foreach (var plant in with.PantryPlantsIn(cx, cz))
                {
                    seen[plant.Plant] = seen.GetValueOrDefault(plant.Plant) + 1;
                    ushort At(BlockPos p)
                    {
                        var o = p.Chunk.Origin;
                        return with.Generate(p.Chunk).Get(p.X - o.X, p.Y - o.Y, p.Z - o.Z);
                    }
                    Assert.Equal(plant.Plant, PantryIds.PlantOf(At(plant.Root))!.Value, $"Seed {seed}: {plant}");
                    Assert.True(Soil.CanPlant(At(plant.Root.Offset(0, -1, 0))), $"Seed {seed}: {plant} steht auf {BlockRegistry.Get(At(plant.Root.Offset(0, -1, 0))).Name}");
                }
                if (with.PantryPlantsIn(cx, cz).Count > 0) Assert.True(changed > 0, $"Seed {seed}: Säule {cx},{cz} trägt ihre Pflanzen");
            }
        }
        Console.WriteLine("  " + string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}")));
        foreach (var p in Enum.GetValues<PantryPlant>()) Assert.True(seen.GetValueOrDefault(p) > 0, $"{p} kommt vor");
    }

    /// <summary>Im wirklichen Klima: in der Kälte nichts, in der Wärme nicht zu selten.</summary>
    [Test]
    public static void TheyGrowWhereItIsWarm()
    {
        foreach (double mean in (double[])[-5, 5, 12, 18])
        {
            var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean };
            int n = 0;
            for (int cz = -25; cz < 25; cz++) for (int cx = -25; cx < 25; cx++) n += gen.PantryPlantsIn(cx, cz).Count;
            Assert.Equal(0, n, $"bei {mean} °C im Jahresmittel");
        }
        var stands = new Dictionary<PantryPlant, int>();
        foreach (long seed in (long[])[4711, 99])
        {
            var warm = new TerrainGenerator(seed) { MeanTemperature = (_, _) => 29 };
            for (int cz = -40; cz < 40; cz++) for (int cx = -40; cx < 40; cx++)
                foreach (var p in warm.PantryPlantsIn(cx, cz).Select(p => p.Plant).Distinct()) stands[p] = stands.GetValueOrDefault(p) + 1;
        }
        double km = 2 * 80 * 32 * 80 * 32 / 1e6;
        foreach (var p in Enum.GetValues<PantryPlant>())
        {
            double per = stands.GetValueOrDefault(p) / km;
            Console.WriteLine($"  {p}: {per:0.0} Bestände je Quadratkilometer");
            Assert.True(per is > 1 and < 90, $"{p}: {per:0.0} Bestände je Quadratkilometer");
        }
    }

    // ---------------- Wuchs ----------------

    [Test]
    public static void EveryPlantRunsThroughItsStages()
    {
        foreach (var plant in Enum.GetValues<PantryPlant>())
        {
            var s = PantryPlants.Enter(plant, 0, Month);
            var stages = new List<int> { 0 };
            for (int h = 0; h < 8 * Month; h += 2)
            {
                s = PantryPlants.Step(plant, s, 25, 2, Month);
                if (stages[^1] != s.Stage) stages.Add(s.Stage);
            }
            int ripe = plant == PantryPlant.Cane ? PantryPlants.CaneRipe : PantryPlants.Ripe;
            Assert.True(stages.Take(ripe + 1).SequenceEqual(Enumerable.Range(0, ripe + 1)), $"{plant}: {string.Join(" ", stages)}");
            if (plant == PantryPlant.Cane) Assert.Equal(ripe, s.Stage, "reifes Rohr bleibt stehen");
            else Assert.True(stages.Count(x => x == ripe) >= 2, $"{plant} trägt jedes Jahr mehrmals: {string.Join(" ", stages)}");
            // zu kühl steht alles still, Frost nimmt Blüten, Früchte und Halme
            var grown = PantryPlants.Enter(plant, plant == PantryPlant.Cane ? 3 : PantryPlants.Green, Month);
            Assert.Equal(grown, PantryPlants.Step(plant, grown, PantryPlants.GrowsFrom(plant) - 1, 2, Month), $"{plant}: zu kühl");
            Assert.Equal(plant == PantryPlant.Cane ? PantryPlants.CaneStubble : PantryPlants.Empty, PantryPlants.Step(plant, grown, PantryPlants.HurtsBelow(plant) - 1, 2, Month).Stage, $"{plant}: erfroren");
            for (int stage = 0; stage < 6; stage++)
                for (int up = 0; up < PantryPlants.Tallest(plant); up++)
                    if (PantryPlants.BlockAt(plant, new PlantState(stage, 0), up) is var b and not 0) Assert.Equal(plant, PantryIds.PlantOf(b)!.Value, $"{plant} {stage} {up}");
        }
    }

    [Test]
    public static void CherriesArePlantedGrowAndArePicked() => With(k =>
    {
        k.Server.AirTemperatureForTest = 24;
        var (ground, root) = Soil_(k);
        k.Use(ground, PantryIds.Cherries, 3);
        k.Until(() => k.Block(root) == PantryIds.Coffee && k.Has(PantryIds.Cherries) == 2, "eine Kirsche wird zum Keimling");
        k.Server.AdvancePantryPlantForTest(root, 2.4 * Month, 24);
        k.Until(() => k.Block(root) == PantryIds.CoffeeRipe, $"reif: {k.Server.PantryPlantForTest(root)}");
        k.Use(root);
        k.Until(() => k.Block(root) == PantryIds.Coffee + PantryPlants.Empty && k.Has(PantryIds.Cherries) + k.Server.LooseItemCount(PantryIds.Cherries) is > 0 and < 12, "gepflückt, der Strauch bleibt");
    });

    [Test]
    public static void CaneIsCutAndGrowsAgain() => With(k =>
    {
        k.Server.AirTemperatureForTest = 28;
        var (ground, root) = Soil_(k);
        k.Use(ground, PantryIds.CaneStalk, 2);
        k.Until(() => k.Block(root) == PantryIds.Cane, "ein Halm im Boden treibt");
        k.Server.AdvancePantryPlantForTest(root, 1.7 * Month, 28);
        k.Until(() => k.Block(root) == PantryIds.CaneStem && k.Block(root.Offset(0, 1, 0)) == PantryIds.CaneStem && k.Block(root.Offset(0, 2, 0)) == PantryIds.CanePlume, "drei Blöcke hoch mit Fahne");
        k.Use(root.Offset(0, 1, 0));
        k.Until(() => k.Block(root) == PantryIds.CaneStubble && k.Block(root.Offset(0, 1, 0)) == BlockIds.Air && k.Has(PantryIds.CaneStalk) + k.Server.LooseItemCount(PantryIds.CaneStalk) >= 4, "geschnitten bis auf die Stoppel");
        k.Server.AdvancePantryPlantForTest(root, 1.7 * Month, 28);
        k.Until(() => k.Block(root.Offset(0, 2, 0)) == PantryIds.CanePlume, "und wieder da");
    });

    [Test]
    public static void ACocoaTreeGrowsACrownAndFallsAsAWhole() => With(k =>
    {
        k.Server.AirTemperatureForTest = 28;
        var (ground, root) = Soil_(k);
        k.Use(ground, PantryIds.Pod, 1);
        k.Until(() => k.Block(root) == PantryIds.Cocoa, "Keimling");
        k.Server.AdvancePantryPlantForTest(root, 2.6 * Month, 28);
        var crown = PantryPlants.Crown(root, k.Server.Info.Seed).ToList();
        k.Until(() => k.Block(root) == PantryIds.CocoaRipe && k.Block(root.Offset(0, 3, 0)) == PantryIds.CocoaTrunk && crown.Count(p => k.Block(p) == PantryIds.CocoaLeaves) > crown.Count * 3 / 4, "Stamm mit reifen Schoten und Krone");
        k.Use(root.Offset(0, 1, 0));
        k.Until(() => k.Block(root.Offset(0, 1, 0)) == PantryIds.CocoaTrunk && k.Block(root) == PantryIds.CocoaRipe, "nur dieses Stammstück ist leer");
        k.Until(() => k.Has(PantryIds.Pod) + k.Server.LooseItemCount(PantryIds.Pod) is 1 or 2, "ein oder zwei Früchte");
        k.Hold(new ItemStack(ItemIds.FlintAxe, 1));
        k.Client.RequestBreak(root);
        k.Until(() => Enumerable.Range(0, 4).All(i => k.Block(root.Offset(0, i, 0)) == BlockIds.Air) && crown.All(p => k.Block(p) != PantryIds.CocoaLeaves), "gefällt samt Laub");
        k.Until(() => k.Has(ItemIds.Firewood) + k.Server.LooseItemCount(ItemIds.Firewood) >= PantryPlants.CocoaTrunks, "Brennholz");
    });

    [Test]
    public static void PlantedOnesAreSavedAndDigestTheTimeAway()
    {
        var k = new Kitchen();
        try
        {
            k.Server.AirTemperatureForTest = 26;
            var (ground, root) = Soil_(k);
            k.Use(ground, PantryIds.Cherries, 1);
            k.Until(() => k.Block(root) == PantryIds.Coffee, "gepflanzt");
            k.Server.AdvancePantryPlantForTest(root, 1.2 * Month, 26);
            var before = k.Server.PantryPlantForTest(root)!.Value;
            Assert.True(before.Touched && before.State.Stage == 2, $"angewachsen: {before}");
            k.Dispose();
            k = new Kitchen(k.Dir);
            k.Until(() => k.Server.PantryPlantForTest(root) is not null, "wieder da");
            var after = k.Server.PantryPlantForTest(root)!.Value;
            Assert.True(after.Plant == before.Plant && after.State.Stage == before.State.Stage && System.Math.Abs(after.State.Left - before.State.Left) < 3, $"{before} → {after}");
        }
        finally { k.Forget(); }
    }

    // ---------------- Zuckerrübe ----------------

    [Test]
    public static void SugarBeetIsACropLikeAnyOther()
    {
        var beet = Farming.SugarBeet;
        Assert.True(Farming.Crops.Contains(beet) && Farming.PlantedBy(PantryIds.BeetSeeds) == beet && beet.Produce == PantryIds.SugarBeet, "Samen, Pflanze, Rübe");
        for (int st = 0; st < beet.Stages; st++) Assert.Equal(beet, Farming.CropOf((ushort)(PantryIds.Beet + st))!, $"Stufe {st}");
        var rng = new Random(5);
        double got = Enumerable.Range(0, 2000).Average(_ => BlockDrops.Roll(beet.RipeStage, null, rng).Where(s => s.Id == PantryIds.SugarBeet).Sum(s => s.Count));
        Assert.True(got is > 4.6 and < 5.4, $"fünf Rüben, {got:0.0}");
        Assert.True(beet.ColdDamageBelow < 0, "verträgt leichten Frost");
    }

    private static (BlockPos Ground, BlockPos Root) Soil_(Kitchen k)
    {
        var ground = k.At(2, -1);
        k.Build((ground, BlockIds.Dirt));
        return (ground, ground.Offset(0, 1, 0));
    }

    private static void With(Action<Kitchen> what)
    {
        var k = new Kitchen();
        try { what(k); }
        finally { k.Forget(); }
    }
}
