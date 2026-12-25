using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauwerke der Welt und was Spieler bauen, graben und roden, steht im Fernland, auch wenn der Chunk nicht geladen ist.</summary>
public static class FarBuiltTests
{
    private const int S = WorldConstants.ChunkSize, N = FarLand.Side * FarLand.Side;

    private static TerrainGenerator Far(long seed) => new(seed) { MeanTemperature = (_, _) => 9, Distant = true };

    [Test]
    public static void RuinsStandWhereTheWorldBuildsThem()
    {
        var kinds = new HashSet<string>();
        int plans = 0, cells = 0, height = 0, block = 0, missing = 0;
        foreach (var (dx, dz) in new[] { (600, 300), (-1900, 700), (2600, -400) })
        {
            var (gen, far) = (new TerrainGenerator(4711) { MeanTemperature = (_, _) => 9 }, Far(4711));
            int x0 = WorldConstants.WorldCenter + dx, z0 = WorldConstants.WorldCenter + dz;
            foreach (var plan in gen.Structures.PlansIn(x0, z0, x0 + 900, z0 + 900).Take(8))
            {
                kinds.Add(plan.Def.Key);
                plans++;
                var columns = from cz in Enumerable.Range(plan.MinZ >> 5, (plan.MaxZ >> 5) - (plan.MinZ >> 5) + 1)
                              from cx in Enumerable.Range(plan.MinX >> 5, (plan.MaxX >> 5) - (plan.MinX >> 5) + 1) select (X: cx, Z: cz);
                var tiles = new Dictionary<FarKey, FarTile>();
                foreach (var (cx, cz) in columns)
                {
                    var real = far.FarDiffer(Scan(gen, cx, cz)).Where(c => Inside(plan, cx, cz, c.Index)).ToDictionary(c => c.Index);
                    var key = new FarKey(0, cx >> 2, cz >> 2);
                    if (!tiles.TryGetValue(key, out var tile)) tiles[key] = tile = far.FarTileAt(key);
                    foreach (var (index, c) in real)
                    {
                        int i = FarTile.At((cx & 3) * 16 + (index & 15), (cz & 3) * 16 + (index >> 4));
                        cells++;
                        if (System.Math.Abs(tile.Ground[i] + tile.Crown[i] - c.Ground - c.Crown) <= 1) height++;
                        if (tile.Top[i] == c.Top) block++;
                    }
                    missing += far.FarWorksIn(cx, cz).Count(c => Inside(plan, cx, cz, c.Index) && !real.ContainsKey(c.Index));
                }
            }
        }
        Assert.True(plans >= 12 && kinds.Count >= 5 && cells > 500, $"genug Bauwerke verglichen: {plans} aus {kinds.Count} Arten, {cells} Zellen");
        Assert.True(height >= 0.95 * cells, $"Höhe wie in der Welt: {height} von {cells} Zellen");
        Assert.True(block >= 0.95 * cells, $"oberster Block wie in der Welt: {block} von {cells} Zellen");
        Assert.True(missing <= 0.03 * cells, $"nichts, was es in der Welt nicht gibt: {missing} Zellen zu viel");
    }

    private static bool Inside(StructurePlan plan, int cx, int cz, byte index) =>
        cx * S + (index & 15) * 2 is var x && cz * S + (index >> 4) * 2 is var z && x >= plan.MinX && x < plan.MaxX && z >= plan.MinZ && z < plan.MaxZ;

