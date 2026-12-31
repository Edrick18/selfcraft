namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gegen Flimmern (Z-Fighting): Liegen zwei Flächen eines Modells in derselben Ebene, zeigen in dieselbe Richtung und überdecken sich,
/// kann die Grafikkarte sie nicht ordnen, und je nach Blickwinkel gewinnt mal die eine, mal die andere. Das passiert leicht, wenn ein
/// Modell aus Kästen gebaut ist: der um 45° gedrehte Zwilling eines runden Körpers hat denselben Deckel, Kranzstücke eines Rads
/// überlappen an den Enden, eine Schaufel steht so tief wie der Kranz. <see cref="Separate"/> rückt bei jedem Kasten jede Fläche, die
/// mit einer Fläche eines früheren Kastens zusammenfällt, um <see cref="Nudge"/> nach innen; das sieht man nicht, ordnet aber eindeutig.
/// </summary>
public static partial class Models
{
    /// <summary>So weit wird eine zusammenfallende Fläche nach innen gerückt (Pixel).</summary>
    public const float Nudge = 0.1f;

    /// <summary>Flächen gelten als in derselben Ebene, wenn sie weniger als so viel auseinander liegen (Pixel; wie die Prüfung: 1/16).</summary>
    private const float SamePlanePx = 0.07f;

    /// <summary>Überdeckung ab dieser Fläche zählt (Pixel²); etwas strenger als die Prüfung, damit eine Drehung in die Hand nichts über die Grenze hebt.</summary>
    private const float MinOverlapPx = 0.007f;

    /// <summary>Die Kästen so, dass keine zwei Flächen in derselben Ebene in dieselbe Richtung zeigen und sich überdecken.</summary>
    public static IReadOnlyList<ModelBox> Separate(IReadOnlyList<ModelBox> boxes) => Separate(boxes, 4, 0, []);

    /// <summary>
    /// Wie <see cref="Separate(IReadOnlyList{ModelBox})"/> für Modelle aus vielen dünnen Teilen dicht beieinander (Schusswaffen): Jede Fläche rückt nur so
    /// weit, bis sie frei liegt, nach außen oder innen, wohin es kürzer ist. Immer nur nach innen zu rücken schöbe einen Beschlag von einer Fläche auf die
    /// nächste, bis er im Holz verschwindet.
    /// </summary>
    private static IReadOnlyList<ModelBox> SeparateThin(IReadOnlyList<ModelBox> boxes, IEnumerable<Plane>? beside = null)
    {
        var result = new ModelBox[boxes.Count];
        var seen = new List<Plane>(beside ?? []); // Flächen von Teilen, die schon stehen
        for (int k = 0; k < boxes.Count; k++)
        {
            var b = boxes[k];
            bool moved = true;
            for (int round = 0; moved && round < 12; round++) // rückt eine Fläche, werden auch die daneben größer oder kleiner: noch einmal alle prüfen
            {
                moved = false;
                for (int f = 0; f < Faces.Length; f++)
                {
                    if ((b.Hide >> f & 1) != 0 || Free(b, f, seen)) continue;
                    var from = b;
                    for (int n = 1; n <= 20; n++)
                    {
                        // abwechselnd ein Stück hinaus und hinein; ist dort alles besetzt, weiter hinaus
                        float d = n <= 8 ? (n + 1) / 2 * ThinStep * (n % 2 == 1 ? 1 : -1) : (n - 4) * ThinStep;
                        if (d < 0 && Thickness(from, f) + d < 2 * ThinStep) continue;
                        if (!Free(b = Pushed(from, f, d), f, seen)) continue;
                        break;
                    }
                    moved = true;
                }
            }
            for (int f = 0; f < Faces.Length; f++)
                if ((b.Hide >> f & 1) == 0) seen.Add(FaceOf(b, f, 4, 0));
            result[k] = b;
        }
        return result;
    }

    /// <summary>In solchen Schritten sucht <see cref="SeparateThin"/> die nächste freie Lage (Pixel); etwas mehr als <see cref="SamePlanePx"/>.</summary>
    private const float ThinStep = 0.075f;

