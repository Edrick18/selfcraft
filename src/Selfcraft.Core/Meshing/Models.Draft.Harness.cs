using System.Numerics;
using Selfcraft.Core.Figures;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Das Geschirr am Tier: Bauchgurt, Brustblatt und Ringe für die Zugseile, beim Rind dazu ein Joch. Alles misst sich an der Figur, jeder Riemen ist
/// straff um ihren Umriss gespannt und wächst mit ihr; so liegt er bei Rind, Ziege, Schaf und Schwein auf dem Fell.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Geschirr einer Figur: Quader in Blockpixeln in ihrer stehenden Haltung (Größe im Spiel), die ersten <paramref name="Straps"/> liegen auf dem Fell.
    /// Dazu der Ring rechts, an dem das Seil hängt, und die Mitte des Rückens für die Leinen (Blöcke).
    /// </summary>
    public sealed record HarnessShape(IReadOnlyList<ModelBox> Boxes, int Straps, Vector3 Ring, Vector3 Back);

    /// <summary>
    /// Das Brustblatt läuft dort um die Brust, wo der Hals nicht davorsteht: Er bewegt sich beim Fressen, der Rumpf mit dem Geschirr nicht.
    /// <paramref name="yoke"/>: hölzernes Joch auf dem Widerrist.
    /// </summary>
    public static HarnessShape DraftHarness(Figure figure, bool yoke)
    {
        const float Air = 0.06f; // so viel Luft bleibt zum Fell, sonst flimmert es
        float size = figure.Scale * 16;
        List<(Vector3 A, Vector3 B)> Cut(int axis, float at, params Joint[] of) => [.. StrapCut(figure, of, axis, at / size).Select(e => (e.A * size, e.B * size))];
        static StrapEdge Across(Vector3 a, Vector3 b) => new(new(a.Y, System.MathF.Abs(a.X)), new(b.Y, System.MathF.Abs(b.X)));
        var legs = figure.Positions.Where((_, i) => figure.Parts[i] is Joint.FrontLeft or Joint.FrontRight).Select(p => p * size).ToList();

        // Bauchgurt: gleich hinter den Vorderbeinen, wo der Bauch unter seiner ganzen Breite eben ist. Die Höhe des Rumpfs ist das Maß für alles andere
        float behind = legs.Max(p => p.Z), high = Tall(Cut(2, behind, Joint.Body)), unit = high / 11;
        float strap = 0.85f * unit, thick = System.MathF.Max(0.3f, 0.42f * unit);
        float[] Bellies(float z) => [.. new[] { -strap, 0, strap }.Select(d => Belly(Cut(2, z + d, Joint.Body), 0.8f * unit))];
        float girthZ = Enumerable.Range(0, 11).Select(i => behind + strap + (0.2f + 0.2f * i) * unit)
            .MinBy(z => Bellies(z).Max() - Bellies(z).Min() + (z - behind) * 0.1f);
        // Zotteln, die daneben tiefer hängen, drückt das Leder an den Bauch
        float tight = Bellies(girthZ).Min();
        // und am Rücken stehen Wollbüschel neben der Mitte nicht über dem Riemen
        float ridge = new[] { -strap, 0, strap }.Select(d => Cut(2, girthZ + d, Joint.Body).Select(Ridge).Max()).Min() + 0.55f;
        static float Ridge((Vector3 A, Vector3 B) e) => e.A.X * e.B.X > 0 ? float.MinValue : e.A.X == e.B.X ? System.MathF.Max(e.A.Y, e.B.Y) : float.Lerp(e.A.Y, e.B.Y, e.A.X / (e.A.X - e.B.X)); // Höhe genau in der Mitte
        Vector3 Pressed(Vector3 p) => p with { Y = System.Math.Clamp(p.Y, tight, System.MathF.Max(tight, ridge)) };
        List<float> girthPads = [], bandPads = [];
        var girth = StrapAround([.. new[] { -strap, 0, strap }.SelectMany(d => Cut(2, girthZ + d, Joint.Body)).Select(e => Across(Pressed(e.A), Pressed(e.B)))], thick, Air, true, girthPads);
        float low = girth[0].X, top = girth[^1].X;

        // Höhe des Brustblatts: möglichst nah an der Mitte, aber dort, wo die Brust vor dem Hals liegt. Die schmale Wamme gibt unter dem Riemen nach
        bool Firm((Vector3 A, Vector3 B) e) => System.MathF.Max(System.MathF.Abs(e.A.X), System.MathF.Abs(e.B.X)) > 1.1f * unit;
        float Front(float y, params Joint[] of) => Cut(1, y, of).Where(Firm).Select(e => System.MathF.Min(e.A.Z, e.B.Z)).DefaultIfEmpty(float.MaxValue).Min();
        float height = Enumerable.Range(0, 21).Select(i => low + (top - low) * (0.16f + 0.3f * i / 20))
            .MinBy(y => System.MathF.Max(0, Front(y, Joint.Body) - System.MathF.Min(Front(y - strap, Joint.Neck), Front(y + strap, Joint.Neck))) + (low + (top - low) * 0.4f - y) / (top - low) * 1.5f * unit);

        var l = new List<ModelBox>();
        int leather = PlTile(6), bronze = PlTile(2), wood = PlTile(0), end = PlTile(1), pad = PlTile(7);

        // um den Leib
        Hoop(girth, girthZ, strap, thick, leather, float.MinValue, float.MaxValue, pads: girthPads);
        // um die Brust, vorn quer und an beiden Seiten nach hinten zum Gurt
        // Die Schulterblätter gleiten beim Gehen unter dem Riemen vor und zurück: Er drückt sich ein Stück in sie hinein, sonst stünde er dazwischen ab
        float press = 0.28f * unit;
        Vector3 Into(Vector3 p) => p with { X = System.MathF.CopySign(System.MathF.Max(0, System.MathF.Abs(p.X) - press), p.X) };
        Vector3 Till(Vector3 p, Vector3 other) => p.Z <= girthZ ? p : Vector3.Lerp(other, p, (girthZ - other.Z) / (p.Z - other.Z)) with { Z = girthZ }; // am Gurt ist Schluss
        var chest = new[] { -strap, 0, strap }.SelectMany(d => Cut(1, height + d, Joint.Body).Concat(Cut(1, height + d, Joint.FrontLeft, Joint.FrontRight).Select(e => (A: Into(e.A), B: Into(e.B))))
                .Concat(Cut(1, height + d, Joint.Neck).Where(Firm)))
            .Where(e => e.A.Z < girthZ || e.B.Z < girthZ).Select(e => (A: Till(e.A, e.B), B: Till(e.B, e.A))).Select(e => new StrapEdge(new(e.A.Z, System.MathF.Abs(e.A.X)), new(e.B.Z, System.MathF.Abs(e.B.X)))).ToList();
        var hitch = new Vector2(girthZ, StrapAt(girth, height) + thick / 2);
        chest.Add(new(hitch, hitch));
        var band = StrapAround(chest, thick, Air, false, bandPads);
        l.Add(new(-band[0].Y - thick / 2, height - strap, band[0].X - thick / 2, band[0].Y + thick / 2, height + strap, band[0].X + thick / 2, leather));
        for (int i = 0; i + 1 < band.Count; i++)
            foreach (int s in (int[])[-1, 1])
            {
                var (a, b) = (band[i], band[i + 1]);
                float dz = b.X - a.X, dx = s * (b.Y - a.Y), half = System.MathF.Sqrt(dz * dz + dx * dx) / 2 + thick * 0.4f, z = (a.X + b.X) / 2, x = s * (a.Y + b.Y) / 2, wide = strap * (0.98f - 0.025f * i); // jeder etwas schmaler, sonst deckten sich ihre Kanten
                l.Add(new(x - thick / 2 - (s > 0 ? bandPads[i] : 0), height - wide, z - half, x + thick / 2 + (s < 0 ? bandPads[i] : 0), height + wide, z + half, leather, RotY: Degrees(System.MathF.Atan2(dx, dz)), Ox: x, Oy: height, Oz: z));
            }
        int straps = l.Count;

        // Ringe, wo Brustblatt und Gurt sich treffen, und ein Filzpolster unter den Leinen
        float ringX = band[^1].Y + thick * 0.5f, ring = strap * 1.25f;
        foreach (int s in (int[])[-1, 1])
            l.Add(new(s * (ringX + thick * 0.4f) - thick * 0.6f, height - ring, girthZ - ring, s * (ringX + thick * 0.4f) + thick * 0.6f, height + ring, girthZ + ring, bronze));
        float flat = System.MathF.Max(girth[^1].Y * 0.85f, unit);
        l.Add(new(-flat, top + thick * 0.45f, girthZ - strap * 1.7f, flat, top + thick * 0.45f + 0.5f * unit, girthZ + strap * 1.7f, pad));

        if (yoke)
        {
            // Joch: ein geschnitztes Holz über dem Widerrist, das sich an die Schultern schmiegt; Riemen halten es unten am Brustblatt
            float yokeZ = (legs.Min(p => p.Z) + behind) / 2, stout = 1.3f * unit, half = 1.25f * unit;
            var over = new[] { -half, 0, half }.SelectMany(d => Cut(2, yokeZ + d, Joint.Body, Joint.FrontLeft, Joint.FrontRight)).Select(e => Across(e.A, e.B)).ToList();
            float crown = over.Max(e => System.MathF.Max(e.A.X, e.B.X)), to = crown - (crown - height) * 0.42f;
            Hoop(StrapAround(over, stout, Air, true), yokeZ, half, stout, wood, to, float.MaxValue, end);
            Hoop(StrapAround(over, thick, Air, true), yokeZ, strap * 0.8f, thick, leather, height, to);
            var peak = StrapAround(over, stout, Air, true)[^1];
            l.Add(new(-peak.Y * 0.6f, peak.X + stout * 0.45f, yokeZ - half * 0.7f, peak.Y * 0.6f, peak.X + stout * 0.5f + 0.7f * unit, yokeZ + half * 0.7f, wood, end));
        }
        return new HarnessShape(Separate(l), straps, new Vector3(ringX + thick, height, girthZ) / 16, new Vector3(0, top + thick * 0.45f + 0.5f * unit, girthZ) / 16);

        // Ein Riemen quer um das Tier, zwischen zwei Höhen; oben und unten schließt er sich, wenn die Höhen es zulassen
        void Hoop(List<Vector2> way, float z, float wide, float thickness, int tile, float from, float till, int endTile = -1, List<float>? pads = null)
        {
            float t = thickness / 2;
            if (from < way[0].X) l.Add(new(-way[0].Y - t, way[0].X - t, z - wide, way[0].Y + t, way[0].X + t, z + wide, tile, endTile));
            if (till > way[^1].X) l.Add(new(-way[^1].Y - t, way[^1].X - t, z - wide, way[^1].Y + t, way[^1].X + t, z + wide, tile, endTile));
            for (int i = 0; i + 1 < way.Count; i++)
            {
                float y0 = System.MathF.Max(way[i].X, from), y1 = System.MathF.Min(way[i + 1].X, till);
                if (y1 - y0 < 0.05f) continue;
                Vector2 a = new(y0, StrapAt(way, y0)), b = new(y1, StrapAt(way, y1));
                foreach (int s in (int[])[-1, 1])
                {
                    float dy = b.X - a.X, dx = s * (b.Y - a.Y), half = System.MathF.Sqrt(dy * dy + dx * dx) / 2 + t * 0.8f, y = (a.X + b.X) / 2, x = s * (a.Y + b.Y) / 2, w = wide * (0.98f - 0.025f * i);
                    float pad = pads?[i] ?? 0;
                    l.Add(new(x - t - (s > 0 ? pad : 0), y - half, z - w, x + t + (s < 0 ? pad : 0), y + half, z + w, tile, endTile, RotZ: Degrees(System.MathF.Atan2(-dx, dy)), Ox: x, Oy: y, Oz: z));
                }
            }
        }
        // Der tiefste Punkt eines Querschnitts, so weit neben der Mitte
        static float Belly(List<(Vector3 A, Vector3 B)> cut, float within)
        {
            float low = float.MaxValue;
            foreach (var (a, b) in cut)
            {
                var (l, r) = a.X < b.X ? (a, b) : (b, a);
                if (r.X < -within || l.X > within) continue;
                float On(float x) => r.X - l.X < 1e-4f ? System.MathF.Min(l.Y, r.Y) : float.Lerp(l.Y, r.Y, System.Math.Clamp((x - l.X) / (r.X - l.X), 0, 1));
                low = System.MathF.Min(low, System.MathF.Min(On(-within), On(within)));
            }
            return low;
        }
        static float Tall(List<(Vector3 A, Vector3 B)> cut) => cut.Max(e => e.A.Y) - cut.Min(e => e.A.Y);
        static float Degrees(float rad) => rad * 180 / System.MathF.PI;
    }

    /// <summary>
    /// Die Mittellinie eines Riemens, um die rechte Hälfte eines Umrisses gespannt: straff über alles, was vorsteht; in Mulden schmiegt sich das
    /// Leder an. Die Punkte sind (längs, außen); längs steigt an.
    /// <paramref name="pads"/>: so dick ist jedes Stück innen gefüttert, damit es auch über einer Mulde aufliegt, etwa zwischen Wollbüscheln.
    /// <paramref name="closed"/>: Er läuft auch am Ende über die Mitte auf die andere Seite.
    /// </summary>
    private static List<Vector2> StrapAround(List<StrapEdge> outline, float thick, float air, bool closed, List<float>? pads = null)
    {
        var hull = new List<Vector2>();
        foreach (var p in outline.SelectMany(e => (Vector2[])[e.A, e.B]).OrderBy(p => p.X).ThenByDescending(p => p.Y))
        {
            if (hull.Count > 0 && p.X - hull[^1].X < 1e-3f) continue;
            while (hull.Count > 1 && Turn(hull[^2], hull[^1], p) >= 0) hull.RemoveAt(hull.Count - 1);
            hull.Add(p);
        }
        // Ecken, die kaum vorstehen, fallen weg
        for (int i = hull.Count - 2; i > 0; i--)
        {
            var (a, b) = (hull[i - 1], hull[i + 1]);
            if (System.MathF.Abs(Turn(a, hull[i], b)) / (b - a).Length() < air) hull.RemoveAt(i);
        }
        // Sehr kurze Kanten am Rand runden sich zur Ecke außen
        while (hull.Count > 2 && (hull[1] - hull[0]).Length() < thick * (closed ? 0.4f : 1)) { hull[0] = new(hull[0].X, hull[1].Y); hull.RemoveAt(1); }
        while (closed && hull.Count > 2 && (hull[^1] - hull[^2]).Length() < thick * 0.4f) { hull[^1] = new(hull[^1].X, hull[^2].Y); hull.RemoveAt(hull.Count - 2); }

        // In Mulden folgt es dem Fell Stück für Stück, bis nirgends mehr viel Luft ist; was darin wieder vorsteht, geht vor
        for (int i = hull.Count - 2; i >= 0; i--)
        {
            var (a, b) = (hull[i], hull[i + 1]);
            var side = Out(a, b);
            var (deepest, gap) = (a, 0.2f);
            var (highest, bump) = (a, 0.05f);
            for (int k = 1; k < 32; k++)
            {
                var coat = Coat(a, b, k / 32f);
                float off = Vector2.Dot(a - coat, side);
                if (off > gap) (deepest, gap) = (coat, off);
                if (-off > bump) (highest, bump) = (coat, -off);
            }
            bool over = bump > 0.05f;
            var next = over ? highest : deepest + side * gap * 0.12f;
            if (!over && gap <= 0.2f || hull.Count > 24 || System.MathF.Min((next - a).Length(), (b - next).Length()) < thick * (over ? 0.2f : 1.5f)
                || !over && System.MathF.Min(next.X - a.X, b.X - next.X) < thick * 0.5f) continue; // in einen Spalt taucht er nicht hinein
            hull.Insert(i + 1, next);
            i += 2; // die beiden neuen Stücke noch einmal ansehen
        }

        for (int i = 0; pads is not null && i + 1 < hull.Count; i++)
        {
            var (a, b) = (hull[i], hull[i + 1]);
            var side = Out(a, b);
            float hollow = 0;
            for (int k = 1; k < 32; k++) hollow = System.MathF.Max(hollow, Vector2.Dot(a - Coat(a, b, k / 32f), side));
            pads.Add(System.Math.Clamp(hollow - 0.2f, 0, 1.6f));
        }

        float grow = air + thick / 2;
        var way = new List<Vector2>();
        for (int i = 0; i < hull.Count; i++)
        {
            Vector2 before = i == 0 ? -Vector2.UnitX : Out(hull[i - 1], hull[i]), after = i + 1 < hull.Count ? Out(hull[i], hull[i + 1]) : closed ? Vector2.UnitX : before;
            var mid = Vector2.Normalize(before + after);
            way.Add(hull[i] + mid * (grow / System.MathF.Max(0.6f, Vector2.Dot(mid, before))));
        }
        return way;

        // wo das Fell zwischen zwei Punkten steht
        Vector2 Coat(Vector2 a, Vector2 b, float share)
        {
            float along = float.Lerp(a.X, b.X, share);
            return outline.Where(e => System.MathF.Min(e.A.X, e.B.X) <= along && System.MathF.Max(e.A.X, e.B.X) >= along)
                .Select(e => new Vector2(along, float.Lerp(e.A.Y, e.B.Y, System.MathF.Abs(e.B.X - e.A.X) < 1e-4f ? 0 : (along - e.A.X) / (e.B.X - e.A.X)))).DefaultIfEmpty(a).MaxBy(p => p.Y);
        }
        static Vector2 Out(Vector2 a, Vector2 b) { var d = Vector2.Normalize(b - a); return new(-d.Y, d.X); }
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    }

    /// <summary>Ein Stück Umriss, die Punkte (längs, außen).</summary>
    private readonly record struct StrapEdge(Vector2 A, Vector2 B);

    /// <summary>Wie weit außen eine solche Linie an einer Stelle längs liegt.</summary>
    private static float StrapAt(List<Vector2> way, float along)
    {
        for (int i = 0; i + 1 < way.Count; i++)
            if (along <= way[i + 1].X || i + 2 == way.Count)
                return float.Lerp(way[i].Y, way[i + 1].Y, System.Math.Clamp((along - way[i].X) / System.MathF.Max(1e-4f, way[i + 1].X - way[i].X), 0, 1));
        return way[^1].Y;
    }

    /// <summary>Schnitt der Figur mit einer Ebene quer zur Achse (0 X, 1 Y, 2 Z): der Umriss dieser Gelenke als kurze Kanten.</summary>
    private static List<(Vector3 A, Vector3 B)> StrapCut(Figure f, Joint[] of, int axis, float at)
    {
        var edges = new List<(Vector3, Vector3)>();
        float Off(Vector3 v) => (axis == 0 ? v.X : axis == 1 ? v.Y : v.Z) - at;
        for (int i = 0; i + 2 < f.Indices.Length; i += 3)
        {
            if (!of.Contains(f.Parts[f.Indices[i]])) continue;
            Vector3? first = null;
            for (int k = 0; k < 3; k++)
            {
                Vector3 a = f.Positions[f.Indices[i + k]], b = f.Positions[f.Indices[i + (k + 1) % 3]];
                float da = Off(a), db = Off(b);
                if (da < 0 == db < 0) continue;
                var hit = a + (b - a) * (da / (da - db));
                if (first is { } from) edges.Add((from, hit));
                else first = hit;
            }
        }
        return edges;
    }
}
