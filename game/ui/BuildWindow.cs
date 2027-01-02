using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Fenster „Bauen“: Jeder Reiter ist zugleich das, was der Fluchtstab danach in der Hand tut (Auswahl, Einfügen, Kugel, Zylinder, Pinsel), dahinter die
/// Vorlagen. Stoffe wählt man aus einer Liste mit Suche, die so lange an der Stelle des Reiters steht.
/// </summary>
public partial class BuildWindow : CanvasLayer
{
    private const int Wide = 680, MostCells = 160, Hole = 54, MaxWay = 64, MaxHeight = 96, Tall = 340;

    private static readonly string[] Tabs = ["Auswahl", "Einfügen", "Kugel", "Zylinder", "Pinsel", "Vorlagen"];
    private static readonly string[] Ways = ["Osten", "Westen", "oben", "unten", "Süden", "Norden"];

    private readonly GameClient _client;
    private readonly PoleSettings _pole;
    private readonly TemplateDesk _desk;

    private Control _root = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _page = null!, _picker = null!, _files = null!;
    private HBoxContainer _tabRow = null!;
    private GridContainer _cells = null!;
    private Label _status = null!, _pickName = null!;
    private LineEdit _search = null!, _name = null!;
    private Button _undo = null!, _redo = null!, _cancel = null!;
    private Action<ushort>? _picking;
    private int _tab;
    private BuildStateMsg _shown = BuildStateMsg.None;
    private bool _clipShown;
    private string _sure = ""; // welcher Knopf auf die Bestätigung wartet

