using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Inventarfenster (Taste E): Rucksack, Schnellleiste, 3×3-Herstellraster mit Ergebnis, daneben die Rezeptanzeige
/// und am rechten Bildschirmrand die Liste aller Gegenstände mit Suche und Seiten (Linksklick: Rezept, Rechtsklick: Verwendung).
/// Figur, Rüstung, Kleidung und die Körperwerte stehen im Charakterfenster daneben (Taste C, InventoryScreen.Character); beide teilen sich
/// Mauszeiger, Namen unter der Maus und Ziehen, deshalb ist es eine Fläche.
/// Beim Öffnen eines Blocks mit Inhalt (Feuerstelle, Brenngrube, Gefäß) steht dessen Inhalt an Stelle des Rasters.
/// Öfen und Maschinen zeigen den Vorgang als Bilderreihe (InventoryScreen.Furnace), Kochherde je Kochstelle eine Reihe und
/// darunter Feuer oder Dampf (InventoryScreen.Stove), das Lager ein großes Raster mit Reitern (InventoryScreen.Storage), der
/// Rüstungsständer eine Tabelle der Stellen und Schichten (InventoryScreen.Stand); Aussehen und Farben stehen in <see cref="UiTheme"/>.
/// Klicks gehen an den Server, der prüft und das neue Inventar zurückschickt.
/// Links: nehmen/ablegen, rechts: Hälfte/einzeln, Umschalt+Links: schnell verschieben.
/// </summary>
public partial class InventoryScreen : CanvasLayer
{
    private const int SlotSize = 52;
    private readonly GameClient _client;
    private readonly List<SlotView> _inv = new();
    private readonly List<SlotView> _grid = new();
    private SlotView _output = null!;
    private TextureRect _cursorIcon = null!;
    private Label _cursorCount = null!;
    private Label _tooltip = null!;
    private Control _root = null!;

    // Gegenstandsliste am rechten Rand
    private const int Cell = 40, CellGap = 3, ListColumns = 8;
    private const int ListMargin = 16, ListGap = 12, ListWidth = ListColumns * Cell + (ListColumns - 1) * CellGap + 2 * ListMargin;
    private PanelContainer _listPanel = null!;
    private PanelContainer _frame = null!;
    private GridContainer _listGrid = null!;
    private LineEdit _search = null!;
    private Label _pageLabel = null!;
    private Button _prevPage = null!, _nextPage = null!;
    private int _page, _perPage = 1;
    private List<ItemDef> _filtered = new();
    private readonly List<(Control Control, ushort Id)> _hoverItems = new();
    private readonly List<(Control Control, ushort Id)> _listHover = new();

    // Rezeptanzeige
    private Label _viewTitle = null!;
    private TextureRect _viewIcon = null!;
    private VBoxContainer _viewBody = null!;
    private ushort _viewItem;
    private bool _viewUses;
    private VBoxContainer _craftSection = null!;
    private VBoxContainer _containerSection = null!;
    private Control _recipeColumn = null!;
    private VBoxContainer _leftColumn = null!, _sideTop = null!;
    private Label _packHeading = null!, _hotbarHeading = null!;
    private VBoxContainer _packSide = null!;
    private Control _hotbarGap = null!; // trennt die Schnellleiste vom Rucksack, wenn die Überschriften am Lager wegfallen
    private HFlowContainer _containerSlotsBox = null!;
    private readonly List<SlotView> _containerSlots = new();
    private readonly List<Control> _containerCells = new();
    private ContainerKind _shownKind;
    private FillBar _burnBar = null!, _progressBar = null!;
    private Label _burnLabel = null!, _progressLabel = null!;

    private static readonly StyleBox SlotStyle = UiTheme.Slot;
    private static readonly StyleBox HoverStyle = UiTheme.SlotHover;
    private static readonly StyleBox CellStyle = UiTheme.Slot;
    private static readonly StyleBox CellHoverStyle = UiTheme.SlotHover;
    private static readonly StyleBox CellSelectedStyle = UiTheme.SlotSelected;
    private static readonly StyleBox DragStyle = UiTheme.SlotDrag;

    // Ziehen über mehrere Felder: begonnen mit einem Stapel am Mauszeiger, beendet beim Loslassen
    private readonly List<SlotView> _drag = new();
    private int _dragButton = -1;

    /// <summary>Öffnet das Lexikon auf dieser Seite (Kennung, siehe <c>Lexicon</c>); setzt die Spielsitzung.</summary>
    public Action<string>? OpenLexicon { get; set; }

    public InventoryScreen(GameClient client)
    {
        _client = client;
        Layer = 5;
        _cards = new RecipeCards((cell, id) => _hoverItems.Add((cell, id)), (id, uses) => Select(id, uses));
    }

    private readonly RecipeCards _cards; // Rezeptkarten, auch im Lexikon

    /// <summary>Angeheftete Rezepte (<see cref="Hud.Pins"/>).</summary>
    public RecipePins? Pins { set => _cards.Pins = value; }

    public bool IsOpen => _root.Visible && !_warming;

