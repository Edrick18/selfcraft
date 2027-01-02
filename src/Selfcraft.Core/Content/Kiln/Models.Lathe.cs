using System.Numerics;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gedrehte Körper aus lauter einzelnen Flächen: Töpferware, geblasenes Glas, der runde Ofen. Eine Linie aus Radius und Höhe läuft um die Achse; jede Strecke der Linie gibt
/// je Seite ein Trapez, das genau an seine Nachbarn stößt. Außen läuft die Linie von der Mitte des Bodens nach außen und hinauf, innen vom Rand hinab zur Mitte.
/// </summary>
public static partial class Models
{
    /// <summary>Lage eines gedrehten Körpers: Ursprung und drei Achsen, Y ist die Drehachse.</summary>
    internal readonly record struct TurnAxis(Vector3 O, Vector3 X, Vector3 Y, Vector3 Z)
    {
        public static TurnAxis At(float x, float y, float z) => new(new(x, y, z), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);

        /// <summary>Die Achse zeigt von <paramref name="from"/> in Richtung <paramref name="axis"/>.</summary>
        public static TurnAxis Along(Vector3 from, Vector3 axis)
        {
            var y = Vector3.Normalize(axis);
            var x = Vector3.Normalize(Vector3.Cross(y, MathF.Abs(y.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
            return new(from, x, y, Vector3.Cross(x, y));
        }
    }

    private const int OnlyRight = 31; // alle Flächen außer +X

    /// <summary>Drehwinkel (Grad) zu den drei Richtungen, in die die Achsen eines Kastens zeigen.</summary>
    private static (float X, float Y, float Z) Turns(Vector3 a, Vector3 b, Vector3 c)
    {
        const float deg = 180 / MathF.PI;
        float sy = System.Math.Clamp(-a.Z, -1f, 1f), ry = MathF.Asin(sy);
        return MathF.Abs(sy) < 0.99995f ? (MathF.Atan2(b.Z, c.Z) * deg, ry * deg, MathF.Atan2(a.Y, a.X) * deg) : (MathF.Atan2(-c.Y, b.Y) * deg, ry * deg, 0);
    }

    /// <summary>
    /// Ein Körper aus der Linie <paramref name="line"/>. <paramref name="tile"/> nennt je Strecke die Kachel (negativ: Lücke); <paramref name="sides"/>: nur diese Seiten, von
    /// <paramref name="first"/> an. Seite 0 zeigt nach +X, es geht weiter über −Z.
    /// </summary>
    internal static void Lathe(List<ModelBox> l, TurnAxis at, ReadOnlySpan<(float R, float Y)> line, int n, Func<int, int> tile, int first = 0, int sides = 0, float turn = 0)
    {
        float half = MathF.Tan(MathF.PI / n);
        for (int i = 1; i < line.Length; i++)
        {
            int t = tile(i - 1);
            var (a, b) = (line[i - 1], line[i]);
            float dr = b.R - a.R, dy = b.Y - a.Y, len = MathF.Sqrt(dr * dr + dy * dy);
            if (t < 0 || len < 1e-4f) continue;
            float nr = dy / len, ny = -dr / len, x = a.R * nr + a.Y * ny, y0 = (a.R * dr + a.Y * dy) / len, w = (a.R + b.R) / 2 * half, lean = half * dr / len;
            for (int k = first; k < first + (sides > 0 ? sides : n); k++)
            {
                float phi = (k + turn) * 2 * MathF.PI / n;
                var (s, c) = MathF.SinCos(phi);
                var er = at.X * c - at.Z * s;
                var ex = er * nr + at.Y * ny;
                var ey = er * (dr / len) + at.Y * (dy / len);
                var (rx, ry, rz) = Turns(ex, ey, Vector3.Cross(ex, ey));
                var o = at.O;
                l.Add(new(o.X + x - 0.1f, o.Y + y0, o.Z - w, o.X + x, o.Y + y0 + len, o.Z + w, t, RotX: rx, RotY: ry, RotZ: rz, Ox: o.X, Oy: o.Y, Oz: o.Z, Hide: OnlyRight,
                    Lean0: -lean, Lean1: lean, Du: k * 0.37f, Dv: i * 0.11f));
            }
        }
    }

    internal static void Lathe(List<ModelBox> l, TurnAxis at, ReadOnlySpan<(float R, float Y)> line, int n, int tile) => Lathe(l, at, line, n, _ => tile);

    /// <summary>Aus der äußeren Linie eines Gefäßes der ganze Umriss: außen hinauf, über den Rand, innen hinab und zur Mitte.</summary>
    internal static (float R, float Y)[] Hollow(ReadOnlySpan<(float R, float Y)> outer, float wall, float floor = -1)
    {
        if (floor < 0) floor = wall;
        var l = new List<(float R, float Y)>(outer.Length * 2 + 2);
        foreach (var p in outer) l.Add(p);
        for (int i = outer.Length - 1; i > 0; i--)
        {
            var p = outer[i];
            if (p.Y < floor + 0.15f && i < outer.Length - 1) break;
            l.Add((MathF.Max(0.25f, p.R - wall), p.Y));
        }
        var last = l[^1];
        l.Add((last.R * 0.85f, floor));
        l.Add((0, floor));
        return [.. l];
    }

    /// <summary>
    /// Ein Band oder Stab durch die Punkte: Querschnitt <paramref name="wide"/> längs <paramref name="side"/> mal <paramref name="thick"/>, an jeder Ecke auf Gehrung. Die
    /// Punkte müssen ungefähr senkrecht zu <paramref name="side"/> verlaufen.
    /// </summary>
    internal static void Ribbon(List<ModelBox> l, IReadOnlyList<Vector3> points, Vector3 side, float wide, float thick, int tile, bool open = true)
    {
        int last = points.Count - 2;
        for (int i = 0; i <= last; i++)
        {
            var d = points[i + 1] - points[i];
            float len = d.Length();
            d /= len;
            var a = Vector3.Normalize(side - d * Vector3.Dot(side, d));
            var b = Vector3.Cross(d, a);
            (float Cut, float Lean) Miter(Vector3 m) => Vector3.Dot(d, m) is var k && MathF.Abs(k) < 1e-3f ? (0, 0) : (-Vector3.Dot(a, m) / k, -Vector3.Dot(b, m) / k);
            var (c0, l0) = i == 0 ? (0, 0) : Miter(d + Vector3.Normalize(points[i] - points[i - 1]));
            var (c1, l1) = i == last ? (0, 0) : Miter(d + Vector3.Normalize(points[i + 2] - points[i + 1]));
            var (rx, ry, rz) = Turns(a, b, d);
            var o = points[i];
            l.Add(new(o.X - wide / 2, o.Y - thick / 2, o.Z, o.X + wide / 2, o.Y + thick / 2, o.Z + len, tile, RotX: rx, RotY: ry, RotZ: rz, Ox: o.X, Oy: o.Y, Oz: o.Z,
                Cut0: c0, Cut1: c1, Lean0: l0, Lean1: l1, Hide: (i > 0 || !open ? 4 : 0) | (i < last || !open ? 8 : 0), Grain: 2));
        }
    }

    /// <summary>Kästen um die Mitte des Blocks in eine Richtung gedreht, auch schräg liegende und schräg geschnittene.</summary>
    internal static ModelBox[] KTurn(int facing, IReadOnlyList<ModelBox> parts)
    {
        facing &= 3;
        if (facing == 0) return [.. parts];
        Vector3 Way(Vector3 v) => facing switch { 1 => new(-v.Z, v.Y, v.X), 2 => new(-v.X, v.Y, -v.Z), _ => new(v.Z, v.Y, -v.X) };
        return [.. parts.Select(p =>
        {
            bool straight = p.RotX == 0 && p.RotY == 0 && p.RotZ == 0;
            if (straight && p.Hide == 0 && p.Cut0 == 0 && p.Cut1 == 0 && p.Lean0 == 0 && p.Lean1 == 0 && p.Grain is -1 or 1)
            {
                var (x0, z0, x1, z1) = World.Anvils.TurnRect(facing, p.X0, p.Z0, p.X1, p.Z1);
                return p with { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1 };
            }
            var m = Spin(p);
            var (rx, ry, rz) = Turns(Way(new(m.M11, m.M12, m.M13)), Way(new(m.M21, m.M22, m.M23)), Way(new(m.M31, m.M32, m.M33)));
            var (ox, oz) = World.Anvils.Turn(facing, p.Ox, p.Oz);
            float dx = ox - p.Ox, dz = oz - p.Oz;
            return p with { X0 = p.X0 + dx, X1 = p.X1 + dx, Z0 = p.Z0 + dz, Z1 = p.Z1 + dz, Ox = ox, Oz = oz, RotX = rx, RotY = ry, RotZ = rz };
        })];
    }

    /// <summary>Drehung eines Kastens; die Zeilen sind seine drei Achsen.</summary>
    private static Matrix4x4 Spin(ModelBox p)
    {
        const float rad = MathF.PI / 180;
        return Matrix4x4.CreateRotationX(p.RotX * rad) * Matrix4x4.CreateRotationY(p.RotY * rad) * Matrix4x4.CreateRotationZ(p.RotZ * rad);
    }

    /// <summary>Kästen in eine andere Lage gebracht: gedreht um die Achsen von <paramref name="at"/>, verkleinert und verschoben.</summary>
    internal static IEnumerable<ModelBox> Laid(IEnumerable<ModelBox> parts, TurnAxis at, float scale = 1)
    {
        foreach (var p in parts)
        {
            var m = Spin(p);
            Vector3 Way(Vector3 v) => at.X * v.X + at.Y * v.Y + at.Z * v.Z;
            var (rx, ry, rz) = Turns(Way(new(m.M11, m.M12, m.M13)), Way(new(m.M21, m.M22, m.M23)), Way(new(m.M31, m.M32, m.M33)));
            var o = at.O + Way(new Vector3(p.Ox, p.Oy, p.Oz) * scale);
            yield return p with
            {
                X0 = o.X + (p.X0 - p.Ox) * scale, X1 = o.X + (p.X1 - p.Ox) * scale, Y0 = o.Y + (p.Y0 - p.Oy) * scale, Y1 = o.Y + (p.Y1 - p.Oy) * scale,
                Z0 = o.Z + (p.Z0 - p.Oz) * scale, Z1 = o.Z + (p.Z1 - p.Oz) * scale, Ox = o.X, Oy = o.Y, Oz = o.Z, RotX = rx, RotY = ry, RotZ = rz,
            };
        }
    }
}
