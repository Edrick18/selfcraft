using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die kleinen Lager der Tiefe: wie viel dort liegt und wie ungleich, dass sie nur ihr Wirtsgestein ersetzen und oben nichts ändern, und dass jedes Mittel der
/// Erzsuche weiter die Wahrheit sagt. Kein Test hängt an einem festen Ort: Alle suchen sich ihre Lager selbst.
/// </summary>
public static class DeepOreTests
{
    private const int C = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize, Mask = WorldConstants.ChunkMask, Sea = WorldConstants.SeaLevel;

    private static readonly long[] Seeds = [4711, 12345, 20261224, 777, 99, 31337];
    private static readonly DepositKind[] Kinds = [DepositKind.Copper, DepositKind.Tin, DepositKind.Coal, DepositKind.Zinc, DepositKind.Bismuth];

    private static IReadOnlyList<Deposit> Deep(TerrainGenerator gen, int range) => gen.DeepOresIn(C - range, C - range, C + range, C + range);

    /// <summary>Fertige Chunks, jeder nur einmal erzeugt.</summary>
    private sealed class Land(TerrainGenerator gen) : IBlockAccess
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = [];

        public ushort GetBlock(int x, int y, int z)
        {
            var pos = new BlockPos(x, y, z).Chunk;
            if (!_chunks.TryGetValue(pos, out var chunk)) _chunks[pos] = chunk = gen.Generate(pos);
            return chunk.Get(x & Mask, y & Mask, z & Mask);
        }

        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Die Stellen, an denen ein Lager Erz führen will, von oben nach unten.</summary>
    private static List<BlockPos> Body(TerrainGenerator gen, Deposit d)
    {
        var body = new List<BlockPos>();
        for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
        for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
        {
            var slice = gen.SliceOf(d, x, z);
            for (int y = slice.To; y >= slice.From; y--)
                if (slice.Holds(y)) body.Add(new BlockPos(x, y, z));
        }
        return body;
    }

    // ---------------- Mengen ----------------

    /// <summary>
    /// Blöcke je km² Land, nach Plan gezählt (Höhlen und Ränder nehmen in fertigen Chunks noch rund ein Sechstel weg), dazu Größe und Dicke, und dass es reiche
    /// und leere Gegenden gibt.
    /// </summary>
    [Test]
    public static void TheDepthIsRichButNotEverywhere()
    {
        const int Tile = 2 * TerrainGenerator.DeepCell, Half = 5;
        double land = 0;
        var blocks = Kinds.ToDictionary(k => k, _ => new List<int>());
        var columns = Kinds.ToDictionary(k => k, _ => 0);
        var tiles = Kinds.ToDictionary(k => k, _ => new List<int>());
        var coal = new Dictionary<ushort, List<int>>();
        object gate = new();
        Parallel.ForEach(Seeds, seed =>
        {
            var gen = new TerrainGenerator(seed);
            for (int tz = -Half; tz < Half; tz++)
            for (int tx = -Half; tx < Half; tx++)
            {
                int x0 = C + tx * Tile, z0 = C + tz * Tile;
                int dry = Enumerable.Range(0, 36).Count(k => gen.SurfaceHeight(x0 + (2 * (k % 6) + 1) * Tile / 12, z0 + (2 * (k / 6) + 1) * Tile / 12) > Sea);
                var mine = gen.DeepOresIn(x0, z0, x0 + Tile - 1, z0 + Tile - 1).Where(d => d.X >= x0 && d.X < x0 + Tile && d.Z >= z0 && d.Z < z0 + Tile)
                    .Select(d => (Lode: d, Body: Body(gen, d))).ToList();
                lock (gate)
                {
                    land += dry / 36.0 * Tile * Tile / 1e6;
                    foreach (var (d, body) in mine)
                    {
                        Assert.True(d.RadiusH <= TerrainGenerator.DeepReach && d.Casing == 0 && d.Hint == BlockIds.Air && !d.Nest, $"{d}: klein, ohne eigenes Gestein, ohne Brocken im Gras");
                        blocks[d.Kind].Add(body.Count);
                        columns[d.Kind] += body.Select(p => (p.X, p.Z)).Distinct().Count();
                        if (d.Kind == DepositKind.Coal) (coal.TryGetValue(d.Ore, out var depths) ? depths : coal[d.Ore] = []).Add(gen.SurfaceHeight(d.X, d.Z) - d.Y);
                    }
                    if (dry >= 30)
                        foreach (var k in Kinds) tiles[k].Add(mine.Where(m => m.Lode.Kind == k).Sum(m => m.Body.Count));
                }
            }
        });
        // Blöcke je km² nach Plan, und zwischen welchen Größen die mittleren acht Zehntel liegen
        foreach (var (kind, want, small, large) in new[] { (DepositKind.Copper, 5400, 40, 150), (DepositKind.Tin, 2050, 20, 70), (DepositKind.Zinc, 1300, 15, 45), (DepositKind.Bismuth, 1050, 15, 55), (DepositKind.Coal, 9800, 140, 400) })
        {
            var sizes = blocks[kind].Order().ToList();
            double much = sizes.Sum() / land, thick = sizes.Sum() / (double)columns[kind], all = tiles[kind].Sum();
            var rich = tiles[kind].OrderDescending().ToList();
            double empty = rich.Count(n => n == 0) / (double)rich.Count, top = rich.Take(rich.Count / 10).Sum() / all;
            Console.WriteLine($"    {kind,-8} {sizes.Count / land:0} Lager, {much:0} Blöcke je km², {sizes[sizes.Count / 10]} bis {sizes[sizes.Count * 9 / 10]} je Lager, {thick:0.00} dick; {empty:P0} der Viertelkilometer leer, das reichste Zehntel hält {top:P0}");
            Assert.True(Math.Abs(much / want - 1) < 0.25, $"{kind}: {much:0} statt {want} Blöcke je km² Land");
            Assert.True(sizes[sizes.Count / 10] >= small && sizes[sizes.Count * 9 / 10] <= large, $"{kind}: eher kleine Lager ({sizes[sizes.Count / 10]} bis {sizes[sizes.Count * 9 / 10]})");
            Assert.True(thick <= 2, $"{kind}: ein bis zwei Blöcke dick ({thick:0.00})");
            Assert.True(empty is > 0.2 and < 0.65 && top > 0.25, $"{kind}: reiche und leere Gegenden ({empty:P0} leer, {top:P0} im reichsten Zehntel)");
        }
        double Middle(ushort ore) => coal[ore].Order().ElementAt(coal[ore].Count / 2);
        Assert.True(Middle(Minerals.LigniteOre) < Middle(BlockIds.CoalOre) && Middle(BlockIds.CoalOre) < Middle(Minerals.AnthraciteOre), "je tiefer, desto bessere Kohle");
    }

