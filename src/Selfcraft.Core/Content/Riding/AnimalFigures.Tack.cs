using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Sattelzeug am Reittier (Content/Riding): Sattel mit Decke und Steigbügeln, Satteltaschen, Zaumzeug mit Zügeln, Medaillon an der Stirn,
// Sozius-Sitz und Laterne am Hals, alles an seinen Gelenken. Die Maße liest jedes Stück vom Körper des Tiers ab (Wapiti, früher gezähmter Rothirsch).
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, Tack Part), Figure?> Tacks = new();

    /// <summary>Sattel ohne eigenes Kissen, für ein Tier mit Satteldecke.</summary>
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant), Figure?> BareSaddles = new();

    /// <summary>
    /// Ein Stück Sattelzeug für dieses Tier (<see cref="Tack.Saddle"/>, <see cref="Tack.Bridle"/>, <see cref="Tack.Bags"/>, <see cref="Tack.Medallion"/>
    /// mit Muster, <see cref="Tack.Pillion"/> oder <see cref="Tack.Lantern"/>).
    /// </summary>
    public static Figure? TackFor(EntityKind kind, byte variant, Tack part, bool onBlanket = false) => part == Tack.Saddle && onBlanket
        ? BareSaddles.GetOrAdd((kind, variant), k => SaddleFigure(k.Kind, k.Variant, pad: false))
        : Tacks.GetOrAdd((kind, variant, part), k => k.Part switch
    {
        Tack.Saddle => SaddleFigure(k.Kind, k.Variant),
        Tack.Bags => BagsFigure(k.Kind, k.Variant, sturdy: false),
        Tack.Bags | Tack.SturdyBags => BagsFigure(k.Kind, k.Variant, sturdy: true),
        Tack.Bridle => MakeHalter(k.Kind, (byte)(k.Variant & 15), k.Kind == EntityKind.Deer ? Breeds.RedDeer : (byte)(k.Variant >> 4), bridle: true)?.Figure,
        Tack.Bridle | Tack.Curb => MakeHalter(k.Kind, (byte)(k.Variant & 15), k.Kind == EntityKind.Deer ? Breeds.RedDeer : (byte)(k.Variant >> 4), bridle: true, curb: true)?.Figure,
        Tack.Pillion => PillionFigure(k.Kind, k.Variant, sturdy: false),
        Tack.Pillion | Tack.SturdyPillion => PillionFigure(k.Kind, k.Variant, sturdy: true),
        Tack.Lantern => LanternFor(k.Kind, k.Variant, World.Lamps.ByKey(World.LampKind.Lantern).First),
        var medal when (medal & Tack.Medallion) != 0 => MedalFigure(k.Kind, k.Variant, Mounts.DesignOf(medal)),
        _ => null,
    });

    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, ushort Lantern), Figure> Lanterns = new();

    /// <summary>Diese Laterne am Hals des Tiers, in ihrem Metall und mit ihrem Futter.</summary>
    public static Figure LanternFor(EntityKind kind, byte variant, ushort lantern) =>
        Lanterns.GetOrAdd((kind, variant, World.Lamps.Of(lantern)!.First), k => LanternFigure(k.Kind, k.Variant, World.Lamps.Of(k.Lantern)!));

    private static Paint Sheet(int tile)
    {
        var (r, g, b) = Meshing.TextureAtlas.AverageColor(tile);
        return Cloth(r << 16 | g << 8 | b, 0.12f);
    }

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

    private static Figure SaddleFigure(EntityKind kind, byte variant, bool pad = true)
    {
        var (deer, b, top) = OnDeer(kind, variant);
        const float Z = Mounts.SaddleZ;
        var hull = Girth(deer, Z, 0.14f);
        var (blanket, gold, leather, dark, iron) = (Cloth(0x8A3A2C, 0.14f), Cloth(0xC9A35A, 0.12f), Cloth(0x8E5A2E, 0.16f), Cloth(0x50321C, 0.14f), Cloth(0x8C8B86, 0.1f));
        if (pad)
        {
            Drape(b, hull, Z, 0.19f, top - 0.27f, 0.008f, 0.012f, blanket);
            Drape(b, hull, Z - 0.192f, 0.008f, top - 0.27f, 0.012f, 0.012f, gold);
            Drape(b, hull, Z + 0.192f, 0.008f, top - 0.27f, 0.012f, 0.012f, gold);
        }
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

    private static Figure PillionFigure(EntityKind kind, byte variant, bool sturdy)
    {
        var (deer, b, _) = OnDeer(kind, variant);
        const float Z = Mounts.PillionZ;
        float top = (float)(Mounts.Back(kind, variant, Z).Top / deer.Scale);
        var hull = Girth(deer, Z, 0.07f);
        var (blanket, seat, rim) = (Cloth(0x8A3A2C, 0.14f), Cloth(sturdy ? 0x4E2C20 : 0x8E5A2E, 0.16f), Cloth(sturdy ? 0x9A9B98 : 0x50321C, 0.12f));
        Drape(b, hull, Z, 0.09f, top - 0.16f, 0.006f, 0.01f, blanket);
        Drape(b, hull, Z + 0.05f, 0.018f, -1, 0.012f, 0.01f, rim);                   // zweiter Gurt um den Bauch
        b.Box(Joint.Body, new(0, top + 0.022f, Z), new(0.17f, 0.045f, 0.19f), seat); // Polster
        b.Box(Joint.Body, new(0, top + 0.08f, Z + 0.11f), new(0.15f, 0.09f, 0.03f), seat, pitch: 0.3f); // Lehne
        foreach (int s in (int[])[-1, 1])
            b.Box(Joint.Body, new(0.095f * s, top + 0.028f, Z), new(0.014f, 0.022f, 0.2f), rim);
        return b.Build(deer.Gait, deer.Scale);
    }

    private static Figure MedalFigure(EntityKind kind, byte variant, int design)
    {
        var (deer, b, _) = OnDeer(kind, variant);
        var head = deer.Gait.At(Joint.Head);
        float e = head.Z - deer.Gait.At(Joint.Eyes).Z; // Maß des Kopfes
        // die Höhe des Schädels auf der Mittellinie: dort, wo der Schnitt durch den Kopf X = 0 kreuzt (Geweih und Ohren sitzen daneben)
        float TopAt(float z)
        {
            var cut = Cut(deer, Joint.Head, new Vector3(0, head.Y, z), Vector3.UnitY);
            float top = float.MinValue;
            for (int i = 0; i + 1 < cut.Count; i += 2)
            {
                var (p, q) = (cut[i], cut[i + 1]);
                if (MathF.Min(p.X, q.X) <= 0 && MathF.Max(p.X, q.X) >= 0)
                    top = MathF.Max(top, q.X == p.X ? MathF.Max(p.Y, q.Y) : float.Lerp(p.Y, q.Y, -p.X / (q.X - p.X)));
            }
            return head.Y + top;
        }
        // die Stirn: vorn am Schädel, wo er zur Schnauze hin abbricht
        float brow = TopAt(head.Z - e), face = head.Z - e;
        while (face > head.Z - 3 * e && TopAt(face - 0.004f) > brow - 0.015f) face -= 0.004f;
        // die Breite des Schädels dort; die Augsprossen eines Hirschs liegen höher und zählen nicht
        float half = Cut(deer, Joint.Head, new Vector3(0, head.Y, face + 0.012f), Vector3.UnitY)
            .Where(p => head.Y + p.Y is var y && y <= brow + 0.01f && y >= brow - 0.06f).Max(p => MathF.Abs(p.X));
        float r = 0.55f * half, unit = r / 3.6f;
        var (bronze, dark, leather) = (Cloth(0xC08A3C, 0.14f), Cloth(0x3A2416, 0.1f), Cloth(0x8E5A2E, 0.16f));
        // Stirnband quer über den Schädel und an beiden Seiten hinab
        b.Box(Joint.Head, new(0, brow + 0.003f, face + 0.012f), new(2 * half + 0.012f, 0.008f, 0.024f), leather);
        foreach (int side in (int[])[-1, 1]) b.Box(Joint.Head, new(side * (half + 0.004f), brow - 0.045f, face + 0.012f), new(0.008f, 0.1f, 0.024f), leather);
        // die Scheibe steht vor der Stirn, oben etwas zurückgeneigt
        var up = Vector3.Normalize(new Vector3(0, 1, 0.25f));
        var front = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitX)); // zum Betrachter vor dem Tier
        if (front.Z > 0) front = -front;
        var disc = new Vector3(0, brow - 0.1f * r, face - 0.008f);
        void Plate(Vector3 at, float wide, float tall, float thick, Paint paint) =>
            b.Cuboid(Joint.Head, at, Vector3.UnitX * wide, up * tall, front * thick, paint);
        Plate(disc, r, r * 0.72f, 0.006f, bronze);
        Plate(disc, r * 0.72f, r, 0.0065f, bronze);
        foreach (var (x0, y0, x1, y1) in Content.Riding.Tacks.MedalPattern(design))
            Plate(disc + front * 0.007f - Vector3.UnitX * (((x0 + x1) / 2 - 8) * unit) + up * (((y0 + y1) / 2 - 5) * unit),
                (x1 - x0) / 2 * unit, (y1 - y0) / 2 * unit, 0.002f, dark);
        return b.Build(deer.Gait, deer.Scale);
    }

    private static Figure LanternFigure(EntityKind kind, byte variant, World.LampKind lantern)
    {
        var (deer, b, _) = OnDeer(kind, variant);
        var (neck, head) = (deer.Gait.At(Joint.Neck), deer.Gait.At(Joint.Head));
        var along = Vector3.Normalize(head - neck);
        var up = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, along)); // quer zum Hals, nach oben
        var mid = Vector3.Lerp(neck, head, 0.42f);
        var cut = Cut(deer, Joint.Neck, mid, up);
        float wide = cut.Max(p => MathF.Abs(p.X)) + 0.006f, low = cut.Min(p => p.Y) - 0.006f, high = cut.Max(p => p.Y) + 0.006f;
        var (leather, metal, glass) = (Cloth(0x50321C, 0.14f), Sheet(World.Lamps.TileOf(lantern)), Cloth(0xFFD27A, 0.06f));
        float size = lantern.Small ? 0.72f : 1;
        // Halsriemen
        foreach (float y in (float[])[low, high]) b.Cuboid(Joint.Neck, mid + up * y, Vector3.UnitX * wide, along * 0.022f, up * 0.006f, leather);
        foreach (int s in (int[])[-1, 1]) b.Cuboid(Joint.Neck, mid + up * ((low + high) / 2) + Vector3.UnitX * (wide * s), Vector3.UnitX * 0.006f, along * 0.022f, up * ((high - low) / 2), leather);
        // Laterne: hängt unter dem Riemen senkrecht
        var hang = mid + up * low;
        void Part(float x, float y, float z, float wide, float tall, float deep, Paint paint) => b.Box(Joint.Neck, hang + new Vector3(x, y, z) * size, new Vector3(wide, tall, deep) * size, paint);
        Part(0, -0.025f, 0, 0.012f, 0.05f, 0.012f, metal);    // Bügel
        Part(0, -0.055f, 0, 0.09f, 0.022f, 0.09f, metal);     // Deckel
        Part(0, -0.038f, 0, 0.045f, 0.022f, 0.045f, metal);
        Part(0, -0.175f, 0, 0.085f, 0.018f, 0.085f, metal);   // Boden
        foreach (int sx in (int[])[-1, 1])
        foreach (int sz in (int[])[-1, 1])
            Part(0.033f * sx, -0.115f, 0.033f * sz, 0.012f, 0.105f, 0.012f, metal);
        if (lantern.Lining != World.Lining.None)
        {
            var lining = Sheet(World.Lanterns.TileOf(World.Lanterns.MetalOf(lantern.Lining)));
            Part(0, -0.158f, 0, 0.064f, 0.02f, 0.064f, lining);   // Rand am Boden
            Part(0, -0.069f, 0, 0.064f, 0.008f, 0.064f, lining);  // unter dem Deckel
            Part(0, -0.045f, 0, 0.056f, 0.006f, 0.056f, lining);  // Kappe
        }
        b.Glow = 1;
        Part(0, -0.112f, 0, 0.056f, 0.09f, 0.056f, glass);
        b.Glow = 0;
        return b.Build(deer.Gait, deer.Scale);
    }
}
