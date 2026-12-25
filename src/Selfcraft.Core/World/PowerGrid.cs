using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Ein Erzeuger oder Akku im Netz: so viele Watt kann er gerade geben.</summary>
public readonly record struct GridSource(BlockPos Pos, double Watts, bool Battery = false);

/// <summary>Ein Verbraucher: so viele Watt will er. <paramref name="Charging"/>: ein Akku, der lädt (nur mit dem, was übrig ist).</summary>
public readonly record struct GridLoad(BlockPos Pos, double Watts, bool Charging = false);

/// <summary>Ergebnis: was ankommt, was die Quellen dafür geben (mit Verlust) und was durch jeden leitenden Block geht.</summary>
public sealed class GridFlow
{
    public readonly Dictionary<BlockPos, double> Got = new();
    public readonly Dictionary<BlockPos, double> Given = new();
    public readonly Dictionary<BlockPos, double> Carried = new();

    /// <summary>Was in diesem Netz zwischen zwei Umspannern liegt (null: nichts).</summary>
    public HighLine? High;

    /// <summary>In den Kabeln verloren.</summary>
    public double Lost => System.Math.Max(0, Given.Values.Sum() - Got.Values.Sum());
}

/// <summary>
/// Das Stromnetz. Reine Regeln über <see cref="IBlockAccess"/>: was zusammenhängt (<see cref="Component"/>, auch über Freileitungen) und wie sich der Strom verteilt
/// (<see cref="Solve"/>). Jeder Verbraucher bekommt seinen Strom auf dem Weg mit dem wenigsten Verlust; reicht er nicht, sind die dran,
/// die den Quellen am nächsten liegen (wie beim Wasser). Reihenfolge: Geräte aus den Erzeugern, dann Geräte aus den Akkus, zuletzt laden
/// die Akkus mit dem, was die Erzeuger übrig haben.
/// </summary>
public static class PowerGrid
{
    /// <summary>Höchstens so viele Blöcke je Netz.</summary>
    public const int MaxNodes = 4096;

    private const double Eps = 1e-6;

    /// <summary>Alle Stellen, die mit diesem Strom-Block verbunden sind: über die Seiten und um Außenkanten.</summary>
    public static IEnumerable<BlockPos> Links(IBlockAccess w, BlockPos p, ushort id)
    {
        int mount = Electrics.MountDir(id);
        for (int d = 0; d < 6; d++)
        {
            var n = PowerNet.Step(p, d);
            if (!WorldConstants.IsInsideHeight(n.Y) || !w.IsLoaded(n.X, n.Y, n.Z)) continue;
            ushort side = Electrics.At(w, n);
            if (Electrics.Is(side) && Cables.Touches(id, d, side)) yield return n;
            if (mount < 0 || PowerNet.AxisOf(mount) == PowerNet.AxisOf(d)) continue;
            var c = Cables.Around(p, mount, d);
            if (!WorldConstants.IsInsideHeight(c.Y) || !w.IsLoaded(c.X, c.Y, c.Z)) continue;
            ushort around = Electrics.At(w, c);
            if (Electrics.Is(around) && Cables.TouchesAround(id, d, side, around)) yield return c;
        }
    }

    /// <summary>Was über eine Freileitung an diesem Ende hängt, mit der Länge des Drahts. Ein Ende in einem Chunk, der nicht geladen ist, fehlt.</summary>
    public static IEnumerable<(BlockPos To, double Length)> WireLinks(IBlockAccess w, BlockPos p, ushort id)
    {
        if (!Overheads.IsEnd(id) || w is not IWireAccess wires) yield break;
        foreach (var wire in wires.WiresAt(p))
        {
            var o = wire.Other(p);
            if (w.IsLoaded(o.X, o.Y, o.Z) && Overheads.IsEnd(w.GetBlock(o.X, o.Y, o.Z))) yield return (o, wire.Length);
        }
    }

