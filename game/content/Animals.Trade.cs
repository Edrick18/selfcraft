using Godot;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;

namespace Selfcraft.Game.Ui;

// Beim Schatzsucher steht im Handelsfenster ein Knopf für das Reittier (Content/Animals/MountTrade.cs)
public partial class TradeWindow
{
    private Button? _mount;

    private void ShowMountOffer(TradeViewMsg v)
    {
        ShowPetOffer(v);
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

    private readonly Button?[] _pets = new Button?[2]; // Welpe, Kätzchen

    /// <summary>Beim Händler für Landwirtschaft: ein Welpe oder ein Kätzchen (Content/Animals/Pets).</summary>
    private void ShowPetOffer(TradeViewMsg v)
    {
        for (int k = 0; k < 2; k++)
        {
            bool cat = k == 1;
            if (_pets[k] is not { } b)
            {
                _pets[k] = b = new Button { FocusMode = Control.FocusModeEnum.None };
                b.Pressed += () => BuyPet(cat);
                _switch.AddSibling(b);
            }
            b.Visible = Pets.Sells(v.Trader) && !_auctionOpen;
            if (!b.Visible) continue;
            int price = Pets.Price(cat ? EntityKind.Cat : EntityKind.Dog);
            b.Text = cat ? $"Kätzchen kaufen ({price} Münzen)" : $"Welpe kaufen ({price} Münzen)";
            b.Disabled = TradeRules.Coins(_client.Inventory) < price;
            b.TooltipText = b.Disabled ? "Dir fehlen Münzen." : "Es ist zahm, gehört dir und läuft dir gleich nach.";
        }
    }

    /// <summary>Einen Welpen oder ein Kätzchen kaufen (auch für den Probelauf).</summary>
    public void BuyPet(bool cat)
    {
        if (_view is { } v) _client.SendContent(new PetBuyMsg(v.CellX, v.CellZ, cat));
    }

    /// <summary>Ein Reittier kaufen (auch für den Probelauf).</summary>
    public void BuyMount()
    {
        if (_view is { } v) _client.SendContent(new MountBuyMsg(v.CellX, v.CellZ));
    }
}
