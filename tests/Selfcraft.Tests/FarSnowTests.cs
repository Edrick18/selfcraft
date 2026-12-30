using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schneehänge sind von weitem so weiß wie aus der Nähe: Fels schaut nur dort heraus, wo auch im fertigen Land Stufen zu steil für Firn sind.</summary>
public static class FarSnowTests
{
    private const int C = WorldConstants.WorldCenter, Bins = 9, Finest = 4;

    [Test]
    public static void SnowySlopesShowAsMuchRockAsTheRealOnes()
    {
        // je Stufe und Gefälle (Blöcke je Block, in Vierteln): Fläche aller Stufen und davon nicht weiß
        var real = new double[Finest, Bins, 2];
        var seen = new double[Finest, Bins, 2];
        var looks = new Dictionary<(int, int), double>();
        foreach (double mean in new[] { -16.0, 2 })
        {
            var near = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean };
            var far = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean, Distant = true };
            int span = FarLand.SpanOf(0), found = 0;
            for (int dz = -8000; dz <= 8000 && found < 6; dz += 320)
            for (int dx = -8000; dx <= 8000 && found < 6; dx += 320)
            {
                int x0 = (C + dx) / span * span, z0 = (C + dz) / span * span;
                if (Enumerable.Range(0, 16).Count(k => near.TopAt(x0 + 16 + k % 4 * 32, z0 + 16 + k / 4 * 32) == BlockIds.Firn) < 8) continue;
                found++;
                var height = new int[(span + 2) * (span + 2)];
                var white = new bool[height.Length];
                Parallel.For(0, height.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, k =>
                {
                    int x = x0 - 1 + k % (span + 2), z = z0 - 1 + k / (span + 2);
                    (height[k], white[k]) = (near.SurfaceHeight(x, z), near.TopAt(x, z) == BlockIds.Firn);
                });
                for (int level = 0; level < Finest; level++)
                {
                    int wide = FarLand.SpanOf((byte)level), cell = FarLand.CellSize(level);
                    var tile = far.FarTileAt(new FarKey((byte)level, x0 / wide, z0 / wide));
                    var top = new ushort[FarLand.Side * FarLand.Side];
                    FarSeasons.Today(tile, null, top);
                    bool Shore(int i) => new[] { i, i - 1, i + 1, i - FarLand.Side, i + FarLand.Side }.Any(k => k < 0 || k >= tile.Water.Length || tile.Water[k] > 0);
                    int Bin(int i, int n) => System.Math.Min(Bins - 1, (tile.Ground[i] - tile.Ground[n]) * 4 / cell);
                    int ox = x0 - tile.Key.MinX, oz = z0 - tile.Key.MinZ;
                    foreach (var (sx, sz) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                        for (int z = 0; z < span; z++)
                        for (int x = 0; x < span; x++)
                        {
                            int i = FarTile.At((ox + x) / cell, (oz + z) / cell), n = FarTile.At((ox + x) / cell + sx, (oz + z) / cell + sz);
                            if (top[i] != BlockIds.Firn || tile.Ground[n] >= tile.Ground[i]) continue;
                            int k = (z + 1) * (span + 2) + x + 1, fall = height[k] - height[k + sz * (span + 2) + sx];
                            if (fall <= 0) continue;
                            real[level, Bin(i, n), 0] += fall;
                            if (!white[k]) real[level, Bin(i, n), 1] += fall;
                        }
                    var (mesh, _) = FarMesher.Build(tile, today: top);
                    int firn = BlockRegistry.Get(BlockIds.Firn).TileSide;
                    for (int q = 0; q < mesh.Indices.Count; q += 6)
                    {
                        int v = mesh.Indices[q];
                        float X(int c) => mesh.Positions[(v + c) * 3];
                        float Y(int c) => mesh.Positions[(v + c) * 3 + 1];
                        float Z(int c) => mesh.Positions[(v + c) * 3 + 2];
                        var all = Enumerable.Range(0, 4).ToArray();
                        float low = all.Min(Y), high = all.Max(Y), xa = all.Min(X), xb = all.Max(X), za = all.Min(Z), zb = all.Max(Z);
                        if (high - low < 0.01f) continue;
                        // Welche Zellen, und in welche Richtung schaut die Seite?
                        bool alongZ = xb - xa < 0.01f;
                        for (float a = (alongZ ? za : xa) + cell / 4f; a < (alongZ ? zb : xb) - cell / 4f; a += cell) // die Flächen überlappen sich ein wenig
                        {
                            foreach (int s in (int[])[1, -1])
                            {
                                int line = (int)System.Math.Round((alongZ ? xa : za) / cell) - (s > 0 ? 1 : 0), at = (int)System.Math.Floor(a / cell);
                                var (cx, cz) = alongZ ? (line, at) : (at, line);
                                if (cx is < 0 or >= FarLand.Cells || cz is < 0 or >= FarLand.Cells) continue;
                                int i = FarTile.At(cx, cz), n = alongZ ? FarTile.At(cx + s, cz) : FarTile.At(cx, cz + s);
                                if (tile.Ground[i] <= tile.Ground[n] || top[i] != BlockIds.Firn) continue;
                                if (Shore(i) || Shore(n)) continue; // Am Ufer hebt das Fernland die tiefere Zelle über das Wasser: Dort gehört die Seite ihr
                                double area = System.Math.Max(0, System.Math.Min(high, tile.Ground[i] + 1) - System.Math.Max(low, tile.Ground[n]));
                                seen[level, Bin(i, n), 0] += area;
                                if ((int)mesh.Layers[v] == firn) continue;
                                seen[level, Bin(i, n), 1] += area;
                                looks[(level, (int)mesh.Layers[v])] = looks.GetValueOrDefault((level, (int)mesh.Layers[v])) + area;
                            }
                        }
                    }
                }
            }
            Assert.True(found == 6, $"{mean} °C: genug Schneehänge gefunden ({found})");
        }
        var soil = BlockRegistry.All.Where(d => d.Material == BlockMaterial.Soil || BlockIds.IsTurf(d.Id)).SelectMany(d => new[] { d.TileSide, d.TileTop }).ToHashSet();
        soil.Remove(BlockRegistry.Get(BlockIds.Firn).TileSide);
        for (int level = 0; level < Finest; level++)
        {
            Console.WriteLine($"  Stufe {level}, Fels je Viertelblock Gefälle: " + string.Join(" | ", Enumerable.Range(0, Bins).Where(b => real[level, b, 0] > 0).Select(b =>
                $"{b}: echt {Share(real, b):P0}, fern {Share(seen, b):P0}")));
            for (int b = 0; b < Bins; b++)
                if (real[level, b, 0] > 5000) Assert.True(System.Math.Abs(Share(real, b) - Share(seen, b)) < 0.14, $"Stufe {level}, Gefälle {b / 4.0:0.00}: Fels an {Share(seen, b):P0} der Stufen, aus der Nähe an {Share(real, b):P0}");
            double earth = looks.Where(l => l.Key.Item1 == level && soil.Contains(l.Key.Item2)).Sum(l => l.Value);
            Assert.True(earth == 0, $"Stufe {level}: Erde liegt im Schneehang immer unter Firn, hier schaut sie auf {earth:0} Flächen heraus: {string.Join(", ", looks.Keys.Where(k => k.Item1 == level && soil.Contains(k.Item2)).Select(k => BlockRegistry.All.First(d => d.TileSide == k.Item2 || d.TileTop == k.Item2).Name))}");

            double Share(double[,,] what, int b) => what[level, b, 1] / System.Math.Max(1, what[level, b, 0]);
        }
    }
}
