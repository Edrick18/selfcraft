using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Neuer Wald: wo Bäume stehen, wie groß sie sind, Lichtungen und Haine. Geprüft wird an mehreren Startzahlen und Klimazonen, die Abstände
/// auch mit größeren Kronen, als die Formen gerade haben.
/// </summary>
public static class ForestTests
{
    private const int S = WorldConstants.ChunkSize, C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;

    private static readonly long[] Seeds = [4711, 20261202, 1200474843721639755];

    /// <summary>Platzbedarf, wie ihn weit ausladende Kronen haben: junge Bäume 2, gewöhnliche um 5, Riesen 8; Nadelbäume und Birken schmaler.</summary>
    private static double WideCrowns(TreePlan p) =>
        p.Kind is TreeKind.Oak or TreeKind.Maple or TreeKind.CrimsonKing or TreeKind.Walnut or TreeKind.Kapok or TreeKind.Purpleheart or TreeKind.Acacia
            ? 2 + 6 * p.Size : 1.8 + 3.4 * p.Size;

    private static TerrainGenerator Gen(long seed, double? temperature = null, bool wide = false) => new(seed)
    {
        MeanTemperature = temperature is { } t ? (_, _) => t : new Climate(seed, new WorldSettings(), C).MeanTemperature,
        Start = (C, C), Footprint = wide ? WideCrowns : Trees.Footprint,
    };

    /// <summary>Ecken von Quadraten der Kantenlänge <paramref name="size"/> um die Weltmitte, die <paramref name="fits"/> genügen.</summary>
    private static List<(int X, int Z)> Places(int count, int size, Func<int, int, bool> fits)
    {
        var found = new List<(int, int)>();
        for (int r = 0; r < 60 && found.Count < count; r++)
        for (int k = 0; k < 4 * System.Math.Max(1, r) && found.Count < count; k++)
        {
            double a = k * System.Math.Tau / (4 * System.Math.Max(1, r));
            int x = (C + (int)(System.Math.Cos(a) * r * size) >> 5) * S, z = (C + (int)(System.Math.Sin(a) * r * size) >> 5) * S;
            if (fits(x, z)) found.Add((x, z));
        }
        return found;
    }

    private static double Share(int x0, int z0, int size, Func<int, int, bool> fits)
    {
        int yes = 0, all = 0;
        for (int z = z0; z < z0 + size; z += 8)
        for (int x = x0; x < x0 + size; x += 8)
        {
            all++;
            if (fits(x, z)) yes++;
        }
        return yes / (double)all;
    }

    /// <summary>Quadrate tief im Wald, fast ohne Wasser.</summary>
    private static List<(int X, int Z)> DeepWoods(TerrainGenerator g, int count, int size) => Places(count, size, (x, z) =>
        Share(x, z, size, (a, b) => g.Forest01(a, b) > 0.8 || g.ClearingAt(a, b) > 0) > 0.95 && Share(x, z, size, (a, b) => g.GroundAt(a, b).Flooded) < 0.03);

    /// <summary>Das nächste Quadrat, das überwiegend Wald trägt; reicht das Waldrauschen, bleibt die Suche billig.</summary>
    internal static (int X, int Z) SomeWoods(TerrainGenerator g, int size) =>
        Places(1, size, (x, z) => Share(x, z, size, (a, b) => g.Forest01(a, b) > 0.65) > 0.6 && Share(x, z, size, (a, b) => g.WarmthAt(a, b) > 0.35) > 0.4).FirstOrDefault((C, C));

    private static List<(int X, int Z, TreePlan Plan)> All(TerrainGenerator g, int x0, int z0, int size) => g.TreesIn(x0, z0, x0 + size - 1, z0 + size - 1).ToList();

    // ---------------- Gleichheit ----------------

    /// <summary>
    /// Dieselbe Startzahl ergibt dieselben Bäume, gleich in welcher Reihenfolge gefragt wird: der ganze Wald am Stück, jede Säule einzeln von
    /// hinten, ein Stück mitten heraus, und von vielen Threads zugleich.
    /// </summary>
    [Test]
    public static void SameTreesInAnyOrder()
    {
        foreach (long seed in Seeds)
        foreach (double? temperature in (double?[])[null, 27, -5])
        {
            const int size = 5 * S;
            var (x0, z0) = SomeWoods(Gen(seed, temperature), size);
            var first = All(Gen(seed, temperature, wide: true), x0, z0, size);
            string what = $"Startzahl {seed}, {temperature?.ToString() ?? "Klima"} °C, Wald bei ({x0}, {z0})";
            Assert.True(first.Count > 100, $"{what}: genug Bäume ({first.Count})");

            var second = Gen(seed, temperature, wide: true);
            var single = new List<(int, int, TreePlan)>();
            for (int z = z0 + size - 1; z >= z0; z--)
            for (int x = x0 + size - 1; x >= x0; x--)
                if (second.HasTree(x, z, second.SurfaceHeight(x, z))) single.Add((x, z, second.TreePlanAt(x, z, second.SurfaceHeight(x, z))));
            Assert.True(first.ToHashSet().SetEquals(single), $"{what}: einzeln von hinten gefragt {single.Count} statt {first.Count} Bäume");

            // nur ein Chunk mitten im Wald, ohne dass die Nachbarn je gefragt wurden
            int mx = x0 + 2 * S, mz = z0 + 2 * S;
            var middle = All(Gen(seed, temperature, wide: true), mx, mz, S);
            Assert.True(middle.SequenceEqual(first.Where(t => t.X >= mx && t.X < mx + S && t.Z >= mz && t.Z < mz + S)), $"{what}: ein Chunk allein ergibt dieselben Bäume");

            var shared = Gen(seed, temperature, wide: true);
            var parts = new List<(int, int, TreePlan)>[25];
            Parallel.For(0, 25, i => parts[i] = All(shared, x0 + i % 5 * S, z0 + i / 5 * S, S));
            Assert.True(first.ToHashSet().SetEquals(parts.SelectMany(p => p)), $"{what}: von vielen Threads zugleich gefragt");
        }
    }

