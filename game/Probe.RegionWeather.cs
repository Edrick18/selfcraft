using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Wetter je Gegend: eine Front zieht heran (Wolkenwand, Wetterleuchten, Wind, Regen), Hagel, Dunst und Nebel, Polarlicht, und was das alles kostet.</summary>
public partial class Probe
{
    private async Task FarLandSkies(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter natur");
        server.NaturalWeatherForTest = true;
        await Until(() => s.Client.NaturalWeather && s.Client.WeatherField is not null, 10, "natürliches Wetter");
        string part = OS.GetEnvironment("WETTER_TEIL");
        bool Does(string name) => part.Length == 0 || part.Contains(name);

        if (Does("front")) await FrontComes(s, home);
        if (Does("hagel")) await HailFalls(s, home);
        if (Does("nebel")) await FogLies(s, home);
        if (Does("polar")) await NorthernLights(s, home);

        server.AirTemperatureForTest = null;
        server.NaturalWeatherForTest = false;
        ClearDay(s);
        s.Client.SendChat("/monat 5");
        await ReachPlace(s, home);
    }

    private static string SkyNote(GameSession s) =>
        $"Niederschlag {s.Client.Weather.Precipitation:0.00}, Decke {s.Client.Weather.Overcast:0.00}, Gewitter {s.Client.Weather.Thunder}, Hagel {s.Client.Weather.Hail:0.00}, Trübung {s.Client.Weather.Haze:0.00}, "
        + $"Wind {s.Client.Wind.Strength:0.00}, Polarlicht {s.Client.Aurora:0.00}, Sicht {s.Skies.SightEnd:0}";

    private async Task FrontComes(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        var (gen, field) = (server.Generator, server.WeatherField);
        // Ein Platz mit freiem Blick, an dem im Sommer ein Gewitter aufzieht: davor ein halber Tag trocken
        var cal = s.Client.Calendar;
        int first = cal.Day - cal.DayOfYear + 6 * cal.DaysPerMonth;
        var best = (X: 0, Z: 0, T: 0.0, Score: -1.0);
        for (int dz = -3000; dz <= 3000; dz += 600)
        for (int dx = -3000; dx <= 3000; dx += 600)
        {
            int x = (int)home.X + dx, z = (int)home.Z + dz;
            var g = gen.GroundAt(x, z);
            if (g.Flooded || g.Height < WorldConstants.SeaLevel + 4 || g.Height > 190) continue;
            double rain = gen.Rain(x, z, g.Height) / 255.0;
            for (int d = 0; d < 2 * cal.DaysPerMonth; d++)
            for (double hour = 11; hour <= 17; hour += 1)
            {
                double t = first + d + hour / 24;
                double P(double at) => (field.Front(x, z, at) - Weather.Threshold(rain)) / 0.2;
                if (P(t) is < 0.05 or > 0.5 || P(t + 0.07) < 0.95 || P(t - 0.1) > -0.5) continue;
                double way = WeatherField.Heading(t), free = 0;
                for (int i = 2; i <= 30; i++)
                    if (gen.SurfaceHeight(x + (int)(i * 14 * Math.Sin(way)), z + (int)(i * 14 * Math.Cos(way))) < g.Height + 24) free++;
                double score = P(t + 0.07) - P(t - 0.1) + free * 0.1;
                if (score > best.Score) best = (x, z, t, score);
            }
        }
        if (best.Score < 0) { Fail("keine Front gefunden"); return; }
        double yaw = WeatherField.Heading(best.T) + Math.PI; // gegen den Wind: Dort kommt sie her
        var stand = new Vec3d(best.X + 0.5, gen.SurfaceHeight(best.X, best.Z) + RainLift, best.Z + 0.5);
        server.SetTotalDaysForTest(best.T - 0.12);
        await ReachFar(s, stand);
        int n = 0;
        foreach (double hours in new[] { -4.5, -3, -2, -1.2, -0.5, 0.2, 1.0 })
        {
            server.SetTotalDaysForTest(best.T + hours / 24);
            await Seconds(1.6);
            s.Weather.SettleForTest();
            await RainReady(s);
            s.Weather.SettleForTest();
            await Seconds(0.4);
            Note($"Front {hours:0.0} h: {cal.ClockText}, Lage {field.Front(stand.X, stand.Z, cal.TotalDays):0.00}, Böe {field.Gust(stand.X, stand.Z, cal.TotalDays):0.00}, {SkyNote(s)}, Zug der Wolken {s.FarRain.Pull.Length():0.00}");
            await FarShot(s, $"front_{++n}", yaw, 0.12);
            if (n == 2) await FarShot(s, "front_2_seite", yaw + 1.1, 0.12);
            if (n == 2) await FarShot(s, "front_2_weg", yaw + Math.PI, 0.12);
        }
        // ---- Kosten: die Wand am Horizont, mit und ohne
        server.SetTotalDaysForTest(best.T - 3 / 24.0);
        await Seconds(1.6);
        s.Weather.SettleForTest();
        await RainReady(s);
        await Compare(s, "Wolkenwand", yaw, 0.12, on => s.FarRain.HiddenForTest = !on);

        // ---- Wetterleuchten am Tag, abends und nachts
        async Task Flares(string name, double hour)
        {
            server.SetTotalDaysForTest(best.T + hour / 24);
            await Seconds(1.6);
            await RainReady(s);
            s.Weather.SettleForTest();
            await FarShot(s, name + "_dunkel", yaw, 0.12);
            for (int i = 0; i < 3; i++)
            {
                s.FarRain.FlareForTest(yaw + (i - 1) * 0.35, 1100 + 500 * i);
                await Frame();
                await Frame();
                Shot($"{name}_{i}");
                await Seconds(0.8);
            }
        }
        await Flares("leuchten_tag", -3);
        // dieselbe Front bei Nacht: ein anderer Tag, an dem sie nachts steht
        double night = Enumerable.Range(0, 400).Select(i => first + i * 0.5 + 22.5 / 24 - Math.Floor(i * 0.5 % 1)).Select(t => Math.Floor(t) + 22.5 / 24)
            .MaxBy(t => { double w = WeatherField.Heading(t); return field.Front(stand.X + 1500 * Math.Sin(w), stand.Z + 1500 * Math.Cos(w), t) - 1.2 * Math.Max(0.55, field.Front(stand.X, stand.Z, t)); });
        yaw = WeatherField.Heading(night) + Math.PI;
        best.T = night;
        await Flares("leuchten_nacht", 0);
        Note($"Wetterleuchten: {s.FarRain.FlaresForTest} Blitze in der Ferne");
        int before = s.FarRain.FlaresForTest;
        await Seconds(12);
        Note($"Wetterleuchten: von selbst {s.FarRain.FlaresForTest - before} in 12 s");
    }

