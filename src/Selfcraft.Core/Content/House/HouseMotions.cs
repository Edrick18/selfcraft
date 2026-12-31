using static Selfcraft.Core.Meshing.Models;

namespace Selfcraft.Core.Content;

/// <summary>Wie weit ein beweglicher Teil gerade gedreht ist: Zeiger nach der Spielzeit, Pendel, Flügel und Trommel nach der Uhr des Spielers.</summary>
public static class HouseMotions
{
    /// <summary>Umdrehungen je Sekunde.</summary>
    public const double FanTurns = 1.6, StandFanTurns = 3.2, DrumTurns = 0.55;

    /// <summary>So weit schwingt das Pendel (Grad), hin und her in zwei Sekunden: Es passt zum Tick und Tack.</summary>
    public const double Swing = 5;

    /// <summary>
    /// Winkel in Grad, gegen den Uhrzeigersinn für den Betrachter vor dem Stück. <paramref name="hour"/> ist die Spielzeit (0–24), <paramref name="seconds"/> läuft beim Spieler weiter.
    /// Zeiger zeigen bei 0 nach oben.
    /// </summary>
    public static double Angle(HouseMotion motion, double hour, double seconds, bool on) => motion switch
    {
        HouseMotion.HourHand => -hour % 12 * 30,
        HouseMotion.MinuteHand => -(hour - System.Math.Floor(hour)) * 360,
        HouseMotion.SecondHand => -System.Math.Floor(seconds % 60) * 6,
        HouseMotion.Pendulum => System.Math.Sin(seconds * System.Math.PI) * Swing,
        HouseMotion.Fan => on ? seconds * FanTurns % 1 * 360 : 0,
        // die Trommel dreht ein paar Runden, steht kurz und dreht dann anders herum
        _ => on ? Tumble(seconds) * 360 : 0,
    };

    private static double Tumble(double seconds)
    {
        const double run = 6, pause = 1, both = 2 * (run + pause);
        double t = seconds % both;
        double turns = System.Math.Min(t, run) - System.Math.Clamp(t - run - pause, 0, run);
        return turns * DrumTurns % 1;
    }

    /// <summary>So oft schlägt die Standuhr zur vollen Stunde: ein- bis zwölfmal.</summary>
    public static int Strikes(double hour) => ((int)System.Math.Floor(hour) + 11) % 12 + 1;
}
