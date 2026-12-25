using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Was man von einer Stelle aus sehen kann (<see cref="ChunkSight"/>): nie zu wenig, und unter der Erde deutlich weniger als alles.</summary>
public static class ChunkSightTests
{
    private static ChunkOpening Opening(Action<Chunk> dig, ushort fill = BlockIds.Granite)
    {
        var c = new Chunk(new ChunkPos(0, 0, 0), fill);
        dig(c);
        return ChunkOpening.Of(c);
    }

    [Test]
    public static void OpeningsFollowTheTunnels()
    {
        Assert.True(ChunkOpening.Of(new Chunk(default, BlockIds.Granite)).Closed, "voller Fels");
        Assert.True(ReferenceEquals(ChunkOpening.Empty, ChunkOpening.Of(new Chunk(default))) && ChunkOpening.Empty.IsOpen(3, 4, 5), "Luft ist überall offen");
        // Ein Gang entlang X; durch Laub und Wasser sieht man hindurch
        var tunnel = Opening(c => { for (int x = 0; x < 32; x++) c.Set(x, 10, 7, x % 3 == 0 ? BlockIds.Air : x % 3 == 1 ? BlockIds.Leaves : BlockIds.Water); });
        for (int y = 0; y < 32; y++)
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
            if (tunnel.IsOpen(x, y, z) != ((y, z) == (10, 7))) throw new Exception($"offen oder nicht bei {x} {y} {z}");
    }

