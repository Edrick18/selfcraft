using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das einfache Netz für die Ferne: deutlich weniger Dreiecke, aber Boden, Häuser und Kronen bleiben dicht.</summary>
public static class FarMeshTests
{
    private static (ChunkMeshResult Near, ChunkMeshResult Far) Both(IChunkSource map, ChunkPos pos)
    {
        var region = ChunkMesher.Region(map, pos);
        return (ChunkMesher.Build(pos, region, map), ChunkMesher.Build(pos, region, map, ChunkMesher.StageFar));
    }

    private static ChunkMeshResult Horizon(IChunkSource map, ChunkPos pos) => ChunkMesher.Build(pos, ChunkMesher.Region(map, pos), map, ChunkMesher.StageHorizon);

    /// <summary>Land um den Startplatz, <paramref name="reach"/> Chunks nach jeder Seite.</summary>
    private static (ChunkMap Map, ChunkPos Home) RealLand(int seed, int reach)
    {
        var gen = new TerrainGenerator(seed);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        var home = new BlockPos(start.X, start.Y, start.Z).Chunk;
        var all = (from x in Enumerable.Range(-reach, 2 * reach + 1) from z in Enumerable.Range(-reach, 2 * reach + 1) from y in Enumerable.Range(0, WorldConstants.ChunkColumnHeight)
            select new ChunkPos(home.X + x, y, home.Z + z)).ToList();
        var made = new Chunk[all.Count];
        Parallel.For(0, all.Count, i => made[i] = gen.Generate(all[i]));
        var map = new ChunkMap();
        foreach (var c in made) map.PutChunk(c);
        return (map, home);
    }

    /// <summary>Runde Möbel sind am Horizont ein Kasten (<see cref="Models.AtHorizon"/>); davor bleiben sie, wie sie sind.</summary>
    [Test]
    public static void BarrelsAreBoxesAtTheHorizon()
    {
        var map = new ChunkMap();
        var pos = new ChunkPos(0, 3, 0);
        var chunk = new Chunk(pos);
        chunk.Set(8, 8, 8, BlockIds.Barrel);
        map.PutChunk(chunk);
        var (near, far) = Both(map, pos);
        Assert.Equal(near.Opaque.Indices.Count, far.Opaque.Indices.Count, "Fass in der Ferne");
        Assert.Equal(12, Horizon(map, pos).Opaque.Indices.Count / 3, "Fass am Horizont");
    }

    /// <summary>
    /// Welche Blockseiten (Richtung in der Reihenfolge oben, unten, +X, −X, +Z, −Z, dann der Block) ein Netz deckt und wie oft. Es zählen Vierecke, die genau auf
    /// Blockgrenzen liegen, bis auf den Überstand am Horizont.
    /// </summary>
    private static Dictionary<(int F, int X, int Y, int Z), (int Times, int Vertex)> Covered(MeshData m)
    {
        var found = new Dictionary<(int, int, int, int), (int, int)>();
        Span<float> lo = stackalloc float[3], hi = stackalloc float[3];
        for (int i = 0; i + 5 < m.Indices.Count; i += 3)
        {
            int v = m.Indices[i];
            for (int k = 1; k < 6; k++) v = Math.Min(v, m.Indices[i + k]);
            if (Enumerable.Range(i, 6).Any(k => m.Indices[k] > v + 3)) continue;
            bool square = true;
            int flat = -1;
            for (int a = 0; a < 3; a++)
            {
                (lo[a], hi[a]) = (float.MaxValue, float.MinValue);
                for (int c = 0; c < 4; c++) (lo[a], hi[a]) = (Math.Min(lo[a], m.Positions[(v + c) * 3 + a]), Math.Max(hi[a], m.Positions[(v + c) * 3 + a]));
                for (int c = 0; c < 4; c++) square &= m.Positions[(v + c) * 3 + a] == lo[a] || m.Positions[(v + c) * 3 + a] == hi[a];
                square &= Math.Abs(lo[a] - MathF.Round(lo[a])) < 0.03f && Math.Abs(hi[a] - MathF.Round(hi[a])) < 0.03f;
                (lo[a], hi[a]) = (MathF.Round(lo[a]), MathF.Round(hi[a]));
                if (lo[a] == hi[a]) (flat, square) = (a, square && flat < 0);
            }
            if (!square || flat < 0) continue;
            // Welche Seite man sieht, sagt der Umlauf des ersten Dreiecks (Godot: im Uhrzeigersinn)
            Vec3d At(int k) => new(m.Positions[m.Indices[i + k] * 3], m.Positions[m.Indices[i + k] * 3 + 1], m.Positions[m.Indices[i + k] * 3 + 2]);
            var (p, q) = (At(1) - At(0), At(2) - At(0));
            double turn = flat == 0 ? p.Y * q.Z - p.Z * q.Y : flat == 1 ? p.Z * q.X - p.X * q.Z : p.X * q.Y - p.Y * q.X;
            int f = (flat == 1 ? 0 : flat == 0 ? 2 : 4) + (turn < 0 ? 0 : 1), back = turn < 0 ? -1 : 0;
            for (int y = (int)lo[1]; y < Math.Max(hi[1], lo[1] + 1); y++)
            for (int z = (int)lo[2]; z < Math.Max(hi[2], lo[2] + 1); z++)
            for (int x = (int)lo[0]; x < Math.Max(hi[0], lo[0] + 1); x++)
            {
                var key = (f, x + (flat == 0 ? back : 0), y + (flat == 1 ? back : 0), z + (flat == 2 ? back : 0));
                found[key] = (found.GetValueOrDefault(key).Item1 + 1, v);
            }
            i += 3;
        }
        return found;
    }

