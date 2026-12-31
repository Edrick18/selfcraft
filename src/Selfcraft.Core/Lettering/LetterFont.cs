namespace Selfcraft.Core.Lettering;

/// <summary>
/// Eine ganze Schrift aus dem gemeinsamen Skelett: zieht jedes Zeichen nach, gibt ihm links und rechts so viel Luft, dass der Text gleichmäßig grau wird,
/// und rückt Paare zusammen, zwischen denen ein Loch klaffte.
/// </summary>
public sealed class LetterFont
{
    /// <summary>Über und unter der Grundlinie so viel Platz wie in der Schrift davor, damit keine Zeile höher wird.</summary>
    public const double Ascent = 1069, Descent = 293;


    private readonly Dictionary<char, int> _index = [];
    private readonly Dictionary<(int, int), double> _kerning = [];

    public LetterCut Cut { get; }
    public IReadOnlyList<FontGlyph> Glyphs { get; }

    public LetterFont(LetterCut cut)
    {
        Cut = cut;
        var chars = LetterShapes.Chars.ToArray();
        // Erst jedes Zeichen einmal, dann die zweiten Formen
        var twice = cut.Twice ? chars.Where(c => char.IsLetter(c) || char.IsAsciiDigit(c)).ToArray() : [];
        var pads = PadGlyphs.All; // Knöpfe des Gamepads: fertig gezeichnet, zwischen den Zeichen und den zweiten Formen
        var glyphs = new FontGlyph[1 + chars.Length + pads.Count + twice.Length];
        var sides = new Sides?[glyphs.Length];
        // Nummer 0 ist das Zeichen für „gibt es nicht“; zu sehen ist es nie, dafür springt die eingebaute Schrift ein
        glyphs[0] = new FontGlyph('\0', [], Blank);
        Parallel.For(1, glyphs.Length, () => new StrokeField(), (i, _, field) =>
        {
            bool again = i > chars.Length + pads.Count;
            if (!again && i > chars.Length)
            {
                glyphs[i] = pads[i - 1 - chars.Length];
                return field;
            }
            var shape = LetterShapes.Find(again ? twice[i - 1 - chars.Length - pads.Count] : chars[i - 1])!;
            glyphs[i] = SetApart(shape, LetterDrawing.Draw(shape, cut, field, again), out sides[i]) with { Again = again };
            return field;
        }, _ => { });
        Glyphs = glyphs;
        for (int i = 1; i <= chars.Length + pads.Count; i++) _index[glyphs[i].Char] = i;
        Kern(sides);
    }

    public FontGlyph? Find(char c) => _index.TryGetValue(c, out int i) ? Glyphs[i] : null;

    /// <summary>Um wie viel <paramref name="right"/> an <paramref name="left"/> heranrückt (negativ: näher).</summary>
    public double Kerning(char left, char right) =>
        _index.TryGetValue(left, out int a) && _index.TryGetValue(right, out int b) ? _kerning.GetValueOrDefault((a, b)) : 0;

    /// <summary>Breite eines Textes in Tausendsteln der Schriftgröße.</summary>
    public double Measure(string text)
    {
        double width = 0;
        for (int i = 0; i < text.Length; i++) width += (Find(text[i])?.Advance ?? 0) + (i > 0 ? Kerning(text[i - 1], text[i]) : 0);
        return width;
    }

    public byte[] ToFile() =>
        TrueTypeWriter.Write("Selfcraft", Cut.Name, Glyphs, [.. _kerning.Select(k => (k.Key.Item1, k.Key.Item2, k.Value))], Ascent, Descent, Cut.NibWidth > LetterCut.TextNib);

    // ---------------- Luft zwischen den Zeichen ----------------

    /// <summary>Breite des Leerzeichens und Höhe eines Bands, in dem der Rand eines Zeichens abgetastet wird.</summary>
    private const double Blank = 255, Band = 20;
    private const int FirstBand = -15, Bands = 65;

    /// <summary>Tiefer als das zählt eine Bucht am Rand eines Zeichens nicht mit.</summary>
    private const double Depth = 120;

    /// <summary>Abstand der Farbe vom Rand des Zeichens je Höhenband, links und rechts; unendlich, wo nichts ist. <paramref name="From"/> bis <paramref name="To"/>: Bänder, in denen es steht.</summary>
    private sealed record Sides(double[] Left, double[] Right, int From, int To, LetterZone Zone);

    private FontGlyph SetApart(LetterShape shape, List<OutlineNode[]> outlines, out Sides? sides)
    {
        sides = null;
        if (outlines.Count == 0) return new FontGlyph(shape.Char, outlines, shape.Width);
        var (low, high) = Edges(outlines);
        double x0 = low.Min(), x1 = high.Max();
        double top = shape.Zone switch { LetterZone.Capital => LetterShapes.Capital, LetterZone.Digit => LetterShapes.Digit, _ => LetterShapes.Small };
        int from = -FirstBand, to = from + (int)(top * LetterCut.Size / Band) - 1;
        if (shape.Zone == LetterZone.Sign)
        {
            from = Array.FindIndex(low, v => v < double.MaxValue);
            to = Array.FindLastIndex(low, v => v < double.MaxValue);
        }
        double left, right;
        if (shape.Zone == LetterZone.Digit) left = right = (Cut.Digit - (x1 - x0)) / 2;
        else if (shape.Zone == LetterZone.Sign) left = right = Cut.Side * shape.Air;
        else
        {
            double hollowLeft = 0, hollowRight = 0;
            for (int b = from; b <= to; b++)
            {
                hollowLeft += System.Math.Min(Depth, low[b] - x0);
                hollowRight += System.Math.Min(Depth, x1 - high[b]);
            }
            left = System.Math.Max(6, Cut.Side - hollowLeft / (to - from + 1) * 0.72);
            right = System.Math.Max(6, Cut.Side - hollowRight / (to - from + 1) * 0.72);
        }
        double advance = shape.Zone == LetterZone.Digit ? Cut.Digit : left + x1 - x0 + right, move = left - x0;
        var moved = outlines.Select(o => o.Select(n => n with { At = n.At with { X = n.At.X + move } }).ToArray()).ToList();
        if (shape.Zone != LetterZone.Digit)
            sides = new Sides([.. low.Select(v => v == double.MaxValue ? 9999 : v + move)], [.. high.Select(v => v == double.MinValue ? 9999 : advance - v - move)], from, to, shape.Zone);
        return new FontGlyph(shape.Char, moved, advance);
    }

