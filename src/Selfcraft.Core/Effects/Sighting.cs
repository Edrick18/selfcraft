using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Was ein Taucher von einem Tier wirklich sieht, für Messung und Probelauf: ob es im Bild ist, ob nichts davor steht und wie groß es erscheint.
/// Gerechnet für ein Bild von 1600 × 900 Punkten mit dem Blickwinkel des Spiels (75 Grad in der Höhe).
/// </summary>
public static class Sighting
{
    /// <summary>Höhe des Bilds, und ab dieser Größe (Bildpunkte) erkennt man ein Tier.</summary>
    public const double Height = 900, Clear = 12;

    private const double Aspect = 16 / 9.0;
    private static readonly double Half = System.Math.Tan(75 / 2.0 * System.Math.PI / 180);

    /// <summary>
    /// Länge im Bild in Bildpunkten, 0 außerhalb des Bilds, hinter etwas Dichtem oder hinter mehr als einer Pflanze: Durch eine sieht man noch
    /// hindurch, zwei hintereinander verdecken einen Fisch. Wie trüb das Wasser ist, zählt nicht mit. Von vorn gesehen zählt nur ein Drittel der Länge: So dick ist ein
    /// Fisch ungefähr.
    /// </summary>
    public static double Pixels(IBlockAccess world, Vec3d eye, double yaw, double pitch, Vec3d at, double length, double heading)
    {
        var way = at - eye;
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw), up = System.Math.Sin(pitch), level = System.Math.Cos(pitch);
        var ahead = new Vec3d(-sin * level, up, -cos * level);
        var right = new Vec3d(cos, 0, -sin);
        var top = new Vec3d(sin * up, level, cos * up);
        double deep = Dot(way, ahead), far = way.Length;
        if (deep < 0.3 || System.Math.Abs(Dot(way, right)) > deep * Half * Aspect || System.Math.Abs(Dot(way, top)) > deep * Half) return 0;
        int plants = 0;
        BlockPos? last = null;
        for (double d = 0.3; d < far - 0.2; d += 0.2)
        {
            var p = (eye + way * (d / far)).ToBlockPos();
            if (p == last) continue;
            last = p;
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (BlockRegistry.IsOpaque(id) || BlockRegistry.Get(id).Material == BlockMaterial.Plant && ++plants > 1) return 0;
        }
        double along = Dot(way, new Vec3d(-System.Math.Sin(heading), 0, -System.Math.Cos(heading))) / far;
        return length * System.Math.Max(1 / 3.0, System.Math.Sqrt(System.Math.Max(0, 1 - along * along))) / deep * Height / (2 * Half);
    }

    private static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
}