    /// <summary>Je Kachel die Grundbilder, deren Abwandlung sie ist (<see cref="TextureAtlas.BaseTile"/> kennt nicht alle).</summary>
    private static readonly ILookup<int, int> Drawings = (from tile in Enumerable.Range(0, BlockRegistry.TileCount) from variant in Enumerable.Range(0, 3)
        select (Tile: tile, Variant: TextureAtlas.VariantTile(tile, variant)))
        .Concat(from panel in WallPanels.All from part in Enumerable.Range(panel.First, panel.Wide * panel.High) select (Tile: panel.Tile, Variant: part)) // Teile eines Wandbilds
        .ToLookup(p => p.Variant, p => p.Tile);

    private static readonly (int X, int Y, int Z)[] Steps = [(0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>Ab wann welche Stufe genügt, und dass beim Hin und Her an der Grenze nichts neu gebaut wird.</summary>
    [Test]
    public static void StagesHaveSomeSlack()
    {
        int[] Way(params int[] steps)
        {
            int now = ChunkMesher.StageNear;
            return steps.Select(away => now = ChunkMesher.StageAt(away, now)).ToArray();
        }
        Assert.True(Way(0, 3, 4, 5, 4, 3, 4).SequenceEqual([0, 0, 0, 1, 1, 0, 0]), "fern");
        Assert.True(Way(8, 9, 8, 9, 8, 7, 8, 9, 4, 3).SequenceEqual([1, 2, 2, 2, 2, 1, 1, 2, 1, 0]), "Horizont");
        Assert.Equal(ChunkMesher.StageHorizon, ChunkMesher.StageAt(16, ChunkMesher.StageNear), "gleich beim ersten Mal");
    }

    /// <summary>Am Horizont ist das Land dicht: Jede offene Seite eines vollen Blocks ist genau einmal gedeckt, keine zu viel, auch über die Grenzen der Rechtecke hinweg.</summary>
    [Test]
    public static void HorizonCoversExactlyTheSameLand()
    {
        long sides = 0, quads = 0;
        foreach (int seed in new[] { 777, 4242 })
        {
            var (map, home) = RealLand(seed, 2);
            foreach (var pos in from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(-1, 3) from y in Enumerable.Range(1, 6) select new ChunkPos(home.X + x, y, home.Z + z))
            {
                var mesh = Horizon(map, pos).Opaque;
                var covered = Covered(mesh);
                var o = pos.Origin;
                bool Full(int x, int y, int z) => BlockRegistry.IsOpaque(map.GetBlock(new BlockPos(o.X + x, o.Y + y, o.Z + z)));
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                {
                    if (!Full(x, y, z)) continue;
                    for (int f = 0; f < 6; f++)
                    {
                        bool open = !Full(x + Steps[f].X, y + Steps[f].Y, z + Steps[f].Z);
                        int times = covered.GetValueOrDefault((f, x, y, z)).Times;
                        if (times != (open ? 1 : 0)) throw new Exception($"Startzahl {seed}, {pos}, Block ({x}, {y}, {z}), Seite {f}: {times} mal gedeckt, offen: {open}");
                        if (open) sides++;
                    }
                }
                quads += mesh.Indices.Count / 6;
            }
        }
        Assert.True(sides > 100000 && quads * 3 < sides * 2, $"{sides} Seiten in {quads} Flächen");
    }

    /// <summary>Ein Rechteck zeigt überall die Kachel und (fast) das Klima der Blöcke, die es deckt, und zusammen ist das Land so hell wie vorher.</summary>
    [Test]
    public static void HorizonKeepsTheColorsOfTheLand()
    {
        var (map, home) = RealLand(777, 2);
        double before = 0, after = 0;
        long same = 0;
        foreach (var pos in from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(-1, 3) from y in Enumerable.Range(2, 4) select new ChunkPos(home.X + x, y, home.Z + z))
        {
            var (fine, coarse) = (Both(map, pos).Far.Opaque, Horizon(map, pos).Opaque);
            var there = Covered(fine);
            foreach (var (side, (_, v)) in Covered(coarse))
            {
                var id = map.GetBlock(new BlockPos(pos.Origin.X + side.X, pos.Origin.Y + side.Y, pos.Origin.Z + side.Z));
                if (!there.TryGetValue(side, out var old) || BlockRegistry.IsCutout(id) || TextureAtlas.Orientation((int)fine.Layers[old.Vertex]) == 3) continue;
                var (was, now) = ((int)fine.Layers[old.Vertex], (int)coarse.Layers[v]);
                Assert.True(Drawings[was].Intersect(Drawings[now]).Any(), $"{pos} {side}: Kachel {was} wird {now}");
                (int a, int b) = ((int)fine.Tints[old.Vertex], (int)coarse.Tints[v]);
                Assert.True(a == b || a > 1 && b > 1 && Math.Abs(a / ColumnClimate.PatchFactor - b / ColumnClimate.PatchFactor) <= 4 && Math.Abs((a - 1 & 255) - (b - 1 & 255)) <= 4
                    && Math.Abs((a - 1 >> 8 & 255) - (b - 1 >> 8 & 255)) <= 6, $"{pos} {side}: Klima {a} wird {b}");
                for (int c = 0; c < 4; c++) (before, after) = (before + fine.Shades[old.Vertex + c] * fine.SkyLight[old.Vertex + c], after + coarse.Shades[v + c] * coarse.SkyLight[v + c]);
                same++;
            }
        }
        Assert.True(same > 20000 && Math.Abs(after / before - 1) < 0.03, $"{same} Seiten, Helligkeit {after / before:0.000}");
    }

    /// <summary>Am Horizont stehen Häuser noch ganz da: Fenster, Wasser, Treppen, Zäune, Dächer und Lampen wie vorher, die Wände nur in größeren Flächen.</summary>
    [Test]
    public static void HousesStandAtTheHorizon()
    {
        ushort stairs = Enumerable.Range(BlockIds.ShapesFrom, 4000).Select(i => (ushort)i).First(Shapes.Is), roof = Enumerable.Range(BlockIds.RoofsFrom, 4000).Select(i => (ushort)i).First(Roofs.Is);
        var parts = new (BlockPos At, ushort Id)[] { (new(20, 96, 8), stairs), (new(22, 97, 8), roof), (new(24, 96, 8), BlockIds.Torch), (new(26, 96, 8), BlockIds.LampFrom), (new(28, 96, 8), BlockIds.WattleFence),
            (new(20, 96, 14), BlockIds.RoughFence), (new(22, 96, 14), BlockIds.StoneFence), (new(24, 96, 14), BlockIds.BoardGate), (new(26, 96, 14), BlockIds.IronFence) };
        var map = Flat(m =>
        {
            for (int x = 4; x < 12; x++)
            for (int z = 4; z < 12; z++)
                if (x is 4 or 11 || z is 4 or 11)
                    for (int y = 96; y < 100; y++) m.SetBlock(new BlockPos(x, y, z), y == 98 && x % 3 == 0 ? Glazing.Pane : BlockIds.Planks);
            foreach (var (at, id) in parts) m.SetBlock(at, id);
            m.SetBlock(new BlockPos(20, 96, 20), BlockIds.Water);
        });
        var pos = new ChunkPos(0, 3, 0);
        var (near, far) = (Both(map, pos).Near, Horizon(map, pos));
        Assert.True(!near.Glass.IsEmpty && near.Glass.Positions.SequenceEqual(far.Glass.Positions), "Glas gleich");
        Assert.True(!near.Liquid.IsEmpty && near.Liquid.Positions.SequenceEqual(far.Liquid.Positions), "Wasser gleich");
        List<(float, float, float)> Corners(MeshData m, BlockPos at)
        {
            var list = new List<(float, float, float)>();
            for (int v = 0; v < m.VertexCount; v++)
                if (m.Positions[v * 3] >= at.X - 0.5f && m.Positions[v * 3] <= at.X + 1.4f && m.Positions[v * 3 + 2] >= at.Z - 0.5f && m.Positions[v * 3 + 2] <= at.Z + 1.5f)
                    list.Add((m.Positions[v * 3], m.Positions[v * 3 + 1], m.Positions[v * 3 + 2]));
            list.Sort();
            return list;
        }
        foreach (var (at, id) in parts)
        {
            var was = Corners(near.Opaque, at);
            Assert.True(was.Count >= 8 && was.SequenceEqual(Corners(far.Opaque, at)), $"{BlockRegistry.Get(id).Name} unverändert ({was.Count} Ecken)");
        }
        var walls = Covered(near.Opaque).Keys.Where(k => k.Y < 4 && k.X < 12).ToHashSet();
        Assert.True(walls.Count > 150 && walls.SetEquals(Covered(far.Opaque).Keys.Where(k => k.Y < 4 && k.X < 12)), "Wände dicht");
        Assert.True(far.Opaque.VertexCount < near.Opaque.VertexCount, "und in größeren Flächen");
    }

    /// <summary>Was am Horizont wegfällt und was nicht: Gras, Farn, Geröll und Tang gehen, das Feld, der Kaktus und der liegende Stamm bleiben; Tang lässt sein Wasser zurück.</summary>
    [Test]
    public static void OnlySmallWildThingsVanishAtTheHorizon()
    {
        int Left(ushort id)
        {
            var with = Horizon(Flat(m => m.SetBlock(new BlockPos(8, 96, 8), id)), new ChunkPos(0, 3, 0));
            return with.Opaque.VertexCount;
        }
        foreach (ushort id in new[] { BlockIds.TallGrass, BlockIds.Fern, BlockIds.Shrub, BlockIds.Flower0, BlockIds.Rubble0, BlockIds.Reed, BlockIds.GlowShroom, BlockIds.Stump0 })
            Assert.Equal(0, Left(id), BlockRegistry.Get(id).Name + " fällt weg");
        foreach (ushort id in new[] { BlockIds.Wheat0, BlockIds.CactusStem, BlockIds.FallenLog0, BlockIds.Torch }) Assert.True(Left(id) > 0, BlockRegistry.Get(id).Name + " bleibt");
        ushort weed = Enumerable.Range(BlockIds.WaterlifeFrom, 60).Select(i => (ushort)i).First(Waterlife.Is);
        var pond = Horizon(Flat(m => m.SetBlock(new BlockPos(8, 96, 8), weed)), new ChunkPos(0, 3, 0));
        Assert.True(pond.Opaque.IsEmpty && !pond.Liquid.IsEmpty, "vom Tang bleibt das Wasser");
    }

    /// <summary>Wo am Horizont Halme wegfallen, trägt der Boden, wie dicht sie standen; kahler Boden, Schnee und Stein tragen nichts.</summary>
    [Test]
    public static void GroundRemembersItsGrassAtTheHorizon()
    {
        Assert.True(BlockRegistry.TileCount < ChunkMesher.GrowthFrom, "keine Kachel hat so eine Nummer");
        ChunkMap Meadow(bool grown) => Flat(m =>
        {
            for (int x = 0; x < 32; x++)
            for (int z = 0; z < 32; z++)
            {
                m.SetBlock(new BlockPos(x, 96, z), x < 24 ? BlockIds.Grass : BlockIds.Granite);
                if (grown && (x < 8 || x < 16 && (x + z) % 2 == 0)) m.SetBlock(new BlockPos(x, 97, z), z < 8 ? BlockIds.Reed : BlockIds.TallGrass);
            }
        });
        var map = Meadow(grown: true);
        var m = Horizon(map, new ChunkPos(0, 3, 0)).Opaque;
        var top = Covered(m).Where(s => s.Key.F == 0 && s.Key.Y == 0).ToDictionary(s => (s.Key.X, s.Key.Z), s => s.Value.Vertex < m.Covers.Count ? m.Covers[s.Value.Vertex] : 0);
        Assert.Equal(1024, top.Count, "der Boden ist dicht");
        float Dense(int x, int z = 16) => top[(x, z)] < ChunkMesher.GrowthFrom ? 0 : (top[(x, z)] - ChunkMesher.GrowthFrom) / ChunkMesher.GrowthSteps;
        Assert.True(Dense(3) > 0.9f && Dense(3, 3) > 0.9f, $"dichtes Gras: {Dense(3)}, Schilf: {Dense(3, 3)}");
        Assert.True(Dense(11) is > 0.35f and < 0.65f, $"halb so dicht: {Dense(11)}");
        Assert.True(Dense(20) < 0.05f && Dense(28) == 0, $"kahl {Dense(20)}, Stein {Dense(28)}");
        int bare = Horizon(Meadow(grown: false), new ChunkPos(0, 3, 0)).Opaque.Indices.Count / 6;
        Assert.True(m.Indices.Count / 6 <= bare + 12, $"das Gras kostet kaum Flächen: {m.Indices.Count / 6}, kahl {bare}");
        Assert.True(Both(map, new ChunkPos(0, 3, 0)).Far.Opaque.Covers.Count == 0, "davor stehen die Halme selbst");
    }

    /// <summary>Unter einer Schneedecke malt der Boden den Schnee gleich mit, sie braucht keine eigenen Flächen mehr.</summary>
    [Test]
    public static void SnowLiesOnTheGroundAtTheHorizon()
    {
        var map = Flat(m =>
        {
            for (int x = 0; x < 32; x++)
            for (int z = 0; z < 32; z++)
            {
                m.SetBlock(new BlockPos(x, 96, z), BlockIds.Grass);
                if (x < 16) m.SetBlock(new BlockPos(x, 97, z), BlockIds.SnowLayer);
            }
        });
        var m = Horizon(map, new ChunkPos(0, 3, 0)).Opaque;
        var top = Covered(m).Where(s => s.Key.F == 0 && s.Key.Y == 0).ToList();
        Assert.Equal(1024, top.Count, "der Boden ist dicht");
        Assert.True(top.All(s => (int)m.Layers[s.Value.Vertex] == BlockRegistry.TileSnow == s.Key.X < 16 && (m.Tints[s.Value.Vertex] == 0 || s.Key.X >= 16)), "weiß, wo Schnee liegt, und nur dort");
        Assert.True(m.Indices.Count / 6 < 80, $"in wenigen Flächen ({m.Indices.Count / 6})");
    }

    private static ChunkMap Flat(Action<ChunkMap> build)
    {
        var map = new ChunkMap();
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Granite : BlockIds.Air));
        build(map);
        return map;
    }

