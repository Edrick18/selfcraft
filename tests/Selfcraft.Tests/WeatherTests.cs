using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Grafik-Plan, Teil 9: Wetter nach Klima und Zeit, Regen löscht und gießt, Schnee bleibt liegen und taut.</summary>
public static class WeatherTests
{
    [Test]
    public static void WeatherFollowsClimateAndTemperature()
    {
        var field = new WeatherField(4711);
        float Front(double days) => field.Front(512_000, 512_000, days);
        int Share(double rain01)
        {
            int wet = 0;
            for (int i = 0; i < 2000; i++)
                if (Weather.At(Front(i * 0.173), rain01, 15).Precipitation > 0) wet++;
            return wet;
        }
        int mid = Share(0.5), dry = Share(0.05), humid = Share(0.95);
        Assert.True(mid is > 200 and < 800, $"gemäßigt regnet es etwa ein Viertel der Zeit ({mid} von 2000)");
        Assert.True(dry < mid && mid < humid, $"Steppe seltener, feuchte Gegend öfter ({dry} < {mid} < {humid})");

        // Eine Front zieht in zwei, drei Stunden herein: in sechs Minuten ändert sich kaum etwas
        double maxStep = 0;
        for (int i = 0; i < 2000; i++) maxStep = System.Math.Max(maxStep, System.Math.Abs(Front(i / 24.0 + 1 / 240.0) - Front(i / 24.0)));
        Assert.True(maxStep < 0.06, $"Wetter springt nicht ({maxStep:0.000} in sechs Minuten)");

        var rain = Weather.At(1, 0.5, 15);
        Assert.True(rain.Raining && !rain.Snow && rain.Overcast >= 1 && rain.Precipitation >= 1, "volle Wetterlage: Regen, ganz bedeckt");
        Assert.True(rain.Thunder, "starker Regen über 12 °C gewittert");
        Assert.True(!Weather.At(1, 0.5, 8).Thunder, "kühler Regen ohne Gewitter");
        var snow = Weather.At(1, 0.5, -3);
        Assert.True(snow.Snowing && !snow.Thunder, "unter 1 °C Schnee, ohne Gewitter");
        var before = Weather.At((float)Weather.Threshold(0.5) - 0.05f, 0.5, 15);
        Assert.True(before.Precipitation == 0 && before.Overcast > 0.3f, "vor dem Regen ziehen schon Wolken auf");
        Assert.True(Weather.At(1, 0.5, 15, WeatherForce.Clear) == WeatherState.Clear, "klar erzwungen");
        Assert.True(Weather.At(0, 0.5, 15, WeatherForce.Storm) is { Thunder: true, Precipitation: 1 }, "Gewitter erzwungen");

        Assert.True(!Weather.StopsRain(BlockIds.Air) && !Weather.StopsRain(BlockIds.TallGrass) && !Weather.StopsRain(BlockIds.Torch) && !Weather.StopsRain(BlockIds.Flax0),
            "Luft, Gras, Fackel und Pflanzen halten keinen Regen ab");
        Assert.True(Weather.StopsRain(BlockIds.Stone) && Weather.StopsRain(BlockIds.Leaves) && Weather.StopsRain(BlockIds.Water), "Stein, Laub, Wasser fangen ihn");
        Assert.True(Weather.HoldsSnow(BlockIds.Stone) && Weather.HoldsSnow(BlockIds.Leaves) && !Weather.HoldsSnow(BlockIds.Water) && !Weather.HoldsSnow(BlockIds.SnowLayer),
            "Schnee liegt auf Stein und Laub, nicht auf Wasser und nicht doppelt");
        var layer = BlockRegistry.Get(BlockIds.SnowLayer);
        Assert.True(!layer.Solid && layer.Replaceable && layer.Box.Y1 == 2 && layer.Render == RenderKind.Model
            && Selfcraft.Core.Meshing.Models.Block(BlockIds.SnowLayer) is [{ Y1: 2 }], "Schneeschicht: dünn, begehbar, beim Bauen ersetzt");
    }

    [Test]
    public static void RainDousesFiresWatersFieldsAndSnowSettlesAndMelts()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 60,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            Assert.True(!a.Weather.Raining, "ohne natürliches Wetter (Tests) ist es klar");

