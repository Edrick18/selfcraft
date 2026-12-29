using System.Collections.Generic;
using System.Numerics;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schnitzen aus gedrehten Quadern, alles in Pixeln des Blocks: Stäbe von Punkt zu Punkt, spitz zulaufende Ketten, Ringe und Spiegelpaare. Jeder
/// Quader hat eine Mitte und drei rechtwinklige halbe Kanten; erst <see cref="Boxes"/> macht daraus Modellteile und kann das Ganze drehen,
/// vergrößern und verschieben.
/// </summary>
internal sealed class Carving
{
    private record struct Part(Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, int Tile);

    private readonly List<Part> _parts = [];

    public int Count => _parts.Count;

    private static Quaternion Turn(float pitch, float yaw, float roll)
    {
        const float Rad = System.MathF.PI / 180;
        return Quaternion.CreateFromYawPitchRoll(yaw * Rad, pitch * Rad, roll * Rad);
    }

    /// <summary>Quader um die Mitte <paramref name="at"/>, gedreht in Grad (nicken, wenden, rollen).</summary>
    public void Box(Vector3 at, Vector3 size, int tile, float pitch = 0, float yaw = 0, float roll = 0)
    {
        var q = Turn(pitch, yaw, roll);
        _parts.Add(new(at, Vector3.Transform(Vector3.UnitX * size.X / 2, q), Vector3.Transform(Vector3.UnitY * size.Y / 2, q),
            Vector3.Transform(Vector3.UnitZ * size.Z / 2, q), tile));
    }

    public void Box(float x, float y, float z, float w, float h, float d, int tile, float pitch = 0, float yaw = 0, float roll = 0) =>
        Box(new Vector3(x, y, z), new Vector3(w, h, d), tile, pitch, yaw, roll);

    /// <summary>
    /// Quader mit gefasten Kanten: vier ineinander, jeder steht in einer anderen Richtung vor. Alle Maße sind ein wenig verschieden, sonst lägen
    /// Flächen aufeinander.
    /// </summary>
    public void Soft(Vector3 at, Vector3 size, float bevel, int tile, float pitch = 0, float yaw = 0, float roll = 0)
    {
        float b = bevel;
        Box(at, size - new Vector3(0, 2 * b, 2.3f * b), tile, pitch, yaw, roll);
        Box(at, size - new Vector3(2.3f * b, 0, 2 * b), tile, pitch, yaw, roll);
        Box(at, size - new Vector3(2 * b, 2.3f * b, 0), tile, pitch, yaw, roll);
        Box(at, size - new Vector3(0.82f * b), tile, pitch, yaw, roll);
    }

    /// <summary>Flaches Büschel Fell: breit an der Wurzel, schmaler zur Spitze, die flache Seite nach <paramref name="normal"/>.</summary>
    public void Leaf(Vector3 root, Vector3 tip, float width, Vector3 normal, int tile)
    {
        Flat(root, Vector3.Lerp(root, tip, 0.62f), width, 0.5f, normal, tile);
        Flat(Vector3.Lerp(root, tip, 0.5f), Vector3.Lerp(root, tip, 0.84f), width * 0.62f, 0.3f, normal, tile);
        Flat(Vector3.Lerp(root, tip, 0.76f), tip, width * 0.3f, 0.16f, normal, tile);
    }

