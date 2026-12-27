using Selfcraft.Core.Gen;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

/// <summary>
/// Temperatur an jedem Ort und zu jeder Zeit, wie in Vintage Story nach Breitengrad:
/// Richtung +Z (Süden) wird es wärmer, Richtung −Z (Norden) kälter. Der Startpunkt liegt im gewählten Startklima.
/// Dazu kommen Höhe, Jahreszeit und Tageszeit.
/// </summary>
public sealed class Climate
{
    private readonly PerlinNoise _noise;
    private readonly WorldSettings _settings;
    private readonly int _spawnZ;
    private readonly double _spawnMean;

    public Climate(long seed, WorldSettings settings, int spawnZ)
    {
        _noise = new PerlinNoise(seed + 77);
        _settings = settings;
        _spawnZ = spawnZ;
        _spawnMean = settings.StartingClimate switch
        {
            StartingClimate.Hot => 27,
            StartingClimate.Warm => 18,
            StartingClimate.Cool => 2,
            StartingClimate.Icy => -8,
            _ => 10,
        };
    }

    /// <summary>Regel „Wärme der Welt“: Bei der Hälfte ist es überall um die Hälfte davon (10 °C) kälter, beim Anderthalbfachen um so viel wärmer (vorläufig, von Claude gesetzt).</summary>
    public const double WarmthSpan = 20;

    /// <summary>Jahresmittel in °C an dieser Stelle (ohne Höhe).</summary>
    public double MeanTemperature(int x, int z)
    {
        double latitude = (z - _spawnZ) / (double)System.Math.Max(1000, _settings.PolarEquatorDistance) * 45;
        double local = _noise.Fbm(x / 2400.0, z / 2400.0, 2) * 2.5;
        double mean = _spawnMean + latitude + (_settings.GlobalTemperature - 1) * WarmthSpan + local;
        return System.Math.Clamp(mean, -28, 34);
    }

    /// <summary>Wie stark die Jahreszeiten schwanken (halbe Spanne in °C): kalte Gegenden stärker, warme schwächer.</summary>
    public static double SeasonalAmplitude(double mean) => 10 + System.Math.Clamp((10 - mean) * 0.3, -6, 8);

    /// <summary>Lufttemperatur in °C an einer Stelle zur Zeit des Kalenders.</summary>
    public double Temperature(int x, int y, int z, GameCalendar calendar) =>
        Air(MeanTemperature(x, z), y, calendar, _settings.Seasons, _settings.HarshWinters);

    /// <summary>
    /// Lufttemperatur aus dem Jahresmittel einer Stelle, ihrer Höhe und der Zeit. So rechnet auch das Spiel, wo in der Ferne Schnee fällt
    /// (es kennt nur das Jahresmittel, nicht die Startzahl).
    /// </summary>
    public static double Air(double mean, int y, GameCalendar calendar, bool seasons, bool harshWinters)
    {
        double t = mean;

        if (seasons)
        {
            // Am kältesten Mitte Januar, am wärmsten Mitte Juli.
            t += SeasonFrost.Offset(mean, SeasonFrost.WaveAt(calendar.YearFraction), harshWinters);
        }

        // Am kühlsten gegen 5 Uhr, am wärmsten am Nachmittag.
        t += DayWave(calendar.HourOfDay);

        return t - HeightCooling(y);
    }

    /// <summary>Abweichung vom Tagesmittel in °C zu dieser Stunde.</summary>
    public static double DayWave(double hourOfDay) => -System.Math.Cos((hourOfDay - 5) / 24 * System.Math.PI * 2) * 4;

    /// <summary>In der Höhe kälter: um so viel °C, ab 10 Blöcken über dem Meer 0,08 je Block.</summary>
    public static double HeightCooling(int y) => System.Math.Max(0, y - (WorldConstants.SeaLevel + 10)) * 0.08;

    /// <summary>Frost am Tag <paramref name="day"/> für Eis und Firn; nur mit Jahreszeiten sinnvoll.</summary>
    public SeasonFrost FrostOn(int day, GameCalendar calendar) => SeasonFrost.Of(day, calendar.DaysPerYear, _settings.HarshWinters);
}
