using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Fackel als Modell: drei Zustände, Flamme am Bündel, Umriss, Gegenstand und Symbole.</summary>
public static class TorchModelTests
{
    [Test]
    public static void EveryStateLooksDifferentAndOnlyTheLitOneBurns()
    {
        ushort[] states = [BlockIds.Torch, BlockIds.TorchUnlit, BlockIds.TorchBurnedOut];
        var shapes = states.Select(id => string.Join(";", Models.Torch(id).Select(b => $"{b.Y0},{b.Y1},{b.Tile}"))).ToList();
        Assert.Equal(3, shapes.Distinct().Count(), "brennend, unangezündet und abgebrannt sehen verschieden aus");
        foreach (var state in states)
        {
            bool lit = state == BlockIds.Torch;
            Assert.Equal(lit, Models.Torch(state).Any(b => Models.TileGlows(b.Tile)), "nur die brennende glüht");
            Assert.Equal(lit ? 1 : 0, Flames.Of(state).Count, "nur die brennende hat eine Flamme");
            for (int facing = 0; facing < 4; facing++)
            {
                ushort wall = Lamps.WallTorch(state, facing);
                Assert.Equal(Models.Torch(state).Count, Models.Torch(wall).Count, "an der Wand dieselbe Fackel");
                Assert.Equal(lit ? 1 : 0, Flames.Of(wall).Count, "Flamme an der Wand");
            }
        }
        for (int facing = 0; facing < 4; facing++)
        {
            var flame = Flames.Of(Lamps.WallTorch(BlockIds.Torch, facing)).Single();
            var (x0, y0, z0, x1, y1, z1) = Lamps.WallTorchBox(facing);
            Assert.True(flame.X >= x0 && flame.X <= x1 && flame.Y >= y0 && flame.Y <= y1 && flame.Z >= z0 && flame.Z <= z1, $"{facing}: Flamme im Umriss");
        }
    }

    [Test]
    public static void TheTorchItemIsAModelWithItsOwnIcons()
    {
        var icons = new List<string>();
        foreach (var id in new[] { BlockIds.Torch, BlockIds.TorchUnlit })
        {
            Assert.Equal(ItemLook.Model, Models.LookOf(id), "in der Hand als Modell");
            Assert.True(Models.Item(id).VertexCount > 24 * 6, "Stiel, Bündel und Schnur");
            var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.Get(id).ItemTile);
            int solid = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(solid > 60, $"Symbol ({solid} Punkte)");
            icons.Add(Convert.ToBase64String(rgba));
        }
        Assert.Equal(2, icons.Distinct().Count(), "die brennende sieht man auch im Symbol");

        // gesetzt (auch an der Wand) zeigt die Zielanzeige dasselbe Bild wie der Gegenstand
        for (int facing = 0; facing < 4; facing++)
        {
            Assert.Equal(BlockRegistry.TileTorchIcon, BlockRegistry.Get(Lamps.WallTorch(BlockIds.Torch, facing)).ItemTile, "Wand, brennend");
            Assert.Equal(BlockRegistry.TileTorchUnlitIcon, BlockRegistry.Get(Lamps.WallTorch(BlockIds.TorchUnlit, facing)).ItemTile, "Wand, unangezündet");
            Assert.Equal(BlockRegistry.TileTorchBurnedIcon, BlockRegistry.Get(Lamps.WallTorch(BlockIds.TorchBurnedOut, facing)).ItemTile, "Wand, abgebrannt");
        }
        Assert.Equal(BlockRegistry.TileTorchBurnedIcon, BlockRegistry.Get(BlockIds.TorchBurnedOut).ItemTile, "stehend, abgebrannt");
    }
}
