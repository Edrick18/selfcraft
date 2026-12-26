using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Trade;

/// <summary>Ein Posten eines Händlers: Ding, Stück je Posten, Preis in Münzen und wie viele Posten er noch hergibt oder ankauft.</summary>
public sealed class Offer
{
    public ushort Item { get; set; }
    public int Lot { get; set; }
    public int Price { get; set; }
    public int Stock { get; set; }
}

/// <summary>Der Stand eines Händlers: Kasse, Waren, Ankaufliste und wann zuletzt Nachschub kam (Spieltag). Wird gespeichert.</summary>
public sealed class TraderState
{
    public TraderKind Kind { get; set; }
    public int Money { get; set; }
    public int RestockDay { get; set; }
    public int Round { get; set; }
    public List<Offer> Selling { get; set; } = [];
    public List<Offer> Buying { get; set; } = [];

    /// <summary>Zählt jede Änderung: Ein Handel auf einem alten Bild (ein anderer war schneller) wird abgelehnt.</summary>
    public int Revision { get; set; }
}

/// <summary>Wie ein Handel ausgeht.</summary>
public enum TradeResult : byte { Done, Stale, Nothing, NoStock, NoGoods, NoCoins, TraderPoor, TooFar }

/// <summary>So viele Posten (<c>Lots</c>) der Zeile <c>Index</c> einer Liste.</summary>
public readonly record struct TradeLine(int Index, int Lots);

/// <summary>Die Regeln des Handels wie in Vintage Story: Nachschub, Kasse, was der Händler nimmt, und der Handel selbst.</summary>
public static class TradeRules
{
    /// <summary>Alle so viele Spieltage neue Ware.</summary>
    public const int RestockDays = 7;

    /// <summary>Je Durchgang mit der Pfanne liegt so selten eine alte Münze darin (Vintage Story: etwa 0,6 % für ein Zahnrad im Sand).</summary>
    public const double PanCoinChance = 0.01;

    /// <summary>Werkzeug kauft er nur fast neu (Anteil der Haltbarkeit, der noch da ist), Essen nur halbwegs frisch.</summary>
    public const double MinCondition = 0.95, MinFresh = 0.5;

    /// <summary>Nach so vielen verpassten Wochen ändert sich die Kasse nicht weiter.</summary>
    private const int MostPeriods = 4;

    private static Random Dice(long seed, int cellX, int cellZ, int round) => new(Hashing.Hash(seed ^ 0x7A11E, cellX, round, cellZ).GetHashCode());

    private static double Spread(Random r, double avg, double var) => avg + (r.NextDouble() * 2 - 1) * var;

    private static int Rounded(double value, int least) => System.Math.Max(least, (int)System.Math.Round(value, MidpointRounding.AwayFromZero));

    /// <summary>Ein Händler, den noch niemand gesehen hat.</summary>
    public static TraderState Fresh(TraderKind kind, long seed, int cellX, int cellZ, int day)
    {
        var def = TraderLists.Of(kind);
        var dice = Dice(seed, cellX, cellZ, 0);
        var state = new TraderState { Kind = kind, Money = Rounded(Spread(dice, def.Money, def.MoneyVar), 0), RestockDay = day };
        Roll(state, def, dice);
        return state;
    }

    private static void Roll(TraderState t, TraderDef def, Random dice)
    {
        t.Selling = Pick(def.Selling, def.Sells, dice);
        t.Buying = Pick(def.Buying, def.Buys, dice);
    }

    private static List<Offer> Pick(Ware[] wares, int most, Random dice)
    {
        var order = Enumerable.Range(0, wares.Length).ToArray();
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = dice.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        var chosen = order.Take(most).OrderBy(i => i); // in der Reihenfolge der Liste, damit Gleichartiges beisammen steht
        return chosen.Select(i => wares[i]).Select(w => new Offer
        {
            Item = w.Item, Lot = w.Lot, Price = Rounded(Spread(dice, w.Price, w.PriceVar), 1), Stock = Rounded(Spread(dice, w.Stock, w.StockVar), 1),
        }).ToList();
    }

    /// <summary>
    /// Sind seit dem letzten Nachschub sieben Tage um: neue Waren, und die Kasse nähert sich dem Gewohnten (arm +1 bis +11, reich bis −3).
    /// True, wenn sich etwas geändert hat.
    /// </summary>
    public static bool Restock(TraderState t, long seed, int cellX, int cellZ, int day)
    {
        int periods = (day - t.RestockDay) / RestockDays;
        if (periods <= 0) return false;
        t.RestockDay += periods * RestockDays;
        t.Round += periods;
        var def = TraderLists.Of(t.Kind);
        var dice = Dice(seed, cellX, cellZ, t.Round);
        for (int i = 0; i < System.Math.Min(periods, MostPeriods); i++)
            t.Money = System.Math.Max(0, t.Money + (t.Money < def.Money ? dice.Next(1, 12) : -dice.Next(0, 4)));
        Roll(t, def, dice);
        t.Revision++;
        return true;
    }

    // ---------------- Was der Händler nimmt ----------------

    /// <summary>Wie frisch ein Stück noch ist (1 = neu).</summary>
    private static double Freshness(ItemStack s, double nowMinutes) =>
        !Farming.IsStamped(s) ? 1
        : System.Math.Clamp(((s.Data & ~Farming.CountBits(s.Id)) - nowMinutes) / (Farming.ShelfLifeDays(s) * Farming.MinutesPerDay), 0, 1);

