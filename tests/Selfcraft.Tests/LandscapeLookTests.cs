using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Aussehen der Natur: Bewuchs in Flecken statt in Reihen, gebrochene Felswände mit Ranken, der Saum der Wiese, ruhige Grasnarbe, durchscheinende Kristalle.</summary>
public static class LandscapeLookTests
{
    private const int C = WorldConstants.WorldCenter, Size = TextureAtlas.TileSize;

    private static TerrainGenerator Gen(int seed = 4711) => new(seed) { MeanTemperature = (_, _) => 11, Start = (C, C) };

    /// <summary>Die Blöcke einer Stichprobe von Säulen: Boden, Höhe und was darauf steht, aus erzeugten Chunks.</summary>
    private static List<(int X, int Z, int H, ushort Ground, ushort On)[]> Patches(TerrainGenerator gen, int chunks, int apart)
    {
        var all = new System.Collections.Concurrent.ConcurrentBag<(int X, int Z, int H, ushort Ground, ushort On)[]>();
        Parallel.For(0, chunks * chunks, n =>
        {
            int cx = (C >> 5) + (n % chunks - chunks / 2) * apart, cz = (C >> 5) + (n / chunks - chunks / 2) * apart;
            var made = new Dictionary<int, Chunk>();
            ushort At(int i, int y, int j)
            {
                if (!made.TryGetValue(y >> 5, out var chunk)) made[y >> 5] = chunk = gen.Generate(new ChunkPos(cx, y >> 5, cz));
                return chunk.Get(i, y & 31, j);
            }
            var columns = new (int, int, int, ushort, ushort)[32 * 32];
            for (int j = 0; j < 32; j++)
            for (int i = 0; i < 32; i++)
            {
                int x = cx * 32 + i, z = cz * 32 + j, h = gen.SurfaceHeight(x, z);
                columns[j * 32 + i] = (x, z, h, At(i, h, j), At(i, h + 1, j));
            }
            all.Add(columns);
        });
        return [.. all];
    }

    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Hohes Gras stand an jeder Stufenkante und zog Heckenreihen über die Hänge; jetzt steht es dort so dicht wie daneben, aber in dichten und kahlen Flecken.</summary>
    [Test]
    public static void GrassGrowsInPatchesNotAlongSteps()
    {
        var gen = Gen();
        int onStep = 0, steps = 0, onFlat = 0, flats = 0;
        var cells = new List<double>();
        foreach (var patch in Patches(gen, 10, 7))
            for (int cell = 0; cell < 16; cell++)
            {
                int seen = 0, tall = 0;
                for (int j = 0; j < 8; j++)
                for (int i = 0; i < 8; i++)
                {
                    var (x, z, h, ground, on) = patch[(cell / 4 * 8 + j) * 32 + cell % 4 * 8 + i];
                    if (!BlockIds.IsSward(ground) || gen.Forest01(x, z) > 0.4) continue;
                    bool grass = on == BlockIds.TallGrass;
                    if (Beside.Any(d => System.Math.Abs(gen.SurfaceHeight(x + d.X, z + d.Z) - h) == 1)) { steps++; if (grass) onStep++; }
                    else { flats++; if (grass) onFlat++; }
                    seen++;
                    if (grass) tall++;
                }
                if (seen > 50) cells.Add(tall / (double)seen);
            }
        double stepShare = onStep / (double)steps, flatShare = onFlat / (double)flats;
        Assert.True(steps > 2000 && flats > 2000, $"genug Säulen ({steps} an Stufen, {flats} eben)");
        Assert.True(flatShare > 0.15 && stepShare > flatShare * 0.7 && stepShare < flatShare * 1.3, $"an Stufen {stepShare:0.00}, eben {flatShare:0.00}");
        cells.Sort();
        double bare = cells[cells.Count / 10], lush = cells[cells.Count * 9 / 10];
        Assert.True(bare < 0.25 && lush > 0.55, $"kahle Flecken {bare:0.00}, dichte {lush:0.00}");
    }

    /// <summary>Im Dickicht und auf Felskanten stehen auch auf offenem Land Büsche und Farn, aber die Wiese verbuscht nicht.</summary>
    [Test]
    public static void ThicketsHoldBushesAndFerns()
    {
        var gen = Gen();
        int open = 0, shrubs = 0, ferns = 0, rims = 0, rimShrubs = 0;
        foreach (var (x, z, h, ground, on) in Patches(gen, 14, 11).SelectMany(p => p))
        {
            if (!BlockIds.IsSward(ground) || gen.Forest01(x, z) > 0.3 || gen.IsSteppe(x, z)) continue;
            bool rim = Beside.Any(d => h - gen.SurfaceHeight(x + d.X, z + d.Z) >= TerrainGenerator.BareDrop);
            if (rim) { rims++; if (on == BlockIds.Shrub) rimShrubs++; continue; }
            open++;
            if (on == BlockIds.Shrub) shrubs++;
            if (Selfcraft.Core.Content.JoineryIds.IsFern(on)) ferns++;
        }
        double shrub = shrubs / (double)open, fern = ferns / (double)open, rimShrub = rimShrubs / (double)System.Math.Max(1, rims);
        Assert.True(open > 8000 && shrub is > 0.005 and < 0.05 && fern is > 0.002 and < 0.04, $"offenes Land ({open}): {shrub:P1} Büsche, {fern:P1} Farn");
        Assert.True(rims > 100 && rimShrub > 0.1, $"Felskanten ({rims}): {rimShrub:P1} Büsche");
    }

