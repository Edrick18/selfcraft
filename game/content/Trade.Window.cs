using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Handelsfenster (wie in Vintage Story zwei Seiten und ein Korb): links, was der Händler verkauft, rechts, was er ankauft. „+“ legt einen Posten in den
/// Korb, „−“ nimmt ihn heraus (mit Umschalt fünf); „Handeln“ schickt alles zusammen an den Server, der es als Ganzes ausführt oder ablehnt.
/// </summary>
public partial class TradeWindow : CanvasLayer
{
    private const int RowWidth = 440, ListHeight = 420;

    private readonly GameClient _client;
    private readonly Func<Vec3d> _player;
    private Control _root = null!;
    private Label _title = null!, _days = null!, _total = null!, _coins = null!, _cash = null!, _note = null!;
    private VBoxContainer _selling = null!, _buying = null!;
    private Button _confirm = null!, _clear = null!;
    private TradeViewMsg? _view;
    private readonly Dictionary<int, int> _buys = new(), _sells = new(); // Zeile → Posten im Korb
    private string _shown = ""; // was die Zeilen gerade zeigen (Bestand beim Spieler)

    public TradeWindow(GameClient client, Func<Vec3d> player)
    {
        _client = client;
        _player = player;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    public event Action? Closed;

    /// <summary>Der zuletzt gezeigte Stand (Probelauf).</summary>
    public TradeViewMsg? View => _view;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        _title = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(_title, 23);
        plate.AddChild(_title);
        box.AddChild(plate);
        box.AddChild(_days = new Label { HorizontalAlignment = HorizontalAlignment.Center });
        _days.AddThemeFontSizeOverride("font_size", 14);

        box.AddChild(_tradePane = new VBoxContainer());
        _tradePane.AddThemeConstantOverride("separation", 8);
        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 14);
        _tradePane.AddChild(sides);
        _selling = Side(sides, "Er verkauft");
        _buying = Side(sides, "Er kauft an");

