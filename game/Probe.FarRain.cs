using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Regen und Schnee in der Ferne: Bilder aus trockener Gegend bei Tag, Dämmerung und Nacht, Schneefall, hinlaufen und was es kostet.</summary>
public partial class Probe
{
    private async Task FarLandRain(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter natur");
        server.NaturalWeatherForTest = true;
        await Until(() => s.Client.NaturalWeather, 10, "natürliches Wetter");
        Note($"Fernregen: Fernsicht {s.FarLand.Distance}, Sichtweite {s.Client.ViewDistance}, Regeln {(s.Client.Rules.Seasons ? "mit" : "ohne")} Jahreszeiten");

        // ---- Regen aus trockener Gegend, am Tag ----
        double day = await SetDay(s, 4, 11, 0.78f);
        var spot = DrySpot(s, home, day);
        Note($"Fernregen: trockener Platz bei ({spot.X}, {spot.Z}), Höhe {spot.Height}, Regen bei Richtung {spot.Yaw:0.00}: {spot.Score:0.00}");
        var stand = new Vec3d(spot.X + 0.5, spot.Height + RainLift, spot.Z + 0.5);
        await ReachFar(s, stand);
        await RainReady(s);
        Note($"Fernregen: Klimakarte beim Server in {server.ClimateMapMillisForTest:0} ms (Hintergrund)");
        Note($"Fernregen: hier {s.Client.Weather.Precipitation:0.00} Niederschlag, Karte {s.Client.ClimateMap!.Size} x {s.Client.ClimateMap.Size} zu {s.Client.ClimateMap.Step}, "
            + $"Tabelle {s.FarRain.BuildForTest:0.0} ms im Hintergrund, Hochladen {s.FarRain.UploadForTest:0.00} ms, stärkste Trübung {s.FarRain.PanoramaForTest.Strongest:0.00}");
        NoteRain(s, spot.Yaw);
        await RainShots(s, "fernregen_tag", spot.Yaw, 0.08);
        await FarShot(s, "fernregen_tag_links", spot.Yaw + 0.9, 0.05);
        await FarShot(s, "fernregen_tag_rechts", spot.Yaw - 0.9, 0.05);
        await FarShot(s, "fernregen_tag_weg", spot.Yaw + Math.PI, 0.05);

        // ---- Kosten: derselbe Blick mit und ohne ----
        await MeasureFarRain(s, spot.Yaw);

        // ---- Dämmerung und Nacht ----
        await SetDay(s, 4, 18.7, 0.78f);
        await Seconds(1);
        await RainReady(s);
        await RainShots(s, "fernregen_abend", spot.Yaw, 0.08);
        double west = Math.PI / 2; // Blick zur sinkenden Sonne (−X)
        await FarShot(s, "fernregen_abend_sonne", west, 0.08);
        await SetDay(s, 4, 23, 0.8f);
        await Seconds(1);
        await RainReady(s);
        await FarShot(s, "fernregen_nacht", spot.Yaw, 0.1);

        // ---- Hinlaufen: Dort regnet es wirklich ----
        day = await SetDay(s, 4, 11, 0.78f);
        await Seconds(1);
        var field = FieldNow(s);
        var there = Toward(spot, field);
        Note($"Fernregen: Ziel ({there.X:0}, {there.Z:0}), {there.Far:0} Blöcke weit, Karte dort {there.Rain:0.00}");
        await ReachFar(s, new Vec3d(there.X, gen.SurfaceHeight((int)there.X, (int)there.Z) + 14, there.Z));
        await Until(() => s.Client.Weather.Precipitation > 0.15f, 20, "am Ziel regnet es");
        Note($"Fernregen: am Ziel {s.Client.Weather.Precipitation:0.00} Niederschlag (Schnee {s.Client.Weather.Snow}), Karte hatte {there.Rain:0.00} gesagt");
        await Until(() => s.Weather.Precipitation > s.Client.Weather.Precipitation - 0.03f, 20, "Tropfen da");
        await RainReady(s);
        await FarShot(s, "fernregen_mittendrin", spot.Yaw, 0.08);

        // ---- Schneefall ----
        day = await SetDay(s, 0, 10, 0.8f);
        var snow = DrySpot(s, home, day, snow: true);
        Note($"Fernregen: Schnee, trockener Platz bei ({snow.X}, {snow.Z}), Richtung {snow.Yaw:0.00}: {snow.Score:0.00}");
        await ReachFar(s, new Vec3d(snow.X + 0.5, snow.Height + RainLift, snow.Z + 0.5));
        await RainReady(s);
        float snowShare = s.FarRain.PanoramaForTest.SnowShare;
        Note($"Fernregen: hier {s.Client.Weather.Precipitation:0.00} Niederschlag, Schnee-Anteil ringsum {snowShare:0.00}");
        NoteRain(s, snow.Yaw);
        await RainShots(s, "fernregen_schnee", snow.Yaw, 0.08);
        await FarShot(s, "fernregen_schnee_2", snow.Yaw + 0.9, 0.04);

        server.NaturalWeatherForTest = false;
        ClearDay(s);
        s.Client.SendChat("/monat 5");
        await ReachPlace(s, home);
    }