    /// <summary>Wer ein Haus baut, sieht es aus der Ferne genau so: Volle Blöcke, Stufen, Wasser und Glas bleiben, wie sie sind.</summary>
    [Test]
    public static void BuildingsLookTheSame()
    {
        var map = Flat(m =>
        {
            for (int x = 4; x < 12; x++)
            for (int z = 4; z < 12; z++)
            {
                m.SetBlock(new BlockPos(x, 96, z), BlockIds.Dirt);
                if (x is 4 or 11 || z is 4 or 11)
                    for (int y = 97; y < 100; y++) m.SetBlock(new BlockPos(x, y, z), y == 98 && x % 3 == 0 ? Glazing.Pane : BlockIds.Planks);
            }
            m.SetBlock(new BlockPos(20, 96, 20), BlockIds.Water);
            m.SetBlock(new BlockPos(22, 96, 20), BlockIds.Torch);
        });
        var (near, far) = Both(map, new ChunkPos(0, 3, 0));
        Assert.True(near.Opaque.Indices.Count > 1000, "es steht wirklich etwas da");
        Assert.True(near.Opaque.Indices.SequenceEqual(far.Opaque.Indices) && near.Opaque.Positions.SequenceEqual(far.Opaque.Positions), "feste Teile gleich");
        Assert.True(near.Liquid.Positions.SequenceEqual(far.Liquid.Positions), "Wasser gleich");
        Assert.True(near.Glass.Positions.SequenceEqual(far.Glass.Positions), "Glas gleich");
    }

