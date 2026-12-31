using Godot;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Trade;

namespace Selfcraft.Game.Ui;

// Beim Schatzsucher steht im Handelsfenster ein Knopf für das Reittier (Content/Animals/MountTrade.cs)
public partial class TradeWindow
{
    private Button? _mount;

    private void ShowMountOffer(TradeViewMsg v)
    {
        if (_mount is null)
        {
            _mount = new Button { FocusMode = Control.FocusModeEnum.None };
            _mount.Pressed += BuyMount;
            _switch.AddSibling(_mount);
        }
        _mount.Visible = MountTrade.Sells(v.Trader) && !_auctionOpen;
        if (!_mount.Visible) return;
        _mount.Text = $"Reittier kaufen ({MountTrade.Price} Münzen)";
        bool tack = MountTrade.HasTack(_client.Inventory), coins = TradeRules.Coins(_client.Inventory) >= MountTrade.Price;
        _mount.Disabled = !tack || !coins;
        _mount.TooltipText = !tack ? "Dafür musst du Sattel und Zaumzeug dabeihaben. Du behältst sie." : !coins ? "Dir fehlen Münzen." : "Ein zahmer Wapitihirsch. Er steht danach vor dem Lager bereit.";
    }

    /// <summary>Ein Reittier kaufen (auch für den Probelauf).</summary>
    public void BuyMount()
    {
        if (_view is { } v) _client.SendContent(new MountBuyMsg(v.CellX, v.CellZ));
    }
}
