using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die große Karte (Taste M): ziehen verschiebt, das Mausrad zoomt auf den Mauszeiger, die Knöpfe unten stellen Größe und Zoom beider Karten ein.
/// Esc nimmt sie selbst an, M kommt über die Spielsitzung (in einem Textfeld ist M nur ein Buchstabe). Das Spiel läuft darunter weiter.
/// </summary>
public partial class MapScreen : CanvasLayer
{
    private readonly GameClient _client;
    private readonly MapSheets _sheets;
    private double _centerX, _centerZ, _scale, _zoom; // _zoom: wohin der Maßstab weich läuft
    private Vector2 _anchor;                          // Stelle im Feld, die beim Zoomen stehen bleibt
    private bool _dragging;

    private Control _root = null!;
    private PanelContainer _frame = null!;
    /// <summary>Das Feld, auf dem die Karte liegt.</summary>
    private Control _canvas = null!;
    private MapSurface _surface = null!;
    /// <summary>Zeile über dem Kartenfeld für Auswahlen und Knöpfe.</summary>
    private HBoxContainer _tools = null!;
    /// <summary>Platz rechts neben dem Kartenfeld (leer nimmt er keinen).</summary>
    private VBoxContainer _side = null!;
    private Label _place = null!, _zoomText = null!, _windowText = null!;
    private Button _miniButton = null!;
    private Control _miniSettings = null!;

    public MapScreen(GameClient client, MapSheets sheets)
    {
        _client = client;
        _sheets = sheets;
        _scale = _zoom = GameSettings.MapZoom;
        Layer = 7; // über Inventar (5) und Vorlagenwahl (6), unter Pausenmenü (10) und Lexikon (11)
    }

    /// <summary>Esc oder „Schließen“: die Spielsitzung schließt und fängt die Maus wieder ein.</summary>
    public event Action? CloseRequested;

    /// <summary>An der kleinen Karte wurde etwas verstellt: Sie zeigt sich kurz, auch wenn die große darüberliegt.</summary>
    public event Action? MiniChanged;

    /// <summary>Wo man steht und wohin man schaut.</summary>
    public Func<(double X, double Z, float Yaw)> Me { get; set; } = () => default;

    /// <summary>Die Mitspieler, die gerade in der Nähe sind.</summary>
    public Func<IEnumerable<(Vec3d At, float Yaw, string Name)>> Others { get; set; } = () => [];

    /// <summary>Höhe des Bodens an dieser Stelle, falls erkundet.</summary>
    public Func<int, int, int?> HeightAt { get; set; } = (_, _) => null;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört die Karte nicht auf Esc.</summary>
    public bool Covered { get; set; }

    /// <summary>Den Ausschnitt auf ein Pergament zeichnen (content/Writing.Studio.cs).</summary>
    public event Action? DrawRequested;

    /// <summary>Der Ausschnitt, der gerade zu sehen ist.</summary>
    public MapView View => new(_centerX, _centerZ, _scale, _canvas.Size);

    /// <summary>Das Fenster und das Kartenfeld darin auf dem Bildschirm (für den Probelauf).</summary>
    public (Rect2 Window, Rect2 Field) Places => (_frame.GetGlobalRect(), _canvas.GetGlobalRect());

    /// <summary>Was unten rechts auf der Karte zur Stelle unter der Maus steht (für den Probelauf).</summary>
    public string PlaceText => _place.Text;

