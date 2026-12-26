using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wild frisst junge Feldfrüchte, wie in Vintage Story, und ein Zaun schützt das Beet.</summary>
public static class NibblingTests
{
    [Test]
    public static void OnlyYoungPlantsAreFood()
    {
        Assert.True(new[] { EntityKind.Hare, EntityKind.Deer, EntityKind.Goat, EntityKind.Pig, EntityKind.Sheep }.All(Nibbling.Eats), "Hase, Hirsch, Ziege, Schwein, Schaf");
        Assert.True(!new[] { EntityKind.Chicken, EntityKind.Cattle, EntityKind.Wolf, EntityKind.Bear }.Any(Nibbling.Eats), "Huhn, Rind, Wolf und Bär nicht");
        foreach (var crop in Farming.Crops)
        {
            int young = Nibbling.YoungStages(crop);
            Assert.True(young < crop.Stages, $"{crop.Name}: reif frisst keiner");
            Assert.True(Nibbling.IsFood(crop.FirstStage) == young > 0 && !Nibbling.IsFood(crop.RipeStage), crop.Name);
        }
        Assert.True(Nibbling.YoungStages(Farming.Carrot) == 2 && Nibbling.YoungStages(Farming.Rice) == 3 && Nibbling.YoungStages(Farming.Cassava) == 4, "Stufen");
        Assert.True(Nibbling.YoungStages(Farming.Onion) == 0 && Nibbling.YoungStages(Farming.Pineapple) == 0 && Nibbling.YoungStages(Farming.Pumpkin) == 0, "Zwiebel, Ananas, Kürbis nicht");
        Assert.True(!Nibbling.IsFood(BlockIds.Air) && !Nibbling.IsFood(BlockIds.Stone), "nichts als Feldfrüchte");
    }

    private static BlockPos Sow(BagServerTests.Game g, int dx, int dz, ushort plant)
    {
        var ground = g.Feet.Offset(dx, -1, dz);
        g.Server.SetBlocks((ground, Soil.Farmland(Soil.DefaultTier)), (ground.Offset(0, 1, 0), plant));
        g.Server.SetSoilNutrients(ground, new(50, 50, 50));
        g.Wait(() => g.Block(ground.Offset(0, 1, 0)) == plant, "gesät");
        return ground.Offset(0, 1, 0);
    }

    [Test]
    public static void GoatAndHareEatYoungPlantsButNotRipeOnesOrOnions()
    {
        using var g = new BagServerTests.Game();
        var young = Sow(g, 4, -2, BlockIds.Carrot0);
        var ripe = Sow(g, 4, 0, Farming.Carrot.RipeStage);
        var onion = Sow(g, 4, 2, BlockIds.Onion0);
        g.Server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, g.Feet.Offset(6, 0, 0).Center, generation: 5);
        g.Wait(() => g.Block(young) == BlockIds.Air, "die Ziege frisst die junge Möhre", 30000);
        g.Idle(1500);
        Assert.True(g.Block(ripe) == Farming.Carrot.RipeStage && g.Block(onion) == BlockIds.Onion0, "reife Möhre und Zwiebel bleiben");

        var flax = Sow(g, -4, 2, BlockIds.Flax0);
        g.Server.SpawnAnimalForTest(EntityKind.Hare, 0, g.Feet.Offset(-6, 0, 2).Center, generation: 5);
        g.Wait(() => g.Block(flax) == BlockIds.Air, "der Hase frisst den jungen Flachs", 30000);
    }

    [Test]
    public static void AFenceKeepsTheFieldSafe()
    {
        using var g = new BagServerTests.Game();
        var young = Sow(g, 4, 0, BlockIds.Carrot0);
        var fence = new List<(BlockPos, ushort)>();
        for (int dx = 3; dx <= 5; dx++)
        for (int dz = -1; dz <= 1; dz++)
            if (dx != 4 || dz != 0) fence.Add((g.Feet.Offset(dx, 0, dz), BlockIds.WattleFence));
        g.Server.SetBlocks([.. fence]);
        g.Wait(() => g.Block(g.Feet.Offset(5, 0, 0)) == BlockIds.WattleFence, "Zaun steht");
        g.Server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, g.Feet.Offset(6, 0, 3).Center, generation: 5);
        g.Idle(8000);
        Assert.Equal(BlockIds.Carrot0, g.Block(young), "hinter dem Zaun sicher");
        g.Server.SetBlocks([.. fence.Select(f => (f.Item1, BlockIds.Air))]);
        g.Wait(() => g.Block(young) == BlockIds.Air, "ohne Zaun gefressen", 30000);
    }
}
