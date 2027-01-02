using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Eis und Firn frieren und tauen mit den Jahreszeiten: allein aus Ort und Datum, ohne Bauten anzutasten und ohne etwas zu speichern.</summary>
public static class SeasonIceTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel;
    private const int January = 0, April = 3, July = 6;

    internal static GameServer Open(string dir, StartingClimate climate, bool seasons = true)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false, Settings = new WorldSettings { StartingClimate = climate, Seasons = seasons },
        });
        server.Start();
        return server;
    }

    /// <summary>Dieselbe Welterzeugung wie auf dem Server.</summary>
    internal static TerrainGenerator Land(GameServer server, bool distant = false) => new(server.Info.Seed)
    {
        MeanTemperature = server.Climate.MeanTemperature, Options = WorldGenOptions.From(server.Info.Settings), Start = (server.Info.SpawnX, server.Info.SpawnZ), Distant = distant,
    };

    /// <summary>Zeitsprung in die Mitte des nächsten <paramref name="month"/> und warten, bis alles nachgeholt ist.</summary>
    internal static void GoTo(GameServer server, int month, Action? pump = null)
    {
        const double year = 12 * 9;
        double target = month * 9 + 4.5;
        while (target <= server.TotalDays) target += year;
        Pass(server, target - server.TotalDays, pump);
    }

    private static void Pass(GameServer server, double days, Action? pump = null)
    {
        server.PassDaysForTest(days);
        Assert.Eventually(() => server.PendingSeasonChunks == 0, pump ?? (() => { }), "alle Chunks haben den Stand des Tages", timeoutMs: 60000);
    }

    /// <summary>Der nächste Chunk um den Startpunkt, dessen Stellen passen; <paramref name="cy"/> ist seine Höhe.</summary>
    private static ChunkPos Find(GameServer server, int cy, int from, Func<Chunk, SeasonSpot[], bool> fits, Func<Ground, bool>? middle = null)
    {
        var land = Land(server);
        int sx = server.Info.SpawnX >> 5, sz = server.Info.SpawnZ >> 5;
        for (int r = from; r < from + 60; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx += System.Math.Abs(dz) == r ? 1 : 2 * r)
        {
            var pos = new ChunkPos(sx + dx, cy, sz + dz);
            if (middle is not null && !middle(land.GroundAt(pos.X * S + 16, pos.Z * S + 16))) continue;
            var chunk = land.Generate(pos);
            if (land.SeasonSpotsOf(chunk, fresh: true) is { } season && fits(chunk, season.Spots)) return pos;
        }
        throw new Exception("keinen passenden Chunk gefunden");
    }

    /// <summary>Ein Chunk mitten im Wasser, mit dem Spiegel auf Meereshöhe.</summary>
    private static ChunkPos FindLake(GameServer server, int from = 2, int least = 960, Func<Chunk, SeasonSpot[], bool>? also = null) =>
        Find(server, Sea >> 5, from, (chunk, spots) => spots.Count(p => p.Kind == SeasonKind.Ice && p.Y == Sea) >= least && (also is null || also(chunk, spots)), g => g.Flooded);

    private static ushort At(Chunk chunk, SeasonSpot spot, int up = 0) => chunk.Get(spot.X, spot.Y + up - chunk.Pos.Origin.Y, spot.Z);

    private static int Iced(Chunk chunk) => chunk.Season!.Spots.Count(p => p.Kind == SeasonKind.Ice && BlockIds.IsIce(At(chunk, p)));

    /// <summary>Unterschiede zweier Chunks; mit <paramref name="except"/> nur außerhalb dieser Stellen.</summary>
    private static int Differences(Chunk a, Chunk b, HashSet<(int, int, int)>? except = null)
    {
        int n = 0;
        for (int y = 0; y < S; y++)
        for (int z = 0; z < S; z++)
        for (int x = 0; x < S; x++)
            if (a.Get(x, y, z) != b.Get(x, y, z) && except?.Contains((x, y, z)) != true) n++;
        return n;
    }

    private static HashSet<(int, int, int)> Cells(Chunk chunk) => chunk.Season!.Spots.Select(p => ((int)p.X, p.Y - chunk.Pos.Origin.Y, (int)p.Z)).ToHashSet();

    private static void InWorlds(int count, Action<string[]> test)
    {
        var dirs = Enumerable.Range(0, count).Select(_ => MechanicsTests.TempDir()).ToArray();
        try { test(dirs); }
        finally
        {
            foreach (string dir in dirs)
                try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static GameClient Visit(GameServer server, ChunkPos chunk, Action<GameClient> pump)
    {
        var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        var o = chunk.Origin;
        a.SendChat($"/tp {o.X + 16} {Sea + 2} {o.Z + 16}");
        Assert.Eventually(() => a.World.HasChunk(chunk), () => pump(a), "Chunk beim Spieler", timeoutMs: 60000);
        return a;
    }

    [Test]
    public static void FrostFollowsTheYear()
    {
        static SeasonFrost In(int month, bool harsh = true) => SeasonFrost.Of(month * 9 + 4, 108, harsh);
        foreach (double mean in new[] { 10.0, 2, -6, -10, -14, -22 })
        {
            Assert.True(In(January).Air(mean) < In(April).Air(mean) && In(April).Air(mean) < In(July).Air(mean), $"Januar kälter als April kälter als Juli ({mean})");
            Assert.Equal(mean, In(January).Firn(mean), $"im Winter liegt der Firn wie in der Welterzeugung ({mean})");
            double rise = TerrainGenerator.SnowLine(In(July).Firn(mean)) - TerrainGenerator.SnowLine(mean);
            Assert.True(mean < -20 ? rise == 0 : rise is > 8 and < 22, $"die Schneegrenze steigt im Sommer um zehn bis zwanzig Blöcke, im ewigen Eis nicht ({mean}: {rise:0.0})");
        }
        Assert.True(In(January, harsh: false).Air(2) > In(January).Air(2) + 3, "milde Winter sind wärmer");
        Assert.Equal(SeasonFrost.Of(17, 108, true), SeasonFrost.Of(17 + 108, 108, true), "jedes Jahr gleich");
        double lag = Enumerable.Range(0, 108).MinBy(d => SeasonFrost.Of(d, 108, true).Wave);
        Assert.True(lag is >= 7 and <= 10, $"am kältesten ist es für das Eis Ende Januar (Tag {lag})");
    }

    [Test]
    public static void LakesFreezeInWinterAndOpenInSummer() => InWorlds(2, dirs =>
    {
        ChunkPos lake;
        var seen = new Dictionary<int, Chunk>();
        using (var server = Open(dirs[0], StartingClimate.Cool))
        {
            // Pflanzen auf dem Wasser, und die Gegend so kühl, dass dort im April noch etwas treibt (ob es das tut, prüft die Schleife)
            var april = SeasonFrost.Of(April * 9 + 4, 108, true);
            lake = FindLake(server, also: (c, spots) => spots.Any(p => april.Ice(p.Mean, p.Y) < p.Cold)
                && Enumerable.Range(0, S * S).Any(i => BlockRegistry.Get(c.Get(i % S, Sea + 1 - c.Pos.Origin.Y, i / S)).Material == BlockMaterial.Plant));
            using var a = Visit(server, lake with { X = lake.X + 1 }, c => c.Poll(_ => { }));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.World.HasChunk(lake), Pump, "See beim Spieler", timeoutMs: 60000);
            foreach (int month in new[] { July, January, April, July, January })
            {
                GoTo(server, month, Pump);
                var (chunk, saved) = server.ChunkForTest(lake);
                Assert.True(!saved, "die Jahreszeit allein macht den Chunk nicht zum veränderten Chunk");
                int spots = chunk.Season!.Spots.Length, iced = Iced(chunk);
                Assert.True(month == January ? iced > spots * 0.99 : month == July ? iced == 0 : iced > 0 && iced < spots * 0.7,
                    $"Monat {month + 1}: im Winter zu, im Sommer offen, im April Schollen ({iced} von {spots})");
                Assert.Eventually(() => Differences(a.World.GetChunk(lake)!, chunk) == 0, Pump, "der Spieler sieht dasselbe");
                if (seen.TryGetValue(month, out var before)) Assert.Equal(0, Differences(before, chunk), "jedes Jahr derselbe Stand");
                seen[month] = chunk;
            }
            Assert.Equal(0, Differences(seen[July], seen[January], Cells(seen[July])), "Seerosen, Schilf und Ufer bleiben, wie sie sind");
        }
        Assert.True(new WorldStorage(dirs[0]).LoadChunk(lake) is null, "nichts davon steht im Spielstand");

        // Nach dem Neuladen und in einer frischen Welt, die gleich in den April springt, kommt derselbe Stand heraus
        foreach (string dir in dirs)
        {
            using var server = Open(dir, StartingClimate.Cool);
            GoTo(server, April);
            Assert.Equal(0, Differences(seen[April], server.ChunkForTest(lake).Chunk), "beim Laden derselbe Stand wie nach einem durchlebten Winter");
        }
    });

    [Test]
    public static void FarChunksFollowTheSameRule() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Cool);
        GoTo(server, April);
        var frost = server.Climate.FrostOn((int)server.TotalDays, new GameCalendar(48, 9));
        var first = FindLake(server, from: 40);
        int ice = 0;
        foreach (var pos in new[] { first, first with { X = first.X + 1 }, first with { Z = first.Z + 1 } })
        {
            var chunk = server.ChunkForTest(pos).Chunk;
            foreach (var p in chunk.Season?.Spots.Where(p => p.Kind == SeasonKind.Ice) ?? [])
            {
                if (Chiseled.Is(At(chunk, p))) continue; // ein Wrack steckt im Eis: das Holz bleibt stehen
                bool frozen = frost.Ice(p.Mean, p.Y) < p.Cold;
                Assert.Equal(frozen, BlockIds.IsIce(At(chunk, p)), $"weit weg gilt dieselbe Regel, Säule für Säule ({pos}, {p.X}, {p.Z}: {BlockRegistry.Get(At(chunk, p)).Name})");
                if (frozen) ice++;
            }
        }
        Assert.True(ice > 0, "im April treiben noch Schollen");
    });

    [Test]
    public static void EternalIceStays() => InWorlds(1, dirs =>
    {
        // Bei −22 °C im Jahresmittel bleibt das Wasser auch im Juli fast ganz zu
        var land = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -22 };
        var july = SeasonFrost.Of(July * 9 + 4, 108, harshWinters: true);
        int spots = 0, frozen = 0, firn = 0, gone = 0;
        for (int i = 0; i < 120; i++) // Wasser liegt nur in wenigen dieser Chunks
        {
            var chunk = land.Generate(new ChunkPos((WorldConstants.WorldCenter >> 5) + i * 37 % 120 - 60, Sea >> 5, (WorldConstants.WorldCenter >> 5) + i * 23 % 120 - 60));
            foreach (var p in land.SeasonSpotsOf(chunk, fresh: true)?.Spots ?? [])
            {
                if (p.Kind == SeasonKind.Ice) { spots++; if (july.Ice(p.Mean, p.Y) < p.Cold) frozen++; }
                if (p.Kind == SeasonKind.Firn) { firn++; if (july.Firn(p.Mean) >= p.Cold) gone++; }
            }
        }
        Assert.True(spots > 2000 && frozen > spots * 0.97, $"ewiges Eis bleibt ({frozen} von {spots})");
        Assert.True(firn > 2000 && gone == 0, $"ewiger Firn bleibt ({gone} von {firn} getaut)");
    });

    [Test]
    public static void FirnEdgeThawsAndReturnsAndPeaksStayWhite() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Icy);
        var july = SeasonFrost.Of(July * 9 + 4, 108, harshWinters: true);
        var land = Land(server);
        static bool Dry(SeasonSpot[] spots) => spots.All(p => p.Kind != SeasonKind.Ice);
        var edge = Find(server, 4, 2, (_, spots) => Dry(spots) && spots.Count(p => p.Kind == SeasonKind.Firn && july.Firn(p.Mean) >= p.Cold) > 500, g => g.Height > Sea + 30);
        var peak = Find(server, 5, 2, (_, spots) => Dry(spots) && spots.Count(p => p.Kind == SeasonKind.Firn && july.Firn(p.Mean) < p.Cold) > 300, g => g.Height > Sea + 60);
        foreach (int month in new[] { January, July, January })
        {
            GoTo(server, month);
            foreach (var pos in new[] { edge, peak })
            {
                var (chunk, saved) = server.ChunkForTest(pos);
                Assert.True(!saved, "nicht gespeichert");
                if (month == January) { Assert.Equal(0, Differences(land.Generate(pos), chunk), $"im Winter genau wie erzeugt ({pos})"); continue; }
                foreach (var p in chunk.Season!.Spots.Where(p => p.Kind == SeasonKind.Firn))
                {
                    ushort id = At(chunk, p);
                    Assert.Equal(july.Firn(p.Mean) < p.Cold, id == BlockIds.Firn, "im Juli taut der untere Saum, die Höhen bleiben weiß");
                    Assert.True(BlockRegistry.Get(id) is { Solid: true, Render: RenderKind.Opaque }, $"darunter kommt fester Boden hervor, die Höhe bleibt ({BlockRegistry.Get(id).Key})");
                }
                int patches = chunk.Season.Spots.Count(p => p.Kind == SeasonKind.Patch), white = chunk.Season.Spots.Count(p => p.Kind == SeasonKind.Patch && At(chunk, p) == BlockIds.SnowLayer);
                Assert.True(pos != edge || patches == 0 || white < patches, $"auch die Schneeflecken darunter tauen ({white} von {patches})");
            }
        }

        // Schneeflecken, die zur Jahreszeit gehören, taut ein warmer Tag um die Spieler nicht weg
        var spotted = Find(server, 4, 2, (_, spots) => Dry(spots) && spots.Count(p => p.Kind == SeasonKind.Patch) > 100, g => g.Height > Sea + 20);
        var before = server.ChunkForTest(spotted).Chunk;
        server.AirTemperatureForTest = 10;
        server.SettleSnowForTest(spotted.Origin.Offset(16, 0, 16), 15);
        var after = server.ChunkForTest(spotted);
        Assert.True(Differences(before, after.Chunk) == 0 && !after.Saved, "im Januar bleiben sie liegen");
    });

    [Test]
    public static void BuildingsRoofsAndWaterWheelsAreRespected() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Cool);
        var lake = FindLake(server, least: S * S);
        using var a = Visit(server, lake with { X = lake.X + 1 }, c => c.Poll(_ => { }));
        void Pump() => a.Poll(_ => { });
        GoTo(server, July, Pump);
        var o = lake.Origin;
        BlockPos Cell(int x, int z, int y = Sea) => new(o.X + x, y, o.Z + z);
        IEnumerable<BlockPos> Square(int x, int z, int y) => from dz in Enumerable.Range(-1, 3) from dx in Enumerable.Range(-1, 3) select Cell(x + dx, z + dz, y);

        // Dächer hoch oben, schon im Chunk darüber: Der See darunter ist unverändert. Gespeichert werden muss er erst, wenn er von der
        // Erzeugung abweicht (in dieser Gegend offenes Wasser), denn das Datum allein ergäbe dann etwas anderes
        void Roof(int x, int z, ushort id) => server.SetBlocks(Square(x, z, 130).Select(p => (p, id)).ToArray());
        Roof(5, 5, BlockIds.Planks);
        GoTo(server, January, Pump);
        var (chunk, saved) = server.ChunkForTest(lake);
        ushort Now(int x, int z) => chunk.Get(x, Sea - o.Y, z);
        Assert.True(Square(5, 5, Sea).All(p => BlockRegistry.IsStillWater(Now(p.X - o.X, p.Z - o.Z))) && BlockIds.IsIce(Now(8, 5)), "unter dem Dach bleibt das Wasser offen, daneben friert es");
        Assert.True(!saved, "der See selbst ist noch unverändert");
        Roof(26, 14, BlockIds.Planks);
        GoTo(server, July, Pump);
        (chunk, saved) = server.ChunkForTest(lake);
        Assert.True(Square(26, 14, Sea).All(p => BlockIds.IsIce(Now(p.X - o.X, p.Z - o.Z))) && Iced(chunk) == 9, "unter dem Dach vom Winter bleibt das Eis liegen, daneben taut es");
        Assert.True(saved, "das Eis unter dem Dach wird gespeichert");
        Roof(26, 14, BlockIds.Air);
        GoTo(server, January, Pump);

        // Wasserrad auf dem zugefrorenen See: ringsum bricht das Eis gleich auf
        var wheel = Cell(20, 20, Sea + 1);
        server.SetBlocks((wheel, Rotors.Make(RotorKind.WaterSmall, 0, 0)));
        bool Near(SeasonSpot p) => (p.X - 20) * (p.X - 20) + (p.Z - 20) * (p.Z - 20) + 1 <= 64;
        chunk = server.ChunkForTest(lake).Chunk;
        var ice = chunk.Season!.Spots.Where(p => p.Kind == SeasonKind.Ice).ToList();
        Assert.True(ice.Where(Near).All(p => BlockRegistry.IsStillWater(At(chunk, p))), "am Wasserrad ist das Wasser sofort offen");
        Assert.True(ice.Count(p => !Near(p) && BlockIds.IsIce(At(chunk, p))) > 700, "weiter weg bleibt der See zu");

        // Eigene Blöcke im See, Wasser in einem eigenen Becken und eine Fackel auf dem Eis
        server.SetBlocks((Cell(27, 4), BlockIds.Planks), (Cell(29, 28), BlockIds.Water), (Cell(3, 27, Sea + 1), BlockIds.Torch));
        server.SetBlocks(Square(12, 29, Sea + 4).Concat(Square(12, 29, Sea + 5)).Select(p => (p, p == Cell(12, 29, Sea + 5) ? BlockIds.Water : BlockIds.Stone)).ToArray());
        Pass(server, 1, Pump);
        chunk = server.ChunkForTest(lake).Chunk;
        Assert.True(ice.Where(Near).All(p => BlockRegistry.IsStillWater(At(chunk, p))), "am Wasserrad bleibt es den Winter über offen");
        Assert.True(BlockIds.IsIce(Now(29, 28)), "ein aufgehacktes Loch friert wieder zu");
        Assert.Equal(BlockIds.Water, chunk.Get(12, Sea + 5 - o.Y, 29), "eigenes Wasser im Becken friert nicht");
        GoTo(server, July, Pump);
        chunk = server.ChunkForTest(lake).Chunk;
        Assert.Equal(BlockIds.Planks, Now(27, 4), "eigene Blöcke bleiben");
        Assert.True(BlockIds.IsIce(Now(3, 27)), "unter der Fackel bleibt das Eis stehen, sie hinge sonst in der Luft");
        Assert.True(BlockIds.IsIce(Now(12, 29)), "unter dem Becken bleibt das Eis verdeckt liegen");
        Assert.True(ice.Count(p => BlockIds.IsIce(At(chunk, p))) <= 10, "sonst ist der See offen");
        Assert.Eventually(() => Differences(a.World.GetChunk(lake)!, chunk) == 0, Pump, "der Spieler sieht dasselbe");

        // Ohne Rad und Dach friert es im nächsten Winter auch dort
        Roof(5, 5, BlockIds.Air);
        server.SetBlocks((wheel, BlockIds.Air));
        GoTo(server, January, Pump);
        chunk = server.ChunkForTest(lake).Chunk;
        Assert.True(BlockIds.IsIce(Now(5, 5)) && ice.Where(Near).Count(p => BlockIds.IsIce(At(chunk, p))) > 100, "ohne Dach und Rad friert es wieder");

        // Eine Pumpe hält das Wasser offen wie ein Rad, sonst liefe im Winter keine Leitung
        server.SetBlocks((wheel, BlockIds.Pump));
        chunk = server.ChunkForTest(lake).Chunk;
        Assert.True(ice.Where(Near).All(p => BlockRegistry.IsStillWater(At(chunk, p))), "an der Pumpe ist das Wasser sofort offen");
        Pass(server, 1, Pump);
        chunk = server.ChunkForTest(lake).Chunk;
        Assert.True(ice.Where(Near).All(p => BlockRegistry.IsStillWater(At(chunk, p))), "an der Pumpe bleibt es offen");
    });

    [Test]
    public static void SwimmersAreNotFrozenInAndChoppedShoreIceTurnsToWater() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Cool);
        // Ein Ufer: Eis nur einen Block tief, direkt auf dem Grund
        static bool Shallow(Chunk c, SeasonSpot p) => p.Kind == SeasonKind.Ice && p.X is > 4 and < 27 && p.Z is > 4 and < 27 && !BlockRegistry.IsLiquid(At(c, p, -1));
        SeasonSpot shore = default;
        var pos = Find(server, Sea >> 5, 2, (c, spots) => { shore = spots.FirstOrDefault(p => Shallow(c, p)); return shore.Y == Sea && spots.Length > 300; });
        using var a = Visit(server, pos, c => c.Poll(_ => { }));
        void Pump() => a.Poll(_ => { });
        var at = new BlockPos(pos.Origin.X + shore.X, Sea, pos.Origin.Z + shore.Z);
        a.SendChat($"/tp {at.X} {Sea} {at.Z}");
        Pump();
        Thread.Sleep(500);
        GoTo(server, January, Pump);
        Assert.Eventually(() => BlockIds.IsIce(a.World.GetBlock(at.Offset(1, 0, 0))) || BlockIds.IsIce(a.World.GetBlock(at.Offset(-1, 0, 0)))
            || BlockIds.IsIce(a.World.GetBlock(at.Offset(0, 0, 1))) || BlockIds.IsIce(a.World.GetBlock(at.Offset(0, 0, -1))), Pump, "ringsum friert es");
        Assert.True(BlockRegistry.IsStillWater(a.World.GetBlock(at)), "wo der Spieler schwimmt, bleibt ein Loch");
        a.SendChat($"/tp {at.X} {Sea + 2} {at.Z}");
        Pump();
        Thread.Sleep(500);
        Pass(server, 1, Pump);
        Assert.Eventually(() => BlockIds.IsIce(a.World.GetBlock(at)), Pump, "ohne ihn friert es zu");
        a.RequestBreak(at);
        Assert.Eventually(() => BlockRegistry.IsStillWater(a.World.GetBlock(at)), Pump, "aufgehacktes Ufereis wird Wasser, kein Loch in der Luft");
    });

    /// <summary>Um ein Boot bleibt im Winter offenes Wasser, ringsum friert es; ist das Boot weg, friert auch die Rinne zu.</summary>
    [Test]
    public static void BoatsAreNotFrozenIn() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Cool);
        var pos = FindLake(server, least: 1000);
        using var a = Visit(server, pos, c => c.Poll(_ => { }));
        void Pump() => a.Poll(_ => { });
        var o = pos.Origin;
        a.SendChat($"/tp {o.X + 27} {Sea + 2} {o.Z + 27}"); // der Schwimmer selbst hält auch ein Loch offen
        var def = Boats.Get(BoatKind.RowBoat);
        int id = server.SpawnBoatForTest(BoatKind.RowBoat, new Vec3d(o.X + 10.5, Sea + 0.88, o.Z + 10.5), 0.6);
        Assert.Eventually(() => a.Boats.ContainsKey(id), Pump, "Boot im See");
        GoTo(server, January, Pump);
        var chunk = server.ChunkForTest(pos).Chunk;
        var ice = chunk.Season!.Spots.Where(p => p.Kind == SeasonKind.Ice).ToArray();
        double Away(SeasonSpot p)
        {
            var local = Boats.ToBoat(new Vec3d(o.X + 10.5, 0, o.Z + 10.5), 0.6, new Vec3d(o.X + p.X + 0.5, 0, o.Z + p.Z + 0.5));
            double x = System.Math.Max(0, System.Math.Abs(local.X) - def.HalfWidth), z = System.Math.Max(0, System.Math.Abs(local.Z) - def.HalfLength);
            return System.Math.Sqrt(x * x + z * z);
        }
        Assert.True(ice.Where(p => Away(p) < 1.4).All(p => BlockRegistry.IsStillWater(At(chunk, p))), "um den Rumpf bleibt es offen");
        Assert.True(ice.Where(p => Away(p) is > 2.7 and < 8).Count(p => BlockIds.IsIce(At(chunk, p))) > 40, "weiter weg friert es");
        var boat = server.BoatsForTest().Single();
        Assert.True(!new Core.Physics.BoatBody(def).Collides(a.World, boat.Position, boat.Yaw) && System.Math.Abs(boat.Position.Y - (Sea + 0.88 - def.Draft)) < 0.1, "und in ihm steckt nichts");
        server.RemoveBoatForTest(id);
        Pass(server, 1, Pump);
        Assert.True(ice.Where(p => Away(p) < 1.4).All(p => BlockIds.IsIce(At(server.ChunkForTest(pos).Chunk, p))), "ohne Boot friert die Rinne zu");
    });

    [Test]
    public static void WithoutSeasonsNothingChanges() => InWorlds(1, dirs =>
    {
        using var server = Open(dirs[0], StartingClimate.Icy, seasons: false);
        var lake = FindLake(server);
        var made = Land(server).Generate(lake);
        foreach (int month in new[] { January, July })
        {
            GoTo(server, month);
            var (chunk, saved) = server.ChunkForTest(lake);
            Assert.True(chunk.Season is null && !saved && Differences(made, chunk) == 0, $"ohne Jahreszeiten wie erzeugt (Monat {month + 1})");
        }
    });

    [Test]
    public static void SnowDoesNotBuryReedsInTheIce()
    {
        Assert.True(!Weather.Buries(BlockIds.ReedInWater, BlockIds.Ice) && !Weather.Buries(BlockIds.WaterLily, BlockIds.SnowyIce), "Schilf ragt aus dem Eis");
        Assert.True(Weather.Buries(BlockIds.TallGrass, BlockIds.Grass), "Gras auf dem Land wird zugedeckt");
    }

    /// <summary>Wo es nie friert, kostet ein Chunk fast nichts; sonst nur einen Bruchteil der Erzeugung.</summary>
    [Test]
    public static void SeasonSpotsAreCheap()
    {
        double Cost(double mean, out double make, out int spots)
        {
            var land = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean };
            double season = make = 0;
            spots = 0;
            const int chunks = 60;
            for (int i = -10; i < chunks; i++)
            {
                var pos = new ChunkPos((WorldConstants.WorldCenter >> 5) + i * 37 % 60 - 30, 3 + (i & 1), (WorldConstants.WorldCenter >> 5) + i * 23 % 60 - 30);
                long start = Stopwatch.GetTimestamp();
                var chunk = land.Generate(pos);
                double made = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                start = Stopwatch.GetTimestamp();
                int n = land.SeasonSpotsOf(chunk, fresh: true)?.Spots.Length ?? 0;
                if (i < 0) continue; // Aufwärmen
                season += Stopwatch.GetElapsedTime(start).TotalMilliseconds / chunks;
                make += made / chunks;
                spots += n;
            }
            Console.WriteLine($"    {mean} °C: {season:0.000} ms je Chunk für die wechselnden Stellen, {make:0.0} ms für die Erzeugung ({spots} Stellen)");
            return season;
        }
        double warm = Cost(24, out _, out int none), cold = Cost(-8, out double make, out int many);
        Assert.True(none == 0 && warm < 0.2, $"im Warmen fast umsonst ({warm:0.000} ms)");
        Assert.True(many > 5000 && cold < System.Math.Max(3, make * 0.3), $"in der Kälte nur ein Bruchteil der Erzeugung ({cold:0.000} von {make:0.0} ms)");
    }
}
