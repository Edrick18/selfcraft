namespace Selfcraft.Core.Client;

/// <summary>Rechteck auf dem Bild, in Bildpunkten von links oben.</summary>
public readonly record struct ScreenRect(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;

    /// <summary>So viel Fläche haben beide gemeinsam.</summary>
    public float Shared(ScreenRect o) => MathF.Max(0, MathF.Min(Right, o.Right) - MathF.Max(X, o.X)) * MathF.Max(0, MathF.Min(Bottom, o.Bottom) - MathF.Max(Y, o.Y));

    /// <summary>Kommen sich beide näher als <paramref name="gap"/>? Ein halber Bildpunkt Rundung zählt nicht.</summary>
    public bool Near(ScreenRect o, float gap) => X < o.Right + gap - 0.5f && o.X < Right + gap - 0.5f && Y < o.Bottom + gap - 0.5f && o.Y < Bottom + gap - 0.5f;
}

/// <summary>
/// Ein offenes Nebenfenster. <paramref name="Sizes"/>: seine Größe je Spaltenzahl, die breiteste zuerst, unverkleinert. <paramref name="Share"/>: Platz,
/// den der Spieler gewählt hat (Anteil des freien Bilds); mit <paramref name="Wish"/> stammt er vom letzten Mal und gilt nur, wenn dort weder ein
/// anderes Nebenfenster noch das große steht. <paramref name="Now"/>: wo es gerade steht und in welcher der Größen, null bei einem neuen.
/// </summary>
public sealed record SideWindow((float W, float H)[] Sizes, (float X, float Y)? Share = null, bool Wish = false, (ScreenRect At, int Size)? Now = null);

/// <summary>Das große Fenster: Größe in vollem Maß, wie stark es höchstens gezeigt wird, sein Platz, falls der Spieler ihn gewählt hat, und was darin wichtig ist.</summary>
public sealed record MainWindow(float W, float H, float Fit = 1, (float X, float Y)? Share = null, ScreenRect[]? Dear = null);

/// <summary>
/// So stehen die Fenster: Maßstab für alle, die linke obere Ecke des großen und je Nebenfenster Platz, Größe und ob es dort bleiben soll, weil der Spieler
/// es so wollte. <paramref name="Clear"/>: Keines verdeckt etwas, wofür der Spieler nicht selbst gesorgt hat.
/// </summary>
public sealed record WindowPlan(float Scale, float MainX, float MainY, (ScreenRect At, int Size, bool Chosen)[] Sides, bool Clear);

/// <summary>
/// Sucht jedem Nebenfenster einen freien Platz neben dem Inventar. Was der Spieler verschoben hat, bleibt stehen, der Rest ordnet sich darum: Zuerst rückt
/// das große Fenster nach rechts, dann werden die Nebenfenster schmaler und höher, erst zuletzt alles zusammen kleiner. Was schon steht, bewegt sich nur,
/// wenn es sonst nicht geht. Ohne Godot, damit es sich testen lässt; Zahlen vorläufig von Claude.
/// </summary>
public static class WindowSpots
{
    public const float Edge = 8, Gap = 8;

    /// <summary>So weit darf alles kleiner werden, bevor Fenster übereinander liegen: Ein Feld misst dann noch 36 Punkte.</summary>
    public static readonly float[] Scales = [1, 0.95f, 0.9f, 0.85f, 0.8f, 0.75f, 0.7f];

    /// <summary>Spalten eines Nebenfensters mit so vielen gleichen Feldern, wenn genug Platz ist: Truhe vier, 36 Felder neun, wie in Vintage Story.</summary>
    public static int SideColumns(int slots) => slots <= 4 ? System.Math.Max(1, slots) : slots <= 16 ? 4 : slots <= 24 ? 6 : slots % 9 == 0 ? 9 : 8;

    /// <summary>Spalten im großen Fenster über dem Gepäck: höchstens <paramref name="most"/>, möglichst lauter volle Reihen.</summary>
    public static int MainColumns(int slots, int most)
    {
        for (int columns = most; columns > most / 2; columns--)
            if (slots % columns == 0) return columns;
        return most;
    }

