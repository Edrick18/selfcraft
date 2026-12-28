using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Die Fische als Figuren aus Quadern, je Art eigene Gestalt und Zeichnung. Der Ursprung liegt in der Mitte des Fischs, die Nase zeigt nach
/// −Z, die Länge ist die der Art (<see cref="FishDef.Length"/>). Der Körper hat vier Glieder und dazu die Schwanzflosse, die sich beim Schwimmen
/// schlängeln (<see cref="FishMotion"/>): Kopf, Rumpf, Schwanz (<see cref="Joint.Tail"/>), Schwanzstiel (<see cref="Joint.TailTip"/>) und
/// Schwanzflosse (<see cref="Joint.Beard"/>).
/// </summary>
public static partial class FishFigures
{
    /// <summary>Bildpunkte je Block: Fische sind klein, ihre Zeichnung braucht es feiner als die der Tiere.</summary>
    private const int Texels = 64, EyeTexels = 128;

    /// <summary>Stellen der Gelenke am Körper, vom Maul (0) bis zum Ende der Schwanzflosse (1).</summary>
    private const float NeckAt = 0.24f, MiddleAt = 0.4f, TailAt = 0.55f, StalkAt = 0.72f;

    private static readonly Dictionary<FishKind, Figure> Built = [];

    public static Figure Of(FishKind kind)
    {
        lock (Built)
        {
            if (!Built.TryGetValue(kind, out var figure)) Built[kind] = figure = Build(kind);
            return figure;
        }
    }

    private static Figure Build(FishKind kind) => kind switch
    {
        FishKind.Perch => Perch(),
        FishKind.Carp => Carp(),
        FishKind.Pike => Pike(),
        FishKind.Trout => Trout(),
        FishKind.Salmon => Salmon(),
        FishKind.Catfish => Catfish(),
        FishKind.Herring => Herring(),
        FishKind.Cod => Cod(),
        FishKind.CaveFish => CaveFish(),
        FishKind.Roach => Roach(),
        FishKind.Minnow => Minnow(),
        FishKind.Eel => Eel(),
        FishKind.Mackerel => Mackerel(),
        FishKind.Flounder => Flounder(),
        FishKind.Tuna => Tuna(),
        FishKind.Butterflyfish => Butterflyfish(),
        FishKind.Parrotfish => Parrotfish(),
        FishKind.Surgeonfish => Surgeonfish(),
        FishKind.Anemonefish => Anemonefish(),
        _ => Late(kind),
    };

    // ---------------- Baukasten ----------------

    /// <summary>Umriss an einer Stelle des Körpers: Ort vom Maul an, Rücken und Bauch über und unter der Achse, Breite; alles in Fischlängen.</summary>
    private readonly record struct Cut(float At, float Top, float Bottom, float Width);

    /// <summary>Baut an einem Fisch der Länge <paramref name="length"/>; alle Maße in Fischlängen.</summary>
    private sealed partial class Maker(float length, float finAt)
    {
        public readonly FigureBuilder B = new() { Texels = Texels };
        private Cut[] _cuts = [];

        private float L => length;
        private float Z(float at) => (at - 0.5f) * L;

        /// <summary>Wo eine Stelle am Fisch liegt: Fischlängen vom Maul an, Höhe von Bauch (−1) bis Rücken (1).</summary>
        public (float Along, float High) Spot(Vector3 p)
        {
            float at = p.Z / L + 0.5f;
            var (top, bottom, _) = Shape(at);
            float y = p.Y / L;
            return (at, System.Math.Clamp(y > 0 ? y / MathF.Max(top, 0.001f) : y / MathF.Max(bottom, 0.001f), -1, 1));
        }

        /// <summary>Rücken, Bauch und Breite an einer Stelle.</summary>
        public (float Top, float Bottom, float Width) Shape(float at)
        {
            if (at <= _cuts[0].At) return (_cuts[0].Top, _cuts[0].Bottom, _cuts[0].Width);
            for (int i = 0; i + 1 < _cuts.Length; i++)
            {
                var (a, b) = (_cuts[i], _cuts[i + 1]);
                if (at > b.At) continue;
                float t = (at - a.At) / (b.At - a.At);
                return (a.Top + (b.Top - a.Top) * t, a.Bottom + (b.Bottom - a.Bottom) * t, a.Width + (b.Width - a.Width) * t);
            }
            return (_cuts[^1].Top, _cuts[^1].Bottom, _cuts[^1].Width);
        }

        public static Joint JointAt(float at) => at < NeckAt ? Joint.Head : at < TailAt ? Joint.Body : at < StalkAt ? Joint.Tail : Joint.TailTip;

        /// <summary>Gelenke und Körper: Scheiben von Schnitt zu Schnitt, jede aus einem hohen Kern und einem breiten Gürtel, damit der Fisch rund wirkt.</summary>
        public void Body(Cut[] cuts, Paint paint, float jawAt = 0.09f)
        {
            _cuts = cuts;
            B.Pivot(Joint.Body, null, 0, 0, Z(MiddleAt));
            B.Pivot(Joint.Head, Joint.Body, 0, 0, Z(NeckAt));
            B.Pivot(Joint.Jaw, Joint.Head, 0, -Shape(jawAt).Bottom * L * 0.4f, Z(jawAt));
            B.Pivot(Joint.Tail, Joint.Body, 0, 0, Z(TailAt));
            B.Pivot(Joint.TailTip, Joint.Tail, 0, 0, Z(StalkAt));
            B.Pivot(Joint.Beard, Joint.TailTip, 0, 0, Z(finAt));
            var (_, low, wide) = Shape(0.27f);
            FigureBuilder.Both(s => B.Pivot(s < 0 ? Joint.WingLeft : Joint.WingRight, Joint.Body, s * wide * L * 0.46f, -low * L * 0.35f, Z(0.27f)));

            for (int i = 0; i + 1 < cuts.Length; i++)
            {
                var (a, b) = (cuts[i], cuts[i + 1]);
                float mid = (a.At + b.At) / 2, top = (a.Top + b.Top) / 2 * L, bottom = (a.Bottom + b.Bottom) / 2 * L, width = (a.Width + b.Width) / 2 * L;
                // zur dicken Mitte hin ein Stück hinein, damit sich beim Biegen keine Lücke auftut
                float into = 0.035f * L;
                float z0 = Z(a.At) - (mid > MiddleAt ? into : 0), z1 = Z(b.At) + (mid < MiddleAt ? into : 0);
                var joint = JointAt(mid);
                Block(joint, width * 0.33f, top, bottom, z0, z1, paint);
                Block(joint, width * 0.5f, top * 0.62f, bottom * 0.66f, z0 + 0.0035f, z1 - 0.0035f, paint);
            }
        }

