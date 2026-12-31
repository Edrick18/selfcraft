using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters für das denkende Lager: Hängen Fertiger am Lager, steht oben der Umschalter „Vorrätig / Herstellbar“. Unter
/// „Herstellbar“ zeigt das große Raster, was sie aus dem Vorrat machen können; rechts stehen Menge, Auftrag und die Auftragsliste. Dazu
/// das Fenster des Fertigers: Raster, Werkzeug, Ergebnis.
/// </summary>
public partial class InventoryScreen
{
    private const int OrderIcon = 34, AmountDigits = 5;

    private HBoxContainer _modeBox = null!;
    private Button _modeStock = null!, _modeCraft = null!;
    private bool _crafts; // „Herstellbar“ ist gewählt

    private VBoxContainer _orderSection = null!, _orderBox = null!, _orderList = null!;
    private Panel _orderSlot = null!;
    private TextureRect _orderIcon = null!;
    private Label _orderName = null!, _orderNote = null!;
    private LineEdit _amount = null!;
    private readonly List<Button> _amountButtons = new();
    private Button _orderButton = null!, _keepButton = null!;
    private ushort _craftItem;
    private string _craftShown = ""; // was das Raster „Herstellbar“ gerade zeigt: neu gebaut wird nur, wenn sich daran etwas ändert

    /// <summary>Alles, was ein Fertiger überhaupt herstellen kann (für die Suche).</summary>
    private static ushort[] AllCraftable => _allCraftable ??= [.. CraftBook.All.Concat(MachineBook.All).Select(r => r.Output).Distinct()];
    private static ushort[]? _allCraftable;

    private sealed class OrderRow
    {
        public required Control Root { get; init; }
        public required TextureRect Icon { get; init; }
        public required Label Name { get; init; }
        public required Label Amount { get; init; }
        public required FillBar Bar { get; init; }
        public required Label Info { get; init; }
        public required Button Drop { get; init; }
        public CraftOrderInfo Order { get; set; }
    }

    private readonly List<OrderRow> _orderRows = new();

    /// <summary>Für den Probelauf: steht das Fenster auf „Herstellbar“, und wie viele Aufträge zeigt es?</summary>
    public (bool Crafts, int Orders) CraftingForProbe => (_crafts, _orderRows.Count(r => r.Root.IsVisibleInTree()));

    /// <summary>Für den Probelauf: Suchtext des Lagers setzen.</summary>
    public void SearchTerminalForProbe(string text)
    {
        _terminalSearch.Text = text;
        RefreshTerminal();
        RefreshOrders();
    }

    // ---------------- Umschalter ----------------

    private void BuildModes(Control row)
    {
        _modeBox = new HBoxContainer { Visible = false };
        _modeBox.AddThemeConstantOverride("separation", 4);
        row.AddChild(_modeBox);
        _modeStock = SmallButton("Vorrätig", () => ShowCraftable(false));
        _modeCraft = SmallButton("Herstellbar", () => ShowCraftable(true));
        foreach (var b in new[] { _modeStock, _modeCraft })
        {
            b.ToggleMode = true;
            b.CustomMinimumSize = new Vector2(104, 30);
            _modeBox.AddChild(b);
        }
    }

    /// <summary>Umschalten; der Server rechnet die Liste nur, solange sie zu sehen ist.</summary>
    public void ShowCraftable(bool on)
    {
        if (_client.Terminal is null || on && _client.Crafting.Crafters == 0) on = false;
        if (on != _crafts)
        {
            _crafts = on;
            _viewItem = 0; // die Rezeptanzeige macht der Auftragsliste Platz und umgekehrt
            _client.Craft(CraftAction.Watch, count: on ? 1 : 0);
        }
        Refresh();
    }

    /// <summary>Nach jeder Nachricht zu Zellen, Fertigern und Aufträgen.</summary>
    public void RefreshCrafting()
    {
        if (!_root.Visible) return;
        if (_crafts && _client.Crafting.Crafters == 0) ShowCraftable(false);
        RefreshHeader();
        if (_crafts) RefreshTerminal();
        RefreshOrders();
    }

