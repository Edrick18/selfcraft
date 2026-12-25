namespace Selfcraft.Core.Lettering;

/// <summary>Eine Ecke des Umrisses; <paramref name="Sharp"/>: hier knickt er wirklich, sonst läuft er rund durch.</summary>
public readonly record struct OutlineNode(LetterPoint At, bool Sharp);

/// <summary>Zieht das Skelett eines Zeichens mit der Feder eines Schnitts nach und liefert den fertigen Umriss.</summary>
internal static class LetterDrawing
{
    /// <summary>
    /// Umrisse in Tausendsteln der Schriftgröße, noch ohne Luft links und rechts. <paramref name="field"/>: leeres Blatt, danach wieder leer.
    /// <paramref name="again"/>: die zweite Form desselben Zeichens.
    /// </summary>
    public static List<OutlineNode[]> Draw(LetterShape shape, LetterCut cut, StrokeField field, bool again)
    {
        double angle = cut.NibAngle * System.Math.PI / 180, cos = System.Math.Cos(angle), sin = System.Math.Sin(angle);
        // So weit reicht der Abdruck der Feder von ihrer Mitte nach rechts und nach oben
        double halfX = (cut.NibWidth * cos + cut.NibDepth * sin) / 2, halfY = (cut.NibWidth * sin + cut.NibDepth * cos) / 2;
        double width = shape.Width * cut.Stretch;
        int seed = shape.Char + (again ? 7000 : 0);
        for (int i = 0; i < shape.Strokes.Length; i++)
        {
            var stroke = shape.Strokes[i];
            // Jeder Zug ist ein wenig anders geführt, aber immer gleich für dasselbe Zeichen
            double mood = Hash(seed, i, 1) * 2 - 1, tilt = Hash(seed, i, 2) * 2 - 1;
            if (stroke.Solid) Fill(field, stroke, cut);
            else if (stroke.Dot > 0) Dab(field, stroke, cut, angle + tilt * (0.1 + 0.12 * cut.Uneven), 1 + mood * (0.03 + 0.05 * cut.Uneven));
            else Pull(field, stroke, cut, shape.Zone, width, halfX, halfY, angle + tilt * (0.02 + 0.06 * cut.Uneven), stroke.Weight * (1 + mood * (0.01 + 0.07 * cut.Uneven)), seed + i * 17);
        }
        // Das ganze Zeichen steht eine Spur schief und nicht genau auf der Linie
        double lean = (Hash(seed, 0, 3) * 2 - 1) * 0.026 * cut.Uneven, lift = (Hash(seed, 0, 4) * 2 - 1) * 10 * cut.Uneven;
        var contours = new List<OutlineNode[]>();
        foreach (var raw in field.Trace())
        {
            var corners = Corners(raw);
            if (cut.Facet > 0)
            {
                // Kleine Flächen (Tupfen, das Auge im „e“) vertragen nur kleine Schnitte, sonst bleibt von ihnen nichts übrig
                double size = System.Math.Min(corners.Max(p => p.X) - corners.Min(p => p.X), corners.Max(p => p.Y) - corners.Min(p => p.Y));
                corners = Reduce(corners, cut.Facet * System.Math.Min(1, size / 300));
            }
            corners = Rub(Split(corners, cut.Facet > 0 ? 170 : 45), cut.Rough, lean, lift, seed);
            if (corners.Count >= 3) contours.Add(Mark(corners, cut.Facet > 0));
        }
        field.Clear();
        return contours;
    }

    private static void Dab(StrokeField field, ShapeStroke stroke, LetterCut cut, double angle, double scale)
    {
        // Tupfen werden im kräftigen Schnitt größer, aber nicht ganz so sehr wie die Striche
        double half = stroke.Dot / 2 * scale * (1 + (cut.NibWidth / LetterCut.TextNib - 1) * 0.45);
        var nib = Nib(half * 2, half * 1.8, angle);
        var at = stroke.Nodes[0].At with { X = stroke.Nodes[0].At.X * cut.Stretch };
        Span<LetterPoint> corners = stackalloc LetterPoint[nib.Length];
        Print(nib, at, 1, corners);
        field.Add(corners, corners, []);
    }

    private static void Fill(StrokeField field, ShapeStroke stroke, LetterCut cut)
    {
        LetterPoint[] corners = [.. stroke.Nodes.Select(n => n.At with { X = n.At.X * cut.Stretch })];
        field.Add(corners, corners, []);
    }