    /// <summary>Alles, was zusammenhängt (Breitensuche). Ein offener Schalter gehört dazu, aber dahinter geht es nicht weiter.</summary>
    public static List<BlockPos> Component(IBlockAccess w, BlockPos start, HashSet<BlockPos> seen, int max = MaxNodes)
    {
        var list = new List<BlockPos> { start };
        seen.Add(start);
        for (int i = 0; i < list.Count && list.Count < max; i++)
        {
            var p = list[i];
            ushort id = Electrics.At(w, p);
            if (Electrics.IsOpen(id)) continue;
            foreach (var n in Links(w, p, id))
            {
                // Der offene Schalter trennt zwei Netze: Er gehört zu jedem davon und wird deshalb nicht als besucht gemerkt
                if (Electrics.IsOpen(Electrics.At(w, n))) continue;
                if (seen.Add(n)) list.Add(n);
            }
            foreach (var (n, _) in WireLinks(w, p, id))
                if (seen.Add(n)) list.Add(n);
        }
        return list;
    }

    /// <summary>
    /// Solarzellen, die sich berühren, sind zusammen eine einzige Quelle: Untereinander geben sie den Strom ohne Verlust weiter, und das
    /// Netz rechnet für ein großes Feld nicht länger als für eine Platte.
    /// </summary>
    public static IEnumerable<GridSource> SolarFields(IBlockAccess w, Dictionary<BlockPos, double> panels)
    {
        var seen = new HashSet<BlockPos>();
        var open = new Stack<BlockPos>();
        foreach (var first in panels.Keys)
        {
            if (!seen.Add(first)) continue;
            double watts = 0;
            open.Push(first);
            while (open.TryPop(out var p))
            {
                watts += panels[p];
                foreach (var n in Links(w, p, Electrics.At(w, p)))
                    if (panels.ContainsKey(n) && seen.Add(n)) open.Push(n);
            }
            yield return new GridSource(first, watts);
        }
    }

    /// <summary>Verteilt den Strom in einem Netz aus <see cref="Component"/>.</summary>
    public static GridFlow Solve(IBlockAccess w, IReadOnlyList<BlockPos> net, IReadOnlyList<GridSource> sources, IReadOnlyList<GridLoad> loads)
    {
        var flow = new GridFlow { High = HighLine.Find(w, net) };
        if (sources.Count == 0 || loads.Count == 0) return flow;
        var grid = new Grid(w, net, flow.High);
        var left = sources.Select(s => s.Watts).ToArray();
        var need = loads.Select(l => l.Watts).ToArray();
        grid.Serve(flow, sources, left, s => !s.Battery, loads, need, l => !l.Charging);
        grid.Serve(flow, sources, left, s => s.Battery, loads, need, l => !l.Charging);
        grid.Serve(flow, sources, left, s => !s.Battery, loads, need, l => l.Charging);
        return flow;
    }

    /// <summary>Das Netz als Zahlen: je Stelle Nachbarn, Verlust und freier Durchsatz.</summary>
    private sealed class Grid
    {
        private readonly IReadOnlyList<BlockPos> _net;
        private readonly Dictionary<BlockPos, int> _index = new();
        private readonly int[][] _links;

        /// <summary>Verlust auf dem Weg zum Nachbarn (Freileitung), in der Reihenfolge von <see cref="_links"/>; null, wo keine Drähte hängen.</summary>
        private readonly double[]?[] _spans;
        private readonly bool[] _conducts, _start;
        private readonly double[] _cost, _free, _dist;
        private readonly int[] _prev, _from;

        public Grid(IBlockAccess w, IReadOnlyList<BlockPos> net, HighLine? high)
        {
            int n = net.Count;
            _net = net;
            for (int i = 0; i < n; i++) _index[net[i]] = i;
            _links = new int[n][];
            _spans = new double[n][];
            _conducts = new bool[n];
            _start = new bool[n];
            _cost = new double[n];
            _free = new double[n];
            _dist = new double[n];
            _prev = new int[n];
            _from = new int[n];
            var near = new List<int>(10);
            for (int i = 0; i < n; i++)
            {
                var p = net[i];
                ushort id = Electrics.At(w, p);
                _conducts[i] = Electrics.Conducts(id);
                if (_conducts[i])
                {
                    _cost[i] = -System.Math.Log(1 - Cables.Loss(id));
                    _free[i] = high?.Has(p) == true ? Overheads.HighWatts : Cables.MaxWatts(id);
                }
                near.Clear();
                foreach (var q in Links(w, p, id))
                    if (_index.TryGetValue(q, out int k)) near.Add(k);
                if (Overheads.IsEnd(id))
                {
                    var spans = new List<double>(new double[near.Count]);
                    foreach (var (q, length) in WireLinks(w, p, id))
                        if (_index.TryGetValue(q, out int k))
                        {
                            near.Add(k);
                            spans.Add(high?.Joins(p, q) == true ? 0 : -System.Math.Log(1 - Overheads.Loss(length)));
                        }
                    _spans[i] = spans.ToArray();
                }
                _links[i] = near.ToArray();
            }
        }