    /// <summary>Umschalter und rechte Spalte an das offene Fenster anpassen (vor dem Raster).</summary>
    private void PlaceForCrafting(bool terminal)
    {
        if (!terminal && _crafts) (_crafts, _craftItem) = (false, 0);
        bool crafters = terminal && _client.Crafting.Crafters > 0;
        _modeBox.Visible = crafters;
        _modeStock.SetPressedNoSignal(!_crafts);
        _modeCraft.SetPressedNoSignal(_crafts);
        _orderSection.Visible = _crafts;
        if (_crafts) _craftSection.Visible = false;
        else _craftShown = "";
    }

    // ---------------- Raster „Herstellbar“ ----------------

    /// <summary>
    /// Was die Fertiger jetzt herstellen können; mit einem Suchwort dahinter blass auch, was sie könnten, wenn alles da wäre (dafür nimmt
    /// das Lager ebenfalls Aufträge an und sagt, was fehlt).
    /// </summary>
    private void ShowCraftableGrid(int rows, IReadOnlyList<TerminalEntry> entries)
    {
        var stock = entries.GroupBy(e => e.ItemId).ToDictionary(g => g.Key, g => g.Sum(e => e.Count));
        string search = _terminalSearch.Text;
        bool Fits(ushort id) => ItemRegistry.Exists(id) && ItemCatalog.Matches(ItemRegistry.Get(id), search)
            && (_terminalTab == ItemCategory.All || ItemCategories.Of(id) == _terminalTab);
        var now = (_client.Craftable ?? []).ToHashSet();
        IEnumerable<ushort> list = (search.Length > 0 ? AllCraftable : now.AsEnumerable()).Where(Fits);
        var byName = StringComparer.CurrentCulture;
        list = _terminalSort switch
        {
            1 => list.OrderByDescending(id => stock.GetValueOrDefault(id)).ThenBy(id => Lang.Say(ItemRegistry.Get(id).Name), byName),
            2 => list.OrderBy(id => ItemCategories.Of(id)).ThenBy(id => Lang.Say(ItemRegistry.Get(id).Name), byName),
            _ => list.OrderBy(id => Lang.Say(ItemRegistry.Get(id).Name), byName),
        };
        var shown = list.OrderBy(id => now.Contains(id) ? 0 : 1).ToList();
        TerminalShown = shown.Count;

        string key = $"{rows}|" + string.Join(',', shown.Select(id => $"{id}:{stock.GetValueOrDefault(id)}:{now.Contains(id)}:{id == _craftItem}"));
        if (key != _craftShown)
        {
            _craftShown = key;
            foreach (var child in _terminalGrid.GetChildren()) { _terminalGrid.RemoveChild(child); child.QueueFree(); }
            foreach (ushort id in shown) _terminalGrid.AddChild(CraftableCell(id, stock.GetValueOrDefault(id), now.Contains(id)));
            FillTerminalGrid(rows, shown.Count);
        }
        for (int i = 0; i < shown.Count; i++) _terminalHover.Add((_terminalGrid.GetChild<Control>(i), new ItemStack(shown[i], 1)));
    }

