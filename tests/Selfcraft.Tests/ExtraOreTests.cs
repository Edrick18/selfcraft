using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die zusätzlichen Fundstellen (Richtung Vintage Story): wie viele Lager je Erz und Fläche es nun gibt, dass sie nur Gestein ersetzen und
/// nur Brocken dazulegen und dass die Regler der Welteinstellungen auch für sie gelten.
/// </summary>
public static class ExtraOreTests
{
    private const int C = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize;

    private static readonly long[] Seeds = [4711, 12345, 777, 20261224];

    private static string Group(DepositKind kind) => kind switch
    {
        DepositKind.Copper => "Kupfer", DepositKind.Tin => "Zinn", DepositKind.Iron => "Eisen", DepositKind.Coal => "Kohle", DepositKind.Zinc => "Zink",
        DepositKind.Bismuth => "Wismut", DepositKind.Phosphorite => "Phosphorit", DepositKind.Chromite => "Chrom", DepositKind.Lead => "Blei", _ => "Pyrit",
    };

    /// <summary>
    /// Lager je km², gezählt nach ihrer Mitte: mindestens so viele je Erz (vorher etwa Kupfer 120, Blei 24, Zink 44, Wismut 43, Kohle 41, Zinn 62,
    /// Phosphorit 16, Chrom 3, Gold 29), in der Rangfolge wie in Vintage Story, und jede neue steht für sich.
    /// </summary>
    [Test]
    public static void EveryOreHasMoreSitesPerArea()
    {
        const int side = 2048;
        var count = new Dictionary<string, int>();
        int surface = 0, gold = 0, crowded = 0, extras = 0;
        object gate = new();
        Parallel.ForEach(Seeds, seed =>
        {
            var gen = new TerrainGenerator(seed);
            int x0 = C - side / 2, x1 = x0 + side - 1;
            bool In(int x, int z) => x >= x0 && x <= x1 && z >= x0 && z <= x1;
            var old = gen.DepositsIn(x0, x0, x1, x1).Concat(gen.DeepOresIn(x0, x0, x1, x1)).ToList();
            var more = gen.ExtraOresIn(x0, x0, x1, x1);
            // Jede neue hält Abstand: Sie berührt kein altes Lager in ihrer Höhe
            int near = more.Take(300).Count(e => old.Any(o => System.Math.Abs(o.Y - e.Y) <= o.RadiusV + e.RadiusV
                && o.Overlaps(e.X - e.HalfX, e.Z - e.HalfZ, e.X + e.HalfX, e.Z + e.HalfZ)));
            int seams = gen.SeamsNear(C, C, side / 2).Count() + gen.ExtraSeamsNear(C, C, side / 2).Count();
            lock (gate)
            {
                crowded += near;
                extras += more.Count;
                gold += seams;
                foreach (var d in old.Concat(more).Where(d => In(d.X, d.Z)))
                {
                    count[Group(d.Kind)] = count.GetValueOrDefault(Group(d.Kind)) + 1;
                    if (d.Nest && d.Kind == DepositKind.Copper) surface++;
                }
            }
        });
        double km2 = Seeds.Length * (double)side * side / 1e6;
        double PerKm2(string ore) => count.GetValueOrDefault(ore) / km2;
        Console.WriteLine("    je km²: " + string.Join(", ", count.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value / km2:0}"))
            + $", Kupfernester {surface / km2:0}, Goldgänge {gold / km2:0}");
        foreach (var (ore, least) in new (string, double)[] { ("Kupfer", 190), ("Blei", 80), ("Zink", 70), ("Wismut", 60), ("Kohle", 60), ("Zinn", 60), ("Phosphorit", 30), ("Chrom", 28) })
            Assert.True(PerKm2(ore) >= least, $"{ore}: {PerKm2(ore):0.0} Lager je km², mindestens {least}");
        Assert.True(surface / km2 >= 68, $"{surface / km2:0} Kupfernester je km²");
        Assert.True(gold / km2 >= 36, $"{gold / km2:0} Goldgänge je km²");
        Assert.True(PerKm2("Kupfer") > PerKm2("Blei") && PerKm2("Blei") > PerKm2("Zink") && new[] { "Wismut", "Kohle", "Zinn" }.All(o =>
            PerKm2("Zink") > PerKm2(o) && PerKm2(o) > PerKm2("Phosphorit") && PerKm2(o) > PerKm2("Chrom") && PerKm2(o) > PerKm2("Eisen")), "Rangfolge wie in Vintage Story");
        Assert.True(extras > 0 && crowded == 0, $"{crowded} von den neuen Lagern stecken in einem alten");
    }