        private enum Side { Right, Up, Down, Front }

        /// <summary>Flächen, die schon liegen: wohin sie zeigen, wie weit außen und ihr Umriss in der Ebene.</summary>
        private readonly List<(Side Side, float At, Vector2[] Shape)> _planes = [];

        /// <summary>
        /// Rückt eine neue Fläche um das kleinste Stück nach innen oder außen, bei dem sie keiner anderen, die dorthin zeigt und sich mit ihr
        /// deckt, in derselben Ebene begegnet: Das würde flimmern. Der Fisch ist links und rechts gleich, deshalb zählt für die Seiten nur rechts.
        /// </summary>
        private float Settle(Side side, float at, Vector2[] shape)
        {
            const float Apart = 0.0023f, Step = 0.0002f, Thinnest = 0.001f; // sehr dünne Schwanzstiele dürfen nicht durch die Mitte hindurch
            var near = _planes.Where(p => p.Side == side && MathF.Abs(p.At - at) < 0.03f && Meet(p.Shape, shape)).Select(p => p.At).ToArray();
            float free = at;
            for (int i = 1; i < 200 && (near.Any(n => MathF.Abs(n - free) < Apart) || side == Side.Right && free < Thinnest); i++) free = at + (i / 2 + 1) * ((i & 1) == 0 ? -Step : Step);
            _planes.Add((side, free, shape));
            return free;
        }

        /// <summary>Decken sich zwei Umrisse? Beide sind Rechtecke, beliebig gedreht: Trennt sie keine Richtung ihrer Kanten, dann ja.</summary>
        private static bool Meet(Vector2[] a, Vector2[] b)
        {
            foreach (var shape in new[] { a, b })
                for (int i = 0; i < 2; i++)
                {
                    var axis = Vector2.Normalize(shape[i + 1] - shape[i]);
                    if (a.Max(p => Vector2.Dot(p, axis)) < b.Min(p => Vector2.Dot(p, axis)) + 0.0005f || b.Max(p => Vector2.Dot(p, axis)) < a.Min(p => Vector2.Dot(p, axis)) + 0.0005f) return false;
                }
            return true;
        }

        private static Vector2[] Area(float x0, float x1, float y0, float y1) => [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];

        /// <summary>Quader in der Mitte des Fischs: halbe Breite, Höhe über und Tiefe unter der Achse, von <paramref name="z0"/> bis <paramref name="z1"/>.</summary>
        private void Block(Joint joint, float half, float top, float bottom, float z0, float z1, Paint paint)
        {
            const float Bend = 0.02f; // so weit rutschen die Glieder beim Biegen übereinander
            half = Settle(Side.Right, half, Area(-bottom, top, z0, z1));
            var seen = Area(-half - Bend, half + Bend, z0 - Bend, z1 + Bend);
            top = Settle(Side.Up, top, seen);
            bottom = Settle(Side.Down, bottom, seen);
            z0 = -Settle(Side.Front, -z0, Area(-half, half, -bottom, top));
            B.Box(joint, new(0, (top - bottom) / 2, (z0 + z1) / 2), new(2 * half, top + bottom, z1 - z0), paint);
        }

        /// <summary>Flaches Stück einer Flosse in der Mitte des Fischs, von <paramref name="from"/> nach <paramref name="to"/>.</summary>
        private void Blade(Joint joint, Vector3 from, Vector3 to, float thick, float half, Paint paint)
        {
            Vector2 a = new(from.Y, from.Z), b = new(to.Y, to.Z), d = Vector2.Normalize(b - a), side = new Vector2(-d.Y, d.X) * half;
            thick = 2 * Settle(Side.Right, thick / 2, [a - side, b - side, b + side, a + side]);
            B.Beam(joint, from, to, thick, half, half, paint);
        }

        /// <summary>Flossensaum auf dem Rücken oder unter dem Bauch: gleich lange Stücke mit den Höhen <paramref name="high"/>, nach hinten geneigt.</summary>
        public void Fin(float from, float to, float[] high, Paint paint, bool below = false, float thick = 0.02f, float lean = 0.5f)
        {
            float step = (to - from) / high.Length;
            var rise = Vector3.Normalize(new Vector3(0, below ? -1 : 1, lean)); // alle Stücke gleich geneigt
            for (int i = 0; i < high.Length; i++)
            {
                float at = from + step * (i + 0.5f), h = high[i] * L;
                var (top, bottom, _) = Shape(at);
                float root = (below ? -bottom : top) * L, sign = below ? -1 : 1;
                var foot = new Vector3(0, root - sign * 0.012f, Z(at));
                Blade(JointAt(at), foot, foot + rise * (h + 0.012f), thick, step * L * 0.53f, paint);
            }
        }