    private static void Pull(StrokeField field, ShapeStroke stroke, LetterCut cut, LetterZone zone, double width, double halfX, double halfY, double angle, double weight, int seed)
    {
        halfX *= stroke.Weight;
        halfY *= stroke.Weight;
        double top = zone switch { LetterZone.Capital => LetterShapes.Capital, LetterZone.Digit => LetterShapes.Digit, _ => LetterShapes.Small };
        LetterPoint Place(LetterPoint p, bool level, bool upright)
        {
            double x = p.X * cut.Stretch, y = p.Y;
            if (zone == LetterZone.Sign) return new(x, y);
            // Rahmen → Mitte des Strichs: am Rand rückt der Strich um seine halbe Dicke nach innen
            if (!upright) x = halfX + x * (width - 2 * halfX) / width;
            if (!level)
                y = y <= 0 ? halfY + y
                    : y <= top ? halfY + y * (top - 2 * halfY) / top
                    : y - halfY;
            return new(x, y);
        }

        var path = new List<LetterPoint>();
        for (int i = 0; i < stroke.Nodes.Length; i++)
        {
            var node = stroke.Nodes[i];
            var cutHere = i == 0 ? stroke.Start : i == stroke.Nodes.Length - 1 ? stroke.End : StrokeEnd.Pen;
            var to = Place(node.At, cutHere == StrokeEnd.Level, cutHere == StrokeEnd.Upright);
            if (!node.Curve) { path.Add(to); continue; }
            LetterPoint from = path[^1], one = Place(node.Bend1, false, false), two = Place(node.Bend2, false, false);
            int steps = System.Math.Clamp((int)(Far(from, to) / 22), 5, 16);
            for (int s = 1; s <= steps; s++)
            {
                double t = s / (double)steps, u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                path.Add(new(a * from.X + b * one.X + c * two.X + d * to.X, a * from.Y + b * one.Y + c * two.Y + d * to.Y));
            }
        }

        // Ein abgeschnittenes Ende läuft erst über die Schnittkante hinaus
        double over = halfX + halfY;
        double Lean(int end) => (Hash(seed, end, 5) - 0.5) * (0.03 + 0.17 * cut.Uneven);
        StrokeCut first = default, second = default;
        if (stroke.Start != StrokeEnd.Pen) path[0] = Extend(path[0], path[1], stroke.Start, over, Lean(1), out first);
        if (stroke.End != StrokeEnd.Pen) path[^1] = Extend(path[^1], path[^2], stroke.End, over, Lean(2), out second);

        var way = Walk(path, 24);
        double length = 0;
        var along = new double[way.Count];
        for (int i = 1; i < way.Count; i++) along[i] = length += Far(way[i - 1], way[i]);

        var nib = Nib(cut.NibWidth * weight, cut.NibDepth * weight, angle);
        Span<LetterPoint> before = stackalloc LetterPoint[nib.Length], after = stackalloc LetterPoint[nib.Length];
        double Width(int i)
        {
            const double reach = 190;
            double flare = 0;
            if (stroke.Start != StrokeEnd.Pen) flare = System.Math.Max(flare, 1 - along[i] / (reach + over));
            if (stroke.End != StrokeEnd.Pen) flare = System.Math.Max(flare, 1 - (length - along[i]) / (reach + over));
            return 1 + cut.Flare * flare * flare * 1.6;
        }
        Print(nib, way[0], Width(0), before);
        Span<StrokeCut> cuts = stackalloc StrokeCut[2];
        for (int i = 1; i < way.Count; i++)
        {
            Print(nib, way[i], Width(i), after);
            int count = 0;
            if (stroke.Start != StrokeEnd.Pen && along[i - 1] < over * 2.2) cuts[count++] = first;
            if (stroke.End != StrokeEnd.Pen && length - along[i] < over * 2.2) cuts[count++] = second;
            field.Add(before, after, cuts[..count]);
            after.CopyTo(before);
        }
    }

