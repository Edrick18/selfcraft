using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was an einer Seite einer Zelle der Bahn anschließt: nichts (die Bahn endet, der Riemen läuft dort um die Trommel), ein waagerechtes Stück,
/// oder eine Schräge, die dort hinauf (<see cref="Up"/>) oder hinab (<see cref="Down"/>) weiterläuft bzw. von dort her kommt.
/// </summary>
public enum Tie : byte { None, Flat, Up, Down }

/// <summary>Ein gerades Stück oder eine Facette des Riemenrands (Pixel, Mitte der Zelle = Nullpunkt, s in Laufrichtung, h nach oben).</summary>
public readonly record struct BandSeg(double S0, double H0, double S1, double H1, bool Arc)
{
    public double Length => System.Math.Sqrt((S1 - S0) * (S1 - S0) + (H1 - H0) * (H1 - H0));
}

/// <summary>
/// Ein Bogen des Riemens (Pixel im Rahmen der Zelle, Mitte = Nullpunkt, s in Laufrichtung, h nach oben): um die Trommel (Mittelpunkt in der Wellenmitte, die Außenseite des Riemens außen)
/// oder in einer Ausrundung (Mittelpunkt über dem Riemen). <see cref="From"/> ist der Winkel des Anfangs am Kreis (Grad, von der Richtung der Laufrichtung zur Höhe gemessen), <see cref="Sweep"/>
/// der Weg des Riemens am Kreis in Laufrichtung: negativ im Uhrzeigersinn (um die Trommel), positiv gegen den Uhrzeigersinn (in der Ausrundung).
/// </summary>
public readonly record struct BandArc(double Cs, double Ch, double Radius, double From, double Sweep, bool Fillet);

/// <summary>
/// Die Fläche einer Zelle der Bahn, von der Seite gesehen: ein Linienzug (Pixel im Rahmen des Blocks, s von hinten nach vorn, h über der Unterkante)
/// bis zur Oberfläche des Riemens. Kollision, Spieler und Gegenstände richten sich nach ihm; dieselbe Kurve zeichnen die Modelle.
/// </summary>
public sealed class BandProfile
{
    private readonly double[] _s;
    private readonly double[] _h;

    internal BandProfile(IReadOnlyList<BandSeg> top)
    {
        var s = new List<double> { top[0].S0 + BandPath.Half };
        var h = new List<double> { top[0].H0 + BandPath.Half };
        foreach (var seg in top)
        {
            s.Add(seg.S1 + BandPath.Half);
            h.Add(seg.H1 + BandPath.Half);
        }
        _s = [.. s];
        _h = [.. h];
        Top = h.Max();
        IsFlat = _s[0] <= 1e-9 && _s[^1] >= BandPath.Cell - 1e-9 && h.All(v => System.Math.Abs(v - h[0]) < 1e-9);
    }

    /// <summary>Wo der Riemen in der Zelle beginnt und endet (Pixel von hinten).</summary>
    public double First => _s[0];

    public double Last => _s[^1];

    /// <summary>Höchste Stelle der Oberfläche (Pixel über der Unterkante der Zelle; mehr als 16 heißt: sie reicht in den Block darüber).</summary>
    public double Top { get; }

    /// <summary>Waagerecht über die ganze Zelle (ein Band oder eine Rolle zwischen zwei waagerechten Stücken).</summary>
    public bool IsFlat { get; }

    private int SegmentAt(double s)
    {
        int k = 0;
        while (k < _s.Length - 2 && s > _s[k + 1]) k++;
        return k;
    }

    /// <summary>Höhe der Oberfläche an der Stelle <paramref name="s"/> (Pixel von hinten), oder null außerhalb des Riemens.</summary>
    public double? HeightAt(double s)
    {
        if (s < _s[0] - 1e-9 || s > _s[^1] + 1e-9) return null;
        int k = SegmentAt(s);
        double d = _s[k + 1] - _s[k];
        return d < 1e-9 ? _h[k + 1] : _h[k] + (_h[k + 1] - _h[k]) * System.Math.Clamp((s - _s[k]) / d, 0, 1);
    }

