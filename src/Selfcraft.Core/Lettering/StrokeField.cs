namespace Selfcraft.Core.Lettering;

/// <summary>Ein Punkt auf dem Blatt, y nach oben, die Grundlinie liegt bei 0.</summary>
public readonly record struct LetterPoint(double X, double Y);

/// <summary>Schnittkante eines Strichs: Farbe bleibt nur, wo A·x + B·y ≥ C ist.</summary>
internal readonly record struct StrokeCut(double A, double B, double C);

/// <summary>
/// Legt viele kleine Federabdrücke zu einer Fläche zusammen und zieht deren Umriss nach. Gemerkt wird je Gitterlinie, von wo bis wo Farbe liegt; die Grenzen
/// sind genau, deshalb treppt der Umriss nicht, und überlappende Striche ergeben von selbst eine einzige Fläche.
/// </summary>
internal sealed class StrokeField
{
    public const double Step = 5;
    private const int Left = -80, Bottom = -90, Columns = 360, Rows = 330;

    private readonly List<(double From, double To)>[] _rows = Lists(Rows), _columns = Lists(Columns);
    // benutzter Teil des Blatts
    private int _row0 = Rows, _row1, _column0 = Columns, _column1;
    private readonly bool[] _ink = new bool[Rows * Columns];
    private readonly double[] _lowX = new double[Rows], _highX = new double[Rows], _lowY = new double[Columns], _highY = new double[Columns];

    private static List<(double, double)>[] Lists(int count)
    {
        var lists = new List<(double, double)>[count];
        for (int i = 0; i < count; i++) lists[i] = [];
        return lists;
    }

    /// <summary>Leeres Blatt für das nächste Zeichen.</summary>
    public void Clear()
    {
        for (int r = _row0; r <= _row1; r++)
        {
            _rows[r].Clear();
            Array.Clear(_ink, r * Columns + _column0, _column1 - _column0 + 1);
        }
        for (int c = _column0; c <= _column1; c++) _columns[c].Clear();
        (_row0, _row1, _column0, _column1) = (Rows, 0, Columns, 0);
    }

    /// <summary>Alles, was die Feder auf dem Weg von einer Stelle zur nächsten überstreicht: <paramref name="a"/> und <paramref name="b"/> sind ihre Ecken davor und danach.</summary>
    public void Add(ReadOnlySpan<LetterPoint> a, ReadOnlySpan<LetterPoint> b, ReadOnlySpan<StrokeCut> cuts)
    {
        double left = double.MaxValue, right = double.MinValue, low = double.MaxValue, high = double.MinValue;
        for (int i = 0; i < a.Length; i++)
        {
            left = System.Math.Min(left, System.Math.Min(a[i].X, b[i].X));
            right = System.Math.Max(right, System.Math.Max(a[i].X, b[i].X));
            low = System.Math.Min(low, System.Math.Min(a[i].Y, b[i].Y));
            high = System.Math.Max(high, System.Math.Max(a[i].Y, b[i].Y));
        }
        int row0 = (int)System.Math.Ceiling(low / Step), row1 = (int)System.Math.Floor(high / Step);
        int column0 = (int)System.Math.Ceiling(left / Step), column1 = (int)System.Math.Floor(right / Step);
        (_row0, _row1) = (System.Math.Min(_row0, row0 - Bottom), System.Math.Max(_row1, row1 - Bottom));
        (_column0, _column1) = (System.Math.Min(_column0, column0 - Left), System.Math.Max(_column1, column1 - Left));
        for (int r = row0; r <= row1; r++) (_lowX[r - Bottom], _highX[r - Bottom]) = (double.MaxValue, double.MinValue);
        for (int c = column0; c <= column1; c++) (_lowY[c - Left], _highY[c - Left]) = (double.MaxValue, double.MinValue);
        // Beide Abdrücke haben dieselbe Form, also spannen ihre Kanten und die Wege der Ecken schon die ganze überstrichene Fläche auf
        for (int i = 0; i < a.Length; i++)
        {
            int next = (i + 1) % a.Length;
            Edge(a[i], a[next]);
            Edge(b[i], b[next]);
            Edge(a[i], b[i]);
        }
        for (int r = row0; r <= row1; r++)
        {
            double y = r * Step, from = _lowX[r - Bottom], to = _highX[r - Bottom];
            foreach (var cut in cuts) Trim(cut.A, cut.C - cut.B * y, ref from, ref to);
            if (from < to) _rows[r - Bottom].Add((from, to));
        }
        for (int c = column0; c <= column1; c++)
        {
            double x = c * Step, from = _lowY[c - Left], to = _highY[c - Left];
            foreach (var cut in cuts) Trim(cut.B, cut.C - cut.A * x, ref from, ref to);
            if (from < to) _columns[c - Left].Add((from, to));
        }
    }

    /// <summary>Nimmt von der Strecke weg, wo <paramref name="slope"/> · t kleiner als <paramref name="least"/> ist.</summary>
    private static void Trim(double slope, double least, ref double from, ref double to)
    {
        if (System.Math.Abs(slope) < 1e-9) { if (least > 0) to = from; }
        else if (slope > 0) from = System.Math.Max(from, least / slope);
        else to = System.Math.Min(to, least / slope);
    }