            // Eine freie Stelle neben dem Spieler unter freiem Himmel
            var spot = feet.Offset(3, 0, 0);
            int top = Weather.CoverY(a.World, spot.X, spot.Z);
            var ground = new BlockPos(spot.X, top, spot.Z);
            var fire = ground.Offset(0, 1, 0);
            server.SetBlocks((ground, BlockIds.Stone), (fire, BlockIds.Air), (fire.Offset(0, 1, 0), BlockIds.Air));
            server.LightCampfireForTest(fire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuerstelle brennt");

            a.SendChat("/wetter gewitter");
            Assert.Eventually(() => a.Weather is { Raining: true, Thunder: true }, Pump, "Spiel erfährt vom Gewitter");
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire && !server.CampfireLitForTest(fire), Pump, "Regen löscht die Feuerstelle", timeoutMs: 30000);

            // Unter einem Dach brennt sie weiter
            server.SetBlocks((fire.Offset(0, 3, 0), BlockIds.Planks));
            server.LightCampfireForTest(fire);
            Thread.Sleep(3000);
            Pump();
            Assert.True(server.CampfireLitForTest(fire), "unter dem Dach brennt sie weiter");
            server.SetBlocks((fire, BlockIds.Air), (fire.Offset(0, 3, 0), BlockIds.Air));

            // Acker unter freiem Himmel: Regen gießt, ohne Regen trocknet er aus
            var field = ground;
            server.SetBlocks((field, Soil.Farmland(2)));
            Assert.Eventually(() => Soil.IsFarmland(a.World.GetBlock(field)), Pump, "Acker");
            if (Farming.WaterDistance(a.World, field) <= 0)
            {
                server.WeatherForce = WeatherForce.Clear; // direkt im Takt, vor dem Vorspulen (Chat käme später an)
                server.AdvanceFarmlandForTest(field, 14 * 24, temperature: 20);
                Assert.Eventually(() => server.SoilDetailsAt(field) is { Moisture: < 0.1 }, Pump, "ohne Regen trocken");
                server.WeatherForce = WeatherForce.Rain;
                Assert.Eventually(() => a.Weather.Raining, Pump, "Regen");
                server.AdvanceFarmlandForTest(field, 6, temperature: 20);
                Assert.Eventually(() => server.SoilDetailsAt(field) is { Moisture: > 0.9 }, Pump, "Regen gießt den Acker");
            }
            server.SetBlocks((field, BlockIds.Stone));

            // Bei Frost schneit es; der Schnee legt sich auf freie Blöcke und taut bei Wärme
            server.AirTemperatureForTest = -5;
            a.SendChat("/wetter regen");
            Assert.Eventually(() => a.Weather is { Snowing: true, Thunder: false }, Pump, "bei Frost Schnee statt Regen");
            // Hohes Gras an einer freien Stelle: der Schnee deckt es zu, beim Tauen kommt es wieder hervor
            var grassAt = new BlockPos(ground.X, ground.Y + 1, ground.Z);
            server.SetBlocks((ground, BlockIds.Grass), (grassAt, BlockIds.TallGrass));
            Assert.Eventually(() => a.World.GetBlock(grassAt) == BlockIds.TallGrass, Pump, "hohes Gras");
            server.SettleSnowForTest(feet, 6);
            Assert.Eventually(() => a.World.GetBlock(grassAt) == BlockIds.SnowLayer, Pump, "Schnee deckt das Gras zu");
            int Snowed()
            {
                int n = 0;
                for (int dz = -6; dz <= 6; dz++)
                for (int dx = -6; dx <= 6; dx++)
                {
                    int y = Weather.CoverY(a.World, feet.X + dx, feet.Z + dz);
                    if (a.World.GetBlock(feet.X + dx, y + 1, feet.Z + dz) == BlockIds.SnowLayer) n++;
                }
                return n;
            }
            Assert.Eventually(() => Snowed() > 60, Pump, "Schnee liegt rings um den Spieler");
            server.AirTemperatureForTest = 10;
            server.WeatherForce = WeatherForce.Clear;
            server.SettleSnowForTest(feet, 6);
            Assert.Eventually(() => Snowed() == 0, Pump, "bei Wärme taut er");
            Assert.Eventually(() => a.World.GetBlock(grassAt) == BlockIds.TallGrass, Pump, "das Gras ist wieder da");
            Assert.True(Weather.Buries(BlockIds.TallGrass) && Weather.Buries(BlockIds.Flax0, BlockIds.Grass) && !Weather.Buries(BlockIds.Water)
                && !Weather.Buries(BlockIds.Wheat0, Soil.Farmland(2)), "Gras und wilder Flachs zugedeckt, Wasser und Feldfrüchte auf dem Acker nicht");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
