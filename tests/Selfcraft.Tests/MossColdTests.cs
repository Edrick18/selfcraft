using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moos auf Fels wird mit der Kälte spärlicher (Jahresmittel der Säule und Höhe) und fehlt neben Firn, Schnee und Eis.</summary>
public static class MossColdTests
{
    private const int Sea = WorldConstants.SeaLevel;

    /// <summary>Treppe aus Sandstein unter freiem Himmel im Chunk (0, cy, 0), 16 Stufen von je einem Block; Klima überall <paramref name="mean"/>, null ohne.</summary>
    private static ChunkMap Stairs(int cy, double? mean)
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
            map.PutChunk(new Chunk(new ChunkPos(cx, y, cz), y < cy ? BlockIds.Stone : BlockIds.Air));
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++)
        for (int y = 0; y <= x / 2; y++)
            map.SetBlock(new BlockPos(x, cy * 32 + y, z), BlockIds.Sandstone);
        if (mean is { } t) map.GetChunk(new ChunkPos(0, cy, 0))!.Climate = ColumnClimate.Build(0, 0, (_, _) => t, (_, _) => 150);
        return map;
    }

    /// <summary>Bemooste Flächen des Chunks (0, cy, 0): Mitte in der Welt und Normale.</summary>
    private static HashSet<(float X, float Y, float Z, float Up)> Moss(ChunkMap map, int cy)
    {
        var m = ChunkMesher.Build(map, new ChunkPos(0, cy, 0)).Opaque;
        var found = new HashSet<(float, float, float, float)>();
        for (int v = 0; v < m.VertexCount; v += 4)
            if ((int)m.Layers[v] is >= BlockRegistry.TileMossSide0 and < BlockRegistry.TileWeathered0)
                found.Add(((m.Positions[v * 3] + m.Positions[v * 3 + 6]) / 2, (m.Positions[v * 3 + 1] + m.Positions[v * 3 + 7]) / 2 + cy * 32,
                    (m.Positions[v * 3 + 2] + m.Positions[v * 3 + 8]) / 2, m.Normals[v * 3 + 1]));
        return found;
    }

    [Test]
    public static void TemperateRockKeepsAllItsMoss()
    {
        foreach (int cy in new[] { 3, 4, 5 })
        {
            var usual = Low(Moss(Stairs(cy, null), cy));
            Assert.True(usual.Count > 200, $"nur {usual.Count} bemooste Flächen");
            Assert.True(cy < 5 || usual.Max(f => f.Y) >= Sea + 60, "bis 60 Blöcke über dem Meer geprüft");
            foreach (double mean in new[] { 8.7, 10, 11, 18 })
                Assert.True(Low(Moss(Stairs(cy, mean), cy)).SetEquals(usual), $"bei {mean} °C ab Höhe {cy * 32} anders bemoost als bisher");
        }
    }

    /// <summary>Nur Flächen von Blöcken bis 60 über dem Meer.</summary>
    private static HashSet<(float X, float Y, float Z, float Up)> Low(IEnumerable<(float X, float Y, float Z, float Up)> faces) =>
        faces.Where(f => f.Y <= Sea + 61).ToHashSet();

    [Test]
    public static void MossThinsOutWithTheCold()
    {
        const int cy = 3;
        var before = Moss(Stairs(cy, null), cy);
        int all = before.Count;
        var counts = new List<string>();
        foreach (double mean in new[] { 4.3, 3.75, 3.3, 2.5, -8 })
        {
            var now = Moss(Stairs(cy, mean), cy);
            counts.Add($"{mean} °C: {now.Count * 100 / all} %");
            Assert.True(now.IsSubsetOf(before), $"bei {mean} °C wächst Moos, wo vorher keins stand");
            if (mean == 3.75)
            {
                Assert.True(now.Count > all * 0.35 && now.Count < all * 0.65, $"auf halbem Weg {now.Count} von {all}");
                // ausgedünnt statt abgeschnitten: überall verstreut ein Teil
                foreach (var part in before.GroupBy(f => ((int)f.X / 16, (int)f.Z / 16)))
                    Assert.True(part.Count(now.Contains) is var n && n > 0 && n < part.Count(), $"Viertel {part.Key}: {n} von {part.Count()}");
            }
            before = now;
        }
        Console.WriteLine("        Moos: " + string.Join(", ", counts));
        Assert.Equal(0, before.Count, "bei −8 °C kein Moos");

        // dasselbe Land (10 °C) hoch am Berg: unten noch Moos, oben keins mehr
        const int high = 6; // 192 bis 223, also 82 bis 98 über dem Meer auf der Treppe
        var alpine = Moss(Stairs(high, 10), high);
        var full = Moss(Stairs(high, null), high);
        double low = Share(192, 198), top = Share(202, 208);
        Assert.True(low is > 0.2 and < 0.9 && top < low * 0.6, $"Moos am Berg: unten {low:P0}, oben {top:P0}");
        double Share(int from, int to) => alpine.Count(f => f.Y >= from && f.Y < to) / (double)full.Count(f => f.Y >= from && f.Y < to);
    }

    [Test]
    public static void NoMossBesideFirnSnowAndIce()
    {
        const int cy = 3;
        var usual = Moss(Stairs(cy, 10), cy);
        foreach (ushort frost in new[] { BlockIds.Firn, BlockIds.SnowLayer, BlockIds.Ice, BlockIds.SnowyIce })
        {
            var map = Stairs(cy, 10);
            // liegt bei x 12, z 8 bis 23 auf der Treppe (Oberkante 96 + 6)
            for (int z = 8; z <= 23; z++) map.SetBlock(new BlockPos(12, 103, z), frost);
            var now = Moss(map, cy);
            // Block hinter der Fläche: Mitte der Fläche ein halbes Feld nach innen (Treppe steigt nach +x, Seiten zeigen nach −x)
            static (int X, int Y, int Z) Behind((float X, float Y, float Z, float Up) f) =>
                f.Up > 0.5f ? ((int)f.X, (int)f.Y - 1, (int)f.Z) : ((int)f.X, (int)f.Y, (int)f.Z);
            static bool Close((int X, int Y, int Z) b) => System.Math.Abs(b.X - 12) <= 1 && System.Math.Abs(b.Y - 103) <= 1 && b.Z is >= 7 and <= 24;
            string name = BlockRegistry.Get(frost).Name;
            Assert.True(usual.Count(f => Close(Behind(f))) > 10, "ohne Frost ist dort Moos");
            Assert.True(!now.Any(f => Close(Behind(f))), $"Moos neben {name}");
            Assert.True(now.SetEquals(usual.Where(f => !Close(Behind(f)))), $"{name} ändert das Moos auch weiter weg");
        }
    }
}
