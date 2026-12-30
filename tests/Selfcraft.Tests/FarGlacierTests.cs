using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gletscher sind von weitem so blau wie aus der Nähe: An den Stufen schaut auch im Fernland das Eis unter dem Schnee heraus, nicht Firn oder Fels.</summary>
public static class FarGlacierTests
{
    private const int C = WorldConstants.WorldCenter;

    [Test]
    public static void GlaciersLookTheSameFromAfar()
    {
        var near = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -16 };
        var far = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -16, Distant = true };
        int span = FarLand.SpanOf(0);
        var fields = new List<(int X, int Z)>(); // Ecken von Kacheln mit viel Gletschereis
        for (int dz = -4992; dz <= 4992 && fields.Count < 6; dz += 192)
        for (int dx = -4992; dx <= 4992 && fields.Count < 6; dx += 192)
        {
            int x0 = (C + dx) / span * span, z0 = (C + dz) / span * span, step = span / 4;
            int ice = Enumerable.Range(0, 16).Count(k => near.TopAt(x0 + step / 2 + k % 4 * step, z0 + step / 2 + k / 4 * step) == FloraIds.GlacierIce);
            if (ice >= 9) fields.Add((x0, z0));
        }
        Assert.True(fields.Count == 6, $"genug Gletscher gefunden ({fields.Count})");
        int[] blue = [.. new[] { FloraIds.GlacierIce, FloraIds.PackedGlacierIce }.SelectMany(id => new[] { BlockRegistry.Get(id).TileSide, BlockRegistry.Get(id).TileTop }).Distinct()];
        int firn = BlockRegistry.Get(BlockIds.Firn).TileSide;
        // Fläche der Stufen: Eis, Firn und alles; dasselbe von weitem
        double ices = 0, firns = 0, sides = 0;
        var seen = new double[3, 3]; // je Stufe der Ferne
        var top = new ushort[FarLand.Side * FarLand.Side];
        foreach (var (x0, z0) in fields)
        {
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort Real(int x, int y, int z)
            {
                var pos = new ChunkPos(x >> 5, y >> 5, z >> 5);
                if (!chunks.TryGetValue(pos, out var chunk)) chunks[pos] = chunk = near.Generate(pos);
                return chunk.Get(x & 31, y & 31, z & 31);
            }
            for (int z = z0; z < z0 + span; z++)
            for (int x = x0; x < x0 + span; x++)
            {
                int h = near.SurfaceHeight(x, z);
                foreach (var (nx, nz) in ((int, int)[])[(x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1)])
                    for (int y = near.SurfaceHeight(nx, nz) + 1; y <= h; y++)
                    {
                        ushort id = Real(x, y, z);
                        if (BlockRegistry.Get(id).Render != RenderKind.Opaque) continue;
                        sides++;
                        if (id is FloraIds.GlacierIce or FloraIds.PackedGlacierIce) ices++;
                        else if (id == BlockIds.Firn) firns++;
                    }
            }
            for (int level = 0; level < 3; level++)
            {
                int wide = FarLand.SpanOf((byte)level);
                var tile = far.FarTileAt(new FarKey((byte)level, x0 / wide, z0 / wide));
                FarSeasons.Today(tile, null, top);
                var (mesh, _) = FarMesher.Build(tile, today: [.. top]);
                for (int i = 0; i < mesh.Indices.Count; i += 6)
                {
                    int v = mesh.Indices[i];
                    float X(int c) => mesh.Positions[(v + c) * 3] + tile.Key.MinX;
                    float Y(int c) => mesh.Positions[(v + c) * 3 + 1];
                    float Z(int c) => mesh.Positions[(v + c) * 3 + 2] + tile.Key.MinZ;
                    float low = Enumerable.Range(0, 4).Min(Y), high = Enumerable.Range(0, 4).Max(Y);
                    if (high - low < 0.01f) continue; // Deckel
                    float wideX = Enumerable.Range(0, 4).Max(X) - Enumerable.Range(0, 4).Min(X), wideZ = Enumerable.Range(0, 4).Max(Z) - Enumerable.Range(0, 4).Min(Z);
                    double area = (high - low) * System.Math.Max(wideX, wideZ);
                    int look = (int)mesh.Layers[v];
                    seen[level, 0] += blue.Contains(look) ? area : 0;
                    seen[level, 1] += look == firn ? area : 0;
                    seen[level, 2] += area;
                }
            }
        }
        double real = ices / sides;
        Console.WriteLine($"  Stufen am Gletscher aus der Nähe: Eis {real:P0}, Firn {firns / sides:P0}; von weitem "
            + string.Join(", ", Enumerable.Range(0, 3).Select(l => $"Stufe {l}: Eis {seen[l, 0] / seen[l, 2]:P0}, Firn {seen[l, 1] / seen[l, 2]:P0}")));
        for (int level = 0; level < 3; level++)
            Assert.True(System.Math.Abs(real - seen[level, 0] / seen[level, 2]) < 0.15, $"Stufe {level}: Eis an {seen[level, 0] / seen[level, 2]:P0} der Stufen, aus der Nähe an {real:P0}");
    }
}