    /// <summary>Höchste Höhe der Oberfläche zwischen <paramref name="s0"/> und <paramref name="s1"/> (Pixel von hinten), oder null, wenn dort kein Riemen ist.</summary>
    public double? MaxOver(double s0, double s1)
    {
        double lo = System.Math.Max(s0, _s[0]), hi = System.Math.Min(s1, _s[^1]);
        if (lo > hi + 1e-9) return null;
        double best = HeightAt(System.Math.Clamp(lo, _s[0], _s[^1]))!.Value;
        best = System.Math.Max(best, HeightAt(System.Math.Clamp(hi, _s[0], _s[^1]))!.Value);
        for (int k = 0; k < _s.Length; k++)
            if (_s[k] > lo && _s[k] < hi) best = System.Math.Max(best, _h[k]);
        return best;
    }

    /// <summary>Steigung der Oberfläche an dieser Stelle (Höhe je Weg in Laufrichtung; 1 = 45° hinauf, −1 = hinab).</summary>
    public double GradeAt(double s)
    {
        int k = SegmentAt(System.Math.Clamp(s, _s[0], _s[^1]));
        double d = _s[k + 1] - _s[k];
        return d < 1e-9 ? 0 : (_h[k + 1] - _h[k]) / d;
    }
}

/// <summary>
/// Die Form einer Zelle der Bahn (Stufe 3): Der Riemen ist eine Schlaufe um die Wellen der Rollen. Die Mitten aller Rollen und Schrägzellen liegen auf
/// dem Weg der Bahn (Wellenhöhe, Mitte jedes Blocks); der Riemen läuft in <see cref="R"/> Pixel Abstand daran entlang, oben und unten, und um eine Rolle
/// herum, wo die Bahn dort endet (ein Halbkreis) oder knickt (oben ein Bogen um die Trommel, wenn der Weg dort abwärts knickt; oben eine Ausrundung im Tal, wenn er
/// aufwärts knickt: dann bleibt der Bogen unten). Die Gerade der Schräge berührt die Trommel deshalb tangential, ohne Lücke und ohne Überstand.
/// Hier steht die Geometrie; die Modelle (<c>Models.Band.cs</c>) zeichnen sie, Belt rechnet die Kollision damit.
/// </summary>
public static class BandPath
{
    /// <summary>Halbmesser des Riemens um die Trommel (Pixel bis zur Außenfläche; so hoch über der Wellenmitte liegt die Oberfläche eines flachen Stücks).</summary>
    public const double R = Belt.SurfacePx - 8;

    /// <summary>Dicke der äußeren Lage des Riemens und der inneren (Pixel), Halbbreiten beider.</summary>
    public const double Thick = 2.5, InnerThick = 1.0, HalfOuter = 7, HalfInner = 5;

    public const double Cell = 16, Half = 8;

    /// <summary>Halbe Zelle entlang einer 45°-Geraden (8 · √2): so weit reicht der Riemen einer Schräge von der Mitte ihrer Zelle zu jeder Seite.</summary>
    public static readonly double HalfSlab = 8 * System.Math.Sqrt(2);

    /// <summary>Schrittweite der Facetten um die Trommel (Grad): sechzehneckig, die Berührpunkte der 45°-Geraden liegen auf Ecken.</summary>
    public const double Facet = 22.5;

    /// <summary>
    /// Abstand der Leisten auf einer Schräge entlang des Riemens: sechs je Zelle (16 · √2 Pixel lang), damit das Muster von Zelle zu Zelle ohne Naht weiterläuft;
    /// etwas kürzer als <see cref="Belt.CleatPitch"/> auf dem Waagerechten.
    /// </summary>
    public static readonly double SlopePitch = Cell * System.Math.Sqrt(2) / 6;

    /// <summary>
    /// Halbmesser der Ausrundung, wo die Bahn im Tal nach oben knickt (Pixel), je nach Knickwinkel (Grad). Vom Fußpunkt der Geraden (wo sie der Trommel am nächsten kommt) bis zum Berührpunkt der
    /// Ausrundung sind es (R + Halbmesser) · tan(Winkel / 2) Pixel; die Ausrundung ist so groß, dass das genau eine Leistenteilung der Schräge ist (bei 90° drei), und die Berührpunkte liegen
    /// damit auf dem Gitter der Leisten: die Leisten gehen in der Ausrundung ohne Sprung von einem Stück ins andere über (bei 45°: 4,1 Pixel, bei 90°: 6,3 Pixel).
    /// </summary>
    public static double FilletRadius(double turnDeg) => SlopePitch * (turnDeg > 60 ? 3 : 1) / System.Math.Tan(Rad(turnDeg / 2)) - R;

