using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Form eines runden Stücks der Figur: Umrisse übereinander, dazwischen ebene Flächen, unten und oben geschlossen. Die Punkte liegen
/// im Würfel von −1 bis 1 und werden auf <see cref="Cuboid.Min"/> und <see cref="Cuboid.Max"/> gestreckt.
/// </summary>
internal sealed class RoundShape(Vector3[][] rings)
{
    public readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 D)
    {
        /// <summary>Nach außen; auch richtig, wenn eine Kante zu einem Punkt zusammenfällt.</summary>
        public Vector3 NormalAt(Vector3 half) => ((C + D - A - B) * half).Cross((B + C - A - D) * half).Normalized();
    }

    /// <summary>Alle Flächen; die Ecken laufen von außen gesehen im Uhrzeigersinn, wie Godot es für Vorderseiten will.</summary>
    public IEnumerable<Face> Faces()
    {
        int n = rings[0].Length;
        for (int r = 0; r + 1 < rings.Length; r++)
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                yield return new Face(rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]);
            }
        // Boden und Deckel als Streifen zwischen gegenüberliegenden Punkten: das passt für volle Umrisse und für Wände, deren
        // Umriss außen hin und innen zurück läuft
        Vector3[] low = rings[0], high = rings[^1];
        for (int i = 0; i + 1 < n / 2; i++)
        {
            yield return new Face(low[n - 1 - i], low[n - 2 - i], low[i + 1], low[i]);
            yield return new Face(high[i], high[i + 1], high[n - 2 - i], high[n - 1 - i]);
        }
    }

    /// <summary>Das Netz in der Größe <paramref name="size"/>, die Mitte im Ursprung, jede Fläche für sich schattiert.</summary>
    public ArrayMesh Mesh(Vector3 size)
    {
        var half = size / 2;
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        foreach (var f in Faces())
        {
            var normal = f.NormalAt(half);
            if (normal.LengthSquared() < 0.5f) continue; // zu einer Linie zusammengefallen
            foreach (var p in new[] { f.A, f.B, f.C, f.A, f.C, f.D })
            {
                points.Add(p * half);
                normals.Add(normal);
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}

/// <summary>
/// Rundes an der Figur, vor allem am Kopf: Kuppeln, Reifen, Krempen und Wangen aus Querschnitten (<see cref="Ring"/>) statt aus
/// gestapelten Klötzchen. Der Kopf darunter bleibt eckig, darum sind die Querschnitte unten Rechtecke mit gerundeten Ecken, die ihn
/// umschließen, und werden nach oben hin rund.
/// </summary>
internal static partial class PlayerShapes
{
    /// <summary>
    /// Ein Querschnitt in der Höhe <paramref name="Y"/>: halbe Breite, Tiefe nach vorn und hinten und wie weit die Ecken gerundet
    /// sind (hinten und vorn). Der Umriss hat 16 Punkte, die auch als Ortsangabe dienen: 0 ist vorn in der Mitte, 4 rechts, 8 hinten,
    /// 12 links, dazwischen wird geteilt; eine Fläche ist also überall gleich nummeriert, wie weit der Ring auch ist.
    /// </summary>
    private readonly record struct Ring(float Y, float X, float Front, float Back, float Cut, float FrontCut)
    {
        private const float Pull = 0.34f; // so weit ist die Mitte jeder Ecke hereingezogen: bei Cut = 0,73 X fast ein Zwölfeck

        public Ring(float y, float x, float front, float back, float cut) : this(y, x, front, back, cut, cut) { }

        /// <summary>Überall um <paramref name="d"/> weiter, die Rundung wächst mit.</summary>
        public Ring Grow(float d) =>
            new(Y, X + d, Front + d, Back + d, MathF.Max(0.001f, Cut + d), MathF.Max(0.001f, FrontCut + d));

        public Ring AtHeight(float y) => this with { Y = y };

        public Vector2 At(float u)
        {
            u = (u % 16 + 16) % 16;
            if (u > 8)
            {
                var twin = At(16 - u);
                return new Vector2(-twin.X, twin.Y);
            }
            int i = Math.Min((int)u, 7);
            return Corner(i).Lerp(Corner(i + 1), u - i);
        }

        private Vector2 Corner(int i) => i switch
        {
            0 => new Vector2(0, -Front),
            1 => new Vector2(X - FrontCut, -Front),
            2 => new Vector2(X - FrontCut * Pull, -Front + FrontCut * Pull),
            3 => new Vector2(X, -Front + FrontCut),
            4 => new Vector2(X, (Back - Cut - Front + FrontCut) / 2),
            5 => new Vector2(X, Back - Cut),
            6 => new Vector2(X - Cut * Pull, Back - Cut * Pull),
            7 => new Vector2(X - Cut, Back),
            _ => new Vector2(0, Back),
        };

        /// <summary>Der Ort vorn, an dem der Umriss <paramref name="x"/> neben der Mitte liegt (auch um die Ecke herum).</summary>
        public float FrontAt(float x)
        {
            float want = MathF.Abs(x);
            for (int i = 0; i < 3; i++)
            {
                float a = Corner(i).X, z = Corner(i + 1).X;
                if (want <= z || i == 2) return MathF.Sign(x) * (i + Math.Clamp((want - a) / MathF.Max(z - a, 1e-6f), 0, 1));
            }
            return 0;
        }

        /// <summary>Der Ort auf der rechten Seite in der Tiefe <paramref name="z"/>.</summary>
        public float SideAt(float z)
        {
            for (int i = 2; i < 6; i++)
            {
                float a = Corner(i).Y, e = Corner(i + 1).Y;
                if (z <= e || i == 5) return i + Math.Clamp((z - a) / MathF.Max(e - a, 1e-6f), 0, 1);
            }
            return 4;
        }

        public static Ring Mix(Ring a, Ring b, float t) => new(
            float.Lerp(a.Y, b.Y, t), float.Lerp(a.X, b.X, t), float.Lerp(a.Front, b.Front, t), float.Lerp(a.Back, b.Back, t),
            float.Lerp(a.Cut, b.Cut, t), float.Lerp(a.FrontCut, b.FrontCut, t));
    }

    /// <summary>
    /// Ein Querschnitt eng um den Kopf. Die Ecken runden sich bei allen Schichten (Polster, Kette, Helm) um denselben Punkt, so liegt
    /// jede überall gleich weit vor der darunter und keine Ecke stößt durch.
    /// </summary>
    private static Ring Hug(float y, float half, float front, float back) =>
        new(y, half, front, back, half - 0.138f, MathF.Min(half - 0.138f, front - 0.14f));

    /// <summary>Ein kreisrunder Querschnitt.</summary>
    private static Ring Circle(float y, float half) => new(y, half, half, half, half * 0.73f);

    /// <summary>Gleichmäßig verteilte Orte rund um einen Querschnitt, spiegelbildlich zur Mitte.</summary>
    private static IEnumerable<float> Spread(Ring on, int count)
    {
        var length = new float[9];
        for (int i = 0; i < 8; i++) length[i + 1] = length[i] + on.At(i).DistanceTo(on.At(i + 1));
        for (int k = 0; k < count / 2; k++)
        {
            float want = (k + 0.5f) / (count / 2) * length[8];
            int i = 0;
            while (i < 7 && length[i + 1] < want) i++;
            float u = i + (want - length[i]) / (length[i + 1] - length[i]);
            yield return u;
            yield return 16 - u;
        }
    }

    /// <summary>
    /// Ein Grat über die Kuppel, <paramref name="half"/> halb breit und <paramref name="lift"/> hoch: von der Stirn zum Nacken oder
    /// (<paramref name="across"/>) von Ohr zu Ohr. Er folgt der Rundung.
    /// </summary>
    private static void Ridge(Builder b, Ring[] dome, float half, float lift, Color color, float grain, bool across = false,
        FigurePattern pattern = FigurePattern.None)
    {
        // nach oben weitet er sich um die Höhe des Grats, an den Seiten quer dazu
        Ring Raised(int i) => dome[i] with
        {
            Y = dome[i].Y + (i == 0 ? 0 : lift * MathF.Min(1, 1.6f * i / (dome.Length - 1))),
            X = dome[i].X + lift, Front = dome[i].Front + lift, Back = dome[i].Back + lift,
        };
        var rings = new Vector3[dome.Length][];
        for (int i = 0; i < dome.Length; i++)
        {
            var r = Raised(i);
            rings[i] = across
                ? [new(-r.X, r.Y, -half), new(r.X, r.Y, -half), new(r.X, r.Y, half), new(-r.X, r.Y, half)]
                : [new(-half, r.Y, -r.Front), new(half, r.Y, -r.Front), new(half, r.Y, r.Back), new(-half, r.Y, r.Back)];
        }
        b.Loft(rings, color, grain, pattern);
    }

    /// <summary>
    /// Eine Kuppel vom Fuß <paramref name="foot"/> bis zur Höhe <paramref name="top"/>: unten steil, oben flach (<paramref name="bulge"/> 2 =
    /// Halbkugel, mehr = bauchiger), die Ecken runden sich dabei zum Kreis.
    /// </summary>
    private static Ring[] Dome(Ring foot, float top, float bulge = 2.3f, int steps = 5)
    {
        var rings = new Ring[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float angle = i / (steps + 0.35f) * MathF.PI / 2; // nicht ganz bis zum Punkt: oben bleibt ein kleiner Deckel
            float wide = MathF.Pow(MathF.Cos(angle), 2 / bulge), high = MathF.Pow(MathF.Sin(angle), 2 / bulge);
            float round = MathF.Min(1, 1.7f * i / steps);
            rings[i] = new Ring(foot.Y + (top - foot.Y) * (i == steps ? 1 : high), foot.X * wide, foot.Front * wide, foot.Back * wide,
                float.Lerp(foot.Cut, foot.X * 0.72f, round) * wide, float.Lerp(foot.FrontCut, foot.X * 0.72f, round) * wide);
        }
        return rings;
    }

    /// <summary>Der Querschnitt einer Kuppel in der Höhe <paramref name="y"/>.</summary>
    private static Ring Slice(Ring[] dome, float y)
    {
        for (int i = 0; i + 1 < dome.Length; i++)
            if (y <= dome[i + 1].Y) return Ring.Mix(dome[i], dome[i + 1], Math.Clamp((y - dome[i].Y) / (dome[i + 1].Y - dome[i].Y), 0, 1)).AtHeight(y);
        return dome[^1].AtHeight(y);
    }

    /// <summary>Das Stück einer Kuppel zwischen zwei Höhen, mit allen Knicken dazwischen.</summary>
    private static Ring[] Slice(Ring[] dome, float y0, float y1)
    {
        var rings = new List<Ring> { Slice(dome, y0) };
        foreach (var ring in dome)
            if (ring.Y > y0 + 0.002f && ring.Y < y1 - 0.002f) rings.Add(ring);
        rings.Add(Slice(dome, y1));
        return [.. rings];
    }

    /// <summary>Wie hoch die Kuppel <paramref name="reach"/> neben der Mitte ist, quer (<paramref name="along"/> 0), nach vorn (−1) oder hinten (1).</summary>
    private static float HeightAt(Ring[] dome, float reach, int along = 0)
    {
        float Wide(Ring r) => along == 0 ? r.X : along < 0 ? r.Front : r.Back;
        for (int i = dome.Length - 1; i > 0; i--)
            if (reach <= Wide(dome[i - 1]))
                return reach <= Wide(dome[i]) ? dome[i].Y : float.Lerp(dome[i].Y, dome[i - 1].Y, (reach - Wide(dome[i])) / (Wide(dome[i - 1]) - Wide(dome[i])));
        return dome[0].Y;
    }

    private sealed partial class Builder
    {
        /// <summary>Ein Stück aus Umrissen übereinander (gleich viele Punkte, von oben gesehen im Uhrzeigersinn), Maße wie bei <see cref="Box"/>.</summary>
        public void Loft(Vector3[][] rings, Color color, float grain = 1, FigurePattern pattern = FigurePattern.None)
        {
            Vector3 min = rings[0][0], max = min;
            foreach (var ring in rings)
                foreach (var p in ring) (min, max) = (min.Min(p), max.Max(p));
            Vector3 mid = (min + max) / 2, half = (max - min) / 2;
            var unit = Array.ConvertAll(rings, ring => Array.ConvertAll(ring, p => (p - mid) / half));
            var more = Vector3.One * (Step(List.Count) * 0.0009f);
            List.Add(new Cuboid(_bone, min - _origin - more, max - _origin + more, color, grain, pattern, new RoundShape(unit)));
        }

        /// <summary>Ein volles Stück mit diesen Querschnitten von unten nach oben.</summary>
        public void Round(Color color, float grain, FigurePattern pattern, params Ring[] rings) =>
            Loft(Array.ConvertAll(rings, r =>
            {
                var outline = new Vector3[16];
                for (int i = 0; i < 16; i++) outline[i] = Lift(r.At(i), r.Y);
                return outline;
            }), color, grain, pattern);

        /// <summary>
        /// Eine Wand, die dem Umriss vom Ort <paramref name="from"/> bis <paramref name="to"/> folgt (Orte wie bei <see cref="Ring"/>, im
        /// Uhrzeigersinn, von −3 bis 3 also vorn herum); sie steht <paramref name="lift"/> vor und reicht <paramref name="sunk"/> hinein.
        /// </summary>
        public void Wrap(float from, float to, float lift, float sunk, Color color, float grain, FigurePattern pattern, params Ring[] rings)
        {
            var at = new List<float> { from };
            for (float u = MathF.Floor(from) + 1; u < to - 0.01f; u++)
                if (u > from + 0.01f) at.Add(u);
            at.Add(to);
            Loft(Array.ConvertAll(rings, r =>
            {
                Ring outer = r.Grow(lift), inner = r.Grow(-sunk);
                var outline = new Vector3[at.Count * 2];
                for (int i = 0; i < at.Count; i++)
                {
                    outline[i] = Lift(outer.At(at[i]), r.Y);
                    outline[^(i + 1)] = Lift(inner.At(at[i]), r.Y);
                }
                return outline;
            }), color, grain, pattern);
        }

        /// <summary>Die Wand auf beiden Seiten, <paramref name="from"/> und <paramref name="to"/> rechts (0 bis 8).</summary>
        public void Wraps(float from, float to, float lift, float sunk, Color color, float grain, FigurePattern pattern, params Ring[] rings)
        {
            Wrap(from, to, lift, sunk, color, grain, pattern, rings);
            Wrap(16 - to, 16 - from, lift, sunk, color, grain, pattern, rings);
        }

        /// <summary>Ein gerader Streifen der halben Breite <paramref name="half"/> am Ort <paramref name="u"/>, der den Querschnitten nach oben folgt (Spange, Niet).</summary>
        public void Rib(float u, float half, float lift, float sunk, Color color, float grain, FigurePattern pattern, params Ring[] rings)
        {
            float side = MathF.Floor(u) + (u % 1 == 0 && u % 4 != 0 ? 0 : 0.5f); // auf einem Knick zählt die Richtung der Nachbarflächen
            Loft(Array.ConvertAll(rings, r =>
            {
                var on = r.At(u);
                var along = u % 1 == 0 ? r.At(u + 0.5f) - r.At(u - 0.5f) : r.At(side + 0.1f) - r.At(side - 0.1f);
                along = along.LengthSquared() < 1e-10f ? Vector2.Right : along.Normalized();
                var outward = new Vector2(along.Y, -along.X);
                return new[]
                {
                    Lift(on - along * half + outward * lift, r.Y), Lift(on + along * half + outward * lift, r.Y),
                    Lift(on + along * half - outward * sunk, r.Y), Lift(on - along * half - outward * sunk, r.Y),
                };
            }), color, grain, pattern);
        }

        /// <summary>Ein Niet oder Knopf auf dem Umriss, <paramref name="high"/> hoch.</summary>
        public void Knob(Ring on, float u, float half, float high, float lift, Color color, float grain = 0) =>
            Rib(u, half, lift, 0.006f, color, grain, FigurePattern.None, on.AtHeight(on.Y - high / 2), on.AtHeight(on.Y + high / 2));

        /// <summary>
        /// Ein Lappen an der Seite (+1 rechts, −1 links), von innen bis außen gleich dick; je Höhe von unten nach oben, wie weit er nach
        /// vorn und hinten reicht.
        /// </summary>
        public void Flap(int side, float inner, float outer, Color color, float grain, FigurePattern pattern, params (float Y, float Front, float Back)[] rows)
        {
            float x0 = side > 0 ? inner : -outer, x1 = side > 0 ? outer : -inner;
            Loft(Array.ConvertAll(rows, r => new[]
            {
                new Vector3(x0, r.Y, r.Front), new Vector3(x1, r.Y, r.Front), new Vector3(x1, r.Y, r.Back), new Vector3(x0, r.Y, r.Back),
            }), color, grain, pattern);
        }

        public void Flaps(float inner, float outer, Color color, float grain, FigurePattern pattern, params (float Y, float Front, float Back)[] rows)
        {
            Flap(1, inner, outer, color, grain, pattern, rows);
            Flap(-1, inner, outer, color, grain, pattern, rows);
        }

        private static Vector3 Lift(Vector2 p, float y) => new(p.X, y, p.Y);
    }
}
