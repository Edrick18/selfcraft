using System.Diagnostics;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Regen und Schnee in der Ferne: Klimakarte, Wetter daraus wie beim Server und die Tabelle, die der Zeichner liest.</summary>
public static class FarRainTests
{
    /// <summary>Karte um den Nullpunkt: nach Westen trocken, nach Osten immer nasser, alles 12 °C warm in Meereshöhe.</summary>
    private static ClimateMap WetEast(double temperature = 12, int reach = 2048) =>
        ClimateMap.Around(0, 0, reach, (_, x, _) => ClimateMap.Pack(temperature, x < 0 ? 0 : System.Math.Min(255, x * 255.0 / 800), WorldConstants.SeaLevel));

    private static readonly WeatherField Weathers = new(4711);

    /// <summary>Ein Mittag, zu dem im Osten der Karte (nass) kräftiger Regen steht und im Westen (trocken) nicht einmal Wolken.</summary>
    private static GameCalendar When()
    {
        var calendar = new GameCalendar(48, 9);
        for (int i = 0; i < 100_000; i++)
        {
            calendar.TotalDays = calendar.StartTime + i / 24.0;
            if (calendar.HourOfDay is < 10 or > 14) continue;
            float Front(int x, int z) => Weathers.Front(x, z, calendar.TotalDays);
            if (Enumerable.Range(0, 8).All(k => Front(600 + 200 * k, 0) is > 0.7f and < 0.95f) && Enumerable.Range(0, 22).All(k => Front(-100 * k, 0) < 0.66f)) return calendar;
        }
        throw new Exception("keine solche Wetterlage");
    }

    [Test]
    public static void MapCoversTheReachAndKeepsItsGrid()
    {
        foreach (int reach in new[] { 1024, 2048, 4096, 8192 })
        {
            var map = ClimateMap.Around(1000, -3000, reach, (_, _, _) => ClimateMap.Pack(10, 100, 120));
            Assert.True(map.Size <= ClimateMap.MaxSize && map.Size * map.Step >= 2 * reach, $"{reach}: {map.Size} Punkte zu {map.Step}");
            Assert.True(1000 - reach >= map.OriginX - map.Step / 2 && 1000 + reach <= map.OriginX + (map.Size - 1) * map.Step + map.Step / 2, $"{reach}: reicht nach beiden Seiten");
            Assert.True(map.OriginX % map.Step == 0 && map.OriginZ % map.Step == 0, "Gitter liegt fest in der Welt");
        }
        var wet = WetEast();
        using var bytes = new MemoryStream();
        new ClimateMapMsg(wet).Write(new BinaryWriter(bytes));
        bytes.Position = 0;
        var back = ClimateMapMsg.Read(new BinaryReader(bytes)).Map;
        Assert.True(back.OriginX == wet.OriginX && back.OriginZ == wet.OriginZ && back.Step == wet.Step && back.Size == wet.Size && back.Data.SequenceEqual(wet.Data), "Karte kommt heil an");
        var (mean, rain, height) = back.At(back.Size - 1, 0);
        Assert.True(System.Math.Abs(mean - 12) < 0.3 && rain > 0.99 && height == WorldConstants.SeaLevel, $"Punkt {mean} {rain} {height}");
    }

    [Test]
    public static void FieldRainsWhereTheServerRuleDoes()
    {
        var map = WetEast();
        var calendar = When();
        var field = RainField.Of(map, Weathers, calendar, seasons: false, harshWinters: true, natural: true, WeatherForce.None);
        Assert.True(field.Any, "irgendwo regnet es");
        for (int gx = 0; gx < map.Size; gx += 4)
        {
            int x = map.OriginX + gx * map.Step;
            var (mean, rain, height) = map.At(gx, map.Size / 2);
            var server = Weather.At(Weathers.Front(x, map.OriginZ + map.Size / 2 * map.Step, calendar.TotalDays), rain, Climate.Air(mean, height + 1, calendar, false, true));
            var here = field.Sample(x, map.OriginZ + map.Size / 2 * map.Step);
            Assert.True(System.Math.Abs(here.Rain - server.Precipitation) < 0.01f, $"bei {x}: {here.Rain} gegen {server.Precipitation}");
        }
        Assert.True(field.Sample(-1500, 0).Rain == 0 && field.Sample(-1500, 0).Cloud == 0, "im Trockenen nichts");
        Assert.True(field.Sample(1500, 0) is { Rain: > 0.3f, Snow: 0, Cloud: 1 }, "im Nassen Regen und Wolken");

        var snow = RainField.Of(WetEast(-6), Weathers, calendar, false, true, true, WeatherForce.None).Sample(1500, 0);
        Assert.True(snow is { Snow: 1, Rain: > 0.3f }, "bei Frost Schnee");

        Assert.True(!RainField.Of(map, Weathers, calendar, false, true, natural: false, WeatherForce.None).Any, "ohne natürliches Wetter klar");
        Assert.True(RainField.Of(map, Weathers, calendar, false, true, true, WeatherForce.Clear).Sample(1500, 0).Rain == 0, "klar erzwungen");
        Assert.True(RainField.Of(map, Weathers, calendar, false, true, false, WeatherForce.Rain).Sample(-1500, 0).Rain == 0.7f, "Regen erzwungen: überall");
    }

