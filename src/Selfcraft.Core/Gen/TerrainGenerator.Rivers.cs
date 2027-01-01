using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Der nächste Fluss, von einer Säule aus gesehen. <paramref name="Edge"/>: Blöcke bis zum Rand der Rinne, in der Rinne negativ.
/// <paramref name="Half"/>: halbe Breite der Rinne. <paramref name="Level"/>: Höhe des obersten Wasserblocks. <paramref name="Bank"/>: so hoch
/// muss das Ufer hier mindestens sein (der Spiegel ein Stück flussaufwärts). (<paramref name="DirX"/>, <paramref name="DirZ"/>): Richtung der
/// Strömung, Länge 1, im See null. <paramref name="Ford"/>: 1 in einer Furt, sonst 0, dazwischen der Übergang. <paramref name="High"/>: in der
/// Nähe liegt Wasser über Meereshöhe, das Ufer muss dicht sein. <paramref name="Fast"/>: Schnelle, der Bach fällt hier gleich um eine Stufe.
/// </summary>
public readonly record struct RiverSpot(double Edge, double Half, int Level, int Bank, double DirX, double DirZ, double Ford, bool Lake, bool High, bool Fast = false)
{
    /// <summary>Weit und breit kein Fluss.</summary>
    public static readonly RiverSpot None = new(double.MaxValue, 0, WorldConstants.SeaLevel, WorldConstants.SeaLevel, 0, 0, 0, false, false);
}

/// <summary>Stelle in einem Fluss oder Bach weiter oben (<see cref="TerrainGenerator.Upstream"/>): Mitte der Rinne, Weg im Wasser bis dorthin, halbe Breite.</summary>
public readonly record struct RiverPlace(int X, int Z, int Way, double Half);

