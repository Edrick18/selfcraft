using System.Collections.Concurrent;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wildnis, Gruppe Klimazonen: Wüste, Savanne, Heide, Tundra, Firn und Eis nach Jahresmittel und Trockenheit.</summary>
public static class WildsClimateTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;
    private static readonly long[] Seeds = [4711, 1200474843721639755, 90210];

    private static TerrainGenerator Gen(long seed, double? mean) => mean is { } t ? new(seed) { MeanTemperature = (_, _) => t } : new(seed);

    /// <summary>Anteile der Zonen (nur Land) in einem Raster von 10 km um die Weltmitte.</summary>
    private static Dictionary<ClimateZone, double> Shares(long seed, double mean)
    {
        var gen = Gen(seed, mean);
        var count = new Dictionary<ClimateZone, double>();
        int land = 0;
        for (int dz = -5000; dz <= 5000; dz += 250)
        for (int dx = -5000; dx <= 5000; dx += 250)
        {
            if (gen.GroundWithoutLakes(C + dx, C + dz).Height <= Sea + 1) continue;
            var zone = gen.ZoneAt(C + dx, C + dz);
            count[zone] = count.GetValueOrDefault(zone) + 1;
            land++;
        }
        return Enum.GetValues<ClimateZone>().ToDictionary(z => z, z => count.GetValueOrDefault(z) / land);
    }

    /// <summary>Chunks von unter dem Meer bis über das Gelände um eine Stelle, nebenläufig erzeugt.</summary>
    private static ConcurrentDictionary<ChunkPos, Chunk> Build(TerrainGenerator gen, int x, int z, int radius, int yTo = 8)
    {
        var map = new ConcurrentDictionary<ChunkPos, Chunk>();
        int cx = x >> 5, cz = z >> 5;
        var all = from dz in Enumerable.Range(-radius, 2 * radius + 1) from dx in Enumerable.Range(-radius, 2 * radius + 1)
                  from y in Enumerable.Range(3, yTo - 3) select new ChunkPos(cx + dx, y, cz + dz);
        Parallel.ForEach(all, p => map[p] = gen.Generate(p));
        return map;
    }

    private static ushort At(ConcurrentDictionary<ChunkPos, Chunk> map, int x, int y, int z) =>
        map.TryGetValue(new BlockPos(x, y, z).Chunk, out var c) ? c.Get(x & (S - 1), y & (S - 1), z & (S - 1)) : BlockIds.Air;

    private static IEnumerable<(int X, int Y, int Z, ushort Id)> Blocks(ConcurrentDictionary<ChunkPos, Chunk> map)
    {
        foreach (var (p, chunk) in map)
        {
            var o = p.Origin;
            for (int y = 0; y < S; y++)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
                if (chunk.Get(x, y, z) is var id && id != BlockIds.Air) yield return (o.X + x, o.Y + y, o.Z + z, id);
        }
    }

    private static bool Mine(ushort id) => id >= BlockIds.ClimateFrom && id < BlockIds.ClimateFrom + BlockIds.ClimateCount;

    [Test]
    public static void WithoutClimateTheLandStaysOrdinary()
    {
        var gen = Gen(4711, null);
        Assert.True(Enumerable.Range(0, 400).All(i => gen.ZoneAt(C + i * 97, C - i * 61) == ClimateZone.Temperate), "ohne Klima ist alles gemäßigt");
        Assert.True(Blocks(Build(gen, C, C, 3, 7)).All(b => !Mine(b.Id)), "ohne Klima kein Block der Klimazonen");
    }

    [Test]
    public static void ZonesFollowTemperatureAndDryness()
    {
        var shares = (from seed in Seeds from mean in new[] { 27, 18, 10, 2, -8 } select (seed, mean)).AsParallel()
            .ToDictionary(k => k, k => Shares(k.seed, k.mean));
        foreach (long seed in Seeds)
        {
            Dictionary<ClimateZone, double> hot = shares[(seed, 27)], warm = shares[(seed, 18)], mild = shares[(seed, 10)], cool = shares[(seed, 2)], icy = shares[(seed, -8)];
            string Text(Dictionary<ClimateZone, double> s) => string.Join(", ", s.Where(p => p.Value > 0).Select(p => $"{p.Key} {p.Value:0%}"));
            Assert.True(hot[ClimateZone.Desert] is > 0.08 and < 0.5 && hot[ClimateZone.Savanna] is > 0.1 and < 0.5 && hot[ClimateZone.Temperate] > 0.2,
                $"heiß: Wüste, Savanne und feuchtes Land ({seed}: {Text(hot)})");
            Assert.True(hot[ClimateZone.Heath] + hot[ClimateZone.Tundra] + hot[ClimateZone.Firn] == 0, $"heiß: weder Heide noch Tundra noch Firn ({seed}: {Text(hot)})");
            Assert.True(warm[ClimateZone.Desert] + warm[ClimateZone.Savanna] > 0.15 && warm[ClimateZone.Desert] <= hot[ClimateZone.Desert],
                $"warm: seltener Wüste als im Heißen ({seed}: {Text(warm)})");
            Assert.True(mild[ClimateZone.Heath] is > 0.1 and < 0.5 && mild[ClimateZone.Desert] + mild[ClimateZone.Savanna] + mild[ClimateZone.Tundra] == 0,
                $"gemäßigt: Heide im trockenen Teil, keine Wüste ({seed}: {Text(mild)})");
            Assert.True(cool[ClimateZone.Temperate] > 0.5 && cool[ClimateZone.Tundra] == 0, $"kühl: vor allem gewöhnliches Land ({seed}: {Text(cool)})");
            Assert.True(icy[ClimateZone.Tundra] > 0.35 && icy[ClimateZone.Firn] is > 0.1 and < 0.6 && icy[ClimateZone.Desert] == 0,
                $"eisig: Tundra und Firn ({seed}: {Text(icy)})");
        }
        Assert.True(TerrainGenerator.SnowLine(10) > 80 && TerrainGenerator.SnowLine(-8) is > 10 and < 40 && TerrainGenerator.SnowLine(-14) <= 0,
            "Schneegrenze: gemäßigt nur auf hohen Bergen, im ewigen Frost bis ans Meer");
    }

    [Test]
    public static void DryCountryIsLargeAndItsBordersAreRagged()
    {
        var spans = new List<int>();
        int borders = 0, ragged = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed, 27);
            bool Dry(int x, int z) => gen.ZoneAt(x, z) is ClimateZone.Desert or ClimateZone.Savanna;
            for (int line = 0; line < 8; line++)
            {
                int z = C - 6000 + line * 1700, start = -1;
                for (int x = C - 8000; x <= C + 8000; x += 40)
                {
                    // in groben Schritten und nach Mehrheit, damit ausgefranste Ränder nicht als eigene Gegend zählen
                    bool dry = (Dry(x, z) ? 1 : 0) + (Dry(x + 90, z) ? 1 : 0) + (Dry(x - 90, z) ? 1 : 0) >= 2;
                    if (dry && start < 0) start = x;
                    if (!dry && start >= 0)
                    {
                        if (x - start > 120) spans.Add(x - start);
                        // Am Rand wechselt die Zone von Block zu Block mehrfach: keine glatte Linie
                        int changes = 0;
                        for (int k = -120; k < 120; k++) if (Dry(x + k, z) != Dry(x + k + 1, z)) changes++;
                        borders++;
                        if (changes >= 3) ragged++;
                        start = -1;
                    }
                }
            }
        }
        spans.Sort();
        int median = spans[spans.Count / 2], longest = spans[^1];
        Assert.True(median is > 250 and < 2000 && longest is > 1000 and < 6000, $"trockene Gegenden im Mittel {median}, höchstens {longest} Blöcke breit");
        Assert.True(ragged > borders * 0.4, $"Ränder fransen aus: {ragged} von {borders} mit mindestens drei Wechseln");
    }

    [Test]
    public static void DunesClimbGentlyAndFallSteeply()
    {
        foreach (var (mean, highest) in new[] { (27.0, TerrainGenerator.DesertDune), (10.0, TerrainGenerator.InlandDune) })
        {
            int climbing = 0, falling = 0;
            double top = 0, step = 0;
            foreach (long seed in Seeds)
            {
                var dunes = Gen(seed, mean);
                var bare = Gen(seed, null);
                // mit dem Wind gehen: seine Richtung hängt nur an der Startzahl
                double angle = Hashing.Unit(seed, 7, 131, 7) * System.Math.PI * 2, cos = System.Math.Cos(angle), sin = System.Math.Sin(angle);
                for (int line = -12; line <= 12; line++)
                {
                    var sand = new double[1600];
                    for (int t = 0; t < sand.Length; t++)
                    {
                        double along = (t - 800) * 1.0, across = line * 190;
                        int x = C + (int)System.Math.Round(along * cos - across * sin), z = C + (int)System.Math.Round(along * sin + across * cos);
                        if (bare.LakesNear(x, z, 2).Count + dunes.LakesNear(x, z, 2).Count > 0)
                        {
                            sand[t] = t > 0 ? sand[t - 1] : 0; // ein See liegt nur in einem der beiden Klimata: das ist keine Düne
                            continue;
                        }
                        sand[t] = dunes.SurfaceHeight(x, z) - bare.SurfaceHeight(x, z);
                        top = System.Math.Max(top, sand[t]);
                        // Stufe zum Nachbarblock, soweit sie nicht schon das nackte Gelände hat
                        int own = System.Math.Abs(dunes.SurfaceHeight(x + 1, z) - dunes.SurfaceHeight(x, z)), usual = System.Math.Abs(bare.SurfaceHeight(x + 1, z) - bare.SurfaceHeight(x, z));
                        step = System.Math.Max(step, own - usual);
                    }
                    // steile Strecken: mehr als halbe Dünenhöhe auf acht Blöcken
                    for (int t = 0; t + 8 < sand.Length; t++)
                        if (sand[t + 8] - sand[t] >= highest / 2) climbing++; else if (sand[t] - sand[t + 8] >= highest / 2) falling++;
                }
            }
            Assert.True(top > highest * 0.6 && top <= highest * 1.6, $"{mean} °C: höchste Düne {top} Blöcke");
            Assert.True(step <= 3, $"{mean} °C: keine Sandwände (höchste zusätzliche Stufe {step})");
            // Binnendünen sind so niedrig, dass die Buckel des Geländes darunter das Verhältnis verwischen
            if (mean > 20) Assert.True(falling > 50 && falling > climbing * 2, $"{mean} °C: mit dem Wind geht es sanft hinauf und steil hinab (steil hinab {falling}, steil hinauf {climbing})");
        }
    }

    [Test]
    public static void ColumnCactiStandWhole()
    {
        int tops = 0, high = 0, armed = 0, overChunk = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed, 27);
            var spot = Find(gen, ClimateZone.Desert);
            var map = Build(gen, spot.X, spot.Z, 4);
            foreach (var (x, y, z, id) in Blocks(map))
            {
                if (!BlockIds.IsCactus(id)) continue;
                ushort below = At(map, x, y - 1, z), above = At(map, x, y + 1, z);
                if (!BlockIds.IsColumnCactus(id))
                {
                    Assert.True(MoreSands.Is(below) || below is BlockIds.Sand or BlockIds.StonySand or BlockIds.Sandstone or MoreRocks.Shale, $"{BlockRegistry.Get(id).Name} steht auf Wüstenboden, nicht auf {BlockRegistry.Get(below).Name}");
                    continue;
                }
                Assert.True(below is BlockIds.CactusStem or BlockIds.CactusArms or BlockIds.Sand or BlockIds.StonySand or BlockIds.Sandstone or MoreRocks.Shale || MoreSands.Is(below), // Schieferton liegt in Linsen im Sandstein; steiniger Sand aus dunklem Gestein ist dessen Kies
                    $"Kaktusglied {x},{y},{z} steht auf {BlockRegistry.Get(below).Name}");
                if (id == BlockIds.CactusTop) { tops++; Assert.True(!BlockIds.IsColumnCactus(above), "über der Kuppe wächst nichts"); }
                else Assert.True(BlockIds.IsColumnCactus(above), $"über dem Glied {x},{y},{z} geht der Kaktus weiter, auch über die Chunk-Grenze");
                if (id == BlockIds.CactusArms) { armed++; Assert.True(BlockIds.IsColumnCactus(below), "Arme nie am untersten Glied"); }
                if ((y & (S - 1)) == 0 && BlockIds.IsColumnCactus(below)) overChunk++;
                if (id == BlockIds.CactusTop && At(map, x, y - 3, z) is BlockIds.CactusStem or BlockIds.CactusArms) high++;
            }
        }
        Assert.True(tops > 20 && high > 0 && armed > 0, $"{tops} Säulenkakteen, {high} davon mindestens vier hoch, {armed} mit Armen ({overChunk} über einer Chunk-Grenze)");
    }

    /// <summary>Nächste Stelle zur Weltmitte, deren Umkreis von 90 Blöcken ganz in der Zone liegt (über dem Meer).</summary>
    private static (int X, int Z) Find(TerrainGenerator gen, ClimateZone zone)
    {
        for (int r = 0; r < 60; r++)
        for (int k = 0; k < System.Math.Max(1, r * 6); k++)
        {
            double a = k * System.Math.PI * 2 / System.Math.Max(1, r * 6);
            int x = C + (int)(System.Math.Cos(a) * r * 110), z = C + (int)(System.Math.Sin(a) * r * 110);
            bool all = true;
            for (int j = -2; j <= 2 && all; j++)
            for (int i = -2; i <= 2 && all; i++)
                all = gen.ZoneAt(x + i * 45, z + j * 45) == zone && gen.SurfaceHeight(x + i * 45, z + j * 45) > Sea + 2;
            if (all) return (x, z);
        }
        throw new Exception($"keine Gegend {zone} gefunden");
    }

    [Test]
    public static void EveryZoneHasItsGroundAndPlants()
    {
        var expected = new (double Mean, ClimateZone Zone, ushort[] Blocks)[]
        {
            (27, ClimateZone.Desert, [BlockIds.Sand, BlockIds.StonySand, BlockIds.CactusStem, BlockIds.CactusTop, BlockIds.BarrelCactus, BlockIds.PricklyPear, BlockIds.DryShrub, BlockIds.DryGrassTuft]),
            (27, ClimateZone.Savanna, [BlockIds.DryTurf, BlockIds.CrackedEarth, BlockIds.SavannaGrass, Trees.LogOf(TreeKind.Acacia)]),
            (10, ClimateZone.Heath, [BlockIds.HeathSoil, BlockIds.Heather, BlockIds.Broom, BlockIds.SilverGrass, BlockIds.Sand]),
            (-8, ClimateZone.Tundra, [BlockIds.MossGround, BlockIds.LichenGround, BlockIds.DwarfShrub, BlockIds.CottonGrass, BlockIds.Lichen, BlockIds.Gravel]),
            (-14, ClimateZone.Firn, [BlockIds.Firn]),
        };
        foreach (var (mean, zone, blocks) in expected)
        {
            var found = new HashSet<ushort>();
            foreach (long seed in Seeds)
            {
                var gen = Gen(seed, mean);
                var spot = Find(gen, zone);
                foreach (var b in Blocks(Build(gen, spot.X, spot.Z, 3, 6))) found.Add(b.Id);
            }
            var missing = blocks.Where(b => !found.Contains(b) && !(b == BlockIds.Sand && found.Any(MoreSands.IsSand) || b == BlockIds.Gravel && found.Any(MoreSands.IsGravel))).Select(b => BlockRegistry.Get(b).Name).ToList();
            Assert.True(missing.Count == 0, $"{zone}: es fehlt {string.Join(", ", missing)}");
        }
    }

    [Test]
    public static void SamePlaceSameBlocksInAnyOrder()
    {
        foreach (var (mean, zone) in new[] { (27.0, ClimateZone.Desert), (10.0, ClimateZone.Heath), (-8.0, ClimateZone.Tundra) })
        {
            var one = Gen(4711, mean);
            var two = Gen(4711, mean);
            var spot = Find(one, zone);
            var order = (from z in Enumerable.Range(-2, 5) from x in Enumerable.Range(-2, 5) from y in Enumerable.Range(3, 2)
                         select new ChunkPos((spot.X >> 5) + x, y, (spot.Z >> 5) + z)).ToList();
            var first = order.ToDictionary(p => p, one.Generate); // der Reihe nach, gleich danach rückwärts und nebenläufig
            order.Reverse();
            var second = new ConcurrentDictionary<ChunkPos, Chunk>();
            Parallel.ForEach(order, p => second[p] = two.Generate(p));
            foreach (var p in order)
                for (int i = 0; i < S * S * S; i++)
                    Assert.True(first[p].Get(i & 31, i >> 10, (i >> 5) & 31) == second[p].Get(i & 31, i >> 10, (i >> 5) & 31), $"{zone}: Chunk {p} hängt an der Reihenfolge");
        }
    }

    [Test]
    public static void IceCoversWaterOnlyInLastingCold()
    {
        int frozen = 0, open = 0, thaw = 0;
        foreach (long seed in Seeds)
        {
            foreach (double mean in new[] { 10.0, -14.0 })
            {
                var gen = Gen(seed, mean);
                // eine Wasserfläche suchen (Meer oder Fluss)
                int wx = C, wz = C;
                for (int i = 0; i < 4000 && gen.SurfaceHeight(wx, wz) >= Sea - 2; i++) { wx = C + i * 83 % 3000; wz = C + i * 57 % 3000; }
                var map = Build(gen, wx, wz, 3, 5);
                foreach (var (x, y, z, id) in Blocks(map))
                {
                    if (BlockIds.IsIce(id))
                    {
                        Assert.True(y == Sea || mean < 0, "Eis liegt an der Wasseroberfläche");
                        Assert.True(At(map, x, y - 1, z) != BlockIds.Air, $"unter dem Eis {x},{y},{z} ist Wasser oder Grund");
                        if (mean > 0) thaw++; else frozen++;
                    }
                    else if (id == BlockIds.Water && mean < 0 && At(map, x, y + 1, z) == BlockIds.Air && y == Sea) open++;
                }
            }
        }
        Assert.True(thaw == 0, "im gemäßigten Land friert nichts dauerhaft zu");
        Assert.True(frozen > 500 && frozen > open * 2, $"im ewigen Frost ist das Wasser überwiegend gefroren ({frozen} Eis, {open} offen)");
    }

    [Test]
    public static void HighPeaksCarryFirnEvenInMildLand()
    {
        int firn = 0;
        Parallel.ForEach(Seeds, seed =>
        {
            var gen = Gen(seed, 10);
            (int X, int Z, int H) best = default;
            for (int dz = -4500; dz <= 4500; dz += 150)
            for (int dx = -4500; dx <= 4500; dx += 150)
                if (gen.SurfaceHeight(C + dx, C + dz) is var h && h > best.H) best = (C + dx, C + dz, h);
            if (best.H < Sea + TerrainGenerator.SnowLine(10) + 8) return;
            var map = Build(gen, best.X, best.Z, 1);
            Interlocked.Add(ref firn, Blocks(map).Count(b => b.Id == BlockIds.Firn));
            Assert.True(Blocks(map).All(b => b.Id != BlockIds.Firn || b.Y > Sea + 70), "Firn nur weit oben");
        });
        Assert.True(firn > 100, $"auf den höchsten Bergen liegt Firn ({firn} Blöcke)");
    }

    /// <summary>
    /// In jedem Startklima muss im Umkreis von 1500 Blöcken liegen, was die Steinzeit braucht. Gesucht wird in Ringen um den echten
    /// Startpunkt; je Ring ein paar Chunk-Säulen, bis alles gefunden ist.
    /// </summary>
    [Test]
    public static void EveryStartClimateReachesTheBasics()
    {
        const int Reach = 1500;
        var problems = new ConcurrentBag<string>();
        var starts = from climate in Enum.GetValues<StartingClimate>() from seed in Seeds select (climate, seed);
        Parallel.ForEach(starts, start =>
        {
            var (climate, seed) = start;
            var settings = new WorldSettings { StartingClimate = climate };
            var spawn = new TerrainGenerator(seed) { MeanTemperature = new Climate(seed, settings, C).MeanTemperature }.FindSpawn(C, C);
            var gen = new TerrainGenerator(seed) { MeanTemperature = new Climate(seed, settings, spawn.Z).MeanTemperature };
            var need = new Dictionary<string, Func<ushort, bool>>
            {
                ["Gras"] = Soil.IsGrass,
                ["Ackerboden (ab Stufe 2)"] = id => Soil.IsGrass(id) && Soil.Tier(id) >= 2,
                ["Trockengras"] = id => id is BlockIds.TallGrass or BlockIds.SavannaGrass,
                ["Holz"] = Trees.IsAnyLog,
                ["Stöcke"] = id => id is BlockIds.LooseSticks or BlockIds.DryShrub or BlockIds.Broom or BlockIds.BranchyLeaves || BlockIds.IsColumnCactus(id),
                ["Feuerstein"] = id => id is BlockIds.LooseFlint or BlockIds.FlintVein,
                ["lose Steine"] = id => id == BlockIds.LooseStones || Rocks.IsLoose(id),
                ["Ton"] = id => id is BlockIds.Clay or BlockIds.RedClay,
                ["Wasser"] = id => id == BlockIds.Water,
            };
            for (int r = 0; r <= Reach && need.Count > 0; r += 96)
            {
                int steps = r == 0 ? 1 : System.Math.Min(24, r / 16);
                for (int k = 0; k < steps && need.Count > 0; k++)
                {
                    double a = (k + r % 5 * 0.2) * System.Math.PI * 2 / steps;
                    int x = spawn.X + (int)(System.Math.Cos(a) * r), z = spawn.Z + (int)(System.Math.Sin(a) * r), h = System.Math.Max(Sea, gen.SurfaceHeight(x, z));
                    for (int y = h - 8 >> 5; y <= h + 8 >> 5 && need.Count > 0; y++)
                    {
                        var seen = new HashSet<ushort>();
                        var chunk = gen.Generate(new ChunkPos(x >> 5, y, z >> 5));
                        for (int i = 0; i < S * S * S; i++) seen.Add(chunk.Get(i & 31, i >> 10, (i >> 5) & 31));
                        foreach (string name in need.Where(n => seen.Any(n.Value)).Select(n => n.Key).ToList()) need.Remove(name);
                    }
                }
            }
            if (need.Count > 0) problems.Add($"{climate}, Startzahl {seed}: kein(e) {string.Join(", ", need.Keys)}");
        });
        Assert.True(problems.IsEmpty, string.Join("; ", problems));
    }

    [Test]
    public static void SpawnNeverStandsInACactus()
    {
        for (long seed = 1; seed <= 40; seed++)
        {
            var gen = Gen(seed, 27);
            var spawn = gen.FindSpawn(C, C);
            ushort at = gen.Generate(spawn.Chunk).Get(spawn.X & 31, spawn.Y & 31, spawn.Z & 31);
            Assert.True(!BlockIds.IsCactus(at), $"Startzahl {seed}: Startpunkt im {BlockRegistry.Get(at).Name}");
        }
    }

    [Test]
    public static void PlantsAndGroundsGiveSomethingUseful()
    {
        var rng = new Random(3);
        var knife = ItemRegistry.All.Select(i => ItemRegistry.Tool(i.Id)).First(t => t is { Kind: ToolKind.Knife });
        Dictionary<ushort, int> Many(ushort block, ToolInfo? tool)
        {
            var sum = new Dictionary<ushort, int>();
            for (int i = 0; i < 400; i++)
                foreach (var stack in BlockDrops.Roll(block, tool, rng)) sum[stack.Id] = sum.GetValueOrDefault(stack.Id) + stack.Count;
            return sum;
        }

        foreach (ushort cactus in new[] { BlockIds.CactusStem, BlockIds.CactusArms, BlockIds.CactusTop, BlockIds.OrganCactus, BlockIds.DryShrub, BlockIds.Broom })
            Assert.True(Many(cactus, null).GetValueOrDefault(ItemIds.Stick) >= 300, $"{BlockRegistry.Get(cactus).Name} gibt Stöcke");
        Assert.True(Many(BlockIds.PricklyPear, null).GetValueOrDefault(ItemIds.CactusFig) >= 600, "Feigenkaktus gibt Kaktusfeigen");
        Assert.True(Many(BlockIds.BarrelCactus, null).GetValueOrDefault(BlockIds.BarrelCactus) == 400, "Kugelkaktus nimmt man mit");
        Assert.True(Many(BlockIds.BarrelCactus, knife).GetValueOrDefault(ItemIds.DryGrass) >= 400, "geschnitten gibt er Fasern");
        Assert.True(Many(BlockIds.StonySand, null) is var stony && stony[ItemRegistry.Get(BlockIds.Sand).Id] == 400 && stony[ItemIds.StoneChunk] is > 40 and < 140, "steiniger Sand: Sand, manchmal ein Stein");
        Assert.True(Many(BlockIds.SavannaGrass, null).Count == 0 && Many(BlockIds.SavannaGrass, knife)[ItemIds.DryGrass] == 400, "Savannengras gibt nur geschnitten Trockengras");
        foreach (ushort ground in new[] { BlockIds.CrackedEarth, BlockIds.HeathSoil, BlockIds.MossGround, BlockIds.LichenGround, BlockIds.DryTurf })
            Assert.True(Many(ground, null).Keys.Single() is var got && Soil.IsDirt(got), $"{BlockRegistry.Get(ground).Name} gibt Erde");
        Assert.True(!Weather.HoldsSnow(BlockIds.Firn) && !Weather.HoldsSnow(BlockIds.SnowyIce) && Weather.HoldsSnow(BlockIds.Ice) && Weather.HoldsSnow(BlockIds.Sand),
            "Schnee fällt auf Eis und Sand, nicht noch auf Firn");
        Assert.True(Weather.Buries(BlockIds.Heather) && Weather.Buries(BlockIds.SavannaGrass) && !Weather.Buries(BlockIds.CactusStem), "Schnee deckt niedrige Pflanzen zu, keine Kakteen");
    }

    [Test]
    public static void ChoppedIceTurnsToWaterAndCactiFallAndPrick()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var hurt = new List<byte>();
            void Pump() => a.Poll(e => { if (e is ClientEvent.Hurt h) hurt.Add(h.Cause); });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Eis über Wasser wird aufgehackt wieder Wasser, Eis über Stein verschwindet. Das trockene zuerst: Sonst liefe gleich das Wasser von nebenan hinein
            var wet = feet.Offset(2, 0, 0);
            var dry = feet.Offset(2, 0, 1);
            server.SetBlocks((wet.Offset(0, -1, 0), BlockIds.Water), (wet, BlockIds.Ice), (dry.Offset(0, -1, 0), BlockIds.Stone), (dry, BlockIds.SnowyIce));
            Assert.Eventually(() => a.World.GetBlock(wet) == BlockIds.Ice && a.World.GetBlock(dry) == BlockIds.SnowyIce, Pump, "Eis liegt");
            a.RequestBreak(dry);
            Assert.Eventually(() => a.World.GetBlock(dry) == BlockIds.Air, Pump, "über Stein aufgehackt: Luft");
            a.RequestBreak(wet);
            Assert.Eventually(() => a.World.GetBlock(wet) == BlockIds.Water, Pump, "über Wasser aufgehackt: Wasser");

            // Unten abgehackt fällt der ganze Kaktus. Das Wasser vorher zudecken und ablaufen lassen: Sonst fließt es in die Lücke, und dort ist nie Luft
            server.SetBlocks((wet, BlockIds.Stone), (wet.Offset(0, -1, 0), BlockIds.Stone));
            Assert.Eventually(() => !Enumerable.Range(-9, 19).SelectMany(x => Enumerable.Range(-9, 19).Select(z => a.World.GetBlock(feet.Offset(x, 0, z))))
                .Any(b => b == BlockIds.Water || b >= BlockIds.WaterFlow1 && b < BlockIds.WaterFlow1 + BlockIds.WaterFlowLevels), Pump, "das Wasser ist abgelaufen");
            var foot = feet.Offset(-2, 0, 0);
            server.SetBlocks((foot.Offset(0, -1, 0), BlockIds.Sand), (foot, BlockIds.CactusStem), (foot.Offset(0, 1, 0), BlockIds.CactusStem),
                (foot.Offset(0, 2, 0), BlockIds.CactusArms), (foot.Offset(0, 3, 0), BlockIds.CactusTop));
            Assert.Eventually(() => a.World.GetBlock(foot.Offset(0, 3, 0)) == BlockIds.CactusTop, Pump, "Kaktus steht");
            a.RequestBreak(foot);
            Assert.Eventually(() => Enumerable.Range(0, 4).All(i => a.World.GetBlock(foot.Offset(0, i, 0)) == BlockIds.Air), Pump, "der ganze Kaktus fällt");

            // Wer am Kaktus lehnt, wird gestochen
            Assert.True(!hurt.Contains((byte)DamageCause.Thorns), "ohne Kaktus kein Stich");
            server.SetBlocks((feet, BlockIds.BarrelCactus));
            Assert.Eventually(() => hurt.Contains((byte)DamageCause.Thorns), Pump, "der Kaktus sticht");
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }
}