    /// <summary>Merkt sich, wo die Strecke die Gitterlinien schneidet.</summary>
    private void Edge(LetterPoint p, LetterPoint q)
    {
        Scan(_lowX, _highX, Bottom, p.Y, p.X, q.Y, q.X);
        Scan(_lowY, _highY, Left, p.X, p.Y, q.X, q.Y);
    }

    /// <summary>Alle Linien zwischen <paramref name="t0"/> und <paramref name="t1"/>; auf dem Weg läuft der Wert von <paramref name="v0"/> nach <paramref name="v1"/>.</summary>
    private static void Scan(double[] low, double[] high, int offset, double t0, double v0, double t1, double v1)
    {
        if (t0 > t1) (t0, v0, t1, v1) = (t1, v1, t0, v0);
        int line = (int)System.Math.Ceiling(t0 / Step), last = (int)System.Math.Floor(t1 / Step);
        if (line > last) return;
        double slope = t1 == t0 ? 0 : (v1 - v0) / (t1 - t0), v = v0 + (line * Step - t0) * slope, step = slope * Step;
        for (int i = line - offset; i <= last - offset; i++, v += step)
        {
            if (v < low[i]) low[i] = v;
            if (v > high[i]) high[i] = v;
        }
        if (t1 != t0) return;
        low[line - offset] = System.Math.Min(low[line - offset], v1);
        high[line - offset] = System.Math.Max(high[line - offset], v1);
    }

    /// <summary>Alle Umrisse der Fläche, außen mit dem Uhrzeiger und Löcher dagegen, wie es eine Schriftdatei will.</summary>
    public List<List<LetterPoint>> Trace()
    {
        for (int c = _column0; c <= _column1; c++) Join(_columns[c]);
        for (int r = _row0; r <= _row1; r++)
        {
            Join(_rows[r]);
            foreach (var (from, to) in _rows[r])
                for (int c = (int)System.Math.Ceiling(from / Step); c * Step <= to; c++) _ink[r * Columns + c - Left] = true;
        }

        // Von jeder Gitterkante, die der Umriss schneidet, zur nächsten: waagerechte Kanten zuerst, dann senkrechte; die Farbe liegt immer rechts
        var next = new Dictionary<int, int>();
        const int upright = Rows * Columns;
        for (int r = _row0 - 1; r <= _row1; r++)
        {
            int at = r * Columns + _column0 - 1, end = r * Columns + _column1;
            // Ecken des Felds: a unten links, b unten rechts, d oben links, e oben rechts
            for (bool a = _ink[at], d = _ink[at + Columns], b, e; at <= end; at++, a = b, d = e)
            {
                b = _ink[at + 1];
                e = _ink[at + Columns + 1];
                if (a == b && a == d && a == e) continue;
                int kind = (a ? 1 : 0) | (b ? 2 : 0) | (e ? 4 : 0) | (d ? 8 : 0);
                int south = at, north = at + Columns, west = upright + at, east = upright + at + 1;
                switch (kind)
                {
                    case 1: next[west] = south; break;
                    case 2: next[south] = east; break;
                    case 3: next[west] = east; break;
                    case 4: next[east] = north; break;
                    case 5: next[west] = south; next[east] = north; break;
                    case 6: next[south] = north; break;
                    case 7: next[west] = north; break;
                    case 8: next[north] = west; break;
                    case 9: next[north] = south; break;
                    case 10: next[south] = east; next[north] = west; break;
                    case 11: next[north] = east; break;
                    case 12: next[east] = west; break;
                    case 13: next[east] = south; break;
                    case 14: next[south] = west; break;
                }
            }
        }
        var contours = new List<List<LetterPoint>>();
        while (next.Count > 0)
        {
            var contour = new List<LetterPoint>();
            int start = next.Keys.First(), edge = start;
            while (next.Remove(edge, out int to))
            {
                contour.Add(Crossing(edge));
                edge = to;
            }
            contours.Add(contour);
        }
        return contours;
    }

    /// <summary>Wo genau der Umriss die Gitterkante schneidet.</summary>
    private LetterPoint Crossing(int edge)
    {
        bool upright = edge >= Rows * Columns;
        if (upright) edge -= Rows * Columns;
        int c = edge % Columns, r = edge / Columns;
        double x = (c + Left) * Step, y = (r + Bottom) * Step;
        double low = upright ? y : x;
        foreach (var (from, to) in upright ? _columns[c] : _rows[r])
        {
            if (from >= low && from <= low + Step) return upright ? new(x, from) : new(from, y);
            if (to >= low && to <= low + Step) return upright ? new(x, to) : new(to, y);
        }
        return upright ? new(x, y + Step / 2) : new(x + Step / 2, y);
    }

    private static void Join(List<(double From, double To)> spans)
    {
        if (spans.Count < 2) return;
        spans.Sort();
        int last = 0;
        for (int i = 1; i < spans.Count; i++)
        {
            if (spans[i].From <= spans[last].To + 0.01) spans[last] = (spans[last].From, System.Math.Max(spans[last].To, spans[i].To));
            else spans[++last] = spans[i];
        }
        spans.RemoveRange(last + 1, spans.Count - last - 1);
    }
}