    public static int Mask(Tie rear, Tie front) => (int)rear | (int)front << 2;

    public static Tie Rear(int mask) => (Tie)(mask & 3);

    public static Tie Front(int mask) => (Tie)(mask >> 2 & 3);

    /// <summary>Durchlaufendes flaches Stück (Band, oder Rolle zwischen waagerechten Nachbarn).</summary>
    public static readonly int FlatThrough = Mask(Tie.Flat, Tie.Flat);

    /// <summary>Allein stehende Rolle: der Riemen läuft ganz um sie herum.</summary>
    public const int Alone = 0;

    /// <summary>Richtung des Weges der Bahn an einer Seite in Grad: waagerecht 0, hinauf 45, hinab −45.</summary>
    public static double Angle(Tie t) => t switch { Tie.Up => 45, Tie.Down => -45, _ => 0 };

    private static double Rad(double deg) => deg * System.Math.PI / 180;

    private static (double S, double H) Circle(double phiDeg) => (R * System.Math.Cos(Rad(phiDeg)), R * System.Math.Sin(Rad(phiDeg)));

    /// <summary>Höhe der Oberseite der Geraden mit der Neigung <paramref name="aDeg"/> an der Stelle s (Pixel ab Wellenmitte).</summary>
    private static double LineH(double aDeg, double s) => R / System.Math.Cos(Rad(aDeg)) + s * System.Math.Tan(Rad(aDeg));

    /// <summary>
    /// Wo die Gerade zu dieser Seite endet: für die Kollision an der Zellgrenze, für die Zeichnung (<paramref name="model"/>) dort, wo das Stück des
    /// Nachbarn ansetzt: bei einer Schräge senkrecht zur Geraden eine halbe Zelle (<see cref="HalfSlab"/>) von der Mitte entfernt.
    /// </summary>
    private static (double S, double H) LineEnd(Tie tie, bool front, bool model)
    {
        double a = Angle(tie);
        if (!model || tie != Tie.Up && tie != Tie.Down)
        {
            double s = front ? Half : -Half;
            return (s, LineH(a, s));
        }
        double t = front ? HalfSlab : -HalfSlab, ar = Rad(a);
        return (-R * System.Math.Sin(ar) + t * System.Math.Cos(ar), R * System.Math.Cos(ar) + t * System.Math.Sin(ar));
    }

