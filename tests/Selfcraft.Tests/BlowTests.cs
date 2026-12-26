using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ein Schlag mit einer Waffe geht durch Gras und alles ohne festen Körper (<see cref="Blows"/>).</summary>
public static class BlowTests
{
    private sealed class Row(ushort between) : IBlockAccess
    {
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort GetBlock(int x, int y, int z) => y == 1 && x == 0 && z is >= 1 and <= 2 ? between : z >= 5 || y <= 0 ? BlockIds.Stone : BlockIds.Air;
    }

    [Test]
    public static void WeaponsPassThroughPlantsAndHandsDoNot()
    {
        foreach (ushort held in new[] { ItemIds.FlintSpear, ItemIds.WoodClub, ItemIds.StoneClub })
            Assert.True(Blows.Pass(held), $"{ItemRegistry.Get(held).Name} schlägt durch");
        foreach (ushort held in new ushort[] { BlockIds.Air, ItemIds.FlintSickle, ItemIds.BoneSickle, ItemIds.Scythe0, BlockIds.Planks, ItemIds.Stick })
            Assert.True(!Blows.Pass(held), $"{(held == 0 ? "leere Hand" : ItemRegistry.Get(held).Name)} meint die Pflanze");
        foreach (var d in ItemRegistry.All)
            if (d.Tool is { Kind: ToolKind.Sword or ToolKind.Spear }) Assert.True(Blows.Pass(d.Id), $"{d.Name} schlägt durch");
    }

    [Test]
    public static void OnlyBodiesAndThingsToClickStopABlow()
    {
        foreach (ushort id in new[] { BlockIds.TallGrass, BlockIds.TallGrassCut, BlockIds.Fern, BlockIds.SnowLayer, BlockIds.Reed, BlockIds.BerryBush, BlockIds.BerryBushRipe, BlockIds.Air, BlockIds.Water })
            Assert.True(!Blows.Stops(id), $"{BlockRegistry.Get(id).Name} hält nichts auf");
        foreach (ushort id in new[] { BlockIds.Stone, Gates.FenceGate(0, true), BlockIds.WoodDoor, BlockIds.WattleFence, BlockIds.Chest, BlockIds.Vessel, BlockIds.Axle, BlockIds.WorkSpot })
            Assert.True(Blows.Stops(id), $"{BlockRegistry.Get(id).Name} hält auf");
        foreach (var d in BlockRegistry.All)
            if (d.Solid && VoxelRaycast.IsSelectable(d.Id)) Assert.True(Blows.Stops(d.Id), $"{d.Name} ist fest und hält auf");
    }

    [Test]
    public static void TheRayGoesThroughGrassUpToTheWall()
    {
        var eye = new Vec3d(0.5, 1.5, 0.1);
        var ahead = new Vec3d(0, 0, 1);
        Assert.Equal(1, VoxelRaycast.Cast(new Row(BlockIds.TallGrass), eye, ahead, 8, VoxelRaycast.IsSelectable)!.Value.Block.Z, "der Blick trifft das Gras");
        Assert.Equal(5, VoxelRaycast.Cast(new Row(BlockIds.TallGrass), eye, ahead, 8, Blows.Stops)!.Value.Block.Z, "der Schlag erst die Mauer");
        Assert.True(VoxelRaycast.Cast(new Row(BlockIds.TallGrass), eye, ahead, 3, Blows.Stops) is null, "bis zum Tier davor ist der Weg frei");
        Assert.Equal(1, VoxelRaycast.Cast(new Row(BlockIds.Stone), eye, ahead, 8, Blows.Stops)!.Value.Block.Z, "eine Mauer hält ihn auf");
    }

    /// <summary>Beerensträucher und Stecklinge schaut man an und pflückt sie, der Hieb geht hindurch, und niemand stößt sich an ihnen.</summary>
    [Test]
    public static void ABlowGoesThroughEveryBerryBush()
    {
        var eye = new Vec3d(0.5, 1.5, 0.1);
        var ahead = new Vec3d(0, 0, 1);
        int bushes = 0;
        foreach (var kind in BerryBushes.Kinds)
        foreach (var stage in Enum.GetValues<BushStage>())
        foreach (var health in Enum.GetValues<BushHealth>())
        {
            ushort id = BerryBushes.BlockOf(kind, stage, health);
            string name = $"{kind.Name}, {stage}, {health}";
            Assert.Equal(1, VoxelRaycast.Cast(new Row(id), eye, ahead, 8, VoxelRaycast.IsSelectable)!.Value.Block.Z, $"{name}: der Blick trifft den Strauch");
            Assert.Equal(5, VoxelRaycast.Cast(new Row(id), eye, ahead, 8, Blows.Stops)!.Value.Block.Z, $"{name}: der Schlag erst die Mauer");
            Assert.True(VoxelRaycast.Cast(new Row(id), eye, ahead, 3, Blows.Stops) is null, $"{name}: bis zum Tier davor ist der Weg frei");
            Assert.True(!Bulk.Has(id), $"{name}: kein Körper");
            bushes++;
        }
        Assert.True(bushes >= 160, $"nur {bushes} Sträucher geprüft");
    }
}
