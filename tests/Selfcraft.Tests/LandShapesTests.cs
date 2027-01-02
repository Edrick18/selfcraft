using System.Numerics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Inselketten, Felsnadeln, große Sümpfe und Überhänge: wie oft es sie gibt, wie sie aussehen und was ihnen ausweicht.</summary>
public static class LandShapesTests
{
    private const int Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;
    private static readonly long[] Seeds = [1200474843721639755, 4711, 42];

    private static TerrainGenerator Gen(long seed, double mean = 11) => new(seed) { MeanTemperature = (_, _) => mean };

    private static IEnumerable<(int X, int Z)> Around(int step, int range)
    {
        for (int r = 0; r * step <= range; r++)
        for (int j = -r; j <= r; j++)
        for (int i = -r; i <= r; i += System.Math.Abs(j) == r ? 1 : System.Math.Max(1, 2 * r)) yield return (C + i * step, C + j * step);
    }

    private static List<Overhang> Overhangs(TerrainGenerator gen, int range) => [.. gen.OverhangsIn(C - range, C - range, C + range, C + range)];

    [Test]
    public static void IslandChainsLieInTheOpenSea()
    {
        const int cells = 9, half = cells / 2;
        int chains = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            for (int j = -half; j <= half; j++)
            for (int i = -half; i <= half; i++)
            {
                if (gen.ChainIn(C / TerrainGenerator.ChainCell + i, C / TerrainGenerator.ChainCell + j) is not { } chain) continue;
                chains++;
                var real = chain.Islands.Where(k => k.Radius > 12).ToList();
                Assert.True(real.Count is >= 4 and <= 9, $"vier bis neun Inseln ({real.Count})");
                if (chains > 12) continue;
                int dry = 0, beach = 0, high = 0, near = 0;
                foreach (var isle in real)
                {
                    int reach = (int)(isle.Radius * 1.6);
                    bool any = false;
                    for (int z = -reach; z <= reach; z += 3)
                    for (int x = -reach; x <= reach; x += 3)
                    {
                        var g = gen.GroundWithoutLakes((int)isle.X + x, (int)isle.Z + z);
                        if (g.Flooded) continue;
                        any = true;
                        dry++;
                        if (g.Height <= Sea + 1) beach++;
                        high = System.Math.Max(high, g.Height - Sea);
                    }
                    if (any) near++;
                    // ringsum Wasser: mit Floß oder Boot erreichbar, nicht zu Fuß vom Festland
                    int wet = Enumerable.Range(0, 32).Count(k => gen.GroundWithoutLakes((int)(isle.X + System.Math.Cos(k * System.Math.PI / 16) * (reach + 8)), (int)(isle.Z + System.Math.Sin(k * System.Math.PI / 16) * (reach + 8))).Flooded);
                    Assert.True(wet >= 22, $"{seed}: Wasser um die Insel bei {isle.X:0}, {isle.Z:0} ({wet} von 32)");
                }
                Assert.True(near == real.Count, $"{seed}: jede Insel ragt aus dem Meer ({near} von {real.Count})");
                Assert.True(beach > dry * 0.06 && high is > 7 and < 70, $"{seed}: Strand ({beach} von {dry} Säulen) und Hügel ({high} über dem Meer)");
            }
        }
        double km2 = Seeds.Length * cells * cells * TerrainGenerator.ChainCell * (double)TerrainGenerator.ChainCell / 1e6;
        Console.WriteLine($"    {chains} Ketten auf {km2:0} km²: eine je {km2 / chains:0} km²");
        Assert.True(km2 / chains is > 6 and < 80, $"eine Kette je {km2 / chains:0} km²");
    }

    [Test]
    public static void NeedlesAreTallAndSlender()
    {
        int groups = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            foreach (var (px, pz) in Around(120, 6000).Where(p => gen.LandformAt(p.X, p.Z) is { Kind: LandformKind.Needles, Weight: > 0.97 }).Take(3))
            {
                const int n = 160;
                var h = new int[n * n];
                Parallel.For(0, n, z => { for (int x = 0; x < n; x++) h[z * n + x] = gen.SurfaceHeight(px - n / 2 + x, pz - n / 2 + z); });
                var seen = new bool[n * n];
                int towers = 0, tallest = 0, widest = 0;
                for (int i = 0; i < h.Length; i++)
                {
                    if (seen[i] || h[i] < Sea + 27) continue;
                    int size = 0;
                    var open = new Stack<int>([i]);
                    seen[i] = true;
                    while (open.TryPop(out int k))
                    {
                        size++;
                        tallest = System.Math.Max(tallest, h[k] - Sea);
                        foreach (int m in new[] { k % n > 0 ? k - 1 : k, k % n < n - 1 ? k + 1 : k, k >= n ? k - n : k, k < n * n - n ? k + n : k })
                            if (!seen[m] && h[m] >= Sea + 27) { seen[m] = true; open.Push(m); }
                    }
                    if (size < 4) continue;
                    if (size > 260) continue; // ein Berg am Rand
                    towers++;
                    widest = System.Math.Max(widest, size);
                }
                if (towers < 5) continue; // zwischen zwei Gruppen
                groups++;
                Assert.True(tallest > 40 && widest < 260, $"{seed}: {towers} Türme, höchster {tallest} über dem Meer, dickster {widest} Säulen");
            }
        }
        Assert.True(groups >= 4, $"Gruppen von Felsnadeln gefunden ({groups})");
    }

    [Test]
    public static void MarshesHaveChannelsPeatAndTrees()
    {
        int places = 0, swamp = 0, water = 0, all = 0, trees = 0, peat = 0, ground = 0, inWater = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed, 18);
            foreach (var (px, pz) in Around(150, 9000).Where(p => gen.MarshAt(p.X, p.Z) > 0.97 && gen.MarshAt(p.X + 160, p.Z) > 0.97 && gen.MarshAt(p.X, p.Z + 160) > 0.97 && gen.IsSwamp(p.X + 80, p.Z + 80, Sea)).Take(2))
            {
                places++;
                for (int z = 0; z < 160; z += 2)
                for (int x = 0; x < 160; x += 2)
                {
                    var g = gen.GroundAt(px + x, pz + z);
                    all++;
                    if (g.Flooded) water++;
                    if (gen.IsSwamp(px + x, pz + z, g.Height)) swamp++;
                    if (gen.HasTree(px + x, pz + z, g.Height)) { trees++; if (g.Flooded) inWater++; }
                    if (g.Flooded || !Soil.IsGrass(gen.TopAt(px + x, pz + z))) continue;
                    ground++;
                    if (gen.PeatThickness(px + x, pz + z) > 0) peat++;
                }
            }
        }
        Console.WriteLine($"    {places} Stellen: Wasser {water / (double)all:P0}, Sumpfboden {swamp / (double)all:P0}, Torf {peat / (double)System.Math.Max(1, ground):P0} des Bodens, {trees * 4e4 / (all * 4.0):0} Bäume je Hektar, davon {inWater} im Wasser");
        Assert.True(places >= 4, $"große Sümpfe gefunden ({places})");
        Assert.True(water / (double)all is > 0.15 and < 0.6, "ein Netz aus Wasserarmen und Tümpeln, kein See");
        Assert.True(swamp > all * 0.6, "der Rest ist Sumpfboden");
        Assert.True(trees > 20 && peat > ground * 0.07, $"Bäume am Wasser und Torf ({trees}, {peat / (double)ground:P1})");
    }

    [Test]
    public static void OverhangsHoldOnAndGiveShelter()
    {
        var count = new int[3];
        double km2 = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            const int range = 4000;
            km2 += 4.0 * range * range / 1e6;
            foreach (var body in Overhangs(gen, range))
            {
                count[(int)body.Kind]++;
                Assert.Equal((body.X / TerrainGenerator.OverhangCell, body.Z / TerrainGenerator.OverhangCell), ((body.X0) / TerrainGenerator.OverhangCell, (body.Z0 + body.Side - 1) / TerrainGenerator.OverhangCell), "bleibt in seinem Feld");
                Assert.True(gen.Structures.PlansNear(body.X, body.Z, TerrainGenerator.OverhangReach).Count == 0, "kein Bauwerk im Weg");
                Held(gen, body, seed);
            }
        }
        Console.WriteLine($"    je km²: " + string.Join(", ", Enum.GetValues<OverhangKind>().Select(k => $"{k} {count[(int)k] / km2:0.00}")));
        Assert.True(count[0] / km2 is > 0.4 and < 4, "vorspringende Wände");
        Assert.True(count[1] / km2 is > 0.08 and < 1 && count[2] / km2 is > 0.08 and < 1, "Bögen und Felsdächer sind etwas Besonderes, aber zu finden");
    }

    /// <summary>Jeder Block hängt über andere am Boden, und darunter ist Platz zum Stehen.</summary>
    private static void Held(TerrainGenerator gen, Overhang body, long seed)
    {
        int n = body.Side, solid = 0, roofed = 0;
        var ground = new int[n * n];
        for (int i = 0; i < ground.Length; i++) ground[i] = gen.SurfaceHeight(body.X0 + i % n, body.Z0 + i / n);
        var seen = new HashSet<(int X, int Y, int Z)>();
        var open = new Stack<(int X, int Y, int Z)>();
        for (int i = 0; i < ground.Length; i++)
        {
            int x = body.X0 + i % n, z = body.Z0 + i / n;
            ulong bits = body.At(x, z);
            if (bits == 0) continue;
            solid += BitOperations.PopCount(bits);
            int low = body.Y0 + BitOperations.TrailingZeroCount(bits);
            Assert.True(low > ground[i], "nur über dem Boden");
            if (low - ground[i] - 1 >= TerrainGenerator.OverhangRoom) roofed++;
            for (int y = body.Y0; y < body.Y0 + 64; y++)
            {
                if (!body.Solid(x, y, z)) continue;
                bool Earth(int dx, int dz) => i % n + dx is var a && i / n + dz is var b && a >= 0 && b >= 0 && a < n && b < n && ground[b * n + a] >= y;
                if (ground[i] >= y - 1 || Earth(1, 0) || Earth(-1, 0) || Earth(0, 1) || Earth(0, -1)) { if (seen.Add((x, y, z))) open.Push((x, y, z)); }
            }
        }
        while (open.TryPop(out var p))
            foreach (var (dx, dy, dz) in DeadWood.Sides)
                if (body.Solid(p.X + dx, p.Y + dy, p.Z + dz) && seen.Add((p.X + dx, p.Y + dy, p.Z + dz))) open.Push((p.X + dx, p.Y + dy, p.Z + dz));
        Assert.Equal(solid, seen.Count, $"{seed}: {body.Kind} bei {body.X}, {body.Z}: nichts schwebt");
        Assert.True(roofed >= 16, $"{seed}: {body.Kind} bei {body.X}, {body.Z}: Schutz unter {roofed} Säulen");
    }

    [Test]
    public static void OverhangsStandInTheWorldTheSameFromEverySide()
    {
        var gen = Gen(4711);
        foreach (var body in Overhangs(gen, 3000).GroupBy(b => b.Kind).SelectMany(g => g.Take(2)))
        {
            // von hinten nach vorn erzeugt mit einem frischen Erzeuger: dieselben Blöcke
            var other = Gen(4711);
            var chunks = (from cz in Enumerable.Range(body.Z0 >> 5, 3) from cx in Enumerable.Range(body.X0 >> 5, 3) from cy in Enumerable.Range(0, 8) select new ChunkPos(cx, cy, cz)).ToList();
            var a = chunks.ToDictionary(p => p, gen.Generate);
            var b = Enumerable.Reverse(chunks).ToDictionary(p => p, other.Generate);
            foreach (var p in chunks)
                for (int i = 0; i < 32 * 32 * 32; i++)
                    if (a[p].Get(i & 31, i >> 10, i >> 5 & 31) != b[p].Get(i & 31, i >> 10, i >> 5 & 31)) Assert.True(false, $"{body.Kind}: Chunk {p} hängt an der Reihenfolge");
            ushort At(int x, int y, int z) => new BlockPos(x, y, z).Chunk is var c && a.TryGetValue(c, out var chunk) ? chunk.Get(x & 31, y & 31, z & 31) : (ushort)0;
            int rock = 0, all = 0, under = 0;
            for (int z = body.Z0; z < body.Z0 + body.Side; z++)
            for (int x = body.X0; x < body.X0 + body.Side; x++)
            {
                if (body.At(x, z) == 0) continue;
                for (int y = body.Y0; y < body.Y0 + 64; y++)
                {
                    if (!body.Solid(x, y, z)) continue;
                    all++;
                    if (BlockRegistry.IsOpaque(At(x, y, z))) rock++;
                }
                Assert.True(!gen.HasTree(x, z, gen.SurfaceHeight(x, z)), "kein Baum unter Fels");
                int h = gen.SurfaceHeight(x, z);
                if (!body.Solid(x, h + 1, z) && BlockRegistry.Get(At(x, h + 1, z)).Material == BlockMaterial.Plant && !gen.GroundAt(x, z).Flooded) under++;
            }
            Assert.Equal(all, rock, $"{body.Kind}: der ganze Körper steht in der Welt");
            Assert.Equal(0, under, $"{body.Kind}: darunter wächst nichts");
        }
    }

    [Test]
    public static void FarLandShowsOverhangsAndDeadTrees()
    {
        var (gen, far) = (Gen(4711), new TerrainGenerator(4711) { MeanTemperature = (_, _) => 11, Distant = true });
        int cells = 0, same = 0;
        foreach (var body in Overhangs(gen, 3500).GroupBy(b => b.Kind).SelectMany(g => g.Take(3)))
            for (int cz = body.Z0 >> 5; cz <= body.Z0 + body.Side - 1 >> 5; cz++)
            for (int cx = body.X0 >> 5; cx <= body.X0 + body.Side - 1 >> 5; cx++)
            {
                var scan = FarScan.Read(cx, cz, [.. Enumerable.Range(0, 8).Select(y => gen.Generate(new ChunkPos(cx, y, cz)))]);
                var tile = far.FarTileAt(new FarKey(0, cx >> 2, cz >> 2));
                foreach (var c in far.FarDiffer(scan))
                {
                    int x = cx * 32 + (c.Index & 15) * 2, z = cz * 32 + (c.Index >> 4) * 2, i = FarTile.At((cx & 3) * 16 + (c.Index & 15), (cz & 3) * 16 + (c.Index >> 4));
                    if (body.At(x, z) == 0 && body.At(x + 1, z + 1) == 0) continue;
                    cells++;
                    if (System.Math.Abs(tile.Ground[i] + tile.Crown[i] - c.Ground - c.Crown) <= 1) same++;
                }
            }
        Console.WriteLine($"    Überhänge: {same} von {cells} Zellen gleich hoch wie in der Welt");
        Assert.True(cells > 150 && same >= cells * 0.93, $"Überhänge aus der Ferne wie von nahem: {same} von {cells}");

        // tote Bäume: ein Stamm in der Kachel, wo in der Welt einer steht
        int stems = 0, seen = 0;
        foreach (var tree in gen.DeadTreesIn(C - 1500, C - 1500, C + 1500, C + 1500).Where(t => t.Form == DeadTreeForm.Standing && t.Outline is { Columns.Count: > 0 }).Take(60))
        {
            var tile = far.FarTileAt(new FarKey(0, tree.X >> 7, tree.Z >> 7));
            int i = FarTile.At((tree.X & 127) / 2, (tree.Z & 127) / 2);
            stems++;
            if (tile.Wood[i] != 0 || tile.Crown[i] > 0) seen++;
        }
        Console.WriteLine($"    tote Bäume: {seen} von {stems} sind aus der Ferne zu sehen");
        Assert.True(stems >= 20 && seen >= stems * 0.85, $"tote Bäume aus der Ferne: {seen} von {stems}");
    }

    [Test]
    public static void NothingIsBuiltOnNeedlesInMarshesOrUnderRock()
    {
        int plans = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            foreach (var plan in gen.Structures.PlansIn(C - 5000, C - 5000, C + 5000, C + 5000))
            {
                plans++;
                Assert.True(!gen.NeedlesAt(plan.X, plan.Z) && gen.MarshAt(plan.X, plan.Z) <= 0.5, $"{plan.Def.Key} nicht zwischen Felsnadeln und nicht im großen Sumpf");
                Assert.True(!gen.OverhangNear(plan.X, plan.Z, plan.Def.Radius), $"{plan.Def.Key} nicht unter Fels");
            }
        }
        Assert.True(plans > 50, $"genug Bauwerke geprüft ({plans})");
        for (int k = 0; k < 24; k++)
        {
            var gen = Gen((long)Hashing.Mix((ulong)k * 104729 + 11));
            var spawn = gen.FindSpawn(C, C);
            Assert.True(!gen.NeedlesAt(spawn.X, spawn.Z) && !gen.OverhangNear(spawn.X, spawn.Z, TerrainGenerator.StartClear) && gen.MarshAt(spawn.X, spawn.Z) < 0.9, $"Startplatz {k} im Freien");
        }
    }
}