    /// <summary>Verlängert ein Strichende über seinen Punkt hinaus und legt dort die Schnittkante an, ganz leicht schief.</summary>
    private static LetterPoint Extend(LetterPoint end, LetterPoint inner, StrokeEnd kind, double over, double lean, out StrokeCut cut)
    {
        double dx = end.X - inner.X, dy = end.Y - inner.Y, far = System.Math.Sqrt(dx * dx + dy * dy);
        double a = kind == StrokeEnd.Level ? lean : -System.Math.Sign(dx), b = kind == StrokeEnd.Level ? -System.Math.Sign(dy) : 0.12 + lean;
        cut = new StrokeCut(a, b, a * end.X + b * end.Y);
        double stretch = over / System.Math.Max(0.35, kind == StrokeEnd.Level ? System.Math.Abs(dy) / far : System.Math.Abs(dx) / far);
        return new(end.X + dx / far * stretch, end.Y + dy / far * stretch);
    }

    /// <summary>Lange gerade Stücke in kurze Schritte teilen, damit die Feder unterwegs breiter werden kann.</summary>
    private static List<LetterPoint> Walk(List<LetterPoint> path, double step)
    {
        var way = new List<LetterPoint> { path[0] };
        for (int i = 1; i < path.Count; i++)
        {
            int parts = System.Math.Max(1, (int)(Far(path[i - 1], path[i]) / (step * 2)));
            for (int p = 1; p <= parts; p++)
                way.Add(new(path[i - 1].X + (path[i].X - path[i - 1].X) * p / parts, path[i - 1].Y + (path[i].Y - path[i - 1].Y) * p / parts));
        }
        return way;
    }

    /// <summary>Die Feder: ein schräg liegendes Rechteck mit abgenutzten Ecken.</summary>
    private static LetterPoint[] Nib(double width, double depth, double angle)
    {
        double cos = System.Math.Cos(angle), sin = System.Math.Sin(angle), w = width / 2, d = depth / 2, worn = depth * 0.16;
        LetterPoint Turn(double x, double y) => new(x * cos - y * sin, x * sin + y * cos);
        return [Turn(w, d - worn), Turn(w - worn, d), Turn(worn - w, d), Turn(-w, d - worn), Turn(-w, worn - d), Turn(worn - w, -d), Turn(w - worn, -d), Turn(w, worn - d)];
    }

    private static void Print(LetterPoint[] nib, LetterPoint at, double scale, Span<LetterPoint> into)
    {
        for (int i = 0; i < nib.Length; i++) into[i] = new(at.X + nib[i].X * scale, at.Y + nib[i].Y * scale);
    }

    // ---------------- Umriss ----------------

    /// <summary>Nur die Punkte, an denen der Umriss die Richtung ändert; vom Gitter abgeschnittene Ecken werden wieder spitz.</summary>
    private static List<LetterPoint> Corners(List<LetterPoint> raw)
    {
        var line = Reduce(raw, 0.4);
        for (int i = 0; i < line.Count && line.Count > 4; i++)
        {
            int n = line.Count;
            LetterPoint a = line[(i + n - 1) % n], b = line[i], c = line[(i + 1) % n], d = line[(i + 2) % n];
            if (Far(b, c) > StrokeField.Step * 1.5 || Far(a, b) < StrokeField.Step * 2 || Far(c, d) < StrokeField.Step * 2) continue;
            if (Turn(a, b, c) * Turn(b, c, d) <= 0 || !Meet(a, b, d, c, out var tip) || Far(tip, b) > StrokeField.Step * 2 || Far(tip, c) > StrokeField.Step * 2) continue;
            line[i] = tip;
            line.RemoveAt((i + 1) % n);
        }
        return line;
    }