    /// <summary>Oberseite des Riemens in dieser Zelle von hinten nach vorn (Pixel ab Mitte der Zelle).</summary>
    public static IReadOnlyList<BandSeg> Top(Tie rear, Tie front, bool model = false)
    {
        var v = new List<(double S, double H, bool Arc)>();
        void Add((double S, double H) p, bool arc)
        {
            // zwei Ecken auf demselben Punkt (die Ausrundung beginnt genau an der Grenze zur Schräge) ergäben ein Stück der Länge null
            if (!arc && v.Count > 0 && System.Math.Abs(v[^1].S - p.S) < 1e-9 && System.Math.Abs(v[^1].H - p.H) < 1e-9) return;
            v.Add((p.S, p.H, arc));
        }
        bool hasRear = rear != Tie.None, hasFront = front != Tie.None;
        if (!hasRear && !hasFront)
            for (int k = 0; k <= 8; k++) Add(Circle(180 - Facet * k), k > 0);
        else if (!hasRear)
        {
            double phi = 90 + Angle(front);
            int n = (int)System.Math.Round((180 - phi) / Facet);
            for (int k = 0; k <= n; k++) Add(Circle(180 - Facet * k), k > 0);
            Add(LineEnd(front, true, model), false);
        }
        else if (!hasFront)
        {
            Add(LineEnd(rear, false, model), false);
            double phi = 90 + Angle(rear);
            int n = (int)System.Math.Round(phi / Facet);
            for (int k = 0; k <= n; k++) Add(Circle(phi - Facet * k), k > 0);
        }
        else
        {
            Add(LineEnd(rear, false, model), false);
            double aIn = Angle(rear), aOut = Angle(front);
            if (aOut < aIn)
            {
                int n = (int)System.Math.Round((aIn - aOut) / Facet);
                for (int k = 0; k <= n; k++) Add(Circle(90 + aIn - Facet * k), k > 0);
            }
            else if (aOut > aIn)
            {
                // Tal: die beiden Geraden schneiden sich oberhalb der Welle; statt der scharfen Ecke eine Ausrundung (ein Bogen vom Halbmesser FilletR, der beide Geraden
                // berührt, in Facetten wie sonst um die Trommel), damit das Tempo nach oben nicht von einem Takt auf den anderen springt
                double s = R * (1 / System.Math.Cos(Rad(aOut)) - 1 / System.Math.Cos(Rad(aIn))) / (System.Math.Tan(Rad(aIn)) - System.Math.Tan(Rad(aOut)));
                double h = LineH(aIn, s), theta = aOut - aIn, fr = FilletRadius(theta), d = fr * System.Math.Tan(Rad(theta / 2));
                double tx = s - d * System.Math.Cos(Rad(aIn)), ty = h - d * System.Math.Sin(Rad(aIn));
                double cx = tx - fr * System.Math.Sin(Rad(aIn)), cy = ty + fr * System.Math.Cos(Rad(aIn));
                int n = (int)System.Math.Round(theta / Facet);
                Add((tx, ty), false);
                for (int k = 1; k <= n; k++)
                {
                    double phi = Rad(aIn - 90 + Facet * k);
                    Add((cx + fr * System.Math.Cos(phi), cy + fr * System.Math.Sin(phi)), true);
                }
            }
            Add(LineEnd(front, true, model), false);
        }
        var segs = new List<BandSeg>(v.Count - 1);
        for (int k = 1; k < v.Count; k++) segs.Add(new BandSeg(v[k - 1].S, v[k - 1].H, v[k].S, v[k].H, v[k].Arc));
        return segs;
    }

    /// <summary>Unterseite des Riemens (die Rücklaufbahn): die Oberseite der Bahn mit vertauschten Seiten, um die Mitte um 180° gedreht; sie läuft von vorn nach hinten.</summary>
    public static IReadOnlyList<BandSeg> Bottom(Tie rear, Tie front, bool model = false) =>
        [.. Top(front, rear, model).Select(s => new BandSeg(-s.S0, -s.H0, -s.S1, -s.H1, s.Arc))];

    // ---------------- Bögen ----------------

    private static readonly ConcurrentDictionary<int, IReadOnlyList<BandArc>> ArcCache = new();

    /// <summary>
    /// Die Bögen des Riemens dieser Zelle (Oberseite, dann Unterseite, wie ein Umlauf), über die Grenze zwischen oben und unten hinweg zusammengefasst: eine Trommel am Ende der Bahn ist ein Bogen,
    /// auch wenn ein Teil davon zur oberen und ein Teil zur unteren Bahn gehört; eine Rolle ohne Nachbarn hat einen Kreis. Die Leisten wandern auf diesen Bögen um den Mittelpunkt.
    /// </summary>
    public static IReadOnlyList<BandArc> Arcs(int mask) => ArcCache.GetOrAdd(mask, m => FindArcs(Rear(m), Front(m)));

    private static IReadOnlyList<BandArc> FindArcs(Tie rear, Tie front)
    {
        var all = new List<BandSeg>(Top(rear, front, true));
        all.AddRange(Bottom(rear, front, true));
        int n = all.Count;
        var arcs = new List<BandArc>();
        if (all.All(s => s.Arc))
        {
            arcs.Add(MakeArc(all));
            return arcs;
        }
        for (int i = 0; i < n; i++)
        {
            if (!all[i].Arc || all[(i + n - 1) % n].Arc) continue;
            var run = new List<BandSeg>();
            int j = i;
            while (all[j % n].Arc) run.Add(all[j++ % n]);
            arcs.Add(MakeArc(run));
        }
        return arcs;
    }