    private static bool Free(ModelBox b, int face, List<Plane> seen)
    {
        var plane = FaceOf(b, face, 4, 0);
        return !seen.Exists(other => Coincide(plane, other));
    }

    private static float Thickness(ModelBox b, int face) => Faces[face].Nx != 0 ? b.X1 - b.X0 : Faces[face].Ny != 0 ? b.Y1 - b.Y0 : b.Z1 - b.Z0;

    /// <summary>Den Kasten an dieser Seite um <paramref name="d"/> nach außen verlängern (negativ: kürzen).</summary>
    private static ModelBox Pushed(ModelBox b, int face, float d)
    {
        var f = Faces[face];
        return f.Nx > 0 ? b with { X1 = b.X1 + d } : f.Nx < 0 ? b with { X0 = b.X0 - d }
            : f.Ny > 0 ? b with { Y1 = b.Y1 + d } : f.Ny < 0 ? b with { Y0 = b.Y0 - d }
            : f.Nz > 0 ? b with { Z1 = b.Z1 + d } : b with { Z0 = b.Z0 - d };
    }

    /// <summary>
    /// Wie <see cref="Separate(IReadOnlyList{ModelBox})"/>, aber auch gegen Flächen anderer Teile desselben Blocks (<paramref name="seen"/>,
    /// im Rahmen um die Blockmitte in Pixeln). Die Kästen liegen in ihrem eigenen Rahmen: gedreht nach <paramref name="dir"/>, um
    /// <paramref name="shift"/> Pixel verschoben (fester Teil −8, drehende und bewegte Teile 0). Ihre Flächen kommen danach zu
    /// <paramref name="seen"/> dazu.
    /// </summary>
    private static IReadOnlyList<ModelBox> Separate(IReadOnlyList<ModelBox> boxes, int dir, float shift, List<Plane> seen)
    {
        var result = new ModelBox[boxes.Count];
        for (int k = 0; k < boxes.Count; k++)
        {
            var b = boxes[k];
            if (!b.Cross)
            {
                b = Settle(b, dir, shift, seen);
                for (int f = 0; f < Faces.Length; f++)
                    if ((b.Hide >> f & 1) == 0) seen.Add(FaceOf(b, f, dir, shift));
            }
            result[k] = b;
        }
        return result;
    }

    /// <summary>Rückt jede Fläche dieses Kastens, die mit einer aus <paramref name="seen"/> zusammenfällt.</summary>
    private static ModelBox Settle(ModelBox b, int dir, float shift, List<Plane> seen)
    {
        for (int f = 0; f < Faces.Length; f++)
            // nach dem Einrücken noch einmal prüfen: die neue Lage kann auf eine andere Fläche treffen; was nicht gezeichnet wird, flimmert nicht
            for (int tries = (b.Hide >> f & 1) * 8; tries < 8; tries++)
            {
                var face = FaceOf(b, f, dir, shift); // einmal je Versuch, nicht je Vergleich: große Räder haben hunderte Kästen
                if (!seen.Exists(other => Coincide(face, other))) break;
                b = Shrink(b, f);
            }
        return b;
    }

    /// <summary>Flächen dieser Kästen im Rahmen um die Blockmitte (zum Vergleich mit anderen Teilen).</summary>
    private static List<Plane> FacesIn(IReadOnlyList<ModelBox>? boxes, int dir, float shift)
    {
        var list = new List<Plane>();
        if (boxes is null) return list;
        foreach (var b in boxes)
            if (!b.Cross)
                for (int f = 0; f < Faces.Length; f++) list.Add(FaceOf(b, f, dir, shift));
        return list;
    }

    private sealed record Plane((float X, float Y, float Z)[] Corners, (float X, float Y, float Z) Normal, float Distance);