    /// <summary>
    /// Nimmt der Händler dieses Stück? Werkzeug und alles mit Haltbarkeit ab 95 %, Essen ab halber Frische, sonst nur unversehrt: keine volle Tasche,
    /// kein heißes Metall, nichts Angebrochenes.
    /// </summary>
    public static bool Sellable(ItemStack s, double nowMinutes)
    {
        if (s.IsEmpty || !ItemRegistry.Exists(s.Id)) return false;
        if (Bags.IsFilled(s)) return false;
        if (ItemRegistry.Durability(s) is var durability and > 0) return durability - s.Data >= durability * MinCondition;
        if (Farming.IsPerishable(s.Id)) return Freshness(s, nowMinutes) >= MinFresh;
        if (s.Extra != 0) return false;
        return s.Data == 0 || Heat.CarriesHeat(s.Id) && Heat.Of(s) < Heat.Ambient + 30;
    }

    private static IEnumerable<int> Slots(Inventory inv) => Enumerable.Range(0, inv.Size).Where(i => !inv.IsBagSlot(i));

    /// <summary>So viele Stück dieses Dings, die der Händler nimmt, hat er bei sich (Hotbar, Rucksack, Taschen).</summary>
    public static int Goods(Inventory inv, ushort item, double nowMinutes) =>
        Slots(inv).Where(i => inv[i].Id == item && Sellable(inv[i], nowMinutes)).Sum(i => inv[i].Count);

    /// <summary>Münzen im Inventar.</summary>
    public static int Coins(Inventory inv) => Slots(inv).Where(i => inv[i].Id == TradeIds.Coin).Sum(i => inv[i].Count);

    /// <summary>So viele Münzen aus dem Inventar nehmen; ob genug da sind, prüft der Aufrufer (<see cref="Coins"/>).</summary>
    internal static void PayCoins(Inventory inv, int count) => Remove(inv, s => s.Id == TradeIds.Coin, count);

    private static void Remove(Inventory inv, Func<ItemStack, bool> which, int count)
    {
        // hinten zuerst: die Schnellleiste bleibt, solange es geht
        foreach (int i in Slots(inv).Reverse().ToList())
        {
            if (count <= 0) return;
            var s = inv[i];
            if (s.IsEmpty || !which(s)) continue;
            int take = System.Math.Min(count, s.Count);
            inv.SetSlot(i, take == s.Count ? ItemStack.Empty : s.WithCount(s.Count - take));
            count -= take;
        }
    }

    // ---------------- Der Handel ----------------

    /// <summary>
    /// Ein Handel als Ganzes: <paramref name="buys"/> kauft der Spieler beim Händler, <paramref name="sells"/> verkauft er ihm. Geht nur auf, wenn alles
    /// vorrätig ist, der Spieler die Waren und die Münzen hat und die Kasse des Händlers reicht; sonst ändert sich nichts. <paramref name="give"/> bekommt, was
    /// ins Inventar soll (Ware und Münzen). <c>Net</c> ist, was der Spieler bekommt (negativ: zahlt).
    /// </summary>
    public static (TradeResult Result, int Net) Deal(TraderState t, Inventory inv, IReadOnlyList<TradeLine> buys, IReadOnlyList<TradeLine> sells,
        double nowMinutes, Action<ItemStack> give)
    {
        if (buys.Count == 0 && sells.Count == 0) return (TradeResult.Nothing, 0);
        var buying = Sum(buys, t.Selling);
        var selling = Sum(sells, t.Buying);
        if (buying is null || selling is null) return (TradeResult.Stale, 0);
        if (buying.Any(l => l.Value > t.Selling[l.Key].Stock) || selling.Any(l => l.Value > t.Buying[l.Key].Stock)) return (TradeResult.NoStock, 0);
        int cost = buying.Sum(l => l.Value * t.Selling[l.Key].Price), gain = selling.Sum(l => l.Value * t.Buying[l.Key].Price);
        int net = gain - cost;
        var wanted = selling.GroupBy(l => t.Buying[l.Key].Item).ToDictionary(g => g.Key, g => g.Sum(l => l.Value * t.Buying[l.Key].Lot));
        if (wanted.Any(w => Goods(inv, w.Key, nowMinutes) < w.Value)) return (TradeResult.NoGoods, net);
        if (net < 0 && Coins(inv) < -net) return (TradeResult.NoCoins, net);
        if (net > 0 && net > t.Money) return (TradeResult.TraderPoor, net);

        foreach (var (item, count) in wanted) Remove(inv, s => s.Id == item && Sellable(s, nowMinutes), count);
        if (net < 0) Remove(inv, s => s.Id == TradeIds.Coin, -net);
        else if (net > 0) give(new ItemStack(TradeIds.Coin, net));
        foreach (var (index, lots) in buying)
        {
            var offer = t.Selling[index];
            give(new ItemStack(offer.Item, offer.Lot * lots));
            offer.Stock -= lots;
        }
        foreach (var (index, lots) in selling) t.Buying[index].Stock -= lots;
        t.Money -= net;
        t.Revision++;
        return (TradeResult.Done, net);
    }

    /// <summary>Zeilen derselben Nummer zusammengezählt; null, wenn eine ins Leere zeigt oder nicht zählt.</summary>
    private static Dictionary<int, int>? Sum(IReadOnlyList<TradeLine> lines, List<Offer> offers)
    {
        var sum = new Dictionary<int, int>();
        foreach (var (index, lots) in lines)
        {
            if (index < 0 || index >= offers.Count || lots <= 0 || lots > 10_000) return null;
            sum[index] = System.Math.Min(10_000, sum.GetValueOrDefault(index) + lots);
        }
        return sum;
    }
}
