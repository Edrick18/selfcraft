using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wetter je Gegend auf dem Server: Mitspieler an verschiedenen Orten, Nachholen wie live, Hagel, Nebel, Windräder.</summary>
public static class RegionWeatherTests
{
    private static ServerOptions Options(string dir, bool natural) => new()
    {
        WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 2025, ViewDistance = 2, Admins = ["Anna", "Bert"], SpawnCreatures = false, NaturalWeather = natural,
    };

    [Test]
    public static void TwoPlayersStandInDifferentWeather() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(Options(dir, natural: true));
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        using var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Pump() { a.Poll(_ => { }); b.Poll(_ => { }); }
        server.AirTemperatureForTest = 15;
        var home = a.StartPosition.ToBlockPos();
        const int far = 2500;
        b.SendChat($"/tp {home.X + far} 200 {home.Z}");
        Assert.Eventually(() => server.PositionForTest("Bert") is { } at && System.Math.Abs(at.X - home.X - far) < 3, Pump, "Bert ist zweieinhalb Kilometer weiter");
        Assert.Eventually(() => a.WeatherField is not null && b.WeatherField is not null, Pump, "beide kennen die Wetterlagen");
        Assert.True(a.WeatherField!.Seed == server.WeatherField.Seed && server.WeatherField.Seed != 2025, "dieselbe Startzahl, aber nicht die der Welt");

        // Eine Zeit, in der es bei Anna kräftig regnet und bei Bert klar ist
        var field = server.WeatherField;
        double days = Enumerable.Range(0, 20_000).Select(i => a.Calendar.TotalDays + 1 + i / 24.0).First(t => field.Front(home.X, home.Z, t) > 0.92f && field.Front(home.X + far, home.Z, t) < 0.35f);
        server.SetTotalDaysForTest(days);
        Assert.Eventually(() => a.Weather is { Raining: true, Thunder: true } && b.Weather is { Raining: false, Overcast: 0 }, Pump, "hier Gewitter, dort Sonne");
        Assert.Eventually(() => System.Math.Abs(a.Calendar.TotalDays - days) < 0.01, Pump, "Annas Uhr geht auch schon richtig");
        Assert.True(server.WeatherAt(home.X, home.Y, home.Z).Raining && !server.WeatherAt(home.X + far, home.Y, home.Z).Raining, "der Server rechnet es genauso");
        b.SendMove(new Vec3d(home.X + far + 0.5, 200, home.Z + 0.5), 0, 0);
        a.SendMove(a.StartPosition, 0, 0);
        Assert.True(a.Wind.Strength > 1, $"im Gewitter weht es ({a.Wind.Strength:0.00})");
        // Das Windrad dreht nach dem Wind an seinem Ort, beim Server wie beim Spieler
        foreach (int x in new[] { home.X, home.X + far, home.X + 20_000 })
        {
            double here = Rotors.HeldWind is null ? 0 : ((IWindAccess)a.World).MillWind(x, home.Z), there = server.MillWindForTest(x, home.Z);
            Assert.True(System.Math.Abs(here - there) < 0.02, $"Mühlenwind bei {x}: {here:0.000} und {there:0.000}");
        }