    /// <summary>Quadrate von 192 Blöcken mit 60 bis 82 Bäumen in der Steppe, im Mittel stehen dort nur um zehn: Eine Suche danach dauert zu lange.</summary>
    private static readonly (long Seed, int X, int Z)[] SteppeTrees = [(4711, C - 384, C + 384), (20261202, C, C - 1152), (1200474843721639755, C - 960, C - 768)];

    /// <summary>
    /// Der Plan eines Baums ist derselbe, ob er noch im Speicher steht oder der Speicher die Stelle vergessen hat und er neu gerechnet wird. In der Steppe
    /// kam dabei früher ein größerer Baum heraus.
    /// </summary>
    [Test]
    public static void PlansAreTheSameFromMemoryAndAfresh()
    {
        foreach (var (seed, x0, z0) in SteppeTrees)
        {
            var (known, fresh) = (Gen(seed), Gen(seed));
            int trees = 0, steppe = 0;
            foreach (var (x, z, plan) in All(known, x0, z0, 6 * S))
            {
                trees++;
                if (known.IsSteppe(x, z)) steppe++;
                Assert.Equal(plan, fresh.TreePlanAt(x, z, fresh.SurfaceHeight(x, z)), $"Startzahl {seed}, Baum bei ({x}, {z}), Steppe: {known.IsSteppe(x, z)}");
            }
            Assert.True(steppe >= 60, $"Startzahl {seed}: {steppe} von {trees} Bäumen stehen in der Steppe");
        }
    }

    /// <summary>
    /// Eine Welt hängt nicht daran, in welcher Reihenfolge ihre Chunks entstehen: geordnet, gemischt und gemischt von mehreren Fäden erzeugt, Block für Block.
    /// Dazwischen vergisst der Speicher die Anwärter, wie wenn Spieler weit auseinander unterwegs sind; die Säulen der Stämme kennt er da noch.
    /// </summary>
    [Test]
    public static void TheWorldIsTheSameInAnyOrder()
    {
        const int wide = 6;
        foreach (var (seed, x0, z0) in SteppeTrees)
        {
            var ordered = Gen(seed);
            var places = new List<ChunkPos>();
            for (int k = 0; k < wide * wide; k++)
            {
                int cx = (x0 >> 5) + k % wide, cz = (z0 >> 5) + k / wide, low = int.MaxValue, high = 0;
                for (int i = 0; i < S * S; i++) if (ordered.SurfaceHeight(cx * S + i % S, cz * S + i / S) is var h) (low, high) = (System.Math.Min(low, h), System.Math.Max(high, h));
                for (int y = low >> 5; y <= high + 20 >> 5; y++) places.Add(new ChunkPos(cx, y, cz));
            }
            var chunks = places.Select(ordered.Generate).ToArray();

            var order = Enumerable.Range(0, places.Count).ToArray();
            new Random(5).Shuffle(order);
            foreach (int threads in (int[])[1, 4])
            {
                var mixed = Gen(seed);
                int far = 0;
                Parallel.ForEach(order, new ParallelOptions { MaxDegreeOfParallelism = threads }, k =>
                {
                    var again = mixed.Generate(places[k]);
                    for (int i = 0; i < S * S * S; i++)
                        if (chunks[k].Get(i & 31, i >> 10, i >> 5 & 31) != again.Get(i & 31, i >> 10, i >> 5 & 31))
                            Assert.True(false, $"Startzahl {seed}, {threads} Fäden, Chunk {places[k]}: Block {i & 31} {i >> 10} {i >> 5 & 31} ist anders");
                    // Ein leeres Rechteck: Der Speicher bekommt neue Chunk-Säulen, ohne dass dort ein Baum gerechnet wird
                    for (int n = Interlocked.Add(ref far, 300), i = n - 300; i < n; i++) _ = mixed.TreesIn(x0 + 9001 + i % 9000 * S, z0, x0 + 9000 + i % 9000 * S, z0).Count();
                });
            }
        }
    }