    /// <summary>Die Welteinstellung für Erz gilt auch hier.</summary>
    [Test]
    public static void TheWorldSettingCounts()
    {
        int Count(double rate) => Seeds.Take(3).Sum(seed => Deep(new TerrainGenerator(seed) { Options = new WorldGenOptions { OreRate = rate } }, 700).Count);
        int none = Count(0), normal = Count(1), plenty = Count(2);
        Assert.True(none == 0 && normal > 100 && plenty > normal * 1.6, $"kein Erz {none}, gewöhnlich {normal}, doppelt {plenty}");
    }

    // ---------------- Alles andere bleibt ----------------

    /// <summary>
    /// Mit und ohne sie, Block für Block, auch unter Felswänden: Neu ist nur Erz an Stelle seines Wirtsgesteins, tiefer als <see cref="TerrainGenerator.DeepTop"/>
    /// unter der niedrigsten Säule ringsum. Nichts davon grenzt an Luft oder Wasser unter freiem Himmel, und kein Brocken im Gras kommt hinzu.
    /// </summary>
    [Test]
    public static void NothingChangesWhereOneCanSeeIt()
    {
        int ore = 0, chunks = 0, walls = 0, held = 0;
        Parallel.ForEach(Seeds.Take(4), seed =>
        {
            var with = new TerrainGenerator(seed) { RichLodes = false, OreContent = false }; // ihren Zuwachs prüft RichLodeTests.DeepGrowthStaysDeep
            var without = new TerrainGenerator(seed) { DeepOres = false, RichLodes = false, OreContent = false };
            Assert.True(with.DepositsNear(C, C, 1000).SequenceEqual(without.DepositsNear(C, C, 1000)) && Deep(without, 400).Count == 0, "dieselben Felder, Nester und Lagen");
            Assert.Equal(with.FindSpawn(C, C), without.FindSpawn(C, C), "derselbe Start");
            int Low(int x, int z, int range)
            {
                int low = int.MaxValue;
                for (int dz = -range; dz <= range; dz++)
                for (int dx = -range; dx <= range; dx++) low = Math.Min(low, with.SurfaceHeight(x + dx, z + dz));
                return low;
            }
            var all = Deep(with, 1500);
            // Lager, die ohne die Regel für Wände offen stünden: daneben fällt das Gelände bis unter ihre Oberkante
            bool Steep(Deposit d) => Enumerable.Range(0, 8).Any(k => with.SurfaceHeight(d.X + (int)(Math.Cos(k * Math.Tau / 8) * 9), d.Z + (int)(Math.Sin(k * Math.Tau / 8) * 9)) <= d.Y + d.RadiusV);
            var steep = all.Where(Steep).Take(6).ToList();
            for (int range = 2200; steep.Count < 3 && range < 4500; range += 700) steep = Deep(with, range).Where(Steep).Take(6).ToList(); // in flachem Land weiter draußen
            Interlocked.Add(ref walls, steep.Count);
            var places = all.GroupBy(d => d.Kind).SelectMany(g => g.Take(2)).Concat(steep)
                .SelectMany(d => new[] { (d.X - d.HalfX / 2, d.Z - d.HalfZ / 2), (d.X + d.HalfX / 2, d.Z + d.HalfZ / 2) })
                .Select(p => new BlockPos(p.Item1, 0, p.Item2).Chunk).Distinct();
            foreach (var column in places)
                for (int cy = 0; cy < 8; cy++)
                {
                    var pos = column with { Y = cy };
                    Chunk a = with.Generate(pos), b = without.Generate(pos);
                    var o = pos.Origin;
                    var lodes = with.DeepOresIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
                    Interlocked.Increment(ref chunks);
                    for (int ly = 0; ly < S; ly++)
                    for (int lz = 0; lz < S; lz++)
                    for (int lx = 0; lx < S; lx++)
                    {
                        ushort now = a.Get(lx, ly, lz), before = b.Get(lx, ly, lz);
                        if (now == before) continue;
                        int x = o.X + lx, y = o.Y + ly, z = o.Z + lz;
                        string where = $"{seed} bei {x} {y} {z}: aus {BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}";
                        Assert.True(lodes.Any(d => with.InDeposit(d, x, y, z) && TerrainGenerator.HostsDeep(d, before) && TerrainGenerator.HostsOre(d.Kind, before) && now == with.OreAt(d, x, y, z)), where);
                        Assert.True(Minerals.VariantOf(now) == OreVariant.Malachite ? before is BlockIds.Limestone or Rocks.Chalk or Rocks.Marble : OreScan.KindOf(now) != OreScan.Copper || before is not (BlockIds.Limestone or Rocks.Chalk or Rocks.Marble), $"{where}: Malachit nur im Kalk");
                        Assert.True(y < Low(x, z, TerrainGenerator.DeepWall) - TerrainGenerator.DeepTop, $"{where}: zu flach");
                        foreach (var (nx, ny, nz) in PowerNet.Dirs)
                            Assert.True(y + ny <= with.SurfaceHeight(x + nx, z + nz), $"{where}: offen unter freiem Himmel");
                        Interlocked.Increment(ref ore);
                    }
                }
            foreach (var d in steep)
                foreach (var p in Body(with, d))
                    if (p.Y < with.SurfaceHeight(p.X, p.Z) - TerrainGenerator.DeepTop && p.Y >= Low(p.X, p.Z, 1)) Interlocked.Increment(ref held);
        });
        Console.WriteLine($"    {ore} Blöcke Erz in {chunks} Chunks; {walls} Lager an Wänden, {held} ihrer Blöcke stünden dort offen");
        Assert.True(ore > 1000 && walls >= 8 && held > 0, $"es wurde wirklich geprüft ({ore}, {walls}, {held})");
    }

