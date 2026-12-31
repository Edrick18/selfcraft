using System.Diagnostics;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wetter je Gegend: Lagen ziehen als Felder über die Welt, nur aus Zeit, Ort und Startzahl.</summary>
public static class WeatherFieldTests
{
    private const double X = 512_000, Z = 512_000;
    private static double Wet => Weather.Threshold(0.5);

    [Test]
    public static void EveryoneReckonsTheSameWeather()
    {
        WeatherField a = new(WeatherField.SeedOf(4711)), b = new(WeatherField.SeedOf(4711)), other = new(WeatherField.SeedOf(4712));
        int differs = 0;
        for (int i = 0; i < 500; i++)
        {
            double x = X + i * 37, z = Z - i * 91, t = 130 + i * 0.31;
            Assert.Equal(a.Front(x, z, t), b.Front(x, z, t), "gleiche Startzahl, gleiches Wetter");
            if (System.Math.Abs(a.Front(x, z, t) - other.Front(x, z, t)) > 0.05) differs++;
        }
        Assert.True(differs > 350, $"andere Welt, anderes Wetter ({differs} von 500)");
    }

    /// <summary>Im Mittel regnet es so oft wie zuvor mit der einen Lage für die ganze Welt: etwa 37, 23 und 12 % der Zeit über den drei Schwellen.</summary>
    [Test]
    public static void ItRainsAsOftenAsBefore()
    {
        int[] over = [0, 0, 0];
        const int n = 40_000;
        for (int seed = 0; seed < 4; seed++)
        {
            var field = new WeatherField(seed * 77 + 1);
            for (int i = 0; i < n / 4; i++)
            {
                float v = field.Front(i % 37 * 3100, i / 37 % 41 * 2700, i * 0.173);
                if (v > 0.6) over[0]++;
                if (v > 0.72) over[1]++;
                if (v > 0.84) over[2]++;
            }
        }
        double[] share = [100.0 * over[0] / n, 100.0 * over[1] / n, 100.0 * over[2] / n];
        Assert.True(share[0] is > 34 and < 40 && share[1] is > 20.5 and < 25 && share[2] is > 10 and < 13.5, $"{share[0]:0.0} {share[1]:0.0} {share[2]:0.0} %");
        // auch an einem festen Ort über die Jahre
        var one = new WeatherField(5);
        double here = 100.0 * Enumerable.Range(0, n).Count(i => one.Front(X, Z, i * 0.108) > 0.72) / n;
        Assert.True(here is > 18 and < 28, $"an einem Ort {here:0.0} %");
    }

    /// <summary>Hier Regen, zwei Kilometer weiter Sonne; nebenan ist es aber dasselbe Wetter.</summary>
    [Test]
    public static void RainHereAndSunTwoKilometresOn()
    {
        var field = new WeatherField(5);
        double Also(double far)
        {
            int here = 0, both = 0;
            for (int i = 0; i < 40_000; i++)
            {
                double t = i * 0.31, way = i * 2.4;
                if (field.Front(X, Z, t) <= Wet) continue;
                here++;
                if (field.Front(X + far * System.Math.Cos(way), Z + far * System.Math.Sin(way), t) > Wet) both++;
            }
            return (double)both / here;
        }
        double near = Also(150), two = Also(2000), wide = Also(8000);
        Assert.True(near > 0.85, $"150 Blöcke weiter fast immer auch ({near:0.00})");
        Assert.True(two < 0.55, $"zwei Kilometer weiter meist nicht ({two:0.00})");
        Assert.True(wide < 0.35, $"acht Kilometer weiter unabhängig ({wide:0.00})");
    }

