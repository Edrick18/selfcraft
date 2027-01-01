using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ebbe und Flut (<see cref="Tides"/>): der Takt, wo sie wirken, und dass das Meer nur gerechnet sinkt, ohne einen Block zu ändern.</summary>
public static class TideTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;

    [Test]
    public static void TwiceADayAndNeverAboveTheShore()
    {
        const int Month = 9;
        double lowest = 0, highest = -9;
        int highs = 0;
        double before = Tides.DropAt(0, Month), rising = 0;
        for (double t = 0.001; t < Month; t += 0.001)
        {
            double now = Tides.DropAt(t, Month);
            Assert.True(now <= 1e-9 && now >= -Tides.Mean - Tides.Spring - 1e-9, $"Stand {now} am Tag {t}");
            Assert.True(Math.Abs(now - before) < 0.03, "der Stand springt nicht");
            if (rising > 0 && now < before) highs++;
            (rising, before) = (now - before, now);
            (lowest, highest) = (Math.Min(lowest, now), Math.Max(highest, now));
        }
        Assert.True(highs is >= 15 and <= 17, $"{highs} Hochwasser in {Month} Tagen (der Mond verliert in einem Monat einen Umlauf)");
        Assert.True(highest > -0.02 && lowest < -1.95, $"Springtide von {highest:0.00} bis {lowest:0.00}");
        Assert.True(Tides.Swing(0) > 0.99 && Tides.Swing(0.5) > 0.99 && Tides.Swing(0.25) < 0.41 && Tides.Swing(0.75) < 0.41, "Neumond und Vollmond Springtide, Halbmond Nipptide");
        for (double t = 3; t < 5; t += 0.01)
        {
            var (up, hours) = Tides.Turning(t, Month);
            Assert.True(hours >= 0 && hours <= 7, $"{hours} Stunden bis zum Wechsel");
            if (hours > 0.3) Assert.True(Tides.DropAt(t + 0.005, Month) > Tides.DropAt(t, Month) == up, $"am Tag {t}: steigt {up}, noch {hours} Stunden");
        }
    }

    [Test]
    public static void RiversLakesAndSwampsStay()
    {
        foreach (long seed in new long[] { 4711, 99 })
        {
            var climate = new Climate(seed, new WorldSettings(), C);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            int shore = 0, moved = 0, streams = 0, swamps = 0, swampMoved = 0;
            for (int z = C - 6000; z < C + 6000; z += 700)
            for (int x = C - 6000; x < C + 6000; x += 3)
            {
                var g = gen.GroundAt(x, z);
                if (!g.Flooded || g.Water != Sea) continue;
                var (share, _) = gen.TideCornersOf(x >> 5, z >> 5).At((x & 31) + 0.5, (z & 31) + 0.5);
                if (gen.IsRiver(x, z))
                {
                    streams++;
                    Assert.Equal(0.0, share, $"Fluss bei {x}, {z} geht mit dem Meer");
                }
                else if (gen.IsSwamp(x, z, g.Height)) { swamps++; if (share > 0.35) swampMoved++; }
                else if (gen.IsSeaCountry(x, z) && Sea - g.Height <= 2) { shore++; if (share > 0.9) moved++; }
            }
            Assert.True(streams > 200 && shore > 200, $"{streams} Stellen im Fluss, {shore} im Flachen");
            Assert.True(moved > shore * 0.55, $"Startzahl {seed}: nur {moved} von {shore} flachen Stellen am Meer haben Ebbe und Flut");
            Assert.True(swampMoved <= swamps * 0.1, $"{swampMoved} von {swamps} Stellen im Sumpf bewegen sich");
        }
    }

    private static void Near(double wanted, double found) => Assert.True(Math.Abs(wanted - found) < 0.03, $"erwartet {wanted:0.000}, gefunden {found:0.000}");

    /// <summary>Flaches Meer über zwei Chunks: Grund bei 108 (drei Blöcke Wasser), ab x = 40 bei 109 (einer bei 110), daneben ein See zwei Blöcke höher.</summary>
    private static ChunkMap Shore(byte share, double mean = 15)
    {
        var world = new ChunkMap();
        for (int cx = 0; cx < 2; cx++)
        {
            var chunk = new Chunk(new ChunkPos(cx, Sea / S, 0));
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                int wx = cx * S + x, ground = z >= 28 ? Sea + 1 : wx < 40 ? Sea - 3 : Sea - 1, water = z >= 28 ? Sea + 2 : Sea;
                for (int y = Sea / S * S; y <= water; y++) chunk.Set(x, y & 31, z, y <= ground ? BlockIds.Sand : BlockIds.Water);
            }
            byte warm = (byte)((mean - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) * 255);
            chunk.Climate = ColumnClimate.Build(cx, 0, (_, _) => mean, (_, _) => 100, tides: new TideCorners([share, share, share, share, share, share, share, share, share, warm, warm, warm, warm]));
            world.PutChunk(chunk);
        }
        return world;
    }

    [Test]
    public static void TheSeaSinksWithoutChangingABlock()
    {
        var world = Shore(255);
        Near(Sea + 0.88, Waters.SurfaceAt(world, 5.5, Sea, 5.5)!.Value);
        world.Tide = new Tide(-1.5, -50);
        Near(Sea - 0.62, Waters.SurfaceAt(world, 5.5, Sea, 5.5)!.Value);
        Near(1.38, Waters.DepthAt(world, 5.5, Sea, 5.5));
        Assert.True(Waters.SurfaceAt(world, 45.5, Sea, 5.5) is null, "das Flache liegt frei");
        Assert.True(!Waters.Contains(world, new Vec3d(45.5, Sea + 0.1, 5.5)) && Waters.Contains(world, new Vec3d(5.5, Sea - 1.5, 5.5)), "nass ist nur, was unter der Fläche liegt");
        Assert.True(!PlayerBody.InLiquid(world, new Vec3d(45.5, Sea, 5.5), 0.1), "auf dem Watt geht man trocken");
        Near(Sea + 2.88, Waters.SurfaceAt(world, 5.5, Sea + 2, 29.5)!.Value); // der See bleibt
        Assert.Equal(BlockIds.Water, world.GetBlock(45, Sea, 5), "der Block bleibt Wasser");
        Assert.True(VoxelRaycast.Cast(world, new Vec3d(45.5, Sea + 3, 5.5), new Vec3d(0, -1, 0), 6, id => BlockRegistry.IsLiquid(id) || BlockRegistry.IsSolid(id)) is { } hit
            && hit.Block == new BlockPos(45, Sea - 1, 5), "der Blick trifft den Grund, nicht das abgelaufene Wasser");

        world.Tide = new Tide(-1.5, 20); // hier liegt gerade Eis: nichts bewegt sich
        Near(Sea + 0.88, Waters.SurfaceAt(world, 5.5, Sea, 5.5)!.Value);
        var inland = Shore(0);
        inland.Tide = new Tide(-2, -50);
        Near(Sea + 0.88, Waters.SurfaceAt(inland, 5.5, Sea, 5.5)!.Value);
    }

    [Test]
    public static void BoatsRideTheTide()
    {
        var world = Shore(255);
        var boat = new BoatBody(Boats.Get(BoatKind.RowBoat)) { Position = new Vec3d(16, Sea + 0.88 - Boats.Get(BoatKind.RowBoat).Draft, 14) };
        void Wait(double seconds) { for (double t = 0; t < seconds; t += 0.05) boat.Step(world, default, 0.05); }
        Wait(5);
        double high = boat.Position.Y;
        for (int i = 0; i <= 200; i++) { world.Tide = new Tide(-1.2 * i / 200, -50); boat.Step(world, default, 0.05); }
        Wait(5);
        Near(high - 1.2, boat.Position.Y);
        world.Tide = Tide.None;
        Wait(10);
        Near(high, boat.Position.Y);
    }

    [Test]
    public static void MeshesCarryTheTideAndStayTheSame()
    {
        var world = Shore(255);
        var mesh = ChunkMesher.Build(world, new ChunkPos(1, Sea / S, 0))!;
        int sea = 0, film = 0, lake = 0;
        for (int i = 0; i < mesh.Liquid.VertexCount; i++)
        {
            float code = mesh.Liquid.Tints[i], y = mesh.Liquid.Positions[i * 3 + 1] + Sea / S * S;
            if (code <= -Tides.FilmCode) { film++; Assert.True(y < Sea + 0.05f, "der nasse Grund liegt am Boden"); }
            else if (code <= -Tides.Code) { sea++; Assert.True(y <= Sea + 1, $"Meer bei {y}"); }
            else if (y > Sea + 1.5f) lake++;
        }
        Assert.True(sea > 0 && film > 0 && lake > 0, $"{sea} Ecken am Meer, {film} am Grund, {lake} am See");
        var still = ChunkMesher.Build(Shore(0), new ChunkPos(1, Sea / S, 0))!;
        Assert.True(still.Liquid.Tints.TrueForAll(t => t > -Tides.Code), "ohne Gezeiten steht nichts davon im Netz");
    }

    [Test]
    public static void CornersMeetAtChunkBorders()
    {
        var climate = new Climate(4711, new WorldSettings(), C);
        var gen = new TerrainGenerator(4711) { MeanTemperature = climate.MeanTemperature };
        for (int cx = C / S - 40; cx < C / S + 40; cx += 3)
        {
            var (here, next) = (gen.TideCornersOf(cx, C / S), gen.TideCornersOf(cx + 1, C / S));
            for (int z = 0; z <= S; z += 8) Assert.Equal(here.At(S, z), next.At(0, z), $"Grenze bei Chunk {cx}, {z}");
        }
        byte[] raw = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13];
        var data = ColumnClimate.Build(0, 0, (_, _) => 10, (_, _) => 90, tides: new TideCorners(raw));
        for (int z = 0; z <= S; z += 8)
        for (int x = 0; x <= S; x += 8) Assert.Equal(new TideCorners(raw).At(x, z), TideCorners.In(data).At(x, z), "hin und zurück");
        Assert.True(TideCorners.None.Still && !TideCorners.In(data).Still, "still, wo alles 0 ist");
    }

    /// <summary>Ebbe legt Funde frei, niemand findet sie über dem Wasserspiegel der Flut, und mit der Flut steht dort wieder Wasser wie vorher.</summary>
    [Test]
    public static void TheEbbLeavesThingsAndTheFloodTakesThem() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, NaturalWeather = false,
        });
        server.Start();
        // Der nächste flache, warme Streifen Meer
        var gen = server.Generator;
        bool Flat(int x, int z)
        {
            var g = gen.GroundAt(x, z);
            return g.Flooded && g.Water == Sea && Sea - g.Height == 1 && !gen.IsRiver(x, z)
                && gen.TideCornersOf(x >> 5, z >> 5).At((x & 31) + 0.5, (z & 31) + 0.5) is { Share: > 0.97, Mean: > 7 };
        }
        (int X, int Z)? found = null;
        for (int ring = 0; ring < 12000 && found is null; ring += 48)
        for (int k = 0; k < Math.Max(1, ring / 12) && found is null; k++)
        {
            double turn = k * Math.Tau / Math.Max(1, ring / 12);
            int x = C + (int)(Math.Cos(turn) * ring), z = C + (int)(Math.Sin(turn) * ring);
            if (Flat(x, z) && Flat(x + 2, z) && Flat(x, z + 2) && Flat(x - 2, z) && Flat(x, z - 2)) found = (x, z);
        }
        Assert.True(found is not null, "flaches Meer in der Nähe");
        var at = new BlockPos(found!.Value.X, Sea, found.Value.Z);

        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() { a.Poll(_ => { }); a.AdvanceTime(0); } // das Spiel rechnet die Gezeiten beim Stellen der Uhr
        a.SendChat($"/tp {at.X + 0.5} {Sea + 30} {at.Z + 0.5}".Replace(',', '.'));
        Assert.Eventually(() => a.World.HasChunk(at.Chunk), Pump, "Chunk an der Küste");

        int month = a.Calendar.DaysPerMonth;
        double Turn(bool high)
        {
            double best = 0, level = high ? -9 : 9;
            for (double t = month * 2; t < month * 3; t += 0.004)
                if (Tides.DropAt(t, month) is var now && (high ? now > level : now < level)) (best, level) = (t, now);
            return best;
        }
        List<BlockPos> Finds()
        {
            var n = new List<BlockPos>();
            for (int dz = -8; dz <= 8; dz++)
            for (int dx = -8; dx <= 8; dx++)
            for (int y = Tides.Lowest - 1; y <= Sea + 1; y++)
                if (SkyIds.IsFlotsam(a.World.GetBlock(at.X + dx, y, at.Z + dz))) n.Add(new BlockPos(at.X + dx, y, at.Z + dz));
            return n;
        }
        server.SetTotalDaysForTest(Turn(false));
        Assert.Eventually(() => server.TideForTest.Drop < -1.8 && a.World.Tide.Drop < -1.8, Pump, "Ebbe bei Server und Spieler");
        Assert.Eventually(() => { server.ShoreForTest(at, 8); return Finds().Count > 0; }, Pump, "die Ebbe legt etwas frei");
        var lay = Finds();
        Assert.True(lay.Count <= 17 * 17 / 9, $"{lay.Count} Funde auf so engem Raum");
        server.SetTotalDaysForTest(Turn(true));
        Assert.Eventually(() => server.TideForTest.Drop > -0.1 && a.World.Tide.Drop > -0.1, Pump, "Flut bei Server und Spieler");
        Assert.Eventually(() => { server.ShoreForTest(at, 12); return Finds().Count == 0; }, Pump, "die Flut nimmt es mit");
        foreach (var p in lay) Assert.Equal(BlockIds.Water, server.BlockForTest(p), "dort steht wieder Wasser");
    });
}
