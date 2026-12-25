namespace Selfcraft.Core.Lettering;

/// <summary>Ein Wort aus den Umrissen einer <see cref="LetterFont"/> auf ein Raster übertragen, etwa für Buchstaben aus kleinen Würfeln.</summary>
public static class LetterGrid
{
    private const int Samples = 3, Bend = 4; // Proben je Kästchen und Achse; Stücke je Bogen

    /// <summary>
    /// Gefüllte Kästchen als [Spalte, Zeile], Zeile 0 ist die unterste; ringsum ist nichts leer. <paramref name="cell"/>: Kantenlänge eines Kästchens und
    /// <paramref name="air"/>: zusätzlicher Abstand zwischen den Buchstaben, beides in Tausendsteln der Schriftgröße.
    /// </summary>
    public static bool[,] Of(LetterFont font, string text, double cell, double air)
    {
        var filled = new HashSet<(int X, int Y)>();
        double pen = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (font.Find(text[i]) is not { } glyph) continue;
            if (i > 0) pen += font.Kerning(text[i - 1], text[i]) + air;
            var lines = glyph.Outlines.Select(Flat).ToArray();
            if (lines.Length > 0)
            {
                var all = lines.SelectMany(l => l).ToArray();
                int x0 = Cell(pen + all.Min(p => p.X)), x1 = Cell(pen + all.Max(p => p.X)), y0 = Cell(all.Min(p => p.Y)), y1 = Cell(all.Max(p => p.Y));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int hits = 0;
                    for (int k = 0; k < Samples * Samples; k++)
                        if (Inside(lines, (x + (k % Samples + 0.5) / Samples) * cell - pen, (y + (k / Samples + 0.5) / Samples) * cell)) hits++;
                    if (hits * 2 > Samples * Samples) filled.Add((x, y));
                }
            }
            pen += glyph.Advance;
        }
        if (filled.Count == 0) return new bool[0, 0];
        int left = filled.Min(c => c.X), low = filled.Min(c => c.Y);
        var grid = new bool[filled.Max(c => c.X) - left + 1, filled.Max(c => c.Y) - low + 1];
        foreach (var (x, y) in filled) grid[x - left, y - low] = true;
        return grid;

        int Cell(double v) => (int)System.Math.Floor(v / cell);
    }

    /// <summary>Umriss als Vieleck; weiche Punkte ziehen die Linie an wie in der Schriftdatei, zwischen zweien liegt ein Punkt auf der Mitte.</summary>
    private static List<LetterPoint> Flat(OutlineNode[] outline)
    {
        var line = new List<LetterPoint>();
        for (int i = 0; i < outline.Length; i++)
        {
            var node = outline[i];
            if (node.Sharp)
            {
                line.Add(node.At);
                continue;
            }
            var from = On(outline[(i + outline.Length - 1) % outline.Length], node);
            var to = On(outline[(i + 1) % outline.Length], node);
            for (int k = 0; k <= Bend; k++)
            {
                double t = k / (double)Bend, u = 1 - t;
                line.Add(new(u * u * from.X + 2 * u * t * node.At.X + t * t * to.X, u * u * from.Y + 2 * u * t * node.At.Y + t * t * to.Y));
            }
        }
        return line;

        static LetterPoint On(OutlineNode next, OutlineNode node) => next.Sharp ? next.At : new((next.At.X + node.At.X) / 2, (next.At.Y + node.At.Y) / 2);
    }

    private static bool Inside(List<LetterPoint>[] lines, double x, double y)
    {
        int winding = 0;
        foreach (var line in lines)
            for (int i = 0; i < line.Count; i++)
            {
                LetterPoint a = line[i], b = line[(i + 1) % line.Count];
                if (a.Y <= y == b.Y <= y) continue;
                if (a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X) > x) winding += b.Y > a.Y ? 1 : -1;
            }
        return winding != 0;
    }
}
