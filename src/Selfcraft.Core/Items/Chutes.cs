using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Schritt 6, Rutsche: eine schräge Rinne ohne Fächer und ohne Kraft. Ihr Boden fällt von hinten (<see cref="BackHeight"/>) nach vorn
/// (<see cref="FrontHeight"/>) ab; was hineinfällt oder obenauf liegt, rutscht darin durch die Schwerkraft hinab und wird dabei
/// schneller, bis die Reibung es bremst. Am unteren Ende fällt es in einen Behälter davor oder eine Stufe tiefer, in die nächste,
/// tiefer gesetzte Rutsche oder hinaus. Der Server bewegt die Gegenstände, das Modell zeigt denselben Boden.
/// </summary>
public static class Chutes
{
    /// <summary>Höhe des Bodens am hinteren und am vorderen Ende (Blöcke über der Unterkante).</summary>
    public const double BackHeight = 10 / 16.0, FrontHeight = 3 / 16.0;

    /// <summary>Neigung des Bodens in Grad (≈ 23,6°).</summary>
    public static readonly float SlopeDegrees = (float)(System.Math.Atan(BackHeight - FrontHeight) * 180 / System.Math.PI);

    /// <summary>
    /// So schnell wird ein Gegenstand auf dem Boden schneller (Blöcke je Sekunde²): Schwerkraft des Spiels (28) × (sin α − μ cos α) mit
    /// Reibung μ = 0,3 auf Holz.
    /// </summary>
    public static readonly double Acceleration =
        28 * (System.Math.Sin(SlopeDegrees * System.Math.PI / 180) - 0.3 * System.Math.Cos(SlopeDegrees * System.Math.PI / 180));

    /// <summary>Schneller als so (Blöcke je Sekunde) wird nichts, Reibung und Rütteln bremsen.</summary>
    public const double MaxSpeed = 3;

    /// <summary>Höhe des Bodens (Blöcke über der Unterkante) an der Stelle <paramref name="along"/> (−0,5 hinten bis 0,5 vorn).</summary>
    public static double Floor(double along)
    {
        along = System.Math.Clamp(along, -0.5, 0.5);
        return (BackHeight + FrontHeight) / 2 - along * (BackHeight - FrontHeight);
    }

    public static bool Is(ushort id) => Facings.Base(id) == BlockIds.Chute;
}