    private async Task HailFalls(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        s.Client.SendChat("/monat 7");
        s.Client.SendChat("/zeit 14");
        server.AirTemperatureForTest = 22;
        s.Client.SendChat("/wetter klar");
        await ReachPlace(s, home);
        await Seconds(1);
        s.Client.SendChat("/wetter hagel");
        await Until(() => s.Client.Weather.Hailing, 10, "es hagelt");
        s.Weather.SettleForTest();
        await Seconds(2);
        Note($"Hagel: {SkyNote(s)}, liegt {s.Client.HailStones:0.00}");
        foreach (var (name, yaw, pitch) in new[] { ("hagel_1", 2.4 + Math.PI, -0.1), ("hagel_2", 2.4 + Math.PI, -0.7), ("hagel_3", 2.4, -0.25) })
        {
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
            await Seconds(0.4);
            Shot(name);
        }
        await Until(() => s.Audio.BedLevel(Core.Audio.Sound.LoopHail) > 0.2f, 10, "Hagel prasselt");
        await Compare(s, "Hagel", 2.4 + Math.PI, -0.2, on => s.Weather.HailHiddenForTest = !on);
        s.Client.SendChat("/wetter klar");
        await Seconds(2);
        s.Weather.SettleForTest();
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (2.4 + Math.PI, -0.6);
        await Seconds(1);
        Note($"Hagel liegt: {SkyNote(s)}, liegt {s.Client.HailStones:0.00}");
        Shot("hagel_liegt");
        server.AirTemperatureForTest = null;
    }

