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
    private readonly long _seed;

    public Climate(long seed, WorldSettings settings, int spawnZ)
    {
        _seed = seed;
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
        double latitude = _settings.ClimateSpread == ClimateSpread.Patchy
            ? (Patch(x, z) - Patch(World.WorldConstants.WorldCenter, _spawnZ)) * PatchSpan
            : (z - _spawnZ) / (double)System.Math.Max(1000, _settings.PolarEquatorDistance) * 45;
        double local = _noise.Fbm(x / 2400.0, z / 2400.0, 2) * 2.5;
        double mean = _spawnMean + latitude + (_settings.GlobalTemperature - 1) * WarmthSpan + local;
        return System.Math.Clamp(mean, -28, 34);
    }

    /// <summary>
    /// Die Breite in Grad, 0 am Äquator bis 90 am Pol: So hoch steht dort der Himmelspol. Sie folgt dem Klima, wie es der Abstand zum Pol macht, ohne Landschaft und
    /// Wärmeregel; im Flickenteppich ist sie überall gleich. Die Zahlen sind vorläufig (Claude): 10 °C Jahresmittel liegen auf 48 Grad.
    /// </summary>
    public double Latitude(int z) => System.Math.Clamp(68 - 2 * (_spawnMean + (_settings.ClimateSpread == ClimateSpread.Patchy ? 0
        : (z - _spawnZ) / (double)System.Math.Max(1000, _settings.PolarEquatorDistance) * 45)), 0, 90);

    /// <summary>Beim Flickenteppich: so viele Grad liegen zwischen Flecken, und so groß sind sie (vorläufig).</summary>
    private const double PatchSpan = 40, PatchSize = 3500;

    private double Patch(int x, int z) => _noise.Fbm(x / PatchSize + 41.3, z / PatchSize - 17.9, 2);

    /// <summary>Wie stark die Jahreszeiten schwanken (halbe Spanne in °C): kalte Gegenden stärker, warme schwächer.</summary>
    public static double SeasonalAmplitude(double mean) => 10 + System.Math.Clamp((10 - mean) * 0.3, -6, 8);

    /// <summary>Lufttemperatur in °C an einer Stelle zur Zeit des Kalenders.</summary>
    public double Temperature(int x, int y, int z, GameCalendar calendar)
    {
        double mean = MeanTemperature(x, z), air = Air(mean, y, calendar, _settings.Seasons, _settings.HarshWinters, _settings.HeldMonth);
        if (!_settings.Seasons) return air;
        // Hitzewelle oder Kälteeinbruch: nach dem Tagesmittel ohne Tageszeit und Höhe
        return air + SpellOffset(mean + SeasonFrost.Offset(mean, SeasonFrost.WaveAt(calendar.YearFraction), _settings.HarshWinters), calendar);
    }

    /// <summary>
    /// Lufttemperatur aus dem Jahresmittel einer Stelle, ihrer Höhe und der Zeit. So rechnet auch das Spiel, wo in der Ferne Schnee fällt
    /// (es kennt nur das Jahresmittel, nicht die Startzahl).
    /// </summary>
    public static double Air(double mean, int y, GameCalendar calendar, bool seasons, bool harshWinters, int heldMonth = GameCalendar.StartMonth)
    {
        double t = mean;

        // Am kältesten Mitte Januar, am wärmsten Mitte Juli. Ohne Jahreszeiten bleibt es beim gehaltenen Monat, im Frühling beim Jahresmittel.
        if (seasons) t += SeasonFrost.Offset(mean, SeasonFrost.WaveAt(calendar.YearFraction), harshWinters);
        else if (heldMonth != GameCalendar.StartMonth) t += SeasonFrost.Offset(mean, SeasonFrost.WaveAt((heldMonth + 0.5) / GameCalendar.MonthsPerYear), harshWinters);

        // Am kühlsten gegen 5 Uhr, am wärmsten am Nachmittag.
        t += DayWave(calendar.HourOfDay);

        return t - HeightCooling(y);
    }

    // ---------------- Hitzewellen und Kälteeinbrüche (wie in RimWorld) ----------------

    /// <summary>So viel heißer macht eine Hitzewelle, so viel kälter ein Kälteeinbruch.</summary>
    public const double HeatWave = 17, ColdSnap = 20;

    /// <summary>So oft kommt in einem Vierteljahr eine Welle; so viele Spieltage braucht sie, um ganz da zu sein.</summary>
    public const double SpellChance = 0.55, SpellRamp = 0.2;

    /// <summary>
    /// Die Welle dieses Vierteljahrs (ab Weltbeginn gezählt), falls eine kommt: Beginn und Dauer in Spieltagen, heiß (Juni bis August) oder kalt. Aus
    /// dem Seed, also für alle Spieler und nach jedem Neustart dieselbe. Im ersten Vierteljahr einer Welt kommt keine.
    /// </summary>
    public (double Start, double Days, bool Hot)? SpellIn(long quarter, GameCalendar calendar)
    {
        double length = calendar.DaysPerYear / 4.0;
        if (Chance(quarter, 0) >= SpellChance) return null;
        double start = (quarter + 0.25 + 0.5 * Chance(quarter, 1)) * length;
        if (start < calendar.StartTime + length) return null;
        double days = System.Math.Min(1.5 + 2 * Chance(quarter, 2), length / 4);
        int month = (int)(start % calendar.DaysPerYear) / calendar.DaysPerMonth;
        return (start, days, month is >= 5 and <= 7);
    }

    /// <summary>Um so viel weicht es jetzt ab; <paramref name="base"/> ist die Temperatur des Tages ohne Tageszeit und Höhe.</summary>
    private double SpellOffset(double @base, GameCalendar calendar) => SpellShift(@base, SpellStrength(calendar));

    /// <summary>Wie stark gerade eine Welle ist: 1 eine volle Hitzewelle, −1 ein voller Kälteeinbruch, 0 keine.</summary>
    public double SpellStrength(GameCalendar calendar)
    {
        double now = calendar.TotalDays;
        if (SpellIn((long)System.Math.Floor(now / (calendar.DaysPerYear / 4.0)), calendar) is not { } spell) return 0;
        double weight = System.Math.Clamp(System.Math.Min(now - spell.Start, spell.Start + spell.Days - now) / SpellRamp, 0, 1);
        return spell.Hot ? weight : -weight;
    }

    /// <summary>
    /// Was eine Welle dieser Stärke an einem Ort ausmacht, dessen Tag sonst <paramref name="base"/> Grad hat. Wie in RimWorld: Hitze trifft nur, wo es schon
    /// warm ist, ein Kälteeinbruch nur, wo es um 0 bis 15 °C hat. So rechnet auch das Spiel den Schnee in der Ferne.
    /// </summary>
    public static double SpellShift(double @base, double strength) =>
        strength > 0 ? HeatWave * strength * System.Math.Clamp((@base - 17) / 3, 0, 1)
        : strength < 0 ? ColdSnap * strength * System.Math.Clamp(System.Math.Min((@base + 2) / 2, (17 - @base) / 2), 0, 1)
        : 0;

    /// <summary>Feste Zufallszahl 0 bis 1 für ein Vierteljahr.</summary>
    private double Chance(long quarter, int which)
    {
        ulong x = unchecked((ulong)(_seed * 0x5851F42D4C957F2DL + quarter * 3 + which));
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        return ((x ^ (x >> 31)) >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>Abweichung vom Tagesmittel in °C zu dieser Stunde.</summary>
    public static double DayWave(double hourOfDay) => -System.Math.Cos((hourOfDay - 5) / 24 * System.Math.PI * 2) * 4;

    /// <summary>In der Höhe kälter: um so viel °C, ab 10 Blöcken über dem Meer 0,08 je Block.</summary>
    public static double HeightCooling(int y) => System.Math.Max(0, y - (WorldConstants.SeaLevel + 10)) * 0.08;

    /// <summary>Frost am Tag <paramref name="day"/> für Eis und Firn; nur mit Jahreszeiten sinnvoll, ein gehaltener Monat bleibt stehen.</summary>
    public SeasonFrost FrostOn(int day, GameCalendar calendar) =>
        SeasonFrost.Of(_settings.Seasons ? day : (int)((_settings.HeldMonth + 0.5) * calendar.DaysPerMonth), calendar.DaysPerYear, _settings.HarshWinters);
}
