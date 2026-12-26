using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Der Handel in der Welt des Spiels: welche Händler in der Nähe stehen und der zuletzt gezeigte Stand eines Händlers.
public sealed partial class GameClient
{
    /// <summary>Die Händler in der Nähe, wie der Server sie zuletzt genannt hat.</summary>
    public IReadOnlyList<TraderSpot> Traders { get; private set; } = [];

    /// <summary>Zuletzt gesehener Händlerstand, null vor dem ersten.</summary>
    public TradeViewMsg? TradeView { get; private set; }

    /// <summary>Zuletzt gesehener Stand des Auktionshauses, null vor dem ersten.</summary>
    public AuctionViewMsg? Auctions { get; private set; }

    internal void ApplyTrade(ContentMsg msg)
    {
        if (msg is TradersMsg t) Traders = t.Traders;
        else if (msg is TradeViewMsg v) TradeView = v;
        else if (msg is AuctionViewMsg a) Auctions = a;
    }
}
