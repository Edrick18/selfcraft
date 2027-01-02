using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Wie ein Paar Kufen oder Ski läuft. <paramref name="Push"/>: Antrieb aus den Beinen (Blöcke je Sekunde²), er lässt bis <paramref name="Stride"/> nach;
/// <paramref name="Grip"/>: wie rasch sich die Fahrt in die Blickrichtung dreht (Bogenmaß je Sekunde bei vollem Tempo); <paramref name="Roll"/> und <paramref name="Drag"/>:
/// Reibung und Luft; <paramref name="Top"/>: schneller wird es auch am steilen Hang kaum.
/// </summary>
public sealed record SkimGear(double Push, double Stride, double Grip, double Roll, double Drag, double Brake, double Top, bool Skis, bool Skins);

/// <summary>Regeln für Schlittschuhe und Ski: Werte, Untergrund, Gefälle, Aufprall. Alle Zahlen vorläufig, von Claude.</summary>
public static class Skimming
{
    private static readonly SkimGear
        Bone = new(3.2, 6.8, 1.5, 0.35, 0.006, 3.5, 9, false, false),
        Iron = new(4.6, 9.2, 2.8, 0.22, 0.004, 6.5, 13, false, false),
        Wood = new(2.3, 4.8, 1.3, 0.3, 0.0145, 5, 19, true, false),
        Steel = new(2.5, 5.2, 2.4, 0.25, 0.0095, 8, 24, true, false);

    private static readonly SkimGear WoodSkins = Wood with { Push = 6, Stride = 4.2, Skins = true }, SteelSkins = Steel with { Push = 6, Stride = 4.4, Skins = true };

    public static SkimGear? Of(ushort id) => id switch
    {
        TravelIds.BoneSkates => Bone,
        TravelIds.IronSkates => Iron,
        TravelIds.WoodSkis => Wood,
        TravelIds.WoodSkisSkins => WoodSkins,
        TravelIds.SteelSkis => Steel,
        TravelIds.SteelSkisSkins => SteelSkins,
        _ => null,
    };

    public static double TopSpeed(ushort id) => Of(id)?.Top ?? 0;

    /// <summary>Auf allem anderen stakst man: Anteil des Gehtempos.</summary>
    public static double WalkShare(ushort id) => TravelIds.IsSkates(id) ? 0.45 : TravelIds.IsSkis(id) ? 0.55 : 1;

    /// <summary>Was der Hang zieht (Blöcke je Sekunde² bei Gefälle 1), und was Stöcke beim Schieben bringen.</summary>
    public const double Pull = 9.5, PoleShare = 1.35;

    /// <summary>So hohe Stufen nehmen Ski mit Fellen, und ohne Felle mit genug Schwung (<see cref="LeapSpeed"/>); bergab folgen sie so tief dem Boden.</summary>
    public const double StepTop = 1.15, LeapSpeed = 3.4, FollowDown = 1.2;

    /// <summary>Ab diesem Tempo wird aus dem Anstoßen ein Sturz, und so lange liegt man (Sekunden).</summary>
    public const double SpillFrom = 5.5, SpillSeconds = 1.3;

    /// <summary>Ein Aufprall mit diesem Tempo zählt wie ein Sturz aus dieser Höhe; Schnee und Eis lassen einen rutschen, darum etwas milder.</summary>
    public static double FallOf(double speed) => speed * speed / (2 * PlayerBody.Gravity) * 0.85;

    public static bool IsIce(ushort id) => BlockIds.IsIce(id) || id is FloraIds.GlacierIce or FloraIds.PackedGlacierIce;

    public static bool IsSnow(ushort id) => SnowLayers.Is(id) || id == SnowLayers.SnowBlock || id == BlockIds.Firn || id == BlockIds.SnowyIce;

    /// <summary>Läuft dieses Gerät auf dem Grund unter den Füßen?</summary>
    public static bool Runs(IBlockAccess world, Vec3d feet, ushort gear)
    {
        const double h = PlayerBody.HalfWidth;
        if (RunsAt(world, feet, gear)) return true;
        // über einer Kante trägt noch der Rand des Körpers, die Mitte ist schon darüber hinaus
        foreach (var (dx, dz) in ((double, double)[])[(h, 0), (-h, 0), (0, h), (0, -h)])
            if (RunsAt(world, feet + new Vec3d(dx, 0, dz), gear)) return true;
        return false;
    }

    private static bool RunsAt(IBlockAccess world, Vec3d feet, ushort gear)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        ushort under = world.GetBlock(x, (int)System.Math.Floor(feet.Y - 0.05), z), here = world.GetBlock(x, (int)System.Math.Floor(feet.Y + 0.01), z);
        return TravelIds.IsSkates(gear) ? IsIce(under) && SnowLayers.Of(here) <= 1 : TravelIds.IsSkis(gear) && (IsSnow(under) || IsSnow(here) || IsIce(under));
    }

    /// <summary>So viel höher als die Füße liegt hier die Oberfläche des Schnees: Ski tragen obenauf, ein Stiefel sinkt ein.</summary>
    public static double Above(IBlockAccess world, Vec3d feet)
    {
        int layers = SnowLayers.Of(world.GetBlock((int)System.Math.Floor(feet.X), (int)System.Math.Floor(feet.Y + 0.01), (int)System.Math.Floor(feet.Z)));
        if (layers == 0) return 0;
        double top = System.Math.Floor(feet.Y + 0.01) + layers * 2 / 16.0;
        return System.Math.Clamp(top - feet.Y, 0, 0.9);
    }

    /// <summary>So hoch liegen zwei Bretter dort auf: auf dem höchsten Schnee darunter.</summary>
    public static double Rides(IBlockAccess world, Vec3d feet)
    {
        const double h = 0.2;
        double most = Above(world, feet);
        foreach (var (dx, dz) in ((double, double)[])[(h, h), (-h, h), (h, -h), (-h, -h)]) most = System.Math.Max(most, Above(world, feet + new Vec3d(dx, 0, dz)));
        return most;
    }

    /// <summary>Gefälle in Fahrtrichtung (Höhe je Weg, bergab positiv), über zwei Blöcke nach vorn und hinten gemittelt.</summary>
    public static double Slope(IBlockAccess world, Vec3d feet, double yaw)
    {
        double dx = -System.Math.Sin(yaw), dz = -System.Math.Cos(yaw), sum = 0;
        foreach (double d in (ReadOnlySpan<double>)[1, 2]) sum += Ground(world, feet, -d * dx, -d * dz) - Ground(world, feet, d * dx, d * dz);
        return System.Math.Clamp(sum / 6, -1, 1);
    }

    private static double Ground(IBlockAccess world, Vec3d feet, double dx, double dz)
    {
        int x = (int)System.Math.Floor(feet.X + dx), z = (int)System.Math.Floor(feet.Z + dz), top = (int)System.Math.Floor(feet.Y + 2.1);
        for (int y = top; y > top - 6; y--)
            if (BlockRegistry.IsSolid(world.GetBlock(x, y, z)) && !SnowLayers.Is(world.GetBlock(x, y, z))) return y + 1;
        return top - 5;
    }
}
