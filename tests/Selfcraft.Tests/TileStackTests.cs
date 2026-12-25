using System.Text.RegularExpressions;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Kacheln verteilen sich auf Texturstapel, die jede Grafikkarte anlegen kann (<see cref="TileStacks"/>).</summary>
public static class TileStackTests
{
    // die Zahlen um die Grenzen, die heutige Zahl und was noch kommen kann
    private static readonly int[] TileCounts = [1, 2047, 2048, 2049, BlockRegistry.TileCount, 4096, 4097, 9000];

    /// <summary>
    /// Viele Grafikkarten legen kein Texture2DArray mit mehr als 2048 Lagen an. Wächst die Zahl der Kacheln, kommt ein Stapel dazu;
    /// diese Grenze darf dafür nicht steigen.
    /// </summary>
    [Test]
    public static void NoStackIsHigherThanGraphicsCardsAllow()
    {
        foreach (int tiles in TileCounts)
        {
            int next = 0;
            for (int s = 0; s < TileStacks.Count(tiles); s++)
            {
                var (first, layers) = TileStacks.Range(s, tiles);
                Assert.Equal(next, first, $"{tiles} Kacheln: Stapel {s} schließt an");
                Assert.True(layers is >= 1 and <= 2048, $"{tiles} Kacheln: Stapel {s} hat {layers} Lagen");
                next = first + layers;
            }
            Assert.Equal(tiles, next, $"{tiles} Kacheln: alle in einem Stapel");
        }
    }

    /// <summary>Der Shadertext wird Zeile für Zeile gelesen wie auf der Grafikkarte: jede Kachel muss in ihrem Stapel an ihrer Stelle landen.</summary>
    [Test]
    public static void ShaderFindsEveryTileInItsStack()
    {
        foreach (int tiles in TileCounts)
        {
            string code = TileStacks.ShaderCode(tiles);
            var declared = Regex.Matches(code, @"uniform sampler2DArray (\w+) ").Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(string.Join(" ", Enumerable.Range(0, TileStacks.Count(tiles)).Select(TileStacks.Uniform)), string.Join(" ", declared), $"{tiles} Kacheln: Stapel im Shader");
            var picks = Regex.Matches(code, @"(?:if \(tile < (\d+)\) )?return texture\((\w+), vec3\(uv, float\(tile - (\d+)\)\)\);")
                .Select(m => (Below: m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : int.MaxValue, Stack: declared.IndexOf(m.Groups[2].Value), First: int.Parse(m.Groups[3].Value))).ToList();
            Assert.Equal(declared.Count, picks.Count, $"{tiles} Kacheln: eine Zeile je Stapel");
            for (int t = 0; t < tiles; t++)
            {
                var pick = picks.First(p => t < p.Below);
                var (first, layers) = TileStacks.Range(pick.Stack, tiles);
                int layer = t - pick.First;
                Assert.True(layer >= 0 && layer < layers && first + layer == t, $"{tiles} Kacheln: Kachel {t} liest Stapel {pick.Stack}, Lage {layer}");
            }
        }
    }

    /// <summary>
    /// Der Shader wählt den Stapel mit einer Verzweigung. Das geht nur gut, wenn alle Ecken eines Dreiecks dieselbe Kachel tragen, sonst
    /// läse ein Dreieck über die Grenze der Stapel hinweg. Geprüft an jedem Block im Chunk und jedem Gegenstand in der Hand.
    /// </summary>
    [Test]
    public static void EveryTriangleHasOneTile()
    {
        int upper = 0;
        void Check(MeshData m, string what)
        {
            for (int i = 0; i < m.Indices.Count; i += 3)
            {
                float a = m.Layers[m.Indices[i]], b = m.Layers[m.Indices[i + 1]], c = m.Layers[m.Indices[i + 2]];
                Assert.True(a == b && b == c && a == (int)a && a >= 0 && a < BlockRegistry.TileCount, $"{what}: Dreieck mit den Kacheln {a}, {b}, {c}");
                if (a >= TileStacks.MaxLayers) upper++;
            }
        }

        foreach (var d in ItemRegistry.All) Check(Models.Item(d.Id), d.Name);
        Assert.True(upper > 0, "auch Gegenstände aus dem zweiten Stapel sind dabei");

        upper = 0;
        var ids = BlockRegistry.All.Select(d => d.Id).ToList();
        for (int from = 0; from < ids.Count; from += 1000)
        {
            var map = new ChunkMap();
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
            for (int k = 0; k < 1000 && from + k < ids.Count; k++) // mit Abstand, damit alle Seiten zu sehen sind
                map.SetBlock(new BlockPos(1 + k % 10 * 3, 97 + k / 100 * 3, 1 + k / 10 % 10 * 3), ids[from + k]);
            var built = ChunkMesher.Build(map, new ChunkPos(0, 3, 0));
            Check(built.Opaque, $"Blöcke ab {ids[from]}");
            Check(built.Liquid, $"Flüssigkeiten ab {ids[from]}");
        }
        Assert.True(upper > 0, "auch Blöcke aus dem zweiten Stapel sind dabei");
    }
}