    public static WindowPlan Arrange(float wide, float high, MainWindow main, IReadOnlyList<SideWindow> sides, float scaleNow = 1)
    {
        foreach (float s in Scales)
        {
            var room = new Search(wide, high, main, sides, s, scaleNow);
            if (s <= scaleNow && s > scaleNow - 0.01f && room.Find(keep: true) is { } same) return same;
            if (room.Find(keep: false) is { } plan) return plan;
        }
        // Es passt nicht: so wenig wie möglich verdecken, Gepäck, Rüstung und Figur am wenigsten
        return Scales.Select(s => new Search(wide, high, main, sides, s, scaleNow).Least()).MinBy(p => p.Cost).Plan;
    }

    /// <summary>Wo ein Fenster dieser Größe steht, wenn es <paramref name="share"/> des freien Platzes links und über sich hat.</summary>
    public static ScreenRect AtShare(float wide, float high, float w, float h, (float X, float Y) share) =>
        new(Edge + MathF.Max(0, wide - w - 2 * Edge) * share.X, Edge + MathF.Max(0, high - h - 2 * Edge) * share.Y, w, h);

    /// <summary>Die Suche bei einem Maßstab.</summary>
    private sealed class Search
    {
        private readonly float _wide, _high, _scale, _mainW, _mainH, _mainY;
        private readonly MainWindow _main;
        private readonly IReadOnlyList<SideWindow> _sides;
        private readonly bool _same; // derselbe Maßstab wie eben: Was steht, darf stehen bleiben
        private readonly bool[] _chosen;
        private readonly Dictionary<int, List<int[]>> _orders = []; // je Auswahl von Fenstern die Reihenfolgen, die sich unterscheiden

        public Search(float wide, float high, MainWindow main, IReadOnlyList<SideWindow> sides, float scale, float scaleNow)
        {
            (_wide, _high, _main, _sides, _scale) = (wide, high, main, sides, scale);
            _same = MathF.Abs(scale - scaleNow) < 0.01f;
            float k = MathF.Min(main.Fit, scale);
            (_mainW, _mainH) = (main.W * k, main.H * k);
            _mainY = main.Share is { } share ? AtShare(wide, high, _mainW, _mainH, share).Y : MathF.Max(0, (high - _mainH) / 2);
            _chosen = new bool[sides.Count];
            for (int i = 0; i < sides.Count; i++) _chosen[i] = sides[i].Share is { } at && (!sides[i].Wish || IsFree(i, at));
        }

        /// <summary>Ist der Platz vom letzten Mal noch frei? Vom großen Fenster genügt es, wenn es ausweichen kann; kommen zwei zugleich dorthin, bekommt ihn das erste.</summary>
        private bool IsFree(int side, (float X, float Y) share)
        {
            for (int o = 0; o < _sides.Count; o++)
            {
                if (o == side) continue;
                var there = _sides[o].Now?.At ?? (_sides[o].Share is { } s && (!_sides[o].Wish || o < side && _chosen[o]) ? Shared(o, 0, s) : null);
                if (there is { } taken && Shared(side, 0, share).Near(taken, 0)) return false;
            }
            return MainSpots().Exists(x => Enumerable.Range(0, _sides[side].Sizes.Length).Any(k => !Shared(side, k, share).Near(MainAt(x), 0)));
        }

        private (float W, float H) Size(int side, int size) => (_sides[side].Sizes[size].W * _scale, _sides[side].Sizes[size].H * _scale);

        private ScreenRect Shared(int side, int size, (float X, float Y) share)
        {
            var (w, h) = Size(side, size);
            return AtShare(_wide, _high, w, h, share);
        }

        private ScreenRect MainAt(float x) => new(x, _mainY, _mainW, _mainH);

        /// <summary>Wo das große Fenster stehen kann: in der Mitte, sonst so wenig wie möglich weiter rechts.</summary>
        private List<float> MainSpots()
        {
            if (_main.Share is { } share) return [AtShare(_wide, _high, _mainW, _mainH, share).X];
            float home = MathF.Max(0, (_wide - _mainW) / 2), last = MathF.Max(home, _wide - Edge - _mainW);
            var stops = _sides.SelectMany((v, i) => Enumerable.Range(0, v.Sizes.Length).Select(k => Edge + Size(i, k).W + Gap));
            if (_same) stops = stops.Concat(_sides.Where(v => v.Now is not null).Select(v => v.Now!.Value.At.Right + Gap));
            return [.. stops.Append(home).Append(last).Where(x => x >= home && x <= last).Distinct().Order()];
        }

