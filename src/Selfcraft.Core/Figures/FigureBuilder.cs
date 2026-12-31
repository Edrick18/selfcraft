using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Farbe an einer Stelle der stehenden Figur: Ort in Blöcken und Richtung der Fläche hinein, Farbe heraus (RGB 0 bis 1 wie im Farbwähler).</summary>
public delegate Vector3 Paint(Vector3 at, Vector3 normal);

/// <summary>
/// Baut Tierfiguren aus Quadern: Balken von Punkt zu Punkt (<see cref="Beam"/>), Ketten für Hörner und Geweihe (<see cref="Chain"/>), Fransen
/// (<see cref="Fringe"/>) und gedrehte Kästen (<see cref="Box"/>). Jede Fläche bekommt ein Stück Bild, das <see cref="Paint"/> Punkt für Punkt
/// ausmalt. Überlappende Quader brauchen leicht verschiedene Maße, sonst flimmern sie.
/// </summary>
public sealed class FigureBuilder
{
    private readonly List<JointInfo> _joints = [];
    private readonly List<Vector3> _pos = [], _nor = [];
    private readonly List<Joint> _part = [];
    private readonly List<int> _indices = [];
    private readonly List<float> _glow = [];
    private readonly List<(int First, int W, int H, Vector3[] P, Vector3 Normal, Paint Paint)> _faces = [];
    private Vector3 _about;
    private float _scale = 1;

    /// <summary>Bildpunkte je Block für alles, was folgt. 32 passt zu den Blöcken der Welt; nur Augen sind feiner.</summary>
    public int Texels { get; set; } = 32;

    /// <summary>Wie stark alles, was folgt, von selbst leuchtet, 0 bis 1.</summary>
    public float Glow { get; set; }

    /// <summary>Alles, was folgt, wird nicht gebaut: für Figuren, von denen nur ein Teil gebraucht wird (ein Geweih ohne sein Tier).</summary>
    public bool Muted { get; set; }

    /// <summary>So viel dicker werden Ketten (<see cref="Chain"/>), die folgen: Ein verkleinertes Geweih im Bast bliebe sonst fadendünn.</summary>
    public float ChainWidth { get; set; } = 1;

    /// <summary>Schreibt die gebauten Quader mit, wenn gesetzt: Mitte und drei halbe Kanten.</summary>
    public List<(Vector3 At, Vector3 X, Vector3 Y, Vector3 Z)>? Solids { get; set; }

    /// <summary>So viel dunkler ist der Rand jeder Fläche ab fünf Bildpunkten Breite.</summary>
    private const float Rim = 0.1f;

    /// <summary>Drehpunkt eines Gelenks. Eltern zuerst; der Rumpf hat keine.</summary>
    public void Pivot(Joint joint, Joint? parent, float x, float y, float z) => _joints.Add(new JointInfo(joint, parent, Place(new Vector3(x, y, z))));

    /// <summary>Alles in <paramref name="build"/> um den Faktor <paramref name="scale"/> um einen festen Punkt vergrößern (große Köpfe der Jungtiere).</summary>
    public void Scaled(Vector3 about, float scale, Action build)
    {
        var (oldAbout, oldScale) = (_about, _scale);
        (_about, _scale) = (about, scale);
        build();
        (_about, _scale) = (oldAbout, oldScale);
    }

    private Vector3 Place(Vector3 p) => _about + (p - _about) * _scale;

    /// <summary>Einmal für links (−1) und einmal für rechts (1).</summary>
    public static void Both(Action<int> build)
    {
        build(-1);
        build(1);
    }

    /// <summary>Quader, gedreht um <paramref name="pitch"/> (Nicken), <paramref name="yaw"/> und <paramref name="roll"/> in Rad: Hufe, Zähne.</summary>
    public void Box(Joint joint, Vector3 at, Vector3 size, Paint paint, float pitch = 0, float yaw = 0, float roll = 0)
    {
        var q = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
        Cuboid(joint, at, Vector3.Transform(Vector3.UnitX * size.X / 2, q), Vector3.Transform(Vector3.UnitY * size.Y / 2, q), Vector3.Transform(Vector3.UnitZ * size.Z / 2, q), paint);
    }

