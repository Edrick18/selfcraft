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
/// Wind über der ganzen Welt. Er hängt nur von der Spielzeit und vom Regen ab, damit Server und Spiel ohne Nachricht dasselbe rechnen.
/// Die Stärke folgt den Windlagen von Vintage Story (Flaute, schwache, mittlere, starke Brise, Sturm; <see cref="Force"/>), die Richtung
/// zieht über Stunden, dazu Böen von einigen Sekunden.
/// </summary>
public static class Winds
{
    /// <summary>Darunter ist Flaute: Ein Segel hängt schlaff.</summary>
    public const double Calm = 0.2;

    /// <summary>Stärker wird es nie, auch nicht in einer Böe bei Gewitter.</summary>
    public const double Most = 1.9;

    /// <summary>Um diese Richtung pendelt der Wind (so zogen die Wolken schon immer).</summary>
    private const double Prevailing = 1.234;

    /// <summary>So viel legt voller Regen an Windlage zu, und so stark ist sie dann mindestens.</summary>
    private const double RainGain = 0.33, RainLeast = 0.5;

    /// <summary>
    /// Die Windlagen wie in Vintage Story (windpatterns): ihre Stärke 0 bis 1 und wie oft sie kommen. Der Sturm kommt dort seltener und
    /// hält kürzer, darum hat er hier das kleinere Gewicht. Im Mittel <see cref="MeanForce"/>.
    /// </summary>
    private static readonly (double Force, double Weight)[] Spells = [(0, 1), (0.15, 1), (0.3, 1), (0.6, 1), (1, 0.27)];

    /// <summary>So lange hält eine Windlage (Spieltage, sechs Stunden), und dieser Anteil davon ist der weiche Übergang von der vorigen.</summary>
    public const double SpellDays = 0.25;
    private const double SpellBlend = 0.125;

    /// <summary>Die mittlere Windlage (0 bis 1).</summary>
    public const double MeanForce = 0.31;

    /// <summary>Aus der Windlage wird die Stärke im Segel: Bei Flaute bleibt ein Hauch, ein Sturm liegt deutlich über dem guten Segelwind.</summary>
    private const double Breath = 0.07, PerForce = 1.3, MostForce = 1.25;

    /// <summary>Die Windlage zu dieser Zeit, 0 (Flaute) bis 1 (Sturm), bei Regen bis <see cref="MostForce"/>; ohne Böen.</summary>
    public static double Force(double totalDays, double rain = 0)
    {
        double at = totalDays / SpellDays;
        long spell = (long)System.Math.Floor(at);
        double into = at - spell, force = SpellForce(spell);
        if (into < SpellBlend)
        {
            double w = into / SpellBlend;
            double before = SpellForce(spell - 1);
            force = before + (force - before) * w * w * (3 - 2 * w);
        }
        rain = System.Math.Clamp(rain, 0, 1);
        return System.Math.Min(MostForce, System.Math.Max(force, RainLeast * rain) + RainGain * rain);
    }

    /// <summary>Welche Lage in diesem Abschnitt weht: fest aus der Nummer des Abschnitts.</summary>
    private static double SpellForce(long spell)
    {
        ulong x = unchecked((ulong)spell * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        double total = 0;
        foreach (var s in Spells) total += s.Weight;
        double pick = ((x ^ (x >> 31)) >> 11) * (1.0 / (1UL << 53)) * total;
        foreach (var s in Spells)
            if ((pick -= s.Weight) < 0) return s.Force;
        return Spells[^1].Force;
    }

    /// <summary>Wind jetzt; <paramref name="rain"/> ist der Niederschlag 0 bis 1 (<see cref="WeatherState.Precipitation"/>).</summary>
    public static Wind At(GameCalendar calendar, double rain = 0) => At(calendar.TotalDays, 1 / calendar.DaysPerSecond, rain);

    public static Wind At(double totalDays, double daySeconds, double rain)
    {
        double d = totalDays, s = totalDays * daySeconds;
        double yaw = Prevailing + 1.1 * System.Math.Sin(d * 1.3 + 0.4) + 0.5 * System.Math.Sin(d * 3.1 + 2.2); // dreht nur langsam, sonst zuckten im Bild die Wellen im Gras
        double steady = Breath + PerForce * Force(d, rain);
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
