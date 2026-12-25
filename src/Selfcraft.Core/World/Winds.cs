using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

/// <summary>
/// Der Wind zu einer Zeit. <paramref name="Yaw"/>: wohin er weht, gezählt wie die Blickrichtung (0 nach −Z, positiv nach links).
/// <paramref name="Strength"/>: 1 ist ein guter Segelwind, unter <see cref="Winds.Calm"/> ist Flaute.
/// </summary>
public readonly record struct Wind(double Yaw, double Strength)
{
    /// <summary>Richtung in der Ebene (x, z), Länge 1.</summary>
    public (double X, double Z) Toward => (-System.Math.Sin(Yaw), -System.Math.Cos(Yaw));

    /// <summary>Derselbe Wind im Rahmen eines Dings, das nach <paramref name="yaw"/> zeigt: 0 weht nach vorn (von hinten), ±π von vorn; −π bis π.</summary>
    public double From(double yaw) => System.Math.IEEERemainder(Yaw - yaw, 2 * System.Math.PI);
}

/// <summary>
/// Wind über der ganzen Welt. Er hängt nur von der Spielzeit und vom Regen ab, damit Server und Spiel ohne Nachricht dasselbe rechnen:
/// Richtung und Stärke ziehen über Stunden, dazu Böen von einigen Sekunden. Alle Zahlen vorläufig.
/// </summary>
public static class Winds
{
    /// <summary>Darunter ist Flaute: Ein Segel hängt schlaff.</summary>
    public const double Calm = 0.2;

    /// <summary>Stärker wird es nie, auch nicht in einer Böe bei Gewitter.</summary>
    public const double Most = 1.9;

    /// <summary>Um diese Richtung pendelt der Wind (so zogen die Wolken schon immer).</summary>
    private const double Prevailing = 1.234;

    /// <summary>So viel legt voller Regen an Stärke zu, und so stark weht es dann mindestens.</summary>
    private const double RainGain = 0.45, RainLeast = 0.7;

    /// <summary>Wind jetzt; <paramref name="rain"/> ist der Niederschlag 0 bis 1 (<see cref="WeatherState.Precipitation"/>).</summary>
    public static Wind At(GameCalendar calendar, double rain = 0) => At(calendar.TotalDays, 1 / calendar.DaysPerSecond, rain);

    public static Wind At(double totalDays, double daySeconds, double rain)
    {
        double d = totalDays, s = totalDays * daySeconds;
        double yaw = Prevailing + 1.1 * System.Math.Sin(d * 1.3 + 0.4) + 0.5 * System.Math.Sin(d * 3.1 + 2.2); // dreht nur langsam, sonst zuckten im Bild die Wellen im Gras
        double steady = 0.75 + 0.36 * System.Math.Sin(d * 2.3 + 1.1) + 0.3 * System.Math.Sin(d * 5.9 + 0.3);
        rain = System.Math.Clamp(rain, 0, 1);
        steady = System.Math.Max(steady, RainLeast * rain) + RainGain * rain;
        // Böen: ein Anschwellen von gut einer halben Minute, darauf ein kürzeres; bei schwachem Wind verschwinden sie von selbst
        double gust = 1 + 0.2 * System.Math.Max(0, System.Math.Sin(s * 0.19) * System.Math.Sin(s * 0.043 + 1)) + 0.06 * System.Math.Sin(s * 0.61);
        return new Wind(System.Math.IEEERemainder(yaw, 2 * System.Math.PI), System.Math.Clamp(steady * gust, 0.05, Most));
    }

    /// <summary>Schub im Segel nach dem Winkel zum Wind (Grad, 0 = von hinten): am besten quer bis schräg von hinten, gegen den Wind kaum.</summary>
    private static readonly (double Degrees, double Push)[] SailCurve =
        [(0, 0.72), (45, 0.95), (75, 1), (100, 0.95), (120, 0.6), (135, 0.24), (150, 0.06), (180, 0.02)];

    /// <summary>
    /// Was ein gesetztes Segel hergibt, als Anteil vom Schub beim Reisetempo. <paramref name="from"/> ist <see cref="Wind.From"/> des Boots.
    /// Bei Flaute nichts, bei Sturm etwas mehr als 1.
    /// </summary>
    public static double SailPush(double from, double strength)
    {
        if (strength <= Calm) return 0;
        double deg = System.Math.Abs(System.Math.IEEERemainder(from, 2 * System.Math.PI)) * 180 / System.Math.PI;
        double push = SailCurve[^1].Push;
        for (int i = 1; i < SailCurve.Length; i++)
        {
            if (deg > SailCurve[i].Degrees) continue;
            var (a, b) = (SailCurve[i - 1], SailCurve[i]);
            push = a.Push + (b.Push - a.Push) * (deg - a.Degrees) / (b.Degrees - a.Degrees);
            break;
        }
        return push * System.Math.Min(MostSail, System.Math.Pow((strength - Calm * 0.5) / (1 - Calm * 0.5), 0.75));
    }

    /// <summary>Mehr als so viel holt auch ein Sturm nicht aus dem Segel.</summary>
    public const double MostSail = 1.25;
}
