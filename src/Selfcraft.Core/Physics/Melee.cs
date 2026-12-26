using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Reicht ein Hieb bis zu diesem Tier, und steht nichts davor? Spiel und Server fragen beide hier, der Server mit etwas Spielraum für die
/// Laufzeit. Was einen Hieb aufhält, steht in <see cref="Blows"/>.
/// </summary>
public static class Melee
{
    /// <summary>
    /// So hoch über den Füßen fängt die Linie an, von der aus ein Hieb reicht; sie endet an den Augen. Gemessen nur vom Auge käme die bloße Hand
    /// (1,5 Blöcke) nicht einmal bis zum Boden, und ein Huhn vor den Füßen wäre nicht zu treffen.
    /// </summary>
    public const double Low = 0.5;

    /// <summary>So viel weiter lässt der Server gelten: Das Tier ist bis zu seiner Rechnung schon weitergelaufen.</summary>
    public const double Slack = 0.3;

    /// <summary>
    /// Abstand vom Spieler, der bei <paramref name="feet"/> steht und dessen Augen auf der Höhe <paramref name="eyeY"/> sind, bis zum Rand eines
    /// Körpers bei <paramref name="target"/> (Füße, halbe Breite, Höhe). Er zählt gegen <see cref="Blow.Reach"/>.
    /// </summary>
    public static double Gap(Vec3d feet, double eyeY, Vec3d target, double half, double height)
    {
        double low = System.Math.Min(eyeY, feet.Y + Low);
        double dx = System.Math.Max(0, System.Math.Abs(target.X - feet.X) - half), dz = System.Math.Max(0, System.Math.Abs(target.Z - feet.Z) - half);
        double dy = System.Math.Max(0, System.Math.Max(target.Y - eyeY, low - (target.Y + height)));
        return System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>
    /// Ist der Weg vom Auge zum Tier frei? Einer genügt: wohin man schaut, der nächste Punkt des Körpers, seine Mitte oder der Kopf. So trifft
    /// man auch, was hinter einer halben Mauer steht, aber nichts hinter einer ganzen.
    /// </summary>
    public static bool Sees(IBlockAccess world, Vec3d eye, Vec3d look, Vec3d target, double half, double height)
    {
        Vec3d lo = new(target.X - half, target.Y, target.Z - half), hi = new(target.X + half, target.Y + height, target.Z + half);
        if (GameClient.RayBox(eye, look, lo, hi) is { } far && Free(world, eye, eye + look * far)) return true;
        var near = new Vec3d(System.Math.Clamp(eye.X, lo.X, hi.X), System.Math.Clamp(eye.Y, lo.Y, hi.Y), System.Math.Clamp(eye.Z, lo.Z, hi.Z));
        return Free(world, eye, near) || Free(world, eye, target + new Vec3d(0, height / 2, 0)) || Free(world, eye, target + new Vec3d(0, height * 0.9, 0));
    }

    private static bool Free(IBlockAccess world, Vec3d from, Vec3d to)
    {
        var way = to - from;
        double far = way.Length;
        return far < 1e-3 || VoxelRaycast.Cast(world, from, way, far - 1e-3, Blows.Stops) is null;
    }

    /// <summary>
    /// Ist das eine Waffe? Damit holt man auch aus, wenn gerade nur der Boden im Blick ist: Bis zum Treffer kann das Tier davor stehen. Mit
    /// Werkzeug gehört der Klick dem Block.
    /// </summary>
    public static bool IsWeapon(ToolInfo? tool) => tool?.Kind is ToolKind.Sword or ToolKind.Spear;
}
