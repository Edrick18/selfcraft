using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using System.Linq;

namespace Selfcraft.Tests;

/// <summary>Trefferkästen wie in Vintage Story: flache und schmale Dinge sind auch beim Zielen flach und schmal.</summary>
public static class SelectionBoxTests
{
    private sealed class One(ushort id) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => x == 0 && y == 0 && z == 0 ? id : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static RayHit? Down(ushort id, double x, double z, bool fit = true) =>
        VoxelRaycast.Cast(new One(id), new Vec3d(x, 2.5, z), new Vec3d(0, -1, 0), 5, VoxelRaycast.IsSelectable, fit);

    [Test]
    public static void RayHitsTheThingNotTheCube()
    {
        Assert.True(Down(BlockIds.CastingMold, 0.5, 0.5) is { } mold && System.Math.Abs(mold.Distance - (2.5 - 3 / 16.0)) < 1e-9 && mold.NormalY == 1, "Form ist flach");
        Assert.True(Down(BlockIds.LooseStones, 0.5, 0.5) is { Distance: > 2 }, "lose Steine sind flach");
        Assert.True(Down(BlockIds.Torch, 0.1, 0.1) is null, "neben der Fackel geht der Blick vorbei");
        Assert.True(Down(BlockIds.Torch, 0.5, 0.5) is not null, "die Fackel trifft man");
        Assert.True(Down(BlockIds.Torch, 0.1, 0.1, fit: false) is not null, "ohne Kästen bleibt es der Würfel");
        Assert.True(Down(BlockIds.Granite, 0.5, 0.5) is { Distance: 1.5 }, "Fels bleibt voll");
        Assert.True(Down(BlockIds.Flower0, 0.05, 0.05) is null && Down(BlockIds.Flower0, 0.5, 0.5) is not null, "an der Blume vorbei");
    }

    private static GateBox? BoxOf(ushort id) =>
        SelectionBoxes.Of(new One(id), new BlockPos(0, 0, 0), id) is { } boxes ? SelectionBoxes.Around(boxes) : null;

    [Test]
    public static void GrowingThingsAreAsLowAndNarrowAsInVintageStory()
    {
        void Is(ushort id, int x0, int z0, int x1, int y1, int z1) => Assert.True(BoxOf(id) is { } b && (b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1) == (x0, 0, z0, x1, y1, z1),
            $"{BlockRegistry.Get(id).Key}: {BoxOf(id)} statt {x0},0,{z0} bis {x1},{y1},{z1}");
        foreach (var crop in Selfcraft.Core.Items.Farming.Crops)
            for (int id = crop.FirstStage; id <= crop.RipeStage; id++)
                Assert.True(BoxOf((ushort)id) is { Y1: > 0 } b && b.X1 - b.X0 < 16, $"{BlockRegistry.Get((ushort)id).Key} ist kein voller Block");
        Is(BlockIds.Rye0 + 3, 1, 1, 15, 4, 15);
        Is(BlockIds.Amaranth0 + 1, 2, 2, 14, 10, 14);
        Is(BlockIds.DeadCrop, 1, 1, 15, 4, 15);
        Is(BlockIds.Fern, 2, 2, 14, 4, 14);
        Is(BlockIds.PumpkinVine0 + 2, 2, 2, 14, 4, 14);
        Is(BlockIds.Sapling, 5, 5, 11, 8, 11);
        Is(BlockIds.TreeSeedling, 5, 5, 11, 8, 11);
        Is(TreeSeeds.SaplingOf(TreeKind.Birch), 5, 5, 11, 8, 11);
        Is(BlockIds.Flower0, 2, 2, 14, 4, 14);
        Is(BlockIds.Flower0 + 1, 2, 2, 14, 12, 14);
        Is(BlockIds.Mushroom0, 2, 2, 14, 4, 14);
        Is(BlockIds.Vine, 2, 2, 14, 16, 14);
        Is(BlockIds.GreenBamboo, 2, 2, 14, 16, 14);
        for (ushort id = BlockIds.Cattail; id < BlockIds.Cattail + 4; id++) Assert.True(BoxOf(id) is null, "Rohrkolben und Schilf: der ganze Block");
        Assert.True(BoxOf(BlockIds.TallGrass) is null, "hohes Gras: der ganze Block");
        Is(BlockIds.TallGrassCut, 0, 0, 16, 4, 16);
        Is(BlockIds.CattailCut, 2, 2, 14, 6, 14);
        Is(BlockIds.CattailCutInWater, 2, 2, 14, 6, 14);
        ushort trunk = Mushrooms.All.First(m => m.OnTrunk).Id;
        for (int side = 0; side < 4; side++)
        {
            var (dx, dz) = Facings.Dir(side);
            var b = BoxOf((ushort)(trunk + side))!.Value;
            Assert.True((dx > 0 ? b.X1 == 16 && b.X0 == 10 : dx < 0 ? b.X0 == 0 && b.X1 == 6 : dz > 0 ? b.Z1 == 16 && b.Z0 == 10 : b.Z0 == 0 && b.Z1 == 6), $"Baumpilz am Stamm, Seite {side}: {b}");
        }
        Assert.True(Down(BlockIds.Sapling, 0.1, 0.1) is null && Down(BlockIds.Rye0, 0.5, 0.5) is { Distance: > 2 }, "man zielt über Saat und am Setzling vorbei");
    }

    [Test]
    public static void ThinFurnitureAndPanesLetTheAimPass()
    {
        // Blick längs +Z vor der Wand im Norden (−Z): Scheibe, Regal, Werkzeugwand und Schrank füllen nur einen Teil der Tiefe
        RayHit? Along(ushort id, double x) => VoxelRaycast.Cast(new One(id), new Vec3d(x, 0.5, 2.5), new Vec3d(0, 0, -1), 5, VoxelRaycast.IsSelectable, fit: true);
        double Front(ushort id) => 2.5 - Along(id, 0.5)!.Value.Distance;
        Assert.True(System.Math.Abs(Front(Glazing.Pane) - 9 / 16.0) < 1e-6, "Glasscheibe zwei Pixel dick in der Mitte");
        Assert.True(Front(Shelves.ToolWall) < 0.25 && Front(Shelves.Board) <= 0.5 && Front(Shelves.Cupboard) <= 0.75, "Werkzeugwand, Regal und Schrank flach an der Wand");
    }

    [Test]
    public static void EveryBoxStaysInsideItsBlockAndCanBeHit()
    {
        var bad = new List<string>();
        for (int id = 1; id <= ushort.MaxValue; id++)
        {
            var def = BlockRegistry.Get((ushort)id);
            if (def.Id != id || !VoxelRaycast.IsSelectable((ushort)id)) continue;
            if (SelectionBoxes.Of(new One((ushort)id), new BlockPos(0, 0, 0), (ushort)id) is not { } boxes) continue;
            if (boxes.Count == 0 || boxes.Any(b => b.X1 <= b.X0 || b.Y1 <= b.Y0 || b.Z1 <= b.Z0 || b.X1 > 16 || b.Z1 > 16)) bad.Add(def.Key);
        }
        Assert.True(bad.Count == 0, "kaputte Kästen: " + string.Join(", ", bad.Take(10)));
    }
}