    private async Task FogLies(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        s.Client.SendChat("/monat 10");
        s.Client.SendChat("/wetter klar");
        await ReachPlace(s, home);
        var high = home + new Vec3d(0, RainLift, 0);
        foreach (var (name, hour) in new[] { ("morgen", 7.4), ("mittag", 12.0), ("abend", 17.3), ("nacht", 23.0) })
        {
            s.Client.SendChat("/zeit " + ((int)hour));
            s.Client.SendChat("/wetter nebel");
            await Seconds(1.6);
            server.SetTimeOfDayForTest(hour);
            await Seconds(1.2);
            s.Weather.SettleForTest();
            await Seconds(0.4);
            Note($"Nebel {name}: {SkyNote(s)}");
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (2.4 + Math.PI, 0);
            await Seconds(0.3);
            Shot("nebel_" + name);
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (hour < 12 ? -Math.PI / 2 : hour < 14 ? Math.PI : Math.PI / 2, 0.15);
            await Seconds(0.3);
            Shot($"nebel_{name}_sonne");
        }
        // Dunst aus dem Feld: ein Tag, an dem er hier mittelstark steht
        s.Client.SendChat("/wetter natur");
        double rain = server.Generator.Rain((int)home.X, (int)home.Z, (int)home.Y) / 255.0;
        double now = Math.Floor(server.TotalDays);
        foreach (float want in new[] { 0.25f, 0.5f })
        {
            double t = Enumerable.Range(1, 4000).Select(i => now + i * 0.25 / 6).MinBy(t =>
            {
                double hour = (t - Math.Floor(t)) * 24;
                return Math.Abs(Weather.At(server.WeatherField, home.X, home.Z, t, rain, 12).Haze - want) + (hour is < 9 or > 15 ? 1 : 0);
            });
            server.SetTotalDaysForTest(t);
            await ReachFar(s, high);
            await Seconds(2);
            s.Weather.SettleForTest();
            await RainReady(s);
            Note($"Dunst {want:0.00}: {s.Client.Calendar.ClockText} {SkyNote(s)}");
            await FarShot(s, $"dunst_{want * 100:0}", 2.4 + Math.PI, 0.05);
            await FarShot(s, $"dunst_{want * 100:0}_b", 2.4, 0.05);
        }
        await ReachPlace(s, home);
    }

    private async Task NorthernLights(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        s.Client.SendChat("/monat 1");
        s.Client.SendChat("/wetter polarlicht");
        var high = home + new Vec3d(0, RainLift, 0);
        server.SetTimeOfDayForTest(23);
        await ReachFar(s, high);
        await Until(() => s.Client.Aurora > 0.9f, 10, "Polarlicht");
        s.Weather.SettleForTest();
        await Seconds(1);
        Note($"Polarlicht: {SkyNote(s)}");
        foreach (var (name, yaw, pitch) in new[] { ("polar_nord", 0.0, 0.35), ("polar_nord_hoch", 0.0, 0.9), ("polar_ost", -Math.PI / 2, 0.4), ("polar_sued", Math.PI, 0.35), ("polar_boden", 0.3, 0.05) })
            await FarShot(s, name, yaw, pitch);
        await Seconds(6);
        await FarShot(s, "polar_nord_spaeter", 0, 0.35);
        // ganz oben: kalter Norden aus dem Feld, wie hell es in den Nächten eines Monats steht
        var field = server.WeatherField;
        Note("Polarlicht je Nacht bei −8 °C im Mittel: " + string.Join(" ", Enumerable.Range(0, 14).Select(i => $"{field.Aurora(-8, Math.Floor(server.TotalDays) + i + 0.98):0.0}")));
        await Compare(s, "Polarlicht", 0, 0.5, on => s.Skies.AuroraHiddenForTest = !on);
        GameSettings.Set(GameOptions.Clouds, 1);
        await Seconds(0.5);
        await FarShot(s, "polar_nord_einfach", 0, 0.35);
        await Compare(s, "Polarlicht, einfache Wolken", 0, 0.5, on => s.Skies.AuroraHiddenForTest = !on);
        GameSettings.Set(GameOptions.Clouds, 2);
        s.Client.SendChat("/wetter natur");
    }

    /// <summary>Derselbe Blick abwechselnd mit und ohne: was es die Grafikkarte kostet (Mitte aus fünf).</summary>
    private async Task Compare(GameSession s, string what, double yaw, double pitch, Action<bool> set)
    {
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        try
        {
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
            await MeasureLoad(viewport, 1);
            List<double> with = [], without = [], cpu = [], cpuWithout = [];
            for (int i = 0; i < 5; i++)
            {
                set(true);
                await MeasureLoad(viewport, 0.3);
                var a = await MeasureLoad(viewport, 1);
                set(false);
                await MeasureLoad(viewport, 0.3);
                var b = await MeasureLoad(viewport, 1);
                (with, without) = ([.. with, a.Gpu], [.. without, b.Gpu]);
                (cpu, cpuWithout) = ([.. cpu, a.Cpu], [.. cpuWithout, b.Cpu]);
            }
            set(true);
            double Mid(List<double> v) => v.Order().ElementAt(2);
            Note($"Kosten {what}: Grafikkarte mit {Mid(with):0.000} ms, ohne {Mid(without):0.000} ms, Unterschied {Mid(with) - Mid(without):0.000} ms; Zeichnen CPU mit {Mid(cpu):0.00}, ohne {Mid(cpuWithout):0.00} ms");
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
    }
}
