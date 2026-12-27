using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content.Explore;

/// <summary>
/// Der Flug mit dem Gleitschirm (Vorbild Vintage Story): In Blickrichtung geht es vorwärts, ohne Tasten. Nach unten sehen beschleunigt und lässt sinken,
/// nach oben sehen bremst und trägt kurz; wird er zu langsam, sackt er durch. Höhe gewinnt er nie auf Dauer.
/// </summary>
public static class GliderFlight
{
    public const double Cruise = 10, Slowest = 4, Fastest = 24, Stall = 7, Sink = 1.6, StallSink = 6;

    /// <summary>Sinkt er langsamer als so (Blöcke je Sekunde), schützt der Schirm vor dem Aufprall.</summary>
    public const double SoftSink = 9;

    /// <summary>Die neue Geschwindigkeit nach <paramref name="dt"/> Sekunden. <paramref name="pitch"/> ist positiv nach oben.</summary>
    public static (double X, double Y, double Z) Step(Vec3d velocity, double yaw, double pitch, double dt)
    {
        double s = System.Math.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z), up = System.Math.Sin(pitch);
        double target = System.Math.Clamp(Cruise - 14 * up, Slowest, Fastest);
        s += (target - s) * System.Math.Min(1, dt * 1.2);
        double sink = s < Stall ? -StallSink : -Sink + up * s * (up < 0 ? 0.9 : 0.6);
        double vy = velocity.Y + (sink - velocity.Y) * System.Math.Min(1, dt * 3);
        return (-System.Math.Sin(yaw) * s, vy, -System.Math.Cos(yaw) * s);
    }
}
