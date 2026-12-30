using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

// Die zweite Seite des Handelsfensters: das Auktionshaus. Links die Angebote der anderen, rechts die eigenen (mit dem, was auf Abholung wartet), darunter
// bietet man selbst an: Stapel wählen, Preis setzen.
public partial class TradeWindow
{
    private const int AuctionHeight = 270;

    private VBoxContainer _tradePane = null!, _auctionPane = null!, _offers = null!, _mine = null!;
    private HFlowContainer _items = null!;
    private Label _chosen = null!, _askLabel = null!;
    private Button _switch = null!, _list = null!;
    private bool _auctionOpen;
    private int _pick = -1, _ask = 5; // gewähltes Feld und verlangter Preis

    private VBoxContainer AuctionPane()
    {
        var pane = new VBoxContainer { Visible = false };
        pane.AddThemeConstantOverride("separation", 8);
        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 14);
        pane.AddChild(sides);
        _offers = Side(sides, "Angebote", AuctionHeight);
        _mine = Side(sides, "Deine Angebote", AuctionHeight);

        pane.AddChild(new Label { Text = "Etwas anbieten: Stapel wählen und Preis setzen (mit Umschalt in Zehnerschritten)" });
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 96), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        pane.AddChild(scroll);
        _items = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_items);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        pane.AddChild(line);
        line.AddChild(_chosen = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true });
        line.AddChild(Step("−", true, () => Ask(_ask - (KeyMap.ShiftDown ? 10 : 1))));
        line.AddChild(_askLabel = Text("", 18, UiTheme.Gold));
        _askLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _askLabel.CustomMinimumSize = new Vector2(44, 0);
        line.AddChild(Coin());
        line.AddChild(Step("+", true, () => Ask(_ask + (KeyMap.ShiftDown ? 10 : 1))));
        _list = new Button { FocusMode = Control.FocusModeEnum.None };
        _list.Pressed += () => Callable.From(ListPicked).CallDeferred();
        line.AddChild(_list);
        return pane;
    }

    private static TextureRect Coin()
    {
        var coin = new TextureRect
        {
            CustomMinimumSize = new Vector2(22, 22), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        coin.ShowIcon(BlockMaterials.Icon(TradeIds.Coin));
        return coin;
    }

    /// <summary>Zwischen Handel und Auktionshaus wechseln.</summary>
    public void ShowAuction(bool on)
    {
        _auctionOpen = on;
        _note.Text = "";
        Rebuild();
    }

    /// <summary>Feld und Preis fürs Anbieten wählen.</summary>
    public void Pick(int slot, int price)
    {
        _pick = slot;
        Ask(price);
    }

    private void Ask(int price)
    {
        _ask = System.Math.Clamp(price, 1, AuctionHouse.MostPrice);
        Rebuild();
    }

    public void ListPicked()
    {
        if (_pick >= 0) Send(AuctionAction.Place, slot: _pick, price: _ask);
    }

    private void Send(AuctionAction action, int id = 0, int slot = 0, int price = 0)
    {
        if (_view is { } v) _client.SendContent(new AuctionActionMsg(v.CellX, v.CellZ, action, id, slot, price));
    }

    public void AuctionNews(AuctionViewMsg a)
    {
        if (!IsOpen) return;
        if (a.Result != AuctionResult.None)
        {
            _note.Text = Word(a.Result);
            bool good = a.Result is AuctionResult.Listed or AuctionResult.Bought or AuctionResult.Cancelled or AuctionResult.Collected;
            _note.AddThemeColorOverride("font_color", good ? UiTheme.Gold : UiTheme.WarnLight);
            if (a.Result == AuctionResult.Listed) _pick = -1;
        }
        Rebuild();
    }

    private static string Word(AuctionResult result) => result switch
    {
        AuctionResult.Listed => "Angeboten.",
        AuctionResult.Bought => "Gekauft.",
        AuctionResult.Cancelled => "Zurückgezogen; hol die Ware rechts ab.",
        AuctionResult.Collected => "Abgeholt.",
        AuctionResult.NoGoods => "Das lässt sich nicht anbieten.",
        AuctionResult.NoCoins => "Dir fehlen Münzen.",
        AuctionResult.TooMany => "Mehr als zehn Angebote auf einmal gehen nicht.",
        AuctionResult.Gone => "Das Angebot gibt es nicht mehr.",
        AuctionResult.Own => "Das ist dein eigenes Angebot.",
        AuctionResult.Shut => "Das Auktionshaus ist geschlossen.",
        _ => "",
    };

    private bool Offerable(int slot)
    {
        var inv = _client.Inventory;
        if (slot < 0 || slot >= inv.Size || inv.IsBagSlot(slot)) return false;
        var stack = inv[slot];
        return !stack.IsEmpty && stack.Id != TradeIds.Coin && !Bags.IsFilled(stack) && ItemRegistry.Exists(stack.Id);
    }

    /// <summary>Was der Spieler bei sich hat, als Kennzeichen: Ändert es sich, wird neu gebaut.</summary>
    private string Stock() => string.Join(',', Enumerable.Range(0, _client.Inventory.Size).Where(Offerable).Select(i => $"{i}:{_client.Inventory[i].Id}x{_client.Inventory[i].Count}"));

    private void RebuildAuction()
    {
        _title.Text = "Auktionshaus";
        var a = _client.Auctions;
        _days.Text = a is null ? "" : a.Shut ? "Das Auktionshaus ist geschlossen." : $"Gebühr je Angebot: {a.Fee} · Anteil am Verkauf: {a.CutPercent} %";
        int coins = TradeRules.Coins(_client.Inventory);
        foreach (var rows in new[] { _offers, _mine })
            foreach (var child in rows.GetChildren())
            {
                rows.RemoveChild(child);
                child.QueueFree();
            }
        foreach (var e in a?.Entries ?? [])
        {
            if (e.Mine) _mine.AddChild(AuctionRow(e, e.State == AuctionState.Open ? "Zurückziehen" : "Abholen", true,
                () => Send(e.State == AuctionState.Open ? AuctionAction.Cancel : AuctionAction.Collect, e.Id)));
            else if (e.State == AuctionState.Open) _offers.AddChild(AuctionRow(e, "Kaufen", coins >= e.Price && a!.Shut == false, () => Send(AuctionAction.Buy, e.Id)));
        }

        if (!Offerable(_pick)) _pick = -1;
        foreach (var child in _items.GetChildren())
        {
            _items.RemoveChild(child);
            child.QueueFree();
        }
        for (int i = 0; i < _client.Inventory.Size; i++)
            if (Offerable(i)) _items.AddChild(ItemButton(i));
        var picked = _pick < 0 ? ItemStack.Empty : _client.Inventory[_pick];
        _chosen.Text = picked.IsEmpty ? "Noch nichts gewählt" : $"{picked.Count} × {NameOf(picked)}";
        _askLabel.Text = $"{_ask}";
        _list.Text = $"Anbieten (Gebühr {a?.Fee ?? 0})";
        _list.Disabled = _pick < 0 || a is null || a.Shut || coins < a.Fee;
        _coins.Text = $"Deine Münzen: {coins}";
    }

    /// <summary>Name des Stücks, Töpferware mit ihrer Tonfarbe.</summary>
    private static string NameOf(ItemStack s) =>
        Selfcraft.Core.Content.Wardrobe.Named(s, Selfcraft.Core.World.Clays.Named(s, ItemRegistry.Get(s.Id).Name));

    private Control AuctionRow(AuctionEntry e, string verb, bool enabled, Action act)
    {
        var row = new PanelContainer { CustomMinimumSize = new Vector2(RowWidth, 46) };
        row.AddThemeStyleboxOverride("panel", e.Mine && e.State != AuctionState.Open ? UiTheme.SlotSelected : UiTheme.Slot);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 6);
        row.AddChild(line);
        var icon = new TextureRect
        {
            CustomMinimumSize = new Vector2(34, 34), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var stack = new ItemStack(e.Item, e.Count, e.Data, e.Extra) { Hue = e.Hue };
        icon.ShowIcon(ArmorUi.Icon(stack, null));
        line.AddChild(icon);

        var texts = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        texts.AddThemeConstantOverride("separation", -2);
        line.AddChild(texts);
        string name = ItemRegistry.Exists(e.Item) ? NameOf(stack) : "?";
        texts.AddChild(Text($"{e.Count} × {name}", 15, UiTheme.Light, clip: true));
        string time = e.DaysLeft <= 1 ? "läuft bald ab" : $"noch {e.DaysLeft} Tage";
        string info = !e.Mine ? $"von {e.Seller} · {time}"
            : e.State == AuctionState.Sold ? $"verkauft · {e.Price - e.Cut} abzuholen"
            : e.State == AuctionState.Back ? "nicht verkauft · Ware abzuholen" : time;
        texts.AddChild(Text(info, 12, UiTheme.Light, clip: true));

        var price = Text($"{e.Price}", 18, UiTheme.Gold);
        price.HorizontalAlignment = HorizontalAlignment.Right;
        price.CustomMinimumSize = new Vector2(34, 0);
        line.AddChild(price);
        line.AddChild(Coin());
        var button = Step(verb, enabled, act);
        button.CustomMinimumSize = new Vector2(112, 30);
        line.AddChild(button);
        return row;
    }

    private Button ItemButton(int slot)
    {
        var stack = _client.Inventory[slot];
        var button = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(46, 46), TooltipText = NameOf(stack) };
        var style = slot == _pick ? UiTheme.SlotSelected : UiTheme.Slot;
        foreach (var state in new[] { "normal", "hover", "pressed" }) button.AddThemeStyleboxOverride(state, style);
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.Minsize, 5);
        icon.ShowIcon(ArmorUi.Icon(stack, null));
        button.AddChild(icon);
        if (stack.Count > 1)
        {
            var count = Text($"{stack.Count}", 12, UiTheme.Light);
            count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 3);
            button.AddChild(count);
        }
        button.Pressed += () => Callable.From(() => Pick(slot, _ask)).CallDeferred();
        return button;
    }
}