    /// <summary>So hoch über dem Boden steht der Spieler auf einer Säule, damit nichts Nahes den Blick verstellt.</summary>
    private const int RainLift = 30;

    /// <summary>Derselbe Blick mit und ohne Regen in der Ferne.</summary>
    private async Task RainShots(GameSession s, string name, double yaw, double pitch)
    {
        await FarShot(s, name, yaw, pitch);
        s.FarRain.HiddenForTest = true;
        await FarShot(s, name + "_ohne", yaw, pitch);
        s.FarRain.HiddenForTest = false;
    }

    /// <summary>Was die Tabelle in Blickrichtung hält: Trübung bis zu einigen Entfernungen.</summary>
    private void NoteRain(GameSession s, double yaw)
    {
        var p = s.FarRain.PanoramaForTest;
        int a = ((int)Math.Round(Math.Atan2(-Math.Sin(yaw), -Math.Cos(yaw)) / Math.Tau * RainPanorama.Azimuths) + RainPanorama.Azimuths) % RainPanorama.Azimuths;
        Note("Fernregen: in Blickrichtung " + string.Join(", ", new[] { 20, 32, 40, 48, 56, 63 }.Select(ring =>
        {
            int i = (ring * RainPanorama.Azimuths + a) * 4;
            return $"bis {RainPanorama.RingDistance(ring, p.Far):0}: Regen {p.Values[i]:0.00} Wolke {p.Values[i + 3]:0.00}";
        })));
    }

    /// <summary>Die Uhr auf einen Tag im Monat <paramref name="month"/> (0 = Januar) um <paramref name="hour"/> Uhr mit Wetterlage nahe <paramref name="front"/> am Ort des Spielers.</summary>
    private async Task<double> SetDay(GameSession s, int month, double hour, float front)
    {
        var cal = s.Client.Calendar;
        int year = cal.Day - cal.DayOfYear, first = year + month * cal.DaysPerMonth;
        if (first <= cal.Day) first += cal.DaysPerYear;
        double best = 0, off = 10;
        var (at, field) = (s.Player.WorldPosition, s.Server!.WeatherField);
        double Front(double t) => field.Front(at.X, at.Z, t);
        for (int years = 0; years < 40; years++)
        for (int d = 0; d < cal.DaysPerMonth; d++)
        {
            double t = first + years * cal.DaysPerYear + d + hour / 24;
            if (Math.Abs(Front(t) - front) < off) (best, off) = (t, Math.Abs(Front(t) - front));
            if (off < 0.006) { years = 40; break; }
        }
        s.Server!.SetTotalDaysForTest(best);
        await Until(() => Math.Abs(s.Client.Calendar.TotalDays - best) < 0.05, 10, "Uhr gestellt");
        Note($"Fernregen: {cal.DayOfMonth}. {cal.MonthName} {cal.ClockText}, Wetterlage hier {Front(best):0.00}");
        return best;
    }

    private async Task RainReady(GameSession s)
    {
        await Until(() => s.Client.ClimateMap is { } m && Math.Abs(s.Player.WorldPosition.X - m.CenterX) <= m.Step * GameClient.ClimateMapSlack
            && Math.Abs(s.Player.WorldPosition.Z - m.CenterZ) <= m.Step * GameClient.ClimateMapSlack, 60, "Klimakarte");
        await Seconds(0.6);
        s.FarRain.AgainForTest();
        await Seconds(0.1);
        await Until(() => s.FarRain.ReadyForTest, 20, "Regen in der Ferne gerechnet");
        await Seconds(0.3);
    }

    private static RainField FieldNow(GameSession s) => RainField.Of(s.Client.ClimateMap!, s.Client.WeatherField!, s.Client.Calendar, s.Client.Rules.Seasons, s.Client.Rules.HarshWinters,
        s.Client.NaturalWeather, s.Client.ForcedWeather, s.Client.WeatherSpell);

    /// <summary>Ein Platz, an dem es nicht regnet (auch 250 Blöcke ringsum nicht), aber in einer Richtung viel.</summary>
    private const int CloudRoom = 260;