    /// <summary>Die Lager der Tiefe hängen nur an Startzahl und Ort: Zwei Welten in verschiedener Reihenfolge erzeugt sind gleich, und die Auskunft über einen Block stimmt mit dem Chunk.</summary>
    [Test]
    public static void TheOrderOfChunksDoesNotMatter()
    {
        int seen = 0;
        Parallel.ForEach(Seeds.Take(4), seed =>
        {
            TerrainGenerator one = new(seed), two = new(seed), three = new(seed);
            var lodes = Deep(one, 500).Take(8).ToList();
            var places = lodes.SelectMany(d => Body(one, d).Select(p => p.Chunk)).Distinct().ToList();
            var first = places.ToDictionary(p => p, one.Generate);
            foreach (var p in Enumerable.Reverse(places))
            {
                var again = two.Generate(p);
                for (int i = 0; i < S * S * S; i++)
                    Assert.Equal(first[p].Get(i & Mask, i >> 10, i >> 5 & Mask), again.Get(i & Mask, i >> 10, i >> 5 & Mask), $"{seed}, Chunk {p}");
            }
            foreach (var d in Enumerable.Reverse(lodes))
                foreach (var p in Body(one, d))
                {
                    ushort block = first[p.Chunk].Get(p.X & Mask, p.Y & Mask, p.Z & Mask);
                    if (OreScan.KindOf(block) != OreTraces.KindOf(d.Kind)) continue;
                    Assert.Equal(block, three.RockAt(p.X, p.Y, p.Z, three.SurfaceHeight(p.X, p.Z)), $"{seed}: Auskunft bei {p}");
                    Interlocked.Increment(ref seen);
                }
        });
        Assert.True(seen > 1000, $"{seen} Blöcke verglichen");
    }

