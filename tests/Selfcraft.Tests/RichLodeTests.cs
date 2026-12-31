using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Erzmengen wie in Vintage Story: Die Lager wachsen dort, wo sie liegen. Dabei wird nur Gestein zu Erz, Salz oder Quarz, nichts geht verloren, die Erzsuche
/// zeigt dasselbe wie zuvor, und aus einer Säule kommt ein Vielfaches.
/// </summary>
public static class RichLodeTests
{
    private const int C = WorldConstants.WorldCenter, S = WorldConstants.ChunkSize;

    private static readonly long[] Seeds = [4711, 12345, 777, 20261224];

    private static readonly string[] Names = ["Kupfer", "Zinn", "Eisen", "Blei", "Zink", "Wismut", "Chrom", "Salz", "Quarz"];

    /// <summary>Welches der gewachsenen Erze ist dieser Block? Null: keines davon.</summary>
    private static string? Grows(ushort id) => Ores.Of(id) is var (kind, _)
        ? kind switch { 0 => "Kupfer", 1 => "Zinn", 2 => "Eisen", Ores.Lead => "Blei", _ => null }
        : Core.Content.GradedOres.BaseOf(id) is var ore && ore == Minerals.ZincOre ? "Zink" : ore == Minerals.BismuthOre ? "Wismut" : ore == Minerals.ChromiteOre ? "Chrom"
        : id == Larder.RockSalt ? "Salz" : id == Glazing.QuartzVein ? "Quarz" : null;

