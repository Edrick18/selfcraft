using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content;

/// <summary>
/// Der Fallschirm aus Seide: im Fallen mit der Sprungtaste geöffnet, schwebt man langsam und fast senkrecht hinunter; die Lauftasten lenken ein wenig. Anders als der
/// Gleitschirm trägt er nicht weit, braucht keinen Bauplan und verzeiht jede Höhe. Zahlen von Claude, vorläufig.
/// </summary>
public static class ParachuteFlight
{
    /// <summary>Sinken und höchstes Tempo zur Seite (Blöcke je Sekunde).</summary>
    public const double Sink = 3.2, Steer = 3;

    /// <summary>Die neue Geschwindigkeit: Der Schirm bremst den Sturz in etwa einer halben Sekunde, zur Seite folgt er den Tasten träge.</summary>
    public static (double X, double Y, double Z) Step(Vec3d velocity, double wishX, double wishZ, double dt)
    {
        double length = System.Math.Sqrt(wishX * wishX + wishZ * wishZ), share = length > 1e-6 ? Steer / length : 0, side = System.Math.Min(1, dt * 1.1), down = System.Math.Min(1, dt * 4.5);
        return (velocity.X + (wishX * share - velocity.X) * side, velocity.Y + (-Sink - velocity.Y) * down, velocity.Z + (wishZ * share - velocity.Z) * side);
    }
}