        public WindowPlan? Find(bool keep)
        {
            // Jedes Fenster braucht zu zwei Seiten einen Abstand; ist die Fläche schon zu klein, muss niemand suchen
            float least = (_mainW + Gap) * (_mainH + Gap) + _sides.Select((v, i) => Enumerable.Range(0, v.Sizes.Length).Min(k => (Size(i, k).W + Gap) * (Size(i, k).H + Gap))).Sum();
            if (!Array.Exists(_chosen, c => c) && least > (_wide - 2 * Edge + Gap) * (_high - 2 * Edge + Gap)) return null;
            var spots = MainSpots();
            foreach (bool touching in new[] { false, true }) // über das große Fenster geschoben: Das hat der Spieler so gewollt
            {
                // passt es weder in der Mitte noch ganz rechts, dann auch nicht dazwischen: Das spart die lange Suche, wenn es zu eng ist
                if (spots.Count > 2 && With(spots[0], touching, keep) is null && With(spots[^1], touching, keep) is null) continue;
                foreach (float x in spots)
                    if (With(x, touching, keep) is { } plan) return plan;
            }
            return null;
        }

        private WindowPlan? With(float x, bool touching, bool keep)
        {
            var main = MainAt(x);
            var at = Standing(main, keep);
            for (int i = 0; i < at.Length; i++)
                if (at[i] is { } there && (_chosen[i] ? !touching && there.At.Near(main, 0) : there.At.Near(main, Gap / 2))) return null;
            return Fill(main, at) is { } done ? new WindowPlan(_scale, x, _mainY, [.. done.Select((p, i) => (p.At, p.Size, _chosen[i]))], true) : null;
        }

        /// <summary>Was schon feststeht: vom Spieler Verschobenes und, wenn nichts umgeräumt wird, alles andere Offene.</summary>
        private (ScreenRect At, int Size)?[] Standing(ScreenRect main, bool keep)
        {
            var at = new (ScreenRect At, int Size)?[_sides.Count];
            for (int i = 0; i < at.Length; i++)
            {
                var v = _sides[i];
                if (_chosen[i])
                {
                    int size = v.Now?.Size ?? System.Math.Max(0, Array.FindIndex([.. Enumerable.Range(0, v.Sizes.Length)], k => !Shared(i, k, v.Share!.Value).Near(main, 0)));
                    at[i] = _same && v.Now is { } now ? now : (Shared(i, size, v.Share!.Value), size);
                }
                else if (keep) at[i] = v.Now;
            }
            return at;
        }

        /// <summary>Den übrigen Fenstern Platz suchen: erst breit, dann schmal, in jeder Reihenfolge; null, wenn eines nicht passt.</summary>
        private (ScreenRect At, int Size)[]? Fill(ScreenRect main, (ScreenRect At, int Size)?[] standing)
        {
            int[] open = [.. Enumerable.Range(0, standing.Length).Where(i => standing[i] is null)];
            if (open.Length == 0) return [.. standing.Select(p => p!.Value)];
            int which = open.Aggregate(0, (bits, i) => bits | 1 << i);
            var orders = _orders.TryGetValue(which, out var known) ? known : _orders[which] = [.. Orders(open).DistinctBy(o => string.Join('|', o.Select(i => string.Join(',', _sides[i].Sizes))))];
            int most = open.Max(i => _sides[i].Sizes.Length);
            for (int first = 0; first < most; first++)
                foreach (float top in new[] { main.Y, Edge })
                    foreach (var order in orders)
                    {
                        var at = ((ScreenRect At, int Size)?[])standing.Clone();
                        if (Array.TrueForAll(order, i => (at[i] = Free(i, first, top, main, at)) is not null)) return [.. at.Select(p => p!.Value)];
                    }
            return null;
        }

        private static IEnumerable<int[]> Orders(int[] of) =>
            of.Length <= 1 ? [of] : of.SelectMany((x, i) => Orders([.. of.Where((_, k) => k != i)]).Select(rest => (int[])[x, .. rest]));