    /// <summary>
    /// Ranken unter Felskanten hängen an einer Wand, auf deren Seite sie gezeichnet sind, und nur in Luft. Die Nachbarsäule gehört immer zum selben Chunk, denn sie werden je Chunk gesetzt.
    /// </summary>
    [Test]
    public static void CreepersHangOnTheRock()
    {
        var gen = Gen();
        int vines = 0;
        // steile Stellen suchen, dann nur deren Chunks erzeugen
        var steep = new HashSet<ChunkPos>();
        for (int dz = -2400; dz < 2400 && steep.Count < 60; dz += 11)
        for (int dx = -2400; dx < 2400 && steep.Count < 60; dx += 11)
        {
            int x = C + dx, z = C + dz, h = gen.SurfaceHeight(x, z);
            if (gen.SurfaceHeight(x + 1, z) - h >= 4) steep.Add(new ChunkPos(x >> 5, h + 2 >> 5, z >> 5));
        }
        Assert.True(steep.Count > 20, $"Wände in der Welt ({steep.Count})");
        Parallel.ForEach(steep, pos =>
        {
            var chunk = gen.Generate(pos);
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
            {
                ushort id = chunk.Get(x, y, z);
                if (!FloraIds.IsWildVine(id)) continue;
                var (dx, dz) = Facings.Dir(id - FloraIds.WildVine);
                Assert.True((uint)(x + dx) < 32 && (uint)(z + dz) < 32 && BlockRegistry.IsOpaque(chunk.Get(x + dx, y, z + dz)), $"Ranke ohne Wand bei {pos} ({x}, {y}, {z})");
                Interlocked.Increment(ref vines);
            }
        });
        Assert.True(vines > 30, $"Ranken an den Wänden ({vines})");
    }

    /// <summary>Jede Nachbarschaft findet ihre Zeichnung, und der Saum liegt wirklich an der Seite, an der das Gras steht.</summary>
    [Test]
    public static void TheHemOfTheMeadowLiesTowardsTheGrass()
    {
        for (int sides = 1; sides < 16; sides++)
        {
            var (shape, turns) = TurfEdges.For(sides);
            Assert.True(shape >= 0 && ((TurfEdges.Sides[shape] << turns | TurfEdges.Sides[shape] >> 4 - turns) & 15) == sides, $"Seiten {sides}");
        }
        foreach (int sides in new[] { 1, 2, 4, 8, 3, 6, 12, 9, 5, 10, 7, 14, 13, 11, 15 })
        {
            var map = new ChunkMap();
            for (int cz = -1; cz <= 1; cz++)
            for (int cx = -1; cx <= 1; cx++)
            for (int cy = 2; cy <= 4; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++) map.SetBlock(new BlockPos(x, 100, z), BlockIds.Stone);
            ushort dirt = Soil.Dirt(Soil.DefaultTier), grass = Soil.Grass(Soil.DefaultTier);
            map.SetBlock(new BlockPos(9, 100, 9), dirt);
            (int X, int Z)[] at = [(1, 0), (0, 1), (-1, 0), (0, -1)];
            for (int k = 0; k < 4; k++) if ((sides >> k & 1) != 0) map.SetBlock(new BlockPos(9 + at[k].X, 100, 9 + at[k].Z), grass);
            var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            int first = -1;
            for (int v = 0; v < m.VertexCount; v += 4)
                if (m.Normals[v * 3 + 1] > 0.9f && Enumerable.Range(v, 4).All(c => m.Positions[c * 3] is >= 9 and <= 10 && m.Positions[c * 3 + 2] is >= 9 and <= 10)) first = v;
            Assert.True(first >= 0 && m.Covers.Count > first && TurfEdges.IsTile((int)m.Covers[first]), $"Saum bei {sides}");
            Assert.True(m.Tints[first] > 0.5f, "der Saum färbt sich wie das Gras");
            int tile = (int)m.Covers[first];
            for (int k = 0; k < 4; k++)
            {
                // Streifen an der Seite k: Kachelkoordinaten aus den Ecken gemittelt
                int filled = 0;
                for (int i = 0; i < Size; i++)
                {
                    float along = (i + 0.5f) / Size, deep = 1.5f / Size;
                    float px = at[k].X == 0 ? along : at[k].X > 0 ? 1 - deep : deep, pz = at[k].Z == 0 ? along : at[k].Z > 0 ? 1 - deep : deep;
                    float u = 0, w = 0;
                    for (int c = 0; c < 4; c++)
                    {
                        float cx = m.Positions[(first + c) * 3] - 9, cz = m.Positions[(first + c) * 3 + 2] - 9, weight = (cx > 0.5f ? px : 1 - px) * (cz > 0.5f ? pz : 1 - pz);
                        u += m.Uvs[(first + c) * 2] * weight;
                        w += m.Uvs[(first + c) * 2 + 1] * weight;
                    }
                    if (TextureAtlas.PixelHi(tile, (int)(u * Size), (int)(w * Size)).A > 0) filled++;
                }
                bool wanted = (sides >> k & 1) != 0;
                Assert.True(wanted ? filled > 28 : filled < 20, $"Seiten {sides}, Rand {k}: {filled} Bildpunkte Gras");
            }
        }
    }