    /// <summary>Hohes Gras steht weiter da, nur ohne die Halme am Boden; lose Steine fallen weg.</summary>
    [Test]
    public static void GrassStaysAndPebblesGo()
    {
        var grass = Both(Flat(m => m.SetBlock(new BlockPos(8, 96, 8), BlockIds.TallGrass)), new ChunkPos(0, 3, 0));
        var bare = Both(Flat(_ => { }), new ChunkPos(0, 3, 0));
        int near = (grass.Near.Opaque.Indices.Count - bare.Near.Opaque.Indices.Count) / 3, far = (grass.Far.Opaque.Indices.Count - bare.Far.Opaque.Indices.Count) / 3;
        Assert.True(far is >= 12 and <= 24 && near == far + 4, $"Büschel {near} Dreiecke, aus der Ferne {far}"); // drei Flächen aus einer oder zwei Kacheln, zweiseitig
        var stone = Both(Flat(m => m.SetBlock(new BlockPos(8, 96, 8), BlockIds.QuartzHanging)), new ChunkPos(0, 3, 0));
        Assert.True(stone.Near.Glass.VertexCount > 0 && stone.Far.Glass.VertexCount == 0 && stone.Far.Opaque.VertexCount == bare.Far.Opaque.VertexCount, "Kleinkram fällt weg"); // Kristalle stehen im durchscheinenden Netz
    }

