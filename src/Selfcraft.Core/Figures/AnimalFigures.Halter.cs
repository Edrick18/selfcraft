using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Ein Halfter, passend zu einem Tier: Riemen und Ringe an denselben Gelenken und der Ring unter dem Kinn, an dem das Seil hängt. Die ersten
/// <paramref name="Straps"/> Quader sind Riemen, dahinter kommen die Ringe.
/// </summary>
public sealed record HalterFit(Figure Figure, Vector3 Ring, int Straps);

// Halfter: Nasenriemen um Schnauze und Kiefer, Genickriemen hinter Hörnern und Ohren rings um den Halsansatz, Backenriemen dazwischen, Ringe aus Bronze
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind, byte, byte), HalterFit?> Halters = new();

    /// <summary>Das Halfter zu diesem Tier; null, wenn es keines trägt (<see cref="Draft.Strength"/>).</summary>
    public static HalterFit? HalterFor(EntityKind kind, byte variant, byte breed = 0) => Halters.GetOrAdd((kind, variant, breed), k => MakeHalter(k.Item1, k.Item2, k.Item3));

    /// <summary>
    /// Wo die Riemen sitzen: je ein Punkt oben und unten als (Z, Y) ab dem Kopfgelenk, gemessen in Augenabständen (Kopfgelenk bis Auge). Was weiter
    /// außen liegt als <paramref name="NoseWide"/>, sind Hauer. Der Genickriemen liegt quer zum Hals und hängt am Hals, damit er beim Fressen nicht
    /// absteht; <paramref name="Cheek"/>: Höhe, in der ihn der Backenriemen trifft, nah am Kopfgelenk, damit sich dort nichts verschiebt.
    /// </summary>
    private readonly record struct HalterPlace(Vector2 NoseTop, Vector2 NoseLow, float NoseWide, Vector2 PollTop, Vector2 PollLow, float Cheek);

    private static HalterPlace HalterPlaceOf(EntityKind kind) => kind switch
    {
        EntityKind.Cattle => new(new(-2.26f, 0.37f), new(-1.6f, -1.48f), 1, new(1.1f, 0.78f), new(-0.37f, -1.22f), 0.1f),
        EntityKind.Goat => new(new(-2.26f, 0.69f), new(-1.81f, -0.86f), 0.9f, new(1f, 0.7f), new(-0.5f, -0.4f), 0.15f),
        EntityKind.Sheep => new(new(-2.25f, 0.6f), new(-1.78f, -1f), 0.9f, new(0.75f, 0.85f), new(-0.5f, -0.75f), 0.1f),
        EntityKind.Deer or EntityKind.Wapiti => new(new(-2.3f, 0.35f), new(-1.9f, -1.05f), 0.8f, new(0.7f, 0.95f), new(-0.3f, -0.85f), 0.1f), // Zaumzeug (Content/Riding)
        _ => new(new(-2.6f, -0.5f), new(-1.85f, -1.63f), 0.56f, new(0.08f, 1.35f), new(0.18f, -1.5f), 0f), // Schwein
    };

    private static HalterFit? MakeHalter(EntityKind kind, byte variant, byte breed, bool bridle = false, bool curb = false)
    {
        if (!bridle && Draft.Strength(kind, variant) <= 0 || Of(kind, variant, breed) is not { } animal) return null;
        // Am Kopf nach dem gewöhnlichen Schwein gemessen: Der alte Keiler hat denselben Schädel, seine Hauer hielten die Riemen sonst vom Fell ab
        var skull = kind == EntityKind.Pig && breed == Breeds.ElderBoar ? Of(kind, variant, Breeds.Boar)! : animal;
        var b = new FigureBuilder { Texels = 64 };
        foreach (var (joint, parent, pivot) in animal.Joints) b.Pivot(joint, parent, pivot.X, pivot.Y, pivot.Z);
        var head = animal.Gait.At(Joint.Head);
        float e = head.Z - animal.Gait.At(Joint.Eyes).Z; // Maß des Kopfes: alles wächst mit
        var place = HalterPlaceOf(kind);
        float strap = 0.34f * e, thick = MathF.Max(0.012f, 0.1f * e); // Breite und Dicke der Riemen
        const float Air = 0.003f; // so viel Luft bleibt zum Fell, sonst flimmert es
        int straps = 0;

        // helles Leder mit dunklen Kanten: Auf rotbraunem wie auf schwarzem Fell muss man es sehen
        var (hide, edge) = curb ? (Coat.Rgb(0xA2683A), Coat.Rgb(0x4E3018)) : (Coat.Rgb(0xB98A54), Coat.Rgb(0x6E4A2A));
        Paint Leather(Vector3 on, Vector3 across) => (p, _) =>
            Coat.Grain(Coat.Mix(hide, edge, MathF.Abs(Vector3.Dot(p - on, across)) > strap * 0.28f ? 0.75f : 0), p, 0.16f);
        Vector3 Bronze(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0xA06E2E), Coat.Rgb(0xE2B25E), Coat.Step(-0.4f, 0.9f, n.Y)), p, 0.1f);
        Vector3 At(Vector2 zy) => head + new Vector3(0, zy.Y * e, zy.X * e);

        // Ein Riemen von einem Punkt zum nächsten: across zeigt quer über seine Breite, thicker hebt ihn, wo zwei übereinanderliegen
        void Strip(Joint joint, Vector3 from, Vector3 to, Vector3 across, float over, float wide = 1)
        {
            var along = Vector3.Normalize(to - from);
            across = Vector3.Normalize(across - along * Vector3.Dot(across, along));
            b.Cuboid(joint, (from + to) / 2, along * ((to - from).Length() / 2 + over), across * strap * wide / 2, Vector3.Cross(along, across) * thick / 2, Leather(from, across));
            straps++;
        }

        // Ein Riemen rings herum, straff wie eine Schnur um den Schnitt durch das Tier; liefert den Punkt außen in der Höhe at (sonst etwas unter der Mitte) und den tiefsten
        (Vector3 Side, Vector3 Lowest) Loop(Joint joint, Vector2 top, Vector2 low, float most, float? at, float over)
        {
            var (from, to) = (At(low), At(top));
            var up = Vector3.Normalize(to - from);
            var across = Vector3.Cross(Vector3.UnitX, up);
            float length = (to - from).Length(), slack = 0.3f * e;
            var cut = new[] { -0.5f, 0, 0.5f }.SelectMany(k => Cut(joint == Joint.Head ? skull : animal, joint, from + across * strap * k, up))
                .Where(p => MathF.Abs(p.X) < most * e && p.Y > -slack && p.Y < length + slack).Select(p => p with { X = MathF.Abs(p.X) }).ToList();
            var hull = Hull(cut, thick);
            float grow = Air + thick / 2;
            var ring = new List<Vector2>();
            for (int i = 0; i < hull.Count; i++)
            {
                // jede Seite um die halbe Dicke nach außen, die Ecken sind die Schnittpunkte
                var (prev, here, next) = (i == 0 ? hull[0] - Vector2.UnitX : hull[i - 1], hull[i], i + 1 == hull.Count ? hull[i] - Vector2.UnitX : hull[i + 1]);
                Vector2 Out(Vector2 way) => Vector2.Normalize(new Vector2(-way.Y, way.X)) * -1;
                var (n1, n2) = (Out(here - prev), Out(next - here));
                if (i == 0) n1 = -Vector2.UnitY;
                if (i + 1 == hull.Count) n2 = Vector2.UnitY;
                var mid = Vector2.Normalize(n1 + n2);
                ring.Add(here + mid * (grow / MathF.Max(0.5f, Vector2.Dot(mid, n1))));
            }
            Vector3 On(Vector2 p, int s = 1) => from + up * p.Y + new Vector3(p.X * s, 0, 0);
            Strip(joint, On(ring[0], -1), On(ring[0]), across, thick / 2, over); // unter Kinn oder Kehle
            Strip(joint, On(ring[^1], -1), On(ring[^1]), across, thick / 2, over); // über Nase oder Genick
            for (int i = 0; i + 1 < ring.Count; i++)
                foreach (int s in (int[])[-1, 1]) Strip(joint, On(ring[i], s), On(ring[i + 1], s), across, thick * 0.42f, over * 1.05f);
            float v = at is { } y ? (head.Y + y * e - from.Y) / up.Y : float.Lerp(ring[0].Y, ring[^1].Y, 0.42f), x = ring.Max(p => p.X);
            for (int i = 0; i + 1 < ring.Count; i++)
                if (ring[i].Y <= v && v <= ring[i + 1].Y) x = float.Lerp(ring[i].X, ring[i + 1].X, (v - ring[i].Y) / (ring[i + 1].Y - ring[i].Y));
            return (On(new(x, v)), On(new(0, ring[0].Y - thick / 2)));
        }
        var (nose, chin) = Loop(Joint.Head, place.NoseTop, place.NoseLow, place.NoseWide, null, 1);
        var (poll, _) = Loop(Joint.Neck, place.PollTop, place.PollLow, 9, place.Cheek, 1);

        // Backenriemen vom Nasenriemen zum Genick, straff über die breiteste Stelle der Wange gespannt
        var way = (poll - nose) with { X = 0 };
        way *= 1 - 0.36f * strap / way.Length(); // endet unter dem Genickriemen, nicht dahinter
        var side = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitX));
        const int Steps = 16;
        var line = new List<Vector2> { new(0, nose.X + thick * 0.55f) };
        for (int i = 1; i <= Steps; i++)
        {
            float t = i / (float)Steps;
            float x = i == Steps ? poll.X + thick * 0.55f
                : Cut(skull, Joint.Head, nose with { X = 0 } + way * t, side).Where(p => MathF.Abs(p.X) < 1.12f * e && MathF.Abs(p.Y) < strap * 0.6f).Select(p => MathF.Abs(p.X)).DefaultIfEmpty(0).Max() + Air + thick / 2;
            while (line.Count > 1 && (line[^1].Y - line[^2].Y) * (t - line[^2].X) <= (x - line[^2].Y) * (line[^1].X - line[^2].X)) line.RemoveAt(line.Count - 1);
            line.Add(new(t, x));
        }
        FigureBuilder.Both(s =>
        {
            Vector3 On(Vector2 p) => nose with { X = 0 } + way * p.X + new Vector3(s * p.Y, 0, 0);
            for (int i = 0; i + 1 < line.Count; i++) Strip(Joint.Head, On(line[i]), On(line[i + 1]), side, thick * 0.3f, 0.84f);
        });

        // Zaumzeug (Content/Riding): die Zügel laufen am Hals zurück bis zum Widerrist
        if (bridle)
        {
            var withers = animal.Gait.At(Joint.Neck);
            FigureBuilder.Both(s => b.Chain(Joint.Neck, [poll with { X = s * (poll.X + thick) }, new Vector3(s * 0.11f, withers.Y + 0.03f, withers.Z + 0.02f)], [1.6f * thick],
                (p, _) => Coat.Grain(edge, p, 0.1f)));
        }

        FigureBuilder.Both(s => Ring(nose with { X = s * (nose.X + thick * 0.8f) }, 0.24f * e, 0.085f * e)); // wo die Riemen zusammenlaufen
        // Kandare (Content/Riding/Curb.cs): die langen Anzüge hängen beiderseits vom Maul herab, darunter läuft die Kinnkette
        if (curb)
        {
            float side1 = nose.X + thick * 0.9f, wire = 0.11f * e;
            var top = nose with { X = 0, Y = nose.Y + 0.1f * e };
            var foot = top + new Vector3(0, -1.25f * e, 0.28f * e);
            FigureBuilder.Both(s =>
            {
                b.Chain(Joint.Head, [top with { X = s * side1 }, Vector3.Lerp(top, foot, 0.5f) with { X = s * (side1 + 0.05f * e) }, foot with { X = s * side1 }], [wire, wire], Bronze);
                Ring(foot with { X = s * side1 }, 0.16f * e, 0.07f * e);
            });
            var chain = Vector3.Lerp(top, foot, 0.62f);
            b.Chain(Joint.Head, [chain with { X = -side1 }, chain with { X = side1 }], [0.07f * e], Bronze);
        }
        // Ring unter dem Kinn, quer hängend: daran geht das Seil
        var ring = chin - Vector3.UnitY * 0.2f * e;
        Ring(ring, 0.25f * e, 0.085f * e);
        return new HalterFit(b.Build(animal.Gait, animal.Scale), ring - Vector3.UnitY * 0.25f * e, straps);

        void Ring(Vector3 at, float radius, float wire)
        {
            const int Corners = 6;
            var points = Enumerable.Range(0, Corners + 1).Select(i => i * MathF.Tau / Corners).Select(a => at + new Vector3(0, MathF.Cos(a), MathF.Sin(a)) * radius).ToArray();
            b.Chain(Joint.Head, points, [.. Enumerable.Repeat(wire, Corners)], Bronze);
        }
    }

    /// <summary>
    /// Rechte Hälfte der Schnur, die straff um die Punkte liegt, von unten nach oben; Kanten kürzer als <paramref name="least"/> fallen weg.
    /// Links ist gespiegelt.
    /// </summary>
    private static List<Vector2> Hull(List<Vector2> points, float least)
    {
        var sorted = points.OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
        var hull = new List<Vector2>();
        foreach (var p in sorted)
        {
            while (hull.Count > 1 && Cross(hull[^1] - hull[^2], p - hull[^1]) <= 1e-7f) hull.RemoveAt(hull.Count - 1);
            if (hull.Count == 1 && p.Y - hull[0].Y < 1e-5f && p.X > hull[0].X) hull.RemoveAt(0);
            hull.Add(p);
        }
        while (hull.Count > 2 && hull[^2].Y > hull[^1].Y - 1e-5f && hull[^2].X >= hull[^1].X) hull.RemoveAt(hull.Count - 1);
        // kurze Kanten: die Ecke außen bleibt
        for (int i = 0; i + 1 < hull.Count && hull.Count > 2;)
            if ((hull[i + 1] - hull[i]).Length() < least)
            {
                var corner = new Vector2(MathF.Max(hull[i].X, hull[i + 1].X), i == 0 ? hull[0].Y : i + 2 == hull.Count ? hull[^1].Y : (hull[i].Y + hull[i + 1].Y) / 2);
                hull[i] = corner;
                hull.RemoveAt(i + 1);
            }
            else i++;
        return hull;
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }

    /// <summary>
    /// Schnitt durch die Teile an <paramref name="joint"/> (zum Kopf gehört der Kiefer): Die Ebene enthält die X-Achse und <paramref name="up"/>.
    /// Liefert Punkte des Umrisses als (seitlich, Höhe entlang <paramref name="up"/> ab <paramref name="at"/>).
    /// </summary>
    private static List<Vector2> Cut(Figure f, Joint joint, Vector3 at, Vector3 up)
    {
        var normal = Vector3.Cross(Vector3.UnitX, up);
        var found = new List<Vector2>();
        for (int i = 0; i < f.Indices.Length; i += 3)
        {
            var part = f.Parts[f.Indices[i]];
            if (part != joint && !(joint == Joint.Head && part == Joint.Jaw)) continue;
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (f.Positions[f.Indices[i + k]] - at, f.Positions[f.Indices[i + (k + 1) % 3]] - at);
                float da = Vector3.Dot(a, normal), db = Vector3.Dot(b, normal);
                if (da < 0 == db < 0) continue;
                var p = Vector3.Lerp(a, b, da / (da - db));
                found.Add(new Vector2(p.X, Vector3.Dot(p, up)));
            }
        }
        return found;
    }
}