    [Test]
    public static void OnlyRockBecomesOreAndOnlyPiecesAreAdded()
    {
        int ore = 0, pieces = 0;
        var wrong = new List<string>();
        foreach (long seed in new long[] { 4711, 12345 })
        {
            TerrainGenerator with = new(seed), without = new(seed) { ExtraOres = false };
            var lodes = with.ExtraOresIn(C - 400, C - 400, C + 400, C + 400);
            var spots = lodes.Where(d => d.Nest).Take(8).Concat(lodes.Where(d => !d.Nest).Take(8));
            var done = new HashSet<ChunkPos>();
            foreach (var d in spots)
            {
                int cx = d.X >> 5, cz = d.Z >> 5, top = (with.SurfaceHeight(d.X, d.Z) + 1) >> 5;
                for (int cy = 0; cy <= top + 1; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    if (!done.Add(pos)) continue;
                    Chunk a = without.Generate(pos), b = with.Generate(pos);
                    for (int y = 0; y < S; y++)
                    for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        ushort old = a.Get(x, y, z), now = b.Get(x, y, z);
                        if (old == now) continue;
                        if (BlockRegistry.IsRock(old) && (Minerals.AllOres.Contains(now) || now is Glazing.QuartzVein or Glazing.GoldVein)) ore++;
                        else if (old is BlockIds.Air or BlockIds.TallGrass && BlockRegistry.IsLoose(now)) pieces++;
                        else wrong.Add($"{pos}: {old} -> {now}");
                    }
                }
            }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} andere Änderungen, etwa {string.Join("; ", wrong.Take(5))}");
        Assert.True(ore > 0 && pieces > 0, $"{ore} neue Erzblöcke, {pieces} neue Brocken");
    }

    /// <summary>Die Erzsuche zeigt die neuen Lager wie die alten, auch die Linsen unten, und was sie zeigt, liegt auch da.</summary>
    [Test]
    public static void TheOreSearchShowsThem()
    {
        TerrainGenerator with = new(4711), without = new(4711) { ExtraOres = false }, none = new(4711) { Options = new WorldGenOptions(OreRate: 0) };
        var chunks = new Dictionary<ChunkPos, Chunk>();
        bool Holds(Deposit d, int kind)
        {
            for (int y = d.Y - d.RadiusV; y <= d.Y + d.RadiusV; y++)
            for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
            for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
            {
                var pos = new BlockPos(x, y, z).Chunk;
                if (!chunks.TryGetValue(pos, out var chunk)) chunks[pos] = chunk = with.Generate(pos);
                if (OreScan.KindOf(chunk.Get(x & WorldConstants.ChunkMask, y & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask)) == kind) return true;
            }
            return false;
        }
        var lodes = with.ExtraOresIn(C - 600, C - 600, C + 600, C + 600);
        int lenses = 0, more = 0;
        foreach (var d in lodes.GroupBy(d => (d.Kind, d.Nest)).SelectMany(g => g.Take(3)))
        {
            int kind = OreTraces.KindOf(d.Kind);
            string name = $"{d.Kind} {(d.Nest ? "Nest" : "Linse")} bei {d.X}, {d.Y}, {d.Z}";
            byte here = OreTraces.At(with, d.X, d.Z)[kind];
            Assert.True(here == OreTraces.MaxLevel, $"{name}: Stufe {here} genau darüber");
            Assert.True(OreTraces.At(none, d.X, d.Z)[kind] == 0, $"{name}: Spur trotz Welt ohne Erz");
            Assert.True(Holds(d, kind), $"{name}: angezeigt, aber dort liegt kein Erz");
            if (!d.Nest) lenses++;
            if (OreTraces.At(without, d.X, d.Z)[kind] < here) more++;
        }
        Assert.True(lenses >= 20 && more >= 10, $"{lenses} Linsen geprüft, {more} Spuren kommen von den neuen Lagern");
    }

    [Test]
    public static void TheWorldSettingsActOnThemToo()
    {
        static IReadOnlyList<Deposit> Lodes(TerrainGenerator gen) => gen.ExtraOresIn(C - 600, C - 600, C + 600, C + 600);
        var usual = Lodes(new TerrainGenerator(4711));
        Assert.True(!Lodes(new TerrainGenerator(4711) { Options = new WorldGenOptions(OreRate: 0) }).Any(), "ohne Erz keine neuen Lager");
        Assert.True(Lodes(new TerrainGenerator(4711) { Options = new WorldGenOptions(OreRate: 2) }).Count > usual.Count * 1.6, "doppelt so viel Erz, viel mehr Lager");
        var bare = Lodes(new TerrainGenerator(4711) { Options = new WorldGenOptions(LooseCopper: 0) });
        Assert.True(usual.Any(d => d.Nest && d.Kind == DepositKind.Copper) && !bare.Any(d => d.Nest && d.Kind == DepositKind.Copper), "nie Kupfer an der Oberfläche: kein neues Nest");
        Assert.True(bare.Count(d => !d.Nest && d.Kind == DepositKind.Copper) > 0, "tief unten bleibt es");
    }
}
