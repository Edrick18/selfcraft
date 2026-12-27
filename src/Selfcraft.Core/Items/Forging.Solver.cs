namespace Selfcraft.Core.Items;

/// <summary>
/// Schmiedet ein Stück Zug für Zug zur Vorlage (Schmieden von selbst, Hammerwerk, Dampfhammer, Tests). Es benutzt nur, was auch der
/// Spieler kann: Trennen, Stauchen und Barren nachlegen; jeder Zug geht durch <see cref="SmithPiece.Apply"/>. Zuerst fällt die
/// Schlacke, dann kommt fehlendes Metall dazu, dann wandert Würfel für Würfel vom Überschuss in die Lücken (Breitensuche über die
/// erlaubten Stauch-Züge), und was übrig bleibt, wird abgetrennt. Steckt ein Versuch fest, beginnt er mit anderer Reihenfolge von vorn.
/// Der ausgerechnete Weg bleibt beim Stück (<see cref="SmithPiece.Planned"/>).
/// </summary>
public static class SmithSolver
{
    private const int S = AnvilWork.Size, L = AnvilWork.Layers, Count = AnvilWork.Count;

    /// <summary>Der nächste Zug, oder null, wenn das Stück fertig ist oder sich mit seinem Metall nicht mehr fertig schmieden lässt.</summary>
    public static SmithMove? Next(SmithPiece p)
    {
        if (p.Template is null || p.Matches()) return null;
        // Luppe und Blasenstahl bekommen keinen Nachschub: Mit zu wenig Metall ist jeder Versuch vergebens, und er würde bei jedem Takt neu gerechnet
        if (p.Template.Ingots == 0 && p.MetalCount < p.Template.Volume) return null;
        ulong key = Key(p);
        if (p.Planned.TryGetValue(key, out var move)) return move;
        Think(p);
        return p.Planned.TryGetValue(key, out move) ? move : null;
    }

    /// <summary>Ist der nächste Zug von selbst ein Barren? Ohne den ganzen Weg auszurechnen.</summary>
    public static bool NeedsIngot(SmithPiece p) =>
        p.Template is { Ingots: > 0 } t && p.SlagCount == 0 && p.MetalCount < t.Volume && p.IngotRoom >= Forging.VoxelsPerIngot;

