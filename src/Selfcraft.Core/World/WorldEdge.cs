namespace Selfcraft.Core.World;

/// <summary>
/// Welteinstellungen „Weltgröße“ und „Weltrand“ (wie Vintage Story): Die Welt ist ein Rechteck um die Mitte, dahinter ist nichts. In der
/// gewöhnlichen Größe gibt es keinen Rand, den man je erreicht; dann ist alles wie zuvor.
/// </summary>
public static class WorldEdge
{
    /// <summary>Der nächste Punkt innerhalb der Welt, einen halben Block vom Rand.</summary>
    public static Math.Vec3d Clamp(int width, int length, Math.Vec3d p)
    {
        double x = width >= WorldConstants.DefaultWorldSize ? p.X
            : System.Math.Clamp(p.X, WorldConstants.WorldCenter - width / 2 + 0.5, WorldConstants.WorldCenter + width / 2 - 0.5);
        double z = length >= WorldConstants.DefaultWorldSize ? p.Z
            : System.Math.Clamp(p.Z, WorldConstants.WorldCenter - length / 2 + 0.5, WorldConstants.WorldCenter + length / 2 - 0.5);
        return p with { X = x, Z = z };
    }

    public static bool Inside(int width, int length, double x, double z) =>
        (width >= WorldConstants.DefaultWorldSize || x >= WorldConstants.WorldCenter - width / 2 && x < WorldConstants.WorldCenter + width / 2)
        && (length >= WorldConstants.DefaultWorldSize || z >= WorldConstants.WorldCenter - length / 2 && z < WorldConstants.WorldCenter + length / 2);
}