    /// <summary>Der Kreis durch die Ecken einer Folge von Facetten: Mittelpunkt, Halbmesser, Anfangswinkel und Weg.</summary>
    private static BandArc MakeArc(List<BandSeg> run)
    {
        var v = new List<(double S, double H)> { (run[0].S0, run[0].H0) };
        foreach (var seg in run) v.Add((seg.S1, seg.H1));
        double cs = 0, ch = 0, r = R;
        bool drum = v.All(p => System.Math.Abs(System.Math.Sqrt(p.S * p.S + p.H * p.H) - R) < 1e-6);
        if (!drum)
        {
            // Kreis durch die erste, mittlere und letzte Ecke
            var (a, b, c) = (v[0], v[v.Count / 2], v[^1]);
            double d = 2 * (a.S * (b.H - c.H) + b.S * (c.H - a.H) + c.S * (a.H - b.H));
            double a2 = a.S * a.S + a.H * a.H, b2 = b.S * b.S + b.H * b.H, c2 = c.S * c.S + c.H * c.H;
            cs = (a2 * (b.H - c.H) + b2 * (c.H - a.H) + c2 * (a.H - b.H)) / d;
            ch = (a2 * (c.S - b.S) + b2 * (a.S - c.S) + c2 * (b.S - a.S)) / d;
            r = System.Math.Sqrt((a.S - cs) * (a.S - cs) + (a.H - ch) * (a.H - ch));
        }
        double Deg(double s, double h) => System.Math.Atan2(h - ch, s - cs) * 180 / System.Math.PI;
        double from = Deg(v[0].S, v[0].H), sweep = 0;
        for (int k = 1; k < v.Count; k++)
        {
            double d = Deg(v[k].S, v[k].H) - Deg(v[k - 1].S, v[k - 1].H);
            while (d > 180) d -= 360;
            while (d < -180) d += 360;
            sweep += d;
        }
        return new BandArc(cs, ch, r, from, sweep, !drum);
    }

    // ---------------- Nachbarn ----------------

    /// <summary>
    /// Welche Nachbarn eine Zelle der Bahn vor und hinter sich hat (Maske für <see cref="Profile"/>), nach denselben Regeln wie <see cref="Belt.Next"/> und
    /// <see cref="Belt.Previous"/>. <paramref name="at"/> liefert den Block bei einem Versatz (dx, dy, dz) von der Zelle.
    /// </summary>
    public static int MaskAt(Func<int, int, int, ushort> at, ushort id)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        Tie Look(int sign)
        {
            foreach (int dy in new[] { 0, 1, -1 })
            {
                ushort b = at(dx * sign, dy * sign, dz * sign);
                if (sign > 0 ? Belt.Joins(id, b, dy) : Belt.Joins(b, id, dy)) return dy == 0 ? Tie.Flat : dy > 0 ? Tie.Up : Tie.Down;
            }
            return Tie.None;
        }
        return Mask(Look(-1), Look(1));
    }

    /// <summary>Wie oben für die Zelle bei (x, y, z) in einer Welt. Nur Rollen richten sich nach ihren Nachbarn; alles andere hat eine feste Form.</summary>
    public static int MaskAt(IBlockAccess w, int x, int y, int z, ushort id) =>
        Belt.IsRoller(id) ? MaskAt((dx, dy, dz) => w.IsLoaded(x + dx, y + dy, z + dz) ? w.GetBlock(x + dx, y + dy, z + dz) : (ushort)0, id) : FixedMask(id);

    /// <summary>Maske eines Stücks, das nur eine Form hat: das Band waagerecht, die Schräge hinauf oder hinab.</summary>
    public static int FixedMask(ushort id) => Belt.ShapeOf(id) switch
    {
        Belt.Shape.Up => Mask(Tie.Up, Tie.Up),
        Belt.Shape.Down => Mask(Tie.Down, Tie.Down),
        _ => Belt.IsRoller(id) ? Alone : FlatThrough,
    };

    // ---------------- Fläche ----------------

    private static readonly ConcurrentDictionary<int, BandProfile> Profiles = new();

    /// <summary>Die Fläche dieses Stücks bei dieser Maske der Nachbarn (bei Band und Schräge zählt die Maske nicht).</summary>
    public static BandProfile Profile(ushort id, int mask)
    {
        if (!Belt.IsRoller(id)) mask = FixedMask(id);
        return Profiles.GetOrAdd(mask, m => new BandProfile(Top(Rear(m), Front(m))));
    }
}