    /// <summary>Von wo bis wo in jedem Höhenband Farbe liegt.</summary>
    private static (double[] Low, double[] High) Edges(List<OutlineNode[]> outlines)
    {
        double[] low = new double[Bands], high = new double[Bands];
        Array.Fill(low, double.MaxValue);
        Array.Fill(high, double.MinValue);
        foreach (var outline in outlines)
            for (int i = 0; i < outline.Length; i++)
            {
                LetterPoint a = outline[i].At, b = outline[(i + 1) % outline.Length].At;
                if (a.Y > b.Y) (a, b) = (b, a);
                int first = (int)System.Math.Floor(a.Y / Band), last = (int)System.Math.Floor(b.Y / Band);
                for (int band = first; band <= last; band++)
                {
                    double t0 = b.Y == a.Y ? 0 : System.Math.Clamp((band * Band - a.Y) / (b.Y - a.Y), 0, 1), t1 = b.Y == a.Y ? 1 : System.Math.Clamp(((band + 1) * Band - a.Y) / (b.Y - a.Y), 0, 1);
                    double p = a.X + (b.X - a.X) * t0, q = a.X + (b.X - a.X) * t1;
                    int at = band - FirstBand;
                    low[at] = System.Math.Min(low[at], System.Math.Min(p, q));
                    high[at] = System.Math.Max(high[at], System.Math.Max(p, q));
                }
            }
        return (low, high);
    }

    /// <summary>
    /// Unterschneidung: Der mittlere Weißraum eines Paars soll so groß sein wie zwischen „n“ und „o“. Nur auffällige Paare werden bewegt.
    /// </summary>
    private void Kern(Sides?[] sides)
    {
        var near = new Sides?[sides.Length];
        for (int i = 0; i < sides.Length; i++)
            if (sides[i] is { } s) near[i] = s with { Left = Blur(s.Left), Right = Blur(s.Right) };
        double cap = Cut.Side * 2 + 75, wanted = 0;
        // Buchstaben untereinander, dazu Punkt, Komma und Anführungszeichen; alles andere behält seinen Platz
        static bool Moves(char c) => char.IsLetter(c) || c is '.' or ',' or '…' or '„' or '“' or '”' or '‚' or '‘' or '’';
        (double Mean, double Least) Gap(Sides a, Sides b)
        {
            int from = System.Math.Min(a.From, b.From), to = System.Math.Min(a.To, b.To);
            if (a.Zone == LetterZone.Sign || b.Zone == LetterZone.Sign) (from, to) = (System.Math.Max(a.From, b.From), System.Math.Min(a.To, b.To));
            double sum = 0, least = double.MaxValue;
            for (int i = from; i <= to; i++) sum += System.Math.Min(cap, a.Right[i] + b.Left[i]);
            for (int i = 0; i < Bands; i++) least = System.Math.Min(least, a.Right[i] + b.Left[i]);
            return (to < from ? wanted : sum / (to - from + 1), least);
        }
        wanted = (Gap(near[_index['n']]!, near[_index['o']]!).Mean + Gap(near[_index['o']]!, near[_index['n']]!).Mean) / 2;
        int[] moving = [.. Enumerable.Range(1, near.Length - 1).Where(i => near[i] is not null && !Glyphs[i].Again && Moves(Glyphs[i].Char))];
        // Die zweite Form rückt so weit wie die erste
        var second = Enumerable.Range(1, near.Length - 1).Where(i => Glyphs[i].Again).ToDictionary(i => _index[Glyphs[i].Char]);
        foreach (int l in moving)
        foreach (int r in moving)
        {
            Sides a = near[l]!, b = near[r]!;
            var (mean, least) = Gap(a, b);
            double by = (wanted - mean) * 0.85;
            by = System.Math.Clamp(by, -100, 30);
            // Zu nah darf sich nichts kommen
            by = System.Math.Max(by, Cut.Side * 0.55 - least);
            if (System.Math.Abs(by) < 12) continue;
            by = System.Math.Clamp(by, -100, 45);
            _kerning[(l, r)] = by;
            bool more = second.TryGetValue(l, out int l2), also = second.TryGetValue(r, out int r2);
            if (more) _kerning[(l2, r)] = by;
            if (also) _kerning[(l, r2)] = by;
            if (more && also) _kerning[(l2, r2)] = by;
        }
    }

    /// <summary>Auch was schräg darüber oder darunter steht, ist nah.</summary>
    private static double[] Blur(double[] side)
    {
        var near = new double[Bands];
        for (int b = 0; b < Bands; b++)
        {
            near[b] = side[b];
            for (int k = System.Math.Max(0, b - 6); k <= System.Math.Min(Bands - 1, b + 6); k++) near[b] = System.Math.Min(near[b], side[k] + System.Math.Abs(k - b) * Band * 0.9);
        }
        return near;
    }
}