    [Test]
    public static void PanoramaPilesUpRainTowardsTheWetSide()
    {
        var calendar = When();
        var field = RainField.Of(WetEast(), Weathers, calendar, false, true, true, WeatherForce.None);
        var p = new RainPanorama();
        p.Build(field, 0, 0, 2048, 4096);
        int east = RainPanorama.Azimuths / 4, west = 3 * RainPanorama.Azimuths / 4;
        var (ex, ez) = RainPanorama.Direction(east);
        Assert.True(ex > 0.99 && System.Math.Abs(ez) < 0.01, "Viertel der Richtungen zeigt nach +X");
        float At(int a, int ring, int channel) => p.Values[(ring * RainPanorama.Azimuths + a) * 4 + channel];
        int last = RainPanorama.Rings - 1;
        Assert.True(At(east, last, 0) > 1 && At(east, last, 3) > 1, $"nach Osten dicht ({At(east, last, 0):0.00}, Wolke {At(east, last, 3):0.00})");
        Assert.True(At(west, last, 0) == 0 && At(west, last, 3) == 0, "nach Westen nichts");
        Assert.Equal(0f, At(east, 0, 0), "am Auge nichts");
        for (int ring = 1; ring <= last; ring++) Assert.True(At(east, ring, 0) >= At(east, ring - 1, 0), "summiert sich auf");
        float mean = At(east, last, 1) / At(east, last, 0) * 2048;
        Assert.True(mean is > 500 and < 1500, $"mittlere Entfernung {mean:0}");
        Assert.True(p.Strongest >= At(east, last, 0), "stärkste Trübung");
        Assert.Equal(0f, At(east, last, 2), "kein Schnee im Warmen");

        var hazy = new RainPanorama();
        hazy.Build(field, 0, 0, 2048, 600);
        Assert.True(hazy.Values[(last * RainPanorama.Azimuths + east) * 4] < At(east, last, 0) / 3, "bei kurzer Sicht verschwindet der ferne Regen");

        var cold = new RainPanorama();
        cold.Build(RainField.Of(WetEast(-6), Weathers, calendar, false, true, true, WeatherForce.None), 0, 0, 2048, 4096);
        int e = (last * RainPanorama.Azimuths + east) * 4;
        Assert.True(cold.Values[e + 2] > 0.99f * cold.Values[e], "Schnee");

        var dry = new RainPanorama();
        dry.Build(RainField.Of(WetEast(), Weathers, calendar, false, true, false, WeatherForce.None), 0, 0, 2048, 4096);
        Assert.Equal(0f, dry.Strongest, "nichts zu zeichnen");
        dry.Toward(p, 0.5f);
        Assert.True(System.Math.Abs(dry.Values[e] - At(east, last, 0) / 2) < 1e-4f, "gleitet halb heran");

        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++) p.Build(field, i * 30, 0, 2048, 4096);
        Console.WriteLine($"Tabelle: {watch.Elapsed.TotalMilliseconds / 10:0.00} ms je Rechnung");
    }

    [Test]
    public static void ForgedWishesGetFewMapsAndTheServerStaysUp()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
            });
            server.Start();
            using var conn = Connection.ConnectTo("127.0.0.1", server.Port, TimeSpan.FromSeconds(10));
            conn.Send(new HelloMsg(Protocol.Version, "Mallory"));
            int maps = 0;
            bool joined = false;
            void Read()
            {
                while (conn.TryReceive(out var msg))
                {
                    if (msg is WelcomeMsg) joined = true;
                    if (msg is ClimateMapMsg) maps++;
                }
            }
            Assert.Eventually(() => joined, Read, "angemeldet", 30000);

            // Unsinnige und sehr viele Wünsche, auch mit ständig anderer Weite
            foreach (int reach in new[] { 0, -1, int.MinValue }) conn.Send(new ClimateMapWishMsg(reach));
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 3000)
            {
                for (int i = 0; i < 100; i++) conn.Send(new ClimateMapWishMsg(i % 2 == 0 ? 256 : int.MaxValue));
                Read();
                Thread.Sleep(20);
            }
            Thread.Sleep(500);
            Read();
            double most = GameServer.ClimateMapBurst + watch.Elapsed.TotalSeconds;
            Console.WriteLine($"Flut von Wünschen: {maps} Karten in {watch.Elapsed.TotalSeconds:0.0} s");
            Assert.True(maps >= 1 && maps <= most, $"{maps} Karten, erlaubt höchstens {most:0.0}");
            Assert.True(!conn.IsClosed && server.PositionForTest("Mallory") is not null, "der Server lebt");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void ServerSendsTheMapAndRainIsWhereItSays()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, NaturalWeather = true,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.NaturalWeather, Pump, "Spiel erfährt, dass das Wetter der Zeit folgt");

            var watch = Stopwatch.StartNew();
            a.WishClimateMap(4096, feet.X, feet.Z);
            Assert.Eventually(() => a.ClimateMap is not null, Pump, "Klimakarte", 30000);
            var map = a.ClimateMap!;
            Console.WriteLine($"Klimakarte {map.Size} x {map.Size} zu {map.Step} Blöcken in {watch.Elapsed.TotalMilliseconds:0} ms");
            a.WishClimateMap(4096, feet.X + 100, feet.Z);
            Assert.Equal(1, a.ClimateMapWishes, "in der Nähe fragt das Spiel nicht noch einmal");

            // Zu einer Wetterlage, in der irgendwo auf der Karte Regen und irgendwo keiner ist
            var calendar = a.Calendar;
            double days = 0;
            for (int i = 0; i < 100_000 && days == 0; i++)
                if (System.Math.Abs(server.WeatherField.Front(feet.X + 1500, feet.Z, calendar.TotalDays + i / 24.0) - 0.9f) < 0.02f) days = calendar.TotalDays + i / 24.0;
            server.SetTotalDaysForTest(days);
            Assert.Eventually(() => System.Math.Abs(a.Calendar.TotalDays - days) < 0.05, Pump, "Zeit gestellt");

            var field = RainField.Of(map, a.WeatherField!, a.Calendar, a.Rules.Seasons, a.Rules.HarshWinters, a.NaturalWeather, a.ForcedWeather);
            var points = new List<(int X, int Z, int Height, float Rain)>();
            for (int gz = 2; gz < map.Size - 2; gz++)
            for (int gx = 2; gx < map.Size - 2; gx++)
            {
                int x = map.OriginX + gx * map.Step, z = map.OriginZ + gz * map.Step;
                points.Add((x, z, map.At(gx, gz).Height, field.Sample(x, z).Rain));
            }
            var wettest = points.MaxBy(p => p.Rain);
            var driest = points.Where(p => p.Rain == 0).MinBy(p => System.Math.Abs(p.X - feet.X) + System.Math.Abs(p.Z - feet.Z));
            Console.WriteLine($"{points.Count} Punkte: {points.Count(p => p.Rain > 0.1f)} nass, {points.Count(p => p.Rain == 0)} trocken, am nassesten {wettest.Rain:0.00}");
            Assert.True(wettest.Rain > 0.2f && points.Any(p => p.Rain == 0), "es gibt nasse und trockene Gegenden");

            // Hinlaufen: Der Server rechnet an beiden Orten dasselbe wie das Spiel aus der Karte
            foreach (var p in new[] { wettest, driest, wettest })
            {
                a.SendChat(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"/tp {p.X + 0.5} {System.Math.Max(p.Height, WorldConstants.SeaLevel) + 3} {p.Z + 0.5}"));
                Assert.Eventually(() => server.PositionForTest("Anna") is { } at && System.Math.Abs(at.X - p.X) < 2 && System.Math.Abs(at.Z - p.Z) < 2, Pump, "dort");
                Assert.Eventually(() => System.Math.Abs(a.Weather.Precipitation - p.Rain) < 0.02f, Pump,
                    $"bei ({p.X}, {p.Z}) sagt die Karte {p.Rain:0.00}");
            }

            a.SendChat("/wetter gewitter");
            Assert.Eventually(() => a.ForcedWeather == WeatherForce.Storm, Pump, "Spiel erfährt, was erzwungen ist");
            a.SendChat("/wetter natur");
            Assert.Eventually(() => a.ForcedWeather == WeatherForce.None, Pump, "und dass es wieder frei ist");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
