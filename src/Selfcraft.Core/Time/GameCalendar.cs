namespace Selfcraft.Core.Time;

public enum Season
{
    Spring,
    Summer,
    Autumn,
    Winter,
}

/// <summary>
/// Spielzeit und Kalender. Die Zeit zählt in Spieltagen seit Beginn des ersten Jahres (0 = 1. Januar, 0 Uhr).
/// Ein Jahr hat 12 Monate mit je <see cref="DaysPerMonth"/> Tagen (Standard wie Vintage Story: 9 Tage, 48 Minuten je Tag).
/// </summary>
public sealed class GameCalendar
{
    public const int MonthsPerYear = 12;

    /// <summary>Neue Welten beginnen am 1. Mai um 8 Uhr, damit vor dem ersten Winter Zeit bleibt.</summary>
    public const int StartMonth = 4;
    public const double StartHour = 8;

    public static readonly string[] MonthNames =
        ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"];

    public GameCalendar(double dayLengthMinutes, int daysPerMonth)
    {
        DayLengthMinutes = System.Math.Max(1, dayLengthMinutes);
        DaysPerMonth = System.Math.Max(1, daysPerMonth);
    }

    /// <summary>Regel „Jahreszeiten“: Ohne sie steht die Sonne immer wie im gehaltenen Monat, und die Jahreszeit bleibt; die Monate zählen weiter.</summary>
    public bool Seasons { get; init; } = true;

    /// <summary>Ohne Jahreszeiten gilt immer dieser Monat; gewöhnlich der erste der Welt, also Frühling.</summary>
    public int HeldMonth { get; init; } = StartMonth;

    /// <summary>Der Monat, nach dem sich Laub und Sonne richten.</summary>
    public int ShownMonth => Seasons ? Month : HeldMonth;

    public double DayLengthMinutes { get; }
    public int DaysPerMonth { get; }
    public int DaysPerYear => DaysPerMonth * MonthsPerYear;

    /// <summary>Spieltage je echter Sekunde.</summary>
    public double DaysPerSecond => 1.0 / (DayLengthMinutes * 60);

    /// <summary>Zeitpunkt, an dem eine neue Welt beginnt.</summary>
    public double StartTime => StartMonth * DaysPerMonth + StartHour / 24;

    /// <summary>Spieltage seit Beginn.</summary>
    public double TotalDays { get; set; }

    public int Day => (int)System.Math.Floor(TotalDays);
    public double HourOfDay => (TotalDays - System.Math.Floor(TotalDays)) * 24;
    public int Year => Day / DaysPerYear + 1;
    public int DayOfYear => Day % DaysPerYear;
    public int Month => DayOfYear / DaysPerMonth;                 // 0 = Januar
    public int DayOfMonth => DayOfYear % DaysPerMonth + 1;
    public string MonthName => MonthNames[Month];

    /// <summary>Anteil des Jahres 0..1 (0 = Jahresbeginn).</summary>
    public double YearFraction => (TotalDays % DaysPerYear) / DaysPerYear;

    public Season Season => SeasonOf(ShownMonth);

    public static Season SeasonOf(int month) => month switch
    {
        2 or 3 or 4 => Season.Spring,
        5 or 6 or 7 => Season.Summer,
        8 or 9 or 10 => Season.Autumn,
        _ => Season.Winter,
    };

    public static string SeasonName(Season s) => s switch
    {
        Season.Spring => "Frühling",
        Season.Summer => "Sommer",
        Season.Autumn => "Herbst",
        _ => "Winter",
    };

    /// <summary>Uhrzeit als Text, etwa „14:05“.</summary>
    public string ClockText
    {
        get
        {
            int minutes = (int)(HourOfDay * 60);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }
    }

    /// <summary>
    /// Sonnenhöhe −1..1 (0 = Horizont). Im Sommer steht die Sonne höher und länger am Himmel als im Winter.
    /// </summary>
    public double SunElevation
    {
        get
        {
            double daily = -System.Math.Cos(HourOfDay / 24 * System.Math.PI * 2);              // −1 um Mitternacht, 1 mittags
            double year = Seasons ? YearFraction : (HeldMonth + 0.5) / MonthsPerYear;
            double seasonal = -System.Math.Cos((year - 0.03) * System.Math.PI * 2) * 0.18; // Winteranfang am tiefsten
            return System.Math.Clamp(daily * 0.85 + seasonal, -1, 1);
        }
    }

    /// <summary>Helligkeit des Himmelslichts 0..1. Nachts bleibt etwas Mondlicht.</summary>
    public double Daylight => DaylightFor(SunElevation);

    public const double NightLight = 0.10;

    public static double DaylightFor(double sunElevation)
    {
        double t = System.Math.Clamp((sunElevation + 0.12) / 0.32, 0, 1);
        t = t * t * (3 - 2 * t);
        return NightLight + (1 - NightLight) * t;
    }

    /// <summary>Spieltage bis zur nächsten angegebenen Uhrzeit (für „Zeit setzen“).</summary>
    public double DaysUntilHour(double hour)
    {
        double diff = (hour - HourOfDay) / 24;
        if (diff < 0) diff += 1;
        return diff;
    }
}