    private (int X, int Z, int Height, double Yaw, double Score) DrySpot(GameSession s, Vec3d home, double day, bool snow = false)
    {
        var gen = s.Server!.Generator;
        var cal = s.Client.Calendar;
        var calendar = new GameCalendar(cal.DayLengthMinutes, cal.DaysPerMonth) { TotalDays = day };
        var field = s.Server!.WeatherField;
        var climate = s.Server!.Climate;
        var known = new Dictionary<(int, int), (float Rain, bool Snow, int Height, bool Flooded)>();
        (float Rain, bool Snow, int Height, bool Flooded) At(int x, int z)
        {
            var key = (x >> 6, z >> 6);
            if (known.TryGetValue(key, out var v)) return v;
            int px = (key.Item1 << 6) + 32, pz = (key.Item2 << 6) + 32;
            var g = gen.GroundAt(px, pz);
            var w = Weather.At(field.Front(px, pz, day), gen.Rain(px, pz, g.Height) / 255, climate.Temperature(px, g.Height + 1, pz, calendar));
            return known[key] = (w.Precipitation, w.Snow, g.Height, g.Flooded);
        }
        var best = (X: (int)home.X, Z: (int)home.Z, Height: 130, Yaw: 0.0, Score: 0.0, Total: 0.0);
        for (int dz = -6144; dz <= 6144; dz += 256)
        for (int dx = -6144; dx <= 6144; dx += 256)
        {
            int x = (int)home.X + dx, z = (int)home.Z + dz;
            var here = At(x, z);
            if (here.Rain > 0 || here.Flooded || here.Height < WorldConstants.SeaLevel + 2 || here.Height + RainLift > CloudRoom) continue;
            if (Enumerable.Range(0, 8).Any(i => At(x + (int)(250 * Math.Sin(i * Math.PI / 4)), z + (int)(250 * Math.Cos(i * Math.PI / 4))).Rain > 0)) continue;
            var sums = new double[24];
            for (int a = 0; a < sums.Length; a++)
            {
                double angle = a * Math.Tau / sums.Length, block = 0;
                for (int d = 150; d <= 2400; d += 150)
                {
                    var p = At(x + (int)(d * Math.Sin(angle)), z + (int)(d * Math.Cos(angle)));
                    // Von weitem gesehen: Nah darf es nicht regnen, zählen tut, was weiter draußen fällt
                    if (d < 450) block += p.Rain * 8;
                    else if (!snow || p.Snow) sums[a] += p.Rain * (d < 1800 ? 1 : 0.5);
                    // Berge davor verdecken alles dahinter
                    if (p.Height > here.Height + RainLift + d * 0.03) block += 1;
                }
                sums[a] /= 1 + block;
            }
            int top = Enumerable.Range(0, sums.Length).MaxBy(a => sums[a]);
            double wide = sums[top] + sums[(top + 1) % sums.Length] + sums[(top + sums.Length - 1) % sums.Length];
            double total = wide * (1 + Math.Min(40, here.Height - WorldConstants.SeaLevel) / 80.0);
            if (total <= best.Total) continue;
            double to = top * Math.Tau / sums.Length;
            // Freier Blick aus der Nähe, auch etwas zu den Seiten
            int eye = gen.SurfaceHeight(x, z) + RainLift;
            if (new[] { -0.5, -0.25, 0, 0.25, 0.5 }.Any(side => Enumerable.Range(1, 40).Any(i =>
                    gen.SurfaceHeight(x + (int)(i * 10 * Math.Sin(to + side)), z + (int)(i * 10 * Math.Cos(to + side))) > eye - 6 + i * 0.3)))
                continue;
            best = (x, z, gen.SurfaceHeight(x, z), Math.Atan2(-Math.Sin(to), -Math.Cos(to)), wide, total);
        }
        return (best.X, best.Z, best.Height, best.Yaw, best.Score);
    }

    /// <summary>Die nächste Stelle mit kräftigem Regen in Blickrichtung des Platzes.</summary>
    private static (double X, double Z, double Far, float Rain) Toward((int X, int Z, int Height, double Yaw, double Score) spot, RainField field)
    {
        var best = (X: (double)spot.X, Z: (double)spot.Z, Far: 0.0, Rain: 0f);
        for (int d = 300; d <= 2600; d += 50)
        {
            double x = spot.X - Math.Sin(spot.Yaw) * d, z = spot.Z - Math.Cos(spot.Yaw) * d;
            float rain = field.Sample(x, z).Rain;
            if (rain > best.Rain + 0.05f) best = (x, z, d, rain);
            if (best.Rain > 0.35f) break;
        }
        return best;
    }

    /// <summary>Was der Regen in der Ferne die Grafikkarte kostet: derselbe Blick abwechselnd mit und ohne.</summary>
    private async Task MeasureFarRain(GameSession s, double yaw)
    {
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        try
        {
            var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
            layers.ForEach(l => l.Visible = false);
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, 0.08);
            await Seconds(1);
            Note($"Fernregen: {RenderingServer.GetVideoAdapterName()}, Fenster {GetViewport().GetVisibleRect().Size}");
            var with = new List<double>();
            var without = new List<double>();
            await MeasureLoad(viewport, 1);
            for (int i = 0; i < 5; i++)
            {
                s.FarRain.HiddenForTest = false;
                await MeasureLoad(viewport, 0.3);
                var a = await MeasureLoad(viewport, 1.2);
                s.FarRain.HiddenForTest = true;
                await MeasureLoad(viewport, 0.3);
                var b = await MeasureLoad(viewport, 1.2);
                Note($"Fernregen: mit {a}");
                Note($"Fernregen: ohne {b}");
                with.Add(a.Gpu);
                without.Add(b.Gpu);
            }
            s.FarRain.HiddenForTest = false;
            with.Sort();
            without.Sort();
            Note($"Fernregen: Grafikkarte mit {with[2]:0.000} ms, ohne {without[2]:0.000} ms, Unterschied {with[2] - without[2]:0.000} ms (Mitte aus fünf)");
            layers.ForEach(l => l.Visible = true);
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
    }
}
