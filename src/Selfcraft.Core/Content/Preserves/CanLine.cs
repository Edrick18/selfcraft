using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Falzmaschine: füllt Dosen und verschließt sie, solange ihre Welle sich dreht. Reine Regeln über den acht Feldern; Kraft, Klang und Anzeige macht der Server
/// (GameServer.Preserves.cs). Zahlen vorläufig.
/// </summary>
public static class CanLine
{
    /// <summary>Leere Dosen, Deckel, vier Felder für die Füllung, zwei für Fertiges.</summary>
    public const int CanSlot = 0, LidSlot = 1, FoodSlot = 2, FoodSlots = 4, OutSlot = FoodSlot + FoodSlots, OutSlots = 2, Slots = OutSlot + OutSlots;

    /// <summary>Sekunden je Dose bei voller Kraft; so viel Kraft braucht sie dabei.</summary>
    public const double SecondsPerCan = 4;
    public const int Demand = 6;

    private static IEnumerable<int> Food => Enumerable.Range(FoodSlot, FoodSlots);

    public static bool Accepts(int slot, ushort item) => slot switch
    {
        CanSlot => item == PreserveIds.Can,
        LidSlot => item == PreserveIds.CanLid,
        >= FoodSlot and < OutSlot => Cooking.CanSortOf(item) != CanSort.None,
        _ => false,
    };

    /// <summary>Legt davon so viel ein, wie Platz hat; gibt zurück, wie viele nicht hineinpassten.</summary>
    public static int Insert(ItemStack[] slots, ItemStack stack)
    {
        int left = stack.Count, most = stack.IsEmpty ? 0 : ItemRegistry.MaxStack(stack.Id);
        foreach (bool same in (bool[])[true, false]) // erst dazu, dann in ein leeres Feld
            for (int i = 0; i < OutSlot && left > 0; i++)
            {
                var there = slots[i];
                if (!Accepts(i, stack.Id) || there.IsEmpty == same || same && !there.SameKind(stack) || !there.IsEmpty && there.Count >= most) continue;
                int have = there.IsEmpty ? 0 : there.Count, put = System.Math.Min(left, most - have);
                slots[i] = stack.WithCount(have + put) with { Data = have == 0 ? stack.Data : Farming.MergedData(there, stack.WithCount(put)) };
                left -= put;
            }
        return left;
    }

    /// <summary>Was in die nächste Dose kommt: aus einem Feld mit genug davon, sonst gemischt. Leer, wenn es nicht für eine ganze reicht.</summary>
    private static List<(int Slot, int Count)> Portion(IReadOnlyList<ItemStack> slots)
    {
        foreach (int i in Food)
            if (!slots[i].IsEmpty && slots[i].Count >= Canning.Pieces) return [(i, Canning.Pieces)];
        var take = new List<(int, int)>();
        int need = Canning.Pieces;
        foreach (int i in Food)
        {
            if (slots[i].IsEmpty || need == 0) continue;
            int n = System.Math.Min(need, slots[i].Count);
            take.Add((i, n));
            need -= n;
        }
        return need == 0 ? take : [];
    }

    /// <summary>Die Dose, die als Nächstes herauskommt, und wohin; null, wenn etwas fehlt oder alles voll ist.</summary>
    private static (ItemStack Can, int Slot, List<(int Slot, int Count)> Food)? Next(IReadOnlyList<ItemStack> slots)
    {
        if (slots.Count < Slots || slots[CanSlot].IsEmpty || slots[LidSlot].IsEmpty || Portion(slots) is not { Count: > 0 } food) return null;
        var can = Canning.OfPieces(PreserveIds.CanSealed, food.SelectMany(f => Enumerable.Repeat(slots[f.Slot].Id, f.Count)));
        int soonest = food.Select(f => slots[f.Slot].Data).Where(d => d != 0).DefaultIfEmpty(0).Min();
        can = can with { Data = soonest };
        int most = ItemRegistry.MaxStack(can.Id);
        for (int i = OutSlot; i < Slots; i++)
            if (!slots[i].IsEmpty && slots[i].SameKind(can) && slots[i].Count < most) return (can, i, food);
        for (int i = OutSlot; i < Slots; i++)
            if (slots[i].IsEmpty) return (can, i, food);
        return null;
    }

    public static bool HasWork(IReadOnlyList<ItemStack> slots) => Next(slots) is not null;

    /// <summary>Eine Dose füllen und falzen. Falsch, wenn nichts zu tun ist.</summary>
    public static bool Work(ItemStack[] slots)
    {
        if (Next(slots) is not { } next) return false;
        slots[CanSlot] = slots[CanSlot].WithCount(slots[CanSlot].Count - 1);
        slots[LidSlot] = slots[LidSlot].WithCount(slots[LidSlot].Count - 1);
        foreach (var (slot, count) in next.Food) slots[slot] = slots[slot].WithCount(slots[slot].Count - count);
        var there = slots[next.Slot];
        slots[next.Slot] = there.IsEmpty ? next.Can : there.WithCount(there.Count + 1) with { Data = Farming.MergedData(there, next.Can) };
        return true;
    }

    /// <summary>Was beim Anschauen dasteht: Vorrat, Fertiges und was fehlt.</summary>
    public static string Line(IReadOnlyList<ItemStack>? shown)
    {
        int Count(int slot) => shown is not null && slot < shown.Count && !shown[slot].IsEmpty ? shown[slot].Count : 0;
        int cans = Count(CanSlot), lids = Count(LidSlot), food = Food.Sum(Count), done = Count(OutSlot) + Count(OutSlot + 1);
        string stock = $"{cans} Dosen, {lids} Deckel, {food} Stück Füllung";
        string ready = done > 0 ? $"\nFertig: {done} {(done == 1 ? "Dose" : "Dosen")}, noch nicht eingekocht" : "";
        string missing = cans == 0 ? "Es fehlen leere Dosen." : lids == 0 ? "Es fehlen Deckel." : food < Canning.Pieces ? "Es fehlt Füllung." : HasWork(shown!) ? "" : "Die Ablage ist voll.";
        return stock + ready + (missing.Length > 0 ? "\n" + missing : "");
    }
}
