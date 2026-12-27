using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Sattelzeug am Reittier (Content/Riding): Sattel mit Decke und Steigbügeln, Satteltaschen und Zaumzeug mit Zügeln, alles an seinen Gelenken. Die Maße
// liest jedes Stück vom Körper des Tiers ab (Wapiti, früher gezähmter Rothirsch).
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, Tack Part), Figure?> Tacks = new();

    /// <summary>Ein Stück Sattelzeug für dieses Tier (<see cref="Tack.Saddle"/>, <see cref="Tack.Bridle"/> oder <see cref="Tack.Bags"/>).</summary>
    public static Figure? TackFor(EntityKind kind, byte variant, Tack part) => Tacks.GetOrAdd((kind, variant, part), k => k.Part switch
    {
        Tack.Saddle => SaddleFigure(k.Kind, k.Variant),
        Tack.Bags => BagsFigure(k.Kind, k.Variant, sturdy: false),
        Tack.Bags | Tack.SturdyBags => BagsFigure(k.Kind, k.Variant, sturdy: true),
        Tack.Bridle => MakeHalter(k.Kind, k.Variant, k.Kind == EntityKind.Deer ? Breeds.RedDeer : (byte)0, bridle: true)?.Figure,
        _ => null,
    });

    private static Paint Cloth(int rgb, float grain) => (p, _) => Coat.Grain(Coat.Rgb(rgb), p, grain);

    /// <summary>Der rechte Umriss des Rumpfs um diese Stelle, von unten (Bauch) nach oben (Rücken): (seitlich, Höhe).</summary>
    private static List<Vector2> Girth(Figure deer, float z, float half)
    {
        var cut = new[] { -half, 0, half }.SelectMany(k => Cut(deer, Joint.Body, new Vector3(0, 0, z + k), Vector3.UnitY)).Select(p => p with { X = MathF.Abs(p.X) }).ToList();
        return Hull(cut, 0.03f);
    }

    /// <summary>Wie weit der Rumpf in dieser Höhe zur Seite reicht.</summary>
    private static float Flank(List<Vector2> hull, float y)
    {
        float x = 0;
        for (int i = 0; i + 1 < hull.Count; i++)
            if (hull[i].Y <= y && y <= hull[i + 1].Y) x = MathF.Max(x, float.Lerp(hull[i].X, hull[i + 1].X, (y - hull[i].Y) / MathF.Max(1e-5f, hull[i + 1].Y - hull[i].Y)));
        return x == 0 ? hull.Max(p => p.X) : x;
    }

    /// <summary>Ein Band um den Rumpf, vom Rücken auf beiden Seiten bis hinab auf <paramref name="from"/>.</summary>
    private static void Drape(FigureBuilder b, List<Vector2> hull, float z, float halfLong, float from, float lift, float thick, Paint paint)
    {
        var ring = new List<Vector2>();
        for (int i = 0; i < hull.Count; i++)
        {
            if (hull[i].Y < from)
            {
                if (i + 1 < hull.Count && hull[i + 1].Y > from) ring.Add(Vector2.Lerp(hull[i], hull[i + 1], (from - hull[i].Y) / (hull[i + 1].Y - hull[i].Y)));
                continue;
            }
            ring.Add(hull[i]);
        }
        if (ring.Count < 2) return;
        float top = ring[^1].Y, mid = ring.Average(p => p.Y);
        Vector2 Out(Vector2 p) => p + new Vector2(lift, lift * (p.Y >= top - 0.02f ? 1 : p.Y < mid ? -0.4f : 0.6f));
        void Strip(Vector3 from3, Vector3 to3)
        {
            var along = to3 - from3;
            float length = along.Length();
            if (length < 1e-4f) return;
            along /= length;
            var across = Vector3.UnitZ;
            b.Cuboid(Joint.Body, (from3 + to3) / 2, along * (length / 2 + thick * 0.4f), across * halfLong, Vector3.Normalize(Vector3.Cross(along, across)) * thick / 2, paint);
        }
        Vector3 At(Vector2 p, int s) => new(p.X * s, p.Y, z);
        Strip(At(Out(ring[^1]), -1), At(Out(ring[^1]), 1));
        for (int i = 0; i + 1 < ring.Count; i++)
            foreach (int s in (int[])[-1, 1]) Strip(At(Out(ring[i]), s), At(Out(ring[i + 1]), s));
    }

    private static (Figure Deer, FigureBuilder Builder, float Top) OnDeer(EntityKind kind, byte variant)
    {
        var deer = Mounts.FigureOf(kind, variant);
        var b = new FigureBuilder { Texels = 48 };
        foreach (var (joint, parent, pivot) in deer.Joints) b.Pivot(joint, parent, pivot.X, pivot.Y, pivot.Z);
        return (deer, b, (float)(Mounts.Back(kind, variant).Top / deer.Scale));
    }

    private static Figure SaddleFigure(EntityKind kind, byte variant)
    {
        var (deer, b, top) = OnDeer(kind, variant);
        const float Z = Mounts.SaddleZ;
        var hull = Girth(deer, Z, 0.14f);
        var (blanket, gold, leather, dark, iron) = (Cloth(0x8A3A2C, 0.14f), Cloth(0xC9A35A, 0.12f), Cloth(0x8E5A2E, 0.16f), Cloth(0x50321C, 0.14f), Cloth(0x8C8B86, 0.1f));
        Drape(b, hull, Z, 0.19f, top - 0.27f, 0.008f, 0.012f, blanket);
        Drape(b, hull, Z - 0.192f, 0.008f, top - 0.27f, 0.012f, 0.012f, gold);
        Drape(b, hull, Z + 0.192f, 0.008f, top - 0.27f, 0.012f, 0.012f, gold);
        Drape(b, hull, Z, 0.15f, top - 0.12f, 0.022f, 0.022f, leather);          // Sattelblatt
        Drape(b, hull, Z - 0.02f, 0.025f, -1, 0.016f, 0.012f, dark);             // Bauchgurt
        float seat = top + 0.04f;
        b.Box(Joint.Body, new(0, seat, Z + 0.01f), new(0.17f, 0.05f, 0.24f), leather);
        b.Box(Joint.Body, new(0, seat + 0.045f, Z - 0.135f), new(0.13f, 0.09f, 0.05f), dark, pitch: -0.25f); // Vorderzwiesel
        b.Box(Joint.Body, new(0, seat + 0.1f, Z - 0.146f), new(0.05f, 0.04f, 0.04f), leather);
        b.Box(Joint.Body, new(0, seat + 0.04f, Z + 0.14f), new(0.18f, 0.085f, 0.05f), dark, pitch: 0.3f);    // Hinterzwiesel
        foreach (int s in (int[])[-1, 1])
        {
            float x = (Flank(hull, top - 0.2f) + 0.035f) * s, low = top - 0.38f;
            b.Box(Joint.Body, new(x, top - 0.23f, Z - 0.03f), new(0.014f, 0.3f, 0.035f), dark);              // Riemen
            b.Box(Joint.Body, new(x + 0.012f * s, low - 0.012f, Z - 0.03f), new(0.05f, 0.018f, 0.075f), iron); // Steigbügel
            b.Box(Joint.Body, new(x + 0.012f * s, low + 0.022f, Z - 0.064f), new(0.012f, 0.06f, 0.012f), iron);
            b.Box(Joint.Body, new(x + 0.012f * s, low + 0.022f, Z + 0.004f), new(0.012f, 0.06f, 0.012f), iron);
        }
        return b.Build(deer.Gait, deer.Scale);
    }

    private static Figure BagsFigure(EntityKind kind, byte variant, bool sturdy)
    {
        var (deer, b, top) = OnDeer(kind, variant);
        const float Z = Mounts.SaddleZ + 0.27f;
        var hull = Girth(deer, Z, 0.07f);
        // die festen: dunkleres Leder, etwas größer, mit Eisenschnallen
        var (leather, dark, iron) = (Cloth(sturdy ? 0x5C3222 : 0x9A6235, 0.18f), Cloth(sturdy ? 0x33201A : 0x5A3820, 0.14f), Cloth(sturdy ? 0x9A9B98 : 0xB9A36A, 0.1f));
        float wide = sturdy ? 1.18f : 1;
        Drape(b, hull, Z, 0.045f, top - 0.14f, 0.012f, 0.014f, dark);            // Riemen über den Rücken
        foreach (int s in (int[])[-1, 1])
        {
            float x = (Flank(hull, top - 0.18f) + 0.06f) * s;
            b.Box(Joint.Body, new(x, top - 0.2f, Z), new(0.11f, 0.2f * wide, 0.19f * wide), leather);
            b.Box(Joint.Body, new(x + 0.004f * s, top - 0.12f, Z), new(0.122f, 0.07f, 0.2f * wide), dark);   // Klappe
            b.Box(Joint.Body, new(x + 0.063f * s, top - 0.17f, Z), new(0.012f, 0.05f, 0.03f), iron);  // Schnalle
        }
        return b.Build(deer.Gait, deer.Scale);
    }
}
