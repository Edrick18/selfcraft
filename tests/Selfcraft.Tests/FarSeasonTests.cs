using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schnee, Firn und Eis liegen in der Ferne an denselben Stellen und Tagen wie in den Chunks des Servers.</summary>
public static class FarSeasonTests
{
    private const int January = 0, April = 3, July = 6, October = 9;
    private const int N = FarLand.Side * FarLand.Side;

    [Test]
    public static void SnowAndIceLieWhereTheServerPutsThem()
    {
        foreach (var climate in new[] { StartingClimate.Cool, StartingClimate.Icy }) Compare(climate, seasons: true, July, October, January, April);
        Compare(StartingClimate.Icy, seasons: false, April);
    }

    /// <summary>Vergleicht drei Kacheln mit fertigen Chunks: eine mit viel Land, das im Lauf des Jahres weiß wird und taut, eine mit viel Wasser, das friert, und eine gröbere.</summary>
    private static void Compare(StartingClimate climate, bool seasons, params int[] months)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = SeasonIceTests.Open(dir, climate, seasons);
            var land = SeasonIceTests.Land(server, distant: true);
            var keys = Find(server, land, seasons);
            keys.Add(keys[0].Parent);
            foreach (int month in months)
            {
                SeasonIceTests.GoTo(server, month);
                foreach (var key in month is January or July ? keys : keys[..2])
                {
                    var tile = land.FarTileAt(key);
                    var top = new ushort[N];
                    FarSeasons.Today(tile, Today(server, seasons), top);
                    string text = $"{climate}, {(seasons ? "" : "ohne Jahreszeiten, ")}Monat {month + 1}, Stufe {key.Level} bei {key.X}, {key.Z}";
                    var real = Real(server, key);
                    int cells = 0, right = 0, farWhite = 0;
                    double realWhite = 0;
                    var wrong = new Dictionary<(ushort Land, ushort Far, ushort Real), int>();
                    for (int cz = 0; cz < FarLand.Cells; cz++)
                    for (int cx = 0; cx < FarLand.Cells; cx++)
                    {
                        int i = FarTile.At(cx, cz);
                        bool water = tile.Water[i] > 0;
                        // Laub trägt keinen Schnee; ein Felsbogen, eine Brücke oder ein Dach wird mit dem Chunk verglichen wie der Boden
                        if (tile.Crown[i] > 0 && !water && !FarTile.IsSolid(tile.Leaves[i])) { Assert.Equal(tile.Leaves[i], top[i], $"{text}: Unter der Krone zählt das Laub"); continue; }
                        var mine = (from k in Enumerable.Range(0, key.Cell * key.Cell) select real[(cz * key.Cell + k / key.Cell) * key.Span + cx * key.Cell + k % key.Cell]).Where(r => r.Water == water).ToList();
                        if (mine.Count == 0) continue;
                        cells++;
                        if (mine.Any(r => Kind(r.Top) == Kind(top[i]))) right++;
                        else wrong[(tile.Top[i], top[i], mine[0].Top)] = wrong.GetValueOrDefault((tile.Top[i], top[i], mine[0].Top)) + 1;
                        if (Kind(top[i]) != 0) farWhite++;
                        realWhite += mine.Count(r => Kind(r.Top) != 0) / (double)mine.Count;
                    }
                    Assert.True(right >= 0.95 * cells, $"{text}: Schnee, Firn, Eis oder nichts davon wie im Chunk, {right} von {cells} Zellen, am häufigsten daneben: {string.Join("; ", wrong.OrderByDescending(w => w.Value).Take(4).Select(w => $"{w.Value}-mal {Name(w.Key.Far)} statt {Name(w.Key.Real)} auf {Name(w.Key.Land)}"))}");
                    Assert.True(System.Math.Abs(farWhite - realWhite) <= 0.02 * cells, $"{text}: Anteil Weiß {farWhite} statt {realWhite:0} von {cells} Zellen");
                }
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    private static SeasonFrost? Today(GameServer server, bool seasons) => seasons ? SeasonFrost.Of((int)server.TotalDays, 108, server.Info.Settings.HarshWinters) : null;

    private static string Name(ushort id) => id == 0 ? "offen" : BlockRegistry.Get(id).Key;

    /// <summary>0 aufgetaut oder offen, 1 Schneeschicht, 2 Firn, 3 blankes, 4 verschneites Eis.</summary>
    private static int Kind(ushort id) => id switch { BlockIds.SnowLayer => 1, BlockIds.Firn => 2, BlockIds.Ice => 3, BlockIds.SnowyIce => 4, _ => 0 };

    /// <summary>Kacheln um den Start, in denen sich zwischen Sommer und Winter viel ändert (ohne Jahreszeiten: in denen ein guter Teil weiß ist).</summary>
    private static List<FarKey> Find(GameServer server, TerrainGenerator far, bool seasons)
    {
        var land = new List<FarKey>();
        var lakes = new List<FarKey>();
        ushort[] cold = new ushort[N], warm = new ushort[N];
        var at = new FarKey(0, server.Info.SpawnX / 128, server.Info.SpawnZ / 128);
        for (int r = 1; r < 40 && (land.Count == 0 || lakes.Count == 0); r++)
        for (int k = 0; k < 8 * r; k++)
        {
            int side = k / (2 * r), along = k % (2 * r) - r;
            var (dx, dz) = side switch { 0 => (along, -r), 1 => (r, along), 2 => (-along, r), _ => (-r, -along) };
            var key = at with { X = at.X + dx * 5, Z = at.Z + dz * 5 };
            var tile = far.FarTileAt(key);
            if (tile.Top.Any(b => BlockRegistry.Get(b).Key.StartsWith("aged_", StringComparison.Ordinal))) continue; // eine Ruine: auf Gebautem liegt von nahem nur gefallener Schnee, und in dieser Prüfung schneit es nicht
            FarSeasons.Today(tile, seasons ? new SeasonFrost(-1, server.Info.Settings.HarshWinters) : null, cold);
            if (seasons) FarSeasons.Today(tile, new SeasonFrost(1, server.Info.Settings.HarshWinters), warm);
            else (warm, _) = (new ushort[N], 0);
            int White(bool water) => Enumerable.Range(0, N).Count(i => (tile.Crown[i] == 0 || water) && tile.Water[i] > 0 == water && Kind(cold[i]) != Kind(warm[i]));
            if (land.Count == 0 && White(false) is > N / 4 and < N * 3 / 4) land.Add(key);
            else if (lakes.Count == 0 && White(true) > N / 4) lakes.Add(key);
            if (land.Count > 0 && lakes.Count > 0) break;
        }
        Assert.True(land.Count > 0 && lakes.Count > 0, "Land und Wasser gefunden, die sich im Lauf des Jahres ändern");
        return [.. land, .. lakes];
    }

    /// <summary>Was in den Chunks heute je Säule oben liegt, Bäume und Pflanzen nicht mitgezählt.</summary>
    private static (bool Water, ushort Top)[] Real(GameServer server, FarKey key)
    {
        var real = new (bool, ushort)[key.Span * key.Span];
        int side = key.Span / 32;
        Parallel.For(0, side * side, new ParallelOptions { MaxDegreeOfParallelism = 16 }, k => // warten fast nur auf den Takt des Servers
        {
            int cx = k % side, cz = k / side;
            var stack = Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => server.ChunkForTest(new ChunkPos((key.MinX >> 5) + cx, y, (key.MinZ >> 5) + cz)).Chunk).ToArray();
            for (int i = 0; i < 1024; i++)
            {
                ushort id = 0;
                for (int y = WorldConstants.WorldHeight - 1; y >= 0; y--)
                {
                    id = stack[y >> 5].Get(i & 31, y & 31, i >> 5);
                    if (id == BlockIds.SnowLayer || BlockRegistry.IsLiquid(id) || BlockRegistry.IsSolid(id) && !Trees.IsLeaves(id) && !Trees.IsLog(id)) break;
                }
                real[(cz * 32 + (i >> 5)) * key.Span + cx * 32 + (i & 31)] = (BlockRegistry.IsLiquid(id) || BlockIds.IsIce(id), id);
            }
        });
        return real;
    }