    private static Plane FaceOf(in ModelBox p, int face, int dir, float shift)
    {
        var f = Faces[face];
        var corners = new (float X, float Y, float Z)[4];
        for (int c = 0; c < 4; c++)
        {
            float x = f.C[c * 3] == 0 ? p.X0 : p.X1;
            float y = f.C[c * 3 + 1] == 0 ? p.Y0 : p.Y1;
            float z = p.EndAt(f.C[c * 3 + 2] != 0, x, y);
            var r = Orient(dir, Rotate(p, x, y, z, normal: false));
            corners[c] = (r.X + shift, r.Y + shift, r.Z + shift);
        }
        var (nx, ny, nz) = p.Facing(f.Nx, f.Ny, f.Nz);
        var n = Orient(dir, Rotate(p, nx, ny, nz, normal: true));
        return new Plane(corners, n, Dot3(n, corners[0]));
    }

    private static bool Coincide(Plane a, Plane b) =>
        Dot3(a.Normal, b.Normal) > 0.9999f && System.MathF.Abs(a.Distance - b.Distance) < SamePlanePx
        && OverlapArea(a.Corners, b.Corners, a.Normal) > MinOverlapPx;

    /// <summary>Den Kasten an dieser Seite um <see cref="Nudge"/> kürzen (höchstens um ein Viertel seiner Dicke).</summary>
    private static ModelBox Shrink(ModelBox b, int face)
    {
        var f = Faces[face];
        if (f.Nx != 0)
        {
            float d = System.MathF.Min(Nudge, (b.X1 - b.X0) / 4);
            return f.Nx > 0 ? b with { X1 = b.X1 - d } : b with { X0 = b.X0 + d };
        }
        if (f.Ny != 0)
        {
            float d = System.MathF.Min(Nudge, (b.Y1 - b.Y0) / 4);
            return f.Ny > 0 ? b with { Y1 = b.Y1 - d } : b with { Y0 = b.Y0 + d };
        }
        float dz = System.MathF.Min(Nudge, (b.Z1 - b.Z0) / 4);
        return f.Nz > 0 ? b with { Z1 = b.Z1 - dz } : b with { Z0 = b.Z0 + dz };
    }

    /// <summary>Fläche, in der sich zwei ebene Vierecke derselben Ebene überdecken (Pixel²).</summary>
    private static float OverlapArea((float X, float Y, float Z)[] a, (float X, float Y, float Z)[] b, (float X, float Y, float Z) n)
    {
        var e = (X: a[1].X - a[0].X, Y: a[1].Y - a[0].Y, Z: a[1].Z - a[0].Z);
        float len = System.MathF.Sqrt(Dot3(e, e));
        if (len == 0) return 0;
        var u = (X: e.X / len, Y: e.Y / len, Z: e.Z / len);
        var v = (X: n.Y * u.Z - n.Z * u.Y, Y: n.Z * u.X - n.X * u.Z, Z: n.X * u.Y - n.Y * u.X);
        var subject = new List<(float X, float Y)>(8);
        foreach (var p in a) subject.Add((Dot3(p, u), Dot3(p, v)));
        var clip = new List<(float X, float Y)>(4);
        foreach (var p in b) clip.Add((Dot3(p, u), Dot3(p, v)));
        if (SignedArea(clip) < 0) clip.Reverse();
        for (int k = 0; k < clip.Count && subject.Count > 0; k++)
        {
            var c0 = clip[k];
            var c1 = clip[(k + 1) % clip.Count];
            var output = new List<(float X, float Y)>(8);
            for (int i = 0; i < subject.Count; i++)
            {
                var p = subject[i];
                var q = subject[(i + 1) % subject.Count];
                float sp = (c1.X - c0.X) * (p.Y - c0.Y) - (c1.Y - c0.Y) * (p.X - c0.X);
                float sq = (c1.X - c0.X) * (q.Y - c0.Y) - (c1.Y - c0.Y) * (q.X - c0.X);
                if (sp >= 0) output.Add(p);
                if (sp >= 0 != sq >= 0)
                {
                    float t = sp / (sp - sq);
                    output.Add((p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t));
                }
            }
            subject = output;
        }
        return subject.Count < 3 ? 0 : System.MathF.Abs(SignedArea(subject));
    }

    private static float SignedArea(List<(float X, float Y)> p)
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

    private static float Dot3((float X, float Y, float Z) a, (float X, float Y, float Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
}