    private static FarScan Scan(TerrainGenerator gen, int cx, int cz) =>
        FarScan.Read(cx, cz, [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos(cx, y, cz)))]);

    [Test]
    public static void UntouchedLandIsNotTakenForBuilt()
    {
        // Lichter Wald, Laubwald mit Lichtungen, Meer mit Riffen in der Kälte, geschlossener Wald an Felskanten (acht von zehn Zellen unter Kronen, darum mehr)
        var cliffs = FarTruthTests.Cliffs;
        foreach (var (seed, mean, dx, dz, most) in new[] { (99L, 4.0, -200, 60, 0.03), (4711L, 9.0, 30, 30, 0.09), (12L, -7.0, 90, -40, 0.03), (cliffs.Seed, cliffs.Mean, cliffs.X >> 5, cliffs.Z >> 5, 0.12) })
        {
            var (gen, far) = (new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean }, new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, Distant = true });
            int cx0 = (WorldConstants.WorldCenter >> 5) + dx, cz0 = (WorldConstants.WorldCenter >> 5) + dz, cells = 0;
            for (int i = 0; i < 36; i++) cells += far.FarDiffer(Scan(gen, cx0 + i % 6, cz0 + i / 6)).Length;
            Assert.True(cells < most * 36 * 256, $"Welt {seed}: In unberührtem Land weicht kaum eine Zelle ab, {cells} von {36 * 256}");
        }
    }

    [Test]
    public static void WhoBuildsBelowACliffSeesNoWallOfLeaves()
    {
        var (seed, dx, dz, mean) = FarTruthTests.Cliffs;
        var (gen, far) = (new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean }, new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, Distant = true });
        int cx0 = (WorldConstants.WorldCenter >> 5) + (dx >> 5), cz0 = (WorldConstants.WorldCenter >> 5) + (dz >> 5), paved = 0, found = 0, green = 0;
        for (int k = 0; k < 64; k++)
        {
            int cx = cx0 + k % 8, cz = cz0 + k / 8;
            Chunk[] stack = [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos(cx, y, cz)))];
            var mine = new HashSet<byte>();
            for (int i = 0; i < 256; i++) // jede Zelle, über der ringsum hoch oben Laub hängt, bekommt einen Boden aus Brettern
            {
                int[] four = [.. new[] { 0, 1, S, S + 1 }.Select(d => (i >> 4) * 2 * S + (i & 15) * 2 + d)];
                if (!four.All(c => FarTruthTests.UnderLeaves(stack, c).Air >= 20)) continue;
                foreach (int c in four)
                {
                    int y = FarTruthTests.UnderLeaves(stack, c).Ground;
                    stack[y >> 5].Set(c & 31, y & 31, c >> 5, BlockIds.Planks);
                }
                mine.Add((byte)i);
            }
            if (mine.Count == 0) continue;
            paved += mine.Count;
            var cells = far.FarDiffer(FarScan.Read(cx, cz, stack)).Where(c => mine.Contains(c.Index)).ToList();
            found += cells.Count(c => c.Top == BlockIds.Planks);
            green += cells.Count(c => c.Crown > 20);
        }
        Assert.True(paved >= 12 && found == paved, $"Der neue Boden ist in jeder Zelle vermerkt, {found} von {paved}");
        Assert.True(green <= 0.1 * paved, $"Darüber steht keine Wand aus Laub, {green} von {paved} Zellen sind bis zur Krone oben grün");
    }

    [Test]
    public static void FelledWoodsAreGoneInTheDistance()
    {
        var (gen, far) = (new TerrainGenerator(4711) { MeanTemperature = (_, _) => 9 }, Far(4711));
        int cx = (WorldConstants.WorldCenter >> 5) + 32, cz = (WorldConstants.WorldCenter >> 5) + 32;
        var built = new FarBuilt();
        for (int i = 0; i < 4; i++) // ein Kahlschlag von 64 × 64 Blöcken
        {
            Chunk[] stack = [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos(cx + (i & 1), y, cz + (i >> 1))))];
            foreach (var chunk in stack)
                for (int k = 0; k < S * S * S; k++)
                    if (chunk.Get(k & 31, k >> 10, k >> 5 & 31) is var id && (Trees.IsLeaves(id) || Trees.IsLog(id))) chunk.Set(k & 31, k >> 10, k >> 5 & 31, BlockIds.Air);
            built.Put(cx + (i & 1), cz + (i >> 1), far.FarDiffer(FarScan.Read(cx + (i & 1), cz + (i >> 1), stack)), [], []);
        }
        for (byte level = 0; level <= 3; level++)
        {
            var key = new FarKey(level, cx * S / FarLand.SpanOf(level), cz * S / FarLand.SpanOf(level));
            FarTile before = far.FarTileAt(key), after = far.FarTileAt(key, built);
            int had = 0, has = 0;
            for (int z = 0; z < FarLand.Cells; z++)
            for (int x = 0; x < FarLand.Cells; x++)
            {
                if (key.MinX + x * key.Cell is var wx && key.MinZ + z * key.Cell is var wz && (wx < cx * S || wz < cz * S || wx >= (cx + 2) * S || wz >= (cz + 2) * S)) continue;
                if (before.Crown[FarTile.At(x, z)] > 0) had++;
                if (after.Crown[FarTile.At(x, z)] > 0) has++;
            }
            Assert.True(had * key.Cell * key.Cell > 0.5 * 64 * 64, $"Stufe {level}: vorher stand dort Wald ({had} Zellen)");
            Assert.True(has <= 0.04 * had, $"Stufe {level}: jetzt nicht mehr, {has} von {had} Zellen haben noch Kronen");
        }
    }

    [Test]
    public static void ACellShowsWhatStandsOut()
    {
        static BuiltCell? Seen(int level, params BuiltCell[] cells)
        {
            var b = new FarBuckets(level);
            b.Add(0, 0, cells);
            return b.Shown((0, 0));
        }
        static BuiltCell Cell(int x, int z, byte ground, ushort top, byte crown = 0) => new((byte)(z * 16 + x), ground, 100, 0, crown, top, BlockIds.Planks, crown > 0 ? BlockIds.Leaves : (ushort)0);
        BuiltCell[] House(int at, int wide) => [.. from z in Enumerable.Range(at, wide) from x in Enumerable.Range(at, wide) select Cell(x, z, 106, BlockIds.BirchPlanks)];

        Assert.True(Seen(0, Cell(0, 0, 101, BlockIds.Planks)) is { Ground: 101, Top: BlockIds.Planks }, "in der feinsten Stufe zählt jede Zelle");
        Assert.True(Seen(2, House(0, 3)) is { Ground: 106, Top: BlockIds.BirchPlanks, Flank: BlockIds.Planks }, "ein Haus füllt gut die halbe Zelle von 8 Blöcken");
        Assert.True(Seen(2, House(3, 1)) is null, "ein Schornstein ragt nicht hoch genug auf");
        Assert.True(Seen(2, Cell(1, 1, 150, BlockIds.MudBrick)) is { Ground: 150 }, "ein Turm von 50 Blöcken schon");
        Assert.True(Seen(4, Cell(1, 1, 150, BlockIds.MudBrick)) is null, "in Zellen von 32 Blöcken auch der nicht mehr");
        BuiltCell[] cleared = [.. Enumerable.Range(0, 16).Select(i => Cell(i & 3, i >> 2, 100, BlockIds.Dirt))];
        Assert.True(Seen(2, cleared) is { Ground: 100, Top: BlockIds.Dirt, Crown: 0 }, "eine Rodung sieht man");
        Assert.True(Seen(2, cleared[..7]) is null, "eine halbe noch nicht");
        BuiltCell[] planted = [.. Enumerable.Range(0, 16).Select(i => Cell(i & 3, i >> 2, 100, BlockIds.Dirt, (byte)(i < 9 ? 8 : 0)))];
        Assert.True(Seen(2, planted) is { Crown: 8, Leaves: BlockIds.Leaves }, "gepflanzter Wald hat Kronen");
    }

    [Test]
    public static void ExactlyTheTilesThatChangeGoStale()
    {
        var far = Far(4711);
        var built = new FarBuilt();
        // Eine Chunk-Säule in der Ecke von Kacheln, damit auch die Ränder der Nachbarn zählen
        int cx = (WorldConstants.WorldCenter >> 5) + 256, cz = (WorldConstants.WorldCenter >> 5) + 128;
        var around = new List<FarKey>();
        for (byte level = 0; level < FarLand.Levels; level++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++) around.Add(new FarKey(level, cx * S / FarLand.SpanOf(level) + dx, cz * S / FarLand.SpanOf(level) + dz));
        var before = All();
        var land = before[around.FindIndex(k => k == new FarKey(0, cx >> 2, cz >> 2))];
        BuiltCell On(int x, int z, int up, ushort top) => new((byte)(z * 16 + x), (byte)(land.Ground[FarTile.At(x, z)] + up), land.Ground[FarTile.At(x, z)], 0, 0, top, top, 0);
        BuiltCell[][] steps =
        [
            [On(0, 0, 40, BlockIds.MudBrick)], // ein Turm in der Ecke
            [.. from z in Enumerable.Range(5, 6) from x in Enumerable.Range(5, 6) select On(x, z, 7, BlockIds.Planks)], // stattdessen ein Haus mitten darin
            [.. from z in Enumerable.Range(0, 16) from x in Enumerable.Range(0, 16) select On(x, z, 12, BlockIds.MudBrick)], // alles zugebaut
            [.. from z in Enumerable.Range(0, 16) from x in Enumerable.Range(0, 16) select On(x, z, x == 3 ? 13 : 12, BlockIds.MudBrick)], // eine Reihe höher
            [],
        ];
        for (int s = 0; s < steps.Length; s++)
        {
            var stale = new HashSet<FarKey>();
            built.Put(cx, cz, steps[s], [], stale);
            var after = All();
            var changed = around.Where((_, i) => !Same(before[i], after[i])).ToHashSet();
            Assert.True(stale.SetEquals(changed), $"Schritt {s + 1}: veraltet {string.Join(", ", stale)}, anders sehen aus {string.Join(", ", changed)}");
            Assert.True(changed.Count > 0, $"Schritt {s + 1} ändert etwas");
            before = after;
            stale.Clear();
            built.Put(cx, cz, [.. steps[s]], [], stale);
            Assert.Equal(0, stale.Count, "dasselbe noch einmal ändert nichts");
        }

        FarTile[] All()
        {
            var tiles = new FarTile[around.Count];
            Parallel.For(0, tiles.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => tiles[i] = far.FarTileAt(around[i], built));
            return tiles;
        }
    }

    private static bool Same(FarTile a, FarTile b) =>
        a.Ground.SequenceEqual(b.Ground) && a.Water.SequenceEqual(b.Water) && a.Crown.SequenceEqual(b.Crown) && a.Top.SequenceEqual(b.Top) && a.Flank.SequenceEqual(b.Flank)
        && a.Leaves.SequenceEqual(b.Leaves) && a.Frost.SequenceEqual(b.Frost) && a.Temperature.SequenceEqual(b.Temperature);

    [Test]
    public static void ATowerIsSeenFromAfarAndStaysAfterARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos foot, field;
            FarKey key, other;
            using (var server = Open(dir))
            using (var a = Join(server))
            {
                var feet = a.StartPosition.ToBlockPos();
                foot = Ground(server, feet.X + 420, feet.Z + 420);
                field = Ground(server, feet.X - 420, feet.Z + 420);
                (key, other) = (KeyAt(foot), KeyAt(field));
                int was = Height(Fetch(a, key, _ => true), foot);
                Fetch(a, other, _ => true);
                Drain(a);
                var stale = new HashSet<FarKey>();
                // Unter der Erde ändert sich in der Ferne nichts. Beim ersten Blick auf die Säule dürfen ungenaue Zellen besser werden, darum zählt der zweite Stollen
                Dig(20);
                server.BuildForTest(Tower(foot, 3));
                Assert.Eventually(() => { while (a.FarStale.TryDequeue(out var k)) stale.Add(k); return stale.Contains(key); }, () => a.Poll(_ => { }), "auch ein kleiner Turm macht seine Kachel ungültig");
                stale.Clear();
                Dig(30);
                void Dig(int at) => server.BuildForTest(from y in Enumerable.Range(at, 6) from x in Enumerable.Range(0, 8) select (field with { X = field.X + x, Y = y }, BlockIds.Air));
                server.BuildForTest(Tower(foot, 30));
                Assert.Eventually(() => { while (a.FarStale.TryDequeue(out var k)) stale.Add(k); return stale.Contains(key); }, () => a.Poll(_ => { }), "der Turm macht seine Kachel ungültig");
                Assert.True(stale.All(k => k.Away(foot.X, foot.Z) <= k.Cell), $"nur Kacheln am Turm: {string.Join(", ", stale)}");
                var tile = Fetch(a, key, t => Height(t, foot) > was + 20);
                Assert.True(System.Math.Abs(Height(tile, foot) - foot.Y - 30) <= 1, $"der Turm ist so hoch, wie er gebaut ist: {Height(tile, foot) - foot.Y}");
                Assert.Equal(BlockIds.MudBrick, tile.Top[Cell(tile, foot)], "und aus demselben Stein");
            }
            Assert.True(Directory.Exists(Path.Combine(dir, "far")), "im Spielstand gibt es Fernland-Dateien");
            using (var server = Open(dir))
            using (var a = Join(server))
                Assert.True(Height(Fetch(a, key, _ => true), foot) >= foot.Y + 29, "nach dem Neustart steht er sofort da, ohne dass jemand dort war");

            // Ein Spielstand aus der Zeit vor dem Fernland: kein Ordner. Er läuft, und wer vorbeikommt, bringt den Turm zurück
            Directory.Delete(Path.Combine(dir, "far"), recursive: true);
            using (var server = Open(dir))
            using (var a = Join(server))
            {
                Assert.True(Height(Fetch(a, key, _ => true), foot) < foot.Y + 5, "von einem nie angesehenen Turm weiß die Ferne nichts");
                a.SendChat($"/tp {foot.X + 6} {foot.Y + 12} {foot.Z + 6}");
                Fetch(a, key, t => Height(t, foot) >= foot.Y + 29);
            }
            foreach (string file in Directory.GetFiles(Path.Combine(dir, "far"))) File.WriteAllBytes(file, [1, 2, 3]);
            using (var server = Open(dir))
            using (var a = Join(server)) Fetch(a, key, _ => true);
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    [Test]
    public static void NoTileComesWithTheNewStandAndTheOldLand()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = Open(dir);
            server.FarBundle = 2;
            server.FarLookForTest = () => Thread.Sleep(250); // länger als eine Kachel braucht: Wer zu früh nachfragt, bekäme sicher das alte Land
            using var a = Join(server);
            var feet = a.StartPosition.ToBlockPos();
            var foot = Ground(server, feet.X + 300, feet.Z);
            var key = KeyAt(foot);
            Fetch(a, key, _ => true);
            // Sobald eine Kachel veraltet ist, fragt der Spieler sie sofort neu an. Käme dann eine mit altem Inhalt und neuem Stand, bliebe sie für immer
            for (int storey = 1; storey <= 8; storey++)
            {
                int top = foot.Y + storey * 3;
                server.BuildForTest(Tower(foot with { Y = top - 3 }, 3));
                Fetch(a, key, t => Height(t, foot) >= top, onlyWhenStale: true);
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    private static GameServer Open(string dir)
    {
        var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false, FarDistance = 2048, Admins = ["Anna"] });
        server.Start();
        return server;
    }

    private static GameClient Join(GameServer server) => GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));

    private static BlockPos Ground(GameServer server, int x, int z) => new(x, SeasonIceTests.Land(server).SurfaceHeight(x, z), z);

    /// <summary>Ein Turm von 4 × 4 Blöcken auf diesem Boden.</summary>
    private static IEnumerable<(BlockPos, ushort)> Tower(BlockPos foot, int height) =>
        from y in Enumerable.Range(1, height) from z in Enumerable.Range(0, 4) from x in Enumerable.Range(0, 4)
        select (new BlockPos((foot.X & -2) + x, foot.Y + y, (foot.Z & -2) + z), BlockIds.MudBrick);

    private static FarKey KeyAt(BlockPos pos) => new(0, pos.X >> 7, pos.Z >> 7);

    private static int Cell(FarTile tile, BlockPos pos) => FarTile.At((pos.X - tile.Key.MinX) / tile.Key.Cell, (pos.Z - tile.Key.MinZ) / tile.Key.Cell);

    private static int Height(FarTile tile, BlockPos pos) => tile.Ground[Cell(tile, pos)];

    private static void Drain(GameClient a)
    {
        a.Poll(_ => { });
        a.FarStale.Clear();
        a.FarArrived.Clear();
    }

    /// <summary>Wartet auf diese Kachel in diesem Zustand und fragt sie neu an, sooft der Server sie für veraltet erklärt (oder gleich am Anfang).</summary>
    private static FarTile Fetch(GameClient a, FarKey key, Func<FarTile, bool> right, bool onlyWhenStale = false)
    {
        FarTile? have = null;
        bool want = !onlyWhenStale;
        Assert.Eventually(() =>
        {
            while (a.FarArrived.TryDequeue(out var tile))
                if (tile.Key == key) (have, want) = (tile, false);
            while (a.FarStale.TryDequeue(out var k)) want |= k == key;
            a.WishFarLand(want ? [key] : []);
            return !want && have is not null && right(have);
        }, () => a.Poll(_ => { }), $"{key} kommt, wie sie sein soll", timeoutMs: 30000);
        return have!;
    }
}