    /// <summary>Tief im Wasser fällt der Bewuchs weg, dicht unter der Fläche bleibt er; das Wasser selbst ist aus der Ferne dasselbe.</summary>
    [Test]
    public static void DeepGrowthGoesAndShallowGrowthStays()
    {
        (ChunkMeshResult Near, ChunkMeshResult Far) Pool(int growsAt) => Both(Flat(m =>
        {
            for (int y = 96; y < 106; y++) m.SetBlock(new BlockPos(8, y, 8), y == growsAt ? BlockIds.SugarKelp : BlockIds.Water);
        }), new ChunkPos(0, 3, 0));
        var (deep, shallow, bare) = (Pool(96), Pool(102), Pool(-1));
        Assert.True(deep.Near.Opaque.VertexCount > bare.Near.Opaque.VertexCount && deep.Far.Opaque.VertexCount == bare.Far.Opaque.VertexCount, "neun Blöcke tief: nur aus der Nähe");
        Assert.True(shallow.Far.Opaque.VertexCount > bare.Far.Opaque.VertexCount && shallow.Far.Opaque.VertexCount == shallow.Near.Opaque.VertexCount, "drei Blöcke unter der Fläche: auch aus der Ferne");
        foreach (var (near, far) in new[] { deep, shallow }) Assert.True(near.Liquid.Positions.SequenceEqual(far.Liquid.Positions), "Wasser gleich");
    }

