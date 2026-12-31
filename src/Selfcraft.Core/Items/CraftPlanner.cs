using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Ein Arbeitsschritt: so oft dieses Rezept, mit genau diesen Zutaten (Reihenfolge wie <see cref="CraftRecipe.Needs"/>).</summary>
public sealed record CraftStep(CraftRecipe Recipe, ushort[] Items, long Runs);

/// <summary>
/// Denkendes Lager: Er rechnet aus, wie sich etwas aus dem Vorrat herstellen lässt, samt allen Zwischenschritten. Der Vorrat ist nur
/// gedacht; was ein Schritt verbraucht, fehlt dem nächsten, was er übrig lässt, steht ihm zur Verfügung.
///
/// <para><b>Kreise:</b> Was gerade hergestellt werden soll, zählt auf dem Weg dorthin nie als Zutat, auch nicht aus dem Vorrat. Aus
/// einem Barren Bruch zu machen und daraus wieder den Barren wäre sonst ein gültiger Weg.</para>
///
/// <para><b>Aufwand:</b> Jede Frage an ihn endet nach <see cref="CheckNodes"/> Schritten; was bis dahin keinen Weg hat, gilt als nicht
/// machbar. <see cref="Nodes"/> zählt mit, damit der Server die Arbeit über die Takte verteilen kann.</para>
///
/// <para><b>Maschinen:</b> Hängen welche am Lager, zählen auch ihre Rezepte (<see cref="MachineBook"/>), und zwar vor denen des Rasters: Das Sägewerk holt mehr aus dem
/// Stamm als die Handsäge.</para>
/// </summary>
public sealed class CraftPlanner(IEnumerable<KeyValuePair<ushort, long>> stock, IReadOnlySet<ToolKind> tools, IReadOnlySet<ContainerKind>? machines = null)
{
    public const int CheckNodes = 1500;

    /// <summary>Darüber hinaus rechnet er nicht (Schutz vor Überlauf bei langen Ketten).</summary>
    private const long MaxCount = 1_000_000_000;

    private readonly Dictionary<ushort, long> _stock = new(stock);
    private readonly List<(ushort Item, long Before)> _journal = [];
    private readonly HashSet<ushort> _open = [];
    private readonly Dictionary<ushort, CraftRecipe[]> _ways = [];
    private HashSet<ushort>? _near;
    private int _limit;

    /// <summary>Alle Wege zu diesem Ding, die es an diesem Lager gibt.</summary>
    private CraftRecipe[] Ways(ushort item)
    {
        if (machines is not { Count: > 0 }) return CraftBook.For(item);
        if (_ways.TryGetValue(item, out var known)) return known;
        return _ways[item] = [.. MachineBook.For(item).Where(r => MachineBook.Stands(r.Way!, machines)), .. CraftBook.For(item)];
    }

    private bool CanMake(ushort item) => Ways(item).Length > 0;

    /// <summary>Bisher gebrauchte Rechenschritte.</summary>
    public int Nodes { get; private set; }

    public long Stock(ushort item) => _stock.GetValueOrDefault(item);

    /// <summary>Vorrat, der noch dazukommt (was ein Fertiger gerade in Arbeit hat).</summary>
    public void Add(ushort item, long count) => _stock[item] = Stock(item) + count;

    private static readonly HashSet<ContainerKind> NoMachines = [];

    // ---------------- Fragen ----------------

    /// <summary>Lassen sich so viele neue Stück herstellen?</summary>
    public bool Fits(ushort item, long count) => Try(item, count, null, keep: false);

    /// <summary>Herstellen: Der Vorrat ändert sich, die Schritte stehen in der Reihenfolge, in der sie gehen, hinten in <paramref name="steps"/>.</summary>
    public bool Make(ushort item, long count, List<CraftStep> steps)
    {
        int from = steps.Count;
        if (!Try(item, count, steps, keep: true)) return false;
        // Je Zutatenfeld entsteht ein eigener Schritt; gleiche hintereinander sind einer
        for (int i = steps.Count - 1; i > from; i--)
        {
            if (steps[i].Recipe != steps[i - 1].Recipe || !steps[i].Items.AsSpan().SequenceEqual(steps[i - 1].Items)) continue;
            steps[i - 1] = steps[i - 1] with { Runs = steps[i - 1].Runs + steps[i].Runs };
            steps.RemoveAt(i);
        }
        return true;
    }