    // ---------------- Suchen ----------------

    /// <summary>
    /// Hammerprobe, Waschpfanne und Brocken führen weiter nur zu Feldern, Nestern und Lagen: Ihre Stufen sind mit und ohne die Lager der Tiefe gleich, auch genau
    /// darüber. Und sie behaupten nirgends, unten sei nichts: Ohne Spur heißt es „keine Spur“, und das Lexikon sagt, was sie nicht hören.
    /// </summary>
    [Test]
    public static void TheSearchFromAboveStillLeadsToFields()
    {
        int silent = 0, places = 0;
        Parallel.ForEach(Seeds, seed =>
        {
            TerrainGenerator with = new(seed), without = new(seed) { DeepOres = false };
            foreach (var d in Deep(with, 900).Where((_, i) => i % 7 == 0))
            {
                byte[] levels = OreTraces.At(with, d.X, d.Z);
                Assert.True(levels.SequenceEqual(OreTraces.At(without, d.X, d.Z)), $"{seed}: dieselben Stufen über {d.Kind} bei {d.X} {d.Z}");
                Assert.True(OreTraces.ForPan(with, d.X, d.Z).SequenceEqual(OreTraces.ForPan(without, d.X, d.Z)), $"{seed}: dieselben Körner bei {d.X} {d.Z}");
                Assert.True(!with.DepositsNear(d.X, d.Z, 0).Contains(d), "die Suche kennt es nicht");
                Interlocked.Increment(ref places);
                if (levels[OreTraces.KindOf(d.Kind)] == 0) Interlocked.Increment(ref silent);
            }
        });
        Console.WriteLine($"    {places} Lager der Tiefe, über {silent} davon keine Spur ihres Erzes");
        Assert.True(places > 60 && silent > places / 10, "oft ist oben keine Spur");
        Assert.Equal("keine Spur", OreTraces.LevelNames[0], "so heißt das auf Zettel und Karte");
        foreach (string id in new[] { "guide:erze", "guide:geologenhammer", "guide:bohrkern" })
        {
            string text = string.Join(" ", Lexicon.Pages.Single(p => p.Id == id).Parts.Select(p => string.Join(" ", p.Lines)));
            Assert.True(text.Contains("kleine Lager") || text.Contains("kleinen Lager"), $"{id}: nennt die kleinen Lager der Tiefe");
        }
    }

    /// <summary>In keinem Lager, das die Suche kennt, steckt fremdes Erz derselben Sorte: Sonst gälte ein leergeräumtes noch als voll.</summary>
    [Test]
    public static void AnEmptiedLodeCountsAsEmpty()
    {
        int near = 0;
        Parallel.ForEach(Seeds, seed =>
        {
            var gen = new TerrainGenerator(seed);
            foreach (var d in Deep(gen, 1200))
            {
                var lodes = gen.DepositsNear(d.X, d.Z, 30).Where(o => o.Kind == d.Kind && o.Overlaps(d.X - d.HalfX, d.Z - d.HalfZ, d.X + d.HalfX, d.Z + d.HalfZ)).ToList();
                if (lodes.Count == 0) continue;
                Interlocked.Increment(ref near);
                foreach (var p in Body(gen, d))
                    foreach (var o in lodes)
                        Assert.True(Math.Abs(p.X - o.X) > o.HalfX || Math.Abs(p.Z - o.Z) > o.HalfZ || Math.Abs(p.Y - o.Y) > o.RadiusV
                            || OreScan.KindOf(gen.RockAt(p.X, p.Y, p.Z, gen.SurfaceHeight(p.X, p.Z))) != OreTraces.KindOf(d.Kind), $"{seed}: {d.Kind} bei {p} steckt im Lager bei {o.X} {o.Y} {o.Z}");
            }
        });
        Assert.True(near > 5, $"{near} Lager liegen über oder unter einem der Felder");
    }

