using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lose Funde am Boden: kleine Haufen, die aufliegen, im Block bleiben und je Stelle anders aussehen.</summary>
public static class LooseFindTests
{
    [Test]
    public static void LooseFindsLieOnTheGroundAndDiffer()
    {
        foreach (ushort id in new[] { BlockIds.LooseStones, BlockIds.LooseFlint, BlockIds.LooseCopper, BlockIds.LooseTin, BlockIds.LooseIron, BlockIds.LooseSticks }.Concat(Rocks.All.Skip(1).Select(Rocks.LooseOf)))
        {
            string name = BlockRegistry.Get(id).Name;
            var shapes = new HashSet<string>();
            for (int variant = 0; variant < Models.LooseVariants; variant++)
            {
                var boxes = Models.Loose(id, variant);
                Assert.True(boxes.Count >= 4, $"{name} {variant}: mehrere Stücke ({boxes.Count})");
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(boxes);
                Assert.True(x0 > -0.15f && z0 > -0.15f && x1 < 1.15f && z1 < 1.15f, $"{name} {variant}: bleibt auf seinem Feld ({x0:0.00} bis {x1:0.00}, {z0:0.00} bis {z1:0.00})");
                Assert.True(y0 is < 0.02f and > -0.2f && y1 < 0.4f, $"{name} {variant}: liegt flach auf dem Boden ({y0:0.00} bis {y1:0.00})");
                // jedes Stück berührt den Boden, nichts schwebt (Stöcke liegen übereinander)
                if (id != BlockIds.LooseSticks)
                    foreach (var box in boxes)
                        Assert.True(Models.Bounds([box]).Y0 < 0.03f, $"{name} {variant}: ein Stück schwebt");
                shapes.Add(string.Join("|", boxes.Select(b => $"{b.X0:0.0},{b.Z0:0.0},{b.RotY:0}")));
            }
            Assert.Equal(Models.LooseVariants, shapes.Count, name + ": jeder Haufen anders");
        }
    }

    private static readonly ushort[] OreLumps =
    [
        BlockIds.LooseCopper, Minerals.LooseMalachite, BlockIds.LooseTin, BlockIds.LooseIron, Minerals.LooseLimonite, Minerals.LooseMagnetite,
        Minerals.LooseLignite, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LoosePyrite, Minerals.LooseCerussite,
    ];

    /// <summary>Jeder Erzbrocken hebt sich von Gras, Sand und Erde ab und von jedem anderen Erz, und er ist größer als ein loser Feuerstein.</summary>
    [Test]
    public static void OreLumpsStandOutAndDiffer()
    {
        static double Apart((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) =>
            System.Math.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));
        static double Width(ushort id) => Enumerable.Range(0, Models.LooseVariants).SelectMany(v => Models.Loose(id, v)).Average(b => (b.X1 - b.X0) * (b.Z1 - b.Z0));
        int[] ground = [BlockRegistry.Get(Soil.Grass(Soil.DefaultTier)).TileTop, BlockRegistry.TileSand, BlockRegistry.TileDirt];
        var colors = OreLumps.Select(id => TextureAtlas.AverageColor(Models.Loose(id, 0)[0].Tile)).ToArray();
        for (int i = 0; i < OreLumps.Length; i++)
        {
            string name = BlockRegistry.Get(OreLumps[i]).Name;
            foreach (int tile in ground)
                Assert.True(Apart(colors[i], TextureAtlas.AverageColor(tile)) >= 40, $"{name}: hebt sich vom Boden ab (Kachel {tile}: {Apart(colors[i], TextureAtlas.AverageColor(tile)):0})");
            for (int k = 0; k < i; k++)
                Assert.True(Apart(colors[i], colors[k]) >= 25, $"{name} und {BlockRegistry.Get(OreLumps[k]).Name}: verschieden ({Apart(colors[i], colors[k]):0})");
            Assert.True(Width(OreLumps[i]) > 1.5 * Width(BlockIds.LooseFlint), $"{name}: deutlich größer als Feuerstein");
        }
    }

    /// <summary>
    /// Kupfer liegt so dicht, dass man welches findet, und in Fundstellen von etwa zehn Stück (Vorgabe vom 26.12.2026, etwa das Dreifache von
    /// vorher; Vintage Story hat nach Schätzung 300 bis 1500 Stück je Quadratkilometer).
    /// </summary>
    [Test]
    public static void CopperLiesInPatchesEnoughPerArea()
    {
        const int side = 20; // Säulen je Kante: 640 Blöcke
        long[] seeds = [4711, 12345, 777, 20261224];
        int copper = 0, nests = 0, atNests = 0;
        Parallel.ForEach(seeds, seed =>
        {
            var gen = new TerrainGenerator(seed);
            int first = (WorldConstants.DefaultWorldSize / 2 >> 5) - side / 2, x0 = first * 32, x1 = x0 + side * 32 - 1;
            var found = new List<(int X, int Z)>();
            for (int cz = first; cz < first + side; cz++)
            for (int cx = first; cx < first + side; cx++)
            {
                var heights = new HashSet<int>();
                for (int i = 0; i < 64; i++) heights.Add(gen.SurfaceHeight(cx * 32 + i % 8 * 4 + 2, cz * 32 + i / 8 * 4 + 2) + 1 >> 5);
                foreach (int cy in heights)
                {
                    var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                        if (chunk.Get(x, y, z) is var id && (id == BlockIds.LooseCopper || id == Minerals.LooseMalachite)) found.Add((cx * 32 + x, cz * 32 + z));
                }
            }
            Interlocked.Add(ref copper, found.Count);
            foreach (var d in gen.DepositsIn(x0, x0, x1, x1).Where(d => d.Nest && d.Kind == DepositKind.Copper))
            {
                if (d.X - d.HalfX < x0 || d.X + d.HalfX > x1 || d.Z - d.HalfZ < x0 || d.Z + d.HalfZ > x1) continue;
                Interlocked.Increment(ref nests);
                Interlocked.Add(ref atNests, found.Count(p => System.Math.Abs(p.X - d.X) <= d.HalfX && System.Math.Abs(p.Z - d.Z) <= d.HalfZ));
            }
        });
        double perArea = copper / (seeds.Length * System.Math.Pow(side * 32 / 1000.0, 2)), perNest = atNests / (double)nests;
        Console.WriteLine($"    {copper} Kupferbrocken, {perArea:0} je km², {perNest:0.0} je Nest ({nests} Nester)");
        Assert.True(perArea is >= 400 and <= 1000, $"{perArea:0} Kupferbrocken je Quadratkilometer");
        Assert.True(perNest >= 7, $"{perNest:0.0} Brocken je Fundstelle");
    }
}
