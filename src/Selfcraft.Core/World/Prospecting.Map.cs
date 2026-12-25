namespace Selfcraft.Core.World;

// Erzproben auf der Karte: Regeln und Zahlen
public static partial class Prospecting
{
    /// <summary>So viele Proben behält ein Spieler auf seiner Karte; danach fällt für jede neue die älteste heraus.</summary>
    public const int MaxSamples = 400;

    /// <summary>Zwei Proben so nah beieinander (Blöcke, waagrecht) gelten als derselbe Ort: Die neue ersetzt die alte.</summary>
    public const double SampleSpot = 3;

    public static bool SameSpot(OreSample a, OreSample b)
    {
        double dx = a.X - b.X, dz = a.Z - b.Z;
        return dx * dx + dz * dz <= SampleSpot * SampleSpot;
    }
}
