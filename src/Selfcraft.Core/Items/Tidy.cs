namespace Selfcraft.Core.Items;

/// <summary>Sortieren im Fenster: Teilstapel derselben Sorte zusammen, dann in der Reihenfolge der Gegenstandsliste.</summary>
public static class Tidy
{
    private static Dictionary<ushort, int>? _ranks;

    private static int Rank(ushort id)
    {
        var ranks = _ranks ??= ItemCatalog.Listed.Select((d, i) => (d.Id, i)).ToDictionary(x => x.Id, x => x.i);
        return ranks.TryGetValue(id, out int rank) || ranks.TryGetValue(ItemCatalog.EntryOf(id), out rank) ? rank : int.MaxValue;
    }

    /// <summary>Dieselben Stücke in möglichst wenigen Stapeln, geordnet. Größer als die Stapelgröße wird keiner; ein größerer aus alten Welten bleibt, wie er ist.</summary>
    public static List<ItemStack> Arrange(IEnumerable<ItemStack> stacks)
    {
        var merged = new List<ItemStack>();
        foreach (var stack in stacks)
        {
            var rest = stack;
            for (int i = 0; i < merged.Count && !rest.IsEmpty; i++)
            {
                var m = merged[i];
                int max = ItemRegistry.MaxStack(m.Id);
                if (!m.SameKind(rest) || m.Count >= max) continue;
                int put = System.Math.Min(rest.Count, max - m.Count);
                merged[i] = m with { Count = m.Count + put, Data = Farming.MergedData(m, rest.WithCount(put)) };
                rest = rest.WithCount(rest.Count - put);
            }
            if (!rest.IsEmpty) merged.Add(rest);
        }
        merged.Sort((a, b) =>
        {
            int by = Rank(a.Id).CompareTo(Rank(b.Id));
            if (by == 0) by = a.Id.CompareTo(b.Id);
            if (by == 0) by = a.Extra.CompareTo(b.Extra);
            if (by == 0) by = a.Hue.CompareTo(b.Hue);
            if (by == 0) by = a.Data.CompareTo(b.Data);
            return by != 0 ? by : b.Count.CompareTo(a.Count);
        });
        return merged;
    }
}