        // /wetter gilt weiter überall
        a.SendChat("/wetter gewitter");
        Assert.Eventually(() => a.Weather.Thunder && b.Weather.Thunder, Pump, "erzwungen: überall Gewitter");
        a.SendChat("/wetter nebel");
        Assert.Eventually(() => a.Weather.Foggy && b.Weather.Foggy && !a.Weather.Raining, Pump, "Nebel überall");
        a.SendChat("/wetter polarlicht");
        Assert.Eventually(() => a.Aurora == 1 && b.Aurora == 1 && !b.Weather.Foggy, Pump, "Polarlicht überall");
        a.SendChat("/wetter hagel");
        Assert.Eventually(() => a.Weather.Hailing && b.Weather.Hailing && a.HailStones > 0.9f, Pump, "Hagel überall, die Körner liegen");
        a.SendChat("/wetter klar");
        Assert.Eventually(() => !a.Weather.Hailing && !a.Weather.Raining, Pump, "wieder klar");
        Assert.True(a.HailStones > 0.5f, "die Körner liegen noch");
        server.PassDaysForTest(GameServer.HailMeltHours * 1.1 / 24);
        Assert.Eventually(() => a.HailStones == 0, Pump, "dann sind sie getaut");
    });

    /// <summary>Eine Tonne, an der tagelang niemand vorbeikam, ist so voll wie eine, bei der jemand die ganze Zeit stand.</summary>
    [Test]
    public static void TheRainBarrelCatchesUpWithTheRealWeather()
    {
        using var rig = new LampTests.Rig();
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(2), GardenIds.RainBarrel));
        int Liters() => rig.Server.ContainerSlotsForTest(rig.At(2)) is { } s ? s[0].Count : -1;
        rig.Hold(BlockIds.Torch, 1);
        rig.Client.UseBlock(rig.At(2)); // legt den Behälter an
        rig.Settled(BlockIds.Bedrock);
        rig.Server.AirTemperatureForTest = 15;
        Assert.Eventually(() => Liters() >= 0, rig.Pump, "die Tonne steht");
        Assert.Equal(0, Liters(), "noch leer");

        // Von jetzt an folgt das Wetter der Zeit: eine Spanne mit etwas Regen, davor und danach trocken
        var at = rig.At(2);
        var field = rig.Server.WeatherField;
        rig.Server.NaturalWeatherForTest = true;
        rig.Settled(BlockIds.Bedrock);
        double climate = rig.Server.RainClimateForTest(at.X, at.Z);
        float Rain(double t) => Weather.At(field, at.X, at.Z, t, climate, 15).Precipitation;
        double Fell(double from, double to) => Enumerable.Range(0, (int)((to - from) * 480)).Sum(i => Rain(from + (i + 0.5) / 480)) / 20;
        double start = rig.Server.TotalDays + 0.5;
        while (!(Rain(start) == 0 && Rain(start + 2) == 0 && Fell(start, start + 2) is > 4 and < 20)) start += 0.05;
        rig.Server.NaturalWeatherForTest = false; // bis dahin klar
        rig.Server.SetTotalDaysForTest(start);
        rig.Settled(BlockIds.Bedrock);
        rig.Settled(BlockIds.Bedrock);
        Assert.Equal(0, Liters(), "bei klarem Himmel bleibt sie leer");
        rig.Server.NaturalWeatherForTest = true;
        rig.Server.PassDaysForTest(2);
        double should = Fell(start, start + 2) * GardenRules.RainLitersPerHour * GardenRules.RoofArea(rig.Client.World, at);
        Assert.Eventually(() => System.Math.Abs(Liters() - should) <= System.Math.Max(2, should * 0.08), rig.Pump, $"aufgefangen: {should:0.0} l");
        Assert.True(!rig.Server.WeatherAt(at.X, at.Y, at.Z).Raining, "obwohl es bei der Rückkehr gar nicht regnet");
    }

    [Test]
    public static void HailHurtsCropsAndBareHeads() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(Options(dir, natural: false));
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        server.AirTemperatureForTest = 22;
        BlockPos open = feet.Offset(3, 0, 0), roofed = feet.Offset(3, 0, 3);
        foreach (var f in new[] { open, roofed })
            server.SetBlocks((f, Soil.Farmland(2)), (f.Offset(0, 1, 0), BlockIds.Wheat0), (f.Offset(0, 2, 0), BlockIds.Air), (f.Offset(0, 3, 0), BlockIds.Air));
        server.SetBlocks((roofed.Offset(0, 4, 0), BlockIds.Planks));
        Assert.Eventually(() => a.World.GetBlock(open.Offset(0, 1, 0)) == BlockIds.Wheat0, Pump, "Weizen steht");
        if (!Weather.UnderSky(a.World, open.X, open.Y + 1, open.Z)) return; // unter einem Baum
        server.WeatherForce = WeatherForce.Hail;
        server.AdvanceFarmlandForTest(open, 3 * Farming.StepHours, temperature: 22);
        server.AdvanceFarmlandForTest(roofed, 3 * Farming.StepHours, temperature: 22);
        Assert.Eventually(() => server.SoilDetailsAt(open) is { Damage: > 10 and < Farming.DeadAfterDamageHours }, Pump, "Hagel schadet der Frucht");
        Assert.True(server.SoilDetailsAt(roofed) is { Damage: 0 }, "unter dem Dach nicht");
        server.AdvanceFarmlandForTest(open, 30 * Farming.StepHours, temperature: 22);
        Assert.True(server.SoilDetailsAt(open) is { Damage: <= GameServer.HailCropMost }, "Hagel allein bringt sie nie um");

        // Körner auf den bloßen Kopf: ein wenig, nie bis zum Tod; Hut oder Dach halten sie ab
        a.SendChat($"/tp {feet.X + 0.5} {Weather.CoverY(a.World, feet.X, feet.Z) + 1.1} {feet.Z + 0.5}".Replace(',', '.'));
        Assert.Eventually(() => a.Weather.Hailing, Pump, "es hagelt");
        server.HailRollForTest = 0;
        float Health() => a.Stats?.Health ?? -1;
        float full = Health();
        Assert.Eventually(() => Health() < full - 0.4f && Health() > 0, Pump, "Körner tun weh", timeoutMs: 8000);
        Assert.True(Health() > full - 4, "aber nur wenig");
        server.SetArmorForTest("Anna", ArmorRules.SlotOf(ItemIds.StrawHat), ItemIds.StrawHat);
        Wait(1.6);
        float hat = Health();
        Wait(2.5);
        Assert.True(Health() >= hat, "mit Hut nicht");
    });

    private static void Wait(double seconds) => Thread.Sleep((int)(seconds * 1000));

    [Test]
    public static void TheBoardNamesHailHazeAndFog()
    {
        Assert.Equal("Hagel", InfoBoard.Sky(new WeatherState(1, false, true, 1, 0.8f)).Text, "Hagel vor Gewitter");
        Assert.Equal("Nebel", InfoBoard.Sky(new WeatherState(0, false, false, 0, 0, 0.8f)).Text, "Nebel");
        Assert.Equal("Dunst", InfoBoard.Sky(new WeatherState(0, false, false, 0, 0, 0.3f)).Text, "Dunst");
        Assert.Equal("Klar", InfoBoard.Sky(WeatherState.Clear).Text, "klar");
        var signs = new[] { BoardSign.Hail, BoardSign.Haze, BoardSign.Fog }.Select(s => string.Join(",", Painting(s))).ToArray();
        Assert.True(signs.Distinct().Count() == 3 && signs.All(s => s.Any(c => c is not '0' and not ',')), "jedes hat sein Zeichen");
        static IEnumerable<int> Painting(BoardSign s)
        {
            var sheet = Selfcraft.Core.Painting.BoardSigns.Paint(s);
            for (int i = 0; i < sheet.What.Length; i++) yield return (int)sheet.What[i] * 100 + sheet.Tone[i];
        }
    }

    [Test]
    public static void DistantStormsRiseAsAWall()
    {
        var map = ClimateMap.Around(0, 0, 4096, (_, _, _) => ClimateMap.Pack(20, 128, WorldConstants.SeaLevel));
        var weather = new WeatherField(4711);
        var calendar = new GameCalendar(48, 9);
        // Ein Mittag, an dem hier Sonne ist und irgendwo ein Unwetter steht
        for (int i = 0; ; i++)
        {
            calendar.TotalDays = calendar.StartTime + i / 24.0;
            if (calendar.HourOfDay is > 10 and < 14 && Enumerable.Range(0, 16).All(k => weather.Front(600 * System.Math.Sin(k), 600 * System.Math.Cos(k), calendar.TotalDays) < 0.5f)
                && Enumerable.Range(0, 9).All(k => weather.Front(1400 + 200 * k, 0, calendar.TotalDays) > 0.8f)) break;
        }
        var field = RainField.Of(map, weather, calendar, false, true, true, WeatherForce.None);
        var p = new RainPanorama();
        p.Build(field, 0, 0, 4096, 4096);
        const int east = RainPanorama.Azimuths / 4;
        float Wall(int layer, int a, int channel) => p.Wall[(layer * RainPanorama.Azimuths + a) * 4 + channel];
        Assert.True(Wall(1, east, 0) > 0.6f && Wall(2, east, 0) > 0.6f && Wall(0, east, 0) < 0.3f, $"im Osten türmt es sich, nah nicht ({Wall(0, east, 0):0.00} {Wall(1, east, 0):0.00} {Wall(2, east, 0):0.00})");
        Assert.True(Wall(1, east, 1) * 4096 is > 1000 and < 2000 && Wall(1, east, 2) > 0.3f && Wall(1, east, 3) == 0, "in seiner Entfernung, mit Gewitter, ohne Schnee");
        Assert.True(p.Pull.X > 0.1f && p.Pull.X * p.Pull.X + p.Pull.Z * p.Pull.Z <= 1.001f, $"die Wolken häufen sich dorthin ({p.Pull})");
        for (int layer = 0; layer < RainPanorama.WallLayers; layer++)
        for (int a = 0; a < RainPanorama.Azimuths; a++)
            Assert.True(System.Math.Abs(Wall(layer, a, 0) - Wall(layer, (a + 1) % RainPanorama.Azimuths, 0)) < 0.5f, "keine senkrechte Kante");
        var forced = RainField.Of(map, weather, calendar, false, true, true, WeatherForce.Storm);
        p.Build(forced, 0, 0, 4096, 4096);
        Assert.True(p.Wall.Where((_, i) => i % 4 == 0).All(v => v == 0), "erzwungen steht nirgends eine Front");
    }

    [Test]
    public static void FarThunderFadesAway()
    {
        Assert.True(Selfcraft.Core.Audio.StormNoise.Thunder(400).Roll > 0.3f, "auf 400 Blöcke rollt er");
        Assert.True(Selfcraft.Core.Audio.StormNoise.Thunder(1200).Roll is > 0.02f and < 0.2f, "auf 1200 leise");
        Assert.Equal((0f, 0f), Selfcraft.Core.Audio.StormNoise.Thunder(Selfcraft.Core.Audio.StormNoise.ThunderReach), "weiter weg nur Wetterleuchten");
    }
}
