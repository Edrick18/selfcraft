using System.Collections.Generic;
using System.Numerics;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was beim Heuballen über den Würfel hinaussteht: abstehende und quer liegende Halme und zwei Schnüre rundum. Die Seiten sind wie bei
/// <see cref="Models.Emit"/> nach ihrer Richtung gezählt: 0 +X, 1 −X, 2 +Y, 3 −Y, 4 +Z, 5 −Z.
/// </summary>
public static partial class Models
{
    public const int HayVariants = 4;

    /// <summary>Entlang welcher Achse die Halme liegen: aufrecht y, liegend x oder z.</summary>
    private static int HayAxis(ushort id) => id == TrophyIds.HayWe ? 0 : id == TrophyIds.HayNs ? 2 : 1;

    private static Vector3 Unit(int axis) => axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ;

    public static IReadOnlyList<ModelBox> HayDressing(ushort id, int side, int variant) =>
        TrophyShape((-5, HayAxis(id) * 6 + side, variant), () => Straw(HayAxis(id), side, variant));

    private static List<ModelBox> Straw(int axis, int side, int variant)
    {
        int light = Wood(DecoPack.TrophyStraw), dark = Wood(DecoPack.TrophyStrawDark), twine = Wood(DecoPack.TrophyTwine);
        int n = side / 2;
        float way = (side & 1) == 0 ? 1 : -1;
        uint seed = (uint)(axis * 97 + side * 13 + variant * 7919 + 1);
        float Next(float a, float b)
        {
            seed = unchecked(seed * 1103515245 + 12345);
            return a + (b - a) * ((seed >> 8) % 1000) / 1000f;
        }
        // ein Punkt: a und b auf der Fläche (in den beiden anderen Achsen), out_ davor
        Vector3 At(int first, float a, float b, float outward)
        {
            Span<float> p = stackalloc float[3];
            p[n] = (way > 0 ? 16 : 0) + way * outward;
            p[first] = a;
            p[3 - n - first] = b;
            return new(p[0], p[1], p[2]);
        }
        var c = new Carving();
        if (n == axis)
        {
            // die Schnittseite: kurze Stoppeln, alle ein wenig schief
            int u = (n + 1) % 3;
            for (int i = 0; i < 18; i++)
            {
                float a = Next(0.6f, 15.4f), b = Next(0.6f, 15.4f);
                c.Rod(At(u, a, b, -0.2f), At(u, a + Next(-0.6f, 0.6f), b + Next(-0.6f, 0.6f), Next(0.4f, 1.5f)), 0.36f, 0.3f, i % 3 == 0 ? dark : light);
            }
        }
        else
        {
            // lange Halme längs der Achse, ein Ende hebt sich ab; an den Kanten ragen sie über
            for (int i = 0; i < 16; i++)
            {
                float along = Next(0, 16), across = Next(0.3f, 15.7f), len = Next(2.6f, 6.4f) * (Next(0, 1) < 0.5f ? -1 : 1);
                float end = System.Math.Clamp(along + len, -1.6f, 17.6f);
                c.Rod(At(axis, along, across, 0.08f), At(axis, end, across + Next(-1.5f, 1.5f), Next(0.25f, 1.5f)), 0.3f, 0.2f, i % 3 == 0 ? dark : light);
            }
            // zwei Schnüre quer herum, mit einem Knoten; an den Ecken deckt die erste Seite den Winkel
            int round = 3 - n - axis;
            float reach = n < round ? 0.42f : 0;
            foreach (float at in (float[])[4.5f, 11.5f])
            {
                var a = At(axis, at, -reach, 0.2f);
                var b = At(axis, at, 16 + reach, 0.2f);
                // eine dünne Schnur: quer zur Achse 0,46 breit, vor der Fläche 0,3 dick
                var h = Unit(axis) * 0.23f + Unit(n) * 0.15f;
                Vector3 low = Vector3.Min(a, b) - h, high = Vector3.Max(a, b) + h;
                c.Span(low.X, low.Y, low.Z, high.X, high.Y, high.Z, twine);
                if (side == 4 || side == 0 && axis == 2)
                {
                    float knot = Next(5, 11);
                    c.Rod(At(axis, at - 0.45f, knot - 0.45f, 0.5f), At(axis, at + 0.45f, knot + 0.45f, 0.5f), 0.38f, 0.32f, twine);
                    c.Rod(At(axis, at, knot, 0.55f), At(axis, at - 1.6f, knot + 0.8f, 0.75f), 0.2f, 0.18f, twine);
                }
            }
        }
        return c.Boxes();
    }

    /// <summary>In der Hand und am Boden als Ding: der ganze Ballen mit allem.</summary>
    public static IReadOnlyList<ModelBox> HayForm() => TrophyShape((-6, 0, 0), () =>
    {
        int side = Wood(DecoPack.TrophyHaySide), end = Wood(DecoPack.TrophyHayEnd);
        var list = new List<ModelBox> { new(0, 0, 0, 16, 16, 16, side, TopTile: end) };
        for (int f = 0; f < 6; f++) list.AddRange(HayDressing(TrophyIds.Hay, f, 0));
        return list;
    });
}