    private Control CraftableCell(ushort id, long stock, bool now)
    {
        var cell = new Panel { CustomMinimumSize = new Vector2(TermCell, TermCell), MouseFilter = Control.MouseFilterEnum.Stop };
        var normal = id == _craftItem ? CellSelectedStyle : CellStyle;
        cell.AddThemeStyleboxOverride("panel", normal);
        cell.AddChild(ItemPicture(id, TermCell, now ? 1 : 0.4f));
        if (stock > 0)
        {
            var n = OutlinedLabel();
            n.Text = FormatCount(stock);
            n.HorizontalAlignment = HorizontalAlignment.Right;
            n.Position = new Vector2(0, TermCell - 23);
            n.Size = new Vector2(TermCell - 4, 22);
            cell.AddChild(n);
        }
        cell.MouseEntered += () => cell.AddThemeStyleboxOverride("panel", CellHoverStyle);
        cell.MouseExited += () => cell.AddThemeStyleboxOverride("panel", normal);
        cell.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } mb) return;
            cell.AcceptEvent();
            _terminalSearch.ReleaseFocus();
            if (!_client.Cursor.IsEmpty) _client.TerminalClick(0, 0, mb.ButtonIndex == MouseButton.Right ? 1 : 0); // einlagern wie überall im Lager
            else SelectCraft(id);
        };
        return cell;
    }

    private static TextureRect ItemPicture(ushort id, int size, float alpha = 1) => new()
    {
        Texture = BlockMaterials.Icon(id),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = BlockMaterials.IconFilter(BlockMaterials.Icon(id)),
        Position = new Vector2(size / 7, size / 7),
        Size = new Vector2(size - 2 * (size / 7), size - 2 * (size / 7)),
        Modulate = new Color(1, 1, 1, alpha),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    // ---------------- Menge und Auftrag ----------------

    private void BuildOrderSection(Control parent)
    {
        _orderSection = new VBoxContainer { Visible = false };
        _orderSection.AddThemeConstantOverride("separation", 8);
        parent.AddChild(_orderSection);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        _orderSection.AddChild(head);
        _orderSlot = new Panel { CustomMinimumSize = new Vector2(SlotSize, SlotSize), MouseFilter = Control.MouseFilterEnum.Stop };
        _orderSlot.AddThemeStyleboxOverride("panel", CellStyle);
        _orderIcon = ItemPicture(0, SlotSize);
        _orderSlot.AddChild(_orderIcon);
        head.AddChild(_orderSlot);
        var names = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        names.AddThemeConstantOverride("separation", 0);
        head.AddChild(names);
        _orderName = Heading("");
        _orderName.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        names.AddChild(_orderName);
        _orderNote = SmallNote("");
        _orderNote.AutowrapMode = TextServer.AutowrapMode.Off;
        names.AddChild(_orderNote);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 4);
        _orderSection.AddChild(line);
        void Step(string text, int width, Action pressed)
        {
            var b = SmallButton(text, pressed);
            b.CustomMinimumSize = new Vector2(width, 34);
            _amountButtons.Add(b);
            line.AddChild(b);
        }
        Step("−", 34, () => SetAmount(Amount - 1));
        _amount = new LineEdit
        {
            Text = "1", MaxLength = AmountDigits, Alignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(76, 34),
            ContextMenuEnabled = false, SelectAllOnFocus = true,
        };
        _amount.TextChanged += text =>
        {
            // nur Ziffern
            string digits = new([.. text.Where(char.IsAsciiDigit)]);
            if (digits == text) return;
            int at = _amount.CaretColumn - (text.Length - digits.Length);
            _amount.Text = digits;
            _amount.CaretColumn = Math.Max(0, at);
        };
        _amount.TextSubmitted += _ => SendOrder(CraftAction.Order);
        line.AddChild(_amount);
        Step("+", 34, () => SetAmount(Amount + 1));
        foreach (int amount in new[] { 1, 8, 64 }) Step(amount.ToString(), 44, () => SetAmount(amount));

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        _orderSection.AddChild(buttons);
        _orderButton = SmallButton("Herstellen", () => SendOrder(CraftAction.Order));
        _keepButton = SmallButton("Vorrat halten", () => SendOrder(CraftAction.Keep));
        foreach (var b in new[] { _orderButton, _keepButton })
        {
            b.CustomMinimumSize = new Vector2(0, 36);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            buttons.AddChild(b);
        }
    }

    /// <summary>Die Liste steht dort, wo sonst die Rezeptanzeige steht, und nimmt sich deren Höhe.</summary>
    private void BuildOrderList(Control parent)
    {
        _orderBox = new VBoxContainer { Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _orderBox.AddThemeConstantOverride("separation", 6);
        parent.AddChild(_orderBox);
        _orderBox.AddChild(Heading("Aufträge"));
        var pit = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(6));
        _orderBox.AddChild(pit);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(400, 150), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        pit.AddChild(scroll);
        _orderList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _orderList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_orderList);
    }

    private int Amount => int.TryParse(_amount.Text, out int n) ? Math.Clamp(n, 0, Cells.MaxAmount) : 0;

    private void SetAmount(int n) => _amount.Text = Math.Clamp(n, 1, Cells.MaxAmount).ToString();

    /// <summary>Dieses Ding soll hergestellt werden: Wie viele gehen, fragt das Fenster den Server.</summary>
    public void SelectCraft(ushort id, int amount = 0)
    {
        _craftItem = id;
        _viewItem = 0;
        var kept = _client.Crafting.Orders.FirstOrDefault(o => o.Keep && o.Item == id);
        SetAmount(amount > 0 ? amount : kept.Id != 0 ? kept.Wanted : 1);
        _client.Craft(CraftAction.Ask, id);
        Refresh();
    }

    /// <summary>Den Auftrag oder Vorrat mit der eingetragenen Menge abschicken.</summary>
    public void SendOrder(CraftAction action)
    {
        _amount.ReleaseFocus();
        if (_craftItem == 0 || Amount == 0) return;
        _client.Craft(action, _craftItem, Amount);
    }

    // ---------------- Auftragsliste ----------------

    private void RefreshOrders()
    {
        if (!_crafts) return;
        var state = _client.Crafting;
        bool known = _craftItem != 0 && ItemRegistry.Exists(_craftItem);
        _orderIcon.ShowIcon(known ? BlockMaterials.Icon(_craftItem) : null);
        _orderName.Text = known ? ItemRegistry.Get(_craftItem).Name : "";
        long stock = _client.Terminal?.Entries.Where(e => e.ItemId == _craftItem).Sum(e => e.Count) ?? 0;
        _orderNote.Text = !known ? "" : $"Vorrätig {stock} · Herstellbar {(state.Asked == _craftItem ? state.Most.ToString() : "…")}";
        foreach (var b in _amountButtons.Append(_orderButton).Append(_keepButton)) b.Disabled = !known;
        _amount.Editable = known;
        if (known) _terminalHover.Add((_orderSlot, new ItemStack(_craftItem, 1)));

        while (_orderRows.Count < state.Orders.Length) _orderRows.Add(MakeOrderRow());
        for (int i = 0; i < _orderRows.Count; i++)
        {
            var row = _orderRows[i];
            row.Root.Visible = i < state.Orders.Length;
            if (row.Root.Visible) ShowOrder(row, state.Orders[i]);
        }
    }

    private OrderRow MakeOrderRow()
    {
        var root = new HBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        _orderList.AddChild(root);
        var slot = new Panel { CustomMinimumSize = new Vector2(OrderIcon, OrderIcon), MouseFilter = Control.MouseFilterEnum.Stop, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        slot.AddThemeStyleboxOverride("panel", CellStyle);
        var icon = ItemPicture(0, OrderIcon);
        slot.AddChild(icon);
        root.AddChild(slot);
        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        text.AddThemeConstantOverride("separation", 1);
        root.AddChild(text);
        var top = new HBoxContainer();
        text.AddChild(top);
        Label Line(Control parent, int size, Color color)
        {
            var l = new Label { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", color);
            parent.AddChild(l);
            return l;
        }
        var name = Line(top, 15, UiTheme.Light);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var amount = Line(top, 14, UiTheme.LightSoft);
        amount.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        var bar = new FillBar(0, 10);
        text.AddChild(bar);
        var info = Line(text, 13, UiTheme.WarnLight);
        info.MouseFilter = Control.MouseFilterEnum.Stop;
        var drop = SmallButton("✕", () => { });
        drop.CustomMinimumSize = new Vector2(32, 32);
        drop.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        drop.ActionMode = BaseButton.ActionModeEnum.Press; // die Zeile kann bis zum Loslassen schon einem anderen Auftrag gehören
        root.AddChild(drop);
        root.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0) }); // Platz für den Rollbalken

        var row = new OrderRow { Root = root, Icon = icon, Name = name, Amount = amount, Bar = bar, Info = info, Drop = drop };
        drop.Pressed += () => _client.Craft(CraftAction.Cancel, order: row.Order.Id);
        slot.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) return;
            slot.AcceptEvent();
            SelectCraft(row.Order.Item, row.Order.Keep ? row.Order.Wanted : 0);
        };
        _hoverOrders.Add((slot, row));
        return row;
    }

    private readonly List<(Control Slot, OrderRow Row)> _hoverOrders = new();

    private void ShowOrder(OrderRow row, CraftOrderInfo o)
    {
        row.Order = o;
        row.Icon.ShowIcon(BlockMaterials.Icon(o.Item));
        row.Name.Text = ItemRegistry.Get(o.Item).Name;
        row.Amount.Text = o.Keep ? $"{o.Have}, mindestens {o.Wanted}" : $"{Math.Min(o.Have, o.Wanted)} von {o.Wanted}";
        row.Bar.Set(Math.Clamp(o.Have / (float)Math.Max(1, o.Wanted), 0, 1), "", UiTheme.Ochre);
        row.Info.Text = row.Info.TooltipText = o.Info;
        row.Info.Visible = o.Info.Length > 0;
        row.Drop.TooltipText = o.Keep ? "Vorrat aufheben" : "Auftrag abbrechen";
        _terminalHover.Add((_hoverOrders.First(h => h.Row == row).Slot, new ItemStack(o.Item, 1)));
    }

    // ---------------- Fenster des Fertigers ----------------

    private HBoxContainer _crafterBox = null!, _crafterTool = null!;
    private GridContainer _crafterGrid = null!;
    private PaintedArrow _crafterArrow = null!;
    private Panel _crafterOut = null!;
    private TextureRect _crafterMade = null!;
    private ushort _crafterItem;

    private void BuildCrafter(Control parent)
    {
        _crafterBox = new HBoxContainer { Visible = false, Alignment = BoxContainer.AlignmentMode.Center };
        _crafterBox.AddThemeConstantOverride("separation", 18);
        parent.AddChild(_crafterBox);
        _crafterGrid = new GridContainer { Columns = 3 };
        _crafterGrid.AddThemeConstantOverride("h_separation", 4);
        _crafterGrid.AddThemeConstantOverride("v_separation", 4);
        _crafterBox.AddChild(_crafterGrid);
        _crafterTool = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _crafterBox.AddChild(_crafterTool);
        _crafterArrow = new PaintedArrow { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _crafterBox.AddChild(_crafterArrow);
        int size = SlotSize + 12;
        _crafterOut = new Panel { CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Stop };
        _crafterOut.AddThemeStyleboxOverride("panel", UiTheme.SlotEmpty);
        _crafterMade = ItemPicture(0, size);
        _crafterOut.AddChild(_crafterMade);
        _crafterBox.AddChild(_crafterOut);
    }

    private IEnumerable<Control> CrafterHosts() => [_crafterGrid, _crafterTool];

    private Control CrafterHost(int slot) => slot < Cells.CrafterToolSlot ? _crafterGrid : _crafterTool;

    /// <summary>Was er gerade herstellt, steht in der Meldung zu seiner Werkplatte.</summary>
    private void RefreshCrafter(ContainerMsg? c)
    {
        _crafterBox.Visible = c?.Kind == ContainerKind.Crafter;
        if (c?.Kind != ContainerKind.Crafter) return;
        _crafterItem = _client.Displays.TryGetValue(c.Pos, out var shown) && shown.Length == Cells.CrafterSlots ? shown[Cells.CrafterToolSlot].Id : (ushort)0;
        _crafterMade.ShowIcon(_crafterItem == 0 ? null : BlockMaterials.Icon(_crafterItem));
        _crafterArrow.Set(_crafterItem == 0 ? 0 : (float)c.Progress);
    }
}
