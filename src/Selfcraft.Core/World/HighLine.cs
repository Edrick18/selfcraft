using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Hochspannung auf Freileitungen: Stehen an zwei Enden einer Leitung Umspanner, verliert der Weg dazwischen nichts und trägt
/// <see cref="Overheads.HighWatts"/>, auch über beliebig viele Zwischenmasten. Ein Abzweig, an dessen Ende kein Umspanner steht, bleibt eine
/// gewöhnliche Freileitung.
/// </summary>
/// <remarks>
/// Betrachtet werden nur Freileitungsteile und Umspanner; ein gedachter Knoten verbindet alle Umspanner miteinander. Genau die Teile auf einem
/// Weg von einem Umspanner zu einem anderen liegen dann mit diesem Knoten in einem Block ohne Schnittstelle (zweifacher Zusammenhang). Eine
/// Tiefensuche von ihm aus findet sie in einem Durchgang.
/// </remarks>
public sealed class HighLine
{
    private readonly Dictionary<BlockPos, int> _part;

    private HighLine(Dictionary<BlockPos, int> part) => _part = part;

    /// <summary>Liegt dieses Teil auf einem Weg zwischen zwei Umspannern?</summary>
    public bool Has(BlockPos p) => _part.ContainsKey(p);

    /// <summary>Geht der Draht zwischen diesen beiden Enden von einem Umspanner zum anderen?</summary>
    public bool Joins(BlockPos a, BlockPos b) => _part.TryGetValue(a, out int x) && _part.TryGetValue(b, out int y) && x == y;

    /// <summary>Die Hochspannung in einem Netz (<see cref="PowerGrid.Component"/>), null, wenn es keine gibt.</summary>
    public static HighLine? Find(IBlockAccess w, IReadOnlyList<BlockPos> net)
    {
        int transformers = 0;
        foreach (var p in net)
            if (Electrics.PartOf(Electrics.At(w, p)) == ElectricPart.Transformer) transformers++;
        if (transformers < 2) return null;

        // Knoten 0 ist der gedachte zwischen allen Umspannern
        var nodes = new List<BlockPos> { default };
        var index = new Dictionary<BlockPos, int>();
        var ids = new List<ushort> { 0 };
        foreach (var p in net)
        {
            ushort id = Electrics.At(w, p);
            if (!Overheads.Is(id) && Electrics.PartOf(id) != ElectricPart.Transformer) continue;
            index[p] = nodes.Count;
            nodes.Add(p);
            ids.Add(id);
        }
        int n = nodes.Count;
        var links = new List<int>[n];
        for (int i = 0; i < n; i++) links[i] = [];
        for (int i = 1; i < n; i++)
        {
            foreach (var q in PowerGrid.Links(w, nodes[i], ids[i]))
                if (index.TryGetValue(q, out int k)) links[i].Add(k);
            foreach (var (q, _) in PowerGrid.WireLinks(w, nodes[i], ids[i]))
                if (index.TryGetValue(q, out int k)) links[i].Add(k);
            if (Overheads.Is(ids[i])) continue;
            links[0].Add(i);
            links[i].Add(0);
        }

        // Tiefensuche: wann entdeckt, und wie weit zurück man von dort (ohne die eigene Kante nach oben) kommt
        var found = new int[n];
        var low = new int[n];
        var up = new int[n];
        var next = new int[n];
        System.Array.Fill(found, -1);
        var order = new List<int>(n) { 0 };
        found[0] = 0;
        var path = new Stack<int>();
        path.Push(0);
        while (path.Count > 0)
        {
            int i = path.Peek();
            if (next[i] < links[i].Count)
            {
                int k = links[i][next[i]++];
                if (found[k] < 0)
                {
                    up[k] = i;
                    found[k] = low[k] = order.Count;
                    order.Add(k);
                    path.Push(k);
                }
                else if (k != up[i]) low[i] = System.Math.Min(low[i], found[k]);
                continue;
            }
            path.Pop();
            if (i != 0) low[up[i]] = System.Math.Min(low[up[i]], low[i]);
        }

        // Unter der Wurzel beginnt je Kind ein Teil; es reicht so weit hinab, wie es an keiner Schnittstelle hängt
        var part = new int[n];
        for (int o = 1; o < order.Count; o++)
        {
            int i = order[o];
            part[i] = up[i] == 0 ? i : low[i] < found[up[i]] ? part[up[i]] : 0;
        }
        // Zwei Umspanner am selben Mast sind noch keine Leitung: In einem Teil muss ein Draht hängen
        var wired = new HashSet<int>();
        for (int i = 1; i < n; i++)
            if (part[i] != 0 && Overheads.IsEnd(ids[i]))
                foreach (var (q, _) in PowerGrid.WireLinks(w, nodes[i], ids[i]))
                    if (index.TryGetValue(q, out int k) && part[k] == part[i]) wired.Add(part[i]);
        if (wired.Count == 0) return null;
        var high = new Dictionary<BlockPos, int>();
        for (int i = 1; i < n; i++)
            if (wired.Contains(part[i])) high[nodes[i]] = part[i];
        return new HighLine(high);
    }
}