    /// <summary>Zählt Block für Block, was in diesen Säulen mit dem Zuwachs anders ist als ohne ihn.</summary>
    private static void Compare(long seed, IEnumerable<(int X, int Z)> columns, Dictionary<string, int> before, Dictionary<string, int> after, List<string> wrong, int[] asked)
    {
        // ohne Borax und Alaun: Die kommen zuletzt und nur ins Schichtgestein, wo der Zuwachs liegt, bleibt für sie kein Platz
        TerrainGenerator with = new(seed) { ChemistryBeds = false, RockSands = false }, without = new(seed) { RichLodes = false, ChemistryBeds = false, RockSands = false }; // Höhlensand richtet sich nach dem Fels darunter
        object gate = new();
        Parallel.ForEach(columns.Distinct(), new ParallelOptions { MaxDegreeOfParallelism = 3 }, column =>
        {
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            {
                var pos = new ChunkPos(column.X, cy, column.Z);
                Chunk a = without.Generate(pos), b = with.Generate(pos);
                lock (gate)
                    for (int y = 0; y < S; y++)
                    for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        ushort old = a.Get(x, y, z), now = b.Get(x, y, z);
                        if (Grows(old) is { } was) before[was] = before.GetValueOrDefault(was) + 1;
                        if (Grows(now) is { } ore) after[ore] = after.GetValueOrDefault(ore) + 1;
                        if (old == now) continue;
                        if ((BlockRegistry.IsLoose(old) || BlockIds.IsRubble(old)) && now == BlockIds.Air) continue; // lose Steine liegen nur auf ihrem Fels, nicht auf dem Erz, das ihn ersetzt
                        // auch ein Erz aus dem Paket Ores darf weichen: Das Lager war zuerst da, dort legt das Paket nichts mehr hin
                        if (!(BlockRegistry.IsRock(old) || Selfcraft.Core.Content.OreIds.IsOreBlock(old)) || Grows(now) is null) wrong.Add($"{seed}, {pos} {x} {y} {z}: {BlockRegistry.Get(old).Name} -> {BlockRegistry.Get(now).Name}");
                        // jede 40. gewachsene Stelle: sagt die Auskunft über einen einzelnen Block dasselbe?
                        else if (++asked[0] % 40 == 0)
                        {
                            int wx = column.X * S + x, wz = column.Z * S + z;
                            asked[1]++;
                            if (with.RockAt(wx, cy * S + y, wz, with.SurfaceHeight(wx, wz)) == now) asked[2]++;
                        }
                    }
            }
        });
    }

    [Test]
    public static void OnlyRockBecomesMoreOre()
    {
        var before = new Dictionary<string, int>();
        var after = new Dictionary<string, int>();
        var wrong = new List<string>();
        var asked = new int[3];
        foreach (long seed in new long[] { 4711, 12345 })
        {
            var gen = new TerrainGenerator(seed);
            var places = gen.RichLodesIn(C - 700, C - 700, C + 700, C + 700).GroupBy(t => t.Core.Kind).SelectMany(g => g.Take(2)).Select(t => (t.Grown.X >> 5, t.Grown.Z >> 5))
                .Concat(gen.SaltBedsNear(C, C, 1500).Take(2).Select(b => (b.X >> 5, b.Z >> 5)))
                .Concat(gen.SeamsNear(C, C, 600).Take(2).Select(s => (s.X >> 5, s.Z >> 5)));
            Compare(seed, places.ToList(), before, after, wrong, asked);
        }
        Console.WriteLine("    " + string.Join(", ", Names.Select(o => $"{o} {before.GetValueOrDefault(o)} -> {after.GetValueOrDefault(o)}")));
        Console.WriteLine($"    Auskunft: {asked[2]} von {asked[1]} gleich");
        Assert.True(wrong.Count == 0, $"{wrong.Count} andere Änderungen, etwa {string.Join("; ", wrong.Take(5))}");
        foreach (string ore in Names)
            Assert.True(after.GetValueOrDefault(ore) > before.GetValueOrDefault(ore), $"{ore}: nichts dazu ({before.GetValueOrDefault(ore)} -> {after.GetValueOrDefault(ore)})");
        Assert.True(asked[1] > 100 && asked[2] >= asked[1] * 0.97, $"Auskunft und Welt: {asked[2]} von {asked[1]} gleich");
    }

    /// <summary>
    /// Eine feste Stichprobe von Säulen rings um die Weltmitte: Jedes der Erze gibt es dort nun um ein Vielfaches. Die Zielwerte (Vintage Story, ±20 %) sind
    /// an 25 600 Säulen gemessen; hier wachen untere Grenzen, dass der Zuwachs nicht still verloren geht.
    /// </summary>
    [Test]
    public static void AColumnHoldsManyTimesMore()
    {
        var before = new Dictionary<string, int>();
        var after = new Dictionary<string, int>();
        var wrong = new List<string>();
        foreach (long seed in Seeds)
        {
            var rng = new Random((int)seed);
            var columns = new List<(int, int)>();
            for (int area = 0; area < 8; area++)
            {
                int cx = (C + rng.Next(-4000, 4000)) >> 5, cz = (C + rng.Next(-4000, 4000)) >> 5;
                for (int i = 0; i < 16; i++) columns.Add((cx + i % 4, cz + i / 4));
            }
            Compare(seed, columns, before, after, wrong, [0, 0, 0]);
        }
        Console.WriteLine("    " + string.Join(", ", Names.Select(o => $"{o} {before.GetValueOrDefault(o)} -> {after.GetValueOrDefault(o)}")));
        Assert.True(wrong.Count == 0, $"{wrong.Count} andere Änderungen, etwa {string.Join("; ", wrong.Take(5))}");
        foreach (var (ore, times) in new (string, double)[] { ("Kupfer", 6), ("Zinn", 3), ("Eisen", 3), ("Blei", 1.8), ("Zink", 3), ("Wismut", 4), ("Chrom", 4), ("Salz", 2.5), ("Quarz", 3) })
            Assert.True(after.GetValueOrDefault(ore) >= times * before.GetValueOrDefault(ore) && before.GetValueOrDefault(ore) > 0,
                $"{ore}: {before.GetValueOrDefault(ore)} -> {after.GetValueOrDefault(ore)} Blöcke, mindestens das {times}-Fache");
    }

    /// <summary>Kein Zuwachs reicht weiter, als beim Erzeugen nach ihm gesucht wird; sonst bräche er an einer Chunkgrenze ab.</summary>
    [Test]
    public static void GrowthStaysInsideItsReach()
    {
        int lodes = 0, seams = 0, beds = 0;
        foreach (long seed in Seeds)
        {
            var gen = new TerrainGenerator(seed);
            foreach (var (core, grown, _) in gen.RichLodesIn(C - 1200, C - 1200, C + 1200, C + 1200))
            {
                lodes++;
                Assert.True(Math.Abs(grown.X - core.X) + grown.HalfX <= core.HalfX + TerrainGenerator.RichPad && Math.Abs(grown.Z - core.Z) + grown.HalfZ <= core.HalfZ + TerrainGenerator.RichPad,
                    $"{seed}: {core.Kind} bei {core.X} {core.Z}: {grown.HalfX}/{grown.HalfZ} ab {grown.X - core.X}/{grown.Z - core.Z}, Kern {core.HalfX}/{core.HalfZ}");
            }
            foreach (var s in gen.SeamsNear(C, C, 3000).Concat(gen.ExtraSeamsNear(C, C, 3000)))
            {
                seams++;
                Assert.True(TerrainGenerator.Grown(s).Reach <= TerrainGenerator.RichSeamReach, $"Gang bei {s.X} {s.Z}: {TerrainGenerator.Grown(s).Reach} Blöcke");
            }
            foreach (var b in gen.SaltBedsNear(C, C, 3000))
            {
                beds++;
                Assert.True(b.RadiusH * TerrainGenerator.SaltWider * Math.Sqrt(1.6) <= TerrainGenerator.RichSaltReach, $"Salz bei {b.X} {b.Z}: {b.RadiusH:0.0} Blöcke");
            }
        }
        Assert.True(lodes > 400 && seams > 100 && beds > 20, $"{lodes} Lager, {seams} Gänge, {beds} Salzlager");
    }

    /// <summary>Auch der Zuwachs der kleinen Lager der Tiefe bleibt unten: Von oben und an Felswänden ändert sich mit ihnen nichts.</summary>
    [Test]
    public static void DeepGrowthStaysDeep()
    {
        int changed = 0;
        foreach (long seed in Seeds.Take(2))
        {
            TerrainGenerator with = new(seed), without = new(seed) { DeepOres = false };
            var places = with.DeepOresIn(C - 700, C - 700, C + 700, C + 700).GroupBy(d => d.Kind).SelectMany(g => g.Take(3)).Select(d => (d.X >> 5, d.Z >> 5)).Distinct();
            foreach (var (cx, cz) in places)
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    Chunk a = without.Generate(pos), b = with.Generate(pos);
                    for (int y = 0; y < S; y++)
                    for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        if (a.Get(x, y, z) == b.Get(x, y, z)) continue;
                        changed++;
                        int wx = cx * S + x, wy = cy * S + y, wz = cz * S + z, low = int.MaxValue;
                        for (int dz = -TerrainGenerator.DeepWall; dz <= TerrainGenerator.DeepWall; dz++)
                        for (int dx = -TerrainGenerator.DeepWall; dx <= TerrainGenerator.DeepWall; dx++) low = Math.Min(low, with.SurfaceHeight(wx + dx, wz + dz));
                        Assert.True(wy < low - TerrainGenerator.DeepTop, $"{seed} bei {wx} {wy} {wz}: {BlockRegistry.Get(b.Get(x, y, z)).Name} zu flach (Boden {low})");
                    }
                }
        }
        Assert.True(changed > 1000, $"{changed} Blöcke geprüft");
    }

    /// <summary>Die Erzsuche misst am Kern: Sie führt an dieselben Stellen wie zuvor und zeigt nicht öfter die höchste Stufe.</summary>
    [Test]
    public static void TheOreSearchShowsTheSameAsBefore()
    {
        var rng = new Random(9);
        TerrainGenerator with = new(4711), without = new(4711) { RichLodes = false };
        for (int i = 0; i < 60; i++)
        {
            int x = C + rng.Next(-2500, 2500), z = C + rng.Next(-2500, 2500);
            Assert.True(OreTraces.At(with, x, z).SequenceEqual(OreTraces.At(without, x, z)) && OreTraces.ForPan(with, x, z).SequenceEqual(OreTraces.ForPan(without, x, z)), $"andere Stufen bei {x} {z}");
        }
        Assert.True(!new TerrainGenerator(4711) { Options = new WorldGenOptions(OreRate: 0) }.RichLodesIn(C - 1000, C - 1000, C + 1000, C + 1000).Any(), "ohne Erz in den Welteinstellungen wächst auch nichts");
    }
}
