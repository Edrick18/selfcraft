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
/// Teil des Inventarfensters für Meilenstein 4: das Lagerbrett (alle verbundenen Truhen in einem großen Raster, mit Suche und
/// Sortierung; ab dem Lagerbuch Reiter, Anheften und einstellbare Größe), Einstellungen in Blöcken (Amboss, Truhen-Regeln,
/// Ausgabetruhe) und die Rüstungsfelder.
/// </summary>
public partial class InventoryScreen
{
    private const int TermCell = 52, TermColumns = 12, TermGap = 3;

    private VBoxContainer _terminalSection = null!;
    private string _terminalName = "";
    private bool _terminalLayout;
    private LineEdit _terminalSearch = null!;
    private HBoxContainer _terminalSortRow = null!, _terminalTabs = null!;
    private ScrollContainer _terminalScroll = null!;
    private GridContainer _terminalGrid = null!;
    private readonly List<Button> _sortButtons = new(), _tabButtons = new();
    private Button _sortCategory = null!, _sortRecent = null!, _smaller = null!, _bigger = null!;
    private int _terminalSort; // 0 Name, 1 Menge, 2 Sorte, 3 zuletzt eingelagert
    private ItemCategory _terminalTab = ItemCategory.All;
    private int _terminalRows; // 0 = so viele, wie in die Höhe passen
    private readonly List<(Control Control, ItemStack Stack)> _terminalHover = new();

    private Label _containerInfo = null!;
    private HFlowContainer _settingsBox = null!;
    private string _settingsKey = "";

    private readonly List<SlotView> _armor = new();

    /// <summary>Für den Probelauf: wie viele Sorten das Lagerbrett gerade zeigt.</summary>
    public int TerminalShown { get; private set; }

    private static readonly StyleBox PinnedStyle = UiTheme.SlotPinned;

    // ---------------- Lagerbrett ----------------