    /// <summary>Fertige Chunks: vorwärts, rückwärts und einzeln erzeugt sind sie gleich, auch die Kronen über die Grenze hinweg.</summary>
    [Test]
    public static void ForestChunksMatchAtTheirBorders()
    {
        foreach (long seed in Seeds)
        {
            var (x0, z0) = DeepWoods(Gen(seed), 1, 3 * S).First();
            var places = new List<ChunkPos>();
            int low = Gen(seed).SurfaceHeight(x0, z0) >> 5;
            for (int y = System.Math.Max(0, low - 1); y <= low + 1; y++)
            for (int i = 0; i < 9; i++) places.Add(new ChunkPos((x0 >> 5) + i % 3, y, (z0 >> 5) + i / 3));
            var forward = Gen(seed);
            var chunks = places.ToDictionary(p => p, forward.Generate);
            var backward = Gen(seed);
            foreach (var p in Enumerable.Reverse(places))
            {
                var again = backward.Generate(p);
                for (int i = 0; i < S * S * S; i++)
                    Assert.Equal(chunks[p].Get(i & 31, i >> 10, i >> 5 & 31), again.Get(i & 31, i >> 10, i >> 5 & 31), $"Startzahl {seed}, Chunk {p}, Block {i & 31} {i >> 10} {i >> 5 & 31}");
            }
            // jeder Stamm steht in der fertigen Welt, und mindestens einer Krone fehlt an der Grenze nichts: das Laub des Baums liegt in beiden Chunks
            int crossing = 0;
            foreach (var (x, z, plan) in All(forward, x0, z0, 3 * S))
            {
                var foot = new BlockPos(x, forward.FinishedGroundAt(x, z).Height + 1, z);
                if (!chunks.TryGetValue(foot.Chunk, out var home)) continue;
                Assert.Equal(Trees.LogOf(plan.Kind), home.Get(x & 31, foot.Y & 31, z & 31), $"Startzahl {seed}: Stamm bei {foot}");
                if ((x & 31) is > 2 and < 29) continue;
                int side = (x & 31) <= 2 ? -4 : 4;
                for (int y = foot.Y + 2; y < foot.Y + Trees.MaxHeight; y++)
                    if (chunks.TryGetValue(new ChunkPos(x + side >> 5, y >> 5, z >> 5), out var next) && next.Get(x + side & 31, y & 31, z & 31) == Trees.Def(plan.Kind).Leaves)
                    {
                        crossing++;
                        break;
                    }
            }
            Assert.True(crossing > 0, $"Startzahl {seed}: Kronen reichen über die Chunk-Grenze");
        }
    }

    // ---------------- Platz ----------------

    /// <summary>
    /// Kein Baum steht in der Krone eines anderen: jedes Paar hält den Abstand, den beide zusammen brauchen, auch über Chunk-Grenzen, mit den
    /// Kronen von heute und mit weiten.
    /// </summary>
    [Test]
    public static void TrunksKeepTheirDistance()
    {
        foreach (long seed in Seeds)
        foreach (double? temperature in (double?[])[null, 27, 9])
        foreach (bool wide in (bool[])[false, true])
        {
            var g = Gen(seed, temperature, wide);
            const int size = 8 * S;
            var (x0, z0) = SomeWoods(g, size);
            var trees = All(g, x0, z0, size);
            Assert.True(trees.Count > 300, $"Startzahl {seed}, {temperature}: genug Bäume ({trees.Count})");
            var rows = trees.ToLookup(t => t.Z);
            foreach (var a in trees)
            for (int z = a.Z; z <= a.Z + 16; z++)
            foreach (var b in rows[z])
            {
                if (b == a) continue;
                // keiner steht in der Krone des anderen
                double most = System.Math.Min(Trees.MaxReach, System.Math.Max(g.Footprint(a.Plan), g.Footprint(b.Plan)));
                double apart = System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
                Assert.True(apart >= most - 1e-4, $"Startzahl {seed}, {temperature}: {a} und {b} stehen {apart:0.0} auseinander statt {most:0.0}");
                // und zwischen den Stämmen (von ihrer Säule nach +x und +z breit) bleiben zwei Blöcke frei
                int Gap(int from, int to, int fromWidth, int toWidth) => from <= to ? to - from - fromWidth : from - to - toWidth;
                int wa = Trees.TrunkWidth(a.Plan), wb = Trees.TrunkWidth(b.Plan);
                Assert.True(System.Math.Max(Gap(a.X, b.X, wa, wb), Gap(a.Z, b.Z, wa, wb)) >= 2, $"Startzahl {seed}: kein Weg von zwei Blöcken zwischen {a} und {b}");
            }
        }
    }

    /// <summary>Dichter Wald: tief drin und warm, also ohne Lichtungen, Wasser, nackten Fels, Bauwerke und Steppe (dort stehen Bäume seit jeher einzeln).</summary>
    private static bool IsCore(TerrainGenerator g, int x, int z) => g.Forest01(x, z) >= 0.95 && g.ClearingAt(x, z) <= 0 && g.WarmthAt(x, z) >= 0.6;

    /// <summary>So weit ist es in der Prüfung höchstens bis zum nächsten Sonnenfleck.</summary>
    private const int SunWalk = 12;

