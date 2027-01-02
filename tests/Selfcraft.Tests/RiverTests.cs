using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Flüsse: ein Netz ohne Ringe, das im Meer oder in einem See endet und flussabwärts breiter wird, Bäche in Stufen, die dicht sind und den
/// Server nicht beschäftigen, Furten, und die Strömung samt allem, was sie mitnimmt.
/// </summary>
public static class RiverTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;

    private static readonly long[] Seeds = [4711, 777, 20261224];

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static TerrainGenerator Gen(long seed) => new(seed) { MeanTemperature = (_, _) => 12, Start = (C, C) };

    // ---------------- Netz ----------------

    /// <summary>Mit der Strömung gehen, von vielen Stellen aus: Man kommt immer im Meer oder in einem See an, das Wasser steigt nie, der Fluss wird nicht schmaler.</summary>
    [Test]
    public static void EveryRiverReachesTheSeaOrALake()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            int walked = 0, sea = 0, lake = 0;
            double widened = 0, longest = 0;
            for (int j = -2400; j <= 2400; j += 60)
            for (int i = -2400; i <= 2400; i += 60)
            {
                if (!gen.IsRiver(C + i, C + j)) continue;
                double x = C + i, z = C + j, way = 0;
                var spot = gen.RiverAt(C + i, C + j);
                double widest = 0;
                var widths = new List<double>();
                int level = spot.Level;
                walked++;
                while (true)
                {
                    int bx = (int)System.Math.Round(x), bz = (int)System.Math.Round(z);
                    spot = gen.RiverAt(bx, bz);
                    if (spot.Lake) { lake++; break; }
                    if (!gen.IsRiver(bx, bz) && (spot.Edge is < 0 or > 2)) // ein Schritt neben den schmalen Bach zählt nicht
                    {
                        Assert.True(gen.SurfaceHeight(bx, bz) < Sea, $"{seed}: der Fluss von ({i}, {j}) endet bei ({bx - C}, {bz - C}) an Land ({spot})");
                        sea++;
                        break;
                    }
                    Assert.True(spot.Level <= level, $"{seed}: bei ({bx - C}, {bz - C}) steigt das Wasser flussabwärts von {level} auf {spot.Level}");
                    // Die Ufer schwanken um ein Fünftel, und wo ein Bach einmündet, ist er für ein paar Schritte der nächste: im Mittel über 80 Blöcke
                    double mean = widths.Count < 40 ? 0 : widths.TakeLast(40).Average();
                    Assert.True(mean >= widest * 0.7 - 0.3 || mean == 0, $"{seed}: bei ({bx - C}, {bz - C}) wird der Fluss von {widest:0.0} auf {mean:0.0} schmaler");
                    level = spot.Level;
                    widest = System.Math.Max(widest, mean);
                    widths.Add(spot.Half);
                    // ein Schritt mit dem Wasser und ein kleiner zur Mitte der Rinne
                    double sx = gen.RiverAt(bx - 1, bz).Edge - gen.RiverAt(bx + 1, bz).Edge, sz = gen.RiverAt(bx, bz - 1).Edge - gen.RiverAt(bx, bz + 1).Edge;
                    x += spot.DirX * 2 + sx * 0.4;
                    z += spot.DirZ * 2 + sz * 0.4;
                    way += 2;
                    Assert.True(way < 30000, $"{seed}: der Fluss von ({i}, {j}) kommt nirgends an");
                }
                widened += widths.TakeLast(60).DefaultIfEmpty(1).Average() / widths.Take(60).DefaultIfEmpty(1).Average();
                longest = System.Math.Max(longest, way);
            }
            Assert.True(walked > 60, $"{seed}: nur {walked} Stellen in Flüssen");
            // Mitten auf einem Kontinent enden viele in einem See, aber überall erreicht ein guter Teil das Meer
            Assert.True(sea * 2 > lake && widened / walked > 1.3, $"{seed}: {sea}-mal Meer, {lake}-mal See, im Mittel {widened / walked:0.00}-mal so breit am Ende");
            Assert.True(longest > 1500, $"{seed}: der längste Weg misst {longest:0} Blöcke");
        }
    }

    /// <summary>Kein Fluss umschließt Land: Von jeder trockenen Säule kommt man an den Rand der Gegend, ohne einen Fluss zu queren, oder die Stelle liegt winzig in einer Mündung.</summary>
    [Test]
    public static void NoRiverClosesARing()
    {
        const int wide = 1000, step = 2;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            var seen = new bool[wide * wide];
            Parallel.For(0, wide, j =>
            {
                for (int i = 0; i < wide; i++) seen[j * wide + i] = gen.RiverAt(C + (i - wide / 2) * step, C + (j - wide / 2) * step) is { Edge: < 0, Lake: false };
            });
            Assert.True(seen.Count(r => r) > 4000, $"{seed}: kaum Flüsse in der Gegend");
            var next = new Queue<int>();
            for (int k = 0; k < wide * wide; k++)
            {
                if (seen[k]) continue;
                bool border = false;
                int size = 0;
                seen[k] = true;
                next.Enqueue(k);
                while (next.TryDequeue(out int at))
                {
                    int x = at % wide, z = at / wide;
                    size++;
                    border |= x == 0 || z == 0 || x == wide - 1 || z == wide - 1;
                    foreach (var (dx, dz) in Sides)
                    {
                        int nx = x + dx, nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= wide || nz >= wide || seen[nz * wide + nx]) continue;
                        seen[nz * wide + nx] = true;
                        next.Enqueue(nz * wide + nx);
                    }
                }
                Assert.True(border || size * step * step < 400, $"{seed}: ein Ring um {size * step * step} Säulen bei ({(k % wide - wide / 2) * step}, {(k / wide - wide / 2) * step})");
            }
        }
    }

    /// <summary>Flussaufwärts: alle genannten Stellen liegen im selben Netz, und von der fernsten trägt einen das Wasser wieder her.</summary>
    [Test]
    public static void UpstreamNamesTheWaterAbove()
    {
        var gen = Gen(4711);
        int asked = 0, branched = 0;
        for (int j = -2000; j <= 2000 && asked < 40; j += 90)
        for (int i = -2000; i <= 2000 && asked < 40; i += 90)
        {
            if (!gen.IsRiver(C + i, C + j) || gen.RiverAt(C + i, C + j).Half < 3) continue;
            var places = gen.Upstream(C + i, C + j, 600);
            asked++;
            Assert.True(places.Count > 0 && places.All(p => p.Way <= 600 && gen.RiverAt(p.X, p.Z).Edge < 0), $"({i}, {j}): alle {places.Count} Stellen liegen im Fluss");
            if (places.GroupBy(p => p.Way / 16).Any(g => g.Count() > 3)) branched++;
            var far = places.MaxBy(p => p.Way);
            double x = far.X, z = far.Z, closest = double.MaxValue;
            for (int n = 0; n < 800; n++)
            {
                var spot = gen.RiverAt((int)x, (int)z);
                double sx = gen.RiverAt((int)x - 1, (int)z).Edge - gen.RiverAt((int)x + 1, (int)z).Edge, sz = gen.RiverAt((int)x, (int)z - 1).Edge - gen.RiverAt((int)x, (int)z + 1).Edge;
                x += spot.DirX + sx * 0.3;
                z += spot.DirZ + sz * 0.3;
                closest = System.Math.Min(closest, System.Math.Max(System.Math.Abs(x - C - i), System.Math.Abs(z - C - j)));
            }
            Assert.True(closest < 45, $"({i}, {j}): von {far.Way} Blöcken oberhalb kommt das Wasser nur bis auf {closest:0} Blöcke heran");
        }
        Assert.True(asked >= 20 && branched >= 3, $"{asked} Stellen gefragt, bei {branched} auch Nebenflüsse");
        Assert.Equal(0, FirstDry(gen) is var (dx, dz) ? gen.Upstream(dx, dz, 600).Count : -1, "an Land liegt nichts oberhalb");
    }

    private static (int X, int Z) FirstDry(TerrainGenerator gen)
    {
        for (int i = 0; ; i += 16)
            if (gen.RiverAt(C + i, C).Edge > 30) return (C + i, C);
    }

    /// <summary>Wer an einem breiten Fluss steht, findet am Ufer entlang eine Stelle zum Waten.</summary>
    [Test]
    public static void WideRiversHaveFords()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            int asked = 0, found = 0;
            for (int j = -2400; j <= 2400; j += 80)
            for (int i = -2400; i <= 2400; i += 80)
            {
                if (!gen.IsRiver(C + i, C + j) || gen.RiverAt(C + i, C + j).Half < 6) continue;
                asked++;
                if (gen.Upstream(C + i, C + j, 700).Any(p => gen.IsRiver(p.X, p.Z) && gen.GroundAt(p.X, p.Z) is var g && g.Water - g.Height <= 1)) found++;
            }
            Assert.True(asked > 5 && found >= asked * 0.9, $"{seed}: Furt binnen 700 Blöcken bei {found} von {asked}");
        }
    }

    /// <summary>Der Grund ist ruhig: im Bach nur Kies, im breiten Fluss Kies und Sand in Bänken, nirgends ein einzelner heller Block.</summary>
    [Test]
    public static void BedsLieCalm()
    {
        int gravel = 0, sand = 0, alone = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            for (int k = 0; k < 400; k++)
            {
                int cx = (C >> 5) + (int)(Hashing.Unit(seed, k, 1, 0) * 160) - 80, cz = (C >> 5) + (int)(Hashing.Unit(seed, k, 2, 0) * 160) - 80;
                if (gen.RiverAt(cx * S + 16, cz * S + 16) is not { Edge: < 8 }) continue;
                var bed = new ushort[S * S]; // 0: kein Fluss
                var column = new Dictionary<int, Chunk>();
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int X = cx * S + x, Z = cz * S + z;
                    if (!gen.IsRiver(X, Z)) continue;
                    var g = gen.GroundAt(X, Z);
                    int cy = g.Height >> 5;
                    if (!column.TryGetValue(cy, out var chunk)) column[cy] = chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                    ushort id = chunk.Get(x, g.Height & 31, z);
                    id = MoreEarth.IsDirtyGravel(id) || MoreSands.IsGravel(id) ? BlockIds.Gravel : MoreSands.IsSand(id) ? BlockIds.Sand : id; // jede Sorte
                    if (id == BlockIds.Sand) Assert.True(g.Water <= Sea, $"{seed}: Sand im Bach bei ({X}, {Z})");
                    bed[z * S + x] = id;
                }
                for (int z = 1; z < S - 1; z++)
                for (int x = 1; x < S - 1; x++)
                {
                    ushort id = bed[z * S + x];
                    if (id == BlockIds.Gravel) gravel++;
                    if (id != BlockIds.Sand) continue;
                    sand++;
                    if (Sides.All(d => bed[(z + d.Z) * S + x + d.X] == BlockIds.Gravel)) alone++;
                }
            }
        }
        Assert.True(gravel > 1000 && sand > 500, $"Kies {gravel}, Sand {sand}");
        Assert.True(alone <= sand / 200, $"{alone} von {sand} Sandblöcken liegen einzeln im Kies");
    }

    // ---------------- Welt ----------------

    /// <summary>Dieselbe Startzahl gibt denselben Fluss, gleich welcher Chunk zuerst entsteht und was vorher gefragt wurde.</summary>
    [Test]
    public static void TheOrderOfChunksDoesNotMatter()
    {
        var steps = Steps(Gen(777), 6);
        var (one, two) = (Gen(777), Gen(777));
        var chunks = steps.SelectMany(p => from dx in Enumerable.Range(-1, 3) from dz in Enumerable.Range(-1, 3) select new ChunkPos((p.X >> 5) + dx, p.Y >> 5, (p.Z >> 5) + dz)).Distinct().ToList();
        var first = chunks.ToDictionary(p => p, one.Generate);
        two.Upstream(steps[^1].X, steps[^1].Z, 3000);
        chunks.Reverse();
        Parallel.ForEach(chunks, p =>
        {
            var (a, b) = (first[p], two.Generate(p));
            for (int y = 0; y < S; y++)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
                if (a.Get(x, y, z) != b.Get(x, y, z)) throw new Exception($"Chunk {p} an ({x}, {y}, {z}): {a.Get(x, y, z)} und {b.Get(x, y, z)}");
        });
    }

    /// <summary>Stufen in Bächen, über die Gegend verstreut: der oberste Wasserblock gleich vor der Stufe.</summary>
    private static List<BlockPos> Steps(TerrainGenerator gen, int most)
    {
        var found = new List<BlockPos>();
        for (int j = -3000; j <= 3000; j += 50)
        for (int i = -3000; i <= 3000; i += 50)
        {
            if (gen.RiverAt(C + i, C + j) is not { Edge: < 24 } near || !near.High) continue;
            for (int z = C + j; z < C + j + 32; z++)
            for (int x = C + i; x < C + i + 32; x++)
            {
                if (gen.RiverAt(x, z) is not { Edge: < 0, Fast: true, Lake: false } spot || spot.Level <= Sea) continue;
                if (!Sides.Any(d => gen.RiverAt(x + d.X, z + d.Z) is { Edge: < 0 } n && n.Level < spot.Level)) continue;
                found.Add(new BlockPos(x, spot.Level, z));
                (x, z) = (int.MaxValue - 1, int.MaxValue - 1);
            }
        }
        return [.. found.OrderBy(p => Hashing.Hash(3, p.X, 0, p.Z)).Take(most)];
    }

    /// <summary>
    /// Bäche über dem Meer: Neben und unter keinem Wasser ist es offen, auch zu Höhlen nicht, und jedes fließende Feld an den Stufen steht schon so,
    /// wie der Server es rechnen würde. Einzelne Felder dürfen danebenliegen (dort rückt das Wasser einmal nach, dann ist Ruhe).
    /// </summary>
    [Test]
    public static void StreamsDoNotLeakAndStandStill()
    {
        int sources = 0, flowing = 0, off = 0;
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            var steps = Steps(gen, 12);
            Assert.True(steps.Count >= 8, $"{seed}: nur {steps.Count} Stufen gefunden");
            foreach (var step in steps)
            {
                var world = new Patch(gen, step);
                foreach (var p in world.Inner())
                {
                    ushort id = world.GetBlock(p.X, p.Y, p.Z);
                    int level = BlockRegistry.FlowLevel(id);
                    if (level == 0)
                    {
                        sources++;
                        Assert.True(!Open(world.GetBlock(p.X, p.Y - 1, p.Z)), $"{seed}: unter dem Wasser bei {p} ist es offen");
                        foreach (var (dx, dz) in Sides) Assert.True(!Open(world.GetBlock(p.X + dx, p.Y, p.Z + dz)), $"{seed}: neben dem Wasser bei {p} ist es offen");
                    }
                    else if (level > 0 || Open(id))
                    {
                        if (level > 0) flowing++;
                        if (Wanted(world, p) != level) off++;
                    }
                }
            }
        }
        Assert.True(sources > 5000 && flowing > 100, $"geprüft: {sources} Quellen, {flowing} fließende Felder");
        Assert.True(off <= flowing / 100, $"{off} von {flowing} fließenden Feldern rückten nach");
    }

    // Pflanzen im Wasser (Waterlife) sind selbst Quellen, also nicht offen
    private static bool Open(ushort id) => id == BlockIds.Air || !BlockRegistry.IsLiquid(id) && BlockRegistry.Get(id) is { Replaceable: true, Render: not RenderKind.Liquid };

    /// <summary>Die Regel des Servers (<c>GameServer.WantedWaterLevel</c>) für Stellen ohne gemeißelte Blöcke.</summary>
    private static int Wanted(IBlockAccess w, BlockPos p)
    {
        int best = 99, near = 0;
        foreach (var (dx, dz) in Sides)
        {
            int level = BlockRegistry.FlowLevel(w.GetBlock(p.X + dx, p.Y, p.Z + dz));
            if (level < 0) continue;
            ushort below = w.GetBlock(p.X + dx, p.Y - 1, p.Z + dz);
            if (level == 0) near++;
            else if (Open(below) || BlockRegistry.IsLiquid(below)) continue;
            best = System.Math.Min(best, level + 1);
        }
        if (near >= 2 && !Open(w.GetBlock(p.X, p.Y - 1, p.Z))) return 0;
        if (BlockRegistry.IsLiquid(w.GetBlock(p.X, p.Y + 1, p.Z))) return 1;
        return best <= BlockIds.WaterFlowLevels ? best : -1;
    }

    /// <summary>Drei mal drei fertige Chunk-Säulen um eine Stelle, zwei Chunks hoch.</summary>
    private sealed class Patch : IBlockAccess
    {
        private const int Side = 3 * S, High = 2 * S;
        private readonly ushort[] _cells = new ushort[Side * Side * High];
        private readonly int _x0, _z0, _low;

        public Patch(TerrainGenerator gen, BlockPos at)
        {
            (_x0, _z0, _low) = (at.Chunk.X * S - S, at.Chunk.Z * S - S, (at.Y - 12 >> 5) * S);
            Parallel.For(0, 18, k =>
            {
                int cx = k % 3, cz = k / 3 % 3, cy = k / 9;
                var chunk = gen.Generate(new ChunkPos((_x0 >> 5) + cx, (_low >> 5) + cy, (_z0 >> 5) + cz));
                for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++) _cells[((cy * S + y) * Side + cz * S + z) * Side + cx * S + x] = chunk.Get(x, y, z);
            });
        }

        public ushort GetBlock(int x, int y, int z)
        {
            (x, y, z) = (x - _x0, y - _low, z - _z0);
            return x < 0 || y < 0 || z < 0 || x >= Side || y >= High || z >= Side ? BlockIds.Stone : _cells[(y * Side + z) * Side + x];
        }

        public bool IsLoaded(int x, int y, int z) => true;

        /// <summary>Alles über dem Meer, was ringsum noch Nachbarn hat.</summary>
        public IEnumerable<BlockPos> Inner()
        {
            for (int y = System.Math.Max(Sea + 1, _low + 1); y < _low + High - 1; y++)
            for (int z = _z0 + 12; z < _z0 + Side - 12; z++)
            for (int x = _x0 + 12; x < _x0 + Side - 12; x++)
                if (GetBlock(x, y, z) is var id && (BlockIds.IsIce(id) || !BlockRegistry.IsSolid(id))) yield return new BlockPos(x, y, z);
        }
    }

    /// <summary>Im Fluss steht Wasser mit Strömung, überall in Richtung des Laufs; im Meer und in Seen steht gewöhnliches.</summary>
    [Test]
    public static void RiversCarryTheirCurrent()
    {
        foreach (long seed in Seeds)
        {
            var gen = Gen(seed);
            int river = 0, fast = 0, still = 0;
            foreach (var step in Steps(gen, 6))
            {
                var world = new Patch(gen, step);
                foreach (var p in world.Inner())
                {
                    ushort id = world.GetBlock(p.X, p.Y, p.Z);
                    if (!BlockRegistry.IsStillWater(id)) continue;
                    var spot = gen.RiverAt(p.X, p.Z);
                    if (spot.Edge >= 0 || spot.Lake) { Assert.Equal(BlockIds.Water, id, $"{seed}: außerhalb der Rinne bei {p}"); still++; continue; }
                    Assert.True(Streams.Is(id), $"{seed}: im Bach bei {p} steht {BlockRegistry.Get(id).Name}");
                    var (dx, dz) = Streams.DirectionOf(id);
                    Assert.True(dx * spot.DirX + dz * spot.DirZ > 0.9, $"{seed}: bei {p} zieht es nach ({dx:0.0}, {dz:0.0}) statt ({spot.DirX:0.0}, {spot.DirZ:0.0})");
                    river++;
                    if (Streams.IsFast(id)) fast++;
                }
            }
            Assert.True(river > 500 && fast > 100, $"{seed}: {river} Felder Flusswasser, {fast} davon schnell, {still} still");
        }
        // Mitten im Meer steht das Wasser
        var g = Gen(4711);
        for (int i = 0; i < 4000; i += 40)
            if (g.GroundAt(C + i, C - i) is { Flooded: true } sea && sea.Height < Sea - 8)
                Assert.Equal(BlockIds.Water, g.WaterAt(new BlockPos(C + i, Sea, C - i)), "Meer");
    }

    /// <summary>
    /// Im Server: eine Stufe laden, am Ufer graben und bauen, und nach wenigen Sekunden ist wieder Ruhe. Ein Block, den man in den Fluss setzt und
    /// wieder abträgt, lässt Wasser mit derselben Strömung zurück.
    /// </summary>
    [Test]
    public static void TheServerLeavesRiversAlone()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = System.Net.IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
                Settings = new WorldSettings { Seasons = false }, Admins = ["Anna"],
            });
            server.Start();
            var gen = Gen(4711);
            var step = Steps(gen, 3)[0];
            // Jemand steht am Bach, sonst entlädt der Server die Chunks wieder, und Wasser an ungeladenen Chunks rechnet er wie am Abgrund
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => anna.Poll(_ => { });
            anna.SendChat($"/tp {step.X} {step.Y + 3} {step.Z}");
            Assert.Eventually(() => new[] { -1, 0, 1 }.All(dy => anna.World.HasChunk(step.Chunk with { Y = step.Chunk.Y + dy })), Pump, "Chunks am Bach", timeoutMs: 60000);
            foreach (var (dx, dz) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
                server.ChunkForTest(new ChunkPos(step.Chunk.X + dx, step.Chunk.Y, step.Chunk.Z + dz));
            var before = server.ChunkForTest(step.Chunk).Chunk;
            Assert.Equal(0, server.PendingWaterUpdates, "ungestört hat der Server nichts zu tun");

            ushort own = before.Get(step.X & 31, step.Y & 31, step.Z & 31);
            Assert.True(Streams.IsFast(own), $"vor der Stufe zieht es schnell: {BlockRegistry.Get(own).Name}");
            // Bauen und wieder abtragen, mitten in der Stufe und zwei Blöcke daneben
            var spots = new[] { step, step.Offset(2, 0, 0), step.Offset(0, 0, 2) }.Where(p => p.Chunk == step.Chunk && Streams.Is(before.Get(p.X & 31, p.Y & 31, p.Z & 31))).ToArray();
            server.SetBlocks([.. spots.Select(p => (p, BlockIds.Stone))]);
            Calm("nach dem Bauen");
            server.SetBlocks([.. spots.Select(p => (p, BlockIds.Air))]);
            Calm("nach dem Abtragen");
            var after = server.ChunkForTest(step.Chunk).Chunk;
            int changed = 0;
            var where = "";
            for (int y = 0; y < S; y++)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
                if (before.Get(x, y, z) != after.Get(x, y, z) && ++changed < 12) where += $" ({x} {y} {z}: {before.Get(x, y, z)} -> {after.Get(x, y, z)})";
            // An manchen Stufen fließt danach ein Nachbarfeld einen Grad flacher
            Assert.True(changed <= spots.Length + 1, $"{changed} Felder sehen danach anders aus, gebaut bei {string.Join(" ", spots.Select(p => (p.X & 31, p.Y & 31, p.Z & 31)))}:{where}");
            foreach (var p in spots)
                Assert.True(BlockRegistry.IsFlowingWater(after.Get(p.X & 31, p.Y & 31, p.Z & 31)) || Streams.IndexOf(after.Get(p.X & 31, p.Y & 31, p.Z & 31)) == Streams.IndexOf(before.Get(p.X & 31, p.Y & 31, p.Z & 31)), $"bei {p} zieht das Wasser wieder wie vorher");

            // Während der Server einen Schritt rechnet, ist seine Liste kurz leer: erst eine Sekunde ohne Arbeit ist Ruhe
            void Calm(string when)
            {
                var quiet = System.Diagnostics.Stopwatch.StartNew();
                Assert.Eventually(() =>
                {
                    if (server.PendingWaterUpdates > 0) quiet.Restart();
                    return quiet.ElapsedMilliseconds > 1000;
                }, Pump, $"{when} kehrt Ruhe ein", timeoutMs: 30000);
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>An den Stufen eines Bachs bleibt es auch im härtesten Winter offen, sonst liefe das Wasser darunter leer.</summary>
    [Test]
    public static void StepsStayOpenInWinter()
    {
        var warm = Gen(4711);
        var cold = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -25, Start = (C, C) };
        int ice = 0, open = 0;
        foreach (var step in Steps(warm, 24).Where(s => cold.Structures.PlansNear(s.X, s.Z, 24).Count == 0).Take(8)) // eine Brücke im Bach nimmt dem Fall daneben sein Wasser, das ist kein Eis
        {
            var world = new Patch(cold, step);
            foreach (var p in world.Inner())
            {
                ushort id = world.GetBlock(p.X, p.Y, p.Z);
                if (BlockIds.IsIce(id)) ice++;
                if (!BlockRegistry.IsFlowingWater(id)) continue;
                open++;
                Assert.True(BlockRegistry.IsLiquid(world.GetBlock(p.X, p.Y + 1, p.Z)) || Sides.Any(d => BlockRegistry.FlowLevel(world.GetBlock(p.X + d.X, p.Y, p.Z + d.Z)) == 0), $"neben oder über dem fallenden Wasser bei {p} steht noch offenes");
            }
        }
        Assert.True(ice > 200 && open > 20, $"{ice} Felder Eis, {open} Felder an Stufen");
    }

    // ---------------- Strömung ----------------

    /// <summary>Ein Fluss entlang z: Wasser bis y = 10 für |x| ≤ 6, dazwischen Ufer; zieht nach +Z.</summary>
    private sealed class River(bool fast, int deep = 4) : IBlockAccess
    {
        private readonly ushort _water = Streams.Make(0, 1, fast);

        public ushort GetBlock(int x, int y, int z) =>
            y <= 10 - deep ? BlockIds.Stone : System.Math.Abs(x) > 6 ? y <= 11 ? BlockIds.Stone : BlockIds.Air : y <= 10 ? _water : BlockIds.Air;

        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void RiverWaterIsASourceWithADirection()
    {
        for (int k = 0; k < Streams.Directions; k++)
        foreach (bool fast in new[] { false, true })
        {
            double a = k * System.Math.Tau / Streams.Directions;
            ushort id = Streams.Make(System.Math.Cos(a) * 3, System.Math.Sin(a) * 3, fast);
            var (dx, dz) = Streams.DirectionOf(id);
            Assert.True(Streams.Is(id) && Streams.IsFast(id) == fast && dx * System.Math.Cos(a) + dz * System.Math.Sin(a) > 0.999, $"Richtung {k}: ({dx:0.00}, {dz:0.00})");
            Assert.True(BlockRegistry.IsLiquid(id) && BlockRegistry.IsStillWater(id) && BlockRegistry.FlowLevel(id) == 0 && !BlockRegistry.IsFlowingWater(id), "zählt als Quelle");
            Assert.Equal(BlockRegistry.LiquidHeight(BlockIds.Water), BlockRegistry.LiquidHeight(id), "so hoch wie Wasser");
        }
        Assert.True(!Streams.Is(BlockIds.Water) && !Streams.Is(BlockIds.RiverWaterEnd), "sonst ist nichts Flusswasser");
    }

    /// <summary>Die Strömung ist in der Mitte voll, wird zum Ufer hin schwächer und springt nirgends.</summary>
    [Test]
    public static void TheCurrentFadesTowardsTheBank()
    {
        var w = new River(fast: true);
        double last = Waters.CurrentAt(w, new Vec3d(0.5, 10.5, 0.5)).Z;
        Assert.True(System.Math.Abs(last - Streams.FastPace) < 1e-9, $"in der Mitte {last:0.00}");
        for (double x = 0.5; x < 7; x += 0.05)
        {
            double now = Waters.CurrentAt(w, new Vec3d(x, 10.5, 0.5)).Z;
            Assert.True(now <= last + 1e-9 && last - now < 0.08, $"bei x = {x:0.00} fällt sie von {last:0.00} auf {now:0.00}");
            last = now;
        }
        Assert.Equal(Vec3d.Zero, Waters.CurrentAt(w, new Vec3d(12.5, 10.5, 0.5)), "an Land zieht nichts");
        Assert.True(Waters.CurrentAt(w, new Vec3d(0.5, 11.05, 0.5)).Z > 1, "auch was auf der Fläche schwimmt, wird mitgenommen");
        Assert.True(Streams.CalmPace < Streams.FastPace && Waters.FlowPace <= Waters.FastestCurrent && Streams.FastPace <= Waters.FastestCurrent, "nichts zieht schneller als angegeben");
    }

    /// <summary>
    /// Die Strömung nimmt mit: Dinge und Schwimmer treiben so schnell, wie das Wasser zieht; wer zügig schwimmt, kommt dagegen an, wer schleicht, nicht.
    /// Wer Grund unter den Füßen hat, den schiebt nur schnelles Wasser.
    /// </summary>
    [Test]
    public static void ThingsDriftAndSwimmersPrevail()
    {
        var w = new River(fast: true);
        var item = new EntityBody(0.125, 0.25) { Position = new Vec3d(0.5, 10.3, 0.5), Drift = 1 };
        for (int i = 0; i < 100; i++) item.Step(w, 0, 0, 0, false, 0.05);
        Assert.True(item.Position.Z is > 3 and < 0.5 + 5 * Streams.FastPace + 0.1, $"in fünf Sekunden {item.Position.Z - 0.5:0.0} Blöcke");

        double Swim(MoveInput input, bool fast = true)
        {
            var river = fast ? w : new River(fast: false);
            var body = new PlayerBody { Position = new Vec3d(0.5, 9.4, 0.5) }; // Blick nach −Z, gegen die Strömung
            for (int i = 0; i < 240; i++) body.Step(river, input, 1 / 60.0);
            return body.Position.Z - 0.5;
        }
        double drift = Swim(new MoveInput(0, 0, true, false, false)), against = Swim(new MoveInput(1, 0, true, false, false)), slow = Swim(new MoveInput(1, 0, true, false, true));
        Assert.True(System.Math.Abs(drift - 4 * Streams.FastPace) < 0.6, $"wer sich treiben lässt, treibt mit dem Wasser ({drift:0.0} Blöcke in vier Sekunden)");
        Assert.True(against < -3 && slow > 0.5, $"gegen den Strom kommt man zügig an ({against:0.0}), schleichend nicht ({slow:0.0})");
        double calm = Swim(new MoveInput(0, 0, true, false, false), fast: false);
        Assert.True(System.Math.Abs(calm - 4 * Streams.CalmPace) < 0.3, $"im ruhigen Fluss treibt man gemächlich ({calm:0.0})");

        double Stand(bool fast, MoveInput input)
        {
            var shallow = new River(fast, deep: 1);
            var wader = new PlayerBody { Position = new Vec3d(0.5, 10.001, 0.5) };
            for (int i = 0; i < 240; i++) wader.Step(shallow, input, 1 / 60.0);
            return wader.Position.Z - 0.5;
        }
        double held = Stand(false, default), pushed = Stand(true, default), upstream = Stand(true, new MoveInput(1, 0, false, false, true));
        Assert.True(System.Math.Abs(held) < 0.05, $"wer in der ruhigen Furt steht, bleibt stehen ({held:0.00})");
        Assert.True(System.Math.Abs(pushed - 4 * (Streams.FastPace - Waters.Foothold)) < 0.4, $"schnelles Wasser schiebt ihn ({pushed:0.0})");
        Assert.True(upstream < 0, $"dagegen watet man auch schleichend an ({upstream:0.0})");
    }

    /// <summary>Landtiere treiben mit wie der Spieler und stehen im ruhigen Wasser fest; was im Wasser lebt, hält die Strömung aus.</summary>
    [Test]
    public static void AnimalsDriftLikeThePlayer()
    {
        double Drift(double drift, bool fast, int deep = 4)
        {
            var w = new River(fast, deep);
            var body = new EntityBody(0.45, 1.3) { Position = new Vec3d(0.5, deep == 1 ? 10.001 : 10.2, 0.5), Drift = drift, Stands = true };
            for (int i = 0; i < 80; i++) body.Step(w, 0, 0, 0, false, 0.05);
            return body.Position.Z - 0.5;
        }
        double sheep = Drift(1, true), calm = Drift(1, false), stands = Drift(1, true, 1), ford = Drift(1, false, 1);
        Assert.True(System.Math.Abs(sheep - 4 * Streams.FastPace) < 0.6 && System.Math.Abs(calm - 4 * Streams.CalmPace) < 0.4, $"es treibt mit: {sheep:0.0} und {calm:0.0} Blöcke in vier Sekunden");
        Assert.True(stands > 2 && stands < sheep && System.Math.Abs(ford) < 0.05, $"am Grund findet es Halt: {stands:0.0} im schnellen, {ford:0.00} im ruhigen Wasser");
        Assert.Equal(0.0, Drift(0, true), "was der Strömung standhält, bleibt");
    }

    /// <summary>Boote treiben mitten im Fluss mit und kommen gegen die Strömung voran; wer am Ufer liegt, bleibt liegen.</summary>
    [Test]
    public static void BoatsDriftAndHoldAtTheBank()
    {
        var w = new River(fast: false);
        foreach (var def in Boats.All)
        {
            if (def.HalfLength > 5.5) continue; // passt nicht quer in diesen Fluss
            BoatBody Launch(double x) => new(def) { Position = new Vec3d(x, 10.88 - def.Draft, 0.5) };
            void Run(BoatBody b, BoatInput input) { for (int i = 0; i < 600; i++) b.Step(w, input, 1 / 60.0); }

            var free = Launch(0.5);
            Run(free, default);
            if (def.HalfWidth < 5) Assert.True(free.Position.Z - 0.5 is var drift && drift > 2.5 && drift < 10 * Streams.CalmPace + 0.2, $"{def.Name}: treibt in zehn Sekunden {free.Position.Z - 0.5:0.0} Blöcke");
            Assert.True(free is { Speed: 0, Slide: 0 }, $"{def.Name}: macht dabei keine eigene Fahrt");

            var moored = Launch(7 - def.HalfWidth - 0.2);
            Run(moored, default);
            Assert.True(System.Math.Abs(moored.Position.Z - 0.5) < 0.05, $"{def.Name}: liegt am Ufer fest ({moored.Position.Z - 0.5:0.00})");

            var against = Launch(0.5);
            Run(against, new BoatInput(1, 0));
            Assert.True(against.Position.Z < -5, $"{def.Name}: kommt gegen die Strömung nur {0.5 - against.Position.Z:0.0} Blöcke weit");
        }
    }

    /// <summary>Ein Wasserrad quer im Fluss dreht mit der Strömung, im ruhigen Fluss mit halber, im schnellen Bach mit voller Kraft.</summary>
    [Test]
    public static void WheelsTurnInTheRiver()
    {
        var hub = new BlockPos(0, 12, 0);
        int Power(IBlockAccess river, int axis, out int sense)
        {
            ushort wheel = Rotors.Make(RotorKind.WaterSmall, axis, 0);
            var w = new Over(river, hub, wheel);
            sense = WaterWheels.Sense(w, hub, Rotors.State(wheel));
            return Rotors.Power(w, hub, wheel);
        }
        int calm = Power(new Deeper(fast: false), 0, out int turn), fast = Power(new Deeper(fast: true), 0, out int same);
        Assert.True(turn != 0 && turn == same, $"es dreht mit dem Strom ({turn}, {same})");
        Assert.True(calm > 0 && fast == 2 * calm, $"ruhig {calm}, schnell {fast} Kraft");
        Power(new Deeper(fast: true), 1, out int across);
        Assert.Equal(0, across, "längs zur Strömung gestellt hat es keine Richtung");
    }

    /// <summary>Wie <see cref="River"/>, der Spiegel liegt bei y = 11 gleich unter der Nabe.</summary>
    private sealed class Deeper(bool fast) : IBlockAccess
    {
        private readonly River _river = new(fast);
        public ushort GetBlock(int x, int y, int z) => _river.GetBlock(x, y - 1, z);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private sealed class Over(IBlockAccess under, BlockPos at, ushort id) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => at == new BlockPos(x, y, z) ? id : under.GetBlock(x, y, z);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Die Fläche im Bild: an gemeinsamen Ecken haben Nachbarfelder dieselbe Strömung, auch wo der Winkel überläuft; zu stehendem Wasser läuft sie aus.</summary>
    [Test]
    public static void TheSurfaceFlowsWithoutSeams()
    {
        var chunk = new Chunk(new ChunkPos(0, 0, 0));
        for (int z = 0; z < S; z++)
        for (int x = 0; x < S; x++)
        {
            chunk.Set(x, 4, z, BlockIds.Stone);
            double a = System.Math.PI + (z - 12) * 0.12; // eine Kurve durch die Stelle, an der der Winkel von π auf −π springt
            chunk.Set(x, 5, z, z > 24 ? BlockIds.Water : Streams.Make(System.Math.Cos(a), System.Math.Sin(a), fast: true));
        }
        var mesh = ChunkMesher.Build(new Single(chunk), chunk.Pos).Liquid;
        var at = new Dictionary<(float, float), (double X, double Z)>();
        int river = 0;
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            if (mesh.Normals[i * 3 + 1] < 0.5f || mesh.Tints[i] < 9) continue;
            river++;
            double turn = (mesh.Tints[i] - ChunkMesher.RiverCode) * System.Math.Tau, pace = mesh.Shades[i] * ChunkMesher.RiverPace;
            Assert.True(pace >= 0 && pace <= Streams.FastPace + 1e-3, $"Tempo {pace:0.00}");
            var key = (mesh.Positions[i * 3], mesh.Positions[i * 3 + 2]);
            var flow = (X: System.Math.Cos(turn) * pace, Z: System.Math.Sin(turn) * pace);
            if (at.TryGetValue(key, out var other))
                Assert.True(System.Math.Abs(other.X - flow.X) + System.Math.Abs(other.Z - flow.Z) < 0.01, $"Ecke {key}: ({flow.X:0.00}, {flow.Z:0.00}) und ({other.X:0.00}, {other.Z:0.00})");
            at[key] = flow;
        }
        Assert.True(river > 3000, $"{river} Ecken mit Strömung");
        Assert.True(at[(16, 26)] is var calm && System.Math.Abs(calm.X) + System.Math.Abs(calm.Z) < 0.01, "im stillen Wasser ist sie ausgelaufen");
        // Kein Feld dreht das Bild einmal im Kreis
        for (int i = 0; i + 3 < mesh.VertexCount; i += 4)
            if (mesh.Normals[i * 3 + 1] > 0.5f && mesh.Tints[i] > 9)
                Assert.True(Enumerable.Range(i, 4).Max(k => mesh.Tints[k]) - Enumerable.Range(i, 4).Min(k => mesh.Shades[k] > 0.01f ? mesh.Tints[k] : 99) < 0.5f, "der Winkel springt im Feld");
    }

    private sealed class Single(Chunk chunk) : IChunkSource
    {
        public Chunk? GetChunk(ChunkPos pos) => pos == chunk.Pos ? chunk : null;
    }
}
