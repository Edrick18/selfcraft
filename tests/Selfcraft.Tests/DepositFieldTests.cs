using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erzfelder und Nester: wo Erz liegt, welche Gestalt es hat und wie weit es vom Start entfernt ist.</summary>
public static class DepositFieldTests
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;

    private static readonly long[] Seeds = [4711, 12345, 20261224, 777, 99, 31337, 5, 86420];

    /// <summary>Höchstwege vom Start (Entscheidung des Nutzers vom 24.12.2026: keine Mindestentfernung, nur Obergrenzen).</summary>
    private static readonly (string Name, double Most, Func<Deposit, bool> Is)[] Ways =
    [
        ("Kupfer", 150, d => d.Kind == DepositKind.Copper),
        ("Zinn", 500, d => d.Kind == DepositKind.Tin),
        ("Zink", 700, d => d.Kind == DepositKind.Zinc),
        ("Wismut", 700, d => d.Kind == DepositKind.Bismuth),
        ("Eisen", 400, d => d.Kind == DepositKind.Iron),
        ("Kohle", 600, d => d.Kind == DepositKind.Coal),
        ("Kupfer im Feld", 700, d => d.Kind == DepositKind.Copper && !d.Nest),
    ];

    private static double Far(Deposit d, (int X, int Z) from) => Math.Sqrt(Math.Pow(d.X - from.X, 2) + Math.Pow(d.Z - from.Z, 2));

    /// <summary>Steht in den fertigen Chunks mindestens die Hälfte des Lagers?</summary>
    private static bool Stands(TerrainGenerator gen, Dictionary<ChunkPos, Chunk> chunks, Deposit d)
    {
        int planned = 0, there = 0;
        for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
        for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
        {
            var slice = gen.SliceOf(d, x, z);
            for (int y = slice.From; y <= slice.To; y++)
            {
                if (!slice.Holds(y)) continue;
                var pos = new BlockPos(x, y, z);
                if (!chunks.TryGetValue(pos.Chunk, out var chunk)) chunks[pos.Chunk] = chunk = gen.Generate(pos.Chunk);
                planned++;
                if (OreScan.KindOf(chunk.Get(x & WorldConstants.ChunkMask, y & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask)) == OreTraces.KindOf(d.Kind)) there++;
            }
        }
        return there >= 10 && there * 2 >= planned;
    }

    private static (int X, int Z) StartOf(TerrainGenerator gen)
    {
        var s = gen.FindSpawn(C, C);
        return (s.X, s.Z);
    }

    [Test]
    public static void EveryOreIsWithinReachOfTheStart()
    {
        // Obergrenzen über acht feste und 24 weitere Startzahlen. Es zählt nur, was in den fertigen Chunks steht: Manche Höhle frisst ein Lager auf
        long[] seeds = [.. Seeds, .. Enumerable.Range(1, 24).Select(i => 5000L + i * 613)];
        var ways = new double[seeds.Length][];
        Parallel.For(0, seeds.Length, i =>
        {
            var gen = new TerrainGenerator(seeds[i]);
            var start = StartOf(gen);
            var near = gen.DepositsNear(start.X, start.Z, 720).OrderBy(d => Far(d, start)).ToList();
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ways[i] = [.. Ways.Select(w => near.Where(w.Is).Where(d => Stands(gen, chunks, d)).Select(d => Far(d, start)).FirstOrDefault(9999))];
        });
        for (int k = 0; k < Ways.Length; k++)
        {
            var all = ways.Select(w => w[k]).Order().ToArray();
            Console.WriteLine($"    {Ways[k].Name}: Mitte {all[all.Length / 2]:0}, höchstens {all[^1]:0} Blöcke (erlaubt {Ways[k].Most})");
            Assert.True(all[^1] <= Ways[k].Most, $"{Ways[k].Name}: höchstens {Ways[k].Most} Blöcke vom Start ({all[^1]:0} bei Startzahl {seeds[Array.FindIndex(ways, w => w[k] == all[^1])]})");
        }
    }

    [Test]
    public static void NoOreKeepsAwayFromTheStart()
    {
        // Kein versteckter Mindestabstand: Über viele Startzahlen liegen nahe am Start so viele Lager wie anderswo an Land
        const int Close = 90, Ring = 330, Count = 60;
        DepositKind[] kinds = [DepositKind.Copper, DepositKind.Tin, DepositKind.Iron, DepositKind.Coal, DepositKind.Zinc, DepositKind.Bismuth, DepositKind.Lead, DepositKind.Pyrite];
        var close = new double[kinds.Length];
        var around = new double[kinds.Length];
        var nearest = new double[kinds.Length];
        Array.Fill(nearest, 9999);
        object gate = new();
        Parallel.For(0, Count, i =>
        {
            var gen = new TerrainGenerator(9000 + i * 317L);
            var start = StartOf(gen);
            double land = 0, tries = 0; // Anteil des Lands im weiten Kreis: Im Meer liegt kein Erz
            for (int z = -Ring; z <= Ring; z += 55)
            for (int x = -Ring; x <= Ring; x += 55)
                if (x * x + z * z <= Ring * Ring && ++tries > 0 && gen.SurfaceHeight(start.X + x, start.Z + z) > Sea + 1) land++;
            var found = gen.DepositsNear(start.X, start.Z, Ring).Where(d => kinds.Contains(d.Kind)).Select(d => (Kind: Array.IndexOf(kinds, d.Kind), Far: Far(d, start))).ToList();
            lock (gate)
                foreach (var (kind, far) in found)
                {
                    if (far <= Close) close[kind]++;
                    if (far <= Ring) around[kind] += (double)Close * Close / (Ring * Ring) * tries / Math.Max(1, land);
                    nearest[kind] = Math.Min(nearest[kind], far);
                }
        });
        for (int k = 0; k < kinds.Length; k++)
        {
            Console.WriteLine($"    {kinds[k]}: {close[k]:0} Lager höchstens {Close} Blöcke vom Start, zu erwarten {around[k]:0}; das nächste {nearest[k]:0} Blöcke entfernt");
            Assert.True(close[k] >= 0.5 * around[k] && close[k] > 0, $"{kinds[k]}: nahe am Start so oft wie anderswo ({close[k]:0} statt {around[k]:0})");
            Assert.True(nearest[k] < 45, $"{kinds[k]}: darf neben dem Start liegen ({nearest[k]:0})");
        }
    }

    [Test]
    public static void EveryCellHasOneField()
    {
        foreach (long seed in Seeds.Take(3))
        {
            var gen = new TerrainGenerator(seed);
            foreach (var kind in TerrainGenerator.FieldKinds)
            {
                int cell = TerrainGenerator.FieldCell(kind), middle = C / cell, fields = 0, spare = 0, empty = 0;
                var spots = new List<(int X, int Z)>();
                for (int cz = middle - 3; cz <= middle + 3; cz++)
                for (int cx = middle - 3; cx <= middle + 3; cx++)
                {
                    var f = gen.FieldAt(kind, cx, cz);
                    Assert.True(ReferenceEquals(f, gen.FieldAt(kind, cx, cz)), "eine Masche wird einmal geplant");
                    fields++;
                    if (f.Spare) spare++;
                    spots.Add((f.X, f.Z));
                    if (f.Deposits.Length == 0) empty++;
                    foreach (var d in f.Deposits)
                    {
                        Assert.Equal(kind, d.Kind, "ein Feld, ein Erz");
                        Assert.True(Far(d, (f.X, f.Z)) <= TerrainGenerator.FieldRadius + 1 && d.RadiusH <= TerrainGenerator.BodyReach, $"{kind}: Lager im Feld");
                        Assert.True(Far(d, (f.X, f.Z)) + d.RadiusH <= f.Radius + 1, $"{kind}: der Umkreis fasst jedes Lager");
                        Assert.True(gen.GroundWithoutLakes(d.X, d.Z).Height > Sea, $"{kind}: kein Lager unter dem Meer");
                    }
                    if (!f.Spare) Assert.True(f.Deposits.Count(d => !d.Nest) >= 2, $"{kind}: ein Feld hat mehrere Lager");
                }
                Console.WriteLine($"    {seed} {kind}: {fields} Maschen, {spare} Ersatzvorkommen, {empty} im Meer");
                Assert.True(empty <= fields / 5 && spare <= fields * 0.5, $"{kind}: fast jede Masche hat ein richtiges Feld ({spare} Ersatz, {empty} leer von {fields})");
                Assert.True(spots.SelectMany((a, i) => spots.Skip(i + 1).Select(b => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z)))).Min() > cell * 0.2, $"{kind}: Felder liegen auseinander");
            }
        }
    }

    [Test]
    public static void OreSitsInItsRockAndTakesItsShape()
    {
        int all = 0, right = 0;
        foreach (long seed in Seeds.Take(4))
        {
            var gen = new TerrainGenerator(seed);
            foreach (var d in gen.DepositsNear(C, C, 1500))
            {
                ushort host = gen.HostRock(d.X, d.Y, d.Z);
                // Der Brocken im Gras ist dieselbe Sorte wie das Erz darunter
                ushort lump = Minerals.OreOfLoose(d.Hint);
                if (d.Hint != 0) Assert.True(OreScan.KindOf(lump) == OreScan.KindOf(d.Ore) && Minerals.VariantOf(lump) == d.Variant, $"{BlockRegistry.Get(d.Hint).Name} über {BlockRegistry.Get(d.Ore).Name}");
                Assert.True(d.Hint != 0 || !d.Nest || d.Kind == DepositKind.Phosphorite, $"{d.Kind}: jedes Nest hat einen Brocken");
                if (d.Casing != 0)
                {
                    // Ersatzvorkommen: Ringsum liegt das mitgebrachte Gestein
                    Assert.True(TerrainGenerator.HostsOre(d.Kind, d.Casing), $"{d.Kind}: die Hülle passt zum Erz");
                    int surface = gen.SurfaceHeight(d.X, d.Z);
                    int shell = Enumerable.Range(d.Y - d.RadiusV - 1, 2 * d.RadiusV + 3).Count(y => gen.RockAt(d.X, y, d.Z, surface) == d.Casing);
                    Assert.True(shell > 0, $"{d.Kind} bei {d.X} {d.Y} {d.Z}: Hülle aus {BlockRegistry.Get(d.Casing).Name}");
                    continue;
                }
                all++;
                // Gänge und Linsen anderen Gesteins dürfen den Körper schneiden, deshalb gilt es für fast alle
                bool layered = host is BlockIds.Sandstone or BlockIds.Limestone or BlockIds.Slate or Rocks.Chalk or Rocks.Conglomerate or Rocks.Claystone;
                bool limy = host is BlockIds.Limestone or Rocks.Chalk or Rocks.Marble, lava = host is BlockIds.Basalt or Rocks.Andesite;
                bool shape = d.Kind switch
                {
                    DepositKind.Copper => d.Variant == (limy ? OreVariant.Malachite : OreVariant.Common),
                    DepositKind.Iron => d.Variant == (layered ? OreVariant.Limonite : lava || host == Rocks.Marble ? OreVariant.Magnetite : OreVariant.Common),
                    _ => true,
                };
                if (shape && TerrainGenerator.HostsOre(d.Kind, host)) right++;
                if (d.Ore == Minerals.AnthraciteOre) Assert.True(gen.SurfaceHeight(d.X, d.Z) - d.Y >= 40, "Anthrazit liegt tief");
                if (d.Form == DepositForm.Vein && d.Kind is DepositKind.Copper or DepositKind.Tin or DepositKind.Bismuth) Assert.True(!layered || right < all, "Gänge stehen im Grundgebirge, im Marmor und in Lava");
            }
        }
        Console.WriteLine($"    {right} von {all} Lagern im passenden Gestein und in der passenden Gestalt");
        Assert.True(all > 600 && right >= 0.94 * all, $"Erz richtet sich nach dem Gestein ({right} von {all})");
    }

    [Test]
    public static void BodiesHangTogetherAndHaveTheirSize()
    {
        var gen = new TerrainGenerator(4711);
        // Größen nach dem Bauplan (Blöcke), an den Rändern etwas Luft für den unregelmäßigen Umriss
        (string Name, Func<Deposit, bool> Is, int Least, int Most)[] kinds =
        [
            ("Kupfernest", d => d.Kind == DepositKind.Copper && d.Nest, 25, 45), ("Zinnnest", d => d.Kind == DepositKind.Tin && d.Nest, 20, 45),
            ("Kupferlinse", d => d.Kind == DepositKind.Copper && d.Form == DepositForm.Lens, 120, 300), ("Kupfergang", d => d.Kind == DepositKind.Copper && d.Form == DepositForm.Vein, 120, 300),
            ("Zinngang", d => d.Kind == DepositKind.Tin && d.Form == DepositForm.Vein, 40, 90), ("Zink", d => d.Kind == DepositKind.Zinc && !d.Nest, 60, 120),
            ("Wismut", d => d.Kind == DepositKind.Bismuth && !d.Nest, 40, 80), ("Limonit", d => d.Variant == OreVariant.Limonite && !d.Nest, 200, 500),
            ("Hämatit und Magnetit", d => d.Kind == DepositKind.Iron && d.Variant != OreVariant.Limonite && !d.Nest && d.Volume > 550, 600, 1200),
            ("Braunkohle", d => d.Ore == Minerals.LigniteOre && !d.Nest, 400, 900), ("Steinkohle", d => d.Ore == BlockIds.CoalOre, 700, 1500),
            ("Bleinest", d => d.Kind == DepositKind.Lead && d.Nest, 20, 45), ("Bleiglanz", d => d.Kind == DepositKind.Lead && d.Variant != OreVariant.Cerussite, 60, 130),
            ("Weißbleierz", d => d.Kind == DepositKind.Lead && d.Variant == OreVariant.Cerussite && !d.Nest, 50, 90),
            ("Pyritnest", d => d.Kind == DepositKind.Pyrite && d.Nest, 18, 35), ("Pyrit", d => d.Kind == DepositKind.Pyrite && !d.Nest, 35, 80),
            ("Phosphorit", d => d.Kind == DepositKind.Phosphorite && gen.GeologyAt(d.X, d.Z).Kind is GeoProvince.Platform or GeoProvince.Basin, 300, 700),
        ];
        var deposits = gen.DepositsNear(C, C, 2600);
        foreach (var (name, fits, least, most) in kinds)
        {
            var some = deposits.Where(fits).Take(24).ToList();
            Assert.True(some.Count >= 6, $"{name}: genug zum Prüfen ({some.Count})");
            var sizes = new List<int>();
            foreach (var d in some)
            {
                var blocks = BlocksOf(gen, d);
                sizes.Add(blocks.Count);
                Assert.True(blocks.Count > 0 && Largest(blocks) >= 0.9 * blocks.Count, $"{name} bei {d.X} {d.Y} {d.Z}: hängt zusammen ({Largest(blocks)} von {blocks.Count} Blöcken)");
                Assert.True(blocks.All(b => Math.Abs(b.X - d.X) <= d.HalfX && Math.Abs(b.Z - d.Z) <= d.HalfZ && Math.Abs(b.Y - d.Y) <= d.RadiusV
                    && Math.Pow(b.X - d.X, 2) + Math.Pow(b.Z - d.Z, 2) <= Math.Pow(d.RadiusH + 1, 2)), $"{name}: bleibt in seinem Umriss");
                Assert.True(blocks.Any(b => b.X == d.X && b.Z == d.Z), $"{name}: reicht durch seine Mitte");
                var columns = blocks.GroupBy(b => (b.X, b.Z)).ToList();
                double thick = columns.Average(c => c.Count());
                if (d.Form == DepositForm.Seam) Assert.True(thick < 4.5 && d.Long > 3 * d.Thick, $"{name}: flach und weit ({thick:0.0} dick)");
                if (d.Form == DepositForm.Vein) // schmal, und steiler als flach
                    Assert.True(d.Long > 4 * d.Thick && blocks.Max(b => b.Y) - blocks.Min(b => b.Y) >= 2 * d.Thick + 1 && blocks.GroupBy(b => b.Y).All(l => l.Count() <= (2 * d.Long + 3) * (2 * d.Thick * 1.5 + 2.5)), $"{name}: ein schmaler Gang");
            }
            sizes.Sort();
            Console.WriteLine($"    {name}: {some.Count} geprüft, {sizes[0]} bis {sizes[^1]} Blöcke, Mitte {sizes[sizes.Count / 2]} (Plan {least} bis {most})");
            Assert.True(sizes[0] >= 0.6 * least && sizes[^1] <= 1.4 * most && sizes[sizes.Count / 2] >= least && sizes[sizes.Count / 2] <= most, $"{name}: {least} bis {most} Blöcke groß ({sizes[0]} bis {sizes[^1]})");
        }
    }

    private static HashSet<BlockPos> BlocksOf(TerrainGenerator gen, Deposit d)
    {
        var blocks = new HashSet<BlockPos>();
        for (int z = d.Z - d.HalfZ - 2; z <= d.Z + d.HalfZ + 2; z++)
        for (int x = d.X - d.HalfX - 2; x <= d.X + d.HalfX + 2; x++)
        {
            var slice = gen.SliceOf(d, x, z);
            for (int y = slice.From; y <= slice.To; y++)
                if (slice.Holds(y)) blocks.Add(new BlockPos(x, y, z));
        }
        return blocks;
    }

    /// <summary>Größtes zusammenhängendes Stück; über Eck gilt als verbunden, denn dort sieht man beim Graben das nächste Erz.</summary>
    private static int Largest(HashSet<BlockPos> blocks)
    {
        var left = new HashSet<BlockPos>(blocks);
        int best = 0;
        while (left.Count > best)
        {
            var queue = new Queue<BlockPos>([left.First()]);
            left.Remove(queue.Peek());
            int size = 0;
            while (queue.TryDequeue(out var p))
            {
                size++;
                for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (left.Remove(p.Offset(dx, dy, dz))) queue.Enqueue(p.Offset(dx, dy, dz));
            }
            best = Math.Max(best, size);
        }
        return best;
    }

    [Test]
    public static void DeeperOreIsRicher()
    {
        // Nicht nur Eisen: Kupfer und Zinn sind unten im Mittel ebenfalls besser
        foreach (var kind in new[] { DepositKind.Copper, DepositKind.Tin, DepositKind.Iron })
        {
            var high = new List<double>();
            var low = new List<double>();
            foreach (long seed in Seeds.Take(4))
            {
                var gen = new TerrainGenerator(seed);
                int middle = C / TerrainGenerator.FieldCell(kind);
                var fields = Enumerable.Range(0, 25).Select(i => gen.FieldAt(kind, middle + i % 5 - 2, middle + i / 5 - 2));
                foreach (var d in fields.SelectMany(f => f.Deposits).Where(d => !d.Nest))
                {
                    int depth = gen.SurfaceHeight(d.X, d.Z) - d.Y;
                    if (depth is > 30 and < 45) continue;
                    double grade = Enumerable.Range(0, 24).Average(i => (int)Ores.Of(gen.OreAt(d, d.X + i, d.Y, d.Z))!.Value.Grade);
                    (depth <= 30 ? high : low).Add(grade);
                }
            }
            Console.WriteLine($"    {kind}: Güte flach {high.Average():0.00} ({high.Count} Lager), tief {low.Average():0.00} ({low.Count})");
            Assert.True(high.Count >= 15 && low.Count >= 15 && low.Average() > high.Average() + 0.35, $"{kind}: unten reicher ({high.Average():0.00} → {low.Average():0.00})");
        }
    }

    /// <summary>
    /// In fertigen Chunks: Unter jedem Brocken steht höchstens zwölf Blöcke tief wirklich sein Erz, auch wo Höhlen im Weg waren, und jedes Nest hat
    /// einen Brocken. Gemessen über acht Startzahlen fehlt er bei gut einem von tausend: Dort liegt ein Findling auf dem ganzen Nest, oder ein Schacht hat es geholt.
    /// </summary>
    [Test]
    public static void LumpsLieOnlyOverShallowOre()
    {
        int all = 0, shown = 0, lumps = 0;
        Parallel.ForEach((long[])[4711, 12345, 20261224, 777, 5, 86420], seed =>
        {
            var gen = new TerrainGenerator(seed);
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort At(int x, int y, int z)
            {
                var pos = new BlockPos(x, y, z);
                if (!chunks.TryGetValue(pos.Chunk, out var chunk)) chunks[pos.Chunk] = chunk = gen.Generate(pos.Chunk);
                return chunk.Get(x & 31, y & 31, z & 31);
            }
            foreach (var d in gen.DepositsNear(C, C, 700).Where(d => d.Nest && d.Hint != 0))
            {
                int depth = gen.SurfaceHeight(d.X, d.Z) - d.Y, here = 0, seen = 0;
                Assert.True(depth is >= 3 and <= TerrainGenerator.HintDepth, $"{d.Kind}: Nest dicht unter dem Gras ({depth})");
                for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
                for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
                {
                    int top = gen.SurfaceHeight(x, z);
                    ushort id = At(x, top + 1, z), from = Minerals.OreOfLoose(id);
                    if (from == 0 || gen.Structures.PlanAt(x, z) is not null) continue; // in Ruinen liegen welche als Beute
                    seen++;
                    Assert.True(Enumerable.Range(1, TerrainGenerator.HintDepth).Any(k => OreScan.KindOf(At(x, top - k, z)) == OreScan.KindOf(from)),
                        $"Startzahl {seed}, {BlockRegistry.Get(id).Name} bei {x} {z}: Sein Erz steht höchstens {TerrainGenerator.HintDepth} Blöcke darunter");
                    if (id == d.Hint) here++;
                }
                Interlocked.Increment(ref all);
                Interlocked.Add(ref lumps, seen);
                if (here > 0) Interlocked.Increment(ref shown);
            }
        });
        Console.WriteLine($"    {shown} von {all} Nestern zeigen Brocken, zusammen {lumps}");
        Assert.True(all >= 1000 && shown >= 0.995 * all, $"jedes Nest verrät sich ({shown} von {all})");
    }

    [Test]
    public static void SaltpeterGrowsOnCaveWallsOnly()
    {
        var gen = new TerrainGenerator(99);
        int patches = 0, crusts = 0, open = 0, rich = 0;
        foreach (var p in gen.SaltpeterNear(C, C, 700).Take(40))
        {
            patches++;
            int here = 0;
            for (int cy = p.Y - p.Radius >> 5; cy <= p.Y + p.Radius >> 5; cy++)
            for (int cz = p.Z - p.Radius >> 5; cz <= p.Z + p.Radius >> 5; cz++)
            for (int cx = p.X - p.Radius >> 5; cx <= p.X + p.Radius >> 5; cx++)
            {
                var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                {
                    if (chunk.Get(x, y, z) != BlockIds.SaltpeterOre) continue;
                    here++;
                    crusts++;
                    bool Air(int ax, int ay, int az) => (uint)ax >= 32 || (uint)ay >= 32 || (uint)az >= 32 || !BlockRegistry.IsOpaque(chunk.Get(ax, ay, az));
                    if (Air(x - 1, y, z) || Air(x + 1, y, z) || Air(x, y - 1, z) || Air(x, y, z - 1) || Air(x, y, z + 1)) open++;
                }
            }
            if (here >= 15) rich++;
        }
        Console.WriteLine($"    {patches} Flecken, {crusts} Blöcke Salpetergestein, {open} davon an Luft");
        Assert.True(patches >= 20 && rich >= 0.8 * patches, $"Flecken haben etwas zu bieten ({rich} von {patches})");
        Assert.Equal(crusts, open, "Salpeter liegt immer offen an der Höhlenwand");
    }

    [Test]
    public static void TheSameWorldInAnyOrder()
    {
        // Zwei Erzeuger, die Lager und Chunks in entgegengesetzter Reihenfolge planen
        var one = new TerrainGenerator(12345);
        var two = new TerrainGenerator(12345);
        var spots = one.DepositsNear(C, C, 700).Where((_, i) => i % 9 == 0).Select(d => new BlockPos(d.X, d.Y, d.Z).Chunk).Distinct().Take(50).ToList();
        two.DepositsNear(C + 4000, C - 3000, 900);
        var first = spots.ToDictionary(p => p, p => one.Generate(p));
        foreach (var p in Enumerable.Reverse(spots))
        {
            var other = two.Generate(p);
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
                Assert.Equal(first[p].Get(x, y, z), other.Get(x, y, z), $"Chunk {p}: gleicher Block bei {x} {y} {z}");
        }
        Assert.True(one.DepositsNear(C, C, 900).SequenceEqual(two.DepositsNear(C, C, 900)), "gleiche Lager in gleicher Reihenfolge");
        // Ein kleiner Ausschnitt nennt dieselben Lager wie ein großer
        var wide = one.DepositsNear(C, C, 600).Where(d => d.Overlaps(C - 40, C - 40, C + 40, C + 40)).ToHashSet();
        Assert.True(wide.SetEquals(one.DepositsIn(C - 40, C - 40, C + 40, C + 40)), "ein Ausschnitt lässt kein Lager aus");
    }
}