    private sealed class SlotView
    {
        public required Panel Panel;
        public required TextureRect Icon;
        public required Label Count;
        public required WearBar Wear;
        public required SlotArea Area;
        public required int Index;
        public StyleBox Base = SlotStyle; // ohne Maus darüber; am Rüstungsständer je nach Markierung
        public StandMark Mark;
    }

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.3f), MouseFilter = Control.MouseFilterEnum.Ignore }; // man geht dabei weiter und klickt Behälter dahinter an
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        center.OffsetRight = -(ListWidth + 20);
        _root.AddChild(center);
        _center = center;

        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", new PaintedBox(Shells.Window, over: Shells.Over).Inset(20, 16, 16)); // seitlich mehr, damit nichts an die Pfosten stößt
        center.AddChild(frame);
        _frame = frame;

        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 8);
        frame.AddChild(window);
        BuildTitleBar(window);

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 10);
        window.AddChild(columns);

        // Links: Herstellen und Inventar
        var left = new VBoxContainer();
        left.AddThemeConstantOverride("separation", 8);
        columns.AddChild(left);
        _leftColumn = left;
        BuildTerminalSection(left);

        _craftSection = new VBoxContainer();
        _craftSection.AddThemeConstantOverride("separation", 8);
        left.AddChild(_craftSection);
        _craftSection.AddChild(Heading("Herstellen"));
        var craftRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        craftRow.AddThemeConstantOverride("separation", 16);
        _craftSection.AddChild(craftRow);
        var gridBox = new GridContainer { Columns = 3 };
        gridBox.AddThemeConstantOverride("h_separation", 4);
        gridBox.AddThemeConstantOverride("v_separation", 4);
        craftRow.AddChild(gridBox);
        for (int i = 0; i < Recipes.GridSize; i++) _grid.Add(MakeSlot(gridBox, SlotArea.Grid, i));
        var arrow = new PaintedArrow { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        arrow.Set(1);
        craftRow.AddChild(arrow);
        var outBox = new CenterContainer();
        craftRow.AddChild(outBox);
        _output = MakeSlot(outBox, SlotArea.Output, 0, big: true);

        // Inhalt eines geöffneten Blocks
        _containerSection = new VBoxContainer { Visible = false };
        _containerSection.AddThemeConstantOverride("separation", 8);
        left.AddChild(_containerSection);
        BuildPrograms(_containerSection); // Werkzeugmaschinen (InventoryScreen.MachineTools.cs)
        BuildProcess(_containerSection);
        _containerSlotsBox = new HFlowContainer { CustomMinimumSize = new Vector2(PackColumns * (SlotSize + 4), 0) };
        _containerSlotsBox.AddThemeConstantOverride("h_separation", 14);
        _containerSlotsBox.AddThemeConstantOverride("v_separation", 6);
        _containerSection.AddChild(_containerSlotsBox);
        _storeRow = BuildStoreRow(SlotArea.Container, narrow: false); // InventoryScreen.Tidying.cs
        _containerSection.AddChild(_storeRow.Box);
        BuildStand(_containerSection);
        BuildCrafter(_containerSection);
        BuildIcebox(_containerSection); // InventoryScreen.Icebox.cs
        (_burnLabel, _burnBar) = Meter(_containerSection);
        (_progressLabel, _progressBar) = Meter(_containerSection);
        BuildContainerExtras(_containerSection);
        BuildControls(_containerSection); // Steuerkasten

        var bagRow = BuildBagRow(); // Überschrift und Taschenplätze (InventoryScreen.Bags.cs)
        left.AddChild(bagRow);
        var packRow = new HBoxContainer();
        _packRow = packRow;
        packRow.AddThemeConstantOverride("separation", 12);
        left.AddChild(packRow);
        var pack = new GridContainer { Columns = PackColumns };
        pack.AddThemeConstantOverride("h_separation", 4);
        pack.AddThemeConstantOverride("v_separation", 4);
        packRow.AddChild(pack);
        _packSide = new VBoxContainer { Visible = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        packRow.AddChild(_packSide);
        BuildStoreAll(_packSide);
        BuildPackSlots(pack);

        _hotbarHeading = Heading("Schnellleiste");
        left.AddChild(_hotbarHeading);
        _hotbarGap = new Control { CustomMinimumSize = new Vector2(0, 2), Visible = false };
        left.AddChild(_hotbarGap);
        var hotbar = new HBoxContainer();
        hotbar.AddThemeConstantOverride("separation", 4);
        left.AddChild(hotbar);
        for (int i = 0; i < Inventory.HotbarSize; i++) _inv.Insert(i, MakeSlot(hotbar, SlotArea.Inventory, i)); // die Liste zählt wie das Inventar

        // Rechts im Fenster: Rezeptanzeige, sobald ein Gegenstand in der Liste angeklickt wurde; sonst fällt die Spalte weg
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(408, 0) }; // Blatt mit Rand; jeder Punkt mehr macht bei 1280 Breite alles kleiner
        right.AddThemeConstantOverride("separation", 8);
        columns.AddChild(right);
        _recipeColumn = right;
        _sideTop = new VBoxContainer(); // am Lager steht hier das Herstellraster
        right.AddChild(_sideTop);
        BuildOrderSection(_sideTop);
        var viewHost = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        right.AddChild(viewHost);
        _viewPanel = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
        _viewPanel.AddThemeStyleboxOverride("panel", UiTheme.Parchment(14));
        viewHost.AddChild(_viewPanel);
        BuildOrderList(viewHost);
        var view = new VBoxContainer();
        view.AddThemeConstantOverride("separation", 8);
        _viewPanel.AddChild(view);
        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        view.AddChild(titleRow);
        _viewIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(28, 28),
            Visible = false,
        };
        titleRow.AddChild(_viewIcon);
        _viewTitle = Heading("");
        _viewTitle.AddThemeColorOverride("font_color", UiTheme.Ink);
        _viewTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _viewTitle.CustomMinimumSize = new Vector2(340, 0);
        titleRow.AddChild(_viewTitle);
        var viewScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(380, 300), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        view.AddChild(viewScroll);
        _viewBody = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _viewBody.AddThemeConstantOverride("separation", 12);
        viewScroll.AddChild(_viewBody);

        BuildItemList();
        BuildSides(); // InventoryScreen.Side.cs

        // Was am Mauszeiger hängt, und der Name unter der Maus
        _cursorIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Size = new Vector2(36, 36),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cursorCount = OutlinedLabel();
        _cursorCount.Position = new Vector2(0, 20);
        _cursorCount.Size = new Vector2(40, 20);
        _cursorCount.HorizontalAlignment = HorizontalAlignment.Right;
        _cursorIcon.AddChild(_cursorCount);
        _root.AddChild(_cursorIcon);

        _tooltip = Speech.Own(OutlinedLabel());
        _tooltip.Visible = false;
        _tooltip.AddThemeStyleboxOverride("normal", UiTheme.Tooltip);
        _root.AddChild(_tooltip);
    }

    /// <summary>Das große Fenster öffnen; ein offenes Charakterfenster bleibt.</summary>
    public void Open()
    {
        EndWarm(); // InventoryScreen.Warm.cs
        _root.Visible = true;
        MouseCapture.Release();
        (_mainOpen, _rearrange) = (true, true);
        _center.Visible = true;
        RebuildListCells();
        if (_listCreative != _client.Creative) (_page, _listCreative) = (0, _client.Creative);
        Filter();
        Refresh();
    }

    /// <summary>Nur das große Fenster zu, das Charakterfenster bleibt; ist es das nicht, ist damit alles zu.</summary>
    public void CloseMain()
    {
        if (!MainOpen) return;
        if (!_characterOpen)
        {
            Close();
            return;
        }
        (_mainOpen, _rearrange) = (false, true);
        _center.Visible = false;
        _listPanel.Visible = false;
        LetGo();
        _client.CloseInventory();
        Refresh(); // die Nebenfenster sind mit zu
    }

    /// <summary>Alle Fenster zu.</summary>
    public void Close()
    {
        if (!_root.Visible) return;
        _root.Visible = false;
        (_mainOpen, _characterOpen) = (false, false);
        _character.Visible = false;
        LetGo();
        _client.CloseInventory();
    }

    /// <summary>Was an der Maus und am großen Fenster hängt, loslassen.</summary>
    private void LetGo()
    {
        _tooltip.Visible = false;
        HoveredItem = 0;
        _search.ReleaseFocus();
        foreach (var v in _drag) v.Panel.AddThemeStyleboxOverride("panel", v.Base);
        _drag.Clear();
        _dragButton = -1;
        (_crafts, _craftItem) = (false, 0); // das nächste Lager zeigt wieder zuerst, was da ist
    }

    /// <summary>Nach jeder Inventar-Nachricht des Servers neu zeichnen.</summary>
    public void Refresh()
    {
        if (!_root.Visible) return;
        RefreshContainer();
        RefreshTerminal();
        RefreshOrders();
        RefreshArmor();
        RefreshHeader();
        RefreshBags();
        RefreshSides();
        for (int i = 0; i < _grid.Count; i++) Show(_grid[i], _client.Grid[i]);
        Show(_output, _client.GridOutput);
        _output.Panel.Modulate = _client.GridRecipe is null ? Colors.White : new Color(1.1f, 1.1f, 0.9f);

        var cur = _client.Cursor;
        _cursorIcon.ShowIcon(ArmorUi.Icon(cur, _client.Builds));
        _cursorIcon.Modulate = ArmorUi.Tint(cur);
        _cursorCount.Text = cur.IsEmpty || cur.Count == 1 ? "" : cur.Count.ToString();

        // Fehlende Zutaten in der Rezeptanzeige hängen vom Inventar ab.
        ShowView();
        RefreshCraftable();
    }

    /// <summary>Block-Inhalt zeigen oder ausblenden; die Felder werden beim Wechsel der Art neu gebaut.</summary>
    private void RefreshContainer() => RefreshContainer(_client.Container);

    private void RefreshContainer(ContainerMsg? c)
    {
        var kind = c?.Kind ?? ContainerKind.None;
        var flow = FlowOf(kind);
        var station = StationOf(c);
        bool stove = kind == ContainerKind.Stove, stand = kind == ContainerKind.ArmorStand;
        RefreshContainerExtras(c);
        RefreshControls(c);
        RefreshCrafter(c);
        RefreshPrograms(c);
        _craftSection.Visible = kind == ContainerKind.None;
        HideForCreative(kind); // InventoryScreen.Creative.cs
        _containerSection.Visible = kind != ContainerKind.None;
        ShowStoreRow(_storeRow, kind);
        if (kind != _shownKind || station != _shownStation)
        {
            _shownKind = kind;
            _shownStation = station;
            foreach (var child in _containerSlotsBox.GetChildren()) { _containerSlotsBox.RemoveChild(child); child.QueueFree(); }
            ArrangeGear(ContainerKind.None); // alte Reihe des Sattelzeugs leeren (content/Riding.Ui.cs)
            ClearFlow();
            _containerSlots.Clear();
            _containerCells.Clear();
            bool labels = Enumerable.Range(0, ContainerRules.SlotCount(kind)).Any(i => ContainerRules.SlotLabel(kind, i).Length > 0);
            _containerSlotsBox.AddThemeConstantOverride("h_separation", labels ? 14 : 4);
            for (int i = 0; i < ContainerRules.SlotCount(kind); i++)
            {
                // Ausgeblendete Felder (z. B. die alten Aufkohl-Felder der Esse) bekommen trotzdem eine Zelle, damit die Nummern stimmen.
                var cell = new VBoxContainer { Visible = !ContainerRules.SlotHidden(kind, i, station) };
                cell.AddThemeConstantOverride("separation", 2);
                string label = ContainerRules.SlotLabel(kind, i);
                if (label.Length > 0) cell.AddChild(SlotCaption(label));
                (Selfcraft.Core.Content.Riding.Tacks.IsGearSlot(kind, i) ? GearHost() : flow is not null ? FlowHost(flow, i) : stove ? StoveHost(i) : stand ? StandHost(i) : kind == ContainerKind.Crafter ? CrafterHost(i) : Icebox.Is(kind) ? IceboxHost(kind, i) : _containerSlotsBox).AddChild(cell);
                _containerCells.Add(cell);
                _containerSlots.Add(MakeSlot(cell, SlotArea.Container, i, size: stand ? StandSlot : 0));
            }
            if (flow is not null) ArrangeFlow(kind, flow);
            else if (stove) ArrangeStove();
            else if (stand) ArrangeStand();
            ArrangeIcebox(kind);
            ArrangeGear(kind);
            _containerSlotsBox.Visible = flow is null && !stove && !stand && kind != ContainerKind.Crafter && !Icebox.Is(kind) && Enumerable.Range(0, ContainerRules.SlotCount(kind)).Any(i => !ContainerRules.SlotHidden(kind, i));
            _process.Visible = flow is not null || stove;
            _flowRow.Visible = !stove;
            _stoveBox.Visible = stove;
            _standBox.Visible = stand;
        }
        if (c is null) return;
        // Truhe, Tasche, Schrank …: lauter volle Reihen statt einer angebrochenen
        int columns = ContainerRules.IsStore(kind) ? WindowSpots.MainColumns(c.Slots.Length, PackColumns) : PackColumns;
        _containerSlotsBox.CustomMinimumSize = new Vector2(columns * (SlotSize + 4), 0);
        _containerSlotsBox.SizeFlagsHorizontal = columns == PackColumns ? Control.SizeFlags.Fill : Control.SizeFlags.ShrinkBegin;
        for (int i = 0; i < _containerSlots.Count; i++) Show(_containerSlots[i], i < c.Slots.Length ? c.Slots[i] : ItemStack.Empty);
        if (stand) RefreshStand(c);
        ShowProgramSlots(c);
        RefreshStandingBag(c);
        if (kind == ContainerKind.BoatHold)
            for (int i = 0; i < _containerCells.Count; i++) _containerCells[i].Visible = i < c.Slots.Length; // jedes Boot hat seinen eigenen Laderaum
        if (kind == ContainerKind.SaddleBags) ShowSaddleLoad(c.Slots);

        // Feuerstelle: die Felder „Im Gefäß“ gibt es nur, wenn ein Tiegel oder Kochtopf im Feld „Garen“ steht (Vintage Story)
        if (kind == ContainerKind.Campfire)
        {
            var vessel = c.Slots[ContainerRules.InputSlot];
            bool inside = vessel.Id is ItemIds.Crucible or ItemIds.CrucibleMolten || Core.Content.Cookware.IsPot(vessel.Id);
            for (int i = Casting.ContentFirst; i < Casting.ContentFirst + Casting.ContentSlots && i < _containerCells.Count; i++)
                // ein Milcheimer mit Rest bleibt sichtbar, wenn der Topf schon fertig ist
                _containerCells[i].Visible = inside || i < c.Slots.Length && !c.Slots[i].IsEmpty;
        }
        bool fire = kind == ContainerKind.Campfire, kiln = kind == ContainerKind.PitKiln;
        bool furnace = kind is ContainerKind.Smelter or ContainerKind.Forge or ContainerKind.BlastFurnace
            or ContainerKind.SteamEngine or ContainerKind.SteamBoiler or ContainerKind.Cementation or ContainerKind.Coffin or ContainerKind.CokeOven or ContainerKind.Finery;
        bool machine = ContainerRules.IsMachine(kind);
        // Leistung von Erzeuger und Motor, Ladung von Akku und Werkzeug
        bool power = kind is ContainerKind.Generator or ContainerKind.Motor or ContainerKind.Battery or ContainerKind.Charger or ContainerKind.SolarPanel;
        // Die schlichten Balken bleiben für das, was keine Bilderreihe hat (Brenngrube, Amboss, Strom)
        _burnBar.GetParent<Control>().Visible = flow is null && (fire || furnace);
        _burnBar.Set(c.Lit ? c.Burn : 0, "", UiTheme.Rust);
        _burnLabel.Text = c.Lit ? "Feuer" : "Aus";
        _progressBar.GetParent<Control>().Visible = flow is null && (kiln || machine || power || kind == ContainerKind.Anvil || kind == ContainerKind.Barrel && c.Progress > 0);
        _progressBar.Set(c.Progress, "", UiTheme.Ochre);
        _progressLabel.Text = ProgressWord(kind, c);
        if (kind == ContainerKind.Barrel)
        {
            _containerInfo.Text = BarrelState(c);
            _containerInfo.Visible = true;
        }
        if (flow is null && !stove) return;
        _containerInfo.Visible = false; // die Bilderreihe liest die Zeile selbst
        if (flow is null) RefreshStove(c, station);
        else RefreshProcess(c, flow);
    }

    /// <summary>Was gerade im Fass ist, was daraus wird und wie lange es noch dauert.</summary>
    private static string BarrelState(ContainerMsg c)
    {
        if (c.Slots.Length <= Barrels.LiquidSlot) return "Das Fass ist leer.";
        if (c.Info.Length > 0) return c.Info; // Eis darin: was da ist, wie lange es reicht, wie warm der Raum ist
        string cure = Larder.CureText(c.Slots, c.Progress); // Pökeln und Einlegen: Restzeit oder was fehlt
        if (cure.Length == 0) cure = Barrels.BrewText(c.Slots, c.Progress); // was entsteht und wie lange noch, oder was fehlt
        if (c.Slots[Barrels.LiquidSlot].IsEmpty) return cure.Length > 0 || !c.Slots[Barrels.OutputSlot].IsEmpty ? cure : "Das Fass ist leer.";
        var liquid = c.Slots[Barrels.LiquidSlot];
        string state = $"Im Fass: {liquid.Count} von {Barrels.CapacityOf(liquid.Id)} l {Honey.LiquidName(liquid)}."; // beim Wodka nur die Hälfte: daraus wird doppelt so viel Tinktur
        if (liquid.Id != ItemIds.MilkLiquid) return cure.Length > 0 ? state + " " + cure : state;
        if (Dairy.CurdLack(liquid.Count, c.Slots[Barrels.InputSlot]) is { Length: > 0 } lack) return $"{state} {lack}";
        if (c.Progress < 1) return $"{state} {Dairy.CurdText(c.Progress)}";
        return state + " Wartet: Ergebnisfeld voll.";
    }

    /// <summary>Titel oben und der Gegenstand, zu dem der Knopf „?“ führt.</summary>
    private void RefreshHeader()
    {
        if (_client.Container is { Kind: not ContainerKind.None } c)
        {
            // Am Herd und am Stromerzeuger (Dynamo oder Dampfgenerator) nennt der Block Namen und Bild
            ushort generator = c.Kind == ContainerKind.Generator ? Electrics.ItemOf(_client.World.GetBlock(c.Pos)) : (ushort)0;
            string title = _shownStation?.Name ?? (Electrics.IsGenerator(generator) ? BlockRegistry.Get(generator).Name : ContainerRules.Title(c.Kind));
            ushort block = _shownStation?.First ?? (generator != 0 ? generator : TitleBlock(c.Kind));
            block = Core.World.Clays.Like(_client.World.GetBlock(c.Pos), Core.World.WoodVariants.Like(_client.World.GetBlock(c.Pos), block)); // Kiste und Schrank im Bild ihres Holzes
            if (c.Kind == Core.Content.PipeIds.TapBox && Core.Content.PipeIds.ItemOf(_client.World.GetBlock(c.Pos)) is var tap && BlockRegistry.Exists(tap)) (title, block) = (BlockRegistry.Get(tap).Name, tap); // Einlass oder Auslass
            if (Bags.Is(c.Kind) && Bags.Of((ushort)c.Setting) is { } bag) (title, block) = (bag.Name, bag.Id);
            SetTitle(c.Label.Length > 0 && c.Kind != Core.Content.PipeIds.SenderBox ? $"{title}: {c.Label}" : title, block, ""); // bei der Sendestation ist es das Ziel
            SetHelpItem(c.Kind switch
            {
                ContainerKind.Cart => ItemIds.Cart,
                ContainerKind.SaddleBags => Selfcraft.Core.Content.Riding.Tacks.Saddle,
                ContainerKind.MineCart => ItemIds.MineCart,
                ContainerKind.MineLoco => ItemIds.MineLoco,
                ContainerKind.BoatHold => System.Array.Find(Boats.All, b => b.Name == c.Label)?.Item ?? 0,
                ContainerKind.Carcass => (ushort)0, // nur die Ausbeute, keine Station
                _ => block != 0 ? block : Facings.Base(_client.World.GetBlock(c.Pos)),
            });
        }
        else if (_client.Terminal is { } t)
        {
            string cells = _client.Crafting.Cells is > 0 and var c1 ? $", {c1} Zelle{(c1 == 1 ? "" : "n")}" : "";
            string found = $"{t.Chests} Truhe{(t.Chests == 1 ? "" : "n")}{cells} verbunden · {t.Entries.Length} Sorten";
            SetTitle(_terminalName, BlockIds.Chest, RadioBoard is { } radio && !Electrics.IsOn(radio) ? "Kein Strom" : found);
            SetHelpItem(RadioBoard is not null ? BlockIds.RadioBoard : StorageParts.Terminals[Math.Clamp((int)t.Tier, 1, StorageParts.Terminals.Length) - 1]);
        }
        else
        {
            SetTitle("Inventar", 0, "");
            SetHelpItem(0);
        }
    }

    private static (Label, FillBar) Meter(Control parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var label = new Label { CustomMinimumSize = new Vector2(90, 0) };
        var bar = new FillBar(240, 26) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(label);
        row.AddChild(bar);
        parent.AddChild(row);
        return (label, bar);
    }

    private void Show(SlotView v, ItemStack s)
    {
        v.Icon.ShowIcon(ArmorUi.Icon(s, _client.Builds));
        v.Icon.Modulate = ArmorUi.Tint(s); // heißes Metall glüht
        v.Count.Text = s.IsEmpty || s.Count == 1 ? "" : s.Count.ToString();
        if (ArmorUi.Left(s) is { } left)
        {
            v.Wear.Visible = true;
            v.Wear.Set(left);
        }
        else v.Wear.Visible = false;
    }

    /// <summary>Ist das Fenster größer als der Platz (etwa mit offenem Lager), wird es kleiner gezeichnet, damit alles sichtbar bleibt.</summary>
    private void FitFrame()
    {
        var need = _frame.GetCombinedMinimumSize();
        var view = _root.GetViewportRect().Size;
        float room = view.Y - 24, wide = view.X - ListRoom - 20;
        float scale = Math.Min(FrameFits(need), _shrink);
        // Passt es in einer Richtung nicht, liegt es oben beziehungsweise links im Rahmen; der Drehpunkt ist so gewählt, dass dort Rand bleibt.
        float x = need.X > wide ? 8f / (1f - scale) : need.X / 2;
        float y = need.Y > room ? 12f / (1f - scale) : need.Y / 2;
        _frame.PivotOffset = new Vector2(x, y);
        _frame.Scale = new Vector2(scale, scale);
        _frame.TextureFilter = scale < 1 ? CanvasItem.TextureFilterEnum.Linear : CanvasItem.TextureFilterEnum.ParentNode; // sonst fehlen verkleinert ganze Striche der Buchstaben
    }

    /// <summary>So stark verkleinert passt ein Rahmen dieser Größe aufs Bild (1: wie er ist).</summary>
    private float FrameFits(Vector2 need)
    {
        var view = _root.GetViewportRect().Size;
        return Math.Min(1f, Math.Min(need.Y > 0 ? (view.Y - 24) / need.Y : 1f, need.X > 0 ? (view.X - ListRoom - 20) / need.X : 1f));
    }

    /// <summary>Für den Probelauf: wo der Rahmen auf dem Bild liegt und wie stark er verkleinert ist (1: passt, wie er ist).</summary>
    public (Rect2 Rect, float Scale) FrameForProbe => (_frame.GetGlobalRect(), _frame.Scale.X);

    /// <summary>Für den Probelauf: wo die Gegenstandsliste beginnt.</summary>
    public float ListLeftForProbe => _listPanel.Visible ? _listPanel.GetGlobalRect().Position.X : _root.Size.X;

    public override void _Process(double delta)
    {
        if (!_root.Visible) return;
        PlaceSides();
        if (_mainOpen)
        {
            FitFrame();
            PlaceMain();
        }
        if (_characterOpen && (_sheetWait -= delta) <= 0) RefreshSheet(); // InventoryScreen.Character.cs
        TrackDrag();
        TrackShiftDrag(); // InventoryScreen.Mouse.cs
        var mouse = ProbeMouse ?? Pad.PadDriver.PointerIn(_root) ?? _root.GetLocalMousePosition();
        _cursorIcon.Position = mouse - new Vector2(18, 18);

        // Name des Gegenstands unter der Maus
        SlotView? hover = null;
        foreach (var v in AllSlots())
            // versteckte Felder (am Herd die der fehlenden Kochstelle) liegen an alter Stelle und zählen nicht
            if (v.Panel.IsVisibleInTree() && v.Panel.GetGlobalRect().HasPoint(mouse) && OnTop(v, mouse)) { hover = v; break; }
        _hovered = hover;
        var stack = hover is null ? ItemStack.Empty : StackOf(hover);
        if (hover is null && FloatAt(mouse) is null)
        {
            var global = mouse;
            foreach (var (c, id) in _listHover)
                if (c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(global)) { stack = new ItemStack(id, 1); break; }
            if (stack.IsEmpty)
                foreach (var (c, st) in _terminalHover)
                    if (IsInstanceValid(c) && c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(global)) { stack = st; break; }
            if (stack.IsEmpty && _crafterItem != 0 && _crafterOut.IsVisibleInTree() && _crafterOut.GetGlobalRect().HasPoint(global)) stack = new ItemStack(_crafterItem, 1);
            if (stack.IsEmpty)
                foreach (var (c, id) in _hoverItems)
                    if (IsInstanceValid(c) && c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(global)) { stack = new ItemStack(id, 1); break; }
        }
        HoveredItem = stack.IsEmpty ? (ushort)0 : stack.Id;
        // am Rüstungsständer hat auch der Knopf „Flicken“ einen Text
        string text = StandTip(mouse);
        if (text.Length == 0 && !stack.IsEmpty) text = ArmorUi.Tooltip(stack, _client.Builds, _client.NowMinutes);
        if (!Covered && _client.Cursor.IsEmpty && text.Length > 0)
        {
            _tooltip.Text = Lang.Say(text); // im Ganzen: Umbrochen wird erst die Übersetzung
            _tooltip.ResetSize();
            // Ist eine Zeile breiter als das Bild (lange Waffenzeilen), werden die langen Zeilen an Kommas umbrochen
            for (int chars = 64; _tooltip.Size.X > _root.Size.X - 24 && chars >= 24; chars -= 10)
            {
                _tooltip.Text = TooltipText.Wrap(text, chars);
                _tooltip.ResetSize();
            }
            // Am rechten Rand nach links klappen, damit der Name nicht aus dem Bild ragt; lange Texte unten nach oben schieben
            var pos = mouse + new Vector2(16, 14);
            if (pos.X + _tooltip.Size.X > _root.Size.X - 8) pos.X = Math.Max(8, mouse.X - _tooltip.Size.X - 12);
            pos.Y = Math.Max(8, Math.Min(pos.Y, _root.Size.Y - _tooltip.Size.Y - 8));
            _tooltip.Position = pos;
            _tooltip.Visible = true;
        }
        else _tooltip.Visible = false;
    }

    // Umschalt-Klick: Erst wenn der Server das Feld geleert hat, ist der Gegenstand wirklich gewandert (und klingt)
    private SlotView? _quick;
    private ItemStack _quickStack;
    private ulong _quickUntil;

    /// <summary>Was gerade mit Umschalt-Klick gewandert ist; danach leer.</summary>
    public ItemStack TakeQuickMoved()
    {
        if (_quick is null) return ItemStack.Empty;
        if (_quickStack.IsEmpty || _quick.Area == SlotArea.Output || Time.GetTicksMsec() > _quickUntil)
        {
            _quick = null;
            return ItemStack.Empty;
        }
        var now = StackOf(_quick);
        if (now.Id == _quickStack.Id && now.Count == _quickStack.Count) return ItemStack.Empty;
        _quick = null;
        return _quickStack;
    }

    /// <summary>Aufgeschlagene Seite der Gegenstandsliste.</summary>
    public int ListPage => _page;

    /// <summary>Während des Ziehens überfahrene Felder sammeln; beim Loslassen klicken (ein Feld) oder verteilen.</summary>
    private void TrackDrag()
    {
        if (_dragButton < 0) return;
        var mouseButton = _dragButton == 1 ? MouseButton.Right : MouseButton.Left;
        if (Input.IsMouseButtonPressed(mouseButton))
        {
            var global = ProbeMouse ?? Pad.PadDriver.PointerIn(_root) ?? _root.GetGlobalMousePosition();
            foreach (var v in AllSlots())
            {
                if (v.Area == SlotArea.Output || _drag.Contains(v) || !v.Panel.IsVisibleInTree()) continue;
                if (!v.Panel.GetGlobalRect().HasPoint(global) || !OnTop(v, global)) continue;
                _drag.Add(v);
                v.Panel.AddThemeStyleboxOverride("panel", DragStyle);
            }
            return;
        }
        if (_drag.Count == 1) _client.ClickSlot(_drag[0].Area, _drag[0].Index, _dragButton);
        else if (_drag.Count > 1) _client.SpreadSlots(_dragButton == 1, _drag.Select(v => (v.Area, v.Index)).ToList());
        foreach (var v in _drag) v.Panel.AddThemeStyleboxOverride("panel", v.Base);
        _drag.Clear();
        _dragButton = -1;
    }

    private IEnumerable<SlotView> AllSlots()
    {
        foreach (var v in _inv) yield return v;
        foreach (var v in _grid) yield return v;
        foreach (var v in _containerSlots) yield return v;
        foreach (var v in _armor) yield return v;
        foreach (var v in SideSlots()) yield return v;
        yield return _offHand;
        yield return _output;
    }

    private ItemStack StackOf(SlotView v) => v.Area switch
    {
        SlotArea.Inventory => At(v.Index),
        SlotArea.Grid => _client.Grid[v.Index],
        SlotArea.Container => _client.Container is { } c && v.Index < c.Slots.Length ? c.Slots[v.Index] : ItemStack.Empty,
        SlotArea.Armor => v.Index < _client.Armor.Length ? _client.Armor[v.Index] : ItemStack.Empty,
        SlotArea.OffHand => _client.OffHand,
        >= SlotArea.Side0 => SideStack(SideWindows.Of(v.Area), v.Index),
        _ => _client.GridOutput,
    };

    private SlotView MakeSlot(Control parent, SlotArea area, int index, bool big = false, int size = 0)
    {
        if (size == 0) size = big ? SlotSize + 12 : SlotSize;
        var panel = new Panel { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Stop, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        panel.AddThemeStyleboxOverride("panel", SlotStyle);
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(8, 8),
            Size = new Vector2(size - 16, size - 16),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var count = OutlinedLabel();
        count.HorizontalAlignment = HorizontalAlignment.Right;
        count.Position = new Vector2(2, size - 24);
        count.Size = new Vector2(size - 6, 22);
        var wear = new WearBar(size) { Visible = false };
        panel.AddChild(icon);
        panel.AddChild(count);
        panel.AddChild(wear);
        parent.AddChild(panel);

        var view = new SlotView { Panel = panel, Icon = icon, Count = count, Wear = wear, Area = area, Index = index };
        panel.MouseEntered += () => { if (!_drag.Contains(view)) panel.AddThemeStyleboxOverride("panel", view.Base == SlotStyle || view.Area == SlotArea.Inventory ? HoverStyle : view.Base); }; // Markierung bleibt
        panel.MouseExited += () => { if (!_drag.Contains(view)) panel.AddThemeStyleboxOverride("panel", view.Base); };
        panel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mb || WheelOver(view, mb)) return;
            if (mb is { DoubleClick: true, ButtonIndex: MouseButton.Left } && _dragButton < 0 && DoubleClickOn(view, mb.ShiftPressed))
            {
                _search.ReleaseFocus();
                panel.AcceptEvent();
                return;
            }
            int button = mb.ButtonIndex switch
            {
                MouseButton.Left => mb.ShiftPressed ? 2 : 0,
                MouseButton.Right => 1,
                _ => -1,
            };
            if (button < 0) return;
            _search.ReleaseFocus();
            panel.AcceptEvent();
            // Mit etwas am Mauszeiger beginnt ein Ziehen; erst beim Loslassen wird geklickt oder verteilt.
            if (button != 2 && !_client.Cursor.IsEmpty && area != SlotArea.Output)
            {
                _drag.Clear();
                _drag.Add(view);
                _dragButton = button;
                panel.AddThemeStyleboxOverride("panel", DragStyle);
                return;
            }
            if (button == 2)
            {
                (_quick, _quickStack, _quickUntil) = (view, StackOf(view), Time.GetTicksMsec() + 600);
                _shiftDrag = true;
                _shiftSeen.Clear();
                _shiftSeen.Add(view);
            }
            _client.ClickSlot(area, index, button);
        };
        return view;
    }

    // ---------------- Gegenstandsliste ----------------

    /// <summary>Für den Probelauf: tippt in das Suchfeld der Gegenstandsliste.</summary>
    public void SearchForProbe(string text)
    {
        _search.Text = text;
        _page = 0;
        Filter();
    }

    /// <summary>Für den Probelauf: in der Liste blättern.</summary>
    public void PageForProbe(int by)
    {
        _page += by;
        ShowListPage();
    }

    private void BuildItemList()
    {
        _listPanel = new PanelContainer();
        _listPanel.AddThemeStyleboxOverride("panel", UiTheme.Frame(ListMargin));
        _listPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.RightWide);
        _listPanel.OffsetLeft = -ListWidth - ListGap;
        _listPanel.OffsetRight = -ListGap;
        _listPanel.OffsetTop = ListGap;
        _listPanel.OffsetBottom = -ListGap;
        _root.AddChild(_listPanel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _listPanel.AddChild(box);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 6);
        box.AddChild(head);
        _prevPage = new Button { Text = "◀", CustomMinimumSize = new Vector2(40, 30), FocusMode = Control.FocusModeEnum.None };
        _prevPage.Pressed += () => { _page--; ShowListPage(); };
        _pageLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _nextPage = new Button { Text = "▶", CustomMinimumSize = new Vector2(40, 30), FocusMode = Control.FocusModeEnum.None };
        _nextPage.Pressed += () => { _page++; ShowListPage(); };
        head.AddChild(_prevPage);
        head.AddChild(_pageLabel);
        head.AddChild(_nextPage);

        _listGrid = new GridContainer { Columns = ListColumns, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _listGrid.AddThemeConstantOverride("h_separation", CellGap);
        _listGrid.AddThemeConstantOverride("v_separation", CellGap);
        box.AddChild(_listGrid);

        _search = new LineEdit { PlaceholderText = "Suchen …", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0, 34) };
        _search.TextChanged += _ => { _page = 0; Filter(); };
        _search.TextSubmitted += _ => _search.ReleaseFocus();
        _search.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var find = new HBoxContainer();
        find.AddThemeConstantOverride("separation", 6);
        find.AddChild(_search);
        find.AddChild(BuildCraftableToggle()); // InventoryScreen.Craftable.cs
        box.AddChild(find);

        _pickRing = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _pickRing.AddThemeStyleboxOverride("panel", UiTheme.PickRing);
        _listPanel.AddChild(_pickRing);

        _listPanel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mb) return;
            if (mb.ButtonIndex == MouseButton.WheelDown) { _page++; ShowListPage(); _listPanel.AcceptEvent(); }
            else if (mb.ButtonIndex == MouseButton.WheelUp) { _page--; ShowListPage(); _listPanel.AcceptEvent(); }
        };
        GetViewport().SizeChanged += () => { if (_root.Visible) RebuildListCells(); };
        Filter();
    }

    /// <summary>So viele Felder, wie in die Höhe passen; eine Seite ist ein volles Raster.</summary>
    private void RebuildListCells()
    {
        float height = GetViewport().GetVisibleRect().Size.Y;
        int rows = Math.Max(3, (int)((height - 2 * (ListMargin + ListGap) - 30 - 34 - 2 * 8 + CellGap) / (Cell + CellGap)));
        int perPage = rows * ListColumns;
        if (perPage == _perPage && _listGrid.GetChildCount() == perPage) return;
        _perPage = perPage;
        foreach (var child in _listGrid.GetChildren()) { _listGrid.RemoveChild(child); child.QueueFree(); }
        for (int i = 0; i < perPage; i++)
        {
            var cell = new Panel { CustomMinimumSize = new Vector2(Cell, Cell), MouseFilter = Control.MouseFilterEnum.Stop };
            cell.AddThemeStyleboxOverride("panel", CellStyle);
            var icon = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Position = new Vector2(5, 5),
                Size = new Vector2(Cell - 10, Cell - 10),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            cell.AddChild(icon);
            int slot = i;
            cell.MouseEntered += () => { if (ItemAt(slot) is not null) cell.AddThemeStyleboxOverride("panel", CellHoverStyle); };
            cell.MouseExited += () => cell.AddThemeStyleboxOverride("panel", ItemAt(slot) is { } here && IsViewed(here.Id) ? CellSelectedStyle : CellStyle);
            cell.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
                if (_client.Creative) { ClickCreative(ItemAt(slot), mb); cell.AcceptEvent(); return; } // InventoryScreen.Creative.cs
                if (ItemAt(slot) is not { } item) return;
                _search.ReleaseFocus();
                Select(ItemCatalog.Shown(item.Id, Stock()), uses: mb.ButtonIndex == MouseButton.Right);
                cell.AcceptEvent();
            };
            _listGrid.AddChild(cell);
        }
        ShowListPage();
    }

    private ItemDef? ItemAt(int slot)
    {
        int i = _page * _perPage + slot;
        return i >= 0 && i < _filtered.Count ? _filtered[i] : null;
    }

    private void Filter()
    {
        _filtered = ListedItems().ToList(); // InventoryScreen.Creative.cs
        ShowListPage();
    }

    private void ShowListPage()
    {
        int pages = Math.Max(1, (_filtered.Count + _perPage - 1) / _perPage);
        _page = Math.Clamp(_page, 0, pages - 1);
        _pageLabel.Text = _filtered.Count == 0 ? "Nichts gefunden" : $"Seite {_page + 1} von {pages}";
        _prevPage.Disabled = _page == 0;
        _nextPage.Disabled = _page >= pages - 1;
        _listHover.Clear();
        int slot = 0;
        foreach (var child in _listGrid.GetChildren())
        {
            if (child is not Panel cell) continue;
            var item = ItemAt(slot++);
            var icon = cell.GetChild<TextureRect>(0);
            icon.ShowIcon(item is null ? null : BlockMaterials.Icon(item.Id));
            cell.AddThemeStyleboxOverride("panel", item is not null && IsViewed(item.Id) ? CellSelectedStyle : CellStyle);
            cell.MouseDefaultCursorShape = item is null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
            if (item is not null) _listHover.Add((cell, item.Id));
        }
    }

    // ---------------- Rezeptanzeige ----------------

    /// <summary>Zeigt die Rezeptanzeige gerade diesen Eintrag der Liste (Treppen und Halbblöcke: gleich in welchem Baustoff)?</summary>
    private bool IsViewed(ushort listed) => _viewItem != 0 && ItemCatalog.EntryOf(listed) == ItemCatalog.EntryOf(_viewItem);

    /// <summary>Was man hat: Inventar und Raster (das Raster kommt beim Einlegen zurück), am Lagerbrett auch das Lager.</summary>
    private Inventory Stock()
    {
        var have = new Inventory(2000);
        foreach (var s in Loose()) have.Add(s);
        foreach (var s in _client.Grid) have.Add(s);
        AddTerminalStock(have);
        return have;
    }

    /// <summary>Gegenstand in der Anzeige zeigen: wie man ihn herstellt, oder (<paramref name="uses"/>) wofür man ihn braucht.</summary>
    private void Select(ushort id, bool uses)
    {
        if (PickForControl(id)) return; // Steuerkasten: der Gegenstand kommt in den Satz
        _viewItem = id;
        _viewUses = uses;
        ShowView();
        ShowListPage();
    }

    /// <summary>Für den Probelauf: Rezept eines Gegenstands zeigen, als hätte man ihn in der Liste angeklickt.</summary>
    public void ShowRecipeOf(ushort id, bool uses = false) => Select(id, uses);

    /// <summary>Für den Probelauf: Suchtext setzen.</summary>
    public void SetSearch(string text)
    {
        _search.Text = text;
        _page = 0;
        Filter();
    }

    /// <summary>Für den Probelauf: wie viele Einträge die Liste gerade zeigt und ob Zutaten rot markiert sind.</summary>
    public int ListedCount => _filtered.Count;

    public int MissingMarks => _cards.MissingMarks;

    public bool FillButtonEnabled { get; private set; }

    private void ShowView()
    {
        foreach (var child in _viewBody.GetChildren()) { _viewBody.RemoveChild(child); child.QueueFree(); }
        _hoverItems.Clear();
        _cards.MissingMarks = 0;
        FillButtonEnabled = false;
        _viewPanel.Visible = _viewItem != 0 && ItemRegistry.Exists(_viewItem);
        ArrangeSides();
        if (!_viewPanel.Visible) return;
        var def = ItemRegistry.Get(_viewItem);
        _viewIcon.ShowIcon(BlockMaterials.Icon(_viewItem));
        _viewIcon.Visible = true;
        _viewTitle.Text = _viewUses ? $"{def.Name}: Verwendung" : def.Name;

        var have = Stock();
        ShowFamily();

        int shown = 0;
        var recipes = _viewUses ? ItemCatalog.RecipesUsing(_viewItem) : ItemCatalog.RecipesFor(_viewItem);
        foreach (var r in recipes) { _viewBody.AddChild(CraftingCard(r, have)); shown++; }
        var processes = _viewUses ? ItemCatalog.ProcessesUsing(_viewItem) : ItemCatalog.ProcessesFor(_viewItem);
        foreach (var p in processes) { _viewBody.AddChild(_cards.Process(p, have)); shown++; }

        string extra = _viewUses ? ItemCatalog.OtherUses(_viewItem) : ItemCatalog.SourceNote(_viewItem);
        if (extra.Length > 0) _viewBody.AddChild(Note(extra));
        else if (shown == 0) _viewBody.AddChild(Note(_viewUses ? "Wird bisher für nichts gebraucht." : "Kein Rezept."));
    }

    /// <summary>Treppen und Halbblöcke stehen einmal in der Liste: hier alle Baustoffe zum Anklicken, der gezeigte hervorgehoben.</summary>
    private void ShowFamily()
    {
        var family = ItemCatalog.Family(_viewItem).ToList();
        if (family.Count == 0) return;
        var row = new HFlowContainer { CustomMinimumSize = new Vector2(340, 0) };
        row.AddThemeConstantOverride("h_separation", 4);
        row.AddThemeConstantOverride("v_separation", 4);
        foreach (ushort id in family)
        {
            var cell = _cards.ItemCell(id, 1, false, small: true);
            if (id == _viewItem) cell.AddThemeStyleboxOverride("panel", CellSelectedStyle);
            row.AddChild(cell);
        }
        _viewBody.AddChild(row);
    }

    /// <summary>Ein Rezept fürs Raster (Karte aus <see cref="RecipeCards"/>) mit dem Knopf zum Einlegen.</summary>
    private Control CraftingCard(Recipe r, Inventory have)
    {
        var (frame, card) = _cards.Crafting(r, have, "Herstellen im Raster");
        bool ok = !ItemCatalog.Missing(r, have).Any(m => m);
        bool craftMode = _client.Container is null;
        var fill = new Button
        {
            Text = "Ins Raster legen",
            Disabled = !ok || !craftMode,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 34),
        };
        if (!craftMode) fill.TooltipText = "Erst den geöffneten Block schließen";
        if (!fill.Disabled) FillButtonEnabled = true;
        int recipeId = r.Id;
        fill.Pressed += () =>
        {
            if (_crafts) ShowCraftable(false); // das Raster liegt unter „Vorrätig“
            _client.FillRecipe(recipeId, KeyMap.ShiftDown); // mit Umschalt so viele Portionen wie möglich
        };
        card.AddChild(fill);
        return frame;
    }

    private static Label Note(string text)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(340, 0) };
        l.AddThemeFontSizeOverride("font_size", 15);
        return l;
    }

    private static Label Heading(string text)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", UiFont.Heading);
        l.AddThemeFontSizeOverride("font_size", 17);
        return l;
    }

    internal static Label OutlinedLabel()
    {
        var l = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeColorOverride("font_color", UiTheme.Light);
        l.AddThemeColorOverride("font_outline_color", UiTheme.Burnt);
        l.AddThemeConstantOverride("outline_size", 4);
        return l;
    }
}
