using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Ein Brustgeschirr, passend zu einem Tier: Riemen am Rumpf derselben Figur. <see cref="Ring"/>: wo auf der rechten Seite (+X) das Zugseil hängt,
/// links liegt der Ring gespiegelt. Die ersten <paramref name="Straps"/> Quader sind Riemen, dahinter kommen Ringe und Schnallen.
/// <paramref name="Wide"/>: Breite eines Riemens, wie die Figur ohne ihre Größe im Spiel.
/// </summary>
public sealed record CollarFit(Figure Figure, Vector3 Ring, int Straps, float Wide);

// Geschirr für die Arbeit am Göpel: ein breiter Riemen um die Brust, der Bauchgurt hinter den Vorderbeinen und ein Riemen über den Widerrist, der
// den Brustriemen trägt. Jeder Riemen folgt dem Umriss des Tiers. Die Schulterblätter gleiten bei jedem Schritt darunter durch: Außen liegt der
// Riemen über ihrem ganzen Weg, und wo sie nicht immer sind, ist er innen gepolstert bis aufs Fell. Am dicksten ist das Polster beim Rind an der
// Kante vom Rücken zur Flanke: Der Rücken ist dort gestuft, und das Schulterblatt hebt sich bei jedem Schritt darüber. Deshalb passt es Rind,
// Ziege, Schaf und Schwein und steht nirgends ab.
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind, byte, byte, bool), CollarFit?> Collars = new();

    /// <summary>Das Geschirr zu diesem Tier; null, wenn es nicht zieht (<see cref="Draft.Strength"/>).</summary>
    /// <param name="shorn">Für ein geschorenes Hausschaf: enger, sonst stünden die Riemen ohne das Vlies ab.</param>
    public static CollarFit? CollarFor(EntityKind kind, byte variant, byte breed = 0, bool shorn = false) =>
        Collars.GetOrAdd((kind, variant, breed, shorn && InFleece(kind, breed)), k => MakeCollar(k.Item1, k.Item2, k.Item3, k.Item4));

    /// <summary>Worauf ein Geschirr liegt: die Figur, beim geschorenen Hausschaf die ohne Vlies.</summary>
    public static Figure? UnderHarness(EntityKind kind, byte variant, byte breed, bool shorn) => shorn && InFleece(kind, breed) ? WithoutAntlers(kind, variant, breed) : Of(kind, variant, breed);

    private static bool InFleece(EntityKind kind, byte breed) => kind == EntityKind.Sheep && Content.Wool.Fleece.Of(breed).Domestic;

    private static CollarFit? MakeCollar(EntityKind kind, byte variant, byte breed, bool shorn)
    {
        if (Draft.Strength(kind, variant) <= 0 || UnderHarness(kind, variant, breed, shorn) is not { } animal) return null;
        var b = new FigureBuilder { Texels = 64 };
        foreach (var (joint, parent, pivot) in animal.Joints) b.Pivot(joint, parent, pivot.X, pivot.Y, pivot.Z);
        var gait = animal.Gait;
        float shoulder = gait.At(Joint.FrontLeft).Z, length = gait.At(Joint.BackLeft).Z - shoulder;
        float strap = 0.1f * length, thick = MathF.Max(0.014f, 0.02f * length); // Breite und Dicke der Riemen
        float lift = InFleece(kind, breed) && !shorn ? 0.05f : 0.012f; // im Vlies spannt er sich über die Büschel, das Polster füllt die Mulden
        const float Air = 0.003f; // so viel Luft bleibt zum Fell, sonst flimmert es
        int straps = 0;

        var (trunk, blades) = Skin(animal);
        float withers = shoulder + 0.18f * length;
        var (low, high) = Reach(Cut(trunk, Vector3.UnitZ, withers));
        float at = float.Lerp(low, high, 0.36f); // Höhe des Brustriemens
        var inside = new Vector3(0, (low + high) / 2, withers);

        var (hide, edge) = (Coat.Rgb(0x9C6B3C), Coat.Rgb(0x5A3A22));
        Vector3 Bronze(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0xA06E2E), Coat.Rgb(0xE2B25E), Coat.Step(-0.4f, 0.9f, n.Y)), p, 0.1f);

        // Ein Riemen durch diese Punkte, je Stück mit seinem Polster nach innen; across zeigt über seine Breite
        void Strap(List<(Vector2 At, float Pad)> line, Func<Vector2, Vector3> place, Vector3 across, float wide, float heavy)
        {
            var way = line.Select(p => place(p.At)).ToList();
            float half = strap * wide / 2, tall = thick * heavy;
            for (int i = 0; i + 1 < way.Count; i++)
            {
                var along = Vector3.Normalize(way[i + 1] - way[i]);
                // an jedem Knick ein Stück weiter, damit außen keine Lücke bleibt
                float Over(int k) => k <= 0 || k >= way.Count - 1 ? 0
                    : tall * (0.7f - 0.5f * Vector3.Dot(Vector3.Normalize(way[k] - way[k - 1]), Vector3.Normalize(way[k + 1] - way[k])));
                var (from, to) = (way[i] - along * Over(i), way[i + 1] + along * Over(i + 1));
                float w = half * (1 + 0.03f * (i % 2));
                var (on, up) = (way[i], Vector3.Cross(along, across));
                if (Vector3.Dot(up, (from + to) / 2 - inside) < 0) up = -up; // nach außen
                float deep = tall * (1 + 0.05f * (i % 2)) + line[i].Pad;
                b.Cuboid(Joint.Body, (from + to) / 2 - up * line[i].Pad / 2, (to - from) / 2, across * w, up * deep / 2,
                    (p, _) => Coat.Grain(Coat.Mix(hide, edge, MathF.Abs(Vector3.Dot(p - on, across)) > half * 0.56f ? 0.7f : 0), p, 0.16f));
                straps++;
            }
        }

        // Bauchgurt: rings um den Rumpf, gleich hinter den Vorderbeinen, wo ihn die Schulterblätter nicht mehr erreichen
        float girth = System.Math.Clamp(blades.SelectMany(p => p).Where(p => p.Y > at).Max(p => p.Z) + strap * 0.6f, shoulder + 0.3f * length, shoulder + 0.55f * length);
        var belly = Cut(trunk, Vector3.UnitZ, girth);
        var ring = Hug(Around(belly, [], new(0, inside.Y), -90, 90), Air + thick / 2, thick, lift);
        FigureBuilder.Both(s => Strap(ring, p => new Vector3(s * p.X, p.Y, girth), Vector3.UnitZ, 1, 1));

        // Brustriemen: waagerecht vom Bauchgurt über die Schulter um die Brust herum, tief genug, dass der Hals darüber frei bleibt
        var chest = Hug(Around(Cut(trunk, Vector3.UnitY, at), Blades(Vector3.UnitY, at), new(0, girth), 0, -90), Air + thick * 0.43f, thick, lift);
        FigureBuilder.Both(s => Strap(chest, p => new Vector3(s * p.X, at, p.Y), Vector3.UnitY, 1.1f, 0.86f));

        // Riemen über den Widerrist: trägt den Brustriemen, an seinem Fuß hängen die Ringe
        var over = Hug(Around(Cut(trunk, Vector3.UnitZ, withers), Blades(Vector3.UnitZ, withers), new(0, at - strap * 0.62f), 0, 90), Air + thick * 0.57f, thick, lift);
        FigureBuilder.Both(s => Strap(over, p => new Vector3(s * p.X, p.Y, withers), Vector3.UnitZ, 0.8f, 1.14f));

        // vorn am Riemen, in seiner Mitte und hinten
        List<(Vector2 A, Vector2 B)>[] Cut(Vector3[] skin, Vector3 normal, float d) => [.. new[] { -0.5f, 0, 0.5f }.Select(k => Section(skin, normal, d + strap * k))];
        List<(Vector2 A, Vector2 B)>[][] Blades(Vector3 normal, float d) => [.. blades.Select(p => Cut(p, normal, d))];
        static (float Low, float High) Reach(List<(Vector2 A, Vector2 B)>[] cuts) =>
            (cuts.Min(c => c.Min(l => MathF.Min(l.A.Y, l.B.Y))), cuts.Max(c => c.Max(l => MathF.Max(l.A.Y, l.B.Y))));
        static float Side(List<(Vector2 At, float Pad)> way, float y) // wie weit außen ein Riemen in dieser Höhe liegt
        {
            for (int i = 0; i + 1 < way.Count; i++)
                if (way[i].At is var a && way[i + 1].At is var c && a.Y <= y && y <= c.Y && c.Y > a.Y) return float.Lerp(a.X, c.X, (y - a.Y) / (c.Y - a.Y));
            return way.Max(p => p.At.X);
        }
        float out_ = Side(over, at) + thick * 1.1f, buckle = Side(ring, at) + thick * 0.7f, radius = strap * 0.42f, wire = MathF.Max(0.02f, 0.026f * length);
        FigureBuilder.Both(s =>
        {
            const int Corners = 6;
            var points = Enumerable.Range(0, Corners + 1).Select(i => i * MathF.Tau / Corners).Select(a => new Vector3(s * out_, at + MathF.Cos(a) * radius, withers + MathF.Sin(a) * radius)).ToArray();
            b.Chain(Joint.Body, points, [.. Enumerable.Repeat(wire, Corners)], Bronze);
            b.Box(Joint.Body, new(s * buckle, at, girth), new(thick, strap * 0.7f, strap * 0.55f), Bronze); // Schnalle am Bauchgurt
        });
        return new CollarFit(b.Build(gait, animal.Scale), new Vector3(out_, at + radius * 0.5f, withers + radius * 0.6f), straps, strap);
    }

    /// <summary>
    /// Was unter dem Geschirr liegt, fest am Rumpf gesehen: der Rumpf, dazu jedes Vorderbein mit seinem Schulterblatt im Stehen und an jeder
    /// Stelle eines Schritts. Je drei Punkte sind ein Dreieck. Einzelne Haarsträhnen zählen nicht, ein Riemen drückt sie an.
    /// </summary>
    private static (Vector3[] Trunk, List<Vector3[]> Blades) Skin(Figure f)
    {
        const int Phases = 12;
        var pose = new AnimalPose();
        var blades = new List<Vector3[]>();
        for (int phase = -1; phase < Phases; phase++)
        {
            pose.Clear();
            if (phase >= 0) AnimalMotion.Set(pose, f.Gait, phase / (double)Phases, Draft.GinPace, 0, 0);
            var mats = f.Matrices(pose);
            Matrix4x4.Invert(mats[f.IndexOf(Joint.Body)], out var back);
            foreach (var leg in (Joint[])[Joint.FrontLeft, Joint.FrontRight])
            {
                var m = mats[f.IndexOf(leg)] * back;
                blades.Add([.. Points(leg).Select(p => Vector3.Transform(p, m))]);
            }
        }
        return ([.. Points(Joint.Body)], blades);

        IEnumerable<Vector3> Points(Joint joint) => f.Indices.Where(i => f.Parts[i] == joint && !Strand(i / 24 * 24)).Select(i => f.Positions[i]);
        bool Strand(int first) => (f.Positions[first] - f.Positions[first + 4]).Length() < 0.034f && (f.Positions[first] - f.Positions[first + 1]).Length() < 0.034f;
    }

    /// <summary>
    /// Schnitt quer zu einer Achse: lauter Strecken, von oben gesehen als (X, Z), von vorn als (X, Y). Beide Seiten liegen übereinander, damit der
    /// Riemen links wie rechts passt.
    /// </summary>
    private static List<(Vector2 A, Vector2 B)> Section(Vector3[] skin, Vector3 normal, float at)
    {
        var found = new List<(Vector2, Vector2)>();
        for (int i = 0; i < skin.Length; i += 3)
        {
            Vector2? first = null;
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (skin[i + k], skin[i + (k + 1) % 3]);
                float da = Vector3.Dot(a, normal) - at, db = Vector3.Dot(b, normal) - at;
                if (da < 0 == db < 0) continue;
                var p = Vector3.Lerp(a, b, da / (da - db));
                var flat = new Vector2(p.X, normal.Y != 0 ? p.Z : p.Y);
                if (first is not { } one) { first = flat; continue; }
                found.Add((one, flat));
                found.Add((one with { X = -one.X }, flat with { X = -flat.X }));
            }
        }
        return found;
    }

    /// <summary>
    /// Der äußere Umriss des Schnitts auf der rechten Seite, von <paramref name="center"/> aus gesehen und von Winkel <paramref name="from"/> bis
    /// <paramref name="to"/> (Grad, 0 zeigt nach rechts): dichte Punkte, darunter jede Ecke, die außen liegt. <c>High</c>: so weit reicht er
    /// irgendwo unter dem Riemen, die Schulterblätter in allen Lagen eingeschlossen, <c>Low</c>: so weit reicht er überall und immer.
    /// </summary>
    private static List<(Vector2 High, Vector2 Low)> Around(List<(Vector2 A, Vector2 B)>[] trunk, List<(Vector2 A, Vector2 B)>[][] blades, Vector2 center, float from, float to)
    {
        (float High, float Low) Reach(float angle)
        {
            var (high, low) = (0f, float.MaxValue);
            for (int i = 0; i < trunk.Length; i++)
            {
                float fur = Far(trunk[i], angle);
                foreach (float far in blades.Select(l => MathF.Max(fur, Far(l[i], angle))).DefaultIfEmpty(fur)) (high, low) = (MathF.Max(high, far), MathF.Min(low, far));
            }
            return (high, low);
        }
        // so weit reicht ein Schnitt in dieser Richtung; ab enough ist die Antwort egal
        float Far(List<(Vector2 A, Vector2 B)> cut, float angle, float enough = float.MaxValue)
        {
            var (sin, cos) = MathF.SinCos(angle);
            float far = 0;
            foreach (var (a, b) in cut)
            {
                var (p, q) = (a - center, b - center);
                float sp = cos * p.Y - sin * p.X, sq = cos * q.Y - sin * q.X; // auf welcher Seite des Strahls
                if (sp < 0 == sq < 0) continue;
                var hit = Vector2.Lerp(p, q, sp / (sp - sq));
                far = MathF.Max(far, hit.X * cos + hit.Y * sin);
                if (far > enough) break;
            }
            return far;
        }
        var (start, end) = (float.DegreesToRadians(MathF.Min(from, to)), float.DegreesToRadians(MathF.Max(from, to)));
        const float Beside = 2e-4f;
        var angles = Enumerable.Range(0, 46).Select(i => float.Lerp(start + Beside, end - Beside, i / 45f)).ToList();
        var cuts = blades.Append(trunk).SelectMany(c => c).ToArray();
        foreach (var p in cuts.SelectMany(c => c).SelectMany(l => (Vector2[])[l.A - center, l.B - center]).Distinct())
        {
            float a = MathF.Atan2(p.Y, p.X), here = p.Length() + 1e-4f;
            if (a <= start + 3 * Beside || a >= end - 3 * Beside || cuts.Any(c => Far(c, a, here) > here)) continue;
            angles.Add(a - Beside);
            angles.Add(a + Beside);
        }
        var line = angles.Order().Select(a =>
        {
            var (way, (high, low)) = (new Vector2(MathF.Cos(a), MathF.Sin(a)), Reach(a));
            return (High: center + way * high, Low: center + way * low);
        }).ToList();
        if (to < from) line.Reverse();
        if (from != 0) line[0] = (line[0].High with { X = 0 }, line[0].Low with { X = 0 });
        if (to != 0) line[^1] = (line[^1].High with { X = 0 }, line[^1].Low with { X = 0 });
        return line;
    }

    /// <summary>
    /// Legt einen Riemen aus möglichst wenigen geraden Stücken auf den Umriss: Er schneidet nirgends ein und hebt nirgends weiter ab als
    /// <paramref name="lift"/>. Danach rückt er um <paramref name="grow"/> nach außen, so weit liegt seine Mitte über dem Fell. Stücke unter
    /// <paramref name="least"/> sind nur erlaubt, wo es nicht anders geht. <c>Pad</c>: Polster auf der Innenseite des Stücks ab diesem Punkt.
    /// </summary>
    private static List<(Vector2 At, float Pad)> Hug(List<(Vector2 High, Vector2 Low)> outline, float grow, float least, float lift)
    {
        const float Rest = 0.012f, Cut = 0.0015f, Thickest = 0.13f;
        var line = outline.Select(p => p.High).ToList();
        int n = line.Count;
        // außen liegt rechts oder links der Laufrichtung, je nachdem, wie herum der Umriss läuft
        float turn = 0;
        for (int i = 1; i + 1 < n; i++) turn += Cross(line[i] - line[0], line[i + 1] - line[0]);
        float side = turn > 0 ? 1 : -1;

        var best = new (float Cost, int From)[n];
        for (int j = 1; j < n; j++)
        {
            best[j] = (float.MaxValue, -1);
            for (int i = j - 1; i >= 0; i--)
            {
                var chord = line[j] - line[i];
                float span = chord.Length();
                if (span < 1e-5f) { if (best[i].Cost < best[j].Cost) best[j] = (best[i].Cost + 0.01f, i); continue; }
                float cost = best[i].Cost + 1 + (span < least ? 1 : 0);
                if (cost >= best[j].Cost) continue;
                bool lies = true;
                for (int k = i + 1; k < j && lies; k++)
                {
                    float under = side * Cross(chord, line[k] - line[i]) / span; // so weit liegt der Umriss unter dem Riemen
                    lies = under > -Cut && under < lift;
                }
                if (lies) best[j] = (cost, i);
            }
        }
        var (way, pads) = (new List<Vector2>(), new List<float>());
        for (int j = n - 1; ; j = best[j].From)
        {
            if (way.Count == 0 || (way[^1] - line[j]).Length() > 1e-3f) way.Add(line[j]);
            if (j == 0) break;
            var (from, chord) = (line[best[j].From], line[j] - line[best[j].From]);
            if (chord.Length() < 1e-3f) continue;
            float gap = Enumerable.Range(best[j].From, j - best[j].From + 1).Max(k => side * Cross(chord, outline[k].Low - from) / chord.Length());
            pads.Add(System.Math.Clamp(gap - Rest, 0, Thickest));
        }
        way.Reverse();
        pads.Reverse();

        // nach außen rücken: an jeder Ecke der Schnittpunkt der beiden verschobenen Seiten
        var moved = new List<(Vector2, float)>();
        for (int i = 0; i < way.Count; i++)
        {
            Vector2 Out(Vector2 d) => Vector2.Normalize(new Vector2(d.Y, -d.X)) * side;
            var n1 = i == 0 ? End(way[0], Out(way[1] - way[0])) : Out(way[i] - way[i - 1]);
            var n2 = i + 1 == way.Count ? End(way[^1], Out(way[^1] - way[^2])) : Out(way[i + 1] - way[i]);
            var mid = Vector2.Normalize(n1 + n2);
            moved.Add((way[i] + mid * (grow / MathF.Max(0.6f, Vector2.Dot(mid, n1))), i < pads.Count ? pads[i] : 0));
        }
        return moved;

        // an der Mitte des Tiers geht der Riemen gerade in die andere Hälfte über
        static Vector2 End(Vector2 p, Vector2 normal) => p.X == 0 ? new Vector2(0, MathF.Sign(normal.Y)) : normal;
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }
}