    private void BuildTerminalSection(Control parent)
    {
        _terminalSection = new VBoxContainer { Visible = false };
        _terminalSection.AddThemeConstantOverride("separation", 8);
        parent.AddChild(_terminalSection);

        // Suchen, sortieren und die Größe des Rasters in einer Leiste
        _terminalSortRow = new HBoxContainer();
        _terminalSortRow.AddThemeConstantOverride("separation", 4);
        _terminalSection.AddChild(_terminalSortRow);
        _terminalSearch = new LineEdit
        {
            PlaceholderText = "Im Lager suchen …", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(180, 34),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _terminalSearch.TextChanged += _ => RefreshTerminal();
        _terminalSearch.TextSubmitted += _ => _terminalSearch.ReleaseFocus();
        _terminalSortRow.AddChild(_terminalSearch);
        _terminalSortRow.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        var sortLabel = new Label { Text = "Sortieren:", VerticalAlignment = VerticalAlignment.Center };
        _terminalSortRow.AddChild(sortLabel);
        string[] sorts = ["Name", "Menge", "Sorte", "Zuletzt"];
        for (int i = 0; i < sorts.Length; i++)
        {
            int mode = i;
            var b = SmallButton(sorts[i], () => { _terminalSort = mode; RefreshTerminal(); });
            b.ToggleMode = true;
            _sortButtons.Add(b);
            _terminalSortRow.AddChild(b);
        }
        _sortCategory = _sortButtons[2];
        _sortRecent = _sortButtons[3];
        _terminalSortRow.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        _smaller = SmallButton("−", () => { _terminalRows = Math.Max(2, TerminalRows() - 1); RefreshTerminal(); });
        _smaller.TooltipText = "Raster kleiner";
        _bigger = SmallButton("+", () => { _terminalRows = Math.Min(9, TerminalRows() + 1); RefreshTerminal(); });
        _bigger.TooltipText = "Raster größer";
        foreach (var b in new[] { _smaller, _bigger }) b.CustomMinimumSize = new Vector2(34, 32);
        _terminalSortRow.AddChild(_smaller);
        _terminalSortRow.AddChild(_bigger);

        _terminalTabs = new HBoxContainer();
        _terminalTabs.AddThemeConstantOverride("separation", 4);
        _terminalSection.AddChild(_terminalTabs);
        foreach (var cat in ItemCategories.Tabs)
        {
            var c = cat;
            var b = Speech.Sense(SmallButton(ItemCategories.ShortName(cat), () => { _terminalTab = c; RefreshTerminal(); }), "Regel");
            b.ToggleMode = true;
            b.TooltipText = ItemCategories.Name(cat);
            b.ShowIcon(BlockMaterials.Icon(TabPicture(cat)));
            b.AddThemeConstantOverride("icon_max_width", 22);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.CustomMinimumSize = new Vector2(0, 36);
            _tabButtons.Add(b);
            _terminalTabs.AddChild(b);
        }

        var pit = new PanelContainer();
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(6));
        _terminalSection.AddChild(pit);
        _terminalScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowAlways,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        pit.AddChild(_terminalScroll);
        var bg = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        bg.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _terminalScroll.AddChild(bg);
        _terminalGrid = new GridContainer { Columns = TermColumns };
        _terminalGrid.AddThemeConstantOverride("h_separation", TermGap);
        _terminalGrid.AddThemeConstantOverride("v_separation", TermGap);
        bg.AddChild(_terminalGrid);
        // Klick auf eine leere Stelle mit etwas am Mauszeiger: einlagern
        bg.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mb || _client.Cursor.IsEmpty) return;
            if (mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            _client.TerminalClick(0, 0, mb.ButtonIndex == MouseButton.Right ? 1 : 0);
            bg.AcceptEvent();
        };
    }

    /// <summary>Der Knopf neben dem Rucksack, nur am Lager.</summary>
    private void BuildStoreAll(Control parent)
    {
        var storeAll = SmallButton("Taschen\neinlagern", () => _client.TerminalStoreAll());
        storeAll.CustomMinimumSize = new Vector2(120, 64);
        storeAll.ShowIcon(BlockMaterials.Icon(BlockIds.Chest));
        storeAll.AddThemeConstantOverride("icon_max_width", 32);
        parent.AddChild(storeAll);
    }

    /// <summary>Das Bild auf einem Reiter.</summary>
    private static ushort TabPicture(ItemCategory cat) => cat switch
    {
        ItemCategory.Raw => ItemIds.IronOreChunk,
        ItemCategory.Food => ItemIds.Bread,
        ItemCategory.Building => BlockIds.Planks,
        ItemCategory.Gear => ItemIds.FlintAxe,
        ItemCategory.Farming => ItemIds.FlaxSeeds,
        _ => BlockIds.Chest,
    };

    private int TerminalRows() => _terminalRows > 0 ? _terminalRows
        : Math.Clamp(((int)_root.GetViewportRect().Size.Y - 24 - 420) / (TermCell + TermGap), 4, 8);

    /// <summary>Am Lager steht das Raster links oben; das Herstellraster rückt dafür in die rechte Spalte.</summary>
    private void PlaceForTerminal(bool terminal)
    {
        if (terminal == _terminalLayout) return;
        _terminalLayout = terminal;
        _craftSection.GetParent().RemoveChild(_craftSection);
        if (terminal) _sideTop.AddChild(_craftSection);
        else
        {
            _leftColumn.AddChild(_craftSection);
            _leftColumn.MoveChild(_craftSection, _terminalSection.GetIndex() + 1);
        }
        _packSide.Visible = _hotbarGap.Visible = terminal;
        _hotbarHeading.Visible = !terminal;
        PlaceBagSlots(terminal); // InventoryScreen.Bags.cs
    }

    /// <summary>Der Block des offenen Bretts, wenn es ein Funkbrett ist (es kann dasselbe wie das Lagerhaus, sucht aber ohne Leitung).</summary>
    private ushort? RadioBoard => _client.Terminal is { } t && _client.World.GetBlock(t.Pos) is var id && Electrics.PartOf(id) == ElectricPart.RadioBoard ? id : null;

    private void RefreshTerminal()
    {
        var t = _client.Terminal;
        _terminalSection.Visible = t is not null;
        PlaceForTerminal(t is not null);
        PlaceForCrafting(t is not null); // InventoryScreen.Crafting.cs
        _terminalHover.Clear();
        if (t is null) return;
        bool book = t.Tier >= 2;
        _terminalName = RadioBoard is not null ? "Funkbrett" : t.Tier switch { >= 4 => "Lagerhaus", 3 => "Lagerkontor", 2 => "Lagerbuch", _ => "Lagerbrett" };
        _sortCategory.Visible = _sortRecent.Visible = _smaller.Visible = _bigger.Visible = book;
        _terminalTabs.Visible = book;
        if (!book)
        {
            if (_terminalSort > 1) _terminalSort = 0;
            _terminalTab = ItemCategory.All;
            _terminalRows = 0;
        }
        for (int i = 0; i < _sortButtons.Count; i++) _sortButtons[i].SetPressedNoSignal(i == _terminalSort);
        for (int i = 0; i < _tabButtons.Count; i++) _tabButtons[i].SetPressedNoSignal(ItemCategories.Tabs[i] == _terminalTab);
        int rows = TerminalRows();
        // rechts Platz für den Rollbalken
        _terminalScroll.CustomMinimumSize = new Vector2(TermColumns * (TermCell + TermGap) + 12, rows * (TermCell + TermGap) - TermGap);

        if (_crafts)
        {
            _sortRecent.Visible = false;
            ShowCraftableGrid(rows, t.Entries);
            return;
        }
        var pinned = book ? new HashSet<ushort>(t.Pinned) : new HashSet<ushort>();
        string search = _terminalSearch.Text;
        IEnumerable<TerminalEntry> list = t.Entries.Where(e => ItemRegistry.Exists(e.ItemId)
            && ItemCatalog.Matches(ItemRegistry.Get(e.ItemId), search)
            && (_terminalTab == ItemCategory.All || ItemCategories.Of(e.ItemId) == _terminalTab));
        list = _terminalSort switch
        {
            1 => list.OrderByDescending(e => e.Count),
            2 => list.OrderBy(e => ItemCategories.Of(e.ItemId)).ThenBy(e => Lang.Say(ItemRegistry.Get(e.ItemId).Name)),
            3 => list.OrderByDescending(e => e.LastStored),
            _ => list.OrderBy(e => Lang.Say(ItemRegistry.Get(e.ItemId).Name), StringComparer.CurrentCulture),
        };
        var shown = list.OrderBy(e => pinned.Contains(e.ItemId) ? 0 : 1).ToList(); // stabil: Angeheftetes zuerst
        TerminalShown = shown.Count;

        foreach (var child in _terminalGrid.GetChildren()) { _terminalGrid.RemoveChild(child); child.QueueFree(); }
        foreach (var e in shown) _terminalGrid.AddChild(TerminalCell(e, pinned.Contains(e.ItemId)));
        FillTerminalGrid(rows, shown.Count);
    }

    /// <summary>Leere Fächer bis zur vollen Fläche; Klicks gehen durch sie auf den Grund (einlagern).</summary>
    private void FillTerminalGrid(int rows, int shown)
    {
        for (int i = shown; i < Math.Max(rows, (shown + TermColumns - 1) / TermColumns) * TermColumns; i++)
        {
            var empty = new Panel { CustomMinimumSize = new Vector2(TermCell, TermCell), MouseFilter = Control.MouseFilterEnum.Ignore };
            empty.AddThemeStyleboxOverride("panel", UiTheme.SlotEmpty);
            _terminalGrid.AddChild(empty);
        }
    }

    private Control TerminalCell(TerminalEntry e, bool pinned)
    {
        var cell = new Panel { CustomMinimumSize = new Vector2(TermCell, TermCell), MouseFilter = Control.MouseFilterEnum.Stop };
        var normal = pinned ? PinnedStyle : CellStyle;
        cell.AddThemeStyleboxOverride("panel", normal);
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(8, 7),
            Size = new Vector2(TermCell - 16, TermCell - 16),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var shown = new ItemStack(e.ItemId, 1, e.Data, e.Extra);
        icon.ShowIcon(ArmorUi.Icon(shown, _client.Builds));
        icon.Modulate = ArmorUi.Tint(shown);
        cell.AddChild(icon);
        var n = OutlinedLabel();
        n.Text = FormatCount(e.Count);
        n.HorizontalAlignment = HorizontalAlignment.Right;
        n.Position = new Vector2(0, TermCell - 23);
        n.Size = new Vector2(TermCell - 4, 22);
        cell.AddChild(n);
        if (ArmorUi.Left(shown) is { } left)
        {
            n.Position -= new Vector2(0, 8); // die Zahl steht über dem Balken
            var wear = new WearBar(TermCell);
            wear.Set(left);
            cell.AddChild(wear);
        }
        cell.MouseEntered += () => cell.AddThemeStyleboxOverride("panel", CellHoverStyle);
        cell.MouseExited += () => cell.AddThemeStyleboxOverride("panel", normal);
        cell.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true } mb) return;
            if (mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            cell.AcceptEvent();
            _terminalSearch.ReleaseFocus();
            if (mb.ButtonIndex == MouseButton.Left && mb.CtrlPressed && _client.Terminal is { Tier: >= 2 })
            {
                _client.TerminalPin(e.ItemId);
                return;
            }
            if (!_client.Cursor.IsEmpty) _client.TerminalClick(0, 0, mb.ButtonIndex == MouseButton.Right ? 1 : 0);
            else _client.TerminalClick(e.ItemId, e.Data, mb.ButtonIndex == MouseButton.Right ? 1 : mb.ShiftPressed ? 2 : 0, e.Extra);
        };
        _terminalHover.Add((cell, new ItemStack(e.ItemId, 1, e.Data, e.Extra)));
        return cell;
    }

    private static string FormatCount(long n) => n switch
    {
        < 1000 => n.ToString(),
        < 10_000 => $"{n / 1000.0:0.#}k",
        < 1_000_000 => $"{n / 1000}k",
        _ => $"{n / 1_000_000.0:0.#}M",
    };

    /// <summary>Was das Lager hat, zählt für die Rezeptanzeige mit (am Lagerbrett holt „Ins Raster legen“ es von dort).</summary>
    private void AddTerminalStock(Inventory have)
    {
        if (_client.Terminal is not { } t) return;
        foreach (var e in t.Entries)
            have.Add(new ItemStack(e.ItemId, (int)Math.Min(e.Count, ItemRegistry.MaxStack(e.ItemId) * 4), e.Data, e.Extra));
    }

    // ---------------- Einstellungen in Blöcken ----------------

    private void BuildContainerExtras(Control parent)
    {
        _containerInfo = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(9 * (SlotSize + 4), 0) };
        _containerInfo.AddThemeFontSizeOverride("font_size", 15);
        _containerInfo.AddThemeColorOverride("font_color", UiTheme.Gold);
        parent.AddChild(_containerInfo);
        _settingsBox = new HFlowContainer { CustomMinimumSize = new Vector2(9 * (SlotSize + 4), 0) };
        _settingsBox.AddThemeConstantOverride("h_separation", 4);
        _settingsBox.AddThemeConstantOverride("v_separation", 4);
        parent.AddChild(_settingsBox);
    }

    private void RefreshContainerExtras(ContainerMsg? c)
    {
        _containerInfo.Visible = c is { Info.Length: > 0 };
        _containerInfo.Text = c?.Info ?? "";
        string key = c is null ? "" : $"{c.Kind}:{c.Setting}:{c.Setting2}";
        if (key == _settingsKey) return;
        _settingsKey = key;
        foreach (var child in _settingsBox.GetChildren()) { _settingsBox.RemoveChild(child); child.QueueFree(); }
        _settingsBox.Visible = false;
        if (c is null) return;
        switch (c.Kind)
        {
            case ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.Cupboard:
            {
                _settingsBox.AddChild(SmallNote("Regel:"));
                foreach (var cat in ItemCategories.Tabs.Append(ItemCategory.Single))
                {
                    int value = (int)cat;
                    var b = SmallButton(cat == ItemCategory.Single ? "Nur Sorte am Mauszeiger" : ItemCategories.ShortName(cat),
                        () => _client.ContainerSetting(SettingKey.ChestRule, value));
                    Speech.Sense(b, "Regel").ToggleMode = true;
                    b.SetPressedNoSignal(c.Setting == value);
                    if (cat != ItemCategory.Single) b.TooltipText = ItemCategories.Name(cat);
                    _settingsBox.AddChild(b);
                }
                break;
            }
            case ContainerKind.OutputChest or ContainerKind.StoragePort or ContainerKind.StorageAlarm:
            {
                _settingsBox.AddChild(SmallButton("Sorte vom Mauszeiger", () => _client.ContainerSetting(SettingKey.OutputItem, 0)));
                if (c.Kind != ContainerKind.OutputChest)
                    _settingsBox.AddChild(SmallNote(c.Kind == ContainerKind.StoragePort ? "Vorrat:" : "Grenze:"));
                foreach (int step in new[] { -64, -8, -1, 1, 8, 64 })
                {
                    int s = step;
                    _settingsBox.AddChild(SmallButton(step > 0 ? $"+{step}" : step.ToString(), () => _client.ContainerSetting(SettingKey.OutputAmount, s)));
                }
                break;
            }
            case ContainerKind.Finery:
            {
                // Hochofen-Weg B, Teil 3: Ziel des Frischherds
                foreach (var (value, name) in new[] { (0, "Ziel: Schmiedeeisen"), (1, "Ziel: Stahl") })
                {
                    int v = value;
                    var b = SmallButton(name, () => _client.ContainerSetting(SettingKey.FineryTarget, v));
                    b.ToggleMode = true;
                    b.SetPressedNoSignal(c.Setting == value);
                    _settingsBox.AddChild(b);
                }
                break;
            }
            case ContainerKind.Grabber:
            {
                _settingsBox.AddChild(SmallButton("Nur Sorte vom Mauszeiger", () => _client.ContainerSetting(SettingKey.OutputItem, 0)));
                break;
            }
            case ContainerKind.Climate:
            {
                // Klimagerät: Wunschtemperatur in Schritten, dazwischen steht sie groß
                foreach (int step in new[] { -5, -1, 0, 1, 5 })
                {
                    int s = step;
                    if (s == 0)
                    {
                        var wish = SmallNote($"{c.Setting} °C".Replace('-', '−'));
                        wish.AddThemeFontSizeOverride("font_size", 22);
                        wish.AddThemeColorOverride("font_color", UiTheme.Light);
                        wish.CustomMinimumSize = new Vector2(84, 0);
                        wish.HorizontalAlignment = HorizontalAlignment.Center;
                        _settingsBox.AddChild(wish);
                        continue;
                    }
                    var b = SmallButton(s > 0 ? $"+{s}" : $"−{-s}", () => _client.ContainerSetting(SettingKey.ClimateTarget, (_client.Container?.Setting ?? 0) + s));
                    b.CustomMinimumSize = new Vector2(44, 32);
                    b.Disabled = s < 0 ? c.Setting <= Estate.MinTarget : c.Setting >= Estate.MaxTarget;
                    _settingsBox.AddChild(b);
                }
                break;
            }
        }
        _settingsBox.Visible = _settingsBox.GetChildCount() > 0;
    }

    private static Label SmallNote(string text)
    {
        var l = new Label { Text = text, AutowrapMode = text.Contains(' ') ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off, VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        return l;
    }

    private static Button SmallButton(string text, Action pressed)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += pressed;
        return b;
    }

    // ---------------- Rüstung ----------------

    // Vintage-Treue 8, Teil 5: Rüstung (Kopf, Körper, Beine) samt Nebenhand und daneben oder darunter die Kleidung (Kopf, Oberkörper,
    // Beine, Füße). Die Felder werden einmal gebaut und je nach Fenster quer oder hochkant eingehängt.
    private readonly List<Control> _armorCells = new();
    private Control _handCell = null!;
    private VBoxContainer _gear = null!, _gearColumn = null!, _gearBelow = null!;
    private bool? _gearTall;

    private void BuildGear()
    {
        Control Cell(string caption, Func<Control, SlotView> slot, out SlotView view)
        {
            var cell = new VBoxContainer();
            cell.AddThemeConstantOverride("separation", 0);
            view = slot(cell);
            var l = new Label { Text = caption, HorizontalAlignment = HorizontalAlignment.Center };
            l.AddThemeFontSizeOverride("font_size", 12);
            cell.AddChild(l);
            return cell;
        }
        for (int i = 0; i < ArmorRules.Slots; i++)
        {
            int index = i;
            _armorCells.Add(Cell(ArmorRules.SlotName(i), parent => MakeSlot(parent, SlotArea.Armor, index), out var view));
            _armor.Add(view);
        }
        // Amboss-Umbau, Teil B: Nebenhand (Zange …), Taste X tauscht sie mit dem gewählten Feld der Schnellleiste
        _handCell = Cell("Nebenhand", parent => MakeSlot(parent, SlotArea.OffHand, 0), out _offHand);
        _armorLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
        _armorLabel.AddThemeFontSizeOverride("font_size", 14);
        _gear = new VBoxContainer();
        _gear.AddThemeConstantOverride("separation", 8);
        // die eigene Figur mit dem, was sie trägt; mit gehaltener Maustaste drehbar
        _figure = new FigureView(GameSettings.Look) { CustomMinimumSize = new Vector2(150, 300), MouseFilter = Control.MouseFilterEnum.Stop };
        _figure.GuiInput += e =>
        {
            if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0) _figure.Turn(m.Relative.X * 0.012f);
        };
        // gleich einhängen, nicht erst beim ersten Öffnen: Knoten ohne Eltern gibt beim Verlassen der Welt niemand frei, und an ihnen hinge die ganze Welt
        _gearColumn.AddChild(_gear);
        ArrangeGear(tall: true);
    }

    private FigureView _figure = null!;

    /// <summary>Für den Probelauf: die Figur im Inventar, null wenn gerade keine zu sehen ist.</summary>
    public FigureView? Figure => _figure.IsVisibleInTree() ? _figure : null;

    /// <summary>
    /// Die rechte Spalte steht nur, wenn dort etwas zu sehen ist (Rezeptanzeige, am Lager das Herstellraster). Die Ausrüstung steht
    /// hochkant neben dem Rucksack, am Lager quer unter der rechten Spalte, damit das Fenster nicht breiter wird als nötig.
    /// </summary>
    private void ArrangeSides()
    {
        bool terminal = _terminalLayout;
        _recipeColumn.Visible = terminal || _viewPanel.Visible;
        _gearColumn.Visible = !terminal && !ControlOpen;
        _orderBox.Visible = _crafts && !_viewPanel.Visible;
        var host = terminal ? _gearBelow : _gearColumn;
        if (_gear.GetParent() != host)
        {
            _gear.GetParent()?.RemoveChild(_gear);
            host.AddChild(_gear);
        }
        ArrangeGear(tall: !terminal);
    }

    private void ArrangeGear(bool tall)
    {
        if (_gearTall == tall) return;
        _gearTall = tall;
        foreach (var kept in _armorCells.Append(_handCell).Append(_armorLabel).Append(_figure)) kept.GetParent()?.RemoveChild(kept);
        foreach (var child in _gear.GetChildren()) { _gear.RemoveChild(child); child.QueueFree(); }
        var armor = _armorCells.Take(ArmorRules.ArmorSlots);
        // die Stirnlampe über Mütze und Kleidung, wie an der Figur
        const int lamp = Selfcraft.Core.World.Outfit.HeadlampSlot;
        var clothing = _armorCells.Skip(lamp).Concat(_armorCells.Take(lamp).Skip(ArmorRules.ClothingFirst));

        BoxContainer Line(Control parent, bool vertical, string heading)
        {
            BoxContainer line = vertical ? new VBoxContainer() : new HBoxContainer();
            line.AddThemeConstantOverride("separation", 4);
            parent.AddChild(line);
            var title = Heading(heading);
            if (vertical)
            {
                title.HorizontalAlignment = HorizontalAlignment.Center;
                title.AddThemeFontSizeOverride("font_size", 15);
            }
            else title.CustomMinimumSize = new Vector2(92, 0);
            line.AddChild(title);
            return line;
        }

        if (tall)
        {
            var sides = new HBoxContainer();
            sides.AddThemeConstantOverride("separation", 8);
            _gear.AddChild(sides);
            var worn = Line(sides, true, "Rüstung");
            foreach (var cell in armor.Append(_handCell)) worn.AddChild(cell);
            sides.AddChild(_figure);
            var under = Line(sides, true, "Kleidung");
            foreach (var cell in clothing) under.AddChild(cell);
            _armorLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _gear.AddChild(_armorLabel);
        }
        else
        {
            var row = Line(_gear, false, "Rüstung");
            foreach (var cell in armor) row.AddChild(cell);
            row.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
            row.AddChild(_handCell);
            row.AddChild(new Control { CustomMinimumSize = new Vector2(6, 0) });
            _armorLabel.HorizontalAlignment = HorizontalAlignment.Left;
            row.AddChild(_armorLabel);
            var second = Line(_gear, false, "Kleidung");
            foreach (var cell in clothing) second.AddChild(cell);
            // am Lager bleibt für die Figur kein Platz; sie hängt unsichtbar mit drin, damit sie mit dem Fenster freigegeben wird
            _figure.Visible = false;
            _gear.AddChild(_figure);
        }
    }

    private Label _armorLabel = null!;
    private SlotView _offHand = null!;

    private void RefreshArmor()
    {
        for (int i = 0; i < _armor.Count; i++) Show(_armor[i], _client.Armor[i]);
        // nur im reinen Inventar: an Werkstätten und Kisten bliebe sonst das Fenster unnötig breit, am Lager unnötig hoch
        _figure.Visible = _client.Container is null && !_terminalLayout;
        _figure.Wear([.. _client.Armor.Select(Selfcraft.Core.World.Outfit.WornId)], ArmorRules.Parts(_client.Armor, _client.Builds));
        _figure.Carry([.. Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Select(i => _client.Inventory[i].Id)]);
        Show(_offHand, _client.OffHand);
        // der Schutz im Mittel, darunter Hieb, Stich und Wucht je eine Zeile (schmal, damit das Fenster nicht breiter wird), dann Wärme und Gewicht
        _armorLabel.Text = ArmorText.WornText(_client.Armor, _client.Builds);
    }
}