        /// <summary>
        /// Kürzeste Wege (nach Verlust) von allen Quellen, die noch etwas haben, durch Leitungen, die noch etwas durchlassen. Solange
        /// keine davon erschöpft ist, gelten die Wege für alle Verbraucher; erst dann wird neu gesucht.
        /// </summary>
        private void Search(IReadOnlyList<GridSource> sources, double[] left, Func<GridSource, bool> which)
        {
            System.Array.Fill(_dist, double.PositiveInfinity);
            System.Array.Fill(_prev, -1);
            System.Array.Fill(_from, -1);
            System.Array.Clear(_start);
            var queue = new PriorityQueue<int, (double, int)>();
            for (int s = 0; s < sources.Count; s++)
            {
                if (!which(sources[s]) || left[s] <= Eps || !_index.TryGetValue(sources[s].Pos, out int i)) continue;
                _dist[i] = 0;
                _from[i] = s;
                _start[i] = true;
                queue.Enqueue(i, (0, i));
            }
            while (queue.TryDequeue(out int i, out var key))
            {
                if (key.Item1 > _dist[i] || !_start[i] && !_conducts[i]) continue; // Geräte sind Enden
                var links = _links[i];
                for (int j = 0; j < links.Length; j++)
                {
                    int k = links[j];
                    if (_conducts[k] && _free[k] <= Eps) continue;
                    // auch verlustfreie Leitungen zählen eine Winzigkeit, damit der kürzeste Weg gewinnt
                    double d = _dist[i] + _cost[k] + (_spans[i]?[j] ?? 0) + 1e-9;
                    if (d >= _dist[k]) continue;
                    _dist[k] = d;
                    _prev[k] = i;
                    _from[k] = _from[i];
                    queue.Enqueue(k, (d, k));
                }
            }
        }

        /// <summary>Versorgt die gewählten Verbraucher aus den gewählten Quellen, die mit dem wenigsten Verlust zuerst.</summary>
        public void Serve(GridFlow flow, IReadOnlyList<GridSource> sources, double[] left, Func<GridSource, bool> fromWhich,
            IReadOnlyList<GridLoad> loads, double[] need, Func<GridLoad, bool> toWhich)
        {
            var open = new List<int>();
            for (int l = 0; l < loads.Count; l++)
                if (toWhich(loads[l]) && need[l] > Eps && _index.ContainsKey(loads[l].Pos)) open.Add(l);
            while (open.Count > 0)
            {
                Search(sources, left, fromWhich);
                open.RemoveAll(l => _prev[_index[loads[l].Pos]] < 0); // kein Weg, oder selbst eine Quelle
                open.Sort((a, b) =>
                {
                    int ia = _index[loads[a].Pos], ib = _index[loads[b].Pos];
                    int c = _dist[ia].CompareTo(_dist[ib]);
                    return c != 0 ? c : Compare(_net[ia], _net[ib]);
                });
                bool exhausted = false;
                for (int k = 0; k < open.Count && !exhausted; k++)
                {
                    int l = open[k], at = _index[loads[l].Pos], s = _from[at];
                    double share = System.Math.Exp(-_dist[at]), take = System.Math.Min(need[l] / share, left[s]);
                    for (int i = _prev[at]; _prev[i] >= 0; i = _prev[i])
                        take = System.Math.Min(take, _free[i]);
                    left[s] -= take;
                    exhausted = left[s] <= Eps;
                    for (int i = _prev[at]; _prev[i] >= 0; i = _prev[i])
                    {
                        _free[i] -= take;
                        exhausted |= _free[i] <= Eps;
                        Add(flow.Carried, _net[i], take);
                    }
                    double got = System.Math.Min(need[l], take * share);
                    need[l] -= got;
                    Add(flow.Given, sources[s].Pos, take);
                    Add(flow.Got, loads[l].Pos, got);
                }
                open.RemoveAll(l => need[l] <= Eps);
                if (!exhausted) break;
            }
        }

        private static void Add(Dictionary<BlockPos, double> into, BlockPos p, double watts) => into[p] = into.GetValueOrDefault(p) + watts;

        private static int Compare(BlockPos a, BlockPos b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y.CompareTo(b.Y);
    }
}
