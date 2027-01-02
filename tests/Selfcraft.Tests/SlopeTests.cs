using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hänge: ungleiche Stufen statt einer Treppe, Wege hinauf ohne Graben, Merkmale am Hang, die Formen der Tundra.</summary>
public static class SlopeTests
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;
    private static readonly long[] Seeds = [20261438, 4711];

    private static TerrainGenerator Gen(long seed, double mean = 11) => new(seed) { MeanTemperature = (_, _) => mean, Start = (C, C) };

    /// <summary>Ein quadratisches Fenster, von oben (0) nach unten gelesen; null, wenn dort kein gewöhnlicher Hang liegt.</summary>
    private static int[,]? Hillside(TerrainGenerator gen, int x0, int z0, int n, double from, double to)
    {
        int Corner(int i, int j) => gen.SurfaceHeight(x0 + i * (n - 1), z0 + j * (n - 1));
        if (System.Math.Max(System.Math.Abs(Corner(0, 0) - Corner(1, 1)), System.Math.Abs(Corner(1, 0) - Corner(0, 1))) < from * n * 0.5) return null; // flach: gar nicht erst lesen
        var h = new int[n, n];
        double gx = 0, gz = 0;
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            var g = gen.GroundAt(x0 + x, z0 + z);
            if (g.Flooded || g.Height <= Sea + 3) return null;
            h[x, z] = g.Height;
        }
        for (int i = 0; i < n; i++) (gx, gz) = (gx + h[n - 1, i] - h[0, i], gz + h[i, n - 1] - h[i, 0]);
        double steep = System.Math.Sqrt(gx * gx + gz * gz) / n / (n - 1);
        if (steep < from || steep > to) return null;
        bool alongX = System.Math.Abs(gx) >= System.Math.Abs(gz);
        var down = new int[n, n];
        for (int side = 0; side < n; side++)
        for (int d = 0; d < n; d++)
            down[d, side] = alongX ? h[gx < 0 ? d : n - 1 - d, side] : h[side, gz < 0 ? d : n - 1 - d];
        return down;
    }

    private static List<int[,]> Hillsides(TerrainGenerator gen, int n, double from, double to, int count)
    {
        var all = new System.Collections.Concurrent.ConcurrentBag<(int, int[,])>();
        Parallel.For(0, count, i =>
        {
            int x = C + (int)((Hashing.Unit(77, i, 0, 1) - 0.5) * 9000), z = C + (int)((Hashing.Unit(77, i, 0, 2) - 0.5) * 9000);
            if (Hillside(gen, x, z, n, from, to) is { } h) all.Add((i, h));
        });
        return [.. all.OrderBy(a => a.Item1).Select(a => a.Item2)];
    }

    /// <summary>
    /// Was das Auge als Treppe liest: Stufen, die so tief und so hoch sind wie die vorige. Vor den Absätzen (Fassung 0.44) war es nach demselben Maß jede vierte Stufe (0,255 und 0,251), und
    /// 22 und 25 von 100 Kanten waren höher als ein Block; mit ihnen sind es 0,20 und 0,17, und 32 und 35 von 100.
    /// </summary>
    [Test]
    public static void SlopesAreNoStairs()
    {
        foreach (long seed in Seeds)
        {
            int same = 0, pairs = 0, tall = 0, edges = 0, wide = 0;
            var hills = Hillsides(Gen(seed), 24, 0.35, 1.1, 1500);
            foreach (var h in hills)
                for (int side = 0; side < 24; side++)
                {
                    (int Deep, int Fall) last = default;
                    int run = 1;
                    for (int d = 1; d < 24; d++)
                    {
                        int fall = h[d - 1, side] - h[d, side];
                        if (fall == 0) { run++; continue; }
                        if (fall > 0) { edges++; if (fall > 1) tall++; }
                        if (last.Deep > 0) { pairs++; if (last == (run, fall)) same++; }
                        if (run > 4) wide++;
                        (last, run) = ((run, fall), 1);
                    }
                }
            double alike = same / (double)pairs, high = tall / (double)edges;
            string text = $"Startzahl {seed}, {hills.Count} Hänge: gleiche Stufen {alike:0.000}, Kanten über einem Block {high:0.000}, breite Absätze {wide / (double)hills.Count:0.0} je Hang";
            Console.WriteLine(text);
            Assert.True(hills.Count > 60, text);
            Assert.True(alike < 0.215 && high > 0.3, text);
        }
    }

    /// <summary>
    /// Ein gewöhnlicher Hang lässt sich ohne Graben hinaufgehen: vom unteren Rand eines Fensters zum oberen, höchstens ein Block hinauf je Schritt, mit höchstens 32 Blöcken Umweg zur Seite.
    /// In Fassung 0.44, ohne Absätze, waren es nach demselben Maß 94 und 96 von 100 Hängen, mit ihnen 93 und 94.
    /// </summary>
    [Test]
    public static void OrdinarySlopesCanBeWalkedUp()
    {
        foreach (long seed in Seeds)
        {
            const int n = 64, aside = 32, all = n + 2 * aside;
            var gen = Gen(seed);
            int hills = 0, open = 0;
            Parallel.For(0, 1500, i =>
            {
                int x0 = C + (int)((Hashing.Unit(77, i, 0, 1) - 0.5) * 9000), z0 = C + (int)((Hashing.Unit(77, i, 0, 2) - 0.5) * 9000);
                if (Hillside(gen, x0, z0, n, 0.2, 0.7) is null) return;
                int H(int x, int z) => gen.SurfaceHeight(x0 - aside + x, z0 - aside + z);
                int gx = H(aside + n - 1, all / 2) - H(aside, all / 2), gz = H(all / 2, aside + n - 1) - H(all / 2, aside);
                (int X, int Z) Edge(int k, bool top) => System.Math.Abs(gx) >= System.Math.Abs(gz)
                    ? (gx > 0 == top ? aside + n - 1 : aside, aside + k) : (aside + k, gz > 0 == top ? aside + n - 1 : aside);
                var seen = new bool[all, all];
                var next = new Stack<(int X, int Z)>();
                for (int k = 0; k < n; k++) { var at = Edge(k, top: false); seen[at.X, at.Z] = true; next.Push(at); }
                while (next.TryPop(out var at))
                    foreach (var (dx, dz) in Beside)
                    {
                        int x = at.X + dx, z = at.Z + dz;
                        if ((uint)x >= all || (uint)z >= all || seen[x, z] || H(x, z) > H(at.X, at.Z) + 1) continue;
                        seen[x, z] = true;
                        next.Push((x, z));
                    }
                Interlocked.Increment(ref hills);
                if (Enumerable.Range(0, n).Any(k => Edge(k, top: true) is var t && seen[t.X, t.Z])) Interlocked.Increment(ref open);
            });
            string text = $"Startzahl {seed}: {open} von {hills} Hängen gehen hinauf";
            Console.WriteLine(text);
            Assert.True(hills > 60 && open >= hills * 0.9, text);
        }
    }

    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static List<SlopeMark> Marks(TerrainGenerator gen, int reach)
    {
        var all = new System.Collections.Concurrent.ConcurrentDictionary<(int, int), SlopeMark>();
        Parallel.For(-reach / 8, reach / 8, j =>
        {
            for (int i = -reach / 8; i < reach / 8; i++)
                if (gen.SlopeMarkAt(C + i * 8, C + j * 8) is { } mark) all[(mark.X, mark.Z)] = mark;
        });
        return [.. all.Values.OrderBy(m => m.X).ThenBy(m => m.Z)];
    }

    /// <summary>Rutsch, Felsnase, Geröllfeld und Rinne kommen in gewöhnlichem Land alle vor, die Mulden der Tundra nicht.</summary>
    [Test]
    public static void SlopesCarryMarks()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            var marks = Marks(gen, 1500);
            string text = $"Startzahl {seed}: " + string.Join(", ", marks.GroupBy(m => m.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
            Console.WriteLine(text);
            foreach (var kind in new[] { SlopeMarkKind.Slide, SlopeMarkKind.Spur, SlopeMarkKind.Rubble, SlopeMarkKind.Gully })
                Assert.True(marks.Count(m => m.Kind == kind) >= 8, $"{kind}; {text}");
            Assert.True(!marks.Any(m => m.Kind is SlopeMarkKind.Pool or SlopeMarkKind.SnowHollow), text);
            // im Rutsch liegt Erde offen, im Geröllfeld Stein
            int bare = 0, stony = 0;
            foreach (var m in marks.Where(m => m.Kind is SlopeMarkKind.Slide or SlopeMarkKind.Rubble).Take(60))
                for (int k = -6; k <= 2; k++)
                {
                    ushort top = gen.TopAt(m.X + (int)(m.DownX * k), m.Z + (int)(m.DownZ * k));
                    if (m.Kind == SlopeMarkKind.Slide && (Soil.IsDirt(top) || top == BlockIds.Gravel)) bare++;
                    if (m.Kind == SlopeMarkKind.Rubble && top is BlockIds.Stone or BlockIds.Gravel) stony++;
                }
            Assert.True(bare > 20 && stony > 20, $"{text}; offene Erde {bare}, Stein {stony}");
        }
    }

    /// <summary>In der Tundra liegen nasse und verschneite Mulden; das Wasser steht nirgends an Luft, auch nicht über einer Höhle.</summary>
    [Test]
    public static void TundraHollowsHoldWaterAndSnow()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed, -7);
            var marks = Marks(gen, 1500);
            var pools = marks.Where(m => m.Kind == SlopeMarkKind.Pool).ToList();
            var snow = marks.Where(m => m.Kind == SlopeMarkKind.SnowHollow).ToList();
            string text = $"Startzahl {seed}: {pools.Count} nasse, {snow.Count} verschneite Mulden";
            Console.WriteLine(text);
            Assert.True(pools.Count >= 5 && snow.Count >= 5, text);
            int wet = 0;
            foreach (var m in pools)
                for (int z = m.Z - 30; z <= m.Z + 30; z++)
                for (int x = m.X - 30; x <= m.X + 30; x++)
                {
                    var g = gen.GroundAt(x, z);
                    if (!g.Flooded || g.Water != (int)m.Height || gen.IsRiver(x, z)) continue;
                    wet++;
                    foreach (var (dx, dz) in Beside)
                        if (gen.GroundAt(x + dx, z + dz) is var n && (n.Flooded ? n.Water != g.Water : n.Height < g.Water))
                            Assert.True(false, $"Startzahl {seed}: Wasser bis {g.Water} bei {x} {z}, daneben Boden {n.Height} mit Wasser {n.Water}");
                }
            Assert.True(wet > pools.Count * 40, $"{text}, {wet} Säulen Wasser");
            int white = snow.Sum(m => Enumerable.Range(0, 49).Count(k => gen.TopAt(m.X - 3 + k % 7, m.Z - 3 + k / 7) == BlockIds.Firn));
            Assert.True(white > snow.Count * 10, $"{text}, {white} Säulen Schnee");
            // unter dem Wasser ist es dicht: in den fertigen Chunks grenzt keins an Luft
            foreach (var m in pools.Take(3))
            {
                int level = (int)m.Height;
                var made = new Dictionary<ChunkPos, Chunk>();
                ushort At(int x, int y, int z)
                {
                    var key = new ChunkPos(x >> 5, y >> 5, z >> 5);
                    if (!made.TryGetValue(key, out var chunk)) made[key] = chunk = gen.Generate(key);
                    return chunk.Get(x & 31, y & 31, z & 31);
                }
                for (int z = m.Z - 20; z <= m.Z + 20; z++)
                for (int x = m.X - 20; x <= m.X + 20; x++)
                for (int y = level - 4; y <= level; y++)
                {
                    if (!BlockRegistry.IsStillWater(At(x, y, z))) continue;
                    foreach (var (dx, dy, dz) in new[] { (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1) })
                        if (At(x + dx, y + dy, z + dz) == BlockIds.Air) Assert.True(false, $"Startzahl {seed}: Luft neben Wasser bei {x + dx} {y + dy} {z + dz}");
                }
            }
        }
    }

    /// <summary>Flaches Land bleibt flach: Auf einer Ebene darf es keine Wände geben, die vorher nicht da waren, und der Frost der Tundra hebt den Boden um höchstens einen Block. In Fassung 0.44 lagen 5 von 1000 Schritten über einem Block.</summary>
    [Test]
    public static void FlatLandStaysWalkable()
    {
        foreach (double mean in new[] { 11.0, -7 })
        {
            var gen = Gen(4711, mean);
            int flat = 0, blocked = 0, bumps = 0;
            for (int i = 0; i < 4000; i++)
            {
                int x = C + (int)((Hashing.Unit(78, i, 0, 1) - 0.5) * 6000), z = C + (int)((Hashing.Unit(78, i, 0, 2) - 0.5) * 6000);
                int a = gen.SurfaceHeight(x, z), b = gen.SurfaceHeight(x + 24, z), c = gen.SurfaceHeight(x, z + 24), d = gen.SurfaceHeight(x + 24, z + 24);
                if (a <= Sea + 3 || System.Math.Max(System.Math.Max(a, b), System.Math.Max(c, d)) - System.Math.Min(System.Math.Min(a, b), System.Math.Min(c, d)) > 2) continue;
                for (int k = 1; k <= 24; k++)
                {
                    int step = System.Math.Abs(gen.SurfaceHeight(x + k, z + k) - gen.SurfaceHeight(x + k - 1, z + k));
                    flat++;
                    if (step > 1) blocked++;
                    if (step == 1) bumps++;
                }
            }
            string text = $"{mean} Grad: {flat} Schritte im Flachen, {blocked / (double)flat:0.0000} über einen Block, {bumps / (double)flat:0.000} einen Block";
            Console.WriteLine(text);
            Assert.True(flat > 1500 && blocked < flat * 0.012, text);
            Assert.True(mean > 0 || bumps > flat * 0.08, text);
        }
    }
}