    private static double Far(LetterPoint a, LetterPoint b) => System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Um wie viel (im Bogenmaß, links positiv) der Weg a → b → c bei b abbiegt.</summary>
    private static double Turn(LetterPoint a, LetterPoint b, LetterPoint c)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, vx = c.X - b.X, vy = c.Y - b.Y;
        return System.Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
    }

    /// <summary>Wo sich die Geraden a–b und c–d treffen.</summary>
    private static bool Meet(LetterPoint a, LetterPoint b, LetterPoint c, LetterPoint d, out LetterPoint at)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, vx = d.X - c.X, vy = d.Y - c.Y, det = ux * vy - uy * vx;
        at = default;
        if (System.Math.Abs(det) < 1e-6) return false;
        double t = ((c.X - a.X) * vy - (c.Y - a.Y) * vx) / det;
        at = new(a.X + ux * t, a.Y + uy * t);
        return true;
    }

    /// <summary>Lässt Punkte weg, ohne dass der geschlossene Umriss irgendwo um mehr als <paramref name="off"/> abweicht (Douglas und Peucker).</summary>
    private static List<LetterPoint> Reduce(List<LetterPoint> ring, double off)
    {
        // Zwei Punkte, die sicher bleiben: der am weitesten unten links und der am weitesten davon entfernte
        int first = 0, second = 0;
        for (int i = 1; i < ring.Count; i++) if (ring[i].X + ring[i].Y < ring[first].X + ring[first].Y) first = i;
        for (int i = 1; i < ring.Count; i++) if (Far(ring[i], ring[first]) > Far(ring[second], ring[first])) second = i;
        var keep = new bool[ring.Count];
        keep[first] = keep[second] = true;
        var open = new Stack<(int, int)>();
        open.Push((first, second));
        open.Push((second, first));
        while (open.TryPop(out var part))
        {
            var (from, to) = part;
            LetterPoint a = ring[from], b = ring[to];
            double dx = b.X - a.X, dy = b.Y - a.Y, length = System.Math.Max(1e-9, System.Math.Sqrt(dx * dx + dy * dy)), worst = off;
            int at = -1;
            for (int i = (from + 1) % ring.Count; i != to; i = (i + 1) % ring.Count)
            {
                double far = System.Math.Abs((ring[i].X - a.X) * dy - (ring[i].Y - a.Y) * dx) / length;
                if (far > worst) (worst, at) = (far, i);
            }
            if (at < 0) continue;
            keep[at] = true;
            open.Push((from, at));
            open.Push((at, to));
        }
        var left = new List<LetterPoint>();
        for (int i = 0; i < ring.Count; i++) if (keep[i]) left.Add(ring[i]);
        return left;
    }

    private static List<LetterPoint> Split(List<LetterPoint> ring, double longest)
    {
        var fine = new List<LetterPoint>();
        for (int i = 0; i < ring.Count; i++)
        {
            LetterPoint a = ring[i], b = ring[(i + 1) % ring.Count];
            int parts = (int)System.Math.Ceiling(Far(a, b) / longest);
            for (int p = 0; p < parts; p++) fine.Add(new(a.X + (b.X - a.X) * p / parts, a.Y + (b.Y - a.Y) * p / parts));
        }
        return fine;
    }

    /// <summary>Feste Unruhe: Jede Stelle des Blatts ist ein wenig verschoben, für jedes Zeichen anders.</summary>
    private static List<LetterPoint> Rub(List<LetterPoint> ring, double amount, double lean, double lift, int seed)
    {
        for (int i = 0; i < ring.Count; i++)
        {
            var p = ring[i];
            double x = Noise(p.X / 150, p.Y / 150, seed) * 0.6 + Noise(p.X / 48, p.Y / 48, seed + 1000) * 0.6;
            double y = Noise(p.X / 150, p.Y / 150, seed + 2000) * 0.5 + Noise(p.X / 48, p.Y / 48, seed + 3000) * 0.4;
            ring[i] = new((p.X + p.Y * lean + x * amount) * LetterCut.Size, (p.Y + lift + y * amount) * LetterCut.Size);
        }
        return ring;
    }

    private static OutlineNode[] Mark(List<LetterPoint> ring, bool carved)
    {
        var marked = new OutlineNode[ring.Count];
        for (int i = 0; i < marked.Length; i++)
        {
            double turn = Turn(ring[(i + ring.Count - 1) % ring.Count], ring[i], ring[(i + 1) % ring.Count]);
            marked[i] = new(ring[i], carved || System.Math.Abs(turn) > 0.5);
        }
        return marked;
    }

    /// <summary>Fester Zufall 0..1.</summary>
    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
        }
    }

    /// <summary>Weiches Rauschen von −1 bis 1.</summary>
    private static double Noise(double x, double y, int seed)
    {
        int x0 = (int)System.Math.Floor(x), y0 = (int)System.Math.Floor(y);
        double tx = x - x0, ty = y - y0;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double low = Hash(x0, y0, seed) * (1 - tx) + Hash(x0 + 1, y0, seed) * tx, high = Hash(x0, y0 + 1, seed) * (1 - tx) + Hash(x0 + 1, y0 + 1, seed) * tx;
        return (low * (1 - ty) + high * ty) * 2 - 1;
    }
}