        var sums = new HBoxContainer();
        sums.AddThemeConstantOverride("separation", 20);
        _tradePane.AddChild(sums);
        sums.AddChild(_total = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        sums.AddChild(_coins = new Label());
        sums.AddChild(_cash = new Label());
        box.AddChild(_auctionPane = AuctionPane()); // Trade.Auction.cs
        box.AddChild(_note = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 24) });

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        box.AddChild(buttons);
        _clear = new Button { Text = "Korb leeren", FocusMode = Control.FocusModeEnum.None };
        _clear.Pressed += () =>
        {
            _buys.Clear();
            _sells.Clear();
            Rebuild();
        };
        buttons.AddChild(_clear);
        _switch = new Button { Text = "Auktionshaus", FocusMode = Control.FocusModeEnum.None };
        _switch.Pressed += () => ShowAuction(!_auctionOpen);
        buttons.AddChild(_switch);
        buttons.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var close = new Button { Text = "Schließen", FocusMode = Control.FocusModeEnum.None };
        close.Pressed += RequestClose;
        buttons.AddChild(close);
        _confirm = new Button { Text = "Handeln", FocusMode = Control.FocusModeEnum.None };
        _confirm.Pressed += Confirm;
        buttons.AddChild(_confirm);
    }

    private static VBoxContainer Side(Container parent, string heading, int height = ListHeight)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        parent.AddChild(column);
        var head = new Label { Text = heading, HorizontalAlignment = HorizontalAlignment.Center };
        head.AddThemeFontOverride("font", UiFont.Heading);
        head.AddThemeFontSizeOverride("font_size", 17);
        column.AddChild(head);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(RowWidth + 14, height), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(scroll);
        var rows = new VBoxContainer { CustomMinimumSize = new Vector2(RowWidth, 0) };
        rows.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(rows);
        return rows;
    }

    public void Open(TradeViewMsg view)
    {
        _view = view;
        _buys.Clear();
        _sells.Clear();
        _note.Text = "";
        _auctionOpen = false;
        _pick = -1;
        _root.Visible = true;
        Rebuild();
    }

    public void Refresh(TradeViewMsg view)
    {
        if (!IsOpen || _view is null || view.CellX != _view.CellX || view.CellZ != _view.CellZ) return;
        bool sameOffers = view.Selling.Select(o => (o.Item, o.Lot, o.Price)).SequenceEqual(_view.Selling.Select(o => (o.Item, o.Lot, o.Price)))
                          && view.Buying.Select(o => (o.Item, o.Lot, o.Price)).SequenceEqual(_view.Buying.Select(o => (o.Item, o.Lot, o.Price)));
        _view = view;
        if (view.Result == (byte)TradeResult.Done || !sameOffers)
        {
            _buys.Clear();
            _sells.Clear();
        }
        if (view.Result != TradeViewMsg.None)
        {
            _note.Text = Word((TradeResult)view.Result);
            _note.AddThemeColorOverride("font_color", view.Result == (byte)TradeResult.Done ? UiTheme.Gold : UiTheme.WarnLight);
        }
        Rebuild();
    }

    private static string Word(TradeResult result) => result switch
    {
        TradeResult.Done => "Abgemacht.",
        TradeResult.NoStock => "Davon ist nicht mehr genug da.",
        TradeResult.NoGoods => "Du hast nicht genug davon; er nimmt nur heile und frische Ware.",
        TradeResult.NoCoins => "Dir fehlen Münzen.",
        TradeResult.TraderPoor => "So viel Geld hat der Händler nicht.",
        TradeResult.TooFar => "Zu weit vom Händler entfernt.",
        TradeResult.Stale => "Das Angebot hat sich geändert.",
        _ => "",
    };

    /// <summary>So viele Posten einer Zeile dürfen höchstens in den Korb: was er noch hat bzw. nimmt und was man selbst hat.</summary>
    private int Most(bool buying, int index)
    {
        var offer = buying ? _view!.Selling[index] : _view!.Buying[index];
        if (buying) return offer.Stock;
        int have = TradeRules.Goods(_client.Inventory, offer.Item, _client.NowMinutes);
        int others = _sells.Where(c => c.Key != index && _view.Buying[c.Key].Item == offer.Item).Sum(c => c.Value * _view.Buying[c.Key].Lot);
        return System.Math.Min(offer.Stock, System.Math.Max(0, have - others) / offer.Lot);
    }

    /// <summary>Posten einer Zeile in den Korb legen (negativ: herausnehmen). <paramref name="buying"/>: links, beim Händler kaufen.</summary>
    public void Add(bool buying, int index, int lots)
    {
        if (_view is null || index < 0 || index >= (buying ? _view.Selling : _view.Buying).Count) return;
        var cart = buying ? _buys : _sells;
        int now = System.Math.Clamp(cart.GetValueOrDefault(index) + lots, 0, System.Math.Max(0, Most(buying, index)));
        if (now == 0) cart.Remove(index);
        else cart[index] = now;
        _note.Text = "";
        Rebuild();
    }

    /// <summary>Was der Korb kostet und bringt.</summary>
    private (int Cost, int Gain) Totals() =>
        (_buys.Sum(c => c.Value * _view!.Selling[c.Key].Price), _sells.Sum(c => c.Value * _view!.Buying[c.Key].Price));

    public void Confirm()
    {
        if (_view is null || _buys.Count == 0 && _sells.Count == 0) return;
        var (cost, gain) = Totals();
        _client.SendContent(new TradeDealMsg(_view.CellX, _view.CellZ, _view.Revision,
            [.. _buys.Select(c => new TradeLine(c.Key, c.Value))], [.. _sells.Select(c => new TradeLine(c.Key, c.Value))]));
    }

    private string Holdings() => _view is null ? "" : string.Join(',', _view.Buying.Select(o => TradeRules.Goods(_client.Inventory, o.Item, _client.NowMinutes)))
        + ";" + TradeRules.Coins(_client.Inventory) + Core.Content.Animals.MountTrade.HasTack(_client.Inventory) + (_auctionOpen ? ";" + Stock() : "");

    private void Rebuild()
    {
        if (_view is not { } v) return;
        _shown = Holdings();
        ShowMountOffer(v); // Animals.Trade.cs
        _tradePane.Visible = !_auctionOpen;
        _auctionPane.Visible = _auctionOpen;
        _clear.Visible = _confirm.Visible = !_auctionOpen;
        int waiting = _client.Auctions?.Entries.Count(e => e.Mine && e.State != AuctionState.Open) ?? 0;
        _switch.Text = _auctionOpen ? "Zurück zum Handel" : waiting > 0 ? $"Auktionshaus ({waiting} abzuholen)" : "Auktionshaus";
        if (_auctionOpen)
        {
            RebuildAuction();
            return;
        }
        _title.Text = TraderLists.Of(v.Trader).Name;
        _days.Text = v.DaysLeft <= 1 ? "Morgen kommt neue Ware" : $"Neue Ware in {v.DaysLeft} Tagen";
        Fill(_selling, true, v.Selling);
        Fill(_buying, false, v.Buying);

        var (cost, gain) = Totals();
        int coins = TradeRules.Coins(_client.Inventory), net = gain - cost;
        _total.Text = net < 0 ? $"Du zahlst {-net} Münzen" : net > 0 ? $"Du bekommst {net} Münzen" : "Nichts zu zahlen";
        _total.AddThemeColorOverride("font_color", -net > coins || net > v.Money ? UiTheme.WarnLight : UiTheme.Light);
        _coins.Text = $"Deine Münzen: {coins}";
        _cash.Text = $"Kasse des Händlers: {v.Money}";
        _confirm.Disabled = _buys.Count == 0 && _sells.Count == 0;
        _clear.Disabled = _confirm.Disabled;
    }

    private void Fill(VBoxContainer rows, bool buying, IReadOnlyList<OfferView> offers)
    {
        foreach (var child in rows.GetChildren())
        {
            rows.RemoveChild(child);
            child.QueueFree();
        }
        for (int i = 0; i < offers.Count; i++) rows.AddChild(Row(buying, i, offers[i]));
    }

    private Control Row(bool buying, int index, OfferView offer)
    {
        int inCart = (buying ? _buys : _sells).GetValueOrDefault(index);
        bool can = Most(buying, index) > 0;
        var row = new PanelContainer { CustomMinimumSize = new Vector2(RowWidth, 46) };
        row.AddThemeStyleboxOverride("panel", inCart > 0 ? UiTheme.SlotSelected : can ? UiTheme.Slot : UiTheme.SlotEmpty);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 6);
        row.AddChild(line);
        var icon = new TextureRect
        {
            CustomMinimumSize = new Vector2(34, 34), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        icon.ShowIcon(BlockMaterials.Icon(offer.Item));
        line.AddChild(icon);

        var texts = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        texts.AddThemeConstantOverride("separation", -2);
        line.AddChild(texts);
        texts.AddChild(Text(ItemRegistry.Exists(offer.Item) ? ItemRegistry.Get(offer.Item).Name : "?", 15, UiTheme.Light, clip: true));
        string info = buying ? $"{offer.Lot} Stück · noch {offer.Stock}-mal"
            : $"{offer.Lot} Stück · nimmt {offer.Stock}-mal · du hast {TradeRules.Goods(_client.Inventory, offer.Item, _client.NowMinutes)}";
        texts.AddChild(Text(info, 12, can ? UiTheme.Light : UiTheme.WarnLight, clip: true));

        var price = Text($"{offer.Price}", 18, UiTheme.Gold);
        price.HorizontalAlignment = HorizontalAlignment.Right;
        price.CustomMinimumSize = new Vector2(34, 0);
        line.AddChild(price);
        var coin = new TextureRect
        {
            CustomMinimumSize = new Vector2(22, 22), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        coin.ShowIcon(BlockMaterials.Icon(TradeIds.Coin));
        line.AddChild(coin);

        // Wie viele Posten im Korb liegen, mit Knöpfen zum Ändern (Umschalt: fünf)
        line.AddChild(Step("−", inCart > 0, () => Add(buying, index, KeyMap.ShiftDown ? -5 : -1)));
        var count = Text(inCart > 0 ? $"× {inCart}" : "", 17, UiTheme.Gold);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        count.CustomMinimumSize = new Vector2(34, 0);
        line.AddChild(count);
        line.AddChild(Step("+", can && inCart < Most(buying, index), () => Add(buying, index, KeyMap.ShiftDown ? 5 : 1)));
        return row;
    }

    private static Button Step(string text, bool enabled, Action act)
    {
        var button = new Button
        {
            Text = text, Disabled = !enabled, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(34, 30),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        button.Pressed += () => Callable.From(act).CallDeferred(); // erst nach der Eingabe neu bauen
        return button;
    }

    private static Label Text(string text, int size, Color color, bool clip = false)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, ClipText = clip };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        if (!clip) return label;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.Resized += () => // lange Namen stehen kleiner, erst danach mit drei Punkten
        {
            string shown = label.Atr(text);
            int fits = size;
            while (fits > SmallestText && label.GetThemeFont("font").GetStringSize(shown, HorizontalAlignment.Left, -1, fits).X > label.Size.X) fits--;
            if (label.GetThemeFontSize("font_size") != fits) label.AddThemeFontSizeOverride("font_size", fits);
        };
        return label;
    }

    private const int SmallestText = 11;

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public void Close() => _root.Visible = false;

    public override void _Process(double delta)
    {
        if (!IsOpen || _view is not { } v) return;
        // Wer weggeht (oder weggestoßen wird), steht nicht mehr am Tresen
        bool near = _client.Traders.Any(t => t.CellX == v.CellX && t.CellZ == v.CellZ && (t.Position - _player()).Length <= 9);
        if (!near) RequestClose();
        else if (Holdings() != _shown) Rebuild();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered) return;
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } || KeyMap.Pressed(GameAction.Inventory, e))
        {
            RequestClose();
            GetViewport().SetInputAsHandled();
        }
    }
}