    private bool Try(ushort item, long count, List<CraftStep>? steps, bool keep)
    {
        _limit = Nodes + CheckNodes;
        _journal.Clear();
        bool ok = count > 0 && Craft(item, count, steps);
        if (!ok || !keep) Undo(0);
        _journal.Clear();
        return ok;
    }

    /// <summary>Wie viele neue Stück sich herstellen lassen, höchstens <paramref name="want"/>.</summary>
    public long Most(ushort item, long want)
    {
        int end = Nodes + 8 * CheckNodes; // auch viele Fragen hintereinander hören irgendwann auf
        bool Ok(long n) => Nodes < end && Fits(item, n);
        if (want <= 0 || !Ok(1)) return 0;
        if (want == 1 || Ok(want)) return want;
        long low = 1, high = 2;
        while (high < want && Ok(high)) (low, high) = (high, high * 2);
        high = System.Math.Min(high, want);
        while (high - low > 1)
        {
            long mid = low + (high - low) / 2;
            if (Ok(mid)) low = mid;
            else high = mid;
        }
        return low;
    }

    // ---------------- Herstellen ----------------

    private void Set(ushort item, long count)
    {
        _journal.Add((item, Stock(item)));
        _stock[item] = count;
    }

    private void Undo(int mark)
    {
        for (int i = _journal.Count - 1; i >= mark; i--) _stock[_journal[i].Item] = _journal[i].Before;
        _journal.RemoveRange(mark, _journal.Count - mark);
    }

    /// <summary>So viele Stück verbrauchen, was fehlt, vorher herstellen.</summary>
    private bool Use(ushort item, long count, List<CraftStep>? steps)
    {
        if (_open.Contains(item)) return false;
        long use = System.Math.Min(Stock(item), count);
        if (use > 0) Set(item, Stock(item) - use);
        return use == count || Craft(item, count - use, steps);
    }

    private bool Craft(ushort item, long count, List<CraftStep>? steps)
    {
        if (count > MaxCount || !CanMake(item) || !_open.Add(item)) return false;
        bool ok = CraftOpen(item, count, steps);
        _open.Remove(item);
        return ok;
    }

    private bool CraftOpen(ushort item, long count, List<CraftStep>? steps)
    {
        if (++Nodes > _limit) return false;
        var recipes = Ways(item);
        // Zuerst, was ohne Zwischenschritt geht
        for (int deep = 0; deep < 2; deep++)
            foreach (var r in recipes)
            {
                if (!r.Recipe.Tools.All(tools.Contains)) continue;
                long runs = (count + r.Count - 1) / r.Count;
                int mark = _journal.Count, made = steps?.Count ?? 0;
                if (Run(r, runs, deep == 1, steps))
                {
                    if (runs * r.Count > count) Set(item, Stock(item) + runs * r.Count - count);
                    return true;
                }
                Undo(mark);
                steps?.RemoveRange(made, steps.Count - made);
            }
        // Kein Rezept schafft alles: die Menge auf mehrere verteilen (nur weit oben, sonst wüchse der Aufwand mit jeder Stufe)
        if (count < 2 || recipes.Length < 2 || _open.Count > 2) return false;
        int start = _journal.Count, before = steps?.Count ?? 0;
        if (CraftOpen(item, count / 2, steps) && CraftOpen(item, count - count / 2, steps)) return true;
        Undo(start);
        steps?.RemoveRange(before, steps.Count - before);
        return false;
    }

