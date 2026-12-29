using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Trade;

// Das Auktionshaus (wie in Vintage Story): ein Marktplatz für die ganze Welt, erreichbar an jedem Händler. Wer anbietet, zahlt eine Gebühr und gibt die Ware ab;
// wer kauft, bekommt sie sofort. Das Geld (abzüglich des Anteils) und was zurückkommt, holt der Anbieter an einem Händler ab. Anbieter stehen mit Namen da:
// Spielernummern gelten nur je Verbindung.

/// <summary>Offen, verkauft (das Geld wartet) oder zurück (die Ware wartet: abgelaufen oder zurückgezogen).</summary>
public enum AuctionState : byte { Open, Sold, Back }

public enum AuctionResult : byte { Listed, Bought, Cancelled, Collected, NoGoods, NoCoins, TooMany, Gone, Own, BadPrice, Shut, None = 255 }

public sealed class Auction
{
    public int Id { get; set; }
    public string Seller { get; set; } = "";
    public ushort Item { get; set; }
    public int Count { get; set; }
    public int Data { get; set; }
    public int Extra { get; set; }
    public byte Hue { get; set; }
    public int Price { get; set; }
    /// <summary>Was beim Verkauf abgeht, schon ausgerechnet: Es gilt der Anteil vom Tag des Anbietens.</summary>
    public int Cut { get; set; }
    public double EndsDay { get; set; }
    public AuctionState State { get; set; }

    public ItemStack Stack() => new(Item, Count, Data, Extra) { Hue = Hue };
}

public sealed class AuctionHouse
{
    public const int RunDays = 7, MostPerSeller = 10, MostPrice = 999, MostShown = 200;

    public int NextId { get; set; } = 1;
    /// <summary>Gebühr je Angebot in Münzen und Anteil am Verkaufspreis in Prozent; beides stellt ein Admin mit /auktion.</summary>
    public int Fee { get; set; } = 1;
    public int CutPercent { get; set; } = 10;
    public bool Shut { get; set; }
    public List<Auction> Auctions { get; set; } = [];

    public bool Untouched => Auctions.Count == 0 && NextId == 1 && Fee == 1 && CutPercent == 10 && !Shut;

    public static int CutOf(int price, int percent) => (price * percent + 50) / 100;

    /// <summary>Derselbe Anbieter? Spielernamen gelten ohne Groß und Klein, wie beim Spielstand und beim Beitreten.</summary>
    public static bool SameName(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Den Stapel im Feld <paramref name="slot"/> anbieten. Münzen und volle Taschen bietet man nicht an.</summary>
    public AuctionResult Place(string seller, Inventory inv, int slot, int price, double day)
    {
        if (Shut) return AuctionResult.Shut;
        if (price is < 1 or > MostPrice) return AuctionResult.BadPrice;
        if (slot < 0 || slot >= inv.Size || inv.IsBagSlot(slot)) return AuctionResult.NoGoods;
        var stack = inv[slot];
        if (stack.IsEmpty || stack.Id == TradeIds.Coin || Bags.IsFilled(stack)) return AuctionResult.NoGoods;
        if (Auctions.Count(a => SameName(a.Seller, seller)) >= MostPerSeller) return AuctionResult.TooMany;
        if (TradeRules.Coins(inv) < Fee) return AuctionResult.NoCoins;
        inv.SetSlot(slot, ItemStack.Empty);
        TradeRules.PayCoins(inv, Fee);
        Auctions.Add(new Auction
        {
            Id = NextId++, Seller = seller, Item = stack.Id, Count = stack.Count, Data = stack.Data, Extra = stack.Extra, Hue = stack.Hue,
            Price = price, Cut = CutOf(price, CutPercent), EndsDay = day + RunDays,
        });
        return AuctionResult.Listed;
    }

    public AuctionResult Buy(string buyer, Inventory inv, int id, Action<ItemStack> give)
    {
        if (Shut) return AuctionResult.Shut;
        if (Auctions.FirstOrDefault(a => a.Id == id && a.State == AuctionState.Open) is not { } auction) return AuctionResult.Gone;
        if (SameName(auction.Seller, buyer)) return AuctionResult.Own;
        if (TradeRules.Coins(inv) < auction.Price) return AuctionResult.NoCoins;
        TradeRules.PayCoins(inv, auction.Price);
        give(auction.Stack());
        auction.State = AuctionState.Sold;
        return AuctionResult.Bought;
    }

    public AuctionResult Cancel(string seller, int id)
    {
        if (Auctions.FirstOrDefault(a => a.Id == id && SameName(a.Seller, seller) && a.State == AuctionState.Open) is not { } auction) return AuctionResult.Gone;
        auction.State = AuctionState.Back;
        return AuctionResult.Cancelled;
    }

    /// <summary>Das Geld eines Verkaufs oder die zurückgekommene Ware holen; auch bei geschlossenem Haus.</summary>
    public AuctionResult Collect(string seller, int id, Action<ItemStack> give)
    {
        if (Auctions.FirstOrDefault(a => a.Id == id && SameName(a.Seller, seller) && a.State != AuctionState.Open) is not { } auction) return AuctionResult.Gone;
        Auctions.Remove(auction);
        if (auction.State == AuctionState.Back) give(auction.Stack());
        else
            for (int left = auction.Price - auction.Cut; left > 0; left -= ItemStack.MaxStack)
                give(new ItemStack(TradeIds.Coin, System.Math.Min(left, ItemStack.MaxStack)));
        return AuctionResult.Collected;
    }

    /// <summary>
    /// Beim Laden: Ware, die es nicht mehr gibt (etwa die Wächterwaffen der ausgebauten Klassen), fällt weg. Das Geld für schon Verkauftes bleibt
    /// abzuholen; die Zeile zeigt dann eine Münze.
    /// </summary>
    public void DropUnknown()
    {
        Auctions.RemoveAll(a => a.State != AuctionState.Sold && !ItemRegistry.Known(a.Item));
        foreach (var a in Auctions)
            if (!ItemRegistry.Known(a.Item)) (a.Item, a.Count, a.Data, a.Extra, a.Hue) = (TradeIds.Coin, 1, 0, 0, 0);
    }

    /// <summary>Was abgelaufen ist, wartet beim Anbieter. True, wenn sich etwas geändert hat.</summary>
    public bool Expire(double day)
    {
        bool changed = false;
        foreach (var a in Auctions)
            if (a.State == AuctionState.Open && day >= a.EndsDay)
            {
                a.State = AuctionState.Back;
                changed = true;
            }
        return changed;
    }
}
