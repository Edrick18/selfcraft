using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Große Karte, Teil Marker und Erzproben: Fenster, Liste, Auswahl des Erzes und die Eingaben, die einem Marker gelten.</summary>
public partial class MapScreen
{
    private MapMarkPainter.BigView _big = null!;
    private MarkWindow? _markWindow;
    private Button _samplesButton = null!, _listButton = null!;
    private HFlowContainer _ores = null!;
    private Button[] _oreButtons = [];
    private Control _listBox = null!;
    private LineEdit _search = null!;
    private MarkList _list = null!;
    private int _marksVersion = -1, _overList;
    private double _listAge, _flash;
    private bool _narrow, _listWanted = true, _oreNames = true;
    private int _oreEdge = -1;

    /// <summary>So breit müssen das Fenster für die Liste und das Kartenfeld für die Namen der Erze sein. Darunter bliebe von der Karte kaum etwas übrig.</summary>
    private const float ListRoom = 900, OreNamesRoom = 840;

    /// <summary>Die Erze oben links: Abstand der Knöpfe, Platz links davon und rechts für den Nordzeiger, Größe ihrer Bilder.</summary>
    private const int OreGap = 3, OresLeft = 8, OresRight = 120, OreSign = 20;

    /// <summary>Das offene Markerfenster, die Liste und was hervorgehoben ist, für den Probelauf.</summary>
    public MarkWindow? MarkWindowForTest => _markWindow;
    public MarkList MarkListForTest => _list;
    public Control MapFieldForTest => _canvas;
    public LineEdit MarkSearchForTest => _search;
    public Button SamplesButtonForTest => _samplesButton;
    public Button MarkListButtonForTest => _listButton;
    public Button OreButtonForTest(int kind) => _oreButtons[kind + 1];

    partial void BuildMarks()
    {
        MapMarkPainter.Big = _big = new MapMarkPainter.BigView { Samples = GameSettings.MapSamples };
        _canvas.MouseExited += () =>
        {
            _big.HoverSample = null;
            if (_flash <= 0) _big.Hover = 0;
        };
        _tools.AddThemeConstantOverride("separation", 6);

        // Erzproben ein oder aus (gilt auch für die kleine Karte) und das Erz, das sie zeigen
        _samplesButton = new Button { Text = "Erzproben", ToggleMode = true, ButtonPressed = _big.Samples, FocusMode = Control.FocusModeEnum.None };
        _samplesButton.Toggled += on =>
        {
            GameSettings.MapSamples = _big.Samples = on;
            _big.HoverSample = null;
        };
        _tools.AddChild(_samplesButton);
        _tools.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        // die Erze liegen oben links auf dem Kartenfeld und brechen um, wenn es schmal ist; rechts bleibt Platz für den Nordzeiger
        _ores = new HFlowContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _ores.AddThemeConstantOverride("h_separation", OreGap);
        _ores.AddThemeConstantOverride("v_separation", OreGap);
        _ores.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        (_ores.OffsetLeft, _ores.OffsetTop, _ores.OffsetRight) = (OresLeft, 8, -OresRight);
        _canvas.AddChild(_ores);
        var group = new ButtonGroup();
        _oreButtons = new Button[OreScan.Kinds.Length + 1];
        for (int i = 0; i < _oreButtons.Length; i++)
        {
            int kind = i - 1;
            var b = _oreButtons[i] = new Button
            {
                Text = kind < 0 ? "Alle" : OreScan.Kinds[kind].Name, ToggleMode = true, ButtonGroup = group, ButtonPressed = kind < 0, FocusMode = Control.FocusModeEnum.None,
            };
            if (kind >= 0) b.Icon = MapMarkPainter.Sample([.. OreScan.Kinds.Select(_ => (byte)OreTraces.MaxLevel)], kind, OreSign);
            b.AddThemeFontSizeOverride("font_size", 14);
            b.Pressed += () => _big.Ore = kind;
            _ores.AddChild(b);
        }
        _listButton = new Button { Text = "Marker", ToggleMode = true, ButtonPressed = true, FocusMode = Control.FocusModeEnum.None, Icon = MapMarkPainter.Icon(MarkIcon.Pin, MarkRules.ColorOf(MarkIcon.Pin), 20) };
        _listButton.Toggled += on => _listBox.Visible = on;
        _tools.AddChild(_listButton);

        // die Liste
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        _side.AddChild(_listBox = box);
        _search = new LineEdit { PlaceholderText = "Suchen", ClearButtonEnabled = true, MaxLength = MapMark.MaxName };
        _search.TextChanged += _ => FillList();
        box.AddChild(_search);
        var sheet = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(8));
        box.AddChild(sheet);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sheet.AddChild(scroll);
        _list = new MarkList { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.Chosen += m =>
        {
            GoTo(m.X + 0.5, m.Z + 0.5);
            _flash = 1.5;
            _big.Hover = m.Id;
        };
        _list.EditRequested += m =>
        {
            GoTo(m.X + 0.5, m.Z + 0.5);
            OpenMarkWindow(m);
        };
        scroll.AddChild(_list);
        scroll.GetVScrollBar().ValueChanged += _ => _list.QueueRedraw();
    }