    [Test]
    public static void EveryLevelIsAsWhiteAsTheNext()
    {
        const int span = 2048;
        foreach (double mean in new[] { 1.0, -9 })
        {
            var far = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean, Distant = true };
            int at = WorldConstants.WorldCenter + 3000 & -span;
            foreach (double wave in new[] { -1.0, 0, 1 })
            {
                double finer = -1;
                for (byte level = 1; level <= 4; level++)
                {
                    int tiles = span / FarLand.SpanOf(level), white = 0, cells = 0;
                    Parallel.For(0, tiles * tiles, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
                    {
                        var top = new ushort[N];
                        FarSeasons.Today(far.FarTileAt(new FarKey(level, at / FarLand.SpanOf(level) + k % tiles, at / FarLand.SpanOf(level) + k / tiles)), new SeasonFrost(wave, true), top);
                        Interlocked.Add(ref white, top.Count(id => Kind(id) != 0));
                        Interlocked.Add(ref cells, N);
                    });
                    double share = white / (double)cells;
                    if (finer >= 0) Assert.True(System.Math.Abs(share - finer) < 0.03, $"{mean} °C, Stand {wave}, Stufe {level}: {100 * share:0.0} % weiß wie eine Stufe feiner ({100 * finer:0.0} %)");
                    finer = share;
                }
            }
        }
    }
}