    /// <summary>Die Grasnarbe ist ruhig: kein Bildpunkt sticht heraus, und keine Abwandlung ist heller als die andere, sonst zeichnet sich das Blockraster ab.</summary>
    [Test]
    public static void TheTurfIsCalm()
    {
        var means = new List<double>();
        foreach (int tile in new[] { BlockRegistry.TileGrassTop, TextureAtlas.VariantTile(BlockRegistry.TileGrassTop, 1) })
        {
            var light = new List<double>();
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) light.Add(TextureAtlas.PixelHi(tile, x, y) is var p ? p.R * 0.3 + p.G * 0.59 + p.B * 0.11 : 0);
            double mean = light.Average(), spread = System.Math.Sqrt(light.Average(v => (v - mean) * (v - mean)));
            Assert.True(spread is > 1.5 and < 6, $"Kachel {tile}: Streuung {spread:0.0}");
            means.Add(mean);
        }
        Assert.True(System.Math.Abs(means[0] - means[1]) < 1.5, $"Abwandlungen gleich hell ({means[0]:0.0}, {means[1]:0.0})");
    }

    /// <summary>Halme sind am Fuß dunkel und an der Spitze hell: hohes Gras, die Blumen und die bewachsene Stufenseite (dort hängen sie).</summary>
    [Test]
    public static void BladesAreDarkAtTheFootAndBrightAtTheTip()
    {
        double Light(int tile, int from, int to)
        {
            double sum = 0;
            int n = 0;
            for (int y = from; y < to; y++)
            for (int x = 0; x < Size; x++)
                if (TextureAtlas.PixelHi(tile, x, y) is { A: > 0 } p && p.G > p.R + 8) { sum += p.G; n++; }
            return sum / System.Math.Max(1, n);
        }
        for (int drawing = 0; drawing < GrassTufts.Drawings; drawing++)
            Assert.True(Light(GrassTufts.Tile(drawing, 5, 0), 2, 12) > Light(GrassTufts.Tile(drawing, 5, 0), 28, 32) * 1.3, $"hohes Gras, Zeichnung {drawing}");
        for (int kind = 0; kind < BlockIds.FlowerKinds; kind++)
            Assert.True(Light(BlockRegistry.TileFlower0 + kind, 14, 24) > Light(BlockRegistry.TileFlower0 + kind, 29, 32) * 1.1, $"Blume {kind}");
        Assert.True(Light(BlockRegistry.TileGrassBank, 0, 12) > Light(BlockRegistry.TileGrassBank, 20, 32) * 1.15, "Stufenseite");
    }

    /// <summary>Kristalle gehen mit dem Glas in den durchsichtigen Durchgang, sind aber keins; ihr Sockel aus Stein bleibt im festen Netz.</summary>
    [Test]
    public static void CrystalsAreDrawnClear()
    {
        for (int type = 0; type < MoreCrystals.Types; type++)
            Assert.True(Glazing.IsClearTile(MoreCrystals.Tile(type)) && !Glazing.IsGlassTile(MoreCrystals.Tile(type)), $"Art {type}");
        Assert.True(!Glazing.IsClearTile(BlockRegistry.TileStone) && !Glazing.IsClearTile(BlockRegistry.TileGrassTop), "Fels und Gras sind undurchsichtig");
        var map = new ChunkMap();
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
        for (int cy = 2; cy <= 4; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
        map.SetBlock(new BlockPos(5, 100, 5), BlockIds.Granite);
        map.SetBlock(new BlockPos(5, 101, 5), BlockIds.Amethyst);
        var mesh = ChunkMesher.Build(map, new ChunkPos(0, 3, 0));
        var (solid, clear) = mesh.Glass.IsEmpty ? mesh.Opaque.SplitGlass() : (mesh.Opaque, mesh.Glass);
        Assert.True(!clear.IsEmpty && clear.Layers.All(l => (int)l == BlockRegistry.TileCrystalAmethyst), "die Säulen im durchsichtigen Netz");
        Assert.True(solid.Layers.All(l => (int)l != BlockRegistry.TileCrystalAmethyst), "und nirgends sonst");
    }
}