    /// <summary>Ein Rezept so oft: Je Zutat steht fest, für wie viele Male welche Sorte herhält.</summary>
    private bool Run(CraftRecipe r, long runs, bool deep, List<CraftStep>? steps)
    {
        if (++Nodes > _limit) return false;
        var parts = new List<(ushort Item, long Runs)>?[r.Needs.Length];
        for (int i = 0; i < r.Needs.Length; i++)
        {
            var need = r.Needs[i];
            var part = parts[i] = [];
            long left = runs;
            foreach (ushort v in Order(need.Variants))
            {
                if (left == 0) break;
                if (_open.Contains(v)) continue;
                long k = System.Math.Min(left, Stock(v) / need.Amount);
                if (k == 0) continue;
                Set(v, Stock(v) - k * need.Amount);
                part.Add((v, k));
                left -= k;
            }
            if (left == 0) continue;
            if (!deep) return false;
            bool made = false;
            foreach (ushort v in need.Variants)
            {
                if (!CanMake(v) || _open.Contains(v)) continue;
                int mark = _journal.Count, had = steps?.Count ?? 0;
                if (Use(v, left * need.Amount, steps))
                {
                    part.Add((v, left));
                    made = true;
                    break;
                }
                Undo(mark);
                steps?.RemoveRange(had, steps.Count - had);
            }
            if (!made) return false;
        }
        if (steps is null) return true;
        // Abschnitte, in denen jede Zutat bei einer Sorte bleibt
        var at = new int[parts.Length];
        for (long done = 0; done < runs;)
        {
            long n = Enumerable.Range(0, parts.Length).Min(i => parts[i]![at[i]].Runs);
            steps.Add(new CraftStep(r, [.. parts.Select((p, i) => p![at[i]].Item)], n));
            done += n;
            for (int i = 0; i < parts.Length; i++)
            {
                var (item, left) = parts[i]![at[i]];
                if (left == n) at[i]++;
                else parts[i]![at[i]] = (item, left - n);
            }
        }
        return true;
    }

    /// <summary>Von mehreren erlaubten Sorten zuerst die, von der am meisten da ist.</summary>
    private IEnumerable<ushort> Order(ushort[] variants) => variants.Length == 1 ? variants : variants.Where(v => Stock(v) > 0).OrderByDescending(Stock);

    // ---------------- Was fehlt ----------------

    /// <summary>Was zum Herstellen fehlt: Zutaten (so weit unten in der Kette wie möglich, Auswahl unter ihrem Sammelnamen) und Werkzeuge.</summary>
    public sealed class Gap
    {
        public Dictionary<ushort, long> Items { get; } = [];
        public HashSet<ToolKind> Tools { get; } = [];

        /// <summary>Maschinen, die am Lager fehlen.</summary>
        public HashSet<ContainerKind> Machines { get; } = [];

        internal (int, long) Score => (Items.Count + Tools.Count + Machines.Count, Items.Values.Sum());

        internal void Join(Gap other)
        {
            foreach (var (id, n) in other.Items) Items[id] = Items.GetValueOrDefault(id) + n;
            Tools.UnionWith(other.Tools);
            Machines.UnionWith(other.Machines);
        }

        /// <summary>Kurz für die Auftragsliste, höchstens drei Dinge: „12 × Eisenblech, Quarz, Hammer“.</summary>
        public string Text
        {
            get
            {
                var all = Machines.Select(MachineBook.Name).Concat(Tools.Select(Recipes.ToolName)).Concat(Items.OrderByDescending(x => x.Value)
                    .Select(x => (x.Value > 1 ? $"{x.Value} × " : "") + Recipes.IngredientName(x.Key))).ToList();
                return string.Join(", ", all.Take(3)) + (all.Count > 3 ? " …" : "");
            }
        }
    }

    /// <summary>Was noch dazukommen müsste, damit sich so viele herstellen ließen.</summary>
    public Gap Missing(ushort item, long count)
    {
        _limit = Nodes + CheckNodes;
        _journal.Clear();
        _near = null;
        var gap = new Gap();
        Lack(item, count, item, gap);
        Undo(0);
        return gap;
    }

