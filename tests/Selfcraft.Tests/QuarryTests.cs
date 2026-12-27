using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fels zerfällt beim Abbauen in Brocken (Vintage Story), im Schleichen bleibt der Block ganz; Esse und Bruchstein.</summary>
public static class QuarryTests
{
    private static ushort Pickaxe => Metals.CastResult(MoldShape.Pickaxe, Metal.Copper);

    [Test]
    public static void RockCrumblesIntoTwoOrThreeChunks()
    {
        var rng = new Random(5);
        var seen = new HashSet<int>();
        ushort erratic = (ushort)Rocks.Erratic0;
        foreach (ushort block in new[] { BlockIds.Granite, BlockIds.Limestone, Rocks.Gneiss, erratic })
            for (int i = 0; i < 40; i++)
            {
                var drops = BlockDrops.Roll(block, ItemRegistry.Tool(Pickaxe), rng);
                Assert.True(drops is [{ Id: ItemIds.StoneChunk }], $"{BlockRegistry.Get(block).Name} gibt Brocken");
                seen.Add(drops[0].Count);
            }
        Assert.True(seen.SetEquals([2, 3]), "2 oder 3 Brocken: " + string.Join(",", seen));
        Assert.True(BlockDrops.RockOf(erratic) == Rocks.Gneiss, "ein Findling gibt im Schleichen sein Gestein");
        Assert.True(BlockDrops.RockOf(BlockIds.Sand) == 0, "Sand ist kein Fels");
    }

    [Test]
    public static void SneakingBreaksTheRockOutWhole()
    {
        using var rig = new LampTests.Rig();
        var at = rig.At(2);
        rig.Build((at, BlockIds.Granite));
        rig.Hold(Pickaxe, 1);

        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "abgebaut");
        int chunks = rig.Settled(ItemIds.StoneChunk);
        Assert.True(chunks is 2 or 3, "Brocken: " + chunks);
        Assert.True(rig.Total(BlockIds.Granite) == 0, "kein ganzer Block ohne Schleichen");

        rig.Build((at, BlockIds.Granite));
        rig.Client.SendMove(new Selfcraft.Core.Math.Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), 0, 0, sneak: true);
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.True(rig.Settled(BlockIds.Granite) == 1, "im Schleichen der ganze Block");
        Assert.True(rig.Total(ItemIds.StoneChunk) == chunks, "und keine Brocken dazu");
    }

    [Test]
    public static void ForgeFromWallOrRockAndWallFromChunksAndClay()
    {
        foreach (ushort stone in new[] { BlockIds.DryStoneWall, BlockIds.Granite, Rocks.Marble })
        {
            var grid = new ItemStack[Recipes.GridSize];
            foreach (int slot in new[] { 0, 2, 3, 5, 6, 7, 8 }) grid[slot] = new ItemStack(stone, 1);
            Assert.True(Recipes.Match(grid)?.Output.Id == BlockIds.Forge, "Esse aus 7 × " + BlockRegistry.Get(stone).Name);
        }
        var wall = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < wall.Length; i++) wall[i] = new ItemStack(i == 4 ? ItemIds.ClayBall : ItemIds.StoneChunk, 1);
        var made = Recipes.Match(wall);
        Assert.True(made?.Output is { Id: BlockIds.DryStoneWall, Count: 2 }, "2 Bruchstein aus 8 Brocken und Ton");
    }
}