    /// <summary>Alle Züge bis zum fertigen Stück, ausgerechnet an einer Kopie (höchstens <paramref name="limit"/>).</summary>
    public static List<SmithMove> Plan(SmithPiece start, int limit = 5000)
    {
        var p = start.Copy();
        var moves = new List<SmithMove>();
        while (moves.Count < limit && Next(p) is { } m)
        {
            bool ok = m.AddIngot ? p.AddIngot() : p.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer);
            if (!ok) break;
            moves.Add(m);
        }
        return moves;
    }

    private static ulong Key(SmithPiece p)
    {
        ulong h = 14695981039346656037UL ^ (uint)p.Turns;
        foreach (byte b in p.Voxels) h = (h ^ b) * 1099511628211UL;
        return h;
    }

    /// <summary>Wie ein Versuch vorgeht: was zuerst wandert und wohin, wann die Schlacke fällt, und ab <see cref="Shuffle"/> 1 gewürfelt.</summary>
    private readonly record struct Style(bool Low, bool Far, bool LazySlag, int Shuffle);

    private static readonly Style[] Styles =
    [
        new(false, false, false, 0), new(true, false, false, 0), new(false, true, false, 0), new(true, true, false, 0), new(false, false, true, 0),
        .. Enumerable.Range(1, 59).Select(i => new Style(i % 4 >= 2, i % 2 == 1, i % 3 == 0, i)),
    ];

    private static void Think(SmithPiece p)
    {
        foreach (var style in Styles)
        {
            var run = new Run(p, style);
            if (!run.Solve()) continue;
            for (int i = 0; i < run.Moves.Count; i++) p.Planned[run.Keys[i]] = run.Moves[i];
            return;
        }
        // Kein Versuch kommt durch (nach wildem Hämmern möglich): einen Überschuss opfern, wenn das Metall reicht oder ein Barren dazukann
        var last = new Run(p, Styles[0]);
        if (last.Sacrifice() is { } m) p.Planned[Key(p)] = m;
    }

    /// <summary>Ein Versuch, das Stück an einer Kopie fertig zu schmieden.</summary>
    private sealed class Run
    {
        public readonly List<SmithMove> Moves = [];
        public readonly List<ulong> Keys = [];

        private readonly SmithPiece _p;
        private readonly Style _style;
        private readonly bool[] _want = new bool[Count];
        private bool[] _goal;
        private readonly int _wanted;
        private readonly bool _ingots;
        private ulong _random;

        // Breitensuche: woher ein Platz erreicht wurde
        private readonly int[] _from = new int[Count], _way = new int[Count], _queue = new int[Count], _mark = new int[Count];
        private int _search;

        public Run(SmithPiece start, Style style)
        {
            _p = start.Copy();
            _style = style;
            _random = 0x9E3779B97F4A7C15UL * (ulong)(style.Shuffle + 1);
            for (int l = 0; l < L; l++)
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                _want[AnvilWork.Index(x, y, l)] = _p.Wanted(x, y, l);
            _wanted = _want.Count(w => w);
            _ingots = _p.Template!.Ingots > 0;
            _goal = _want;
            int metal = _p.MetalCount;
            int have = metal + (_ingots ? System.Math.Max(0, (_wanted - metal + Forging.VoxelsPerIngot - 1) / Forging.VoxelsPerIngot) * Forging.VoxelsPerIngot : 0);
            if (Bridges(have - _wanted) is { Count: > 0 } bridge)
            {
                _goal = (bool[])_want.Clone();
                foreach (int i in bridge) _goal[i] = true;
            }
        }

        private byte[] V => _p.Voxels;

        private static int X(int i) => i % S;
        private static int Y(int i) => i / S % S;
        private static int Layer(int i) => i / (S * S);

        private static int Apart(int a, int b) => System.Math.Abs(X(a) - X(b)) + System.Math.Abs(Y(a) - Y(b));

        private int Random(int below)
        {
            _random ^= _random << 13;
            _random ^= _random >> 7;
            _random ^= _random << 17;
            return (int)(_random % (ulong)below);
        }

        private bool Do(SmithMove m)
        {
            ulong key = Key(_p);
            bool ok = m.AddIngot ? _p.AddIngot() : _p.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer);
            if (!ok) return false;
            Keys.Add(key);
            Moves.Add(m);
            return true;
        }

        private bool Cut(int i) => Do(new SmithMove(false, SmithMode.Split, X(i), Y(i), 0, Layer(i)));

        private bool Push(int i, int dir) => Do(new SmithMove(false, SmithMode.Upset, X(i), Y(i), dir, Layer(i)));

        private bool Follow(List<(int At, int Dir)> path)
        {
            foreach (var (at, dir) in path)
                if (!Push(at, dir)) return false;
            return true;
        }

        private bool Open(int i) => Layer(i) == L - 1 || V[i + S * S] == AnvilWork.Empty;

        private List<int> Excess() => Cells(i => V[i] == AnvilWork.Metal && !_goal[i]);

        private List<int> Holes() => Cells(i => _goal[i] && V[i] != AnvilWork.Metal);

        private static List<int> Cells(Func<int, bool> which)
        {
            var list = new List<int>();
            for (int i = 0; i < Count; i++)
                if (which(i)) list.Add(i);
            return list;
        }

        /// <summary>Lücken, unter denen schon alles liegt, was die Vorlage dort will.</summary>
        private HashSet<int> Fillable(List<int> holes)
        {
            var set = new HashSet<int>();
            foreach (int h in holes)
            {
                bool carried = true;
                for (int below = h - S * S; below >= 0; below -= S * S)
                    if (_goal[below] && V[below] != AnvilWork.Metal) carried = false;
                if (carried) set.Add(h);
            }
            return set;
        }

        /// <summary>Kürzester Weg eines Würfels mit erlaubten Stauch-Zügen auf einen der Plätze: je Zug Startplatz und Richtung, sonst null.</summary>
        private List<(int At, int Dir)>? Path(int start, HashSet<int> goals)
        {
            if (!Open(start) || goals.Count == 0) return null;
            byte[] v = V;
            v[start] = AnvilWork.Empty;
            _search++;
            _mark[start] = _search;
            int head = 0, tail = 0, found = -1;
            _queue[tail++] = start;
            while (head < tail && found < 0)
            {
                int at = _queue[head++];
                byte before = v[at];
                v[at] = AnvilWork.Metal;
                for (int d = 0; d < 4 && found < 0; d++)
                {
                    int to = _p.UpsetTarget(X(at), Y(at), Layer(at), d);
                    if (to < 0 || _mark[to] == _search) continue;
                    _mark[to] = _search;
                    _from[to] = at;
                    _way[to] = d;
                    if (goals.Contains(to)) found = to;
                    else _queue[tail++] = to;
                }
                v[at] = before;
            }
            v[start] = AnvilWork.Metal;
            if (found < 0) return null;
            var path = new List<(int, int)>();
            for (int at = found; at != start; at = _from[at]) path.Add((_from[at], _way[at]));
            path.Reverse();
            return path;
        }

        private bool CanMove(int i)
        {
            if (!Open(i)) return false;
            for (int d = 0; d < 4; d++)
                if (_p.UpsetTarget(X(i), Y(i), Layer(i), d) >= 0) return true;
            return false;
        }

        /// <summary>Ein Würfel unten in einem Loch der Vorlage (ringsum soll Metall hin): Er muss zuerst weg.</summary>
        private bool Enclosed(int i)
        {
            if (Layer(i) != 0 || _goal[i]) return false;
            for (int d = 0; d < 4; d++)
            {
                var (dx, dy) = SmithPiece.Dir(d);
                int x = X(i) + dx, y = Y(i) + dy;
                if ((uint)x >= S || (uint)y >= S || !_goal[AnvilWork.Index(x, y, 0)]) return false;
            }
            return true;
        }

        public bool Solve()
        {
            for (int guard = 0; guard < 1200; guard++)
            {
                if (_p.SlagCount > 0)
                {
                    if (_style.LazySlag && FillAroundSlag()) continue;
                    if (!Cut(WorstSlag())) return false;
                    continue;
                }
                int metal = _p.MetalCount;
                if (_ingots && metal < _wanted && _p.IngotRoom >= Forging.VoxelsPerIngot)
                {
                    if (!Do(new SmithMove(true, SmithMode.Hit, 0, 0, 0))) return false;
                    continue;
                }
                var excess = Excess();
                var holes = Holes();
                if (excess.Count == 0 && holes.Count == 0 && _goal != _want)
                {
                    _goal = _want; // die Brücken haben ausgedient
                    excess = Excess();
                }
                if (excess.Count == 0 && holes.Count == 0) return true;
                if (holes.Count == 0)
                {
                    _goal = _want;
                    if (!Cut(excess.MaxBy(Layer))) return false;
                    continue;
                }
                if (excess.Count == 0)
                {
                    if (!_ingots || _p.IngotRoom == 0 || !Do(new SmithMove(true, SmithMode.Hit, 0, 0, 0))) return false;
                    continue;
                }
                var fillable = Fillable(holes);
                int goalCount = _goal.Count(g => g);
                if (metal <= goalCount && Free(excess, holes)) continue;
                if (Step(excess, fillable)) continue;
                if (TwoSteps(excess, holes)) continue;
                if (metal <= goalCount) return false;
                if (!Cut(excess.Where(Open).DefaultIfEmpty(excess[0]).MaxBy(Layer))) return false;
            }
            return false;
        }

        /// <summary>Den besten überzähligen Würfel in eine Lücke schieben.</summary>
        private bool Step(List<int> excess, HashSet<int> fillable)
        {
            var order = excess.OrderBy(i => Enclosed(i) ? 0 : 1).ThenBy(i => _style.Low ? Layer(i) : -Layer(i)).ToList();
            var goals = fillable;
            if (_style.Far && fillable.Count > 0)
            {
                int Rank(int i) => -(System.Math.Abs(X(i) - 8) + System.Math.Abs(Y(i) - 7));
                int best = fillable.Min(Rank) + _style.Shuffle % 3;
                goals = fillable.Where(i => Rank(i) <= best).ToHashSet();
            }
            if (_style.Shuffle > 0)
            {
                for (int i = order.Count - 1; i > 0; i--)
                {
                    int j = Random(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                if (fillable.Count > 0 && Random(2) == 0) goals = [fillable.Order().ElementAt(Random(fillable.Count))];
            }
            List<(int At, int Dir)>? take = null;
            var score = (1, 0, int.MaxValue, 0);
            foreach (int src in order)
            {
                var path = Path(src, goals) ?? (goals != fillable ? Path(src, fillable) : null);
                if (path is null) continue;
                var s = (Enclosed(src) ? 0 : 1, _style.Low ? Layer(src) : 0, path.Count, -Layer(src));
                if (take is null || s.CompareTo(score) < 0) (take, score) = (path, s);
                if (path.Count == 1 || _style.Shuffle > 0) break;
            }
            return take is not null && Follow(take);
        }

        /// <summary>Sitzt ein Würfel in einem Loch fest, rückt erst ein Nachbar weit weg, damit Platz wird.</summary>
        private bool Free(List<int> excess, List<int> holes)
        {
            foreach (int c in excess)
            {
                if (!Enclosed(c) || CanMove(c) || !Open(c)) continue;
                for (int d = 0; d < 4; d++)
                {
                    var (dx, dy) = SmithPiece.Dir(d);
                    int n = AnvilWork.Index(X(c) + dx, Y(c) + dy, 0);
                    if (V[n] != AnvilWork.Metal || !CanMove(n)) continue;
                    var far = holes.Where(h => Apart(h, c) > 1).ToHashSet();
                    var path = Path(n, far.Count > 0 ? far : holes.ToHashSet());
                    if (path is not null) return Follow(path);
                }
            }
            return false;
        }

        /// <summary>Schlacke noch liegen lassen und als Stufe benutzen, solange sich ein Würfel in eine freie Lücke schieben lässt.</summary>
        private bool FillAroundSlag()
        {
            var excess = Excess();
            var open = Fillable(Holes());
            open.RemoveWhere(i => V[i] != AnvilWork.Empty);
            if (open.Count == 0) return false;
            foreach (int src in excess.OrderBy(Layer).ThenByDescending(i => open.Min(h => Apart(h, i))))
                if (Path(src, open) is { } path) return Follow(path);
            return false;
        }

        /// <summary>Der Schlag, der am meisten Schlacke abräumt, in der höchsten Schicht zuerst.</summary>
        private int WorstSlag()
        {
            int best = -1;
            var score = (-1, -1);
            for (int i = 0; i < Count; i++)
            {
                if (V[i] != AnvilWork.Slag) continue;
                int near = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (_p.At(X(i) + dx, Y(i) + dy, Layer(i)) == AnvilWork.Slag) near++;
                var s = (Layer(i), near);
                if (s.CompareTo(score) > 0) (best, score) = (i, s);
            }
            return best;
        }

        /// <summary>
        /// Geht kein einzelner Würfel weiter: zwei (oder drei) Wege hintereinander. Erst rückt ein Würfel in eine Lücke oder neben den
        /// festsitzenden (als Stufe), dann wandern andere; zählen tut nur, was am Ende weniger falsche Würfel lässt.
        /// </summary>
        private bool TwoSteps(List<int> excess, List<int> holes)
        {
            int before = excess.Count + holes.Count, budget = 3000;
            var goals = Fillable(holes);
            foreach (int e in excess)
                for (int d = 0; d < 4; d++)
                {
                    var (dx, dy) = SmithPiece.Dir(d);
                    int x = X(e) + dx, y = Y(e) + dy;
                    if ((uint)x >= S || (uint)y >= S) continue;
                    for (int l = 0; l <= System.Math.Min(Layer(e) + 1, L - 1); l++)
                        if (V[AnvilWork.Index(x, y, l)] == AnvilWork.Empty)
                        {
                            goals.Add(AnvilWork.Index(x, y, l));
                            break;
                        }
                }
            var targets = goals.OrderBy(g => holes.Contains(g) ? 0 : 1).ThenBy(g => g).ToList();
            var deeper = new List<List<(int At, int Dir)>>();
            foreach (int n in Cells(i => V[i] == AnvilWork.Metal && Open(i)).OrderBy(n => excess.Min(e => Apart(n, e))))
            foreach (int g in targets)
            {
                if (budget <= 0) break;
                budget--;
                if (Path(n, [g]) is not { } path) continue;
                var (kept, moves) = Snapshot();
                if (Follow(path))
                {
                    if (Second(before, ref budget)) return true;
                    if (deeper.Count < 100) deeper.Add(path);
                }
                Undo(kept, moves);
            }
            budget = 3000;
            foreach (var first in deeper)
            {
                var (kept, moves) = Snapshot();
                if (Follow(first))
                    foreach (int e in Excess())
                    {
                        if (budget <= 0) break;
                        budget--;
                        if (Path(e, Fillable(Holes())) is not { } path) continue;
                        var (mid, midMoves) = Snapshot();
                        if (Follow(path) && Second(before, ref budget)) return true;
                        Undo(mid, midMoves);
                    }
                Undo(kept, moves);
            }
            return false;
        }

        private (byte[] Voxels, int Moves) Snapshot() => ((byte[])V.Clone(), Moves.Count);

        /// <summary>Ein weiterer Weg, nach dem weniger Würfel falsch sind als <paramref name="before"/>.</summary>
        private bool Second(int before, ref int budget)
        {
            var goals = Fillable(Holes());
            foreach (int e in Excess())
            {
                if (budget-- <= 0) return false;
                var path = Path(e, goals);
                if (path is null) continue;
                var (kept, moves) = ((byte[])V.Clone(), Moves.Count);
                if (Follow(path) && Excess().Count + Holes().Count < before) return true;
                Undo(kept, moves);
            }
            return false;
        }

        private void Undo(byte[] voxels, int moves)
        {
            voxels.CopyTo(V, 0);
            Moves.RemoveRange(moves, Moves.Count - moves);
            Keys.RemoveRange(moves, Keys.Count - moves);
        }

        /// <summary>Wenn gar nichts mehr geht: Schlacke, ein Barren oder ein überzähliger Würfel weg.</summary>
        public SmithMove? Sacrifice()
        {
            if (_p.SlagCount > 0)
            {
                int s = WorstSlag();
                return new SmithMove(false, SmithMode.Split, X(s), Y(s), 0, Layer(s));
            }
            if (_ingots && _p.MetalCount < _wanted && _p.IngotRoom > 0) return new SmithMove(true, SmithMode.Hit, 0, 0, 0);
            var spare = Cells(i => V[i] == AnvilWork.Metal && !_want[i]);
            if (spare.Count == 0 || !_ingots && _p.MetalCount <= _wanted) return null;
            int cut = spare.Where(Open).DefaultIfEmpty(spare[0]).MaxBy(Layer);
            return new SmithMove(false, SmithMode.Split, X(cut), Y(cut), 0, Layer(cut));
        }

        /// <summary>
        /// Teile der Vorlage, die sich nicht berühren (Pfeilspitzen, Plättchen), bekommen für die Dauer der Arbeit Stege in der untersten
        /// Schicht, wenn so viel Metall übrig ist: Dort kommt Metall nur von Würfel zu Würfel vorwärts.
        /// </summary>
        private List<int>? Bridges(int spare)
        {
            var rest = new List<HashSet<int>>();
            var seen = new bool[S * S];
            for (int start = 0; start < S * S; start++)
            {
                if (!_want[start] || seen[start]) continue;
                var part = new HashSet<int> { start };
                var open = new Queue<int>();
                open.Enqueue(start);
                seen[start] = true;
                while (open.TryDequeue(out int c))
                    foreach (int n in Around(c))
                        if (_want[n] && !seen[n])
                        {
                            seen[n] = true;
                            part.Add(n);
                            open.Enqueue(n);
                        }
                rest.Add(part);
            }
            if (rest.Count < 2) return null;
            var main = rest.MaxBy(r => r.Count)!;
            rest.Remove(main);
            var bridge = new List<int>();
            while (rest.Count > 0)
            {
                var from = new Dictionary<int, int>();
                var open = new Queue<int>();
                foreach (int c in main.Order())
                {
                    from[c] = -1;
                    open.Enqueue(c);
                }
                int hit = -1;
                while (hit < 0 && open.TryDequeue(out int c))
                    foreach (int n in Around(c))
                    {
                        if (from.ContainsKey(n)) continue;
                        from[n] = c;
                        if (rest.Any(r => r.Contains(n)))
                        {
                            hit = n;
                            break;
                        }
                        open.Enqueue(n);
                    }
                if (hit < 0) break;
                var joined = rest.First(r => r.Contains(hit));
                rest.Remove(joined);
                main.UnionWith(joined);
                for (int c = from[hit]; c >= 0 && main.Add(c); c = from[c]) bridge.Add(c);
            }
            return bridge.Count <= spare ? bridge : null;
        }

        private static IEnumerable<int> Around(int cell)
        {
            for (int d = 0; d < 4; d++)
            {
                var (dx, dy) = SmithPiece.Dir(d);
                int x = cell % S + dx, y = cell / S + dy;
                if ((uint)x < S && (uint)y < S) yield return y * S + x;
            }
        }
    }
}
