using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    // ---------------- Gemeinsames von Schaf und Ziege: gespaltene Klauen und gerilltes Horn ----------------

    /// <summary>Gespaltene Klaue: zwei dunkle Quader nebeneinander, unten flach auf dem Boden, vorn länger als hinten. <paramref name="top"/>: Höhe des Kronrands.</summary>
    private static void CaprineHoof(FigureBuilder b, Joint foot, float x, float z, float size, float top) => FigureBuilder.Both(toe =>
    {
        float at = x + toe * 0.0235f * size;
        b.Beam(foot, new(at, top, z), new(at, 0.002f, z), 0.041f * size, (toe * x > 0 ? 0.055f : 0.058f) * size, 0.038f * size, (p, _) => Coat.Grain(Coat.Rgb(0x211B17), p));
    });

    /// <summary>
    /// Horn aus kurzen Stücken entlang einer Kurve <paramref name="path"/> (0 an der Wurzel bis 1 an der Spitze). Jedes Stück beginnt mit einer
    /// dunklen Rille, zur Spitze wird das Horn glatt und dunkler.
    /// </summary>
    private static void CaprineHorn(FigureBuilder b, Func<float, Vector3> path, Func<float, float> thickness, int pieces, Vector3 light, Vector3 dark)
    {
        var points = Enumerable.Range(0, pieces + 1).Select(i => path(i / (float)pieces)).ToArray();
        var thick = Enumerable.Range(0, pieces).Select(i => thickness((i + 0.5f) / pieces)).ToArray();
        b.Chain(Joint.Head, points, thick, (p, _) =>
        {
            // nächste Stelle auf der Kurve suchen, gezählt in Stücken
            float best = float.MaxValue, at = 0;
            for (int i = 0; i < pieces; i++)
            {
                var d = points[i + 1] - points[i];
                float t = System.Math.Clamp(Vector3.Dot(p - points[i], d) / d.LengthSquared(), 0, 1), far = Vector3.DistanceSquared(p, points[i] + d * t);
                if (far < best) (best, at) = (far, i + t);
            }
            float along = at / pieces, groove = at - MathF.Floor(at) < 0.42f && along < 0.85f ? 0.5f : 0;
            return Coat.Grain(Coat.Mix(light, dark, groove + 0.6f * Coat.Step(0.55f, 1, along)), p, 0.16f);
        });
    }
}