    /// <summary>Je Startzahl und Erz ein Lager, von dem in den fertigen Chunks etwas steht, mit einem seiner Blöcke, über dem lange kein anderes Erz kommt.</summary>
    private static List<(long Seed, TerrainGenerator Gen, Land Land, Deposit Lode, BlockPos At)> Standing()
    {
        var found = new List<(long, TerrainGenerator, Land, Deposit, BlockPos)>();
        Parallel.ForEach(Seeds.Take(4), seed =>
        {
            var gen = new TerrainGenerator(seed);
            var land = new Land(gen);
            foreach (var kinds in Deep(gen, 1500).GroupBy(d => d.Kind))
                foreach (var d in kinds.Take(12))
                {
                    int kind = OreTraces.KindOf(d.Kind);
                    var at = Body(gen, d).Where(p => OreScan.KindOf(land.GetBlock(p.X, p.Y, p.Z)) == kind).OrderBy(p => Math.Abs(p.X - d.X) + Math.Abs(p.Z - d.Z)).ThenByDescending(p => p.Y).Take(1).ToList();
                    if (at.Count == 0) continue;
                    lock (found) found.Add((seed, gen, land, d, at[0]));
                    break;
                }
        });
        Assert.True(found.Select(f => f.Item4.Kind).Distinct().Count() == Kinds.Length, "von jedem Erz steht ein Lager");
        return found;
    }

    /// <summary>Handbohrer: Der Kern zeigt das Lager in seiner Tiefe, und so kommt es auf die Karte.</summary>
    [Test]
    public static void TheCoreDrillFindsThem()
    {
        foreach (var (seed, gen, land, d, at) in Standing())
        {
            int kind = OreTraces.KindOf(d.Kind), surface = gen.SurfaceHeight(at.X, at.Z);
            // von der Oberfläche, oder aus einem Stollen, wenn es tiefer liegt, als die Stangen reichen
            int top = Math.Min(surface, at.Y + Prospecting.MaxDrillReach - 1);
            var core = new DrillCore(at.X, top, at.Z, [.. Enumerable.Range(0, Prospecting.MaxDrillReach).Select(k => top - k).Where(y => y > 4).Select(y => Prospecting.LayerOf(land.GetBlock(at.X, y, at.Z)))]);
            Assert.Equal(land.GetBlock(at.X, at.Y, at.Z), core.Layers[top - at.Y], $"{seed}: {d.Kind} bei {at} liegt im Kern");
            var sample = core.Sample(surface);
            Assert.Equal((byte)OreTraces.MaxLevel, sample.Levels[kind], $"{seed}: {d.Kind} steht auf der Karte");
            Assert.True(sample.Depths![kind] > 0 && sample.Depths[kind] <= surface - at.Y + 1, $"{seed}: {d.Kind} {surface - at.Y + 1} tief, Karte {sample.Depths[kind]}");
        }
    }

    /// <summary>Abklopfen: Wer unten im Stollen gegen den Fels klopft, hört das Lager; weiter weg klingt es dumpfer.</summary>
    [Test]
    public static void TappingHearsThem()
    {
        foreach (var (seed, _, land, d, at) in Standing())
        {
            TapTone Tone(Metal m, int off) => Prospecting.ToneAt(Prospecting.NearestOre(land, at.Offset(0, off, 0), Prospecting.TapRange(m)));
            Assert.Equal(TapTone.Sing, Tone(Metal.Copper, Prospecting.SingRange), $"{seed}: {d.Kind} bei {at}, gleich dahinter");
            Assert.True(Tone(Metal.Copper, Prospecting.RingRange) >= TapTone.Ring && Tone(Metal.Copper, Prospecting.TapRange(Metal.Copper)) >= TapTone.Faint
                && Tone(Metal.Steel, Prospecting.TapRange(Metal.Steel)) >= TapTone.Faint, $"{seed}: {d.Kind} bei {at}, in Reichweite");
        }
    }

    /// <summary>Erzscanner: Aus einem Stollen darüber leuchtet das Lager in seiner Farbe auf.</summary>
    [Test]
    public static void TheScannerShowsThem()
    {
        foreach (var (seed, _, land, d, at) in Standing())
        {
            var dots = OreScan.Scan(land, at.Offset(0, 9, 0).Center, new Vec3d(0, -1, 0));
            Assert.True(dots.Any(p => p.Kind == OreTraces.KindOf(d.Kind)), $"{seed}: {d.Kind} bei {at} auf dem Schirm");
        }
    }
}
