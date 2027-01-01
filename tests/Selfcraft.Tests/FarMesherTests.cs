using System.Diagnostics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Netze des Fernlands: überall Boden, nirgends ein Spalt, und wo echtes Land steht, bleibt es frei.</summary>
public static class FarMesherTests
{
    private const int N = FarLand.Cells;

    /// <summary>Ein Viereck im Netz: Richtung wie <see cref="ChunkMesher.Faces"/>, Lage in Blöcken ohne den Überstand.</summary>
    private readonly record struct Quad(int F, float X0, float Y0, float Z0, float X1, float Y1, float Z1, int Tile);

    private static List<Quad> Quads(MeshData m, int cell)
    {
        var all = new List<Quad>();
        float Snap(float a) => MathF.Abs(a - MathF.Round(a / cell) * cell) <= cell * 0.03f ? MathF.Round(a / cell) * cell : a;
        for (int i = 0; i < m.Indices.Count; i += 6)
        {
            int v = m.Indices[i];
            Span<float> lo = [float.MaxValue, float.MaxValue, float.MaxValue], hi = [float.MinValue, float.MinValue, float.MinValue];
            for (int c = 0; c < 4; c++)
            for (int a = 0; a < 3; a++) (lo[a], hi[a]) = (Math.Min(lo[a], m.Positions[(v + c) * 3 + a]), Math.Max(hi[a], m.Positions[(v + c) * 3 + a]));
            // Welche Seite man sieht, sagt der Umlauf (Godot: im Uhrzeigersinn)
            float[] P(int k) => [m.Positions[m.Indices[i + k] * 3], m.Positions[m.Indices[i + k] * 3 + 1], m.Positions[m.Indices[i + k] * 3 + 2]];
            var (p, q, r) = (P(0), P(1), P(2));
            float[] s = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], t = [r[0] - p[0], r[1] - p[1], r[2] - p[2]];
            float nx = t[1] * s[2] - t[2] * s[1], ny = t[2] * s[0] - t[0] * s[2], nz = t[0] * s[1] - t[1] * s[0];
            int f = hi[1] == lo[1] ? ny > 0 ? 0 : 1 : hi[0] == lo[0] ? nx > 0 ? 2 : 3 : nz > 0 ? 4 : 5;
            all.Add(new Quad(f, Snap(lo[0]), lo[1], Snap(lo[2]), Snap(hi[0]), hi[1], Snap(hi[2]), WallPanels.Plain((int)m.Layers[v])));
        }
        return all;
    }

    /// <summary>Kachel Stufe 1 (Zellen von 4 Blöcken) aus einer Regel je Zelle, samt Rand.</summary>
    private static FarTile Made(Func<int, int, int> height, ushort top = BlockIds.Sand, int level = 1)
    {
        var tile = new FarTile(new FarKey((byte)level, 3, -2));
        for (int cz = -1; cz <= N; cz++)
        for (int cx = -1; cx <= N; cx++)
        {
            int i = FarTile.At(cx, cz);
            (tile.Ground[i], tile.Top[i], tile.Flank[i], tile.Temperature[i], tile.Rain[i]) = ((byte)height(cx, cz), top, top, 128, 128);
        }
        return tile;
    }

    /// <summary>So weit darf eine Höhe daneben liegen: Zellen bis 4 Blöcke zeigen sie genau, gröbere runden.</summary>
    private static int Play(int cell) => FarMesher.Grain(cell) is > 1 and var grain ? grain : 0;

    /// <summary>Hier ist das Wasser zu tief für einen Grund; grobe Zellen zählen in Schritten von zwei Blöcken.</summary>
    private static bool Deep(FarTile tile, int i)
    {
        int depth = tile.Water[i] - tile.Ground[i];
        return tile.Water[i] > 0 && (FarMesher.Grain(tile.Key.Cell) > 1 ? depth + 1 & ~1 : depth) >= FarMesher.SeaFloor;
    }

    /// <summary>Oberkante der Zelle nach dem Netz (höchster Deckel, ohne die schmalen auf Stämmen), −1 ohne; zwei Deckel auf derselben Höhe sind ein Fehler.</summary>
    private static float[] Tops(List<Quad> quads, int cell)
    {
        var tops = new float[N * N];
        Array.Fill(tops, -1);
        foreach (var q in quads.Where(q => q.F == 0 && !IsStump(q, cell)).OrderByDescending(q => q.Y1))
            for (int z = (int)q.Z0 / cell; z < (int)q.Z1 / cell; z++)
            for (int x = (int)q.X0 / cell; x < (int)q.X1 / cell; x++)
            {
                Assert.True(tops[z * N + x] != q.Y1, $"Zelle {x}, {z} hat nur einen Deckel");
                tops[z * N + x] = Math.Max(tops[z * N + x], q.Y1);
            }
        return tops;
    }

    private static bool IsStump(Quad q, int cell) => q.X1 - q.X0 < cell - 0.5f || cell == 2 && (q.X0 % 2 != 0 || q.Z0 % 2 != 0);

    /// <summary>
    /// Ist jede Stufe zwischen zwei Zellen zu? <paramref name="tops"/> sind die Deckel, am Rand reicht die Seite unter das Nachbarland.
    /// </summary>
    private static void AssertClosed(FarTile tile, List<Quad> quads, float[] tops, string what)
    {
        int cell = tile.Key.Cell;
        var sides = quads.Where(q => q.F >= 2).SelectMany(q => q.F < 4
                ? Enumerable.Range((int)q.Z0 / cell, (int)(q.Z1 - q.Z0) / cell).Select(c => (Key: (q.F, X: (int)q.X0 / cell - (q.F == 2 ? 1 : 0), Z: c), q.Y0, q.Y1))
                : Enumerable.Range((int)q.X0 / cell, (int)(q.X1 - q.X0) / cell).Select(c => (Key: (q.F, X: c, Z: (int)q.Z0 / cell - (q.F == 4 ? 1 : 0)), q.Y0, q.Y1)))
            .ToLookup(s => s.Key, s => (s.Y0, s.Y1));
        for (int z = 0; z < N; z++)
        for (int x = 0; x < N; x++)
        for (int f = 2; f < 6; f++)
        {
            float top = tops[z * N + x];
            if (top < 0) continue;
            int nx = x + (f == 2 ? 1 : f == 3 ? -1 : 0), nz = z + (f == 4 ? 1 : f == 5 ? -1 : 0), n = FarTile.At(nx, nz);
            bool edge = nx is < 0 or >= N || nz is < 0 or >= N, deep = Deep(tile, n);
            float to = edge || tops[nz * N + nx] < 0 && !deep ? Math.Max(0, Math.Min(top, tile.Ground[n] + 1) - cell + Play(cell)) : tops[nz * N + nx] < 0 ? tile.Water[n] + 1 - FarMesher.SeaFloor : tops[nz * N + nx];
            int i = FarTile.At(x, z);
            if (tile.Water[i] > 0 && tile.Crown[i] > 0) to = Math.Max(to, tile.Water[i]); // Äste überm Ufer reichen bis ins Wasser
            if (tile.Under[i] > 0 || tile.Under[n] > 0) continue; // Luft unter der Krone: EveryFaceBetweenLandAndAirIsThere
            // Von oben nach unten lückenlos: Boden und Krone sind zwei Bänder übereinander
            foreach (var (low, high) in sides[(f, x, z)].OrderByDescending(s => s.Y1))
                if (high >= top - 0.001f) top = Math.Min(top, low);
            Assert.True(top <= to + 0.001f, $"{what}: {tile.Key}, Zelle {x}, {z}, Seite {f} offen zwischen {to} und {top} (Boden {tile.Ground[i]}, {tile.Ground[n]}, Wasser {tile.Water[i]}, {tile.Water[n]}, Krone {tile.Crown[i]}, {tile.Crown[n]})");
        }
    }

    [Test]
    public static void FlatLandIsOneRectangleWithSkirts()
    {
        var (opaque, liquid) = FarMesher.Build(Made((_, _) => 120));
        var quads = Quads(opaque, 4);
        Assert.Equal(5, quads.Count, "ein Deckel und vier Schürzen");
        Assert.Equal(new Quad(0, 0, 121, 0, 256, 121, 256, 0), quads.Single(q => q.F == 0) with { Tile = 0 }, "der Deckel deckt die ganze Kachel");
        Assert.True(quads.Where(q => q.F > 0).All(q => q.Y1 == 121 && q.Y0 == 121 - FarMesher.Skirt - 8), "Schürzen reichen unter das Nachbarland");
        Assert.Equal(1, quads.Select(q => q.F).GroupBy(f => f).Max(g => g.Count()), "nach jeder Seite eine");
        Assert.Equal(0, liquid.Indices.Count, "kein Wasser");
    }

    [Test]
    public static void StepsShowTheirSideOnce()
    {
        // Links hoch, rechts tief: die Wand schaut nach rechts, von links sieht man nichts
        var (opaque, _) = FarMesher.Build(Made((x, _) => x < 10 ? 130 : 120, BlockIds.Stone));
        var inner = Quads(opaque, 4).Where(q => q.F == 2 && q.X0 == 40).ToList();
        Assert.True(inner.All(q => q.Y0 == 121 && q.Y1 == 131) && inner.Sum(q => q.Z1 - q.Z0) == 256, "die Wand schließt genau an beide Deckel an");
        Assert.True(!Quads(opaque, 4).Any(q => q.F == 3 && q.X0 == 40), "keine Seite in die Wand hinein");
    }

    [Test]
    public static void RealLandHasNoGaps()
    {
        var gen = new TerrainGenerator(4711);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        Parallel.For(0, 24, job =>
        {
            int level = job % 6;
            var near = new FarKey((byte)level, (int)start.X / FarLand.SpanOf(level) + job / 6 * 3, (int)start.Z / FarLand.SpanOf(level) - job / 12);
            var tile = gen.FarTileAt(near);
            var (opaque, liquid) = FarMesher.Build(tile);
            var quads = Quads(opaque, near.Cell);
            var tops = Tops(quads, near.Cell);
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int i = FarTile.At(x, z);
                int land = tile.Ground[i] + 1, water = tile.Water[i], grain = Play(near.Cell);
                float top = tops[z * N + x];
                int play = FarMesher.CrownGrain(near.Cell);
                bool crown = tile.Crown[i] > 0 && (water == 0 || land + tile.Crown[i] > water + play);
                if (!crown && Deep(tile, i)) Assert.Equal(-1f, top, $"{near}, Zelle {x}, {z}: kein Grund im Tiefen");
                else Assert.True(top >= 0 && (Math.Abs(top - land - tile.Crown[i]) <= (tile.Crown[i] > 0 ? play : grain) || water > 0 && Math.Abs(top - land) <= grain), $"{near}, Zelle {x}, {z}: Deckel auf {top} statt {land} + {tile.Crown[i]}");
                if (tile.Wood[i] > 0 && tile.Crown[i] == 0 && land + tile.Under[i] > Math.Max(land, water))
                {
                    // Ein Stamm am Rand seiner Krone endet, wo die Kachel es sagt, an seiner Stelle in der Zelle
                    var (sx, sz, end) = (x * near.Cell + (tile.Stem[i] & 7), z * near.Cell + (tile.Stem[i] >> 3 & 7), land + tile.Under[i]);
                    Assert.True(quads.Any(q => q.F == 0 && q.Y1 == end && Math.Abs(q.X0 - sx) < 0.2f && Math.Abs(q.Z0 - sz) < 0.2f), $"{near}, Zelle {x}, {z}: kein Stamm bis {end}");
                }
                bool shore = x is > 0 and < N - 1 && z is > 0 and < N - 1 && water == 0 && new[] { i - 1, i + 1, i - FarLand.Side, i + FarLand.Side }.Any(n => tile.Water[n] > 0 && land > tile.Water[n] && top <= tile.Water[n]);
                Assert.True(!shore, $"{near}, Zelle {x}, {z}: Das Ufer liegt über dem Wasser");
            }
            AssertClosed(tile, quads, tops, "ganze Kachel");
            var wet = Tops(Quads(liquid, near.Cell), near.Cell);
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int water = tile.Water[FarTile.At(x, z)];
                Assert.Equal(water > 0 ? water + BlockRegistry.LiquidHeight(BlockIds.Water) : -1f, wet[z * N + x], $"{near}, Zelle {x}, {z}: Wasser");
            }
            Assert.True(opaque.Wind.All(w => w == 0) && opaque.Tints.All(t => t >= 0), "nichts schwankt, alles gehört in den schnellen Stoff");
        });
    }

    [Test]
    public static void RealLandLeavesItsPlaceFree()
    {
        var gen = new TerrainGenerator(815);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        foreach (int level in (int[])[0, 1, 2, 4])
        {
            var key = new FarKey((byte)level, (int)start.X / FarLand.SpanOf(level), (int)start.Z / FarLand.SpanOf(level));
            var tile = gen.FarTileAt(key);
            int columns = FarMesher.Columns(key), per = N / columns;
            var real = new bool[columns * columns];
            for (int i = 0; i < real.Length; i++) real[i] = Hashing.Unit(9, i, level, 0) < 0.4;
            var (opaque, liquid) = FarMesher.Build(tile, real);
            var quads = Quads(opaque, key.Cell);
            var (tops, wet) = (Tops(quads, key.Cell), Tops(Quads(liquid, key.Cell), key.Cell));
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                bool taken = real[z / per * columns + x / per];
                Assert.True(taken ? tops[z * N + x] < 0 : tops[z * N + x] >= 0 || Deep(tile, FarTile.At(x, z)), $"{key}, Zelle {x}, {z}: Boden nur ohne echtes Land");
                Assert.True(!taken || wet[z * N + x] < 0, "auch das Wasser bleibt weg");
            }
            AssertClosed(tile, quads, tops, "mit echtem Land");
            // Der Abhang vom echten Land hinunter ins Fernland: Diese Seite baut der Chunk nicht
            foreach (var (x, z) in from z in Enumerable.Range(0, N) from x in Enumerable.Range(0, N - 1) select (x, z))
            {
                int here = tile.Ground[FarTile.At(x, z)] + 1, there = tile.Ground[FarTile.At(x + 1, z)] + 1;
                int grain = Play(key.Cell);
                if (!real[z / per * columns + x / per] || real[z / per * columns + (x + 1) / per] || here <= there + 2 * grain || tile.Water[FarTile.At(x + 1, z)] > 0 || tile.Water[FarTile.At(x, z)] > 0) continue;
                Assert.True(quads.Any(q => q.F == 2 && q.X0 == (x + 1) * key.Cell && q.Z0 <= z * key.Cell && q.Z1 >= (z + 1) * key.Cell && q.Y0 <= there + grain && q.Y1 >= here - grain), $"{key}: Seite des echten Lands bei {x}, {z}");
            }
        }
        Assert.Equal(0, FarMesher.Build(gen.FarTileAt(new FarKey(0, 4000, 4000)), [.. Enumerable.Repeat(true, 16)]).Opaque.Indices.Count, "überall echtes Land: nichts zu zeichnen");
    }

    [Test]
    public static void SnowAndIceFollowTheSeason()
    {
        var tile = Made((x, _) => x < 32 ? 120 : 100, BlockIds.Grass);
        var today = new ushort[FarLand.Side * FarLand.Side];
        for (int cz = -1; cz <= N; cz++)
        for (int cx = -1; cx <= N; cx++)
        {
            int i = FarTile.At(cx, cz);
            if (cx >= 32) tile.Water[i] = 110;
            today[i] = cx < 32 ? BlockIds.SnowLayer : cx < 40 ? BlockIds.Ice : (ushort)0;
        }
        var (opaque, liquid) = FarMesher.Build(tile, null, today);
        var quads = Quads(opaque, 4);
        Assert.True(quads.Where(q => q.F == 0 && q.X1 <= 128).All(q => q.Tile == BlockRegistry.TileSnow), "Schnee liegt oben");
        var tops = Tops(quads, 4);
        Assert.True(Enumerable.Range(0, N * N).All(k => k % N is < 32 or >= 40 || tops[k] == 111), "Eis liegt auf der Höhe des Wassers");
        Assert.Equal(160f, Quads(liquid, 4).Where(q => q.F == 0).Min(q => q.X0), "unter dem Eis keine zweite Wasserfläche");
    }

    [Test]
    public static void FirnIsWhiteOnItsSideToo()
    {
        // Ein Hang, der je Zelle um einen Block steigt, dann eine Wand
        var tile = Made((x, _) => x < 32 ? 120 + x : 190, BlockIds.Stone, level: 0);
        int cell = tile.Key.Cell;
        var today = new ushort[FarLand.Side * FarLand.Side];
        foreach (ushort snow in new[] { BlockIds.Firn, BlockIds.SnowLayer })
        {
            Array.Fill(today, snow);
            var sides = Quads(FarMesher.Build(tile, null, today).Opaque, cell).Where(q => q.F == 3 && q.X0 > 0).ToList();
            int white = BlockRegistry.Get(BlockIds.Firn).TileSide;
            var slope = sides.Where(q => q.X0 < 32 * cell).ToList();
            double share = slope.Where(q => q.Tile == white).Sum(q => (q.Y1 - q.Y0) * (q.Z1 - q.Z0)) / slope.Sum(q => (q.Y1 - q.Y0) * (q.Z1 - q.Z0));
            Assert.True(snow == BlockIds.Firn ? share is > 0.75 and < 0.95 : share == 0, $"flache Stufen im Hang: Firn hat meist eine weiße Seite, hier und da schaut Fels heraus; eine Schneeschicht hat keine: {share:0.00}");
            Assert.True(sides.Where(q => q.X0 == 32 * cell).All(q => q.Tile != white), "die Wand bleibt Fels");
        }
    }

    [Test]
    public static void CrownsKeepTheirHeightOverWaterAndIce()
    {
        // Boden 107, Wasser bis 110, Krone sieben Blöcke über dem Boden; rechts ist es tief
        var tile = Made((x, _) => x < 32 ? 107 : 80, BlockIds.Sand, level: 0);
        var today = new ushort[FarLand.Side * FarLand.Side];
        for (int i = 0; i < tile.Water.Length; i++)
            (tile.Water[i], tile.Crown[i], tile.Leaves[i], today[i]) = (110, (byte)(tile.Ground[i] == 107 ? 7 : 34), BlockIds.Leaves, BlockIds.Ice);
        foreach (var ice in new[] { null, today })
        {
            var (opaque, liquid) = FarMesher.Build(tile, null, ice);
            Assert.True(Tops(Quads(opaque, 2), 2).All(t => t == 115), "die Krone zählt ab dem Boden der Kachel");
            Assert.Equal(ice is null, liquid.Indices.Count > 0, "Wasser nur, solange es offen ist");
            Assert.True(Quads(opaque, 2).Where(q => q.F > 0 && q.Y1 == 115).All(q => q.Y0 >= 110), "sie steht im Wasser, nicht auf dem Grund");
        }
        // Weißes Laub: der Deckel ist Schnee, die Seiten bleiben Laub
        var land = Made((_, _) => 120, BlockIds.Grass);
        Array.Fill(land.Crown, (byte)10);
        Array.Fill(land.Leaves, BlockIds.Leaves);
        Array.Fill(today, BlockIds.SnowLayer);
        var quads = Quads(FarMesher.Build(land, null, today).Opaque, 4);
        Assert.True(quads.Where(q => q.F == 0).All(q => q.Tile == BlockRegistry.TileSnow && q.Y1 == 131) && quads.Where(q => q.F > 0 && q.Y1 == 131).All(q => ChunkMesher.LeafTiles[q.Tile]), "Schnee auf dem Laub");
    }

    /// <summary>
    /// Säule für Säule nachgerechnet: Wo Festes an Luft grenzt, ist eine Fläche, nach allen sechs Seiten, und sonst nirgends. Mit Bäumen, deren Kronen über dem
    /// Boden, über Wasser, über Felskanten und ineinander hängen, und mit Wänden aus mehreren Schichten: Jede Höhe zeigt den Block ihrer Schicht.
    /// </summary>
    [Test]
    public static void EveryFaceBetweenLandAndAirIsThere()
    {
        for (int seed = 0; seed < 6; seed++)
        {
            double Roll(int x, int z, int what) => Hashing.Unit(seed + 77, x, what, z);
            // Gelände in Stufen von zwei Blöcken: Darauf runden Kronen in Zellen von zwei Blöcken nicht
            var tile = Made((x, z) => WorldConstants.SeaLevel + 2 * (int)(Roll(x >> 2, z >> 2, 0) * 8) + (Roll(x >> 3, z >> 3, 1) < 0.2 ? 24 : 0), BlockIds.Stone, level: 0);
            ushort[] kinds = [BlockIds.BirchLog, BlockIds.BrickWall, BlockIds.Log]; // ohne wechselnde Kacheln
            for (int cz = -1; cz <= N; cz++)
            for (int cx = -1; cx <= N; cx++)
            {
                int i = FarTile.At(cx, cz);
                if (Roll(cx >> 1, cz >> 1, 5) < 0.6)
                {
                    var layers = new List<FarLayer>();
                    for (int low = tile.Ground[i] - (int)(Roll(cx, cz, 6) * 4), k = 0; k < 4; low -= 1 + (int)(Roll(cx, cz, 7 + k++) * 9)) layers.Add(new(kinds[k % 3], (byte)low));
                    tile.SetLayers(i, layers.ToArray());
                    if (Roll(cx >> 1, cz >> 1, 12) < 0.3) tile.Top[i] = BlockIds.Firn;
                }
                if (Roll(cx >> 1, cz >> 1, 2) < 0.5) continue;
                tile.Under[i] = (byte)(2 * (int)(Roll(cx, cz, 3) * 8));
                tile.Crown[i] = (byte)(tile.Under[i] + 2 + 2 * (int)(Roll(cx, cz, 4) * 4));
                tile.Leaves[i] = BlockIds.Leaves;
            }
            var quads = Quads(FarMesher.Build(tile).Opaque, 2);
            var there = new Dictionary<(int F, int X, int Z, int Y), int>();
            foreach (var q in quads)
            {
                int plane = q.F < 2 ? (int)q.Y0 : 0;
                for (int z = (int)q.Z0 / 2; z < Math.Max((int)q.Z1 / 2, (int)q.Z0 / 2 + 1); z++)
                for (int x = (int)q.X0 / 2; x < Math.Max((int)q.X1 / 2, (int)q.X0 / 2 + 1); x++)
                    if (q.F < 2) Assert.True(there.TryAdd((q.F, x, z, plane), q.Tile), $"Deckel doppelt bei {x}, {z}, {plane}");
                    else
                        for (int y = (int)q.Y0; y < q.Y1; y++) Assert.True(there.TryAdd((q.F, x - (q.F == 2 ? 1 : 0), z - (q.F == 4 ? 1 : 0), y), q.Tile), $"Seite {q.F} doppelt bei {x}, {z}, {y}");
            }
            bool Solid(int x, int z, int y)
            {
                int i = FarTile.At(x, z), land = tile.Ground[i] + 1;
                return y < land || tile.Crown[i] > 0 && y >= land + tile.Under[i] && y < land + tile.Crown[i];
            }
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            for (int y = 100; y < 180; y++)
            {
                bool solid = Solid(x, z, y);
                Assert.Equal(solid && !Solid(x, z, y + 1), there.ContainsKey((0, x, z, y + 1)), $"{seed}: Deckel bei {x}, {z}, {y + 1}");
                Assert.Equal(solid && !Solid(x, z, y - 1), there.ContainsKey((1, x, z, y)), $"{seed}: Unterseite bei {x}, {z}, {y}");
                foreach (var (f, dx, dz) in new[] { (2, 1, 0), (3, -1, 0), (4, 0, 1), (5, 0, -1) })
                {
                    if (x + dx is < 0 or >= N || z + dz is < 0 or >= N) continue; // am Rand der Kachel reichen Schürzen hinunter
                    bool face = there.TryGetValue((f, x, z, y), out int shown);
                    Assert.Equal(solid && !Solid(x + dx, z + dz, y), face, $"{seed}: Seite {f} bei {x}, {z}, {y}");
                    var layers = tile.LayersAt(FarTile.At(x, z));
                    if (!face || y > tile.Ground[FarTile.At(x, z)] || layers.Length == 0) continue;
                    ushort block = layers[^1].Block;
                    for (int k = layers.Length - 1; k >= 0 && y >= layers[k].Low; k--) block = layers[k].Block;
                    // Im Schnee: an Wänden oben zwei Blöcke Firn, sonst Fels oder Firn, nie der Sommerboden
                    if (tile.Top[FarTile.At(x, z)] == BlockIds.Firn)
                    {
                        int firn = BlockRegistry.Get(BlockIds.Firn).TileSide, ground = tile.Ground[FarTile.At(x, z)];
                        if (y > ground - 2 && ground - tile.Ground[FarTile.At(x + dx, z + dz)] >= 4) Assert.Equal(firn, shown, $"{seed}: Firn auf der Wand, Seite {f} bei {x}, {z}, {y}");
                        Assert.True(kinds.All(k => BlockRegistry.Get(k).TileSide != shown), $"{seed}: kein Sommerboden im Schnee, Seite {f} bei {x}, {z}, {y}");
                        continue;
                    }
                    Assert.Equal(BlockRegistry.Get(block).TileSide, shown, $"{seed}: Schicht auf Seite {f} bei {x}, {z}, {y}");
                }
            }
        }
    }

    [Test]
    public static void TrunksStandWhereTheTileSaysAndEndAtTheCrown()
    {
        var tile = Made((_, _) => 120, BlockIds.Sand, level: 0);
        void Tree(int cx, int cz, int under, int crown, int stem)
        {
            int i = FarTile.At(cx, cz);
            (tile.Under[i], tile.Crown[i], tile.Leaves[i], tile.Wood[i], tile.Stem[i]) = ((byte)under, (byte)crown, crown > 0 ? BlockIds.Leaves : (ushort)0, BlockIds.Log, (byte)stem);
        }
        Tree(10, 10, 6, 12, 1 + 8 * 1);  // in der Südostecke seiner Zelle
        Tree(20, 10, 6, 12, 64);         // zwei Blöcke dick
        Tree(30, 10, 5, 0, 0);           // am Rand einer Krone: nur der Stamm
        Tree(40, 10, 0, 12, 0);          // Krone bis zum Boden: kein Stamm zu sehen
        int bark = BlockRegistry.Get(BlockIds.Log).TileSide;
        var trunks = Quads(FarMesher.Build(tile).Opaque, 1).Where(q => q.Tile == bark && q.F >= 2).ToList();
        Assert.Equal(12, trunks.Count, "drei Stämme mit je vier Seiten");
        // Quer steht jede Fläche um den Überstand gegen Nähte vor, in der Höhe gar nicht
        const float lap = ChunkMesher.HorizonLap * 2 + 0.001f;
        Assert.True(trunks.Where(q => q.X0 is >= 20 and < 30).All(q => q.X0 >= 21 - lap && q.X1 <= 22 + lap && q.Z0 >= 21 - lap && q.Z1 <= 22 + lap && q.Y0 == 121 && q.Y1 == 127), "der erste reicht vom Boden bis zur Krone");
        Assert.True(MathF.Abs(trunks.Where(q => q.X0 is >= 39 and < 50).Max(q => q.X1 - q.X0) - 2) <= 2 * lap, "der zweite ist zwei Blöcke dick");
        Assert.True(trunks.Where(q => q.X0 >= 59).All(q => q.X0 < 70 && q.Y0 == 121 && q.Y1 == 126), "der dritte endet, wo die Kachel es sagt");
        // Unter einem breiten Dach ist es in der Mitte dunkler als davor
        for (int z = 40; z < 51; z++)
        for (int x = 40; x < 51; x++) Tree(x, z, 6, 12, 0);
        var mesh = FarMesher.Build(tile).Opaque;
        float Sky(float x, float z) => Enumerable.Range(0, mesh.VertexCount / 4).Where(v => mesh.Positions[v * 12 + 1] == 121 && mesh.Positions[v * 12 + 4] == 121 && mesh.Positions[v * 12 + 7] == 121
            && Enumerable.Range(0, 4).Min(c => mesh.Positions[(v * 4 + c) * 3]) <= x && Enumerable.Range(0, 4).Max(c => mesh.Positions[(v * 4 + c) * 3]) >= x
            && Enumerable.Range(0, 4).Min(c => mesh.Positions[(v * 4 + c) * 3 + 2]) <= z && Enumerable.Range(0, 4).Max(c => mesh.Positions[(v * 4 + c) * 3 + 2]) >= z).Min(v => mesh.SkyLight[v * 4]);
        Assert.True(Sky(91, 91) is > 0.6f and < 0.85f && Sky(5, 5) > 0.95f, $"Schatten unter der Krone: {Sky(91, 91)} gegen {Sky(5, 5)}");
    }

    /// <summary>Nadelbäume laufen nach oben spitz zu: rings um den Stamm niedriger, am Rand noch mehr, darüber eine ein Block breite Spitze. Laubbäume nicht.</summary>
    [Test]
    public static void NeedleTreesEndInATip()
    {
        var tile = Made((_, _) => 120, BlockIds.Sand, level: 0);
        void Tree(int cx, int cz, ushort leaves, ushort log)
        {
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                int i = FarTile.At(cx + x, cz + z);
                (tile.Under[i], tile.Crown[i], tile.Leaves[i]) = ((byte)3, (byte)12, leaves);
                if (x == 0 && z == 0) (tile.Wood[i], tile.Stem[i]) = (log, (byte)(1 + 8 * 1));
            }
        }
        Tree(10, 10, BlockIds.PineLeaves, BlockIds.PineLog);
        Tree(30, 10, BlockIds.Leaves, BlockIds.Log);
        var quads = Quads(FarMesher.Build(tile).Opaque, 2);
        float Top(int cx, int cz) => quads.Where(q => q.F == 0 && q.X1 - q.X0 > 1.5f && q.X0 <= cx * 2 && q.X1 >= cx * 2 + 2 && q.Z0 <= cz * 2 && q.Z1 >= cz * 2 + 2).Max(q => q.Y0);
        Assert.Equal(133f, Top(10, 10), "über dem Stamm so hoch wie vorher");
        Assert.True(Top(11, 10) is 131f or 132f, $"daneben ein, zwei Blöcke niedriger: {Top(11, 10)}");
        Assert.True(Top(12, 10) is 128f or 129f, $"am Rand der Krone fast die halbe Krone niedriger: {Top(12, 10)}");
        Assert.Equal(133f, Top(30, 10), "Laubbäume bleiben rund");
        Assert.Equal(133f, Top(32, 10), "auch am Rand");
        var tip = quads.Where(q => q.F == 0 && q.X1 - q.X0 < 1.5f && q.X0 is >= 20 and < 23 && q.Y0 > 133).ToList();
        Assert.Equal(1, tip.Count, "eine Spitze");
        Assert.Equal(134f, tip[0].Y0, "einen Block über der Zelle");
        Assert.True(!quads.Any(q => q.X0 >= 58 && q.X1 <= 66 && q.Y1 > 133.5f), "keine Spitze auf dem Laubbaum");
    }

    /// <summary>
    /// Hinter dem Komma der Kachelnummer steht, was der Fern-Shader je Block mit der Kachel darf: Bretter weder drehen noch spiegeln, Sand beides, und Laub ist
    /// Laub, auch wenn es sich nicht färbt (Mammutbaum, Akazie).
    /// </summary>
    [Test]
    public static void TilesSayWhatTheShaderMayDoWithThem()
    {
        var tile = Made((_, _) => 120, BlockIds.Sand, level: 0);
        for (int x = 10; x < 14; x++)
        {
            (tile.Crown[FarTile.At(x, 10)], tile.Leaves[FarTile.At(x, 10)]) = ((byte)8, BlockIds.RedwoodLeaves);
            (tile.Crown[FarTile.At(x, 30)], tile.Leaves[FarTile.At(x, 30)]) = ((byte)4, BlockIds.Planks); // ein Dach
        }
        var mesh = FarMesher.Build(tile).Opaque;
        float[] Marks(ushort block) => mesh.Layers.Where(l => TextureAtlas.BaseTile((int)l) == BlockRegistry.Get(block).TileSide).Select(l => l - (int)l).Distinct().ToArray();
        Assert.True(Marks(BlockIds.RedwoodLeaves) is [FarMesher.MarkLeaves], "ungefärbtes Laub");
        Assert.True(Marks(BlockIds.Planks) is [FarMesher.MarkFixed], "Bretter bleiben, wie sie liegen");
        Assert.True(Marks(BlockIds.Sand) is [FarMesher.MarkTurns], "Sand darf sich drehen");
    }

    [Test]
    public static void SidesNobodySeesAreLeftOut()
    {
        var tile = Made((x, z) => 100 + (x * 7 + z * 5) % 30, BlockIds.Stone);
        var key = tile.Key;
        int all = Quads(FarMesher.Build(tile).Opaque, 4).Count;
        // Der Spieler steht südwestlich: Er sieht nur, was nach Westen und Süden zeigt
        int sides = FarMesher.SidesSeen(key, key.MinX - 500, key.MinZ + key.Span + 500, 100);
        var quads = Quads(FarMesher.Build(tile, null, null, sides).Opaque, 4);
        Assert.True(quads.All(q => q.F is 0 or 3 or 4) && quads.Any(q => q.F == 3) && quads.Any(q => q.F == 4) && quads.Count < all, "nur Deckel, West- und Südseiten");
        Assert.Equal(FarMesher.AllSides, FarMesher.SidesSeen(key, key.MinX + 5, key.MinZ + 5, 0), "mitten darin alle");
        Assert.Equal(FarMesher.AllSides & ~1, FarMesher.SidesSeen(key, key.MinX - 50, key.MinZ + 5, 20), "westlich davon keine nach Osten");
    }

    [Test]
    public static void BuildingATileIsQuick()
    {
        var gen = new TerrainGenerator(4711);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        var tiles = Enumerable.Range(0, 14).AsParallel().Select(i => gen.FarTileAt(new FarKey((byte)(i / 2), (int)start.X / FarLand.SpanOf(i / 2) + i % 2, (int)start.Z / FarLand.SpanOf(i / 2)))).ToList();
        foreach (var t in tiles) Recycle(FarMesher.Build(t));
        var report = new List<string>();
        double worst = 0;
        foreach (var level in tiles.GroupBy(t => t.Key.Level))
        {
            double best = double.MaxValue;
            int quads = 0;
            for (int round = 0; round < 12; round++)
            {
                long from = Stopwatch.GetTimestamp();
                quads = 0;
                foreach (var t in level)
                {
                    var built = FarMesher.Build(t);
                    quads += built.Opaque.Indices.Count / 6 + built.Liquid.Indices.Count / 6;
                    Recycle(built);
                }
                best = Math.Min(best, Stopwatch.GetElapsedTime(from).TotalMilliseconds / level.Count());
            }
            worst = Math.Max(worst, best);
            report.Add($"Stufe {level.Key}: {best:0.00} ms, {quads / level.Count()} Rechtecke");
        }
        Console.WriteLine("  Fernland-Netze: " + string.Join("; ", report));
        Assert.True(worst < 40, $"eine Kachel dauert höchstens einige Millisekunden (Bau ohne Optimierung und unter Last einige mehr): {worst:0.0}");
    }

    private static void Recycle((MeshData Opaque, MeshData Liquid) m)
    {
        m.Opaque.Recycle();
        m.Liquid.Recycle();
    }
}