    /// <summary>
    /// Fels mit einem Gang aus der Kammer des Auges. Liegt er gerade, sieht man bis ans Ende; mit einem Versatz um die Ecke endet der Blick dort, auch
    /// wenn man zu Fuß weiterkäme.
    /// </summary>
    [Test]
    public static void LooksGoStraightAndNotAroundCorners()
    {
        foreach (var side in new[] { (X: 1, Z: 0), (X: -1, Z: 0), (X: 0, Z: 1), (X: 0, Z: -1) })
        foreach (bool bent in new[] { false, true })
        {
            var map = new Dictionary<ChunkPos, Chunk>();
            for (int z = -5; z <= 5; z++)
            for (int x = -5; x <= 5; x++)
            for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++) map[new ChunkPos(x, y, z)] = new Chunk(new ChunkPos(x, y, z), BlockIds.Granite);
            BlockPos At(int along, int across, int y) => new(16 + along * side.X + across * side.Z, y, 16 + along * side.Z + across * side.X);
            void Dig(int along, int across)
            {
                for (int y = 112; y < 115; y++)
                    if (At(along, across, y) is var p) map[p.Chunk].Set(p.X & 31, p.Y & 31, p.Z & 31, BlockIds.Air);
            }
            for (int along = -3; along <= 140; along++) Dig(along, !bent || along < 40 ? 0 : 30); // um die Ecke: 30 Blöcke zur Seite …
            for (int across = 0; across <= (bent ? 30 : 0); across++) Dig(40, across); // … durch einen Quergang
            var sight = new ChunkSight();
            foreach (var (p, c) in map) sight.Set(p, ChunkOpening.Of(c));
            var seen = new HashSet<ChunkPos>();
            sight.Look(new ChunkPos(0, 3, 0), seen);
            Assert.Equal(!bent, seen.Contains(At(140, bent ? 30 : 0, 113).Chunk), $"nach {side}, {(bent ? "um die Ecke" : "geradeaus")}");
            Assert.True(seen.Contains(At(40, 0, 113).Chunk) && seen.Count < 25, $"bis zur Ecke, sonst nur Fels ringsum ({seen.Count})");
        }
    }

    /// <summary>Hinter einem Berg fällt weg, was er verdeckt; was höher ragt, bleibt.</summary>
    [Test]
    public static void AMountainHidesTheLandBehindIt()
    {
        var sight = new ChunkSight();
        for (int z = -9; z <= 9; z++)
        for (int x = 0; x <= 8; x++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
        {
            int height = x == 2 ? 6 : x == 6 && z == 0 ? 8 : 3; // Land bis 96, der Bergzug bis 192, dahinter ein höherer Turm
            sight.Set(new ChunkPos(x, y, z), y < height ? ChunkOpening.Solid : ChunkOpening.Empty);
        }
        var seen = new HashSet<ChunkPos>();
        sight.Look(new ChunkPos(0, 3, 0), seen);
        Assert.True(seen.Contains(new ChunkPos(2, 5, 0)) && seen.Contains(new ChunkPos(1, 2, 0)), "der Berg und der Boden davor");
        Assert.True(!seen.Contains(new ChunkPos(4, 2, 0)) && !seen.Contains(new ChunkPos(8, 3, 0)), "nichts vom Land dahinter");
        Assert.True(!seen.Contains(new ChunkPos(6, 3, 0)), "auch nicht der Fuß des Turms");
        sight.Look(new ChunkPos(0, 7, 0), seen);
        Assert.True(seen.Contains(new ChunkPos(6, 7, 0)) && seen.Contains(new ChunkPos(8, 2, 1)), "von oben sieht man darüber hinweg");
    }

    [Test]
    public static void WhatLiesUnderTheGroundIsCovered()
    {
        var sight = new ChunkSight();
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
        {
            var c = new Chunk(new ChunkPos(0, y, 0), y < 3 ? BlockIds.Granite : BlockIds.Air);
            if (y == 3)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++) c.Set(x, (x + z) % 5, z, BlockIds.Dirt); // jede Säule hat irgendwo Boden
            sight.Set(c.Pos, ChunkOpening.Of(c));
        }
        Assert.True(sight.IsCovered(new ChunkPos(0, 2, 0)) && !sight.IsCovered(new ChunkPos(0, 3, 0)), "unter dem Boden ja, am Boden nein");
        // Ein Schacht: eine einzige Säule ohne Boden genügt
        var shaft = new Chunk(new ChunkPos(0, 3, 0));
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
            if (x != 4 || z != 9) shaft.Set(x, 0, z, BlockIds.Dirt);
        sight.Set(shaft.Pos, ChunkOpening.Of(shaft));
        Assert.True(!sight.IsCovered(new ChunkPos(0, 2, 0)), "der Schacht öffnet nach unten");
        sight.Remove(shaft.Pos);
        Assert.True(sight.IsCovered(new ChunkPos(0, 1, 0)), "der Fels darunter deckt weiter");
    }

    /// <summary>Strahlen durch echte Welten: Jeder Chunk, den ein Blick trifft, muss dabei sein, ob das Auge draußen steht oder in der Höhle.</summary>
    [Test]
    public static void NoLookEverHitsAHiddenChunk()
    {
        const int far = 4;
        Parallel.ForEach(new long[] { 777, 4711, 20261224, 5 }, seed =>
        {
            var gen = new TerrainGenerator(seed);
            var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
            int cx = start.X >> 5, cz = start.Z >> 5;
            var chunks = new Dictionary<ChunkPos, Chunk>();
            var sight = new ChunkSight();
            for (int z = -far; z <= far; z++)
            for (int x = -far; x <= far; x++)
            for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
            {
                var c = gen.Generate(new ChunkPos(cx + x, y, cz + z));
                chunks[c.Pos] = c;
                sight.Set(c.Pos, ChunkOpening.Of(c));
            }
            ushort? At(int x, int y, int z) => chunks.TryGetValue(new ChunkPos(x >> 5, y >> 5, z >> 5), out var c) ? c.Get(x & 31, y & 31, z & 31) : null;
            var rng = new Random((int)seed);
            var seen = new HashSet<ChunkPos>();
            var ahead = new HashSet<ChunkPos>();
            int inCave = 0, outside = 0, hits = 0;
            double shown = 0, buried = 0;
            for (int n = 0; n < 4000 && (inCave < 25 || outside < 15); n++)
            {
                double ex = cx * 32 + rng.NextDouble() * 64 - 16, ez = cz * 32 + rng.NextDouble() * 64 - 16;
                int ground = gen.SurfaceHeight((int)ex, (int)ez);
                bool cave = inCave < 25;
                double ey = cave ? 8 + rng.NextDouble() * (ground - 16) : ground + 2 + rng.NextDouble() * 30;
                if (At((int)ex, (int)ey, (int)ez) is not { } here || BlockRegistry.Hides(here)) continue;
                if (cave) inCave++;
                else outside++;
                var eye = new BlockPos((int)ex, (int)ey, (int)ez).Chunk;
                sight.Look(eye, seen);
                sight.Look(eye, ahead, around: 1);
                // auf der Grenze zu zwei Chunks sieht man, was man aus beiden sieht
                HashSet<ChunkPos> edge = [], beyond = [];
                sight.Look(eye, eye.Offset(1, 0, 0), edge);
                sight.Look(eye.Offset(1, 0, 0), beyond);
                Assert.True(seen.IsSubsetOf(edge) && beyond.IsSubsetOf(edge) && edge.IsSubsetOf(ahead), "an der Grenze zählen beide Seiten");
                Assert.True(seen.IsSubsetOf(ahead), "vorausschauend gehört alles dazu, was man schon jetzt sieht");
                shown += seen.Count(sight.IsCovered);
                buried += chunks.Keys.Count(sight.IsCovered);
                for (int k = 0; k < 400; k++)
                {
                    double a = rng.NextDouble() * System.Math.Tau, up = rng.NextDouble() * 2 - 1, flat = System.Math.Sqrt(1 - up * up);
                    double dx = System.Math.Cos(a) * flat, dz = System.Math.Sin(a) * flat;
                    // Von Block zu Block genau entlang des Strahls, damit er an keiner Kante durch etwas Dichtes schlüpft
                    double[] at = [ex, ey, ez], way = [dx, up, dz], next = new double[3], span = new double[3];
                    int[] cell = [(int)System.Math.Floor(ex), (int)System.Math.Floor(ey), (int)System.Math.Floor(ez)];
                    for (int i = 0; i < 3; i++)
                    {
                        span[i] = 1 / System.Math.Max(1e-12, System.Math.Abs(way[i]));
                        next[i] = (way[i] > 0 ? cell[i] + 1 - at[i] : at[i] - cell[i]) * span[i];
                    }
                    while (At(cell[0], cell[1], cell[2]) is { } id)
                    {
                        hits++;
                        var pos = new ChunkPos(cell[0] >> 5, cell[1] >> 5, cell[2] >> 5);
                        if (!seen.Contains(pos)) throw new Exception($"Startzahl {seed}: Vom Auge ({ex:0.0}, {ey:0.0}, {ez:0.0}) ist {pos} zu sehen, gilt aber als verborgen");
                        if (BlockRegistry.Hides(id)) break;
                        int axis = next[0] < next[1] ? next[0] < next[2] ? 0 : 2 : next[1] < next[2] ? 1 : 2;
                        cell[axis] += System.Math.Sign(way[axis]);
                        next[axis] += span[axis];
                    }
                }
            }
            Assert.True(hits > 100000 && inCave == 25 && outside == 15, $"es wurde wirklich gesehen ({hits}, {inCave}, {outside})");
            Assert.True(shown < buried * 0.35, $"Startzahl {seed}: unter der Erde fällt viel weg ({shown / 40:0} von {buried / 40:0} Chunks bleiben)");
        });
    }

    [Test]
    public static void AWalledRoomSeesNothingOfTheLand()
    {
        var sight = new ChunkSight();
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
        {
            var c = new Chunk(new ChunkPos(x, y, z), y < 4 ? BlockIds.Granite : BlockIds.Air);
            if ((x, y, z) == (0, 1, 0)) c.Set(5, 5, 5, BlockIds.Air);
            sight.Set(c.Pos, ChunkOpening.Of(c));
        }
        var seen = new HashSet<ChunkPos>();
        sight.Look(new ChunkPos(0, 1, 0), seen);
        Assert.True(seen.All(sight.IsCovered) && seen.Count <= 7, $"nur der Raum und seine Wände ({seen.Count})");
        sight.Look(new ChunkPos(0, 9, 0), seen); // hoch über der Welt
        Assert.True(seen.Count(p => p.Y >= 3) >= 49 * 5 && seen.All(p => p.Y >= 3), "von oben alles Land und nichts darunter");
    }
}