    [Test]
    public static void WeatherTravelsWithTheWind()
    {
        var field = new WeatherField(9);
        for (double t = 3; t < 60; t += 0.73)
        {
            // Der Weg ist die Summe der Geschwindigkeit, und die zeigt dorthin, wohin der Wind weht
            var (ax, az) = WeatherField.Drift(t);
            var (bx, bz) = WeatherField.Drift(t + 1e-4);
            var (wx, wz) = Winds.At(t, 1200, 0).Toward;
            double way = System.Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            Assert.True(((bx - ax) * wx + (bz - az) * wz) / way > 0.9999, $"Tag {t:0.0}: zieht mit dem Wind");
            Assert.True(way / 1e-4 is > 2000 and < 8000, $"Tag {t:0.0}: {way / 1e-4:0} Blöcke am Tag");
        }
        // Was eine Stunde zuvor luvwärts stand, ist jetzt hier (bis auf das, was sich im Ziehen wandelt)
        double off = 0, still = 0;
        for (int i = 0; i < 2000; i++)
        {
            double t = 10 + i * 0.37;
            var (ax, az) = WeatherField.Drift(t - 1 / 24.0);
            var (bx, bz) = WeatherField.Drift(t);
            float now = field.Front(X, Z, t);
            off += System.Math.Abs(now - field.Front(X - (bx - ax), Z - (bz - az), t - 1 / 24.0));
            still += System.Math.Abs(now - field.Front(X, Z, t - 1 / 24.0));
        }
        Assert.True(off < still * 0.5, $"mitgezogen {off / 2000:0.000}, am Ort {still / 2000:0.000} Unterschied");
    }

    [Test]
    public static void TheWindRisesBeforeTheRain()
    {
        var field = new WeatherField(131);
        int fronts = 0, ahead = 0;
        double hours = 0;
        bool wet = true;
        for (int i = 1; i < 200_000; i++)
        {
            double t = i / 240.0;
            bool rains = field.Front(X, Z, t) > Wet;
            if (rains && !wet)
            {
                fronts++;
                int back = 0;
                while (back < 120 && field.Gust(X, Z, t - back / 240.0) > 0.15) back++;
                if (back > 0) ahead++;
                hours += back * 0.1;
            }
            wet = rains;
        }
        Assert.True(fronts > 300 && ahead > fronts * 0.9, $"vor {ahead} von {fronts} Regen weht es schon");
        Assert.True(hours / fronts is > 0.5 and < 4, $"im Mittel {hours / fronts:0.0} Stunden vorher");
        Assert.Equal(0.0, Weather.Blow(field, X, Z, 5, WeatherForce.Clear, true), "klar erzwungen: keine Front");
        Assert.Equal(1.0, Weather.Blow(field, X, Z, 5, WeatherForce.Storm, false), "Gewitter erzwungen: überall Wind");
    }

    [Test]
    public static void EveryRegionHasItsOwnWindButNoMoreOfIt()
    {
        var field = new WeatherField(3);
        double mean = 0;
        int differs = 0;
        const int n = 20_000;
        for (int i = 0; i < n; i++)
        {
            double t = i * 0.037, far = X + 9000;
            double here = Winds.Mill(t + field.WindShift(X, Z), Weather.Blow(field, X, Z, t, WeatherForce.None, true));
            double there = Winds.Mill(t + field.WindShift(far, Z), Weather.Blow(field, far, Z, t, WeatherForce.None, true));
            Assert.True(here is >= 0 and <= 1, "zwischen Flaute und Sturm");
            mean += here / n;
            if (System.Math.Abs(here - there) > 0.1) differs++;
        }
        Assert.True(System.Math.Abs(mean - Winds.MeanForce) < 0.035, $"ein Windrad bringt im Mittel so viel wie zuvor ({mean:0.000})");
        Assert.True(differs > n / 4, $"neun Kilometer weiter oft anderer Wind ({differs} von {n})");
    }

    [Test]
    public static void HailIsRareAndNeedsAWarmStorm()
    {
        var field = new WeatherField(131);
        int hail = 0, storm = 0;
        const int n = 60_000;
        for (int i = 0; i < n; i++)
        {
            double x = i % 37 * 3100, z = i / 37 % 41 * 2700, t = i * 0.1037;
            var warm = Weather.At(field, x, z, t, 0.5, 22);
            if (warm.Thunder) storm++;
            if (warm.Hailing) hail++;
            Assert.True(!warm.Hailing || warm is { Thunder: true, Precipitation: > 0.8f }, "Hagel nur im kräftigen Gewitter");
            Assert.True(!Weather.At(field, x, z, t, 0.5, 14).Hailing, "nicht unter 18 °C");
        }
        Assert.True(hail > 0 && hail < storm / 5, $"in {hail} von {storm} Gewitterstunden");
        Assert.True(Weather.At(0, 0.5, 20, WeatherForce.Hail) is { Hail: 1, Thunder: true } && Weather.At(0, 0.5, -5, WeatherForce.Hail) is { Hail: 0, Snow: true }, "/wetter hagel; bei Frost schneit es");
    }

