using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Kühles Licht: Leuchtpilze und Glühwürmchen färben, was sie beleuchten, blaugrün statt fackelwarm. Der Flächenbau gibt jeder Ecke den
/// Anteil mit, den dieses Licht an ihrem Blocklicht hat (<see cref="MeshData.Cool"/>); die Stärke des Lichts bleibt, wie sie war.
/// </summary>
public static class CoolLightTests
{
    /// <summary>Fels um den Ursprung mit einer Halle von (x0, y0, z0) bis (x1, y1, z1).</summary>
    private static ChunkMap Cave(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 2; cx++)
        for (int cz = -1; cz <= 2; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Stone));
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            map.SetBlock(new BlockPos(x, y, z), BlockIds.Air);
        return map;
    }

    private static float Cool(MeshData m, int v) => v < m.Cool.Count ? m.Cool[v] : 0;

    /// <summary>Ecken eines Netzes in Weltkoordinaten mit Normale, Blocklicht und Anteil kühlen Lichts.</summary>
    private static IEnumerable<(float X, float Y, float Z, (float, float, float) N, float Light, float Cool)> Corners(MeshData m, ChunkPos pos)
    {
        var o = pos.Origin;
        for (int v = 0; v < m.VertexCount; v++)
            yield return (o.X + m.Positions[v * 3], o.Y + m.Positions[v * 3 + 1], o.Z + m.Positions[v * 3 + 2],
                (m.Normals[v * 3], m.Normals[v * 3 + 1], m.Normals[v * 3 + 2]), m.BlockLight[v], Cool(m, v));
    }

    [Test]
    public static void GlowShroomsLightCoolAndTorchesWarm()
    {
        var pos = new ChunkPos(0, 3, 0);
        foreach (ushort id in new[] { BlockIds.GlowShroom, BlockIds.GlowThreads, BlockIds.Torch })
        {
            var map = Cave(2, 101, 2, 28, 104, 14);
            map.SetBlock(new BlockPos(8, id == BlockIds.GlowThreads ? 104 : 101, 8), id);
            for (int x = 10; x <= 12; x++) map.SetBlock(new BlockPos(x, 100, 8), BlockIds.Water);
            var built = ChunkMesher.Build(map, pos);
            var lit = Corners(built.Opaque, pos).Where(c => c.Light > 0).ToList();
            string name = BlockRegistry.Get(id).Name;
            Assert.True(lit.Count > 100, $"{name}: nur {lit.Count} beleuchtete Ecken");
            if (id == BlockIds.Torch)
            {
                Assert.Equal(0, built.Opaque.Cool.Count + built.Liquid.Cool.Count, "neben einer Fackel kein kühles Licht, und das Fach fehlt ganz");
                continue;
            }
            foreach (var c in lit) Assert.True(c.Cool > 0.999f, $"{name}: Ecke {c} ist nicht ganz kühl");
            Assert.True(Corners(built.Opaque, pos).Where(c => c.Light == 0).All(c => c.Cool == 0), $"{name}: im Dunkeln kein Anteil");
            if (id == BlockIds.GlowShroom)
                Assert.True(Corners(built.Liquid, pos).Any(c => c.Light > 0) && Corners(built.Liquid, pos).All(c => c.Light == 0 || c.Cool > 0.999f), "auch das Wasser schimmert kühl");
        }
    }

    [Test]
    public static void BetweenShroomAndTorchTheLightBlends()
    {
        // Gang entlang x, Pilz bei 4, Fackel bei 14: bei 5 sind beide gleich stark
        var pos = new ChunkPos(0, 3, 0);
        var map = Cave(1, 101, 8, 28, 103, 8);
        map.SetBlock(new BlockPos(4, 101, 8), BlockIds.GlowShroom);
        map.SetBlock(new BlockPos(14, 101, 8), BlockIds.Torch);
        var floor = Corners(ChunkMesher.Build(map, pos).Opaque, pos).Where(c => c.Y == 101 && c.N == (0, 1, 0) && c.X == MathF.Round(c.X) && c.Z == 8)
            .GroupBy(c => c.X).OrderBy(g => g.Key).Select(g => (X: g.Key, Cool: g.Average(c => c.Cool))).ToList();
        Console.WriteLine("        " + string.Join("  ", floor.Where(f => f.X <= 15).Select(f => $"{f.X:0}: {f.Cool:0.00}")));
        float At(int x) => floor.First(f => f.X == x).Cool;
        Assert.True(At(2) > 0.9f, $"hinter dem Pilz kühl ({At(2):0.00})");
        Assert.True(At(11) < 0.02f && At(20) == 0, $"an der Fackel warm ({At(11):0.00})");
        Assert.True(floor.Count(f => f.Cool is > 0.1f and < 0.9f) >= 3, "dazwischen gemischt, über mehrere Blöcke");
        for (int i = 1; i < floor.Count; i++)
        {
            float step = floor[i - 1].Cool - floor[i].Cool;
            Assert.True(floor[i].X <= 4 || step is >= -1e-4f and < 0.45f, $"zur Fackel hin wird es stetig wärmer ({floor[i].X}: Sprung {step:0.00})");
        }
    }

    /// <summary>Halle um eine Ecke, an der acht Chunks zusammenstoßen, voller Felsbrocken, mit Pilzen, Glühwürmchen und zwei Fackeln.</summary>
    private static ChunkMap Rubble()
    {
        var map = Cave(18, 114, 18, 46, 142, 46);
        for (int y = 114; y <= 142; y++)
        for (int z = 18; z <= 46; z++)
        for (int x = 18; x <= 46; x++)
        {
            double u = Hashing.Unit(4711, x, y, z);
            ushort id = u < 0.22 ? BlockIds.Stone : u < 0.232 ? BlockIds.GlowShroom : u < 0.238 ? BlockIds.GlowThreads : BlockIds.Air;
            if (id != BlockIds.Air) map.SetBlock(new BlockPos(x, y, z), id);
        }
        map.SetBlock(new BlockPos(31, 127, 30), BlockIds.Torch);
        map.SetBlock(new BlockPos(40, 134, 33), BlockIds.Torch);
        return map;
    }

    [Test]
    public static void CoolLightMatchesAcrossChunkBorders()
    {
        var map = Rubble();
        var seen = new Dictionary<(float, float, float, (float, float, float)), (ChunkPos Pos, float Cool)>();
        int pairs = 0, mixed = 0;
        for (int k = 0; k < 8; k++)
        {
            var pos = new ChunkPos(k & 1, 3 + (k >> 1 & 1), k >> 2);
            foreach (var c in Corners(ChunkMesher.Build(map, pos).Opaque, pos))
            {
                // Ecken voller Blöcke; selbst leuchtende Teile und Modelle liegen nie auf einer Chunkgrenze
                if (c.Light is 0 or >= 1 || c.X != MathF.Round(c.X) || c.Y != MathF.Round(c.Y) || c.Z != MathF.Round(c.Z)) continue;
                var key = (c.X, c.Y, c.Z, c.N);
                if (!seen.TryGetValue(key, out var other)) { seen[key] = (pos, c.Cool); continue; }
                if (other.Pos == pos) continue;
                Assert.True(MathF.Abs(other.Cool - c.Cool) < 1e-5f, $"Farbkante bei {key}: {other.Cool:0.000} in {other.Pos}, {c.Cool:0.000} in {pos}");
                pairs++;
                if (c.Cool is > 0.05f and < 0.95f) mixed++;
            }
        }
        Assert.True(pairs > 200 && mixed > 50, $"nur {pairs} gemeinsame Ecken, {mixed} davon gemischt");
    }

    [Test]
    public static void LightStrengthStaysAsItWas()
    {
        var map = Rubble();
        const int size = 64;
        var plain = LightRegion.Compute(map, 0, 96, 0, size, size, size);
        var toned = LightRegion.Copy(map, 0, 96, 0, size, size, size);
        toned.ComputeLight(map, tones: true);
        Assert.True(plain.Cool is null, "ohne Nachfrage wird kein Anteil gerechnet (Spielregeln, Server)");
        Assert.True(toned.Cool is not null, "mit Leuchtern gibt es einen Anteil");
        Assert.True(plain.Block.AsSpan().SequenceEqual(toned.Block) && plain.Sky.AsSpan().SequenceEqual(toned.Sky), "die Lichtstärken bleiben gleich");
        Assert.True(plain.Block.Any(b => b > 6) && plain.Block.Any(b => b is > 0 and < 6), "Fackeln und Leuchter sind im Bild");
    }

    [Test]
    public static void WithoutGlowersNothingIsAdded()
    {
        var map = Cave(2, 101, 2, 28, 104, 14);
        map.SetBlock(new BlockPos(8, 101, 8), BlockIds.Torch);
        map.SetBlock(new BlockPos(20, 101, 8), BlockIds.Quartz);
        var region = LightRegion.Copy(map, -16, 80, -16, 64, 64, 64);
        region.ComputeLight(map, tones: true);
        Assert.True(region.Cool is null, "Fackeln und Höhlenkristalle zählen nicht als kühle Leuchter");
        Assert.Equal(0, ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque.Cool.Count, "das Netz bleibt ohne das Fach");

        // ein Pilz im Nachbarchunk, dessen Licht nicht bis hierher reicht
        var far = Cave(2, 101, 2, 60, 104, 14);
        far.SetBlock(new BlockPos(42, 101, 8), BlockIds.GlowShroom);
        Assert.Equal(0, ChunkMesher.Build(far, new ChunkPos(0, 3, 0)).Opaque.Cool.Count, "unerreichbares Licht ändert das Netz nicht");
        Assert.True(ChunkMesher.Build(far, new ChunkPos(1, 3, 0)).Opaque.Cool.Count > 0, "im eigenen Chunk schon");

        // ein Pilz gleich hinter der Grenze, aber im Fels eingeschlossen: nah genug, doch an keine Ecke kommt sein Licht
        map.SetBlock(new BlockPos(33, 101, 8), BlockIds.GlowShroom);
        Assert.Equal(0, ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque.Cool.Count, "verdecktes Licht ändert das Netz nicht");
    }

    [Test]
    public static void GlowingPartsKeepTheirOwnTone()
    {
        // Pilz und Fackel nebeneinander: die Hüte leuchten kühl, die Flamme warm, obwohl beide im Licht des anderen stehen
        var pos = new ChunkPos(0, 3, 0);
        var map = Cave(2, 101, 2, 28, 104, 14);
        map.SetBlock(new BlockPos(8, 101, 8), BlockIds.GlowShroom);
        map.SetBlock(new BlockPos(10, 101, 8), BlockIds.Torch);
        var self = Corners(ChunkMesher.Build(map, pos).Opaque, pos).Where(c => c.Light >= 1).ToList();
        var caps = self.Where(c => c.X < 9.5f).ToList();
        var flame = self.Where(c => c.X >= 9.5f).ToList();
        Assert.True(caps.Count > 0 && caps.All(c => c.Cool == 1), "Hüte des Leuchtpilzes ganz kühl");
        Assert.True(flame.Count > 0 && flame.All(c => c.Cool == 0), "Flamme der Fackel ganz warm");
    }

    /// <summary>Glühwürmchenfäden hängen an der Decke: oben fest, nach unten hin pendeln sie. Leuchtpilze stehen still.</summary>
    [Test]
    public static void GlowThreadsSwingBelowNotAtTheCeiling()
    {
        var pos = new ChunkPos(0, 3, 0);
        var map = Cave(2, 101, 2, 28, 104, 14);
        map.SetBlock(new BlockPos(8, 104, 8), BlockIds.GlowThreads);
        map.SetBlock(new BlockPos(20, 101, 8), BlockIds.GlowShroom);
        var m = ChunkMesher.Build(map, pos).Opaque;
        int fixedEnds = 0, freeEnds = 0, shroom = 0;
        for (int v = 0; v < m.VertexCount; v++)
        {
            float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1] + pos.Origin.Y, z = m.Positions[v * 3 + 2], wind = m.Wind[v];
            if (z is <= 8.02f or >= 8.98f) continue;
            if (x is > 8.02f and < 8.98f && y is > 104.02f)
            {
                Assert.True(System.Math.Abs(wind - (105 - y) * ChunkMesher.LeafWind) < 1e-4f, $"Faden bei {y - 104:0.00} schwingt {wind:0.000}");
                if (y > 104.999f) fixedEnds++; else if (y < 104.7f) freeEnds++;
            }
            else if (x is > 20.02f and < 20.98f && y is > 101.02f and < 102)
            {
                shroom++;
                Assert.Equal(0f, wind, "Leuchtpilz steht still");
            }
        }
        Assert.True(fixedEnds > 0 && freeEnds > 0 && shroom > 0, $"Ecken gefunden: {fixedEnds} oben, {freeEnds} unten, {shroom} am Pilz");
    }
}