    /// <summary>
    /// Vier Stücke tiefer Wald von oben, mit einem Rand von <see cref="SunWalk"/>, die Kronen als Scheiben mit weiten Maßen gerechnet: So hängt
    /// das Ergebnis nur daran, wo Bäume und Lücken stehen, nicht an der Form der Kronen.
    /// </summary>
    private static IEnumerable<(int X0, int Z0, bool[] Roof)> Canopies(TerrainGenerator g)
    {
        const int side = 4 * S, wide = side + 2 * SunWalk;
        foreach (var (px, pz) in DeepWoods(g, 4, side))
        {
            int x0 = px - SunWalk, z0 = pz - SunWalk;
            var roof = new bool[wide * wide];
            foreach (var (tx, tz, plan) in g.TreesIn(x0 - 8, z0 - 8, x0 + wide + 7, z0 + wide + 7))
            {
                double r = g.Footprint(plan);
                for (int z = System.Math.Max(z0, tz - 8); z <= System.Math.Min(z0 + wide - 1, tz + 8); z++)
                for (int x = System.Math.Max(x0, tx - 8); x <= System.Math.Min(x0 + wide - 1, tx + 8); x++)
                    if ((x - tx) * (x - tx) + (z - tz) * (z - tz) <= r * r) roof[(z - z0) * wide + x - x0] = true;
            }
            yield return (x0, z0, roof);
        }
    }

