namespace Selfcraft.Core.Time;

/// <summary>
/// Grafik-Plan, Teil 2: was der Himmel je Tag zeigt, ohne Godot rechenbar. Wolkendecke und Morgennebel wechseln von Tag zu Tag
/// (vorläufig von Claude, bis es Wetter gibt); der Mond läuft je Tag um den Bruchteil eines Monats hinter der Sonne her, so dass er
/// zur Monatsmitte voll und der Sonne gegenüber steht.
/// </summary>
public static class SkyCycle
{
    /// <summary>Haufenwolken 0,1..0,75, langsam wechselnd.</summary>
    public static float CloudCover(double totalDays) =>
        (float)System.Math.Clamp(0.4 + 0.22 * System.Math.Sin(totalDays * 1.37) + 0.14 * System.Math.Sin(totalDays * 0.53 + 2.1), 0.1, 0.75);

    /// <summary>Morgennebel 0..0,55: steigt ab halb vier, liegt bis halb acht und ist um zehn verschwunden; je Tag verschieden stark.</summary>
    public static float Mist(double totalDays)
    {
        double hour = (totalDays - System.Math.Floor(totalDays)) * 24;
        double shape = System.Math.Clamp((hour - 3.5) / 2.5, 0, 1) * System.Math.Clamp((10 - hour) / 2.5, 0, 1);
        double day = System.Math.Floor(totalDays);
        double strength = 0.35 + 0.65 * (0.5 + 0.5 * System.Math.Sin(day * 2.71 + 0.4));
        return (float)(0.55 * shape * strength);
    }

    /// <summary>Mondphase 0..1 (0 Neumond, 0,5 Vollmond) nach dem Tag im Monat.</summary>
    public static double MoonPhase(GameCalendar calendar)
    {
        double f = calendar.TotalDays / calendar.DaysPerMonth;
        return f - System.Math.Floor(f);
    }

    /// <summary>Richtung zur Sonne (x Osten, y oben, z Süden; nicht normiert): geht im Osten auf, steht mittags im Süden.</summary>
    public static (double X, double Y, double Z) ToSun(GameCalendar calendar)
    {
        double angle = (calendar.HourOfDay - 6) / 24 * System.Math.PI * 2;
        return (System.Math.Cos(angle), calendar.SunElevation, 0.35);
    }

    /// <summary>Richtung zum Mond wie <see cref="ToSun"/>, um die Phase später am Tag.</summary>
    public static (double X, double Y, double Z) ToMoon(GameCalendar calendar)
    {
        double seasonal = calendar.SunElevation + System.Math.Cos(calendar.HourOfDay / 24 * System.Math.PI * 2) * 0.85;
        double moonHour = calendar.HourOfDay - MoonPhase(calendar) * 24;
        double elevation = System.Math.Clamp(-System.Math.Cos(moonHour / 24 * System.Math.PI * 2) * 0.85 + seasonal, -1, 1);
        double angle = (moonHour - 6) / 24 * System.Math.PI * 2;
        return (System.Math.Cos(angle), elevation, 0.35);
    }
}