    [Test]
    public static void HazyDaysComeMoreOftenInWetCountry()
    {
        var field = new WeatherField(77);
        (double Haze, double Fog) Share(double rain, double air)
        {
            int haze = 0, fog = 0;
            const int n = 40_000;
            for (int i = 0; i < n; i++)
            {
                var w = Weather.At(field, i % 37 * 3100, i / 37 % 41 * 2700, i * 0.1037, rain, air);
                Assert.True(w.Haze is >= 0 and <= 1 && !(w.Haze > 0 && w.Precipitation > 0.35f), "im Regen kein Nebel");
                if (w.Haze > Weather.HazeFrom) haze++;
                if (w.Foggy) fog++;
            }
            return (100.0 * haze / n, 100.0 * fog / n);
        }
        var (dry, mid, wet) = (Share(0.1, 10), Share(0.5, 10), Share(0.9, 10));
        Assert.True(mid.Haze is > 4 and < 12 && mid.Fog is > 1 and < 5, $"gemäßigt {mid.Haze:0.0} % trüb, {mid.Fog:0.0} % Nebel");
        Assert.True(dry.Haze < mid.Haze && mid.Haze < wet.Haze, $"trocken {dry.Haze:0.0}, nass {wet.Haze:0.0}");
        Assert.Equal(0.0, Share(0.9, 30).Haze, "in der Hitze nie");
        Assert.True(Weather.At(0, 0.5, 10, WeatherForce.Fog) is { Foggy: true, Precipitation: 0 }, "/wetter nebel");
    }

    [Test]
    public static void NorthernLightsStandOverColdCountry()
    {
        var field = new WeatherField(8);
        int nights = 400, lit = 0;
        for (int d = 0; d < nights; d++)
        {
            float cold = field.Aurora(-8, d + 1), cool = field.Aurora(1, d + 1);
            Assert.True(cold is >= 0 and <= 1 && cool <= cold && field.Aurora(4, d + 1) == 0, "je kälter, desto heller; im Gemäßigten keins");
            if (cold > 0.1f) lit++;
        }
        Assert.True(lit is > 200 and < 300, $"in {lit} von {nights} Nächten");
        Assert.True(System.Math.Abs(field.Aurora(-8, 20.99) - field.Aurora(-8, 21.01)) < 0.2, "um Mitternacht springt nichts");
    }

    [Test]
    public static void TheMessageCarriesAllOfIt()
    {
        var state = new WeatherState(0.9f, false, true, 1, 0.6f, 0.2f);
        var msg = WeatherMsg.From(state, true, WeatherForce.Aurora, -0.5) with { Stones = 77, Aurora = 200, Field = -12345 };
        using var bytes = new MemoryStream();
        msg.Write(new BinaryWriter(bytes));
        bytes.Position = 0;
        var back = WeatherMsg.Read(new BinaryReader(bytes));
        Assert.Equal(msg, back, "kommt heil an");
        Assert.Equal(bytes.Length, bytes.Position, "nichts bleibt übrig");
        Assert.True(back.Force == WeatherForce.Aurora && back.State is { Hailing: true, Thunder: true } && System.Math.Abs(back.State.Haze - 0.2f) < 0.01f, "Hagel und Dunst dabei");
    }

    [Test]
    public static void SolarCellsWeakenInFog()
    {
        double clear = Chips.SolarWatts(1, Chips.Dimmed(WeatherState.Clear), 0, false, true), fog = Chips.SolarWatts(1, Chips.Dimmed(new WeatherState(0, false, false, 0, 0, 1)), 0, false, true);
        Assert.True(fog < clear * 0.6 && fog > 0, $"im Nebel {fog:0} statt {clear:0} W");
    }

    /// <summary>Nachholen über Monate rechnet das Wetter Zehntausende Male: eine Stelle darf kaum etwas kosten.</summary>
    [Test]
    public static void OnePlaceCostsNextToNothing()
    {
        var field = new WeatherField(1);
        float sum = 0;
        for (int i = 0; i < 20_000; i++) sum += field.Front(i, i, i * 0.01);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 100_000; i++) sum += Weather.At(field, X + i, Z - i, i * 0.01, 0.5, 15).Precipitation;
        double each = watch.Elapsed.TotalMicroseconds / 100_000;
        Console.WriteLine($"Wetter an einer Stelle: {each:0.00} µs ({sum:0})");
        Assert.True(each < 10, $"{each:0.0} µs je Stelle");
    }
}