        /// <summary>
        /// Schwanzflosse: zwei Lappen, die sich um <paramref name="spread"/> auf und ab spreizen, und dazwischen eine Platte bis
        /// <paramref name="web"/> (Anteil der Länge der Lappen: 1 gerade, 0,3 tief gegabelt).
        /// </summary>
        public void TailFin(float spread, float web, Paint paint, float thick = 0.02f, float lobe = 0.045f)
        {
            var (top, bottom, _) = Shape(finAt);
            var root = new Vector3(0, (top - bottom) / 2 * L, Z(finAt - 0.03f));
            float end = Z(1);
            Blade(Joint.Beard, root with { Y = root.Y + top * L * 0.4f }, new(0, root.Y + spread * L, end), thick + 0.004f, lobe * L, paint);
            Blade(Joint.Beard, root with { Y = root.Y - bottom * L * 0.4f }, new(0, root.Y - spread * L, end), thick + 0.004f, lobe * L, paint);
            float back = Z(finAt) + (end - Z(finAt)) * web, high = (top + bottom + spread * web * 1.1f) * L;
            Block(Joint.Beard, thick / 2, high / 2 + root.Y, high / 2 - root.Y, root.Z, back, paint);
        }

        /// <summary>Brustflossen: beweglich, flach an der Seite, nach hinten und unten gestellt.</summary>
        public void Pectorals(float reach, Paint paint, float wide = 0.05f)
        {
            var (_, bottom, width) = Shape(0.27f);
            FigureBuilder.Both(s =>
            {
                var root = new Vector3(s * width * L * 0.44f, -bottom * L * 0.35f, Z(0.27f));
                var tip = root + new Vector3(s * reach * 0.55f, -reach * 0.35f, reach * 0.8f) * L;
                B.Beam(s < 0 ? Joint.WingLeft : Joint.WingRight, root, tip, wide * L * 1.6f, 0.009f, 0.009f, paint);
            });
        }

        /// <summary>Bauchflossen: ein Paar unter dem Rumpf.</summary>
        public void Pelvics(float at, float reach, Paint paint)
        {
            var (_, bottom, width) = Shape(at);
            FigureBuilder.Both(s =>
            {
                var root = new Vector3(s * width * L * 0.22f, -bottom * L * 0.9f, Z(at));
                B.Beam(JointAt(at), root, root + new Vector3(s * reach * 0.35f, -reach * 0.7f, reach * 0.8f) * L, 0.018f, 0.024f * L + 0.004f, 0.024f * L + 0.004f, paint);
            });
        }

        public void Eyes(float at, float up, float size, Vector3 iris)
        {
            const float Thick = 0.016f;
            float side = Settle(Side.Right, Shape(at).Width * L * 0.48f + Thick / 2, Area(up * L - size / 2, up * L + size / 2, Z(at) - size / 2, Z(at) + size / 2)) - Thick / 2;
            B.Texels = EyeTexels;
            FigureBuilder.Both(s =>
            {
                var c = new Vector3(s * side, up * L, Z(at));
                B.Box(Joint.Head, c, new(Thick, size, size), (p, n) =>
                {
                    float d = new Vector2(p.Y - c.Y, p.Z - c.Z).Length() / size;
                    if (MathF.Abs(n.X) < 0.5f) return iris * 0.5f;
                    var glint = new Vector2(p.Y - c.Y - size * 0.14f, p.Z - c.Z + size * 0.12f);
                    if (glint.Length() < size * 0.1f) return new Vector3(0.95f);
                    return d < 0.3f ? new Vector3(0.04f, 0.05f, 0.06f) : iris * (d > 0.5f ? 0.75f : 1);
                });
            });
            B.Texels = Texels;
        }

        /// <summary>Unterkiefer: ein Keil unter der Schnauze, den das Maulgelenk bewegt.</summary>
        public void Jaw(float from, float to, float width, float high, float drop, Paint paint)
        {
            var (_, bottom, _) = Shape((from + to) / 2);
            float under = (bottom + drop) * L;
            Block(Joint.Jaw, width * L / 2, high * L - under, under, Z(from), Z(to), paint);
        }

        /// <summary>Bartel: ein dünner Faden vom Maul nach hinten unten.</summary>
        public void Barbel(Vector3 root, Vector3 tip, float thick, Paint paint)
        {
            var (a, b) = (root * L + new Vector3(0, 0, -L / 2), tip * L + new Vector3(0, 0, -L / 2));
            var knee = Vector3.Lerp(a, b, 0.5f) + new Vector3(0, -0.12f * (b - a).Length(), 0);
            B.Chain(Joint.Head, [a, knee, b], [thick, thick * 0.75f], paint);
        }

        /// <summary>
        /// Plattfisch: Flossensaum rings um die Scheibe, liegende Schwanzflosse und beide Augen oben. Nachbarn liegen verschieden hoch, sonst teilten sie
        /// sich eine Ebene.
        /// </summary>
        public void FlatFins(float from, float to, int count, float reach, Paint paint)
        {
            float step = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                float at = from + step * (i + 0.5f), width = Shape(at).Width * L * 0.46f, y = (i % 3 - 1) * 0.003f;
                float far = reach * L * MathF.Sin((i + 0.8f) / (count + 0.6f) * MathF.PI);
                FigureBuilder.Both(s => B.Beam(JointAt(at), new(s * width, y, Z(at)), new(s * (width + far), y, Z(at) + far * 0.4f), step * L * 1.05f, 0.004f, 0.004f, paint));
            }
            float root = Z(finAt - 0.02f), end = Z(1);
            B.Box(Joint.Beard, new(0, 0.001f, (root + end) / 2), new(0.13f * L, 0.011f, end - root), paint);
            FigureBuilder.Both(s => B.Beam(Joint.Beard, new(s * 0.03f * L, -0.0025f, root + 0.01f), new(s * 0.12f * L, -0.0025f, end - 0.02f * L), 0.075f * L, 0.004f, 0.004f, paint));
        }