    public BuildWindow(GameClient client, PoleSettings pole, TemplateDesk desk)
    {
        (_client, _pole, _desk) = (client, pole, desk);
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    /// <summary>Ein Satz an den Spieler (Chat).</summary>
    public Action<string> Say { get; init; } = _ => { };

    /// <summary>Für den Probelauf.</summary>
    public int Tab => _tab;
    public bool Picking => _picking is not null;
    public LineEdit SearchForTest => _search;
    public LineEdit NameForTest => _name;
    public string StatusForTest => _status.Text;
    public Control FrameForTest => (Control)_root.GetChild(0).GetChild(0);

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        frame.AddChild(box);
        var title = UiTheme.TitlePlate("Bauen");
        Speech.Sense(title.GetChild<Label>(0), "Bauen");
        box.AddChild(title);

        _tabRow = Line(box, 5);
        _tabRow.Alignment = BoxContainer.AlignmentMode.Center;
        for (int i = 0; i < Tabs.Length; i++)
        {
            int at = i;
            var tab = Press(_tabRow, Tabs[i], () => ShowTab(at));
            tab.ToggleMode = true;
        }

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        box.AddChild(sheet);
        var inside = new VBoxContainer();
        inside.AddThemeConstantOverride("separation", 6);
        sheet.AddChild(inside);
        var line = Line(inside, 10);
        _status = Speech.Own(new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 30), VerticalAlignment = VerticalAlignment.Center, ClipText = true });
        line.AddChild(_status);
        _cancel = Press(line, "Abbrechen", () => Ask(new(BuildAct.Cancel)));
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        inside.AddChild(_scroll);
        _page = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _page.AddThemeConstantOverride("separation", 5);
        _scroll.AddChild(_page);
        BuildPicker(inside);

        var foot = Line(box, 8);
        _undo = Press(foot, "", () => Ask(new(BuildAct.Undo)));
        _redo = Press(foot, "", () => Ask(new(BuildAct.Redo)));
        foreach (var b in new[] { _undo, _redo })
        {
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.ClipText = true;
        }
        Press(foot, "Schließen", RequestClose);
        _root.Resized += Fit;
    }

    // ---------------- Auf und zu ----------------

    public void Open()
    {
        _root.Visible = true;
        ShowTab(_tab);
        _tabRow.GetChild<Button>(_tab).GrabFocus();
    }

    public void Close()
    {
        _root.Visible = false;
        EndPicking();
        _root.GetViewport().GuiReleaseFocus();
    }

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    public void ShowTab(int tab)
    {
        _tab = tab;
        if (tab <= (int)PoleMode.Brush) _pole.Mode = (PoleMode)tab;
        EndPicking();
        Refresh();
    }

    private void Ask(BuildMsg m) => _client.SendContent(m);

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        var now = _client.Build;
        bool clip = _client.Clip is not null;
        if (now == _shown && clip == _clipShown) return;
        // nur was sich am Inhalt ändert, baut den Reiter neu; der Fortschritt steht allein in der Zeile darüber
        bool page = _clipShown != clip || now.Box is null != _shown.Box is null || now.Stamp != _shown.Stamp;
        // Das Feld für den Namen gibt es erst, wenn der Reiter „Vorlagen“ einmal offen war; wer darin tippt, soll nichts verlieren
        bool naming = _name is not null && IsInstanceValid(_name) && _name.IsInsideTree();
        if (page && _picking is null && !naming) Refresh();
        else ShowState();
    }

    // ---------------- Inhalt ----------------

    private void Refresh()
    {
        for (int i = 0; i < Tabs.Length; i++) _tabRow.GetChild<Button>(i).SetPressedNoSignal(i == _tab);
        Empty(_page);
        switch (_tab)
        {
            case 0: SelectPage(); break;
            case 1: PastePage(); break;
            case 2 or 3: RoundPage(_tab == 2); break;
            case 4: BrushPage(); break;
            default: FilePage(); break;
        }
        ShowState();
        Fit();
    }

    private void ShowState()
    {
        var now = _shown = _client.Build;
        _clipShown = _client.Clip is not null;
        _cancel.Visible = now.Progress >= 0;
        _undo.Text = now.Undo.Length > 0 ? "Zurück: " + now.Undo : "Nichts zurückzunehmen";
        _redo.Text = now.Redo.Length > 0 ? "Wieder: " + now.Redo : "Nichts zu wiederholen";
        (_undo.Disabled, _redo.Disabled) = (now.Undo.Length == 0 || now.Progress >= 0, now.Redo.Length == 0 || now.Progress >= 0);
        string clip = _client.Clip is { } c ? $"Zwischenablage: {c.SizeX} × {c.SizeY} × {c.SizeZ}, {c.Filled:N0} Blöcke" : "Zwischenablage leer";
        _status.Text = now.Progress >= 0 ? Lang.Say(now.Doing) + $" {now.Progress} %"
            : Lang.Say(!now.May ? "Bauen geht nur im Kreativmodus oder mit Serverrechten."
                : _tab is 1 or 5 ? clip : _tab > 1 ? $"Gebaut wird mit dem Fluchtstab, bis {PlayerController.PoleReach} Blöcke weit." : now.Box is { } b ? $"Auswahl: {b.SizeX} × {b.SizeY} × {b.SizeZ}, {b.Volume:N0} Blöcke" : "Nichts ausgewählt");
    }

    private void SelectPage()
    {
        bool box = _client.Build.Box is not null;
        Stuff("Block", _pole.Block, id => _pole.Block = id);
        Stuff("Ersetzt wird", _pole.Other, id => _pole.Other = id);
        Choice("Füllt", ["alles", "nur Luft", "nur Blöcke"], 0, (int)_pole.Mask, v => _pole.Mask = (BuildMask)v);
        var fill = Row();
        Act(fill, "Füllen", box, () => new(BuildAct.Fill, A: (int)_pole.Mask, Block: _pole.Block));
        Act(fill, "Ersetzen", box, () => new(BuildAct.Replace, Block: _pole.Block, Other: _pole.Other));
        Act(fill, "Wände", box, () => new(BuildAct.Walls, Block: _pole.Block));
        Act(fill, "Hülle", box, () => new(BuildAct.Hull, Block: _pole.Block));
        Act(fill, "Leeren", box, () => new(BuildAct.Empty));
        Choice("Richtung", Ways, -1, _pole.Way, v => _pole.Way = v);
        Amount("Anzahl", 1, MaxWay, 1, _pole.Count, v => _pole.Count = v, n => n.ToString());
        var move = Row();
        Act(move, "Verschieben", box, () => new(BuildAct.Move, A: _pole.Way, B: _pole.Count));
        Act(move, "Wiederholen", box, () => new(BuildAct.Repeat, A: _pole.Way, B: _pole.Count));
        Act(move, "Seite hinaus", box, () => new(BuildAct.Shift, A: _pole.Way, B: _pole.Count));
        Act(move, "Seite hinein", box, () => new(BuildAct.Shift, A: _pole.Way, B: -_pole.Count));
        var copy = Row();
        Act(copy, "Kopieren", box, () => new(BuildAct.Copy));
        Act(copy, "Ausschneiden", box, () => new(BuildAct.Cut));
        Act(copy, "Auswahl aufheben", box, () => new(BuildAct.Deselect));
    }

    private void PastePage()
    {
        bool clip = _client.Build.Stamp != 0;
        var turn = Row();
        Act(turn, "Nach links drehen", clip, () => new(BuildAct.Turn, A: 3));
        Act(turn, "Nach rechts drehen", clip, () => new(BuildAct.Turn, A: 1));
        var mirror = Row();
        Act(mirror, "Osten und Westen tauschen", clip, () => new(BuildAct.Mirror, A: 0));
        Act(mirror, "Norden und Süden tauschen", clip, () => new(BuildAct.Mirror, A: 1));
        Amount("Höher oder tiefer", -32, 32, 0, _pole.Lift, v => _pole.Lift = v, n => n.ToString());
        Switch("Luft mitnehmen", _pole.Air, true, v => _pole.Air = v);
    }

    private void RoundPage(bool ball)
    {
        Stuff("Block", _pole.Block, id => _pole.Block = id);
        Amount("Radius", 0, BuildRules.MaxRadius, 5, _pole.Radius, v => _pole.Radius = v, n => n.ToString());
        if (!ball) Amount("Höhe", 1, MaxHeight, 6, _pole.Height, v => _pole.Height = v, n => n.ToString());
        Switch("Hohl", _pole.Hollow, false, v => _pole.Hollow = v);
    }

    private void BrushPage()
    {
        Choice("Pinsel", ["Anheben", "Absenken", "Glätten", "Bedecken"], 0, (int)_pole.Brush, v => { _pole.Brush = (BrushKind)v; Callable.From(Refresh).CallDeferred(); });
        Amount("Radius", 0, BuildRules.MaxBrush, 5, _pole.BrushRadius, v => _pole.BrushRadius = v, n => n.ToString());
        Amount("Stärke", 1, BuildRules.MaxStrength, 2, _pole.Strength, v => _pole.Strength = v, n => n.ToString());
        if (_pole.Brush == BrushKind.Cover) Stuff("Block", _pole.Block, id => _pole.Block = id);
    }

    private void FilePage()
    {
        string typed = _name is not null && IsInstanceValid(_name) ? _name.Text : "";
        var row = Row();
        row.AddChild(new Label { Text = "Name", VerticalAlignment = VerticalAlignment.Center });
        _name = new LineEdit { MaxLength = 40, Text = typed, CaretBlink = true, ContextMenuEnabled = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _name.TextChanged += _ => Unsure();
        row.AddChild(_name);
        var save = Row();
        Sure(save, "Auswahl speichern", "Überschreiben?", () => _desk.Store.Has(_name.Text), _client.Build.Box is not null, () => Files(_desk.SaveSelection(_name.Text)));
        Sure(save, "Zwischenablage speichern", "Überschreiben?", () => _desk.Store.Has(_name.Text), _client.Build.Stamp != 0, () => Files(_desk.Do(TemplateAct.Save, _name.Text)));
        _files = new VBoxContainer();
        _files.AddThemeConstantOverride("separation", 4);
        _page.AddChild(_files);
        ListFiles();
    }

    private void Files(string? said)
    {
        if (said is not null) Say(said);
        ListFiles();
    }

    /// <summary>Der Ordner hat sich geändert (gespeichert, gelöscht).</summary>
    public void ListFiles()
    {
        if (!IsOpen || _tab != 5 || _files is null || !IsInstanceValid(_files)) return;
        Empty(_files);
        var all = _desk.Store.List();
        if (all.Count == 0) _files.AddChild(new Label { Text = "Noch keine Vorlagen.", HorizontalAlignment = HorizontalAlignment.Center });
        foreach (var t in all)
        {
            var row = Line(_files, 8);
            var name = Speech.Own(new Label { Text = t.Name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, VerticalAlignment = VerticalAlignment.Center });
            row.AddChild(name);
            var size = Speech.Own(new Label { Text = t.Size is { } s ? $"{s.X} × {s.Y} × {s.Z}" : Lang.Say("nicht lesbar"), VerticalAlignment = VerticalAlignment.Center });
            size.AddThemeColorOverride("font_color", t.Size is null ? UiTheme.Warn : UiTheme.InkSoft);
            row.AddChild(size);
            Press(row, "Laden", () => Files(_desk.Do(TemplateAct.Load, t.Name))).Disabled = t.Size is null;
            Sure(row, "Löschen", "Wirklich löschen?", () => true, true, () => Files(_desk.Do(TemplateAct.Delete, t.Name)), t.Name);
        }
        Fit();
    }

    // ---------------- Stoffe wählen ----------------

    private void BuildPicker(VBoxContainer into)
    {
        _picker = new VBoxContainer { Visible = false };
        _picker.AddThemeConstantOverride("separation", 6);
        into.AddChild(_picker);
        var top = Line(_picker, 8);
        _search = new LineEdit { PlaceholderText = "Suchen", CaretBlink = true, ContextMenuEnabled = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _search.TextChanged += _ => ListStuff();
        _search.TextSubmitted += _ => { if (_cells.GetChildCount() > 0) Pick(Found().First()); };
        top.AddChild(_search);
        Press(top, "Zurück", () => { EndPicking(); Refresh(); });
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, CustomMinimumSize = new Vector2(Wide, 300), Name = "stoffe" };
        _picker.AddChild(scroll);
        _cells = new GridContainer { Columns = (Wide - 16) / (Hole + 4) };
        _cells.AddThemeConstantOverride("h_separation", 4);
        _cells.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_cells);
        _pickName = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(Wide, 0), ClipText = true };
        _picker.AddChild(_pickName);
    }

    private IEnumerable<ushort> Found()
    {
        string wanted = _search.Text.Trim();
        var found = BuildMaterials.All.Where(id => ItemCatalog.Matches(ItemRegistry.Get(id), wanted));
        if (wanted.Length > 0) found = found.OrderBy(id => Lang.Say(NameOf(id)) is var n && n.Equals(wanted, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1); // „Granit“ vor „Granitsand“
        return found.Take(MostCells);
    }

    private void StartPicking(Action<ushort> chosen)
    {
        _picking = chosen;
        _search.Text = "";
        (_picker.Visible, _scroll.Visible) = (true, false);
        ListStuff();
        Fit();
        _search.GrabFocus();
    }

    private void EndPicking()
    {
        _picking = null;
        (_picker.Visible, _scroll.Visible) = (false, true);
    }

    private void Pick(ushort id)
    {
        _picking?.Invoke(id);
        EndPicking();
        Refresh();
    }

    private void ListStuff()
    {
        Empty(_cells);
        int all = BuildMaterials.All.Count(id => ItemCatalog.Matches(ItemRegistry.Get(id), _search.Text));
        string rest = all == 0 ? "Nichts gefunden" : all > MostCells ? $"{MostCells} von {all}" : " ";
        _pickName.Text = rest;
        foreach (ushort id in Found())
        {
            var b = new Button { CustomMinimumSize = new Vector2(Hole, Hole), Name = $"stuff_{id}" };
            foreach (var (state, style) in new[] { ("normal", UiTheme.Slot), ("hover", UiTheme.SlotHover), ("focus", UiTheme.SlotHover), ("pressed", UiTheme.SlotSelected) }) b.AddThemeStyleboxOverride(state, style);
            b.AddChild(Picture(id, 7));
            string name = NameOf(id);
            b.MouseEntered += () => _pickName.Text = name;
            b.FocusEntered += () => _pickName.Text = name;
            b.MouseExited += () => _pickName.Text = rest;
            b.Pressed += () => Pick(id);
            _cells.AddChild(b);
        }
    }

    private static string NameOf(ushort id) => BlockRegistry.Get(id).Name;

    private static TextureRect Picture(ushort id, int margin)
    {
        var picture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: margin);
        picture.ShowIcon(BlockMaterials.Icon(id));
        return picture;
    }

    // ---------------- Zeilen ----------------

    private static HBoxContainer Line(Node into, int gap)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", gap);
        into.AddChild(row);
        return row;
    }

    private HBoxContainer Row() => Line(_page, 6);

    private static Button Press(Node into, string text, Action act)
    {
        var b = Speech.Sense(new Button { Text = text, Theme = UiTheme.Window, CustomMinimumSize = new Vector2(0, 32) }, "Bauen"); // „Laden“ ist hier ein Befehl, anderswo ein Vorgang
        b.Pressed += act;
        into.AddChild(b);
        return b;
    }

    private void Act(HBoxContainer row, string text, bool can, Func<BuildMsg> what)
    {
        var b = Press(row, text, () => Ask(what()));
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.Disabled = !can;
    }

    private readonly List<(Button Button, string Text)> _unsure = [];

    /// <summary>Was Dateien ersetzt oder löscht, fragt am Knopf selbst nach: Der zweite Druck gilt.</summary>
    private void Sure(HBoxContainer row, string text, string ask, Func<bool> asks, bool can, Action act, string of = "")
    {
        Button b = null!;
        string key = text + of;
        b = Press(row, text, () =>
        {
            if (asks() && _sure != key)
            {
                Unsure();
                (_sure, b.Text) = (key, ask);
                _unsure.Add((b, text));
                return;
            }
            Unsure();
            act();
        });
        b.SizeFlagsHorizontal = of.Length == 0 ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill;
        b.Disabled = !can;
    }

    private void Unsure()
    {
        _sure = "";
        foreach (var (b, text) in _unsure)
            if (IsInstanceValid(b)) b.Text = text;
        _unsure.Clear();
    }

    private void Stuff(string name, ushort now, Action<ushort> chosen)
    {
        var row = Line(_page, 10);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(6, 0) });
        row.AddChild(new Label { Text = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center });
        var b = Press(row, "", () => StartPicking(chosen));
        b.CustomMinimumSize = new Vector2(304, 40);
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        line.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: 4);
        line.AddThemeConstantOverride("separation", 8);
        b.AddChild(line);
        var hole = new Control { CustomMinimumSize = new Vector2(34, 32), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddChild(hole);
        hole.AddChild(Picture(now, 1));
        line.AddChild(new Label { Text = NameOf(now), VerticalAlignment = VerticalAlignment.Center, ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        row.AddChild(new Control { CustomMinimumSize = new Vector2(6, 0) });
    }

    private void Choice(string name, string[] steps, int normal, int now, Action<int> chosen) => Hang(new SettingRow(name, steps, normal), now, chosen);

    private void Switch(string name, bool now, bool normal, Action<bool> chosen) => Hang(new SettingRow(name, ["Aus", "An"], normal ? 1 : 0, isSwitch: true), now ? 1 : 0, v => chosen(v == 1));

    private void Amount(string name, int from, int to, int normal, int now, Action<int> chosen, Func<int, string> text) =>
        Hang(new SettingRow(name, [.. Enumerable.Range(from, to - from + 1).Select(text)], normal - from, isScale: true) { OwnValues = true }, Math.Clamp(now, from, to) - from, v => chosen(v + from));

    private void Hang(SettingRow row, int now, Action<int> chosen)
    {
        _page.AddChild(row);
        row.Show(now);
        row.Chosen += v =>
        {
            chosen(v);
            row.Show(v);
        };
    }

    /// <summary>Immer gleich hoch, damit beim Wechseln und wenn die Liste wächst nichts unter dem Zeiger wegrückt; auf kleinen Bildern niedriger. Was nicht passt, lässt sich rollen.</summary>
    private void Fit()
    {
        float room = Math.Max(150, _root.GetViewportRect().Size.Y - 252);
        _scroll.CustomMinimumSize = new Vector2(Math.Min(Wide, _root.GetViewportRect().Size.X - 70), Math.Min(Tall, room));
        _picker.GetNode<ScrollContainer>("stoffe").CustomMinimumSize = new Vector2(_scroll.CustomMinimumSize.X, Math.Min(Tall, room) - 70);
        _cells.Columns = Math.Max(1, (int)((_scroll.CustomMinimumSize.X - 14) / (Hole + 4)));
    }

    private static void Empty(Node node)
    {
        foreach (var c in node.GetChildren()) { node.RemoveChild(c); c.QueueFree(); }
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered) return;
        bool writing = _root.GetViewport().GuiGetFocusOwner() is LineEdit;
        bool escape = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape };
        if (!(escape || !writing && KeyMap.Closes(e, tool: true))) return;
        if (Picking)
        {
            EndPicking();
            Refresh();
        }
        else RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
