using Selfcraft.Core.Audio;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fackelhalter: Modelle in vier Wandrichtungen, Fackel und Flamme je Zustand, Symbole und Gegenstände.</summary>
public static class TorchHolderModelTests
{
    [Test]
    public static void EveryHolderStaysInItsBoxAndTurnsWithTheWall()
    {
        foreach (var kind in TorchHolders.Kinds)
        foreach (var state in Enum.GetValues<HolderState>())
        {
            var north = Models.Block(TorchHolders.Make(kind, state, 0))!.SelectMany(Corners).ToList();
            for (int facing = 0; facing < 4; facing++)
            {
                ushort id = TorchHolders.Make(kind, state, facing);
                string name = $"{BlockRegistry.Get(id).Name}, Richtung {facing}";
                var corners = Models.Block(id)!.SelectMany(Corners).ToList();
                var (x0, y0, z0, x1, y1, z1) = BlockRegistry.Get(id).Box;
                foreach (var (x, y, z) in corners)
                    Assert.True(x >= x0 - 0.05f && x <= x1 + 0.05f && y >= y0 - 0.05f && y <= y1 + 0.05f && z >= z0 - 0.05f && z <= z1 + 0.05f,
                        $"{name}: Ecke ({x:0.00}, {y:0.00}, {z:0.00}) im Auswahlkasten");
                // gedreht wie die Wand: jede Ecke der Nordfassung kommt wieder vor (auch die der geneigten Teile)
                foreach (var (x, y, z) in north)
                {
                    var (tx, tz) = Anvils.Turn(facing, x, z);
                    Assert.True(corners.Any(c => MathF.Abs(c.X - tx) < 0.25f && MathF.Abs(c.Y - y) < 0.25f && MathF.Abs(c.Z - tz) < 0.25f),
                        $"{name}: Ecke ({tx:0.00}, {y:0.00}, {tz:0.00}) fehlt nach dem Drehen");
                }
            }
        }
    }

    [Test]
    public static void OnlyLitHoldersBurnAtTheTorchHead()
    {
        foreach (var kind in TorchHolders.Kinds)
        {
            int empty = Models.Block(TorchHolders.Make(kind, HolderState.Empty, 0))!.Count;
            for (int facing = 0; facing < 4; facing++)
            {
                ushort lit = TorchHolders.Make(kind, HolderState.Lit, facing), unlit = TorchHolders.Make(kind, HolderState.Unlit, facing);
                Assert.Equal(0, Flames.Of(TorchHolders.Make(kind, HolderState.Empty, facing)).Count, $"{kind.Name} leer: keine Flamme");
                Assert.Equal(0, Flames.Of(unlit).Count, $"{kind.Name} erloschen: keine Flamme");
                Assert.Equal(empty + Models.Torch(BlockIds.Torch).Count, Models.Block(lit)!.Count, $"{kind.Name}: mit der ganzen Fackel darin");
                Assert.Equal(empty + Models.Torch(BlockIds.TorchUnlit).Count, Models.Block(unlit)!.Count, $"{kind.Name}: erloschene Fackel");
                Assert.True(Models.Block(unlit)!.All(b => b.Tile != BlockRegistry.TileTorchEmber), $"{kind.Name}: erloschen ohne glühenden Kopf");

                var flame = Flames.Of(lit).Single();
                var bundle = Models.Block(lit)!.Where(b => b.Tile == BlockRegistry.TileTorchEmber).MaxBy(b => (b.X1 - b.X0) * (b.Y1 - b.Y0) * (b.Z1 - b.Z0));
                var top = Corners(bundle).OrderByDescending(c => c.Y).Take(4).ToList();
                Assert.True(MathF.Abs(flame.X - top.Average(c => c.X)) < 0.2f && MathF.Abs(flame.Z - top.Average(c => c.Z)) < 0.2f
                            && MathF.Abs(flame.Y - top.Average(c => c.Y)) < 0.2f, $"{kind.Name} {facing}: Flamme auf dem Fackelkopf");
                var (dx, dz) = Facings.Dir(facing);
                Assert.True((flame.X - 8) * dx + (flame.Z - 8) * dz > 1, $"{kind.Name} {facing}: an der Wandseite");
                Assert.Equal(Sound.None, Sounds.Spot(lit), $"{kind.Name}: still wie eine Fackel");
            }
        }
    }

    [Test]
    public static void EveryKindHasItsOwnShapeIconAndItem()
    {
        var shapes = new List<string>();
        var icons = new List<string>();
        foreach (var kind in TorchHolders.Kinds)
        {
            var boxes = Models.Block(kind.First)!;
            shapes.Add(string.Join(";", boxes.Select(b => $"{b.X0},{b.Y0},{b.Z0},{b.X1},{b.Y1},{b.Z1}")));
            int tile = BlockRegistry.Get(kind.First).ItemTile;
            Assert.True(tile == TorchHolders.IconTile(kind) && tile < BlockRegistry.TileCount, $"{kind.Name}: eigenes Bild");
            var rgba = TextureAtlas.BuildTileRgba(tile);
            int solid = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(solid > 60, $"{kind.Name}: Symbol ({solid} Punkte)");
            icons.Add(Convert.ToBase64String(rgba));

            var item = Models.Item(kind.First);
            Assert.True(item.VertexCount > 0, $"{kind.Name}: Gegenstand");
            Assert.True(item.Positions.All(p => MathF.Abs(p) <= 0.55f), $"{kind.Name}: Gegenstand etwa einen Block groß, um die Mitte");
        }
        Assert.Equal(TorchHolders.Kinds.Length, shapes.Distinct().Count(), "jede Art ihre eigene Form");
        Assert.Equal(TorchHolders.Kinds.Length, icons.Distinct().Count(), "jede Art ihr eigenes Symbol");
        Assert.True(BlockRegistry.Get(TorchHolders.Kinds[1].First).TileSide == TorchHolders.TileTin, "Zinn glänzt wie Zinn");
    }

    /// <summary>Die acht Ecken eines Quaders nach seinen Drehungen (erst X, dann Y, dann Z), in Pixeln.</summary>
    private static IEnumerable<(float X, float Y, float Z)> Corners(ModelBox b)
    {
        for (int i = 0; i < 8; i++)
        {
            float x = ((i & 1) == 0 ? b.X0 : b.X1) - b.Ox, y = ((i & 2) == 0 ? b.Y0 : b.Y1) - b.Oy, z = ((i & 4) == 0 ? b.Z0 : b.Z1) - b.Oz;
            float a = b.RotX * MathF.PI / 180;
            (y, z) = (y * MathF.Cos(a) - z * MathF.Sin(a), y * MathF.Sin(a) + z * MathF.Cos(a));
            a = b.RotY * MathF.PI / 180;
            (x, z) = (x * MathF.Cos(a) + z * MathF.Sin(a), -x * MathF.Sin(a) + z * MathF.Cos(a));
            a = b.RotZ * MathF.PI / 180;
            (x, y) = (x * MathF.Cos(a) - y * MathF.Sin(a), x * MathF.Sin(a) + y * MathF.Cos(a));
            yield return (x + b.Ox, y + b.Oy, z + b.Oz);
        }
    }
}