    // Haken für den Teil Marker (MapScreen.Marks.cs); nicht ausgefüllt fallen sie weg
    partial void BuildMarks();
    partial void OpenMarks();
    partial void CloseMarks();
    partial void StepMarks(double delta);

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        _frame = new PanelContainer();
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(_frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _frame.AddChild(box);
        BuildTitleBar(box);
        var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        box.AddChild(row);
        var pit = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(4));
        row.AddChild(pit);
        _canvas = new Control { ClipContents = true };
        _canvas.Draw += DrawSigns;
        _canvas.GuiInput += CanvasInput;
        _canvas.MouseExited += () => _place.Text = "";
        pit.AddChild(_canvas);
        _canvas.AddChild(_surface = new MapSurface(_sheets));
        _canvas.AddChild(_place = new Label { HorizontalAlignment = HorizontalAlignment.Right, GrowHorizontal = Control.GrowDirection.Begin, GrowVertical = Control.GrowDirection.Begin });
        _place.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        (_place.OffsetLeft, _place.OffsetRight) = (-20, -20);
        (_place.OffsetTop, _place.OffsetBottom) = (-9, -9);
        MapSigns.Style(_place, 15);
        _side = new VBoxContainer();
        row.AddChild(_side);
        BuildSettings(box);
        BuildMarks();
    }

    // ---------------- Aufbau ----------------

    private static Button Small(string text, string tip, Action pressed, int width = 30)
    {
        var b = new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(width, 30) };
        b.Pressed += pressed;
        return b;
    }

    private void BuildTitleBar(Control parent)
    {
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        parent.AddChild(plate);
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 30) };
        row.AddThemeConstantOverride("separation", 10);
        plate.AddChild(row);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) }); // Platz neben den Eisenbändern
        var title = new Label { Text = "Karte", VerticalAlignment = VerticalAlignment.Center };
        UiTheme.Burn(title, 23);
        row.AddChild(title);
        row.AddChild(new Control());
        _tools = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(_tools);
        row.AddChild(Small("Zeichnen", "Diesen Ausschnitt als Landkarte zeichnen: leeres Pergament in der Hand, Tinte und Feder in der Nebenhand", () => DrawRequested?.Invoke(), 88));
        row.AddChild(Small("Zu mir", "Die eigene Stelle in die Mitte holen", CenterOnMe, 76));
        row.AddChild(Small("Schließen", "", () => CloseRequested?.Invoke(), 96));
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
    }

    private void BuildSettings(Control parent)
    {
        // Drei Gruppen nebeneinander; in einem schmalen Fenster rutscht die letzte in eine zweite Zeile
        var rows = new HFlowContainer { CustomMinimumSize = new Vector2(0, 30), Alignment = FlowContainer.AlignmentMode.End };
        rows.AddThemeConstantOverride("h_separation", 18);
        rows.AddThemeConstantOverride("v_separation", 6);
        parent.AddChild(rows);
        HBoxContainer settings = null!;
        void Group()
        {
            settings = new HBoxContainer();
            settings.AddThemeConstantOverride("separation", 5);
            rows.AddChild(settings);
        }

        Label Text(string text, int width = 0, bool centered = false)
        {
            var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(width, 0) };
            if (centered) l.HorizontalAlignment = HorizontalAlignment.Center;
            else l.AddThemeColorOverride("font_color", UiTheme.LightSoft);
            settings.AddChild(l);
            return l;
        }

        Group();
        Text("Zoom");
        settings.AddChild(Small("−", "Weiter weg", () => ZoomBy(-1, _canvas.Size / 2)));
        _zoomText = Text("", 54, true);
        settings.AddChild(Small("+", "Näher heran", () => ZoomBy(1, _canvas.Size / 2)));
        Group();
        Text("Fenster");
        settings.AddChild(Small("−", "Kleineres Fenster", () => ResizeWindow(-1)));
        _windowText = Text("", 48, true);
        settings.AddChild(Small("+", "Größeres Fenster", () => ResizeWindow(1)));
        Group();
        _miniButton = new Button
        {
            Text = "Kleine Karte", TooltipText = "Kleine Karte ein oder aus (F6)", ToggleMode = true, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 30),
        };
        _miniButton.Toggled += on => ChangeMini(() => GameSettings.MiniMapShown = on);
        settings.AddChild(_miniButton);
        var mini = settings;
        settings = new HBoxContainer();
        settings.AddThemeConstantOverride("separation", 5);
        mini.AddChild(_miniSettings = settings);
        Text("Größe");
        settings.AddChild(Small("−", "Kleinere kleine Karte", () => ChangeMini(() => GameSettings.MiniMapSize -= MapRules.MiniSizeStep)));
        settings.AddChild(Small("+", "Größere kleine Karte", () => ChangeMini(() => GameSettings.MiniMapSize += MapRules.MiniSizeStep)));
        Text("Zoom");
        settings.AddChild(Small("−", "Kleine Karte: weiter weg", () => ChangeMini(() => GameSettings.MiniMapZoom /= MapRules.ZoomStep)));
        settings.AddChild(Small("+", "Kleine Karte: näher heran", () => ChangeMini(() => GameSettings.MiniMapZoom *= MapRules.ZoomStep)));
    }

    /// <summary>An der kleinen Karte etwas verstellen; sie zeigt sich dabei.</summary>
    public void ChangeMini(Action change)
    {
        change();
        MiniChanged?.Invoke();
        ShowSettings();
    }

    private void ShowSettings()
    {
        _zoomText.Text = $"{_zoom * 100:0} %";
        _windowText.Text = $"{GameSettings.MapWindow} %";
        _miniButton.SetPressedNoSignal(GameSettings.MiniMapShown);
        _miniSettings.Visible = GameSettings.MiniMapShown;
    }

    // ---------------- Öffnen, verschieben, zoomen ----------------

    /// <summary>Karte öffnen, der eigene Standort in der Mitte.</summary>
    public void Open()
    {
        _scale = _zoom = GameSettings.MapZoom;
        _root.Visible = true;
        FitWindow();
        ShowSettings();
        CenterOnMe();
        OpenMarks();
    }

    public void Close()
    {
        if (!IsOpen) return;
        CloseMarks();
        GameSettings.MapZoom = _zoom;
        _dragging = false;
        _place.Text = "";
        _root.Visible = false;
    }

    public void CenterOnMe()
    {
        var (x, z, _) = Me();
        GoTo(x, z);
    }

    /// <summary>Diesen Ort der Welt in die Mitte holen.</summary>
    public void GoTo(double x, double z)
    {
        (_centerX, _centerZ) = (x, z);
        _anchor = _canvas.Size / 2; // läuft gerade ein Zoom, dann ab jetzt auf die neue Mitte
        _canvas.QueueRedraw();
    }

    /// <summary>Um so viele Rasten näher heran; die Stelle <paramref name="at"/> des Felds bleibt dabei stehen.</summary>
    public void ZoomBy(double steps, Vector2 at)
    {
        _anchor = at;
        _zoom = MapRules.ClampZoom(_zoom * Math.Pow(MapRules.ZoomStep, steps));
        GameSettings.MapZoom = _zoom;
        ShowSettings();
    }

    /// <summary>Sofort auf diesen Zoom, ohne weichen Übergang (für den Probelauf).</summary>
    public void SetZoom(double zoom)
    {
        _scale = _zoom = MapRules.ClampZoom(zoom);
        ShowSettings();
    }

    private void ResizeWindow(int steps)
    {
        GameSettings.MapWindow += steps * MapRules.WindowStep;
        FitWindow();
        ShowSettings();
    }

    /// <summary>Das Fenster nimmt den eingestellten Anteil des Bildschirms ein.</summary>
    public void FitWindow()
    {
        var size = (_root.GetViewportRect().Size * GameSettings.MapWindow / 100f).Floor();
        if (_frame.CustomMinimumSize == size) return;
        _frame.CustomMinimumSize = size;
        _frame.ResetSize();
        ShowSettings();
    }

    private void StepZoom(double delta)
    {
        if (_scale == _zoom) return;
        var (x, z) = View.ToWorld(_anchor);
        double next = _zoom + (_scale - _zoom) * Math.Exp(-delta * 16);
        _scale = Math.Abs(next / _zoom - 1) < 0.002 ? _zoom : next;
        _centerX = x - (_anchor.X - _canvas.Size.X / 2) / _scale;
        _centerZ = z - (_anchor.Y - _canvas.Size.Y / 2) / _scale;
    }

    // ---------------- Zeichnen ----------------

    private void DrawSigns()
    {
        var view = View;
        MapMarkPainter.Draw(_canvas, view, _client, false);
        foreach (var (at, yaw, name) in Others())
        {
            var p = view.ToScreen(at.X, at.Z);
            if (new Rect2(Vector2.Zero, view.Size).Grow(30).HasPoint(p)) MapSigns.Other(_canvas, p, yaw, 5.5f, name);
        }
        var (x, z, mine) = Me();
        MapSigns.Me(_canvas, view.ToScreen(x, z), mine, 12);
        MapSigns.Compass(_canvas, new Vector2(view.Size.X - 58, 72), 38);
        MapSigns.Scale(_canvas, new Vector2(20, view.Size.Y - 18), view.Scale);
    }

    /// <summary>Stelle unter der Maus, falls die Welt Koordinaten zeigt.</summary>
    private void ShowPlace(Vector2 at)
    {
        if (!_client.MapCoordinates)
        {
            _place.Text = "";
            return;
        }
        var (x, z) = View.ToWorld(at);
        int bx = (int)Math.Floor(x), bz = (int)Math.Floor(z);
        string height = HeightAt(bx, bz) is { } y ? $"   Höhe {y}" : "";
        _place.Text = $"X {bx}   Z {bz}{height}";
    }

    private void CanvasInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (e is InputEventMouseMotion over) ShowPlace(over.Position);
        if (MarkInput(e, View))
        {
            _canvas.QueueRedraw();
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b:
                _dragging = b.Pressed;
                _canvas.MouseDefaultCursorShape = b.Pressed ? Control.CursorShape.Drag : Control.CursorShape.Arrow;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                double steps = wheel.Factor > 0 ? wheel.Factor : 1; // feine Räder und Tastfelder melden Bruchteile
                ZoomBy(wheel.ButtonIndex == MouseButton.WheelUp ? steps : -steps, wheel.Position);
                break;
            case InputEventMouseMotion m when _dragging:
                GoTo(_centerX - m.Relative.X / _scale, _centerZ - m.Relative.Y / _scale);
                _anchor = m.Position;
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        FitWindow(); // folgt auch der Größe des Spielfensters
        StepZoom(delta);
        StepMarks(delta);
        var view = View;
        _sheets.Need(view, true);
        _surface.Show(view, _client.MapColor ? MapLook.Color : MapLook.Parchment);
        _canvas.QueueRedraw();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || Covered || !MouseCapture.Accepts(e)) return;
        if (e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
        if (!MarkInput(e, View)) CloseRequested?.Invoke();
        GetViewport().SetInputAsHandled();
    }
}
