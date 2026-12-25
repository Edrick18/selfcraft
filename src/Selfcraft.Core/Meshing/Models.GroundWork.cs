using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was am Boden gerade bearbeitet wird (<see cref="GroundWork"/>), zeigt selbst, wie weit es ist: Der Klumpen reißt auf, der Fisch und das Brot liegen in
/// Scheiben, auf der Haut wandert die Schabkante. Dafür wird das fertig hingelegte Netz des Stücks durchgeschnitten; die Schnittflächen zeigen sein Inneres.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// <paramref name="whole"/> ist das ganze Stück an seinem Platz, <paramref name="made"/> ebenso das, was daraus wird (nur beim Schaben gebraucht).
    /// </summary>
    private static void EmitWorked(MeshData m, GroundWork.Progress work, MeshData whole, Func<MeshData> made, float sky, float light)
    {
        if (whole.IsEmpty) return;
        var grip = GroundWork.For(work.Item)?.Grip ?? GroundGrip.Crush;
        var (low, high) = BoundsOf(whole);
        bool alongX = high.X - low.X >= high.Z - low.Z;
        var along = alongX ? (X: 1f, Z: 0f) : (X: 0f, Z: 1f);
        float start = alongX ? low.X : low.Z, length = (alongX ? high.X : high.Z) - start;
        float done = System.Math.Clamp(work.Done / (float)System.Math.Max(1, work.Need), 0, 1);
        switch (grip)
        {
            case GroundGrip.Crush: // zwei Risse über Kreuz, die Stücke rutschen auseinander
            {
                int stone = (int)whole.Layers[0];
                float gap = length * 0.16f;
                (float X, float Z) a = Skew(along, 0.28f), b = (-a.Z, a.X);
                (float X, float Z) middle = ((low.X + high.X) / 2, (low.Z + high.Z) / 2);
                float ma = middle.X * a.X + middle.Z * a.Z, mb = middle.X * b.X + middle.Z * b.Z;
                foreach (int side in (int[])[-1, 1])
                {
                    var half = new MeshData();
                    Slab(half, whole, a, side < 0 ? float.MinValue : ma + length * 0.04f, side < 0 ? ma + length * 0.04f : float.MaxValue, (0, 0), stone, sky, light);
                    foreach (int end in (int[])[-1, 1])
                    {
                        float cut = mb + side * length * 0.09f; // die Risse treffen sich nicht genau
                        Slab(m, half, b, end < 0 ? float.MinValue : cut, end < 0 ? cut : float.MaxValue,
                            (a.X * side * gap / 2 + b.X * end * gap / 2, a.Z * side * gap / 2 + b.Z * end * gap / 2), stone, sky, light);
                    }
                }
                break;
            }
            case GroundGrip.Fillet:
            case GroundGrip.Slice: // Scheibe für Scheibe vom Ende her, die geschnittenen rücken ab
            {
                int inner = grip == GroundGrip.Fillet ? FishTile(FishFlesh) : FoodParts.Tile(FoodParts.CrumbBread);
                int parts = work.Need + 1;
                float gap = length * (grip == GroundGrip.Fillet ? 0.05f : 0.07f), thick = length / parts;
                for (int i = 0; i < work.Done; i++)
                    Slab(m, whole, along, i == 0 ? float.MinValue : start + i * thick, start + (i + 1) * thick, Moved(along, -gap * (work.Done - i)), inner, sky, light);
                Slab(m, whole, along, start + work.Done * thick, float.MaxValue, (0, 0), inner, sky, light);
                break;
            }
            case GroundGrip.Wring: // das Tuch ist um den Quark geschlagen und wird mit jedem Zug kleiner und fester
            {
                var bundle = made();
                var (from, to) = BoundsOf(bundle);
                float cx = (from.X + to.X) / 2, cz = (from.Z + to.Z) / 2, ax = (low.X + high.X) / 2, az = (low.Z + high.Z) / 2, size = 1.2f - 0.3f * done; // auf der Mitte des Tuchs
                var (sin, cos) = MathF.SinCos(done * 1.6f);
                int first = m.VertexCount;
                for (int i = 0; i < bundle.VertexCount; i++)
                {
                    float x = (bundle.Positions[i * 3] - cx) * size, y = low.Y + (bundle.Positions[i * 3 + 1] - from.Y) * size, z = (bundle.Positions[i * 3 + 2] - cz) * size;
                    float nx = bundle.Normals[i * 3], nz = bundle.Normals[i * 3 + 2];
                    Vertex(m, ax + x * cos - z * sin, y, az + x * sin + z * cos, (nx * cos - nz * sin, bundle.Normals[i * 3 + 1], nx * sin + nz * cos),
                        bundle.Uvs[i * 2], bundle.Uvs[i * 2 + 1], (int)bundle.Layers[i], bundle.Shades[i], sky, light);
                }
                foreach (int i in bundle.Indices) m.Indices.Add(first + i);
                break;
            }
            default: // bis zur Kante ist die Haut schon blank
            {
                float edge = start + length * done;
                Slab(m, made(), along, float.MinValue, edge, (0, 0), -1, sky, light);
                Slab(m, whole, along, edge, float.MaxValue, (0, 0), -1, sky, light);
                break;
            }
        }
    }

    private static (float X, float Z) Moved((float X, float Z) dir, float by) => (dir.X * by, dir.Z * by);

    /// <summary>Eine waagerechte Richtung um den Winkel (Rad) verdreht.</summary>
    private static (float X, float Z) Skew((float X, float Z) dir, float angle)
    {
        var (s, c) = MathF.SinCos(angle);
        return (dir.X * c - dir.Z * s, dir.X * s + dir.Z * c);
    }

    /// <summary>
    /// Der Teil eines Netzes zwischen zwei senkrechten Ebenen quer zu <paramref name="dir"/> (Abstand vom Ursprung <paramref name="from"/> bis
    /// <paramref name="to"/>), verschoben um <paramref name="shift"/>. Die Schnitte bekommen Flächen aus der Kachel <paramref name="inner"/> (−1: keine, für
    /// Flaches): die Hülle aller Schnittpunkte, bei den rundlichen Körpern hier ist das der Querschnitt.
    /// </summary>
    internal static void Slab(MeshData m, MeshData body, (float X, float Z) dir, float from, float to, (float X, float Z) shift, int inner, float sky, float light)
    {
        List<Corner> poly = [], next = [], low = [], high = [];
        bool? front = null; // läuft die Vorderseite dieses Netzes gegen den Uhrzeiger?
        for (int t = 0; t + 2 < body.Indices.Count; t += 3)
        {
            poly.Clear();
            for (int k = 0; k < 3; k++) poly.Add(Corner.Of(body, body.Indices[t + k], dir));
            front ??= Winding(poly);
            Clip(poly, next, from, above: true, low);
            Clip(next, poly, to, above: false, high);
            if (poly.Count < 3) continue;
            int first = m.VertexCount;
            foreach (var c in poly) c.Emit(m, shift, sky, light);
            for (int k = 2; k < poly.Count; k++) m.Indices.AddRange([first, first + k - 1, first + k]);
        }
        if (inner < 0) return;
        Cap(m, low, dir, from, -1, shift, inner, front ?? true, sky, light);
        Cap(m, high, dir, to, 1, shift, inner, front ?? true, sky, light);
    }

    /// <summary>Eine Ecke mit allem, was beim Schneiden dazwischen gemittelt wird; <c>D</c> ist ihr Abstand längs der Schnittrichtung.</summary>
    private readonly record struct Corner(float X, float Y, float Z, float D, float U, float V, float Nx, float Ny, float Nz, int Tile, float Shade)
    {
        public static Corner Of(MeshData b, int i, (float X, float Z) dir)
        {
            float x = b.Positions[i * 3], y = b.Positions[i * 3 + 1], z = b.Positions[i * 3 + 2];
            return new(x, y, z, x * dir.X + z * dir.Z, b.Uvs[i * 2], b.Uvs[i * 2 + 1], b.Normals[i * 3], b.Normals[i * 3 + 1], b.Normals[i * 3 + 2], (int)b.Layers[i], b.Shades[i]);
        }

        public Corner To(Corner o, float t) => this with
        {
            X = X + (o.X - X) * t, Y = Y + (o.Y - Y) * t, Z = Z + (o.Z - Z) * t, D = D + (o.D - D) * t, U = U + (o.U - U) * t, V = V + (o.V - V) * t,
            Shade = Shade + (o.Shade - Shade) * t,
        };

        public void Emit(MeshData m, (float X, float Z) shift, float sky, float light) => Vertex(m, X + shift.X, Y, Z + shift.Z, (Nx, Ny, Nz), U, V, Tile, Shade, sky, light);
    }

    /// <summary>Schneidet das Vieleck an der Ebene ab und merkt sich, wo es sie kreuzt.</summary>
    private static void Clip(List<Corner> poly, List<Corner> result, float at, bool above, List<Corner> crossings)
    {
        result.Clear();
        bool Inside(Corner c) => above ? c.D >= at : c.D <= at;
        for (int i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            bool ina = Inside(a), inb = Inside(b);
            if (ina) result.Add(a);
            if (ina == inb) continue;
            var cut = a.To(b, (at - a.D) / (b.D - a.D));
            result.Add(cut);
            crossings.Add(cut);
        }
    }

    /// <summary>Zeigt die Reihenfolge der Ecken zur selben Seite wie ihre Senkrechte?</summary>
    private static bool Winding(List<Corner> t)
    {
        var (a, b, c) = (t[0], t[1], t[2]);
        float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        return (uy * vz - uz * vy) * a.Nx + (uz * vx - ux * vz) * a.Ny + (ux * vy - uy * vx) * a.Nz >= 0;
    }

    private static void Cap(MeshData m, List<Corner> points, (float X, float Z) dir, float at, int sign, (float X, float Z) shift, int tile, bool front, float sky, float light)
    {
        // in der Schnittebene: S quer, Y hoch
        (float X, float Z) side = (-dir.Z, dir.X);
        var hull = Hull([.. points.Select(p => (S: p.X * side.X + p.Z * side.Z, p.Y)).Distinct().OrderBy(p => p.S).ThenBy(p => p.Y)]);
        if (hull.Count < 3) return;
        float s0 = hull.Min(p => p.S), y0 = hull.Min(p => p.Y);
        var n = (dir.X * sign, 0f, dir.Z * sign);
        int first = m.VertexCount;
        foreach (var (s, y) in hull)
            Vertex(m, dir.X * at + side.X * s + shift.X, y, dir.Z * at + side.Z * s + shift.Z, n, System.Math.Min(1, s - s0), System.Math.Min(1, y - y0), tile, Shade(n.Item1, 0, n.Item3), sky, light);
        // die Hülle läuft in (S, Y) gegen den Uhrzeiger; ihre Senkrechte ist side × oben = −dir
        bool flip = (sign < 0) != front;
        for (int k = 2; k < hull.Count; k++) m.Indices.AddRange(flip ? [first, first + k, first + k - 1] : [first, first + k - 1, first + k]);
    }

    /// <summary>Konvexe Hülle geordneter Punkte, gegen den Uhrzeiger.</summary>
    private static List<(float S, float Y)> Hull(List<(float S, float Y)> points)
    {
        if (points.Count < 3) return [];
        static float Turn((float S, float Y) o, (float S, float Y) a, (float S, float Y) b) => (a.S - o.S) * (b.Y - o.Y) - (a.Y - o.Y) * (b.S - o.S);
        List<(float S, float Y)> Half(IEnumerable<(float S, float Y)> order)
        {
            var chain = new List<(float S, float Y)>();
            foreach (var p in order)
            {
                while (chain.Count > 1 && Turn(chain[^2], chain[^1], p) <= 1e-9f) chain.RemoveAt(chain.Count - 1);
                chain.Add(p);
            }
            chain.RemoveAt(chain.Count - 1);
            return chain;
        }
        return [.. Half(points), .. Half(Enumerable.Reverse(points))];
    }
}
