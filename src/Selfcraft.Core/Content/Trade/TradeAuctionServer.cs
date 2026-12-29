using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Das Auktionshaus am Server (Content/Trade): gehandelt wird nur beim Händler; die Regeln stehen in AuctionHouse. Gespeichert wird es mit den Händlern.
public sealed partial class GameServer
{
    private AuctionHouse _auctions = new();

    /// <summary>Geschlossen per /auktion oder durch die Welteinstellung „Auktionshaus“.</summary>
    private bool AuctionShut => _auctions.Shut || !_info.Settings.AllowAuction;

    private void HandleAuction(PlayerSession s, AuctionActionMsg m)
    {
        if (TradingCamp(s, m.CellX, m.CellZ) is not { } camp)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zu weit vom Händler entfernt."));
            return;
        }
        double day = _calendar.TotalDays;
        bool changed = _auctions.Expire(day);
        void Give(ItemStack stack) => GiveOrDrop(s, stack, s.Position + new Vec3d(0, 1, 0), send: false);
        var sold = m.Action == AuctionAction.Buy ? _auctions.Auctions.FirstOrDefault(a => a.Id == m.Id) : null;
        var result = m.Action is AuctionAction.Place or AuctionAction.Buy && !_info.Settings.AllowAuction ? AuctionResult.Shut : m.Action switch
        {
            AuctionAction.Place => _auctions.Place(s.Name, s.Inventory, m.Slot, m.Price, day),
            AuctionAction.Buy => _auctions.Buy(s.Name, s.Inventory, m.Id, Give),
            AuctionAction.Cancel => _auctions.Cancel(s.Name, m.Id),
            AuctionAction.Collect => _auctions.Collect(s.Name, m.Id, Give),
            _ => AuctionResult.None,
        };
        if (result is AuctionResult.Listed or AuctionResult.Bought or AuctionResult.Cancelled or AuctionResult.Collected)
        {
            changed = true;
            SendInventory(s);
            EmitSound(Sound.Pickup, camp.Counter.Center, 0.5f);
        }
        if (result == AuctionResult.Bought && _players.Values.FirstOrDefault(p => AuctionHouse.SameName(p.Name, sold?.Seller)) is { } seller)
            seller.Conn.Send(new ChatMsg(ChatKind.Reply, $"{s.Name} hat dir im Auktionshaus etwas abgekauft. Das Geld liegt bei den Händlern."));
        s.Conn.Send(AuctionsFor(s, result));
        if (!changed) return;
        foreach (var other in _players.Values) // wer auch gerade bei einem Händler steht, sieht den neuen Stand
            if (other.Id != s.Id && _tradeWatch.TryGetValue(other.Id, out var w) && w.Viewing is var (x, z) && TradingCamp(other, x, z) is not null)
                other.Conn.Send(AuctionsFor(other, AuctionResult.None));
    }

    /// <summary>Das Auktionshaus füllen oder ansehen (Probelauf).</summary>
    public void AuctionForTest(Action<AuctionHouse> change) => RunOnTick(() => change(_auctions));

    private AuctionViewMsg AuctionsFor(PlayerSession s, AuctionResult result)
    {
        _auctions.Expire(_calendar.TotalDays);
        bool Mine(Auction a) => AuctionHouse.SameName(a.Seller, s.Name);
        var entries = _auctions.Auctions.Where(a => Mine(a) || a.State == AuctionState.Open)
            .OrderByDescending(Mine).ThenByDescending(a => a.Id).Take(AuctionHouse.MostShown)
            .Select(a => new AuctionEntry(a.Id, a.Seller, a.Item, a.Count, a.Data, a.Extra, a.Price, a.Cut,
                System.Math.Max(0, (int)System.Math.Ceiling(a.EndsDay - _calendar.TotalDays)), a.State, Mine(a), a.Hue))
            .ToList();
        return new AuctionViewMsg(_auctions.Fee, _auctions.CutPercent, AuctionShut, result, entries);
    }

    /// <summary>/auktion [gebuehr &lt;Münzen&gt; | anteil &lt;Prozent&gt; | an | aus], englisch /auction [fee | cut | on | off].</summary>
    private string AuctionCommand(string[] parts, bool admin)
    {
        if (parts.Length < 2)
            return AuctionShut ? "Das Auktionshaus ist geschlossen."
                : $"Auktionshaus: Gebühr {_auctions.Fee}, Anteil {_auctions.CutPercent} %, Laufzeit {AuctionHouse.RunDays} Tage.";
        if (!admin) return "Dazu fehlen dir die Rechte.";
        int value = parts.Length > 2 && int.TryParse(parts[2], out int v) ? v : -1;
        switch (parts[1].ToLowerInvariant())
        {
            case "an" or "on": _auctions.Shut = false; break;
            case "aus" or "off": _auctions.Shut = true; break;
            case "gebuehr" or "gebühr" or "fee" when value is >= 0 and <= 100: _auctions.Fee = value; break;
            case "anteil" or "cut" when value is >= 0 and <= 50: _auctions.CutPercent = value; break;
            default: return "So geht es: /auktion gebuehr <0–100>, /auktion anteil <0–50> oder /auktion an|aus";
        }
        return AuctionCommand([parts[0]], admin);
    }
}
