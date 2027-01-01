using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hohes Gras: gezeichnete Büschel, deren Bildpunkte so groß sind wie die der Blöcke daneben, von nah bis fern gleich dicht.</summary>
public static class GrassTuftTests
{
    private const int Apart = 4;

    /// <summary>Alle vier Blöcke ein Büschel auf Stein, und die Flächen je Büschel: die Nummern ihrer ersten Ecken.</summary>
    private static (MeshData Mesh, Dictionary<(int, int), List<int>> Tufts) Meadow(int stage)
    {
        var map = new ChunkMap();
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
        for (int cy = 2; cy <= 4; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++)
        {
            map.SetBlock(new BlockPos(x, 100, z), BlockIds.Stone);
            if (x % Apart == 2 && z % Apart == 2) map.SetBlock(new BlockPos(x, 101, z), BlockIds.TallGrass);
        }
        var pos = new ChunkPos(0, 3, 0);
        var m = ChunkMesher.Build(pos, ChunkMesher.Region(map, pos), map, stage).Opaque;
        var tufts = new Dictionary<(int, int), List<int>>();
        for (int v = 0; v < m.VertexCount; v += 4)
        {
            if (!GrassTufts.IsTile((int)m.Layers[v])) continue;
            var key = ((int)(m.Positions[v * 3] / Apart), (int)(m.Positions[v * 3 + 2] / Apart));
            if (!tufts.TryGetValue(key, out var list)) tufts[key] = list = [];
            list.Add(v);
        }
        Assert.Equal(64, tufts.Count, "Büschel");
        return (m, tufts);
    }

    [Test]
    public static void EveryDotIsAsLargeAsOnTheBlocks()
    {
        var (m, tufts) = Meadow(ChunkMesher.StageNear);
        var heights = new HashSet<float>();
        foreach (var faces in tufts.Values)
        {
            Assert.True(faces.Count is >= 4 and <= 8, $"{faces.Count} Flächen, höchstens acht");
            foreach (int v in faces)
            {
                double Far(int a, int b) => Math.Sqrt(Enumerable.Range(0, 3).Sum(i => Math.Pow(m.Positions[a * 3 + i] - m.Positions[b * 3 + i], 2)));
                double Drawn(int a, int b) => Math.Sqrt(Enumerable.Range(0, 2).Sum(i => Math.Pow(m.Uvs[a * 2 + i] - m.Uvs[b * 2 + i], 2)));
                foreach (var (a, b) in new[] { (v, v + 1), (v + 1, v + 2), (v + 2, v + 3), (v + 3, v) })
                    Assert.True(Math.Abs(Far(a, b) - Drawn(a, b)) < 1e-4, $"eine Kachel ist einen Block breit und hoch, nie gestreckt: {Far(a, b)} statt {Drawn(a, b)}");
            }
            float top = faces.Max(v => m.Positions[v * 3 + 4]) - 5;
            Assert.True(top is > 0.5f and < 1.3f && faces.All(v => m.Positions[v * 3 + 1] >= 5), $"{top} Blöcke hoch, auf dem Boden");
            heights.Add(top);
        }
        Assert.True(heights.Count > 20 && heights.Max() - heights.Min() > 0.4f, $"{heights.Count} verschiedene Höhen von {heights.Min()} bis {heights.Max()}");
    }

    /// <summary>Im einfachen Netz fehlt nur, was am Boden liegt: Stünden dort weniger oder andere Flächen, sähe man die Grenze.</summary>
    [Test]
    public static void FarTuftsStandLikeTheNearOnes()
    {
        var (near, tufts) = Meadow(ChunkMesher.StageNear);
        var (far, away) = Meadow(ChunkMesher.StageFar);
        static string Face(MeshData m, int v) => string.Join(' ', Enumerable.Range(v * 3, 12).Select(i => m.Positions[i].ToString("0.000"))) + " " + m.Layers[v];
        foreach (var (place, faces) in tufts)
        {
            var upright = faces.Where(v => Upright(near, v)).Select(v => Face(near, v)).ToHashSet();
            Assert.Equal(faces.Count - 1, upright.Count, "eine liegt am Boden");
            Assert.True(upright.SetEquals(away[place].Select(v => Face(far, v))), $"dieselben Flächen bei {place}");
        }

        static bool Upright(MeshData m, int v) => m.Positions[v * 3 + 4] - m.Positions[v * 3 + 1] > 0.02f; // der oberste Streifen ist bei manchen nur zwei Bildpunkte hoch und dazu geneigt
    }