    /// <summary>Der günstigste Weg zu diesen Stücken; was ihm fehlt, kommt in <paramref name="gap"/>.</summary>
    private void Lack(ushort item, long count, ushort name, Gap gap)
    {
        var recipes = Ways(item);
        if (recipes.Length == 0 && _open.Count == 0) recipes = MachineBook.For(item); // das Bestellte selbst: Dann fehlt eben die Maschine
        // Fehlt unterwegs ein Barren, fehlt der Barren und nicht vierzig Späne; ein Weg zu ihm zählt nur, wenn der Vorrat dorthin führt
        if (_open.Count > 0 && Metals.IngotMetal(item) is not null) recipes = [.. recipes.Where(r => r.Needs.All(n => n.Variants.Any(Near().Contains)))];
        if (++Nodes > _limit || count > MaxCount || recipes.Length == 0 || !_open.Add(item))
        {
            gap.Items[name] = gap.Items.GetValueOrDefault(name) + count;
            return;
        }
        Gap? best = null;
        List<(ushort Item, long Count)> after = [];
        foreach (var r in recipes)
        {
            int mark = _journal.Count;
            var own = new Gap();
            long runs = (count + r.Count - 1) / r.Count;
            own.Tools.UnionWith(r.Recipe.Tools.Where(t => !tools.Contains(t)));
            if (r.Way is { } way) own.Machines.UnionWith(MachineBook.Lacking(way, machines ?? NoMachines));
            foreach (var need in r.Needs) LackOf(need, runs * need.Amount, Recipes.IsGroup(name), own);
            if (runs * r.Count > count) Set(item, Stock(item) + runs * r.Count - count);
            if (best is null || own.Score.CompareTo(best.Score) < 0)
            {
                best = own;
                after = Changed(mark);
            }
            Undo(mark);
        }
        _open.Remove(item);
        foreach (var (x, n) in after) Set(x, n);
        gap.Join(best!);
    }

    private void LackOf(CraftNeed need, long count, bool loose, Gap gap)
    {
        foreach (ushort v in Order(need.Variants))
        {
            if (_open.Contains(v)) continue;
            long use = System.Math.Min(count, Stock(v) / need.Amount * need.Amount);
            if (use == 0) continue;
            Set(v, Stock(v) - use);
            count -= use;
            if (count == 0) return;
        }
        ushort[] ways = [.. need.Variants.Where(v => CanMake(v) && !_open.Contains(v))];
        // Mehrere Sorten zur Wahl: nur die, zu denen der Vorrat überhaupt führt. Liegen Birkenstämme da, fehlt für Bretter keine Eiche
        if (ways.Length > 1 && ways.Where(Near().Contains).ToArray() is { Length: > 0 } near) ways = near;
        else if (ways.Length > 1) ways = [ways[0]];
        if (ways.Length <= 1)
        {
            LackPick(need, ways.Length == 1 ? ways[0] : need.Variants[0], count, loose, gap);
            return;
        }
        Gap? best = null;
        List<(ushort Item, long Count)> after = [];
        foreach (ushort v in ways)
        {
            int mark = _journal.Count;
            var own = new Gap();
            LackPick(need, v, count, loose, own);
            if (best is null || own.Score.CompareTo(best.Score) < 0)
            {
                best = own;
                after = Changed(mark);
            }
            Undo(mark);
            if (best.Score.Item1 == 0) break; // aus dieser Sorte geht es ganz
        }
        foreach (var (x, n) in after) Set(x, n);
        gap.Join(best!);
    }

    /// <summary>Was seit dieser Stelle anders ist, mit dem Bestand von jetzt.</summary>
    private List<(ushort Item, long Count)> Changed(int mark) => [.. _journal.Skip(mark).Select(x => x.Item).Distinct().Select(x => (x, Stock(x)))];

    /// <summary>Wohin der Vorrat zu Beginn der Frage überhaupt führt, ohne auf Mengen zu achten.</summary>
    private HashSet<ushort> Near() => _near ??= [.. CraftBook.Reachable(
        _stock.Where(x => x.Value > 0).Select(x => x.Key).Concat(_journal.Where(x => x.Before > 0).Select(x => x.Item)), tools, machines)];

    /// <summary>Eine Zutat aus genau dieser Sorte: erst der Rest im Vorrat, dann der Weg dorthin.</summary>
    private void LackPick(CraftNeed need, ushort pick, long count, bool loose, Gap gap)
    {
        ushort name = need.Variants.Length > 1 || loose && Recipes.IsGroup(need.Want) ? need.Want : pick;
        // „Stamm (beliebig)“ auch dort, wo das Rezept der Bretter eine Holzart hat, die Bretter aber beliebig sind
        if (loose && Trees.IsLog(name)) name = Recipes.AnyLog;
        if (!_open.Contains(pick))
        {
            long rest = System.Math.Min(count, Stock(pick)); // weniger, als in ein Feld gehört, aber da
            if (rest > 0) Set(pick, Stock(pick) - rest);
            count -= rest;
            if (count > 0) Lack(pick, count, name, gap);
        }
        else gap.Items[name] = gap.Items.GetValueOrDefault(name) + count;
    }
}