    partial void OpenMarks()
    {
        _marksVersion = -1;
        _search.Text = "";
    }

    partial void CloseMarks()
    {
        CloseMarkWindow();
        (_big.Hover, _big.HoverSample, _flash) = (0, null, 0);
    }

    partial void StepMarks(double delta)
    {
        FoldForWidth();
        _listAge += delta;
        if (_marksVersion != _client.MarksVersion || _listAge > 0.5) FillList(); // auch wer läuft, sieht die Entfernungen
        if (_flash > 0 && (_flash -= delta) <= 0) _big.Hover = 0;
        int over = _listBox.Visible ? _list.Hover : 0;
        if (over != 0) _big.Hover = over;
        else if (_overList != 0 && _flash <= 0) _big.Hover = 0; // die Maus hat die Liste verlassen
        _overList = over;
        _ores.Visible = _big.Samples && _client.Samples.Count > 0; // ohne Proben gibt es nichts auszuwählen
        if (_markWindow is { } w)
        {
            // der Server kann den Marker inzwischen weggenommen haben (Karte verboten, neuer Todesort)
            if (!_client.MapAllowed || w.Draft.Id != 0 && _client.Marks.All(m => m.Id != w.Draft.Id)) CloseMarkWindow();
            else _big.Draft = w.Draft;
        }
    }

    /// <summary>
    /// In einem schmalen Fenster ist die Liste erst einmal zu (der Knopf öffnet sie), und die Erze zeigen nur ihre Farbe; der Name steht dann an der
    /// Maus. Wird das Fenster wieder breit, kommt beides zurück.
    /// </summary>
    private void FoldForWidth()
    {
        bool narrow = _frame.Size.X < ListRoom;
        if (narrow != _narrow)
        {
            _narrow = narrow;
            if (narrow) _listWanted = _listButton.ButtonPressed;
            _listButton.ButtonPressed = !narrow && _listWanted;
        }
        bool names = _canvas.Size.X >= OreNamesRoom;
        int edge = names ? -1 : SlimEdge(_canvas.Size.X - OresLeft - OresRight - _oreButtons[0].Size.X);
        if (names == _oreNames && edge == _oreEdge) return;
        (_oreNames, _oreEdge) = (names, edge);
        for (int kind = 0; kind < OreScan.Kinds.Length; kind++)
        {
            var b = _oreButtons[kind + 1];
            (b.Text, b.TooltipText) = names ? (OreScan.Kinds[kind].Name, "") : ("", OreScan.Kinds[kind].Name);
            Slim(b, edge);
        }
    }

    /// <summary>
    /// Rand links und rechts vom Bild, mit dem alle Erze auf <paramref name="room"/> Pixeln in einer Reihe stehen: höchstens 7, und schmaler, wenn das Fenster
    /// klein ist oder Erze dazukommen.
    /// </summary>
    private static int SlimEdge(float room) => Math.Clamp(((int)room / OreScan.Kinds.Length - OreGap - OreSign) / 2, 2, 7);

    /// <summary>Ohne Namen genügt ein schmaler Rand (<see cref="SlimEdge"/>), sonst passen die Erze im kleinsten Fenster nicht in eine Reihe; unter 0 gilt der gewohnte.</summary>
    private static void Slim(Button b, int edge)
    {
        foreach (string state in (string[])["normal", "hover", "pressed", "hover_pressed"])
        {
            b.RemoveThemeStyleboxOverride(state);
            if (edge < 0) continue;
            var box = (StyleBox)b.GetThemeStylebox(state).Duplicate();
            (box.ContentMarginLeft, box.ContentMarginRight) = (edge, edge);
            b.AddThemeStyleboxOverride(state, box);
        }
    }

