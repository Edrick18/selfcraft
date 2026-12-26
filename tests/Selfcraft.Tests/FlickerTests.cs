using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Flimmern (Z-Fighting): Zwei Flächen, die in derselben Ebene liegen, in dieselbe Richtung zeigen und sich überdecken, kann die
/// Grafikkarte nicht ordnen; je nach Blickwinkel gewinnt mal die eine, mal die andere. Diese Tests bauen jedes Modell so, wie das Spiel
/// es zeichnet (fester Teil im Chunk, drehende und angetriebene Teile in Ruhe um die Blockmitte), und suchen solche Paare.
/// </summary>
public static class FlickerTests
{
    /// <summary>Ebenen gelten als gleich, wenn sie weniger als so viel auseinander liegen (Blöcke; 1/16 Pixel).</summary>
    private const float SamePlane = 1f / 256;

    /// <summary>Überdeckung ab dieser Fläche zählt (Blöcke²; etwa 0,1 × 0,1 Pixel).</summary>
    private const float MinOverlap = 0.1f * 0.1f / 256;

    [Test]
    public static void NoModelFlickers()
    {
        var found = new List<string>();
        foreach (var def in BlockRegistry.All)
        {
            ushort id = def.Id;
            var m = new MeshData();
            var labels = new List<string>();
            void Add(IReadOnlyList<ModelBox> boxes, float o, int dir, string what)
            {
                int before = m.VertexCount / 4;
                Models.Emit(m, boxes, o, o, o, 1, 0, dir);
                int quads = m.VertexCount / 4 - before;
                // Quader geben sechs Flächen, gekreuzte zwei; für die Meldung reicht die Nummer des Quaders
                int q = 0;
                for (int b = 0; b < boxes.Count; b++)
                for (int f = 0; f < (boxes[b].Cross ? 2 : 6) && q < quads; f++, q++)
                    labels.Add($"{what} #{b}");
            }
            if (def.Render == RenderKind.Model && Models.Block(id) is { } block) Add(block, -0.5f, 4, "fest");
            var spin = Models.Spinning(id);
            for (int k = 0; k < spin.Count; k++) Add(spin[k].Boxes, 0, spin[k].Dir, $"dreht {k}");
            var driven = Models.Driven(id);
            for (int k = 0; k < driven.Count; k++) Add(driven[k].Boxes, 0, driven[k].Dir, $"bewegt {k}");
            foreach (var hit in Pairs(m, labels)) found.Add($"{def.Name} ({id}): {hit}");
        }
        foreach (var item in Selfcraft.Core.Items.ItemRegistry.All)
            if (Models.Tool(item.Id) is { } tool)
            {
                var m = new MeshData();
                Models.Emit(m, tool, 0, 0, 0, 1, 0);
                var labels = Enumerable.Range(0, tool.Count * 6).Select(q => $"#{q / 6}").ToList();
                foreach (var hit in Pairs(m, labels)) found.Add($"{item.Name} als Werkzeug: {hit}");
            }
        foreach (ushort id in (ushort[])[BlockIds.WaterPipe, BlockIds.StoragePipe, .. BlockRegistry.All.Where(d => Fences.IsPart(d.Id) || Gates.IsLift(d.Id) || Furniture.IsJoining(d.Id) || Steam.IsJoining(d.Id)).Select(d => d.Id)])
            for (int mask = 0; mask < (Fences.Is(id) ? 64 * Fences.Looks : 64); mask++) // über den sechs Seiten die Spielart eines Zauns
            {
                var m = new MeshData();
                var boxes = Models.Connected(id, mask);
                Models.Emit(m, boxes, 0, 0, 0, 1, 0);
                var labels = Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}").ToList();
                foreach (var hit in Pairs(m, labels)) found.Add($"{BlockRegistry.Get(id).Name} Maske {mask}: {hit}");
            }
        // je Modell die Zahl und das erste Paar, damit die Meldung kurz bleibt
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')]))
            Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen");
    }

    /// <summary>Rad und Rotor mit der Achse dahinter: die Welle ragt in den Nachbarblock und darf dort nicht mit der Achse flimmern.</summary>
    [Test]
    public static void RotorMeetsAxle()
    {
        foreach (ushort id in Rotors.AllIds)
        {
            var st = Rotors.State(id);
            ushort axle = st.Axis == 0 ? BlockIds.Axle : BlockIds.AxleZ;
            foreach (int side in new[] { -1, 1 })
            {
                var m = new MeshData();
                var labels = new List<string>();
                foreach (var p in Models.Spinning(id))
                {
                    Models.Emit(m, p.Boxes, 0, 0, 0, 1, 0, p.Dir);
                    labels.AddRange(p.Boxes.SelectMany((b, k) => Enumerable.Repeat($"Rotor #{k}", 6)));
                }
                float ox = st.Axis == 0 ? side : 0, oz = st.Axis == 0 ? 0 : side;
                foreach (var p in Models.Spinning(axle))
                {
                    Models.Emit(m, p.Boxes, ox, 0, oz, 1, 0, p.Dir);
                    labels.AddRange(p.Boxes.SelectMany((b, k) => Enumerable.Repeat($"Achse #{k}", 6)));
                }
                var hits = Pairs(m, labels).ToList();
                Assert.True(hits.Count == 0, $"{BlockRegistry.Get(id).Name}, Achse auf Seite {side}: {hits.FirstOrDefault()}");
            }
        }
    }

    /// <summary>Paare gleich gerichteter Flächen in derselben Ebene, die sich überdecken; eine davon ist unter den ersten <paramref name="first"/>.</summary>
    public static IEnumerable<string> Pairs(MeshData m, IReadOnlyList<string> labels, int first = int.MaxValue)
    {
        int quads = m.VertexCount / 4;
        var corners = new (float X, float Y, float Z)[quads][];
        var normals = new (float X, float Y, float Z)[quads];
        var planes = new float[quads];
        for (int q = 0; q < quads; q++)
        {
            corners[q] = new (float, float, float)[4];
            for (int c = 0; c < 4; c++)
            {
                int v = (q * 4 + c) * 3;
                corners[q][c] = (m.Positions[v], m.Positions[v + 1], m.Positions[v + 2]);
            }
            var a = corners[q][0];
            var e1 = Sub(corners[q][1], a);
            var e2 = Sub(corners[q][2], a);
            var n = Norm(Cross(e1, e2));
            // die Richtung, in die die Fläche zeigt, steht in den Normalen
            int nv = q * 4 * 3;
            if (Dot(n, (m.Normals[nv], m.Normals[nv + 1], m.Normals[nv + 2])) < 0) n = (-n.X, -n.Y, -n.Z);
            normals[q] = n;
            planes[q] = Dot(n, a);
        }
        for (int i = 0; i < quads && i < first; i++)
        for (int j = i + 1; j < quads; j++)
        {
            if (Dot(normals[i], normals[j]) < 0.9999f || MathF.Abs(planes[i] - planes[j]) > SamePlane) continue;
            float area = Overlap(corners[i], corners[j], normals[i]);
            if (area > MinOverlap)
                yield return $"{(i < labels.Count ? labels[i] : "?")} und {(j < labels.Count ? labels[j] : "?")}, Fläche {area * 256:0.##} px² "
                             + $"bei ({corners[i][0].X * 16:0.#}, {corners[i][0].Y * 16:0.#}, {corners[i][0].Z * 16:0.#}) px";
        }
    }

    /// <summary>Fläche, in der sich zwei ebene Vierecke (in derselben Ebene) überdecken.</summary>
    private static float Overlap((float X, float Y, float Z)[] a, (float X, float Y, float Z)[] b, (float X, float Y, float Z) n)
    {
        var u = Norm(Sub(a[1], a[0]));
        var v = Cross(n, u);
        List<(float X, float Y)> P((float X, float Y, float Z)[] q) => q.Select(p => (Dot(p, u), Dot(p, v))).ToList();
        var subject = P(a);
        var clip = P(b);
        if (Signed(clip) < 0) clip.Reverse();
        for (int e = 0; e < clip.Count && subject.Count > 0; e++)
        {
            var c0 = clip[e];
            var c1 = clip[(e + 1) % clip.Count];
            float Side((float X, float Y) p) => (c1.X - c0.X) * (p.Y - c0.Y) - (c1.Y - c0.Y) * (p.X - c0.X);
            var output = new List<(float X, float Y)>();
            for (int k = 0; k < subject.Count; k++)
            {
                var p = subject[k];
                var q = subject[(k + 1) % subject.Count];
                float sp = Side(p), sq = Side(q);
                if (sp >= 0) output.Add(p);
                if (sp >= 0 != sq >= 0)
                {
                    float t = sp / (sp - sq);
                    output.Add((p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t));
                }
            }
            subject = output;
        }
        return subject.Count < 3 ? 0 : MathF.Abs(Signed(subject));
    }

    private static float Signed(List<(float X, float Y)> p)
    {
        float s = 0;
        for (int k = 0; k < p.Count; k++)
        {
            var a = p[k];
            var b = p[(k + 1) % p.Count];
            s += a.X * b.Y - b.X * a.Y;
        }
        return s / 2;
    }

    private static (float X, float Y, float Z) Sub((float X, float Y, float Z) a, (float X, float Y, float Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    private static float Dot((float X, float Y, float Z) a, (float X, float Y, float Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    private static (float X, float Y, float Z) Cross((float X, float Y, float Z) a, (float X, float Y, float Z) b) =>
        (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    private static (float X, float Y, float Z) Norm((float X, float Y, float Z) a)
    {
        float l = MathF.Sqrt(Dot(a, a));
        return l == 0 ? a : (a.X / l, a.Y / l, a.Z / l);
    }
}