    /// <summary>
    /// Balken: ein Quader entlang der Achse von <paramref name="from"/> nach <paramref name="to"/>, <paramref name="width"/> breit. Von hinten
    /// nach vorn oder am Hals hinauf gelegt ragt er <paramref name="up"/> über die Achse und <paramref name="down"/> darunter; an einem Bein von
    /// oben nach unten ist <paramref name="up"/> vorn und <paramref name="down"/> hinten. <paramref name="roll"/> dreht ihn um die Achse.
    /// </summary>
    public void Beam(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint, float roll = 0)
    {
        var d = Vector3.Normalize(to - from);
        var high = Vector3.Cross(Vector3.UnitX, d);
        high = high.LengthSquared() < 0.04f ? Vector3.Normalize(Vector3.UnitY - d * d.Y) : Vector3.Normalize(high);
        if (roll != 0) high = Vector3.Transform(high, Quaternion.CreateFromAxisAngle(d, roll));
        var right = Vector3.Cross(d, high);
        Cuboid(joint, (from + to) / 2 + high * (up - down) / 2, right * width / 2, high * (up + down) / 2, (to - from) / 2, paint);
    }

    /// <summary>Balken hintereinander durch alle Punkte, je Stück mit quadratischem Schnitt: Hörner, Geweihe, Schwänze. Die Stücke überlappen an den Knicken.</summary>
    public void Chain(Joint joint, Vector3[] points, float[] thickness, Paint paint)
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            var d = Vector3.Normalize(points[i + 1] - points[i]);
            float t = thickness[i] * ChainWidth / 2;
            Beam(joint, points[i] - d * (i == 0 ? 0 : t * 0.6f), points[i + 1] + d * (i + 2 == points.Length ? 0 : t * 0.4f), 2 * t, t, t, paint);
        }
    }

    /// <summary>
    /// Fransen: Haarsträhnen von einem Bildpunkt (<see cref="Texels"/>) Breite, die an der Linie von <paramref name="from"/> nach <paramref name="to"/> hängen und in
    /// Richtung <paramref name="hang"/> verschieden weit reichen, höchstens <paramref name="length"/>. <paramref name="share"/>: Anteil der Plätze mit Strähne.
    /// </summary>
    public void Fringe(Joint joint, Vector3 from, Vector3 to, Vector3 hang, float length, Paint paint, float share = 0.75f)
    {
        var along = Vector3.Normalize(to - from);
        hang = Vector3.Normalize(hang - along * Vector3.Dot(hang, along));
        var side = Vector3.Cross(along, hang);
        int n = (int)MathF.Round((to - from).Length() * Texels);
        for (int i = 0; i < n; i++)
        {
            float roll = Coat.Hash(i, (int)MathF.Round(from.X * 100), (int)MathF.Round((from.Y + from.Z) * 100));
            if (roll > share) continue;
            float reach = length * (0.35f + 0.65f * roll / share), lean = Coat.Hash(i, 5, 9) - 0.5f;
            var root = from + along * ((i + 0.5f) / n * (to - from).Length());
            var tip = root + Vector3.Normalize(hang + along * lean * 0.3f + side * lean * 0.16f) * reach;
            var d = (tip - root) / 2;
            var wide = Vector3.Normalize(along - Vector3.Normalize(d) * Vector3.Dot(along, Vector3.Normalize(d)));
            Cuboid(joint, (root + tip) / 2, wide / (Texels * 2), Vector3.Normalize(Vector3.Cross(wide, d)) * 0.004f, d, paint);
        }
    }

    /// <summary>Quader um <paramref name="at"/> mit den halben Kanten <paramref name="x"/>, <paramref name="y"/> und <paramref name="z"/> (rechtwinklig zueinander).</summary>
    public void Cuboid(Joint joint, Vector3 at, Vector3 x, Vector3 y, Vector3 z, Paint paint)
    {
        if (Muted) return;
        Solids?.Add((Place(at), x * _scale, y * _scale, z * _scale));
        for (int axis = 0; axis < 3; axis++)
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 P(float a, float b, float c) => Place(at + x * a + y * b + z * c);
            Vector3 C(float u, float v) => axis switch { 0 => P(sign, u, v), 1 => P(u, sign, v), _ => P(u, v, sign) };
            var n = Vector3.Normalize(axis switch { 0 => x, 1 => y, _ => z }) * sign;
            Face([C(-1, -1), C(1, -1), C(1, 1), C(-1, 1)], n, joint, paint);
        }
    }

    /// <summary>Ein Rechteck; im Bild so groß wie in der Welt.</summary>
    private void Face(Vector3[] p, Vector3 normal, Joint joint, Paint paint)
    {
        int first = _pos.Count;
        foreach (var corner in p)
        {
            _pos.Add(corner);
            _nor.Add(normal);
            _part.Add(joint);
            _glow.Add(Glow);
        }
        // Vorderseite im Uhrzeigersinn
        bool turn = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) > 0;
        _indices.AddRange(turn ? [first, first + 2, first + 1, first, first + 3, first + 2] : [first, first + 1, first + 2, first, first + 2, first + 3]);
        int Size(Vector3 edge) => System.Math.Max(1, (int)MathF.Round(edge.Length() * Texels));
        _faces.Add((first, Size(p[1] - p[0]), Size(p[3] - p[0]), p, normal, paint));
    }

    /// <summary>Alles zusammensetzen und das Bild ausmalen.</summary>
    public Figure Build(Gait gait, float scale = 1)
    {
        // Rechtecke der Höhe nach in Zeilen packen
        int area = _faces.Sum(f => f.W * f.H), width = 32;
        while (width * width < area * 1.15f || width < _faces.Max(f => f.W)) width *= 2;
        var place = new (int X, int Y)[_faces.Count];
        int x = 0, y = 0, row = 0;
        foreach (int i in Enumerable.Range(0, _faces.Count).OrderByDescending(i => _faces[i].H).ThenByDescending(i => _faces[i].W))
        {
            var f = _faces[i];
            if (x + f.W > width) (x, y, row) = (0, y + row, 0);
            place[i] = (x, y);
            x += f.W;
            row = System.Math.Max(row, f.H);
        }
        int height = 4;
        while (height < y + row) height += 4;

        var pixels = new byte[width * height * 3];
        var uv = new Vector2[_pos.Count];
        var average = new Vector3[_pos.Count];
        for (int i = 0; i < _faces.Count; i++)
        {
            var f = _faces[i];
            var (fx, fy) = place[i];
            Vector2[] corner = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
            // ein Hauch nach innen, damit am Rand nie der Nachbar im Bild getroffen wird
            for (int k = 0; k < 4; k++)
                uv[f.First + k] = new Vector2((fx + 0.02f + corner[k].X * (f.W - 0.04f)) / width, (fy + 0.02f + corner[k].Y * (f.H - 0.04f)) / height);
            var sum = Vector3.Zero;
            for (int py = 0; py < f.H; py++)
            for (int px = 0; px < f.W; px++)
            {
                var at = f.P[0] + (f.P[1] - f.P[0]) * ((px + 0.5f) / f.W) + (f.P[3] - f.P[0]) * ((py + 0.5f) / f.H);
                // Rand einen Hauch dunkler: so heben sich Schulter und Keule vom Rumpf ab
                float rim = f.W < 5 || f.H < 5 || px > 0 && py > 0 && px < f.W - 1 && py < f.H - 1 ? 1 : 1 - Rim;
                var color = Vector3.Clamp(f.Paint(at, f.Normal) * rim, Vector3.Zero, Vector3.One);
                sum += color;
                int o = ((fy + py) * width + fx + px) * 3;
                pixels[o] = Byte(color.X);
                pixels[o + 1] = Byte(color.Y);
                pixels[o + 2] = Byte(color.Z);
            }
            Array.Fill(average, sum / (f.W * f.H), f.First, 4);
        }
        Vector3 At(Joint joint) => _joints.Find(j => j.Joint == joint).Pivot;
        Vector3 Leg(Joint joint) => At(joint).Y > 0 ? At(joint) - At(joint + 8) : new Vector3(0, gait.LegLength, 0);
        var (front, back) = (Leg(Joint.FrontLeft), Leg(Joint.BackLeft));
        Vector2 Side(Joint joint) => new Vector2(At(joint).Y, At(joint).Z) / gait.LegLength;
        AnimalMotion.Limb? Limb(Joint upper) => At(upper).Y > 0 ? new AnimalMotion.Limb(Side(upper), Side(upper + 4), Side(upper + 8)) : null;
        gait = gait with
        {
            FrontLeg = front.Y, BackLeg = back.Y, FrontFoot = -front.Z, BackFoot = -back.Z,
            Shoulder = At(Joint.FrontLeft).Z - At(Joint.Body).Z, Hip = At(Joint.BackLeft).Z - At(Joint.Body).Z,
            FrontLimb = Limb(Joint.FrontLeft), BackLimb = Limb(Joint.BackLeft), BodyAt = Side(Joint.Body),
            Pivots = [.. Enum.GetValues<Joint>().Select(At)],
            Mouth = Enumerable.Range(0, _pos.Count).Where(i => _part[i] == Joint.Jaw).Select(i => _pos[i] with { X = 0 }).OrderBy(p => p.Z).ThenBy(p => p.Y).FirstOrDefault(),
        };
        return new Figure
        {
            Joints = [.. _joints], Gait = gait, Scale = scale, Positions = [.. _pos], Normals = [.. _nor], Uv = uv,
            Parts = [.. _part], Indices = [.. _indices], Pixels = pixels, Average = average, Glow = [.. _glow], TextureWidth = width, TextureHeight = height,
        };
        static byte Byte(float v) => (byte)MathF.Round(v * 255);
    }
}
