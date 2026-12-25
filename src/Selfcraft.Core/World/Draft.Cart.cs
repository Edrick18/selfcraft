using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Karren: wie seine Räder rollen (für das Bild; der Server kennt nur Ort und Richtung)
public static partial class Draft
{
    /// <summary>So weit neben der Mitte laufen die Räder (Blöcke).</summary>
    public const double CartTrack = 7.7 / 16;

    /// <summary>
    /// Wie weit sich ein Rad um seine Nabe dreht (Bogenmaß, vorwärts größer als 0), wenn der Karren von <paramref name="from"/> nach
    /// <paramref name="to"/> kommt: Was seine Aufstandsstelle in Fahrtrichtung zurücklegt, rollt am Umfang ab. In der Kurve läuft das äußere Rad
    /// schneller, beim Drehen auf der Stelle rollen beide gegeneinander, und quer rutscht es nur.
    /// </summary>
    /// <param name="side">1: das rechte Rad, −1: das linke.</param>
    /// <param name="behind">So weit hinter der Mitte des Karrens liegt die Achse (Blöcke).</param>
    public static double WheelRoll(Vec3d from, double yawFrom, Vec3d to, double yawTo, int side, double radius, double behind = 0)
    {
        double turn = WrapAngle(yawTo - yawFrom);
        var way = Stand(to, yawFrom + turn) - Stand(from, yawFrom);
        var ahead = Ahead(yawFrom + turn / 2);
        return (way.X * ahead.X + way.Z * ahead.Z) / radius;

        Vec3d Stand(Vec3d at, double yaw) => at + new Vec3d(System.Math.Cos(yaw), 0, -System.Math.Sin(yaw)) * (side * CartTrack) - Ahead(yaw) * behind;
    }
}