        /// <summary>Augen auf der Oberseite, eng beieinander auf kleinen Höckern.</summary>
        public void EyesOnTop(float at, float apart, float size, Vector3 iris, Vector3 skin)
        {
            float top = Shape(at).Top * L;
            B.Texels = EyeTexels;
            FigureBuilder.Both(s =>
            {
                var c = new Vector3(s * apart * L, top + size * 0.1f, Z(at));
                B.Box(Joint.Head, c, new(size, size * 0.7f, size), (p, n) =>
                {
                    float d = new Vector2(p.X - c.X, p.Z - c.Z).Length() / size;
                    if (n.Y < 0.5f) return skin;
                    return d < 0.24f ? new Vector3(0.04f, 0.05f, 0.06f) : d < 0.46f ? iris : skin;
                });
            });
            B.Texels = Texels;
        }

        public Figure Done() => B.Build(new Gait(GaitKind.Walker) { LegLength = 1 });
    }

    /// <summary>Rücken dunkel, Bauch hell, dazwischen die Flanke; mit leisem Rauschen, damit die Übergänge nicht wie gezogen aussehen.</summary>
    private static Vector3 Countershade(Vector3 back, Vector3 flank, Vector3 belly, float high, Vector3 p, float from = 0.15f, float to = 0.75f, float low = -0.35f)
    {
        float h = high + (Coat.Noise(p, 40) - 0.5f) * 0.25f;
        var c = Coat.Mix(flank, back, Coat.Step(from, to, h));
        return Coat.Mix(c, belly, Coat.Step(low, low - 0.4f, h));
    }

    /// <summary>
    /// Schuppen: versetzte Reihen, jede mit dunklem Rand nach hinten und hellem Fleck. <paramref name="size"/> in Blöcken.
    /// </summary>
    private static Vector3 Scales(Vector3 color, Vector3 p, float size, float strength)
    {
        float row = MathF.Floor(p.Y / size);
        float z = p.Z / size + (((int)row & 1) == 0 ? 0 : 0.5f), y = p.Y / size - row;
        float cell = z - MathF.Floor(z), edge = MathF.Abs(y - 0.5f) * 0.5f + cell;
        float tone = edge > 0.8f ? -1 : edge < 0.45f ? 0.55f : 0;
        float own = Coat.Hash((int)MathF.Floor(z), (int)row, 3) - 0.5f;
        return color * (1 + strength * (tone * 0.3f + own * 0.25f));
    }

    /// <summary>Flossenhaut mit Strahlen; beide Töne liegen nahe beieinander, sonst wirken die schrägen Flossen gezackt.</summary>
    private static Paint Rays(Vector3 color, Vector3 ray, float every = 0.034f) => (p, _) =>
    {
        float t = p.Z / every - MathF.Floor(p.Z / every);
        return Coat.Mix(color, ray, t < 0.45f ? 0.72f : 0.26f) * (0.94f + 0.12f * Coat.Noise(p, 60));
    };

    /// <summary>Runder Fleck 1 bis 0 um die Mitte einer Rasterzelle; Zellen je Block <paramref name="scale"/>, belegt mit dem Anteil <paramref name="share"/>.</summary>
    private static float Spots(Vector3 p, float scale, float share, float radius, int seed = 0)
    {
        float z = p.Z * scale, y = p.Y * scale;
        int cz = (int)MathF.Floor(z), cy = (int)MathF.Floor(y);
        int side = p.X < 0 ? 1 : 0;
        if (Coat.Hash(cz, cy, seed + side * 31) > share) return 0;
        float dz = z - cz - (0.35f + 0.3f * Coat.Hash(cz, cy, seed + 7)), dy = y - cy - (0.35f + 0.3f * Coat.Hash(cz, cy, seed + 11));
        return MathF.Sqrt(dz * dz + dy * dy) < radius ? 1 : 0;
    }

    /// <summary>Dunkler Bogen des Kiemendeckels und die helle Seitenlinie.</summary>
    private static Vector3 Gill(Vector3 c, float along, float high, float at = 0.225f, float dark = 0.7f)
    {
        float arc = at + 0.03f * (1 - high * high);
        return high < 0.6f && MathF.Abs(along - arc) < 0.012f ? c * dark : c;
    }

    // ---------------- Arten ----------------

    /// <summary>Barsch: hoher Rücken hinter dem Kopf, dunkle Querbinden, stachlige Rückenflosse, rote Flossen unten.</summary>
    private static Figure Perch()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Perch).Length, 0.8f);
        var (back, flank, belly, bar) = (Coat.Rgb(0x4C5A2B), Coat.Rgb(0x9BA24B), Coat.Rgb(0xE9E3C4), Coat.Rgb(0x2E3820));
        m.Body(
        [
            new(0, 0.03f, 0.035f, 0.06f), new(0.07f, 0.07f, 0.075f, 0.11f), new(0.15f, 0.115f, 0.115f, 0.15f), new(0.24f, 0.165f, 0.14f, 0.17f),
            new(0.36f, 0.185f, 0.155f, 0.175f), new(0.5f, 0.165f, 0.14f, 0.155f), new(0.62f, 0.12f, 0.105f, 0.115f), new(0.73f, 0.075f, 0.07f, 0.075f), new(0.82f, 0.055f, 0.055f, 0.05f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p);
            // sieben Binden, abwechselnd lang und kurz, sie laufen zum Bauch hin aus
            float wave = (a - 0.24f) / 0.088f, near = MathF.Abs(wave - MathF.Round(wave));
            if (a > 0.21f && a < 0.8f && near < 0.24f && h > (((int)MathF.Round(wave) & 1) == 0 ? -0.6f : -0.25f)) c = Coat.Mix(c, bar, 0.8f);
            c = Gill(c, a, h);
            return Scales(c, p, 0.02f, 0.45f);
        });
        var spiny = Rays(Coat.Rgb(0x6E7347), Coat.Rgb(0x474C31), 0.03f);
        var red = Rays(Coat.Rgb(0xD5522C), Coat.Rgb(0xA8371D), 0.03f);
        m.Fin(0.29f, 0.55f, [0.07f, 0.125f, 0.135f, 0.115f, 0.08f], (p, n) => m.Spot(p).Along > 0.5f ? bar : spiny(p, n), thick: 0.018f, lean: 0.35f);
        m.Fin(0.57f, 0.7f, [0.095f, 0.075f], Rays(Coat.Rgb(0x8C9150), Coat.Rgb(0x666B3C)), thick: 0.018f);
        m.Fin(0.58f, 0.7f, [0.09f, 0.07f], red, below: true, thick: 0.018f);
        m.Pelvics(0.32f, 0.12f, red);
        m.Pectorals(0.13f, Rays(Coat.Rgb(0xD9A04C), Coat.Rgb(0xB5762F)));
        m.TailFin(0.1f, 0.75f, red, thick: 0.018f);
        m.Jaw(0.0f, 0.12f, 0.07f, 0.03f, 0.005f, (p, _) => Coat.Grain(belly, p));
        m.Eyes(0.11f, 0.035f, 0.03f, Coat.Rgb(0xD9A53A));
        return m.Done();
    }

    /// <summary>Karpfen: hochrückig und schwer, große goldbraune Schuppen, lange Rückenflosse, kurze Barteln am kleinen Maul.</summary>
    private static Figure Carp()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Carp).Length, 0.8f);
        var (back, flank, belly) = (Coat.Rgb(0x57462A), Coat.Rgb(0xA47C38), Coat.Rgb(0xDDC07A));
        m.Body(
        [
            new(0, 0.02f, 0.045f, 0.07f), new(0.06f, 0.06f, 0.08f, 0.115f), new(0.14f, 0.115f, 0.115f, 0.165f), new(0.23f, 0.175f, 0.14f, 0.195f),
            new(0.36f, 0.215f, 0.165f, 0.21f), new(0.5f, 0.19f, 0.155f, 0.19f), new(0.62f, 0.135f, 0.115f, 0.14f), new(0.73f, 0.085f, 0.08f, 0.09f), new(0.82f, 0.065f, 0.065f, 0.055f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, low: -0.45f);
            if (a < 0.24f) return Gill(Coat.Grain(Coat.Mix(c, back, 0.2f), p, 0.08f), a, h, dark: 0.62f);
            return Scales(c, p, 0.05f, 1.25f);
        });
        var fin = Rays(Coat.Rgb(0x6D5631), Coat.Rgb(0x4C3B22), 0.036f);
        var warm = Rays(Coat.Rgb(0xA8622F), Coat.Rgb(0x7E4522), 0.036f);
        m.Fin(0.32f, 0.68f, [0.12f, 0.105f, 0.085f, 0.075f, 0.07f, 0.06f], fin, lean: 0.4f);
        m.Fin(0.62f, 0.72f, [0.1f, 0.07f], warm, below: true);
        m.Pelvics(0.42f, 0.12f, warm);
        m.Pectorals(0.14f, warm);
        m.TailFin(0.13f, 0.5f, (p, n) => p.Y < 0 ? warm(p, n) : fin(p, n), lobe: 0.05f);
        m.Jaw(0.0f, 0.09f, 0.07f, 0.03f, 0.0f, (p, _) => Coat.Grain(belly, p));
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.04f, -0.05f, 0.03f), new(s * 0.07f, -0.115f, 0.075f), 0.012f, (p, _) => back);
            m.Barbel(new(s * 0.032f, -0.03f, 0.01f), new(s * 0.05f, -0.075f, 0.02f), 0.01f, (p, _) => back);
        });
        m.Eyes(0.115f, 0.04f, 0.036f, Coat.Rgb(0xC48A2E));
        return m.Done();
    }

    /// <summary>Hecht: lang wie ein Pfeil, spitzes flaches Entenmaul, Rücken- und Afterflosse weit hinten, helle Flecken auf Grün.</summary>
    private static Figure Pike()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Pike).Length, 0.85f);
        var (back, flank, belly, light) = (Coat.Rgb(0x3E4A24), Coat.Rgb(0x6B7A35), Coat.Rgb(0xE4DDB4), Coat.Rgb(0xC9CC82));
        m.Body(
        [
            new(0, 0.012f, 0.014f, 0.055f), new(0.05f, 0.02f, 0.02f, 0.07f), new(0.12f, 0.035f, 0.032f, 0.08f), new(0.18f, 0.058f, 0.05f, 0.098f), new(0.27f, 0.075f, 0.066f, 0.11f),
            new(0.42f, 0.082f, 0.074f, 0.115f), new(0.58f, 0.078f, 0.07f, 0.105f), new(0.7f, 0.06f, 0.054f, 0.08f), new(0.79f, 0.04f, 0.036f, 0.05f), new(0.87f, 0.036f, 0.034f, 0.036f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.2f, 0.8f, -0.5f);
            if (a > 0.24f && h is > -0.55f and < 0.75f) c = Coat.Mix(c, light, 0.75f * Spots(p with { Y = p.Y * 1.5f }, 19, 0.7f, 0.3f));
            if (a < 0.2f && h is > -0.3f and < 0.2f) c = Coat.Mix(c, light, 0.35f); // heller Streif an der Wange
            c = Gill(c, a, h);
            return Coat.Grain(c, p, 0.07f);
        }, jawAt: 0.17f);
        var fin = Rays(Coat.Rgb(0x9A6B36), Coat.Rgb(0x5B4524), 0.04f);
        m.Fin(0.67f, 0.8f, [0.075f, 0.09f, 0.07f], fin);
        m.Fin(0.69f, 0.81f, [0.07f, 0.08f, 0.06f], fin, below: true);
        m.Pelvics(0.5f, 0.08f, fin);
        m.Pectorals(0.085f, fin, 0.035f);
        m.TailFin(0.1f, 0.45f, fin, lobe: 0.032f);
        m.Jaw(-0.012f, 0.17f, 0.062f, 0.018f, 0.012f, (p, _) => Coat.Grain(Coat.Mix(belly, flank, 0.3f), p));
        // Zähne blitzen am Rand des Unterkiefers
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 4; i++)
                m.B.Box(Joint.Jaw, new(s * 0.021f, -0.012f, (-0.49f + i * 0.026f) * 0.85f), new(0.006f, 0.014f, 0.007f), (_, _) => Coat.Rgb(0xF0EBDD));
        });
        m.Eyes(0.155f, 0.036f, 0.036f, Coat.Rgb(0xE0B63C));
        return m.Done();
    }

    /// <summary>Forelle: schlank und kräftig, goldbraun mit schwarzen und roten Tupfen, kleine Fettflosse, fast gerade Schwanzflosse.</summary>
    private static Figure Trout()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Trout).Length, 0.82f);
        var (back, flank, belly) = (Coat.Rgb(0x5E5A30), Coat.Rgb(0xB79F5C), Coat.Rgb(0xEEE3C2));
        var (black, red) = (Coat.Rgb(0x2B2519), Coat.Rgb(0xC2402A));
        m.Body(
        [
            new(0, 0.03f, 0.03f, 0.055f), new(0.06f, 0.058f, 0.055f, 0.09f), new(0.14f, 0.085f, 0.08f, 0.115f), new(0.24f, 0.105f, 0.1f, 0.13f),
            new(0.38f, 0.115f, 0.112f, 0.135f), new(0.52f, 0.105f, 0.102f, 0.12f), new(0.64f, 0.08f, 0.08f, 0.09f), new(0.74f, 0.058f, 0.058f, 0.06f), new(0.84f, 0.05f, 0.05f, 0.042f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, low: -0.4f);
            if (h > 0.05f) c = Coat.Mix(c, black, 0.85f * Spots(p, 30, 0.55f, 0.3f));
            else if (a > 0.24f && h > -0.5f && Spots(p, 21, 0.5f, 0.42f, 5) > 0) c = Spots(p, 21, 0.5f, 0.26f, 5) > 0 ? red : Coat.Mix(c, belly, 0.7f); // rot mit hellem Hof
            return Gill(Coat.Grain(c, p, 0.06f), a, h);
        });
        var fin = Rays(Coat.Rgb(0x8E7A44), Coat.Rgb(0x655731), 0.034f);
        var warm = Rays(Coat.Rgb(0xC98A4B), Coat.Rgb(0x9C6434), 0.034f);
        m.Fin(0.42f, 0.55f, [0.1f, 0.085f, 0.055f], (p, n) => Spots(p, 34, 0.5f, 0.3f, 2) > 0 ? black : fin(p, n), thick: 0.018f);
        m.Fin(0.71f, 0.76f, [0.045f], (_, _) => red, thick: 0.018f, lean: 1);
        m.Fin(0.64f, 0.73f, [0.085f, 0.06f], warm, below: true, thick: 0.018f);
        m.Pelvics(0.5f, 0.1f, warm);
        m.Pectorals(0.12f, warm);
        m.TailFin(0.11f, 0.85f, fin, thick: 0.018f, lobe: 0.04f);
        m.Jaw(0.0f, 0.13f, 0.06f, 0.024f, 0.006f, (p, _) => Coat.Grain(Coat.Mix(belly, flank, 0.4f), p));
        m.Eyes(0.1f, 0.024f, 0.03f, Coat.Rgb(0xCFA24A));
        return m.Done();
    }

    /// <summary>Lachs: groß, silbern mit stahlblauem Rücken, wenige schwarze Kreuzchen, der Unterkiefer hakt sich nach oben.</summary>
    private static Figure Salmon()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Salmon).Length, 0.83f);
        var (back, flank, belly, black) = (Coat.Rgb(0x3E5464), Coat.Rgb(0xB9C4C9), Coat.Rgb(0xEEF0EE), Coat.Rgb(0x1E2A31));
        m.Body(
        [
            new(0, 0.022f, 0.022f, 0.045f), new(0.05f, 0.045f, 0.045f, 0.075f), new(0.13f, 0.075f, 0.072f, 0.105f), new(0.22f, 0.098f, 0.095f, 0.128f), new(0.36f, 0.115f, 0.115f, 0.138f),
            new(0.5f, 0.108f, 0.108f, 0.126f), new(0.62f, 0.082f, 0.084f, 0.096f), new(0.73f, 0.055f, 0.056f, 0.062f), new(0.85f, 0.044f, 0.044f, 0.04f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.3f, 0.65f, -0.35f);
            if (h > 0.2f) c = Coat.Mix(c, black, 0.8f * Spots(p, 22, 0.35f, 0.24f));
            if (MathF.Abs(h - 0.05f) < 0.05f && a > 0.24f) c *= 0.9f;
            return Gill(a < 0.22f ? Coat.Grain(c, p, 0.05f) : Scales(c, p, 0.028f, 0.5f), a, h, dark: 0.74f);
        });
        var fin = Rays(Coat.Rgb(0x6F808A), Coat.Rgb(0x4B5D69), 0.036f);
        m.Fin(0.4f, 0.52f, [0.1f, 0.08f, 0.05f], fin);
        m.Fin(0.71f, 0.76f, [0.04f], (_, _) => back, lean: 1);
        m.Fin(0.64f, 0.73f, [0.075f, 0.055f], Rays(Coat.Rgb(0xC7D0D3), Coat.Rgb(0x98A5AB)), below: true);
        m.Pelvics(0.5f, 0.085f, Rays(Coat.Rgb(0xC7D0D3), Coat.Rgb(0x98A5AB)));
        m.Pectorals(0.11f, fin, 0.04f);
        m.TailFin(0.125f, 0.6f, fin, lobe: 0.036f);
        m.Jaw(-0.008f, 0.12f, 0.05f, 0.022f, 0.01f, (p, _) => Coat.Grain(belly, p));
        m.B.Box(Joint.Jaw, new(0, -0.012f, -0.402f), new(0.02f, 0.026f, 0.016f), (p, _) => Coat.Grain(Coat.Mix(belly, flank, 0.5f), p), pitch: 0.3f); // Haken
        m.Eyes(0.1f, 0.022f, 0.036f, Coat.Rgb(0xD8C27A));
        return m.Done();
    }

    /// <summary>Wels: breiter flacher Kopf mit zwei langen und vier kurzen Barteln, nackte marmorierte Haut, Flossensaum bis zum Schwanz.</summary>
    private static Figure Catfish()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Catfish).Length, 0.88f);
        var (dark, mid, belly) = (Coat.Rgb(0x33372C), Coat.Rgb(0x5D5E47), Coat.Rgb(0xBDB49C));
        m.Body(
        [
            new(0, 0.026f, 0.034f, 0.15f), new(0.05f, 0.046f, 0.05f, 0.205f), new(0.13f, 0.066f, 0.066f, 0.225f), new(0.23f, 0.082f, 0.086f, 0.2f), new(0.35f, 0.084f, 0.092f, 0.165f),
            new(0.47f, 0.076f, 0.072f, 0.125f), new(0.6f, 0.066f, 0.058f, 0.09f), new(0.74f, 0.052f, 0.044f, 0.06f), new(0.9f, 0.034f, 0.03f, 0.034f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            float marble = Coat.Noise(p, 11, 2) * 0.6f + Coat.Noise(p, 26, 4) * 0.4f;
            var c = Coat.Mix(dark, mid, Coat.Step(0.42f, 0.6f, marble));
            c = Coat.Mix(c, dark, Coat.Step(0.4f, 0.95f, h) * 0.5f);
            c = Coat.Mix(c, belly, Coat.Step(-0.45f, -0.75f, h + (marble - 0.5f) * 0.5f) * (a < 0.5f ? 1 : 0.4f));
            return Coat.Grain(c, p, 0.05f);
        }, jawAt: 0.08f);
        var fin = Rays(Coat.Rgb(0x4A4A3A), Coat.Rgb(0x34352A), 0.05f);
        m.Fin(0.3f, 0.35f, [0.05f], fin, lean: 0.8f);
        m.Fin(0.46f, 0.88f, [0.045f, 0.052f, 0.052f, 0.05f, 0.048f, 0.044f, 0.036f], fin, below: true, lean: 0.4f); // Saum bis zum Schwanz
        m.Pelvics(0.42f, 0.055f, fin);
        m.Pectorals(0.1f, fin, 0.05f);
        m.TailFin(0.045f, 0.95f, fin, lobe: 0.03f);
        m.Jaw(-0.006f, 0.1f, 0.165f, 0.026f, 0.012f, (p, _) => Coat.Grain(Coat.Mix(belly, mid, 0.25f), p));
        var skin = (Paint)((p, _) => Coat.Grain(dark, p));
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.075f, 0.012f, 0.012f), new(s * 0.2f, -0.05f, 0.27f), 0.018f, skin);
            m.Barbel(new(s * 0.045f, -0.045f, 0.03f), new(s * 0.06f, -0.12f, 0.1f), 0.013f, (p, _) => belly * 0.8f);
            m.Barbel(new(s * 0.02f, -0.045f, 0.02f), new(s * 0.024f, -0.105f, 0.065f), 0.013f, (p, _) => belly * 0.8f);
        });
        m.Eyes(0.075f, 0.036f, 0.026f, Coat.Rgb(0xB99B4A));
        return m.Done();
    }

    /// <summary>Hering: schmal und silbern, blaugrüner Rücken, tief gegabelter Schwanz.</summary>
    private static Figure Herring()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Herring).Length, 0.8f);
        var (back, flank, belly) = (Coat.Rgb(0x2C5668), Coat.Rgb(0xC9D4D8), Coat.Rgb(0xF2F5F4));
        m.Body(
        [
            new(0, 0.02f, 0.03f, 0.045f), new(0.06f, 0.048f, 0.055f, 0.075f), new(0.15f, 0.075f, 0.085f, 0.095f), new(0.26f, 0.092f, 0.11f, 0.105f),
            new(0.42f, 0.096f, 0.12f, 0.105f), new(0.56f, 0.082f, 0.098f, 0.09f), new(0.69f, 0.055f, 0.062f, 0.065f), new(0.82f, 0.038f, 0.04f, 0.045f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.35f, 0.6f, -0.4f);
            if (h is > 0.18f and < 0.38f) c = Coat.Mix(c, Coat.Rgb(0x8FC0C4), 0.6f); // grünlicher Schimmer unter dem Rücken
            return Gill(Scales(c, p, 0.02f, a < 0.2f ? 0.1f : 0.6f), a, h, dark: 0.72f);
        });
        var fin = Rays(Coat.Rgb(0x8CA3AB), Coat.Rgb(0x68828C), 0.03f);
        m.Fin(0.42f, 0.54f, [0.095f, 0.065f], fin, thick: 0.017f);
        m.Fin(0.62f, 0.72f, [0.045f, 0.035f], fin, below: true, thick: 0.017f);
        m.Pelvics(0.5f, 0.07f, fin);
        m.Pectorals(0.1f, fin);
        m.TailFin(0.13f, 0.3f, fin, thick: 0.017f, lobe: 0.036f);
        m.Jaw(-0.01f, 0.1f, 0.045f, 0.028f, 0.0f, (p, _) => Coat.Grain(flank, p));
        m.Eyes(0.085f, 0.014f, 0.024f, Coat.Rgb(0xC2C7B4));
        return m.Done();
    }

    /// <summary>Kabeljau: dicker Kopf mit Überbiss und Bartfaden, drei Rückenflossen, helle geschwungene Seitenlinie, gesprenkelt.</summary>
    private static Figure Cod()
    {
        var m = new Maker((float)Fishes.Get(FishKind.Cod).Length, 0.84f);
        var (back, flank, belly) = (Coat.Rgb(0x6B5C38), Coat.Rgb(0xA3925F), Coat.Rgb(0xEAE4D2));
        var (speck, line) = (Coat.Rgb(0x55462A), Coat.Rgb(0xE8E0C4));
        m.Body(
        [
            new(0, 0.03f, 0.03f, 0.08f), new(0.05f, 0.058f, 0.05f, 0.12f), new(0.13f, 0.085f, 0.085f, 0.155f), new(0.23f, 0.11f, 0.118f, 0.17f),
            new(0.35f, 0.115f, 0.125f, 0.165f), new(0.48f, 0.098f, 0.1f, 0.135f), new(0.6f, 0.072f, 0.07f, 0.095f), new(0.72f, 0.046f, 0.044f, 0.058f), new(0.86f, 0.034f, 0.034f, 0.038f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.2f, 0.85f, -0.3f);
            if (h > -0.35f) c = Coat.Mix(c, speck, 0.7f * Spots(p, 34, 0.5f, 0.34f));
            // die Seitenlinie steigt über der Brustflosse im Bogen an
            float at = 0.12f + 0.3f * Coat.Step(0.55f, 0.35f, a);
            if (a > 0.22f && MathF.Abs(h - at) < 0.09f) c = line;
            return Gill(Coat.Grain(c, p, 0.06f), a, h);
        });
        var fin = Rays(Coat.Rgb(0x8A7A4F), Coat.Rgb(0x645735), 0.036f);
        m.Fin(0.27f, 0.39f, [0.09f, 0.08f, 0.05f], fin);
        m.Fin(0.43f, 0.58f, [0.075f, 0.07f, 0.045f], fin);
        m.Fin(0.62f, 0.74f, [0.06f, 0.05f, 0.035f], fin);
        m.Fin(0.46f, 0.59f, [0.07f, 0.06f, 0.04f], fin, below: true);
        m.Fin(0.63f, 0.74f, [0.05f, 0.045f, 0.03f], fin, below: true);
        m.Pelvics(0.22f, 0.075f, fin);
        m.Pectorals(0.1f, fin, 0.045f);
        m.TailFin(0.09f, 0.92f, fin, lobe: 0.036f);
        m.Jaw(0.012f, 0.13f, 0.095f, 0.026f, 0.01f, (p, _) => Coat.Grain(belly, p));
        m.Barbel(new(0, -0.052f, 0.035f), new(0, -0.115f, 0.06f), 0.012f, (p, _) => flank);
        m.Eyes(0.1f, 0.036f, 0.042f, Coat.Rgb(0xD6C58A));
        return m.Done();
    }

    /// <summary>Höhlenfisch: blassrosa, ohne Augen, rötliche Kiemen und ein dunkler Schimmer der Eingeweide.</summary>
    private static Figure CaveFish()
    {
        var m = new Maker((float)Fishes.Get(FishKind.CaveFish).Length, 0.78f);
        var (skin, pink, white) = (Coat.Rgb(0xE6C9BD), Coat.Rgb(0xD99B8C), Coat.Rgb(0xF4E8DF));
        m.Body(
        [
            new(0, 0.05f, 0.05f, 0.12f), new(0.08f, 0.085f, 0.08f, 0.165f), new(0.18f, 0.11f, 0.105f, 0.18f), new(0.3f, 0.115f, 0.12f, 0.17f),
            new(0.45f, 0.1f, 0.1f, 0.135f), new(0.58f, 0.078f, 0.078f, 0.105f), new(0.7f, 0.062f, 0.062f, 0.08f), new(0.8f, 0.052f, 0.052f, 0.058f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Coat.Mix(skin, white, Coat.Step(-0.1f, -0.7f, h));
            c = Coat.Mix(c, pink, Coat.Step(0.5f, 0.9f, h) * 0.5f);
            if (a is > 0.17f and < 0.25f && h is > -0.7f and < 0.35f) c = Coat.Mix(c, Coat.Rgb(0xC25A50), 0.6f); // durchscheinende Kiemen
            if (a is > 0.29f and < 0.42f && h is > -0.75f and < -0.1f) c = Coat.Mix(c, Coat.Rgb(0x9C6E72), 0.35f);
            return Coat.Grain(c, p, 0.04f);
        });
        var fin = Rays(Coat.Rgb(0xF0D9CF), Coat.Rgb(0xDDB3A5), 0.034f);
        m.Fin(0.42f, 0.6f, [0.08f, 0.085f, 0.06f], fin, thick: 0.017f);
        m.Fin(0.5f, 0.66f, [0.07f, 0.065f, 0.045f], fin, below: true, thick: 0.017f);
        m.Pectorals(0.17f, fin);
        m.TailFin(0.085f, 0.95f, fin, thick: 0.017f, lobe: 0.05f);
        m.Jaw(0.0f, 0.11f, 0.11f, 0.03f, 0.004f, (p, _) => Coat.Grain(white, p));
        return m.Done();
    }
}