    private void FillList()
    {
        (_marksVersion, _listAge) = (_client.MarksVersion, 0);
        var (x, z, _) = Me();
        _list.Fill(_client, x, z, _search.Text);
    }

    // ---------------- Fenster ----------------

    private void OpenMarkWindow(MapMark mark)
    {
        CloseMarkWindow();
        var w = _markWindow = new MarkWindow(mark, MarkRules.Plain(_client.Marks).Name);
        w.Saved += m =>
        {
            if (m.Id == 0) _client.AddMark(m.X, m.Y, m.Z, m.Name, m.Rgb, m.Icon, m.Pinned);
            else _client.ChangeMark(m);
            CloseMarkWindow();
        };
        w.Deleted += () =>
        {
            _client.RemoveMark(w.Draft);
            CloseMarkWindow();
        };
        w.Dismissed += CloseMarkWindow;
        _big.Draft = mark;
        _root.AddChild(w);
        // neben den Marker, ganz auf den Bildschirm
        w.ResetSize();
        var size = w.GetCombinedMinimumSize();
        var at = _canvas.GlobalPosition + View.ToScreen(mark.X + 0.5, mark.Z + 0.5);
        var screen = _root.Size;
        float left = at.X + 28 + size.X <= screen.X - 8 ? at.X + 28 : at.X - 28 - size.X;
        w.GlobalPosition = new Vector2(Math.Clamp(left, 8, Math.Max(8, screen.X - size.X - 8)), Math.Clamp(at.Y - size.Y / 2, 8, Math.Max(8, screen.Y - size.Y - 8))).Round();
    }

    private void CloseMarkWindow()
    {
        _big.Draft = null;
        if (_markWindow is not { } w) return;
        _markWindow = null;
        w.QueueFree();
    }

    /// <summary>Höhe des Bodens dort, wenn die Gegend geladen ist; sonst der Meeresspiegel (auf der Karte zählt sie nicht).</summary>
    private int GroundAt(int x, int z)
    {
        for (int y = WorldConstants.WorldHeight - 1; y > 0; y--)
            if (_client.World.GetBlock(x, y, z) != BlockIds.Air) return y;
        return WorldConstants.SeaLevel;
    }

    // ---------------- Eingaben ----------------

    /// <summary>
    /// Bekommt jede Eingabe auf dem Kartenfeld zuerst (Maus in Koordinaten des Feldes, passend zu <paramref name="view"/>) und dazu Esc.
    /// Wahr: erledigt, die Karte selbst tut nichts mehr damit.
    /// </summary>
    private bool MarkInput(InputEvent e, MapView view)
    {
        if (!MouseCapture.Accepts(e)) return false;
        switch (e)
        {
            case InputEventKey: // Esc: erst das Fenster, dann das Suchfeld, dann die Karte
                if (_markWindow is not null) CloseMarkWindow();
                else if (_search.HasFocus())
                {
                    _search.Text = "";
                    FillList();
                    _search.ReleaseFocus();
                }
                else return false;
                return true;
            case InputEventMouseMotion m:
                if (_flash <= 0) _big.Hover = MapMarkPainter.MarkAt(m.Position, view, _client)?.Id ?? 0;
                _big.HoverSample = _big.Hover == 0 ? MapMarkPainter.SampleAt(m.Position, view, _client) : null;
                return false;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }:
                _search.ReleaseFocus();
                _flash = 0;
                if (_markWindow is null) return false;
                CloseMarkWindow();
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } b:
                if (!_client.MapAllowed) return true;
                _search.ReleaseFocus();
                if (MapMarkPainter.MarkAt(b.Position, view, _client) is { } there) OpenMarkWindow(there);
                else
                {
                    var (x, z) = view.ToWorld(b.Position);
                    var at = new Vec3d(x, 0, z).ToBlockPos();
                    OpenMarkWindow(new MapMark(0, at.X, GroundAt(at.X, at.Z), at.Z, "", MarkRules.ColorOf(MarkIcon.Pin), MarkIcon.Pin, false));
                }
                return true;
            default:
                return false;
        }
    }
}
