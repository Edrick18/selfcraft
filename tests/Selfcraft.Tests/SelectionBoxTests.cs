using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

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