/// <summary>
/// Flussnetz. Verstreute Knoten in einem Dreiecksgitter fließen jeder zum tiefsten Nachbarn, gemessen am großräumigen Land
/// (<see cref="WideLand"/>); so entspringen Flüsse im Hochland, nehmen Nebenflüsse auf und münden im Meer oder in einem See. Weil das Land
/// zum nächsten Knoten immer fällt, gibt es keine Ringe, und weil sich die Kanten eines Dreiecksgitters nicht schneiden, kreuzt kein Fluss
/// einen anderen. Der Spiegel steigt vom Unterlauf auf Meereshöhe in Stufen von einem Block bis zur Quelle. Alles folgt aus Startzahl und
/// Lage; jede Zwischenstufe wird je Knoten einmal gerechnet und gemerkt. Alle Zahlen vorläufig (Claude), nach Karten eingestellt.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Knoten ----------------

    /// <summary>Abstand der Knoten (Blöcke) und wie weit sie streuen (Anteil davon).</summary>
    public const double RiverCell = 210;
    private const double RiverRow = RiverCell * 0.8660254, RiverJitter = 0.5;

    /// <summary>So viele Stellen je Knoten werden angesehen, die tiefste gewinnt: der Fluss sucht die Täler auf.</summary>
    private const int RiverPicks = 4;

    /// <summary>Ab diesem Wert des Kontinentrauschens abwärts ist sicher Meer: dort endet jeder Fluss.</summary>
    private const double RiverSea = -0.3;

    /// <summary>
    /// Ein Kessel im großen Land läuft über den niedrigsten Sattel aus, wenn er höchstens so viele Blöcke hoch ist und der Weg höchstens so
    /// viele Knoten lang; sonst bleibt dort ein See ohne Abfluss.
    /// </summary>
    private const double RiverBreach = 15;
    private const int RiverBreachSteps = 5;

    private readonly record struct Knot(int I, int J);

    /// <summary>Knoten: Lage, Höhe des großräumigen Landes über dem Meer, im Meer?</summary>
    private sealed record KnotSite(double X, double Z, double Land, bool Sea);

    /// <summary>So viele Knoten merken sich die Speicher (je jung und alt): ein Fluss braucht alles, was flussaufwärts liegt, das rechnet man nicht zweimal.</summary>
    private const int KnotCells = 6000;

    private readonly RecentCells<Knot, KnotSite> _knots = new(KnotCells);
    private readonly RecentCells<Knot, Knot[]> _breaches = new(KnotCells);
    private readonly RecentCells<Knot, Knot> _downs = new(KnotCells);
    private readonly RecentCells<Knot, KnotRun> _runs = new(KnotCells);
    private readonly RecentCells<Knot, RiverPoint[]> _courses = new(KnotCells);
    private readonly RecentCells<Knot, RiverShape> _shapes = new(KnotCells);
    private readonly RecentCells<Knot, RiverReach> _reaches = new(KnotCells);

    private static readonly Knot NoKnot = new(int.MinValue, 0);

    private KnotSite SiteOf(Knot k)
    {
        if (_knots.TryGet(k, out var site)) return site;
        double bx = 0, bz = 0, low = double.MaxValue;
        for (int t = 0; t < RiverPicks; t++)
        {
            ulong h = Hashing.Hash(Seed + 2501, k.I, t, k.J);
            double x = (k.I + 0.5 + (k.J & 1) * 0.5 + ((h & 0xFFFF) / 65536.0 - 0.5) * RiverJitter) * RiverCell;
            double z = (k.J + 0.5 + ((h >> 16 & 0xFFFF) / 65536.0 - 0.5) * RiverJitter) * RiverRow;
            double land = BareRelief((int)x, (int)z, out _);
            if (land < low) (bx, bz, low) = (x, z, land);
        }
        double wide = WideLand((int)bx, (int)bz, out bool sea);
        return _knots.Keep(k, new KnotSite(bx, bz, wide, sea));
    }

    /// <summary>
    /// Höhe des Landes über dem Meer in groben Zügen, ohne Hügel und Grate: danach richtet sich, wohin das Wasser läuft. Billig (sechs
    /// Rauschwerte und die Form der Gegend).
    /// </summary>
    private double WideLand(int x, int z, out bool sea)
    {
        double c = Continent(x, z);
        sea = c < RiverSea;
        double land = 8 + c * 38, inland = SmoothStep(-0.2, 0.05, c);
        if (inland > 0) land += inland * MountainRegion(x, z) * WideMountain;
        double weight = FormInland(c);
        if (weight <= 0) return land;
        var (kind, w) = FormRegion(x, z);
        return w <= 0 ? land : Mix(land, land * 0.2 + WideForm(kind), w * weight);
    }

    /// <summary>So viele Blöcke hebt eine Berggegend das große Land.</summary>
    private const double WideMountain = 40;

    /// <summary>Mittlere Höhe einer Landform über dem Meer, gerundet aus Messungen.</summary>
    private static double WideForm(LandformKind kind) => kind switch
    {
        LandformKind.Mesa => 32,
        LandformKind.Canyon => 36,
        LandformKind.Plain => 9,
        LandformKind.Karst => 14,
        LandformKind.Rolling => 14,
        LandformKind.Alpine => 48,
        LandformKind.Needles => 13,
        LandformKind.Marsh => 2,
        _ => 10,
    };

    /// <summary>Nachbar <paramref name="n"/> (0 bis 5) im Dreiecksgitter.</summary>
    private static Knot Beside(Knot k, int n)
    {
        int odd = k.J & 1;
        return n switch
        {
            0 => new(k.I + 1, k.J),
            1 => new(k.I - 1, k.J),
            2 => new(k.I - 1 + odd, k.J - 1),
            3 => new(k.I + odd, k.J - 1),
            4 => new(k.I - 1 + odd, k.J + 1),
            _ => new(k.I + odd, k.J + 1),
        };
    }

    /// <summary>Der tiefste Nachbar, wenn er tiefer liegt; sonst ist der Knoten ein Kessel.</summary>
    private Knot LowestBeside(Knot k)
    {
        double low = SiteOf(k).Land;
        var to = NoKnot;
        for (int n = 0; n < 6; n++)
        {
            var b = Beside(k, n);
            double land = SiteOf(b).Land;
            if (land < low) (to, low) = (b, land);
        }
        return to;
    }

    /// <summary>
    /// Wie ein Kessel ausläuft: der Weg über den niedrigsten Sattel bis zum ersten Knoten, der tiefer liegt als er selbst (Kessel zuerst). Leer,
    /// wenn kein Kessel, und wenn kein Sattel niedrig genug ist.
    /// </summary>
    private Knot[] BreachOf(Knot pit)
    {
        if (_breaches.TryGet(pit, out var way)) return way;
        way = [];
        var here = SiteOf(pit);
        if (!here.Sea && LowestBeside(pit) == NoKnot)
        {
            // Suche nach dem Weg mit dem niedrigsten höchsten Punkt; bei Gleichstand der kürzere
            var open = new PriorityQueue<(Knot At, int Steps), (double Top, double Length)>();
            var from = new Dictionary<Knot, Knot>();
            open.Enqueue((pit, 0), (here.Land, 0));
            from[pit] = pit;
            while (open.TryDequeue(out var next, out var cost))
            {
                var (at, steps) = next;
                var site = SiteOf(at);
                if (at != pit && site.Land < here.Land)
                {
                    var back = new List<Knot>();
                    for (var k = at; ; k = from[k])
                    {
                        back.Add(k);
                        if (k == pit) break;
                    }
                    back.Reverse();
                    way = back.ToArray();
                    break;
                }
                if (steps >= RiverBreachSteps) continue;
                for (int n = 0; n < 6; n++)
                {
                    var b = Beside(at, n);
                    double land = SiteOf(b).Land;
                    if (land > here.Land + RiverBreach || !from.TryAdd(b, at)) continue;
                    open.Enqueue((b, steps + 1), (System.Math.Max(cost.Top, land), cost.Length + 1));
                }
            }
        }
        return _breaches.Keep(pit, way);
    }

    /// <summary>
    /// Wohin ein Knoten abfließt (<see cref="NoKnot"/>: Meer oder See ohne Abfluss). Liegt er auf dem Weg, auf dem ein Kessel ausläuft, folgt er
    /// diesem Weg; bei mehreren dem, der am tiefsten endet. Jeder Schritt führt damit entweder abwärts oder auf einem Weg voran, der tiefer
    /// endet als alles, was auf ihm liegt: im Kreis geht es nie.
    /// </summary>
    private Knot DownOf(Knot k)
    {
        if (_downs.TryGet(k, out var to)) return to;
        to = NoKnot;
        if (SiteOf(k).Sea) return _downs.Keep(k, to);
        double end = double.MaxValue;
        for (int dj = -RiverBreachSteps; dj <= RiverBreachSteps; dj++)
        for (int di = -RiverBreachSteps; di <= RiverBreachSteps; di++)
        {
            var way = BreachOf(new Knot(k.I + di, k.J + dj));
            if (way.Length == 0) continue;
            int at = Array.IndexOf(way, k);
            if (at < 0 || at == way.Length - 1) continue;
            double land = SiteOf(way[^1]).Land;
            if (land < end) (to, end) = (way[at + 1], land);
        }
        return _downs.Keep(k, to != NoKnot ? to : LowestBeside(k));
    }

    // ---------------- Abfluss ----------------

    /// <summary>Was ein Knoten an Wasser beiträgt: im Flachland und (zusätzlich) im Hochland; ab <see cref="RiverFrom"/> ist es ein Bach.</summary>
    private const double RainLow = 0.4, RainHigh = 1.8, RiverFrom = 2.4;

    /// <summary>Höhe des großen Landes über dem Meer, ab der ein Knoten zum Hochland zählt, und ab der ganz.</summary>
    private const double HighFrom = 14, HighFull = 34;

    /// <summary>
    /// Abfluss eines Knotens: Ziel, Wassermenge samt aller Zuflüsse und der stärkste Zufluss, der selbst ein Bach ist (<see cref="NoKnot"/>:
    /// hier entspringt er).
    /// </summary>
    private sealed record KnotRun(Knot To, double Flow, Knot Main, double MainFlow);

    private KnotRun RunOf(Knot k)
    {
        if (_runs.TryGet(k, out var run)) return run;
        double flow = RainLow + RainHigh * SmoothStep(HighFrom, HighFull, SiteOf(k).Land), most = 0;
        var main = NoKnot;
        for (int n = 0; n < 6; n++)
        {
            var b = Beside(k, n);
            if (DownOf(b) != k) continue;
            double from = RunOf(b).Flow;
            flow += from;
            if (from >= RiverFrom && from > most) (main, most) = (b, from);
        }
        return _runs.Keep(k, new KnotRun(DownOf(k), flow, main, most));
    }

    /// <summary>Fließt von diesem Knoten ein Bach oder Fluss weiter?</summary>
    private bool Runs(Knot k) => !SiteOf(k).Sea && RunOf(k) is { } run && run.Flow >= RiverFrom && run.To != NoKnot;

    /// <summary>Halbe Breite nach der Wassermenge: vom Bach (vier Blöcke breit) bis zum Strom (gut vierzig).</summary>
    private static double HalfOf(double flow) => System.Math.Clamp(1.3 * System.Math.Pow(flow, 0.61), 1.8, 22);

    /// <summary>Ab dieser halben Breite liegt der Fluss auf Meereshöhe und ist für Boote frei.</summary>
    public const double RiverNavigable = 5.6;

    /// <summary>Abstand vom Rand der Rinne, ab dem kein Fluss das Land mehr berührt.</summary>
    public const double RiverReachMost = 72;

    // ---------------- Lauf ----------------

    /// <summary>Punkt des Laufs: Stelle, Weg ab dem Knoten, halbe Breite.</summary>
    private readonly record struct RiverPoint(double X, double Z, double S, double Half);

    /// <summary>Lauf von einem Knoten zum nächsten, noch ohne Wasserspiegel; dazu, wie hoch er höchstens liegen darf (Land an Rinne und Ufern).</summary>
    private sealed record RiverShape(RiverPoint[] Points, double[] Most, double Lowest);

    /// <summary>Stufe des Spiegels: Weg ab dem Knoten, Richtung (0: x, 1: z; ±1), Lage auf dieser Achse und der Spiegel danach.</summary>
    private readonly record struct RiverStep(double S, int Axis, int Sign, int At, int Level);

    /// <summary>Ein Flussabschnitt mit Wasserspiegel.</summary>
    private sealed class RiverReach
    {
        /// <summary>Der Knoten, in dem er beginnt.</summary>
        public required Knot At { get; init; }
        public required RiverPoint[] Points { get; init; }
        public required int From { get; init; }
        public required RiverStep[] Steps { get; init; }
        public required double Ford { get; init; }

        /// <summary>
        /// Spiegel an einer Säule. Nahe einer Stufe entscheidet eine gerade Linie quer zur Hauptrichtung statt des Wegs: an ihr hat jedes Feld
        /// darunter genau eine Quelle neben sich, und das Wasser bleibt, wie es ist (<c>GameServer.WantedWaterLevel</c>).
        /// </summary>
        public int LevelAt(double s, int x, int z, double window)
        {
            var steps = Steps;
            int i = 0, end = steps.Length;
            while (i < end)
            {
                int mid = (i + end) / 2;
                if (steps[mid].S < s - window) i = mid + 1;
                else end = mid;
            }
            int level = i > 0 ? steps[i - 1].Level : From;
            for (; i < steps.Length && steps[i].S <= s + window; i++)
            {
                var step = steps[i];
                if (((step.Axis == 0 ? x : z) - step.At) * step.Sign >= 0) level = step.Level;
            }
            return level;
        }

        /// <summary>Spiegel nach dem Weg allein.</summary>
        public int LevelAlong(double s)
        {
            int level = From;
            foreach (var step in Steps)
            {
                if (step.S > s) break;
                level = step.Level;
            }
            return level;
        }
    }

    /// <summary>Richtung des Laufs in einem Knoten: vom stärksten Zufluss zum Ziel, damit Fluss auf Fluss ohne Knick folgt.</summary>
    private (double X, double Z) HeadingAt(Knot k)
    {
        var here = SiteOf(k);
        var run = RunOf(k);
        var from = run.Main != NoKnot ? SiteOf(run.Main) : here;
        var to = run.To != NoKnot ? SiteOf(run.To) : here;
        double dx = to.X - from.X, dz = to.Z - from.Z, l = System.Math.Sqrt(dx * dx + dz * dz);
        return l < 1 ? (0, 0) : (dx / l, dz / l);
    }

    /// <summary>Länge einer Flussschlinge und wie weit sie ausschlägt; im Hochland läuft der Fluss gestreckter.</summary>
    private const double MeanderLength = 105, MeanderWide = 25;

    /// <summary>
    /// Lauf von einem Knoten zum nächsten. Kommt er dem Fluss, in den er mündet, oder einem stärkeren Zufluss weit vor der Mündung zu nah,
    /// wird er Schritt für Schritt gerader, sonst schlösse sich vor der Mündung ein Ring. Schwächeren Zuflüssen lässt er nach Möglichkeit den
    /// geraden Weg zur Mündung frei.
    /// </summary>
    private RiverPoint[] CourseOf(Knot k)
    {
        if (_courses.TryGet(k, out var points)) return points;
        var to = RunOf(k).To;
        var others = new List<(RiverPoint[] Points, bool Out)>();
        var weaker = new List<RiverPoint[]>();
        if (Runs(to)) others.Add((CourseOf(to), true));
        double flow = RunOf(k).Flow;
        for (int n = 0; n < 6; n++)
        {
            var b = Beside(to, n);
            if (b == k || !Runs(b) || RunOf(b) is not { } run || run.To != to) continue;
            if ((run.Flow, b.I, b.J).CompareTo((flow, k.I, k.J)) > 0) others.Add((CourseOf(b), false));
            else weaker.Add(CourseWith(b, 0, 0));
        }
        var least = (double.MaxValue, double.MaxValue);
        foreach (var (bend, side) in (ReadOnlySpan<(double, double)>)[(1, 9), (-1, 9), (0.4, 9), (-0.4, 9), (0, 9), (0, 0), (0, 0.5), (0, -0.5), (0, 1), (0, -1), (0, 1.5), (0, -1.5), (0, 2), (0, -2)])
        {
            var tried = CourseWith(k, bend, side);
            double near = 0, tight = 0;
            foreach (var other in others) near = System.Math.Max(near, TooNear(tried, other.Points, other.Out));
            foreach (var other in weaker) tight = System.Math.Max(tight, TooNear(tried, other, false));
            if ((near, tight).CompareTo(least) >= 0) continue;
            (points, least) = (tried, (near, tight));
            if (near <= 0 && tight <= 0) break;
        }
        return _courses.Keep(k, points!);
    }

    /// <summary>
    /// Erst so nah vor der Mündung dürfen sich zwei Läufe berühren (Blöcke Weg, dazu das Doppelte ihrer halben Breiten), davor muss so viel Land
    /// zwischen ihnen liegen; und erst so nah (dazu ihre halben Breiten) dürfen sich ihre Mitten kreuzen.
    /// </summary>
    private const double RiverJoin = 32, RiverApart = 5, RiverCross = 10;

    /// <summary>
    /// Weg bis zur Mündung an der entferntesten Stelle, an der ein Lauf einem anderen zu nah kommt; 0, wenn nirgends zu früh.
    /// <paramref name="below"/>: der andere beginnt an der Mündung, sonst endet er dort.
    /// </summary>
    private static double TooNear(RiverPoint[] own, RiverPoint[] other, bool below)
    {
        double end = own[^1].S;
        for (int i = 0; i < own.Length - 1; i++)
        {
            var (p, q) = (own[i], own[i + 1]);
            double left = end - p.S;
            for (int n = 0; n < other.Length - 1; n++)
            {
                var (a, b) = (other[n], other[n + 1]);
                double dx = b.X - a.X, dz = b.Z - a.Z, px = p.X - a.X, pz = p.Z - a.Z, t = System.Math.Clamp((px * dx + pz * dz) / System.Math.Max(1e-6, dx * dx + dz * dz), 0, 1);
                double both = p.Half + a.Half, apart = both + RiverApart, side = px * dz - pz * dx, ex = q.X - p.X, ez = q.Z - p.Z;
                if (System.Math.Max(left, below ? b.S : other[^1].S - a.S) > RiverCross + both && side * ((q.X - a.X) * dz - (q.Z - a.Z) * dx) <= 0 && (px * ez - pz * ex) * ((p.X - b.X) * ez - (p.Z - b.Z) * ex) <= 0) return left;
                if (left > RiverJoin + 2 * both && (px - t * dx) * (px - t * dx) + (pz - t * dz) * (pz - t * dz) < apart * apart) return left;
            }
        }
        return 0;
    }

    /// <summary>
    /// Lauf mit vollen Schlingen (<paramref name="bend"/> 1), gespiegelten (−1) oder schwächeren. <paramref name="side"/> unter 9: ohne Rücksicht
    /// auf die Nachbarläufe gerade los und um diesen Winkel gedreht in die Mündung.
    /// </summary>
    private RiverPoint[] CourseWith(Knot k, double bend, double side)
    {
        const double SpringPool = 1.7; // um so viel weiter ist der Quelltopf, in dem ein Bach entspringt
        var run = RunOf(k);
        var (a, b, far) = (SiteOf(k), SiteOf(run.To), RunOf(run.To));
        var (hx, hz) = HeadingAt(k);
        var (tx, tz) = HeadingAt(run.To);
        double dx = b.X - a.X, dz = b.Z - a.Z, length = System.Math.Sqrt(dx * dx + dz * dz);
        double ex = dx / length, ez = dz / length, pullA = length * 0.8, pullB = pullA;
        if (far.Main != k && far.To != NoKnot)
        {
            // Nebenflüsse münden schräg stromab, auch die von vorn: ganz in Richtung des Hauptflusses müssten sie um ihn herum
            (tx, tz) = (ex + tx * 0.6, ez + tz * 0.6);
            double l = System.Math.Sqrt(tx * tx + tz * tz);
            (tx, tz, pullB) = (tx / l, tz / l, length * 0.5);
        }
        double half = HalfOf(run.Flow), start = run.Main == NoKnot ? 1.2 : HalfOf(run.MainFlow);
        if (side < 9)
        {
            var (sin, cos) = System.Math.SinCos(side);
            (hx, hz, tx, tz, pullB) = (ex, ez, ex * cos - ez * sin, ez * cos + ex * sin, length * (1 + 0.3 * System.Math.Abs(side)));
        }
        double calm = 1 - SmoothStep(16, 40, (a.Land + b.Land) / 2);
        // Schlingen: quer eine Welle, längs eine halb so lange, dadurch werden die Bögen rund statt spitz
        double waves = System.Math.Max(1, System.Math.Round(length / (MeanderLength + half * 5))), wave = length / waves;
        double swing = System.Math.Min(wave * 0.3, 3 + (MeanderWide + half - 3) * calm * SmoothStep(-0.7, 0.35, _form.At(a.X, a.Z, 640, 115)));
        double lag = System.Math.Min(wave * 0.055, swing * 0.32);
        if (Hashing.Unit(Seed + 2502, k.I, 0, k.J) < 0.5) swing = -swing;
        swing *= bend;
        lag *= System.Math.Abs(bend);
        int n = System.Math.Max(8, (int)(length / 8));
        var points = new RiverPoint[n + 1];
        double px = 0, pz = 0, s = 0;
        for (int i = 0; i <= n; i++)
        {
            double t = i / (double)n, t2 = t * t, t3 = t2 * t;
            double h0 = 2 * t3 - 3 * t2 + 1, h1 = t3 - 2 * t2 + t, h2 = 3 * t2 - 2 * t3, h3 = t3 - t2;
            double x = h0 * a.X + h1 * hx * pullA + h2 * b.X + h3 * tx * pullB, z = h0 * a.Z + h1 * hz * pullA + h2 * b.Z + h3 * tz * pullB;
            double part = System.Math.Sin(System.Math.PI * t), turn = System.Math.Tau * waves * t; // an beiden Enden läuft er gerade
            part *= part * (1.5 - 0.5 * part);
            double off = swing * part * System.Math.Sin(turn), shift = -lag * part * System.Math.Sin(2 * turn);
            x += ex * shift - ez * off;
            z += ez * shift + ex * off;
            // Rauschen verbiegt die Ebene selbst statt der Linie: so kann es keinen Fluss über einen anderen schieben
            double wx = x + _form.At(x, z, 170, 110) * 36 + _form.At(x, z, 60, 111) * 6, wz = z + _form.At(x, z, 170, 112) * 36 + _form.At(x, z, 60, 113) * 6;
            if (i > 0) s += System.Math.Sqrt((wx - px) * (wx - px) + (wz - pz) * (wz - pz));
            (px, pz) = (wx, wz);
            double grow = start + (half - start) * SmoothStep(0, 90, s);
            if (run.Main == NoKnot) grow += SpringPool * (1 - SmoothStep(3, 11, s));
            points[i] = new RiverPoint(wx, wz, s, grow * (1 + 0.22 * _form.At(wx, wz, 38, 114)));
        }
        return points;
    }

    private RiverShape ShapeOf(Knot k)
    {
        if (_shapes.TryGet(k, out var shape)) return shape;
        var points = CourseOf(k);
        int n = points.Length - 1;
        // Wie hoch das Wasser höchstens stehen darf: unter dem Land in der Mitte und an beiden Ufern, und nie höher als weiter oben
        var most = new double[n + 1];
        double low = HalfOf(RunOf(k).Flow) >= RiverNavigable ? Sea : RunOf(k).Main == NoKnot ? double.MaxValue : LowOf(k);
        for (int i = 0; i <= n; i++)
        {
            if (low - Sea < RiverRiseLeast) // von hier an liegt er auf Meereshöhe: das Land braucht niemand mehr zu fragen
            {
                Array.Fill(most, low, i, n + 1 - i);
                break;
            }
            var p = points[i];
            var (q, r) = (points[System.Math.Max(0, i - 1)], points[System.Math.Min(n, i + 1)]);
            double ux = r.X - q.X, uz = r.Z - q.Z, l = System.Math.Max(1e-6, System.Math.Sqrt(ux * ux + uz * uz)), off = (p.Half + 3) / l;
            double land = System.Math.Min(BareRelief((int)p.X, (int)p.Z, out _), System.Math.Min(
                BareRelief((int)(p.X - uz * off), (int)(p.Z + ux * off), out _), BareRelief((int)(p.X + uz * off), (int)(p.Z - ux * off), out _)));
            most[i] = low = System.Math.Min(low, land - RiverCut);
        }
        return _shapes.Keep(k, new RiverShape(points, most, low));
    }

    /// <summary>So viele Blöcke liegt der Spiegel mindestens unter dem Land an seinen Ufern.</summary>
    private const double RiverCut = 1.3;

    /// <summary>Der niedrigste Spiegel aller Bäche, die in diesem Knoten ankommen: höher darf der Fluss danach nicht liegen.</summary>
    private double LowOf(Knot k)
    {
        double low = double.MaxValue;
        for (int n = 0; n < 6; n++)
        {
            var b = Beside(k, n);
            if (Runs(b) && RunOf(b).To == k) low = System.Math.Min(low, ShapeOf(b).Lowest);
        }
        return low;
    }

    /// <summary>Steilstes Gefälle des Spiegels (Blöcke je Block Weg): Schnellen, dicht an dicht. Und unter so vielen Blöcken über dem Meer bleibt er gleich auf Meereshöhe.</summary>
    private const double RiverFall = 0.3, RiverRiseLeast = 2;

    /// <summary>Spiegel in einem Knoten.</summary>
    private int LevelOf(Knot k) => Runs(k) ? ReachOf(k).From : Sea;

    /// <summary>So weit um einen Knoten bleibt der Spiegel gleich: wo zwei Läufe zusammenkommen, so weit, wie sie nebeneinander liegen können.</summary>
    private double LevelNear(Knot k, double half)
    {
        if (PoolOf(k) is { } pool) return pool.Radius * 1.6;
        double own = HalfOf(RunOf(k).Flow);
        int arrive = 0;
        for (int n = 0; n < 6; n++)
            if (Beside(k, n) is var b && Runs(b) && RunOf(b).To == k) arrive++;
        return arrive > 1 ? RiverJoin + 2 * System.Math.Min(half, own) + own : System.Math.Max(half, own) + 9;
    }

    private RiverReach ReachOf(Knot k)
    {
        if (_reaches.TryGet(k, out var reach)) return reach;
        var run = RunOf(k);
        var shape = ShapeOf(k);
        var points = shape.Points;
        int n = points.Length - 1, end = LevelOf(run.To);
        double length = points[n].S, half = HalfOf(run.Flow);
        // An beiden Enden bleibt der Spiegel gleich: dort treffen sich mehrere Läufe
        double clear = System.Math.Min(length * 0.4, LevelNear(k, half)), last = System.Math.Min(length * 0.45, LevelNear(run.To, half));
        var steps = new List<RiverStep>();
        int from = end;
        if (half < RiverNavigable)
        {
            // Rückwärts vom Ende: so steil wie erlaubt hinauf, aber nie höher als das Land
            var level = new double[n + 1];
            double top = end + 0.5;
            for (int i = n; i >= 0; i--)
            {
                if (i < n && points[i].S < length - last) top += RiverFall * (points[i + 1].S - points[i].S);
                top = System.Math.Min(top, System.Math.Max(end + 0.5, shape.Most[i] - Sea < RiverRiseLeast ? end + 0.5 : shape.Most[i]));
                level[i] = top;
            }
            int first = 0;
            while (first < n && points[first].S < clear) first++;
            from = (int)System.Math.Floor(level[first]);
            int now = from;
            for (int i = first; i < n && now > end; i++)
            {
                double a = System.Math.Min(level[i], from + 0.999), b = level[i + 1], sa = points[i].S, sb = points[i + 1].S;
                while (now > System.Math.Floor(b) && now > end)
                {
                    double t = a - b < 1e-9 ? 0 : System.Math.Clamp((a - now) / (a - b), 0, 1);
                    double x = points[i].X + (points[i + 1].X - points[i].X) * t, z = points[i].Z + (points[i + 1].Z - points[i].Z) * t;
                    double ux = points[i + 1].X - points[i].X, uz = points[i + 1].Z - points[i].Z;
                    bool alongX = System.Math.Abs(ux) >= System.Math.Abs(uz);
                    now--;
                    steps.Add(new RiverStep(sa + (sb - sa) * t, alongX ? 0 : 1, (alongX ? ux : uz) >= 0 ? 1 : -1, (int)System.Math.Round(alongX ? x : z), now));
                }
            }
        }
        double ford = half >= RiverNavigable - 1 ? clear + 12 + Hashing.Unit(Seed + 2503, k.I, 0, k.J) * System.Math.Max(0, length - 2 * clear - 24) : -1000;
        return _reaches.Keep(k, new RiverReach { At = k, Points = points, From = from, Steps = steps.ToArray(), Ford = ford });
    }

    // ---------------- Seen am Ende ----------------

    /// <summary>Ein Fluss ohne Weg zum Meer endet in einem See: halbe Weite nach der Wassermenge.</summary>
    private const double EndLakeLeast = 34, EndLakeMost = 95;

    private readonly record struct RiverPool(double X, double Z, double Radius, double Slice);

    private RiverPool? PoolOf(Knot k)
    {
        var site = SiteOf(k);
        if (site.Sea || RunOf(k) is not { } run || run.To != NoKnot || run.Flow < RiverFrom) return null;
        double x = site.X + _form.At(site.X, site.Z, 170, 110) * 36, z = site.Z + _form.At(site.X, site.Z, 170, 112) * 36;
        return new RiverPool(x, z, System.Math.Min(EndLakeMost, EndLakeLeast + 7 * System.Math.Sqrt(run.Flow)), 40.5 + (int)(Hashing.Hash(Seed + 2504, k.I, 0, k.J) % 200));
    }

    // ---------------- Rinne, Tal, Ufer ----------------

    /// <summary>Wassertiefe in der Rinne: Bäche einen bis zwei Blöcke, Ströme bis fünf, in einer Furt einen; der See am Ende bis acht.</summary>
    private static double RiverDepth(in RiverSpot river)
    {
        if (river.Lake) return System.Math.Min(8, 1 - river.Edge * 0.24);
        double middle = river.Level > Sea ? 1 + System.Math.Clamp((river.Half - 1.7) * 0.6, 0, 1.6) : System.Math.Clamp(1.7 + (river.Half - 2) * 0.42, 1.7, 5.4);
        double u = 1 - System.Math.Clamp(-river.Edge / river.Half, 0, 1);
        return 1 + (middle - 1) * (1 - river.Ford) * (1 - u * u);
    }

    /// <summary>
    /// Talhang am Fluss: am Unterlauf eine flache Aue (dort liegen auch Moore), dann der Hang bis auf das alte Land; das Tal wird um so breiter,
    /// je größer der Fluss und je tiefer der Einschnitt. Falsch, wo der Hang schon zu Ende ist.
    /// </summary>
    private bool RiverValley(int x, int z, in RiverSpot river, double height, out double low)
    {
        double floor = river.Level + 1, cut = height - floor, slope = 13 + river.Half + 0.7 * System.Math.Min(cut, 40);
        low = height;
        double flat = river.Lake ? 4 : river.Level > Sea ? 1 : 3 + river.Half * 0.8;
        if (river.Edge >= flat + slope + BogMeadow) return false;
        if (river.Level <= Sea && !river.Lake) flat += BogMeadow * SmoothStep(0.3, 0.45, _moisture.Noise(x / 260.0, 77.7, z / 260.0) * 1.3);
        double wide = System.Math.Min(RiverReachMost - flat, slope);
        if (river.Edge >= flat + wide) return false;
        double t = System.Math.Max(0, river.Edge - flat) / wide;
        t = System.Math.Clamp(t + Loose(x, z) / wide * 4 * t * (1 - t), 0, 1); // der Hang liegt uneben, am Ufer und oben schließt er glatt an
        low = floor + t * t * (3 - 2 * t) * cut;
        return true;
    }

    /// <summary>
    /// Um so viele Blöcke ist die Aue in feuchtem Land auf jeder Seite breiter: dort liegt Moor am Fluss. Feucht heißt hier wie in
    /// <see cref="BaseMoisture"/>, aber ohne das Klima: die Form des Landes hängt nicht am Klima.
    /// </summary>
    private const double BogMeadow = 20;

    /// <summary>So breit ist der Saum am Bach, der nie unter dem Spiegel liegt, und so steil fällt ein Damm dahinter ab, wo das Land tiefer läge.</summary>
    private const double RiverRim = 3.5, RiverDam = 0.4;

    /// <summary>
    /// Hält das Wasser eines Bachs über dem Meer: das Wasser der Welterzeugung fließt nicht, an Luft bliebe es als Wand stehen. Jede Säule
    /// neben der Rinne ist mindestens so hoch wie das Wasser neben ihr.
    /// </summary>
    private void RiverBank(int x, int z, in RiverSpot river, ref double height, ref int water)
    {
        int hold = river.Bank;
        if (river.Edge < 2.5)
            foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                if (RiverAt(x + dx, z + dz) is { Edge: < 0 } wet && wet.Level > hold) hold = wet.Level;
        if (hold <= Sea) return;
        height = System.Math.Max(height, hold - System.Math.Max(0, river.Edge - RiverRim) * RiverDam);
        if (river.Edge < RiverRim) water = hold; // auch unter dem Ufer keine Höhlen
    }

    /// <summary>So tief unter dem Spiegel eines Bachs gibt es keine Höhlen.</summary>
    private const int StreamSeal = 7;

    /// <summary>
    /// Bis zu dieser Höhe darf es in der Säule Höhlen geben: an Seen und Bächen über dem Meer bleibt darüber Fels stehen, sonst stünde das
    /// Wasser an Luft. Anderswo ohne Grenze.
    /// </summary>
    private int CaveTopAt(int x, int z, int water) => water <= Sea ? int.MaxValue : water - (LakeAt(x, z) is null && SinkholeAt(x, z) is null ? StreamSeal : LakeSeal);

    /// <summary>
    /// Höhe des Wassers neben einer gefluteten Säule, wenn es höher steht als hier: bis dorthin fällt es als fließendes Wasser herab. Genau so
    /// ließe der Server es fließen, darum hat er damit keine Arbeit. Sonst 0.
    /// </summary>
    private static int SpillOver(in GroundPatch ground, int lx, int lz)
    {
        int own = ground[lx, lz].Water, over = 0;
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            if (ground[lx + dx, lz + dz] is { Flooded: true } n && n.Water > own) over = System.Math.Max(over, n.Water);
        return over;
    }

    /// <summary>Schnell zieht ein Bach so viele Blöcke vor einer Stufe und hinter ihr.</summary>
    private const double RapidAbove = 16, RapidBelow = 12;

    /// <summary>
    /// Womit eine geflutete Säule gefüllt ist, unter Eis wie im Freien: im Fluss Wasser mit Strömung (<see cref="Streams"/>), im Meer, in Seen und
    /// Tümpeln stehendes.
    /// </summary>
    private ushort StandingWater(int x, int z, int water)
    {
        var river = RiverAt(x, z);
        if (river is { Edge: >= 0 } or { Lake: true } || river.Level != water) return BlockIds.Water;
        if (water == Sea && RawHeight(x, z, out _) <= Sea - 4) return BlockIds.Water; // hier ist der Fluss schon im Meer
        return Streams.Make(river.DirX, river.DirZ, river.Fast);
    }

    /// <summary>Welches Quellwasser an dieser Stelle steht: im Fluss das mit seiner Strömung. Für Wasser, das nach Eis, Schollen oder Reusen zurückkommt.</summary>
    public ushort WaterAt(Math.BlockPos p) =>
        GroundAt(p.X, p.Z) is { Flooded: true } g && p.Y <= g.Water && p.Y > g.Height ? StandingWater(p.X, p.Z, g.Water) : BlockIds.Water;

    /// <summary>Fällt das Wasser neben dieser Säule um eine Stufe oder von einer Stufe hierher? Dort friert es nie zu.</summary>
    private bool WaterFallsAt(int x, int z, int water)
    {
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            if (GroundAt(x + dx, z + dz) is { Flooded: true } g && g.Water != water) return true;
        return false;
    }

    /// <summary>Länge der Sandbänke am Grund (Maß des Rauschens, Blöcke) und ab welchem Wert Sand liegt: auf gut der Hälfte des Grunds.</summary>
    private const double SandBank = 15, SandBankFrom = -0.03;

    /// <summary>
    /// Sand am Grund: nur im breiten, langsamen Unterlauf, in zusammenhängenden Bänken. Sonst liegt überall Kies; einzelne helle Blöcke
    /// dazwischen sähen durch das klare Wasser wie Löcher aus.
    /// </summary>
    private bool SandBankAt(int x, int z, int water) =>
        water <= Sea && RiverAt(x, z).Half >= RiverNavigable && _forest.Noise(x / SandBank, 57.9, z / SandBank) > SandBankFrom;

    // ---------------- Kacheln ----------------

    /// <summary>Gerades Stück eines Laufs in einer Kachel.</summary>
    private readonly record struct RiverPiece(double X, double Z, double Dx, double Dz, double Inverse, double Half, double Grow, double S, double Length, RiverReach Reach)
    {
        public double Edge(double x, double z)
        {
            double px = x - X, pz = z - Z, t = System.Math.Clamp((px * Dx + pz * Dz) * Inverse, 0, 1);
            px -= t * Dx;
            pz -= t * Dz;
            return System.Math.Sqrt(px * px + pz * pz) - Half - t * Grow;
        }
    }


    private sealed record RiverTile(int X, int Z, RiverPiece[] Pieces, RiverPool[] Pools, bool High, bool Stepped)
    {
        /// <summary>Spiegel je Säule in der Rinne, erst gerechnet, wenn der Bach in der Kachel oder dicht daneben eine Stufe hat.</summary>
        public short[]? Levels;

        /// <summary>
        /// Für jedes Viertel eines Viertels der Kante (acht mal acht Säulen) die Nummern der <see cref="Pieces"/>, von denen dort eines das
        /// nächste sein kann. Nummern statt Abschriften: Ein Stück ist 80 Byte groß, das gäbe beim Laden viel Müll.
        /// </summary>
        private readonly int[]?[] _near = new int[16][];

        /// <summary>Bis zu zwei Stücke werden nicht erst ausgesucht.</summary>
        private static readonly int[][] Few = [[], [0], [0, 1]];

        public int[] Near(int x, int z)
        {
            ref var slot = ref _near[(z >> 3 & 3) * 4 + (x >> 3 & 3)];
            return slot ??= Pieces.Length <= 2 ? Few[Pieces.Length] : Nearest((x & ~7) + 3.5, (z & ~7) + 3.5);
        }

        /// <summary>Quer durch acht mal acht Säulen ändert sich der Abstand höchstens um so viel (samt wechselnder Breite), zweimal gerechnet.</summary>
        private const double Spread = 5 * 1.4 * 2;

        private int[] Nearest(double x, double z)
        {
            Span<double> edge = Pieces.Length <= 256 ? stackalloc double[Pieces.Length] : new double[Pieces.Length];
            double most = RiverReachMost + Spread;
            for (int i = 0; i < edge.Length; i++)
            {
                edge[i] = Pieces[i].Edge(x, z);
                most = System.Math.Min(most, edge[i] + Spread);
            }
            int n = 0;
            foreach (double e in edge) if (e <= most) n++;
            int[] near = n == 0 ? [] : new int[n];
            n = 0;
            for (int i = 0; i < edge.Length; i++) if (edge[i] <= most) near[n++] = i;
            return near;
        }
    }

    /// <summary>Kantenlänge der Kacheln, für die die nahen Flussstücke bereitliegen (eine Chunk-Säule), und wie viele gemerkt werden (Zweierpotenz im Quadrat).</summary>
    private const int RiverTileBits = 5, RiverTileSlots = 64;

    private readonly RiverTile?[] _riverTiles = new RiverTile[RiverTileSlots * RiverTileSlots];

    private RiverTile RiverTileAt(int tx, int tz)
    {
        ref var slot = ref _riverTiles[(tz & RiverTileSlots - 1) * RiverTileSlots + (tx & RiverTileSlots - 1)];
        var tile = slot;
        return tile is not null && tile.X == tx && tile.Z == tz ? tile : slot = Distant ? CutRiverTile(tx, tz) : MakeRiverTile(tx, tz);
    }

    /// <summary>Fernland fragt oft nur eine Säule je Kachel. Darum sucht es die Flussstücke für 8 × 8 Kacheln auf einmal, und jede nimmt sich davon ihre.</summary>
    private const int WideRiverBits = 3;

    private readonly RecentCells<(int, int), RiverTile> _wideRivers = new(256);

    /// <summary>Dieselbe Kachel wie <see cref="MakeRiverTile"/>, aus der großen ausgeschnitten, ohne die Stufen im Bach.</summary>
    private RiverTile CutRiverTile(int tx, int tz)
    {
        var key = (tx >> WideRiverBits, tz >> WideRiverBits);
        if (!_wideRivers.TryGet(key, out var wide)) wide = _wideRivers.Keep(key, MakeRiverTile(key.Item1, key.Item2, 1 << RiverTileBits + WideRiverBits));
        if (wide.Pieces.Length == 0 && wide.Pools.Length == 0) return new RiverTile(tx, tz, [], [], false, false);
        const int size = 1 << RiverTileBits;
        const double reach = RiverReachMost + 24, slack = 1e-6;
        double x0 = tx * size - reach - slack, z0 = tz * size - reach - slack, x1 = tx * size + size + reach + slack, z1 = tz * size + size + reach + slack;
        var pieces = Array.FindAll(wide.Pieces, p => System.Math.Max(p.X, p.X + p.Dx) >= x0 && System.Math.Min(p.X, p.X + p.Dx) <= x1 && System.Math.Max(p.Z, p.Z + p.Dz) >= z0 && System.Math.Min(p.Z, p.Z + p.Dz) <= z1);
        var pools = Array.FindAll(wide.Pools, p => p.X + p.Radius * 1.6 > x0 && p.X - p.Radius * 1.6 < x1 && p.Z + p.Radius * 1.6 > z0 && p.Z - p.Radius * 1.6 < z1);
        return new RiverTile(tx, tz, pieces, pools, Array.Exists(pieces, p => p.Reach.From > Sea), false);
    }

    private RiverTile MakeRiverTile(int tx, int tz, int size = 1 << RiverTileBits)
    {
        const double reach = RiverReachMost + 24; // samt halber Breite
        double x0 = tx * size - reach, z0 = tz * size - reach, x1 = tx * size + size + reach, z1 = tz * size + size + reach;
        const double more = RiverCell * 0.62 + 60; // so weit kann ein Lauf von der Strecke zwischen seinen Knoten abweichen, die Knoten von ihrer Mitte dazu
        var pieces = new List<RiverPiece>();
        var pools = new List<RiverPool>();
        bool stepped = false;
        int j0 = (int)System.Math.Floor((z0 - more) / RiverRow) - 1, j1 = (int)System.Math.Floor((z1 + more) / RiverRow) + 1;
        int i0 = (int)System.Math.Floor((x0 - more) / RiverCell) - 1, i1 = (int)System.Math.Floor((x1 + more) / RiverCell) + 1;
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            var k = new Knot(i, j);
            if (PoolOf(k) is { } pool && pool.X + pool.Radius * 1.6 > x0 && pool.X - pool.Radius * 1.6 < x1 && pool.Z + pool.Radius * 1.6 > z0 && pool.Z - pool.Radius * 1.6 < z1) pools.Add(pool);
            if (!Runs(k)) continue;
            var (a, b) = (SiteOf(k), SiteOf(RunOf(k).To));
            if (System.Math.Max(a.X, b.X) + more < x0 || System.Math.Min(a.X, b.X) - more > x1 || System.Math.Max(a.Z, b.Z) + more < z0 || System.Math.Min(a.Z, b.Z) - more > z1) continue;
            var run = ReachOf(k);
            for (int n = 0; n < run.Points.Length - 1; n++)
            {
                var (p, q) = (run.Points[n], run.Points[n + 1]);
                if (System.Math.Max(p.X, q.X) < x0 || System.Math.Min(p.X, q.X) > x1 || System.Math.Max(p.Z, q.Z) < z0 || System.Math.Min(p.Z, q.Z) > z1) continue;
                double dx = q.X - p.X, dz = q.Z - p.Z;
                pieces.Add(new RiverPiece(p.X, p.Z, dx, dz, 1 / System.Math.Max(1e-6, dx * dx + dz * dz), p.Half, q.Half - p.Half, p.S, q.S - p.S, run));
                foreach (var step in run.Steps)
                {
                    if (stepped || step.S < p.S || step.S > q.S) continue;
                    // so weit um die Stufe kann der Spiegel ein anderer sein als weiter weg: quer durch die Rinne, dazu das Auffüllen
                    double t = (step.S - p.S) / System.Math.Max(1e-6, q.S - p.S), sx = p.X + t * dx - x0 - reach, sz = p.Z + t * dz - z0 - reach, near = RiverFill + 4 + 4 * System.Math.Max(p.Half, q.Half);
                    stepped = sx > -near && sx < size + near && sz > -near && sz < size + near;
                }
            }
        }
        return new RiverTile(tx, tz, pieces.ToArray(), pools.ToArray(), pieces.Exists(p => p.Reach.From > Sea), stepped);
    }

    /// <summary>Der nächste Fluss an einer Säule.</summary>
    public RiverSpot RiverAt(int x, int z)
    {
        var river = RawRiverAt(x, z);
        if (river.Edge >= 0 || !river.High || river.Lake) return river;
        const int mask = (1 << RiverTileBits) - 1;
        var tile = RiverTileAt(x >> RiverTileBits, z >> RiverTileBits);
        if (!tile.Stepped) return river;
        int level = (tile.Levels ??= FilledLevels(tile))[(z & mask) << RiverTileBits | x & mask];
        return level == river.Level ? river : river with { Level = level, Bank = level };
    }

    /// <summary>So viele Felder weit wirkt das Auffüllen an Stufen: gut eine Bachbreite.</summary>
    private const int RiverFill = 16;

    /// <summary>
    /// Spiegel aller Säulen einer Kachel: steht das Wasser auf mindestens zwei Seiten höher, stünde es auch hier so hoch
    /// (<c>GameServer.WantedWaterLevel</c>: zwei Quellen machen eine dritte). Ohne das füllte der Server Ecken an Stufen nach. Jeder Durchgang
    /// sieht nur den vorigen; so hängt das Ergebnis nicht davon ab, welche Kachel rechnet.
    /// </summary>
    private short[] FilledLevels(RiverTile tile)
    {
        const int size = 1 << RiverTileBits, wide = size + 2 * RiverFill;
        int x0 = tile.X * size - RiverFill, z0 = tile.Z * size - RiverFill;
        var level = new short[wide * wide];
        for (int z = 0; z < wide; z++)
        for (int x = 0; x < wide; x++)
            level[z * wide + x] = RawRiverAt(x0 + x, z0 + z) is { Edge: < 0, Lake: false } wet ? (short)wet.Level : (short)-1;
        var next = (short[])level.Clone();
        for (int n = 0; n < RiverFill; n++)
        {
            bool changed = false;
            for (int z = 1; z < wide - 1; z++)
            for (int x = 1; x < wide - 1; x++)
            {
                int i = z * wide + x;
                short own = level[i], first = own, second = own;
                if (own < 0) continue;
                foreach (int to in (ReadOnlySpan<int>)[i + 1, i - 1, i + wide, i - wide])
                {
                    short other = level[to];
                    if (other > first) (first, second) = (other, first);
                    else if (other > second) second = other;
                }
                next[i] = second;
                changed |= second != own;
            }
            if (!changed) break;
            Array.Copy(next, level, level.Length);
        }
        var inner = new short[size * size];
        for (int z = 0; z < size; z++) Array.Copy(level, (z + RiverFill) * wide + RiverFill, inner, z * size, size);
        return inner;
    }

    private RiverSpot RawRiverAt(int x, int z)
    {
        var tile = RiverTileAt(x >> RiverTileBits, z >> RiverTileBits);
        if (tile.Pieces.Length == 0 && tile.Pools.Length == 0) return RiverSpot.None;
        var near = tile.Near(x, z);
        if (near.Length == 0 && tile.Pools.Length == 0) return RiverSpot.None;
        var pieces = tile.Pieces;
        double best = RiverReachMost, at = 0;
        int found = -1;
        foreach (int i in near)
        {
            ref readonly var p = ref pieces[i];
            double px = x - p.X, pz = z - p.Z, t = System.Math.Clamp((px * p.Dx + pz * p.Dz) * p.Inverse, 0, 1);
            px -= t * p.Dx;
            pz -= t * p.Dz;
            double half = p.Half + t * p.Grow, far = best + half, d = px * px + pz * pz;
            if (far <= 0 || d >= far * far) continue; // tiefer in einer breiten Rinne, als die schmale hier halb breit ist
            (best, at, found) = (System.Math.Sqrt(d) - half, t, i);
        }
        var spot = RiverSpot.None;
        if (found >= 0)
        {
            ref readonly var p = ref pieces[found];
            double half = p.Half + at * p.Grow, s = p.S + at * p.Length, l = System.Math.Sqrt(p.Dx * p.Dx + p.Dz * p.Dz);
            var reach = p.Reach;
            int level = reach.LevelAt(s, x, z, half * 1.6 + 3);
            spot = new RiverSpot(best, half, level, best < 0 ? level : reach.LevelAlong(s - half - 5), p.Dx / l, p.Dz / l, 1 - SmoothStep(5, 13, System.Math.Abs(s - reach.Ford)), false, tile.High,
                best < 0 && reach.LevelAlong(s - RapidBelow) > reach.LevelAlong(s + RapidAbove));
        }
        foreach (var pool in tile.Pools)
        {
            double dx = x - pool.X, dz = z - pool.Z, d = System.Math.Sqrt(dx * dx + dz * dz);
            if (d > pool.Radius * 1.6 + RiverReachMost) continue;
            double r = pool.Radius, edge = d - r * (1 + _detail.Noise(x / (r * 0.9), pool.Slice, z / (r * 0.9)) * 0.62 + _detail.Noise(x / (r * 0.35), pool.Slice + 0.4, z / (r * 0.35)) * 0.2);
            if (edge < spot.Edge) spot = new RiverSpot(edge, r, Sea, Sea, 0, 0, 0, true, tile.High);
        }
        return spot.Edge < RiverReachMost ? spot : RiverSpot.None;
    }

    /// <summary>
    /// Der Fluss oberhalb einer Stelle: von hier flussaufwärts samt allen Nebenflüssen, etwa alle acht Blöcke eine Stelle, bis der Weg im Wasser
    /// <paramref name="range"/> Blöcke lang ist. Leer, wenn hier (bis <paramref name="near"/> Blöcke neben der Rinne) kein Fluss ist. Billig: das
    /// Netz ist gemerkt, nach Höhen fragt niemand.
    /// </summary>
    public List<RiverPlace> Upstream(int x, int z, int range, double near = 4)
    {
        var found = new List<RiverPlace>();
        RiverReach? reach = null;
        double best = near, from = 0;
        foreach (var p in RiverTileAt(x >> RiverTileBits, z >> RiverTileBits).Pieces)
        {
            double edge = p.Edge(x, z);
            if (edge < best) (best, reach, from) = (edge, p.Reach, p.S + System.Math.Clamp(((x - p.X) * p.Dx + (z - p.Z) * p.Dz) * p.Inverse, 0, 1) * p.Length);
        }
        if (reach is not null) Climb(reach, from, 0);
        return found;

        void Climb(RiverReach at, double s, double way)
        {
            for (int i = at.Points.Length - 1; i >= 0; i--)
            {
                var p = at.Points[i];
                if (p.S > s) continue;
                if (way + s - p.S > range) return;
                found.Add(new RiverPlace((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Z), (int)(way + s - p.S), p.Half));
            }
            for (int n = 0; n < 6; n++)
                if (Beside(at.At, n) is var b && Runs(b) && RunOf(b).To == at.At && ReachOf(b) is var above) Climb(above, above.Points[^1].S, way + s);
        }
    }

    /// <summary>
    /// Blöcke bis zum Rand der nächsten Rinne (auch eines Sees am Ende eines Flusses), in der Rinne negativ; sehr groß, wenn kein Fluss nah ist.
    /// </summary>
    private double RiverValue(int x, int z) => RiverAt(x, z).Edge;

    /// <summary>
    /// Fließt hier ein Fluss oder Bach (in der Rinne)? Für die Waschpfanne und für Wasserräder. Der See am Ende eines Flusses zählt nicht, und
    /// im Meer hört der Fluss auf.
    /// </summary>
    public bool IsRiver(int x, int z) => RiverAt(x, z) is { Edge: < 0, Lake: false } river && (river.Level > Sea || RawHeight(x, z) > Sea - 4);
}