    /// <summary>Eine Krone ohne ihre inneren Seiten hat außen noch jede Fläche.</summary>
    [Test]
    public static void CrownsStayClosed()
    {
        const int a = 8, b = 14;
        var map = Flat(m =>
        {
            for (int y = 100; y < 100 + b - a; y++)
            for (int z = a; z < b; z++)
            for (int x = a; x < b; x++) m.SetBlock(new BlockPos(x, y, z), BlockIds.Leaves);
        });
        var (near, far) = Both(map, new ChunkPos(0, 3, 0));
        var p = far.Opaque.Positions;
        var hull = new HashSet<(int, int, int, int)>();
        for (int i = 0; i + 2 < far.Opaque.Indices.Count; i += 3)
        {
            int u = far.Opaque.Indices[i], v = far.Opaque.Indices[i + 1], w = far.Opaque.Indices[i + 2];
            for (int axis = 0; axis < 3; axis++)
            {
                float at = p[u * 3 + axis];
                float lo = axis == 1 ? 4 : a, hi = lo + b - a;
                if (at != p[v * 3 + axis] || at != p[w * 3 + axis] || at != lo && at != hi) continue;
                int o1 = (axis + 1) % 3, o2 = (axis + 2) % 3;
                hull.Add((axis, at == lo ? 0 : 1, (int)MathF.Floor((p[u * 3 + o1] + p[v * 3 + o1] + p[w * 3 + o1]) / 3), (int)MathF.Floor((p[u * 3 + o2] + p[v * 3 + o2] + p[w * 3 + o2]) / 3)));
            }
        }
        Assert.Equal(6 * (b - a) * (b - a), hull.Count, "Außenflächen der Krone");
        Assert.True(far.Opaque.Indices.Count * 2 < near.Opaque.Indices.Count, $"weniger als halb so viel ({far.Opaque.Indices.Count / 3} statt {near.Opaque.Indices.Count / 3})");
    }

