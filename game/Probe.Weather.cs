using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using CoreWeather = Selfcraft.Core.Time.Weather;

namespace Selfcraft.Game;

/// <summary>
/// Grafik-Plan, Teil 9: Wetter im Bild. Klarer Mittag zum Vergleich, Regen über der Wiese, unter einem Bretterdach (darunter fällt
/// nichts), Gewitter mit Blitz, Schnee fällt und bleibt liegen, danach taut er wieder.
/// </summary>
public partial class Probe
{
    private async Task WeatherSeries(GameSession s)
    {
        var server = s.Server!;
        var weather = s.Weather;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        const double meadow = 2.4 + Math.PI, shore = 2.4;

        string WeatherNote() =>
            $"Niederschlag {weather.Precipitation:0.00}, Decke {weather.Overcast:0.00}, Schnee {weather.SnowShare:0.00}, Nässe {weather.Wetness:0.00}, Deckkarte fertig {weather.CoverReady}";

        async Task View(Vec3d at, double yaw, double pitch, string name)
        {
            s.Player.Teleport(at);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(1.2);
            Shot(name);
        }

        s.Client.SendChat("/zeit 12");
        s.Client.SendChat("/wetter klar");
        await Seconds(1);

        // Bretterdach auf vier Pfosten, fünf Blöcke vor dem Spieler (in Richtung +X)
        var roof = new List<(BlockPos, ushort)>();
        for (int a = 5; a <= 9; a++)
        for (int sd = -2; sd <= 2; sd++)
        {
            for (int up = 0; up <= 3; up++) roof.Add((At(a, sd, up), BlockIds.Air));
            roof.Add((At(a, sd, 4), BlockIds.Planks));
        }
        foreach (var (a, sd) in new[] { (5, -2), (5, 2), (9, -2), (9, 2) })
            for (int up = 0; up <= 3; up++) roof.Add((At(a, sd, up), BlockIds.Log));
        server.SetBlocks(roof.ToArray());
        await Seconds(1);

        await View(home, meadow, -0.1, "w1_klar");
        Note($"Wetter klar: {WeatherNote()}");
        s.Client.SendChat("/wetter regen");
        await Seconds(9);
        await View(home, meadow, -0.1, "w2_regen_wiese");
        Note($"Wetter im Regen: {WeatherNote()}");
        Note($"Deckkarte: {weather.CoverInfo}; Spieler {s.Player.WorldPosition.X:0.0} {s.Player.WorldPosition.Y:0.0} {s.Player.WorldPosition.Z:0.0}");
        await MeasureFps("Bildrate im Regen", 3, t => s.Player.Body.Yaw += t * 0.8);
        await View(new Vec3d(At(7, 0).X + 0.5, feet.Y, At(7, 0).Z + 0.5), -Math.PI / 2, 0.0, "w3_unter_dach");

        s.Client.SendChat("/wetter gewitter");
        await View(home, shore, 0.05, "w4_gewitter");
        if (s.GetViewport().GetCamera3D() is { } cam)
            weather.Strike(cam.GlobalPosition, new Godot.Vector3((float)-Math.Sin(shore), 0, (float)-Math.Cos(shore)));
        await Seconds(0.06);
        Shot("w5_blitz");
        Note($"Blitze: {weather.Bolts}, Gewitter vom Server {s.Client.Weather.Thunder}");

        server.AirTemperatureForTest = -6;
        s.Client.SendChat("/wetter regen");
        await Seconds(4);
        server.SettleSnowForTest(feet, 28);
        await Seconds(1.5);
        await View(home, meadow, -0.1, "w6_schnee");
        Note($"Wetter im Schnee: {WeatherNote()}");
        await MeasureFps("Bildrate im Schnee", 2, t => s.Player.Body.Yaw += t * 0.8);
        s.Client.SendChat("/wetter klar");
        await Seconds(11);
        await View(home, meadow, -0.1, "w7_schnee_liegt");
        int snowed = 0;
        for (int dz = -20; dz <= 20; dz++)
        for (int dx = -20; dx <= 20; dx++)
        {
            int y = CoreWeather.CoverY(s.Client.World, feet.X + dx, feet.Z + dz);
            if (s.Client.World.GetBlock(feet.X + dx, y + 1, feet.Z + dz) == BlockIds.SnowLayer) snowed++;
        }
        Note($"Schnee liegt auf {snowed} von 1681 Säulen; {WeatherNote()}");

        server.AirTemperatureForTest = null;
        server.SettleSnowForTest(feet, 28);
        await Seconds(1.5);
        await View(home, meadow, -0.1, "w8_getaut");
        s.Client.SendChat("/wetter natur");
        await Seconds(0.5);
    }
}