    /// <summary>Nimmt einen fertigen Quader wieder als Teil auf, gedreht wie in <see cref="Models.Emit"/> (um X, dann Y, dann Z).</summary>
    public void Add(in ModelBox b)
    {
        const float Rad = System.MathF.PI / 180;
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, b.RotZ * Rad) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.RotY * Rad)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.RotX * Rad);
        var pivot = new Vector3(b.Ox, b.Oy, b.Oz);
        var mid = new Vector3(b.X0 + b.X1, b.Y0 + b.Y1, b.Z0 + b.Z1) / 2;
        _parts.Add(new(pivot + Vector3.Transform(mid - pivot, q), Vector3.Transform(Vector3.UnitX * (b.X1 - b.X0) / 2, q),
            Vector3.Transform(Vector3.UnitY * (b.Y1 - b.Y0) / 2, q), Vector3.Transform(Vector3.UnitZ * (b.Z1 - b.Z0) / 2, q), b.Tile));
    }

    /// <summary>Von Ecke zu Ecke, ungedreht.</summary>
    public void Span(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
        Box(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0), tile);

    /// <summary>
    /// Stab von <paramref name="a"/> nach <paramref name="b"/>: <paramref name="width"/> quer, <paramref name="depth"/> in der anderen Richtung
    /// (beim senkrechten oder schrägen Stab nach vorn), an beiden Enden um <paramref name="over"/> länger. Die Maserung läuft den Stab entlang.
    /// </summary>
    public void Rod(Vector3 a, Vector3 b, float width, float depth, int tile, float roll = 0, float over = 0)
    {
        var line = b - a;
        float length = line.Length();
        if (length < 0.001f) return;
        var y = line / length;
        var other = System.MathF.Abs(y.Z) > 0.92f ? Vector3.UnitY : Vector3.UnitZ;
        var x = Vector3.Normalize(Vector3.Cross(y, other));
        if (roll != 0) x = Vector3.Transform(x, Quaternion.CreateFromAxisAngle(y, roll * System.MathF.PI / 180));
        var z = Vector3.Cross(x, y);
        _parts.Add(new((a + b) / 2, x * width / 2, y * (length / 2 + over), z * depth / 2, tile));
    }

    /// <summary>
    /// Flaches Band von <paramref name="a"/> nach <paramref name="b"/>: <paramref name="width"/> breit, <paramref name="thick"/> dick, die flache
    /// Seite zeigt nach <paramref name="normal"/>: Schuppen, Flossen, Blätter eines Fächers.
    /// </summary>
    public void Flat(Vector3 a, Vector3 b, float width, float thick, Vector3 normal, int tile)
    {
        var line = b - a;
        float length = line.Length();
        if (length < 0.001f) return;
        var y = line / length;
        var z = normal - y * Vector3.Dot(normal, y);
        z = z.LengthSquared() < 1e-5f ? Vector3.Normalize(Vector3.Cross(y, Vector3.UnitX)) : Vector3.Normalize(z);
        var x = Vector3.Cross(y, z);
        _parts.Add(new((a + b) / 2, x * width / 2, y * length / 2, z * thick / 2, tile));
    }

    /// <summary>Glatt durch alle Punkte, die Dicke je Punkt: Hälse, Geweihe, Schwänze, Locken.</summary>
    public void Taper(Vector3[] points, float[] width, int tile, float flat = 1, int pieces = 3, bool round = false)
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            var p0 = points[System.Math.Max(0, i - 1)];
            var p1 = points[i];
            var p2 = points[i + 1];
            var p3 = points[System.Math.Min(points.Length - 1, i + 2)];
            var last = p1;
            for (int k = 1; k <= pieces; k++)
            {
                float t = k / (float)pieces, mid = (k - 0.5f) / pieces;
                var next = Spline(p0, p1, p2, p3, t);
                float w = width[i] + (width[i + 1] - width[i]) * mid;
                Rod(last, next, w, w * flat, tile, over: w * 0.16f);
                if (round) Rod(last, next, w * 0.9f, w * flat * 0.9f, tile, 45, w * 0.1f); // achteckig statt vierkantig
                last = next;
            }
        }
    }

    /// <summary>Catmull-Rom: die Kurve von p1 nach p2, die Nachbarpunkte geben die Richtung.</summary>
    private static Vector3 Spline(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
        0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * (t * t) + (3 * p1 - p0 - 3 * p2 + p3) * (t * t * t));

    /// <summary>Spitze Strähne: von der Wurzel in Richtung <paramref name="to"/>, unten breit, oben dünn.</summary>
    public void Tuft(Vector3 root, Vector3 to, float width, int tile, float flat = 0.6f)
    {
        var mid = Vector3.Lerp(root, to, 0.55f);
        Rod(root, mid, width, width * flat, tile, over: 0.1f);
        Rod(mid, Vector3.Lerp(root, to, 0.82f), width * 0.64f, width * flat * 0.8f, tile);
        Rod(Vector3.Lerp(root, to, 0.82f), to, width * 0.32f, width * flat * 0.6f, tile);
    }

    /// <summary>Einmal links (−1) und einmal rechts (1) von der Mitte x = 8.</summary>
    public static void Pair(System.Action<float> side)
    {
        side(-1);
        side(1);
    }

    /// <summary>Ring in der Ebene XY (Blick von vorn) aus Stücken, von <paramref name="from"/> bis <paramref name="to"/> Grad.</summary>
    public void Ring(Vector3 center, float radius, float thick, float depth, int tile, int pieces = 24, float from = 0, float to = 360, float squash = 1)
    {
        const float Rad = System.MathF.PI / 180;
        Vector3 At(float a) => center + new Vector3(System.MathF.Cos(a * Rad) * radius, System.MathF.Sin(a * Rad) * radius * squash, 0);
        float step = (to - from) / pieces;
        for (int i = 0; i < pieces; i++)
            // abwechselnd ein Haar tiefer, sonst lägen die Stirnseiten der Stücke in einer Ebene
            Rod(At(from + i * step), At(from + (i + 1) * step), thick, depth - (i & 1) * 0.09f, tile, over: thick * 0.12f);
    }

    /// <summary>
    /// Die Teile als Modellquader: erst um <paramref name="scale"/> vergrößert und mit <paramref name="turn"/> gedreht, dann um <paramref name="shift"/>
    /// verschoben. Achsparallele Teile bleiben ungedreht.
    /// </summary>
    public void Boxes(List<ModelBox> into, float scale = 1, Quaternion? turn = null, Vector3 shift = default)
    {
        var q = turn ?? Quaternion.Identity;
        Vector3 Turned(Vector3 v) => Vector3.Transform(v * scale, q);
        foreach (var p in _parts) into.Add(ToBox(Turned(p.At) + shift, Turned(p.X), Turned(p.Y), Turned(p.Z), p.Tile));
    }

    public List<ModelBox> Boxes(float scale = 1, Quaternion? turn = null, Vector3 shift = default)
    {
        var list = new List<ModelBox>(_parts.Count);
        Boxes(list, scale, turn, shift);
        return list;
    }

    /// <summary>Drehung um die Hochachse durch die Blockmitte in die Richtung <paramref name="facing"/> (vorn +Z bei 0).</summary>
    public List<ModelBox> Faced(int facing)
    {
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -(facing & 3) * System.MathF.PI / 2);
        var center = new Vector3(8, 8, 8);
        return Boxes(1, q, center - Vector3.Transform(center, q));
    }

    private static ModelBox ToBox(Vector3 at, Vector3 x, Vector3 y, Vector3 z, int tile)
    {
        float hx = x.Length(), hy = y.Length(), hz = z.Length();
        Vector3 ux = x / hx, uy = y / hy, uz = Vector3.Cross(ux, uy);
        static bool Straight(Vector3 v) => System.MathF.Max(System.MathF.Abs(v.X), System.MathF.Max(System.MathF.Abs(v.Y), System.MathF.Abs(v.Z))) > 0.99995f;
        if (Straight(ux) && Straight(uy))
        {
            var half = Vector3.Abs(ux) * hx + Vector3.Abs(uy) * hy + Vector3.Abs(uz) * hz;
            return new(at.X - half.X, at.Y - half.Y, at.Z - half.Z, at.X + half.X, at.Y + half.Y, at.Z + half.Z, tile);
        }
        const float Degrees = 180 / System.MathF.PI;
        float pitch, yaw = System.MathF.Asin(System.Math.Clamp(-ux.Z, -1, 1)), roll;
        if (System.MathF.Abs(ux.Z) > 0.9999f) (pitch, roll) = (0, System.MathF.Atan2(-uy.X, uy.Y)); // senkrecht zur Blickachse
        else (pitch, roll) = (System.MathF.Atan2(uy.Z, uz.Z), System.MathF.Atan2(ux.Y, ux.X));
        return new(at.X - hx, at.Y - hy, at.Z - hz, at.X + hx, at.Y + hy, at.Z + hz, tile,
            RotX: pitch * Degrees, RotY: yaw * Degrees, RotZ: roll * Degrees, Ox: at.X, Oy: at.Y, Oz: at.Z);
    }
}