    /// <summary>Netze entstehen in den Listen und Ausschnitten ihrer Vorgänger; im Ergebnis darf man das nicht merken.</summary>
    [Test]
    public static void ReusedMeshesStayTheSame()
    {
        var gen = new TerrainGenerator(777);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        var home = new BlockPos(start.X, start.Y, start.Z).Chunk;
        var map = new ChunkMap();
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++) map.PutChunk(gen.Generate(new ChunkPos(home.X + dx, y, home.Z + dz)));
        for (int x = 0; x < 6; x++) map.SetBlock(new BlockPos(start.X + x, start.Y + 2, start.Z), x % 2 == 0 ? Glazing.Pane : BlockIds.Torch);
        var firm = Enumerable.Range(0, BlockRegistry.TileCount).Select(t => TextureAtlas.BuildTileRgba(t).Where((_, i) => i % 4 == 3).All(a => a > 127)).ToArray();
        List<float>[] Lists(MeshData m) => [m.Positions, m.Normals, m.Uvs, m.Layers, m.Tints, m.Shades, m.SkyLight, m.BlockLight, m.Cool, m.Steady, m.Stain, m.Wind, m.Covers];
        var fresh = new List<(ChunkMeshResult Mesh, MeshParts Parts)>();
        for (int i = 0; i < 3 * WorldConstants.ChunkColumnHeight; i++)
        {
            var pos = new ChunkPos(home.X, i / 3, home.Z);
            var mesh = ChunkMesher.Build(pos, ChunkMesher.Region(map, pos), map, i % 3); // jede Stufe
            fresh.Add((mesh, MeshParts.Of(mesh.Opaque, firm)));
        }
        Assert.True(fresh.Any(f => !f.Mesh.Glass.IsEmpty) && fresh.Any(f => f.Mesh.Opaque.IsEmpty) && fresh.Sum(f => f.Mesh.Opaque.VertexCount) > 10000, "volle, leere und verglaste Netze sind dabei");
        var reused = new MeshParts.Reused(); // wie im Spiel: dieselben Listen für ein Netz nach dem anderen
        for (int round = 0; round < 3; round++)
        for (int i = 0; i < fresh.Count; i++)
        {
            int y = round == 1 ? i : fresh.Count - 1 - i; // Luft nach Land und Land nach Luft
            var pos = new ChunkPos(home.X, y / 3, home.Z);
            var region = ChunkMesher.Region(map, pos);
            var mesh = ChunkMesher.Build(pos, region, map, y % 3);
            var parts = MeshParts.Of(mesh.Opaque, firm);
            foreach (var (now, then) in new[] { (mesh.Opaque, fresh[y].Mesh.Opaque), (mesh.Liquid, fresh[y].Mesh.Liquid), (mesh.Glass, fresh[y].Mesh.Glass) })
                Assert.True(now.Indices.SequenceEqual(then.Indices) && Lists(now).Zip(Lists(then)).All(l => l.First.SequenceEqual(l.Second)), $"{pos}, Runde {round}: Reste des Vorgängers");
            foreach (var (now, then) in new[] { (parts.Firm, fresh[y].Parts.Firm), (parts.Both, fresh[y].Parts.Both), (parts.Tufts, fresh[y].Parts.Tufts), (parts.Loose, fresh[y].Parts.Loose) })
                Assert.True(now.Vertices.SequenceEqual(then.Vertices) && now.Indices.SequenceEqual(then.Indices), $"{pos}, Runde {round}: anders sortiert");
            reused.Sort(mesh.Opaque, firm);
            Assert.True(reused.FirmVertices.SequenceEqual(parts.Firm.Vertices) && reused.FirmIndices.SequenceEqual(parts.Firm.Indices)
                && reused.BothVertices.SequenceEqual(parts.Both.Vertices) && reused.BothIndices.SequenceEqual(parts.Both.Indices)
                && reused.TuftVertices.SequenceEqual(parts.Tufts.Vertices) && reused.TuftIndices.SequenceEqual(parts.Tufts.Indices)
                && reused.LooseVertices.SequenceEqual(parts.Loose.Vertices) && reused.LooseIndices.SequenceEqual(parts.Loose.Indices), $"{pos}, Runde {round}: in alten Listen anders");
            mesh.Opaque.Recycle();
            mesh.Liquid.Recycle();
            region.Recycle();
        }
    }

    /// <summary>In echtem Gelände fällt über die Hälfte der Dreiecke weg, der Umriss bleibt. Hohes Gras zählt für sich: Es steht fern fast wie nah, sonst sähe man die Grenze.</summary>
    [Test]
    public static void RealLandGetsMuchLighter()
    {
        var gen = new TerrainGenerator(777);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        int cx = start.X >> 5, cz = start.Z >> 5;
        var map = new ChunkMap();
        var all = (from x in Enumerable.Range(-3, 7) from z in Enumerable.Range(-3, 7) from y in Enumerable.Range(0, WorldConstants.ChunkColumnHeight) select new ChunkPos(cx + x, y, cz + z)).ToList();
        var made = new Chunk[all.Count];
        Parallel.For(0, all.Count, i => made[i] = gen.Generate(all[i]));
        foreach (var c in made) map.PutChunk(c);
        long near = 0, far = 0, least = 0, nearGrass = 0, farGrass = 0;
        static int Tufts(MeshData m) => m.Indices.Count(i => GrassTufts.IsTile((int)m.Layers[i])) / 3;
        Parallel.ForEach(all.Where(p => Math.Abs(p.X - cx) <= 2 && Math.Abs(p.Z - cz) <= 2), pos =>
        {
            var (n, f) = Both(map, pos);
            int tufts = Tufts(n.Opaque), away = Tufts(f.Opaque);
            Interlocked.Add(ref nearGrass, tufts);
            Interlocked.Add(ref farGrass, away);
            Interlocked.Add(ref near, (n.Opaque.Indices.Count + n.Glass.Indices.Count) / 3 - tufts); // samt Kristallen
            Interlocked.Add(ref far, (f.Opaque.Indices.Count + f.Glass.Indices.Count) / 3 - away);
            Interlocked.Add(ref least, Horizon(map, pos).Opaque.Indices.Count / 3);
            if (f.Opaque.VertexCount == 0) return;
            if (n.Opaque.VertexCount == 0) throw new Exception($"{pos}: Fernnetz ohne Nahnetz");
        });
        Assert.True(far > 10000 && far * 2 < near, $"nah {near}, fern {far} Dreiecke");
        Assert.True(farGrass > 10000 && farGrass < nearGrass && farGrass * 8 < far, $"hohes Gras: nah {nearGrass}, fern {farGrass} Dreiecke");
        Assert.True(least > 1000 && least * 3 < far, $"fern {far}, am Horizont {least} Dreiecke");
    }

    /// <summary>Am Horizont ist fast alles fest, auch das Laub: Dann zeichnet die Grafikkarte es ohne Lücken und ohne Wind.</summary>
    [Test]
    public static void CrownsAreFirmAtTheHorizon()
    {
        var (map, home) = RealLand(777, 1);
        var firm = Enumerable.Range(0, BlockRegistry.TileCount).Select(t => ChunkMesher.LeafTiles[t] || TextureAtlas.BuildTileRgba(t).Where((_, i) => i % 4 == 3).All(a => a > 127)).ToArray();
        long solid = 0, rest = 0, leaves = 0;
        for (int y = 2; y <= home.Y + 1; y++)
        {
            var all = Horizon(map, new ChunkPos(home.X, y, home.Z)).Opaque;
            var parts = MeshParts.Of(all, firm);
            solid += parts.Firm.Indices.Length;
            rest += parts.Both.Indices.Length + parts.Tufts.Indices.Length + parts.Loose.Indices.Length;
            leaves += parts.Firm.Vertices.Count(v => ChunkMesher.LeafTiles[(int)all.Layers[v]]);
        }
        Assert.True(solid > 3000 && leaves > 500 && rest * 10 < solid, $"{solid / 3} fest, {rest / 3} nicht, {leaves} Ecken Laub");
    }

    /// <summary>Festes und Schwankendes ergeben zusammen genau das ganze Netz; im Festen ist nichts, was sich bewegt oder Löcher hat.</summary>
    [Test]
    public static void TheFirmPartHoldsNothingThatMoves()
    {
        var gen = new TerrainGenerator(777);
        var start = gen.FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
        var home = new BlockPos(start.X, start.Y, start.Z).Chunk;
        var map = new ChunkMap();
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++) map.PutChunk(gen.Generate(new ChunkPos(home.X + dx, y, home.Z + dz)));
        var firm = Enumerable.Range(0, BlockRegistry.TileCount).Select(t => TextureAtlas.BuildTileRgba(t).Where((_, i) => i % 4 == 3).All(a => a > 127)).ToArray();
        long solid = 0, rest = 0, sided = 0, tufts = 0;
        for (int y = 2; y <= home.Y + 1; y++)
        {
            var all = ChunkMesher.Build(map, new ChunkPos(home.X, y, home.Z)).Opaque;
            var parts = MeshParts.Of(all, firm);
            var (a, both, grass, one) = (parts.Firm, parts.Both, parts.Tufts, parts.Loose);
            Assert.Equal(all.Indices.Count, a.Indices.Length + 2 * (both.Indices.Length + grass.Indices.Length) + one.Indices.Length, "keine Fläche verloren, zweiseitige zählen einmal");
            Assert.Equal(all.VertexCount, a.Vertices.Length + both.Vertices.Length + grass.Vertices.Length + one.Vertices.Length, "keine Ecke verloren");
            Assert.True(a.Vertices.All(v => (v >= all.Wind.Count || all.Wind[v] == 0) && all.Tints[v] >= 0 && firm[(int)all.Layers[v]]), "nur Festes");
            Assert.True(grass.Vertices.All(v => GrassTufts.IsTile((int)all.Layers[v])) && !one.Vertices.Concat(a.Vertices).Concat(both.Vertices).Any(v => GrassTufts.IsTile((int)all.Layers[v])), "hohes Gras steht vollständig und allein in seinem Teil");
            var joined = MeshParts.Of(all, firm, false);
            Assert.True(joined.Tufts.Indices.Length == 0 && joined.Both.Indices.Length == both.Indices.Length + grass.Indices.Length && joined.Both.Vertices.Length == both.Vertices.Length + grass.Vertices.Length, "auf Wunsch beides in einem Stück");
            // Jede Ecke mit allem, was sie trägt; die Summe der Prüfzahlen hängt nicht von der Reihenfolge ab
            static ulong Corners(MeshData m, MeshParts.Part? part)
            {
                ulong sum = 0;
                foreach (int index in part?.Indices ?? [.. m.Indices])
                {
                    int i = part?.Vertices[index] ?? index;
                    ulong h = 14695981039346656037;
                    foreach (float v in (ReadOnlySpan<float>)[m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2], m.Uvs[i * 2], m.Uvs[i * 2 + 1], m.Layers[i], m.Tints[i], m.Shades[i], m.SkyLight[i],
                        m.BlockLight[i], i < m.Covers.Count ? m.Covers[i] : 0, i < m.Wind.Count ? m.Wind[i] : 0]) h = (h ^ BitConverter.SingleToUInt32Bits(v + 0f)) * 1099511628211;
                    sum += h ^ h >> 29;
                }
                return sum;
            }
            Assert.Equal(Corners(all, null), Corners(all, a) + 2 * (Corners(all, both) + Corners(all, grass)) + Corners(all, one), "jede Ecke behält alles, was sie trägt");
            solid += a.Indices.Length / 3;
            sided += both.Indices.Length / 3;
            tufts += grass.Indices.Length / 3;
            rest += one.Indices.Length / 3;
        }
        Assert.True(solid > 5000 && rest > 5000 && sided > 1000 && tufts > 100, $"alles kommt vor: {solid} fest, {rest} nicht, {sided} zweiseitig, {tufts} hohes Gras");
    }
}