    /// <summary>
    /// In jeder kleineren Bildstufe ist jedes Viertel der Höhe so dicht wie im vollen Bild. Gemittelt fehlten ab der zweiten die Spitzen, und quer durch die Wiese lief
    /// eine Grenze, hinter der sie kahl aussah.
    /// </summary>
    [Test]
    public static void TuftsStayAsDenseFromAfar()
    {
        const int size = TextureAtlas.TileSize;
        var share = new double[5, 4];
        for (int drawing = 0; drawing < GrassTufts.Drawings; drawing++)
        for (int h = 0; h < GrassTufts.Heights.Length; h++)
        {
            int high = GrassTufts.Heights[h];
            byte[][] parts = [.. Enumerable.Range(0, high > size ? 2 : 1).Select(p => TextureAtlas.TuftLevels(GrassTufts.Tile(drawing, h, p)))];
            for (int level = 0, from = 0; level < 5; from += (size >> level) * (size >> level) * 4, level++)
            for (int y = 0; y < high; y++)
            for (int x = 0; x < size; x++)
            {
                int s = size >> level, row = s - 1 - (y % size >> level);
                if (parts[y / size][from + (row * s + (x >> level)) * 4 + 3] > 127) share[level, y * 4 / high] += 4.0 / (high * size * GrassTufts.Drawings * GrassTufts.Heights.Length);
            }
        }
        for (int q = 0; q < 4; q++)
        for (int level = 1; level < 5; level++)
            Assert.True(Math.Abs(share[level, q] - share[0, q]) < 0.09, $"Stufe {level}, Viertel {q + 1}: {share[level, q]:0.00} statt {share[0, q]:0.00}");
        Assert.True(share[0, 0] is > 0.5 and < 0.7 && share[0, 3] is > 0.05 and < 0.2, $"unten dicht ({share[0, 0]:0.00}), oben einzelne Spitzen ({share[0, 3]:0.00})");
    }

    [Test]
    public static void TheLargestLevelIsTheTileItself()
    {
        var seen = new HashSet<string>();
        for (int k = 0; k < GrassTufts.TileCount; k++)
        {
            int tile = BlockRegistry.TileTuft0 + k;
            var plain = TextureAtlas.BuildTileRgba(tile);
            var levels = TextureAtlas.TuftLevels(tile);
            Assert.Equal((32 * 32 + 16 * 16 + 8 * 8 + 4 * 4 + 2 * 2 + 1) * 4, levels.Length, "alle Bildstufen hintereinander");
            for (int i = 0; i < plain.Length; i++)
                Assert.True(i % 4 < 3 ? levels[i] == plain[i] : levels[i] == 0 && plain[i] == 0 || levels[i] >= TextureAtlas.TuftGreenest && plain[i] == 255, $"Kachel {tile}, Stelle {i}");
            Assert.True(Enumerable.Range(0, levels.Length / 4).All(i => levels[i * 4 + 3] is 0 or >= TextureAtlas.TuftGreenest), "ein Punkt ist da oder nicht, auch in kleineren Stufen");
            Assert.True(seen.Add(Convert.ToBase64String(plain)), "jede Zeichnung ist anders");
            if (k >= GrassTufts.TileCount - GrassTufts.Feet) continue;
            var (drawing, height, part) = GrassTufts.Of(k);
            Assert.Equal(tile, GrassTufts.Tile(drawing, height, part), "Nummer und Zeichnung passen zusammen");
        }
    }
}