        /// <summary>Die freie Stelle, die am nächsten links neben dem großen Fenster liegt.</summary>
        private (ScreenRect At, int Size)? Free(int side, int first, float top, ScreenRect main, (ScreenRect At, int Size)?[] standing)
        {
            var taken = standing.Where(p => p is not null).Select(p => p!.Value.At).Append(main).ToList();
            for (int size = System.Math.Min(first, _sides[side].Sizes.Length - 1); size < _sides[side].Sizes.Length; size++)
            {
                ScreenRect? best = null;
                float near = float.MaxValue;
                foreach (var at in Around(side, size, top, taken))
                {
                    float far = (at.X - Edge) * (at.X - Edge) + (at.Y - top) * (at.Y - top);
                    if (far >= near) continue;
                    bool free = true;
                    foreach (var o in taken) if (o.Near(at, Gap)) { free = false; break; }
                    if (!free) continue;
                    (best, near) = (at, far);
                }
                if (best is { } spot) return (spot, size);
            }
            return null;
        }

        /// <summary>Alle Stellen am Rand des Bilds und an den Kanten der anderen Fenster, die ganz im Bild liegen.</summary>
        private IEnumerable<ScreenRect> Around(int side, int size, float top, List<ScreenRect> others)
        {
            var (w, h) = Size(side, size);
            float lastX = MathF.Max(Edge, _wide - Edge - w), lastY = MathF.Max(Edge, _high - Edge - h);
            List<float> xs = [Edge, lastX], ys = [Edge, lastY];
            void Add(List<float> to, float v, float last)
            {
                if (v >= Edge && v <= last && !to.Contains(v)) to.Add(v);
            }
            Add(ys, top, lastY);
            foreach (var o in others)
            {
                foreach (float x in (ReadOnlySpan<float>)[o.X, o.Right + Gap, o.X - Gap - w, o.Right - w]) Add(xs, x, lastX);
                foreach (float y in (ReadOnlySpan<float>)[o.Y, o.Bottom + Gap, o.Y - Gap - h, o.Bottom - h]) Add(ys, y, lastY);
            }
            foreach (float y in ys)
                foreach (float x in xs) yield return new ScreenRect(x, y, w, h);
        }

        /// <summary>Kein Platz: die Anordnung, die am wenigsten verdeckt. Kleiner zu werden kostet auch etwas, sonst schrumpfte alles, ohne dass es viel hülfe.</summary>
        public (float Cost, WindowPlan Plan) Least()
        {
            float k = MathF.Min(_main.Fit, _scale);
            (float, WindowPlan)? best = null;
            var spots = MainSpots();
            foreach (float x in spots.Take(1).Append(spots[^1]).Distinct())
            {
                var main = MainAt(x);
                ScreenRect[] dear = [.. (_main.Dear ?? []).Select(d => new ScreenRect(main.X + d.X * k, main.Y + d.Y * k, d.W * k, d.H * k))];
                for (int first = 0; first < _sides.Max(v => v.Sizes.Length); first++)
                {
                    var at = Standing(main, keep: false);
                    float cost = 0;
                    for (int i = 0; i < at.Length; i++)
                    {
                        if (at[i] is not null) continue;
                        int size = System.Math.Min(first, _sides[i].Sizes.Length - 1);
                        var others = at.Where(p => p is not null).Select(p => p!.Value.At).ToList();
                        float Hides(ScreenRect r) => r.Shared(main) + 4 * dear.Sum(r.Shared) + 12 * others.Sum(r.Shared);
                        var spot = Around(i, size, main.Y, [.. others, main, .. dear]).OrderBy(r => MathF.Round(Hides(r))).ThenBy(r => (r.X - Edge) * (r.X - Edge) + (r.Y - main.Y) * (r.Y - main.Y)).First();
                        cost += Hides(spot);
                        at[i] = (spot, size);
                    }
                    cost = cost / (_scale * _scale) + (1 - _scale) * 0.4f * _main.W * _main.H;
                    if (best is null || cost < best.Value.Item1 - 0.5f)
                        best = (cost, new WindowPlan(_scale, x, _mainY, [.. at.Select((p, i) => (p!.Value.At, p.Value.Size, _chosen[i]))], false));
                }
            }
            return best!.Value;
        }
    }
}
