using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Sprengen: Rezepte, die drei Bomben, Kettenzündung, was mitgeht und was stehen bleibt und was brennende Lunten beim Speichern tun.</summary>
public static class BlastingTests
{
    /// <summary>Ein Würfel aus Stein (Kantenlänge 9), östlich der Spieler, die Bombe in der Mitte.</summary>
    private static BlockPos Rock(HuntTests.Field f, out BlockPos bomb)
    {
        var center = f.Feet.Offset(10, 4, 0);
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++)
        for (int y = -4; y <= 4; y++)
        for (int z = -4; z <= 4; z++)
            blocks.Add((center.Offset(x, y, z), BlockIds.Stone));
        bomb = center;
        f.Server.SetBlocks([.. blocks]);
        return center;
    }

    private static void Put(HuntTests.Field f, params (BlockPos, ushort)[] blocks)
    {
        f.Server.SetBlocks(blocks);
        Assert.Eventually(() => blocks.All(b => f.A.World.GetBlock(b.Item1) == b.Item2), f.Pump, "gesetzt");
    }

    private static void Boom(HuntTests.Field f, BlockPos at)
    {
        f.Server.LightBombForTest(at, 0.4);
        Assert.Eventually(() => f.A.World.GetBlock(at) == BlockIds.Air && f.Server.BurningFusesForTest == 0, f.Pump, "geknallt");
    }

    [Test]
    public static void RecipesAndStacks()
    {
        foreach (var kind in Bombs.All)
        {
            var recipes = Recipes.All.Where(r => r.Output.Id == Bombs.Block(kind)).ToList();
            Assert.Equal(kind == BombKind.Scrap ? 2 : 1, recipes.Count, $"{kind}: die Splitterbombe geht mit Nägeln oder mit Metallschrott");
            Assert.True(recipes.All(r => r.Output.Count == 8), "acht Bomben je Rezept");
        }
        Assert.Equal(6, Recipes.All.Single(r => r.Output.Id == Bombs.Powder).Output.Count, "sechs Pulver");
        Assert.True(Recipes.All.Any(r => r.Output.Id == Bombs.Block(BombKind.Stone) && r.Inputs.Contains(Bombs.IronOxide)), "die Gesteinsbombe braucht Eisenoxid");
        Assert.True(!ItemCatalog.Listed.Any(i => Bombs.IsLit(i.Id)), "brennende Bomben stehen nicht im Nachschlagewerk");
    }

    [Test]
    public static void OreBombTakesOreButSparesTheRockAndWhatStandsFurtherOut() => HuntTests.Run(f =>
    {
        var bomb = Rock(f, out var at);
        var ore = bomb.Offset(3, 0, 0);
        var chest = bomb.Offset(0, 2, 0);
        Put(f, (at, Bombs.Block(BombKind.Ore)), (at.Offset(0, -1, 0), BlockIds.Stone), (ore, BlockIds.IronOre), (chest, BlockIds.Chest));
        f.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Stick, 7));
        Boom(f, at);
        Assert.Equal(BlockIds.Air, f.Server.BlockForTest(ore), "das Erz ist raus");
        Assert.Equal(BlockIds.Stone, f.Server.BlockForTest(bomb.Offset(-3, 0, 0)), "der Fels weiter draußen bleibt");
        Assert.Equal(BlockIds.Chest, f.Server.BlockForTest(chest), "die Truhe steht");
        Assert.Equal(7, f.Server.ContainerSlotsForTest(chest)[0].Count, "mit Inhalt");
    });

    /// <summary>Was insgesamt da ist: im Gepäck und am Boden.</summary>
    private static int Total(HuntTests.Field f, ushort item) =>
        f.Count(item) + f.Server.LyingForTest().Where(s => s.Item.Id == item).Sum(s => s.Item.Count);

    /// <summary>Wie in Vintage Story: Behälter, Türen und Betten gehen mit, der Inhalt fällt heraus. Nichts fehlt, nichts gibt es zweimal.</summary>
    [Test]
    public static void StoneBombTakesChestsDoorsAndBedsAndNothingIsDoubled() => HuntTests.Run(f =>
    {
        var bomb = Rock(f, out var at);
        var chest = bomb.Offset(0, 2, 0);
        var large = bomb.Offset(-2, 0, 0);
        var right = Stowage.OtherHalf(large, Stowage.LargeBlock(0, false));
        var door = bomb.Offset(2, 0, 0);
        var spot = Sleeping.Spots.First(s => s is { SetsSpawn: true, HeadFirst: not 0, Upper: false, OtherLevel: 0 });
        var foot = bomb.Offset(0, -1, 2);
        var head = Sleeping.Partner(foot, Facings.Make(spot.First, 0))!.Value;
        Put(f, (at, Bombs.Block(BombKind.Stone)), (chest, BlockIds.Chest), (large, Stowage.LargeBlock(0, false)), (right, Stowage.LargeBlock(0, true)),
            (door, Doors.Make(BlockIds.WoodDoor, 0, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, false, true)),
            (foot, Facings.Make(spot.First, 0)), (head.Pos, head.Id));
        f.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Stick, 7));
        f.Server.PutInContainerForTest(large, 30, new ItemStack(ItemIds.Feather, 5));
        Boom(f, at);
        foreach (var p in new[] { chest, large, right, door, door.Offset(0, 1, 0), foot, head.Pos })
            Assert.Equal(BlockIds.Air, f.Server.BlockForTest(p), $"weg bei {p}");
        Assert.Equal(7, Total(f, ItemIds.Stick), "Inhalt der Truhe");
        Assert.Equal(5, Total(f, ItemIds.Feather), "Inhalt der großen Truhe");
        Assert.Equal(1, Total(f, BlockIds.Chest), "die Truhe");
        Assert.Equal(1, Total(f, Stowage.LargeChest), "die große Truhe, nur einmal");
        Assert.Equal(1, Total(f, BlockIds.WoodDoor), "die Tür, nur einmal");
        Assert.Equal(1, Total(f, spot.First), "das Bett, nur einmal");
    });

    [Test]
    public static void ManyBombsAllGoOffEvenBeyondTheLimitPerTick() => HuntTests.Run(f =>
    {
        Rock(f, out var at);
        var bombs = Enumerable.Range(-3, 7).Select(x => at.Offset(x, 0, 0)).ToArray();
        Put(f, [.. bombs.Select(p => (p, Bombs.Block(BombKind.Stone)))]);
        foreach (var p in bombs) f.Server.LightBombForTest(p, 0.5);
        Assert.Eventually(() => f.Server.BurningFusesForTest == 0 && bombs.All(p => f.Server.BlockForTest(p) == BlockIds.Air), f.Pump, "alle sieben geknallt");
    });

    [Test]
    public static void StoneBombClearsTheRock() => HuntTests.Run(f =>
    {
        var bomb = Rock(f, out var at);
        var planks = bomb.Offset(0, 0, 2);
        Put(f, (at, Bombs.Block(BombKind.Stone)), (planks, BlockIds.Planks));
        Boom(f, at);
        foreach (var p in new[] { bomb.Offset(3, 0, 0), bomb.Offset(-2, 1, 0), bomb.Offset(0, -3, 0) })
            Assert.Equal(BlockIds.Air, f.Server.BlockForTest(p), $"weg bei {p}");
        Assert.Equal(BlockIds.Stone, f.Server.BlockForTest(bomb.Offset(4, 4, 4)), "die Ecke steht noch");
        Assert.True(f.Server.LyingForTest().Any(s => s.Item.Id == BlockIds.Planks) || f.Count(BlockIds.Planks) > 0, "Gebautes fällt immer als Ganzes");
    });

    [Test]
    public static void BombsLightEachOtherAndScrapOnlyHurts() => HuntTests.Run(f =>
    {
        Rock(f, out var at);
        var second = at.Offset(2, 0, 0);
        Put(f, (at, Bombs.Block(BombKind.Stone)), (second, Bombs.Block(BombKind.Ore)));
        Boom(f, at);
        Assert.Eventually(() => f.A.World.GetBlock(second) == BlockIds.Air && f.Server.BurningFusesForTest == 0, f.Pump, "die zweite geht mit hoch");

        // Schrottbombe: Blöcke bleiben, die Spielerin nicht heil
        var near = f.Feet.Offset(5, 0, 0);
        var wall = f.Feet.Offset(5, 0, 3);
        Put(f, (near, Bombs.Block(BombKind.Scrap)), (wall, BlockIds.Stone));
        float before = f.Server.HealthForTest("Anna");
        Boom(f, near);
        Assert.Equal(BlockIds.Stone, f.Server.BlockForTest(wall), "Schrott reißt keine Blöcke heraus");
        Assert.Eventually(() => f.Server.HealthForTest("Anna") < before, f.Pump, "Splitter treffen");
    });

    [Test]
    public static void WaterAndUnbreakableStay() => HuntTests.Run(f =>
    {
        Rock(f, out var at);
        var water = at.Offset(2, 0, 0);
        var bedrock = at.Offset(-2, 0, 0);
        Put(f, (at, Bombs.Block(BombKind.Stone)), (water, BlockIds.Water), (bedrock, BlockIds.Bedrock));
        Boom(f, at);
        Assert.True(BlockRegistry.IsLiquid(f.Server.BlockForTest(water)), "Wasser bleibt");
        Assert.Equal(BlockIds.Bedrock, f.Server.BlockForTest(bedrock), "Grundgestein bleibt");
    });

    [Test]
    public static void BurningFusesSurviveARestart()
    {
        string dir;
        BlockPos at;
        using (var g = new BoatServerTests.Game(dir: null, keep: true))
        {
            dir = g.Dir;
            at = g.Feet.Offset(6, 0, 1);
            g.Server.SetBlocks((at, Bombs.Block(BombKind.Stone)), (at.Offset(0, -1, 0), BlockIds.Stone));
            g.Until(() => g.A.World.GetBlock(at) == Bombs.Block(BombKind.Stone), "steht");
            g.Server.LightBombForTest(at, 60);
            g.Until(() => g.A.World.GetBlock(at) == Bombs.Lit(BombKind.Stone), "brennt");
        }
        using var again = new BoatServerTests.Game(dir: dir, keep: false);
        Assert.Equal(1, again.Server.BurningFusesForTest, "die Lunte brennt weiter");
        Assert.Equal(Bombs.Lit(BombKind.Stone), again.Server.BlockForTest(at), "die Bombe steht noch");
    }
}