    /// <summary>
    /// Im Kern des Waldes ist das Kronendach dicht, aber nicht geschlossen: Durch kleine Lücken fällt Sonne auf den Boden. So gewollt; ganz
    /// geschlossen war es dort zu dunkel. In fertigen Chunks sind mit den gewachsenen Kronen etwa 80 % der Säulen überdeckt (Ziel 78 bis 85 %). Die
    /// Scheiben hier haben keine Lücken im Laub und decken deshalb mehr: mit Sonnenlücken 91 bis 92 %, ohne sie 97 bis 98 %, mit
    /// doppelt so vielen 82 %.
    /// </summary>
    [Test]
    public static void TheCanopyClosesInTheCore()
    {
        const int side = 4 * S, wide = side + 2 * SunWalk;
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9, wide: true);
            int core = 0, covered = 0;
            foreach (var (x0, z0, roof) in Canopies(g))
                for (int z = SunWalk; z < SunWalk + side; z++)
                for (int x = SunWalk; x < SunWalk + side; x++)
                {
                    if (!IsCore(g, x0 + x, z0 + z)) continue;
                    core++;
                    if (roof[z * wide + x]) covered++;
                }
            string what = $"Startzahl {seed}: Kronen über {covered / (double)core:P1} von {core} Säulen im Kern";
            Console.WriteLine("    " + what);
            Assert.True(core > 5000 && covered > core * 0.87 && covered < core * 0.94, what);
        }
    }

    /// <summary>
    /// Die Sonnenflecken sind gut verteilt: Von fast jeder Stelle im Kern ist der nächste (mindestens zwei mal zwei Säulen ohne Krone) höchstens
    /// zwölf Blöcke entfernt. So gewollt, damit es nirgends lange dunkel bleibt. Gemessen 95 bis 98 % der Stellen, ohne Sonnenlücken die Hälfte.
    /// </summary>
    [Test]
    public static void ASunSpotIsNeverFar()
    {
        const int side = 4 * S, wide = side + 2 * SunWalk;
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9, wide: true);
            int core = 0, near = 0;
            foreach (var (x0, z0, roof) in Canopies(g))
            {
                var lit = new bool[wide * wide];
                for (int z = 0; z < wide - 1; z++)
                for (int x = 0; x < wide - 1; x++)
                {
                    int i = z * wide + x;
                    if (!roof[i] && !roof[i + 1] && !roof[i + wide] && !roof[i + wide + 1]) lit[i] = lit[i + 1] = lit[i + wide] = lit[i + wide + 1] = true;
                }
                for (int z = SunWalk; z < SunWalk + side; z++)
                for (int x = SunWalk; x < SunWalk + side; x++)
                {
                    if (!IsCore(g, x0 + x, z0 + z)) continue;
                    core++;
                    bool found = false;
                    for (int dz = -SunWalk; dz <= SunWalk && !found; dz++)
                    for (int dx = -SunWalk; dx <= SunWalk && !found; dx++)
                        found = lit[(z + dz) * wide + x + dx] && dx * dx + dz * dz <= SunWalk * SunWalk;
                    if (found) near++;
                }
            }
            string what = $"Startzahl {seed}: von {near / (double)core:P1} der {core} Säulen im Kern sind es höchstens {SunWalk} Blöcke bis zum nächsten Sonnenfleck";
            Console.WriteLine("    " + what);
            Assert.True(core > 5000 && near > core * 0.94, what);
        }
    }

    /// <summary>
    /// Die Lücken gibt es wirklich, nicht nur gerechnet: In fertigen Chunks liegt der Boden mitten in den Sonnenlücken meist frei unter dem
    /// Himmel (gemessen 78 bis 94 %; einzelne Zweige ragen über den gerechneten Platz einer Krone hinaus), daneben selten (8 bis 16 %).
    /// Insgesamt bleibt der Kern ein dichter Wald: frei sind mit den einfachen Kronen von früher 10 bis 11 %, mit den gewachsenen 17 bis 19 %.
    /// </summary>
    [Test]
    public static void TheSunReachesTheForestFloor()
    {
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9);
            const int n = 4;
            int core = 0, coreOpen = 0, gap = 0, gapOpen = 0, rest = 0, restOpen = 0;
            foreach (var (x0, z0) in DeepWoods(g, 4, n * S))
                Parallel.For(0, n * n, i =>
                {
                    int cx = (x0 >> 5) + i % n, cz = (z0 >> 5) + i / n;
                    var column = Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => g.Generate(new ChunkPos(cx, y, cz))).ToArray();
                    for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        int wx = cx * S + x, wz = cz * S + z;
                        if (!IsCore(g, wx, wz)) continue;
                        bool sky = true;
                        for (int y = g.FinishedGroundAt(wx, wz).Height + 1; y < WorldConstants.WorldHeight && sky; y++) sky = BlockRegistry.Opacity(column[y >> 5].Get(x, y & 31, z)) == 0;
                        double sun = g.SunAt(wx, wz);
                        Interlocked.Increment(ref core);
                        if (sky) Interlocked.Increment(ref coreOpen);
                        if (sun >= 1) { Interlocked.Increment(ref gap); if (sky) Interlocked.Increment(ref gapOpen); }
                        else if (sun <= 0) { Interlocked.Increment(ref rest); if (sky) Interlocked.Increment(ref restOpen); }
                    }
                });
            string what = $"Startzahl {seed}: freier Himmel über {gapOpen / (double)gap:P1} von {gap} Säulen in Sonnenlücken, {restOpen / (double)rest:P1} von {rest} daneben und {coreOpen / (double)core:P1} im ganzen Kern";
            Console.WriteLine("    " + what);
            Assert.True(gap > 100 && gapOpen > gap * 0.7 && restOpen < rest * 0.2 && coreOpen > core * 0.08 && coreOpen < core * 0.23, what);
        }
    }

    /// <summary>
    /// Am Boden kommt man durch: wer zwei Blöcke breit ist, erreicht zwischen den Stämmen im flachen Wald praktisch jede freie Säule. Gemessen an
    /// fertigen Chunks mit allem, was dort steht und liegt.
    /// </summary>
    [Test]
    public static void TwoAbreastThroughTheWoods()
    {
        foreach (long seed in Seeds)
        {
            var g = Gen(seed);
            const int n = 3, side = n * S;
            var (x0, z0) = DeepWoods(g, 1, side).First();
            var blocked = new bool[side * side];
            Parallel.For(0, n * n, i =>
            {
                int cx = (x0 >> 5) + i % n, cz = (z0 >> 5) + i / n;
                var column = Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => g.Generate(new ChunkPos(cx, y, cz))).ToArray();
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int h = g.FinishedGroundAt(cx * S + x, cz * S + z).Height;
                    for (int y = h + 1; y <= h + 2; y++)
                        if (column[y >> 5].Get(x, y & 31, z) is var id && BlockRegistry.IsSolid(id) && !Trees.IsLeaves(id)) blocked[(i / n * S + z) * side + i % n * S + x] = true;
                }
            });
            // Platz für zwei nebeneinander: das Quadrat aus dieser Säule und ihren drei Nachbarn ist frei
            bool Room(int x, int z) => x < side - 1 && z < side - 1 && !blocked[z * side + x] && !blocked[z * side + x + 1] && !blocked[(z + 1) * side + x] && !blocked[(z + 1) * side + x + 1];
            var reached = new bool[side * side];
            var stood = new bool[side * side];
            var open = new Stack<(int X, int Z)>();
            void Go(int x, int z)
            {
                if (x < 0 || z < 0 || !Room(x, z) || stood[z * side + x]) return;
                stood[z * side + x] = true;
                for (int k = 0; k < 4; k++) reached[(z + k / 2) * side + x + k % 2] = true;
                open.Push((x, z));
            }
            for (int i = 0; i < side; i++) { Go(i, 0); Go(0, i); }
            while (open.TryPop(out var at)) { Go(at.X + 1, at.Z); Go(at.X - 1, at.Z); Go(at.X, at.Z + 1); Go(at.X, at.Z - 1); }
            int free = blocked.Count(b => !b), got = Enumerable.Range(0, blocked.Length).Count(i => !blocked[i] && reached[i]);
            // gemessen an 84 Wäldern: im Mittel 99,4 %, am schlechtesten Ort 98,0 %
            Assert.True(got > free * 0.975, $"Startzahl {seed}: zu zweit nebeneinander erreicht man {got} von {free} freien Säulen im Wald bei ({x0}, {z0})");
        }
    }

    // ---------------- Größe ----------------

    /// <summary>
    /// Tief im Wald stehen die großen, am Rand und am Ufer die kleinen Bäume, unter der Baumgrenze ducken sie sich. Riesen gibt es nur im Kern,
    /// dort aber wirklich; auf der Wiese steht ab und zu ein einzelner großer Baum.
    /// </summary>
    [Test]
    public static void SizeFollowsThePlace()
    {
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9);
            List<double> core = [], edge = [], shore = [], inland = [];
            int giants = 0, lone = 0, large = 0, youngCore = 0, youngEdge = 0;
            const int range = 1100;
            foreach (var (x, z, plan) in g.TreesIn(C - range, C - range, C + range, C + range))
            {
                Assert.True(plan.Size is >= 0 and <= 1, $"Wuchs von 0 bis 1 ({plan})");
                var ground = g.GroundAt(x, z);
                double wood = g.Forest01(x, z) - 0.5;
                bool wet = false;
                for (int k = 0; k < 16; k++) wet |= g.GroundAt(x + (int)(System.Math.Cos(k * System.Math.PI / 8) * (k % 2 == 0 ? 3 : 5)), z + (int)(System.Math.Sin(k * System.Math.PI / 8) * (k % 2 == 0 ? 3 : 5))).Flooded;
                if (plan.Size >= TerrainGenerator.GiantSize)
                {
                    giants++;
                    Assert.True(wood >= TerrainGenerator.WoodsCore - 1e-9 && !wet, $"Startzahl {seed}: Riese bei ({x}, {z}) nur tief im Wald (Waldrauschen {wood:0.00})");
                }
                if (wood < TerrainGenerator.WoodsFrom && g.ClearingAt(x, z) <= 0)
                {
                    if (g.ZoneAt(x, z) != ClimateZone.Temperate || ground.Height < Sea + 3) continue; // die Heide hat eigene lichte Gruppen, der Sumpf auch
                    lone++;
                    if (plan.Size >= 0.6) large++;
                    continue;
                }
                if (ground.Height >= Sea + 40) continue; // die Baumgrenze prüft TreesDuckUnderTheTreeLine
                if (wood > 0.25) (wet ? shore : inland).Add(plan.Size);
                if (wet) continue;
                if (wood >= 0.5) { core.Add(plan.Size); if (plan.Size < 0.25) youngCore++; }
                else if (wood < 0.1) { edge.Add(plan.Size); if (plan.Size < 0.25) youngEdge++; }
            }
            string what = $"Startzahl {seed}: Kern {core.Average():0.00} ({core.Count}), Rand {edge.Average():0.00} ({edge.Count}), Ufer {shore.Average():0.00} ({shore.Count}), abseits {inland.Average():0.00}, "
                + $"Riesen {giants}, frei auf der Wiese {lone}, davon {large} groß";
            Console.WriteLine("    " + what);
            Assert.True(core.Count > 300 && edge.Count > 300 && shore.Count > 100, what);
            Assert.True(edge.Average() < core.Average() * 0.65, what + ": am Rand kleiner");
            Assert.True(shore.Average() < inland.Average() * 0.75, what + ": am Ufer kleiner");
            Assert.True(youngEdge / (double)edge.Count > youngCore / (double)core.Count, what + ": Jungwuchs eher am Rand");
            Assert.True(giants > 0 && giants < core.Count * 0.06, what + ": Riesen selten");
            Assert.True(large > 0 && large >= lone * 0.6, what + ": auf der Wiese stehen einzelne große Bäume");
        }
    }

    /// <summary>Kurz unter der Baumgrenze bleiben die Bäume kleiner als im selben Wald weit darunter.</summary>
    [Test]
    public static void TreesDuckUnderTheTreeLine()
    {
        const double mean = 1; // Schneegrenze etwa 60 Blöcke über dem Meer
        List<double> high = [], low = [];
        double line = Sea + TerrainGenerator.SnowLine(mean);
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, mean);
            foreach (var (x, z, plan) in g.TreesIn(C - 800, C - 800, C + 800, C + 800))
            {
                if (g.Forest01(x, z) < 0.85) continue;
                double below = line - g.GroundAt(x, z).Height;
                if (below < 25) high.Add(plan.Size);
                else if (below > 45) low.Add(plan.Size);
            }
        }
        string what = $"unter der Baumgrenze {high.Average():0.00} ({high.Count}), weit darunter {low.Average():0.00} ({low.Count})";
        Console.WriteLine("    " + what);
        Assert.True(high.Count > 100 && low.Count > 100 && high.Average() < low.Average() * 0.75, what);
    }

    // ---------------- Lichtungen ----------------

    /// <summary>
    /// Mitten im Wald liegen offene Stellen mit Gras und Blumen statt Laubstreu, nicht überall und nicht riesig; höchstens ein paar junge Bäume
    /// stehen darauf.
    /// </summary>
    [Test]
    public static void ClearingsAreOpenAndInBloom()
    {
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9);
            const int cell = TerrainGenerator.ClearingCell;
            int cells = 0, found = 0, trees = 0, flowers = 0, open = 0, woodFlowers = 0, woodColumns = 0;
            double litter = 0;
            for (int cz = C / cell - 13; cz < C / cell + 13; cz++)
            for (int cx = C / cell - 13; cx < C / cell + 13; cx++)
            {
                int x0 = cx * cell, z0 = cz * cell, area = 0;
                if (Share(x0, z0, cell, (x, z) => g.Forest01(x, z) > 0.75 || g.ClearingAt(x, z) > 0) < 0.95) continue;
                cells++;
                for (int z = z0; z < z0 + cell; z++)
                for (int x = x0; x < x0 + cell; x++)
                {
                    double here = g.ClearingAt(x, z);
                    Assert.True(here is >= 0 and <= 1, "Lichtung 0 bis 1");
                    Assert.True(here == 0 || x > x0 && z > z0 && x < x0 + cell - 1 && z < z0 + cell - 1, $"Startzahl {seed}: die Lichtung bei ({x}, {z}) bleibt in ihrem Feld");
                    var ground = g.GroundAt(x, z);
                    if (here > 0.99)
                    {
                        area++;
                        if (ground.Flooded || ground.Height < Sea + 3 || g.IsSteppe(x, z)) continue;
                        open++;
                        litter += g.ForestFloor(x, z);
                        if (g.Undergrowth(x, z, ground.Height, g.Forest01(x, z) - 0.5) is >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds) flowers++;
                        if (g.HasTree(x, z, ground.Height))
                        {
                            trees++;
                            Assert.True(g.TreePlanAt(x, z, ground.Height).Size < 0.4, $"Startzahl {seed}: auf der Lichtung bei ({x}, {z}) steht höchstens Jungwuchs");
                        }
                    }
                    else if (here == 0 && (x + z) % 5 == 0)
                    {
                        woodColumns++;
                        if (g.Undergrowth(x, z, ground.Height, g.Forest01(x, z) - 0.5) is >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds) woodFlowers++;
                    }
                }
                if (area == 0) continue;
                found++;
                Assert.True(area is > 30 and < 1100, $"Startzahl {seed}: Lichtung im Feld ({cx}, {cz}) mit {area} Säulen");
            }
            string what = $"Startzahl {seed}: {found} Lichtungen in {cells} Waldfeldern, {trees} Bäume auf {open} offenen Säulen, Blumen {flowers / (double)open:P1} (im Wald {woodFlowers / (double)woodColumns:P1}), Laubstreu {litter / open:0.00}";
            Console.WriteLine("    " + what);
            Assert.True(found >= cells * 0.2 && found <= cells * 0.7 && found > 5, what + ": einige, nicht überall");
            Assert.True(trees < open * 0.006, what + ": offen");
            Assert.True(flowers > open * 0.1 && flowers / (double)open > 3 * woodFlowers / (double)woodColumns, what + ": Blumen");
            Assert.True(litter / open < 0.05, what + ": Wiese statt Laubstreu");
        }
    }

    /// <summary>Unter Riesen liegt mehr Laub, wachsen mehr Farn und Pilze als sonst im selben Wald.</summary>
    [Test]
    public static void GiantsShadeTheirFloor()
    {
        int under = 0, beside = 0, greenUnder = 0, greenBeside = 0;
        double litterUnder = 0, litterBeside = 0;
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9, wide: true);
            foreach (var (x, z, plan) in g.TreesIn(C - 600, C - 600, C + 600, C + 600))
            {
                if (plan.Size < TerrainGenerator.GiantSize) continue;
                Assert.True(g.UnderGiant(x, z) > 0.99, "Schatten am Stamm voll");
                for (int dz = -24; dz <= 24; dz++)
                for (int dx = -24; dx <= 24; dx++)
                {
                    double far = System.Math.Sqrt(dx * dx + dz * dz);
                    if (far is < 1 or > 5 and < 14 || g.ClearingAt(x + dx, z + dz) > 0 || far > 14 && g.UnderGiant(x + dx, z + dz) > 0) continue;
                    bool green = g.Undergrowth(x + dx, z + dz, g.SurfaceHeight(x + dx, z + dz), g.Forest01(x + dx, z + dz) - 0.5) is var id && (id == BlockIds.Fern || BlockIds.IsMushroom(id));
                    if (far < 5) { under++; litterUnder += g.ForestFloor(x + dx, z + dz); if (green) greenUnder++; }
                    else { beside++; litterBeside += g.ForestFloor(x + dx, z + dz); if (green) greenBeside++; }
                }
            }
        }
        string what = $"Laubstreu {litterUnder / under:0.00} statt {litterBeside / beside:0.00}, Farn und Pilze {greenUnder / (double)under:P0} statt {greenBeside / (double)beside:P0} ({under}, {beside} Säulen)";
        Console.WriteLine("    " + what);
        Assert.True(under > 1000 && litterUnder / under > litterBeside / beside + 0.1 && greenUnder / (double)under > 1.6 * greenBeside / beside, what);
    }

    /// <summary>In den Sonnenlücken wachsen mehr Farn und Blumen als im Schatten daneben.</summary>
    [Test]
    public static void FernsAndFlowersSeekTheSun()
    {
        int lit = 0, shade = 0, fernLit = 0, fernShade = 0, flowerLit = 0, flowerShade = 0;
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9);
            foreach (var (x0, z0) in DeepWoods(g, 4, 4 * S))
                for (int z = z0; z < z0 + 4 * S; z++)
                for (int x = x0; x < x0 + 4 * S; x++)
                {
                    double sun = g.SunAt(x, z);
                    if (sun is > 0 and < 0.9 || !IsCore(g, x, z)) continue;
                    ushort id = g.Undergrowth(x, z, g.SurfaceHeight(x, z), g.Forest01(x, z) - 0.5);
                    bool fern = id == BlockIds.Fern, flower = id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds;
                    if (sun > 0) { lit++; if (fern) fernLit++; if (flower) flowerLit++; }
                    else { shade++; if (fern) fernShade++; if (flower) flowerShade++; }
                }
        }
        string what = $"Farn {fernLit / (double)lit:P1} statt {fernShade / (double)shade:P1}, Blumen {flowerLit / (double)lit:P1} statt {flowerShade / (double)shade:P1} ({lit}, {shade} Säulen)";
        Console.WriteLine("    " + what);
        Assert.True(lit > 500 && fernLit / (double)lit > 1.3 * fernShade / shade && flowerLit / (double)lit > 1.5 * flowerShade / shade, what);
    }

    // ---------------- Haine ----------------

    /// <summary>
    /// Haine haben gewundene Grenzen: Artwechsel liegen nicht öfter auf Vielfachen von 16 (den alten Quadraten) oder sonst einer Linie des
    /// Rasters. In einem Hain überwiegt eine Art, der Jungwuchs mischt eine zweite hinein.
    /// </summary>
    [Test]
    public static void GrovesHaveNoStraightBorders()
    {
        foreach (long seed in Seeds)
        {
            var g = Gen(seed, 9);
            const int size = 1024;
            var kinds = new TreeKind[size * size];
            Parallel.For(0, size, z => { for (int x = 0; x < size; x++) kinds[z * size + x] = g.TreeKindAt(C + x, C + z, Sea + 20); });
            foreach (bool alongX in (bool[])[true, false])
            foreach (int grid in (int[])[16, 24, TerrainGenerator.GroveSize])
            {
                var changes = new int[grid];
                for (int b = 0; b < size; b++)
                for (int a = 1; a < size; a++)
                    if (alongX ? kinds[b * size + a] != kinds[b * size + a - 1] : kinds[a * size + b] != kinds[(a - 1) * size + b]) changes[(C + a) % grid]++;
                double mean = changes.Average();
                Assert.True(mean > 100, $"Startzahl {seed}: genug Artwechsel ({mean:0})");
                Assert.True(changes[0] < mean * 1.15 && changes.Max() < mean * 1.35, $"Startzahl {seed}: Artwechsel an Vielfachen von {grid} nicht gehäuft ({changes[0]}, höchste {changes.Max()}, Mittel {mean:0})");
            }

            // Nachbarn im Wald sind meist von einer Art, weit mehr, als wenn jeder Baum für sich gewürfelt hätte
            int same = 0, pairs = 0;
            var trees = All(g, C, C, size);
            var rows = trees.ToLookup(t => t.Z);
            foreach (var a in trees)
            {
                if (a.Plan.Size < 0.45) continue;
                for (int z = a.Z; z <= a.Z + 6; z++)
                foreach (var b in rows[z])
                {
                    if (b == a || b.Plan.Size < 0.45 || System.Math.Abs(b.X - a.X) > 6) continue;
                    pairs++;
                    if (a.Plan.Kind == b.Plan.Kind) same++;
                }
            }
            double mixed = trees.Where(t => t.Plan.Size >= 0.45).GroupBy(t => t.Plan.Kind).Sum(k => System.Math.Pow(k.Count() / (double)trees.Count(t => t.Plan.Size >= 0.45), 2));
            string what = $"Startzahl {seed}: {same / (double)pairs:P0} von {pairs} Nachbarn sind von einer Art, bunt gemischt wären es {mixed:P0}";
            Console.WriteLine("    " + what);
            Assert.True(pairs > 300 && same > pairs * 0.5 && same / (double)pairs > mixed + (1 - mixed) * 0.35, what);
        }
    }

    /// <summary>Wo eine Art ans Ende ihres Klimas kommt, steht sie nicht bis zu einer Linie, sondern wird über eine Strecke seltener.</summary>
    [Test]
    public static void KindsBlendAtClimateBorders()
    {
        // 1 °C auf 40 Blöcken: bei 22 °C endet die Eiche, die Walnuss und beginnt die Akazie
        var g = new TerrainGenerator(4711) { MeanTemperature = (x, _) => 20 + (x - C) / 40.0, Start = (C, C) };
        double Oaks(double from, double to)
        {
            int oak = 0, n = 0;
            for (int x = C + (int)((from - 20) * 40); x < C + (int)((to - 20) * 40); x++)
            for (int z = C; z < C + 3000; z += 3)
            {
                n++;
                if (g.TreeKindAt(x, z, Sea + 20) is TreeKind.Oak or TreeKind.Walnut) oak++;
            }
            return oak / (double)n;
        }
        double before = Oaks(20.6, 21.3), first = Oaks(21.4, 21.8), second = Oaks(22.2, 22.6), after = Oaks(22.7, 23.4);
        string what = $"Eichen und Walnüsse {before:P0}, {first:P0}, {second:P0}, {after:P0}";
        Assert.True(before > 0.1 && first < before * 0.95 && second > before * 0.03 && second < first && after < before * 0.02, what);
    }
}
