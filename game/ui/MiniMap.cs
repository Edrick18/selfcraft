using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die kleine Karte oben rechts in der Ecke (Taste F6), man selbst in der Mitte. Größe und Zoom kommen aus <see cref="GameSettings"/>; wird daran
/// gestellt, kommt sie kurz nach vorn und nimmt dann auch Mausrad und Knöpfe an.
/// </summary>
public partial class MiniMap : CanvasLayer
{
    private const int Edge = 10, Frame = 6;

    private const int PlainLayer = 2, FrontLayer = 12;

    private readonly GameClient _client;
    private readonly MapSheets _sheets;
    private PanelContainer _box = null!;
    private Control _canvas = null!, _buttons = null!;
    private MapSurface _surface = null!;
    private double _scale, _front;

    public MiniMap(GameClient client, MapSheets sheets)
    {
        _client = client;
        _sheets = sheets;
        _scale = GameSettings.MiniMapZoom;
        Layer = PlainLayer;
    }

    /// <summary>Wo man steht und wohin man schaut.</summary>
    public Func<(double X, double Z, float Yaw)> Me { get; set; } = () => default;

    /// <summary>Die Mitspieler, die gerade in der Nähe sind.</summary>
    public Func<IEnumerable<(Vec3d At, float Yaw, string Name)>> Others { get; set; } = () => [];

    /// <summary>Sagt der Anzeige, wo die Karte liegt (leer: sie ist aus), und erfährt, ab welcher Höhe unter ihr und der Zeile darunter wieder Platz ist.</summary>
    public Func<Rect2, float> MakeRoom { get; set; } = map => map.End.Y;

    /// <summary>
    /// Wo die große Karte liegt, leer: Sie ist zu. Läge die kleine halb darunter, verschwindet sie solange. Beim Verstellen kommt sie trotzdem kurz
    /// nach vorn, nimmt dann aber keine Maus an: Darunter liegen Knöpfe der großen.
    /// </summary>
    public Func<Rect2> BigMap { get; set; } = () => default;

    /// <summary>Die Oberfläche ist ausgeblendet (F4): auch die Karte am Rand.</summary>
    public bool Away { get; set; }

    /// <summary>Ist die Maus frei (Alt halten)? Dann nimmt die kleine Karte Klick und Rad an.</summary>
    public bool PointerMode { get; set; }

    /// <summary>Mit freiem Zeiger angeklickt: die große Karte öffnen.</summary>
    public event Action? Clicked;

    public bool Covers(Vector2 at) => _box.Visible && _box.GetGlobalRect().HasPoint(at);

    /// <summary>Im Pausenmenü ist die Seite „Karte“ offen: Solange bleibt die kleine Karte vorn.</summary>
    public bool KeepInFront { get; set; }

    public bool Shown
    {
        get => GameSettings.MiniMapShown;
        set => GameSettings.MiniMapShown = value;
    }

    /// <summary>Wo sie auf dem Bildschirm liegt (für den Probelauf); leer, wenn sie aus ist.</summary>
    public Rect2 Place => _box.Visible ? _box.GetGlobalRect() : default;

    public override void _Ready()
    {
        _box = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Window };
        _box.AddThemeStyleboxOverride("panel", UiTheme.MapBorder(Frame));
        AddChild(_box);
        _canvas = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _canvas.Draw += DrawSigns;
        _canvas.GuiInput += CanvasInput;
        _box.AddChild(_canvas);
        _canvas.AddChild(_surface = new MapSurface(_sheets));

        var row = new HBoxContainer { Visible = false, Theme = UiTheme.Window };
        row.AddThemeConstantOverride("separation", 4);
        void Add(string text, string tip, Action change)
        {
            var b = new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 28) };
            b.Pressed += () =>
            {
                change();
                ComeForward();
            };
            row.AddChild(b);
        }
        void Say(string text) => row.AddChild(new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, Theme = UiTheme.OverWorld });
        Say("Größe");
        Add("−", "Kleiner", () => GameSettings.MiniMapSize -= MapRules.MiniSizeStep);
        Add("+", "Größer", () => GameSettings.MiniMapSize += MapRules.MiniSizeStep);
        Say(" Zoom");
        Add("−", "Weiter weg", () => ZoomBy(-1));
        Add("+", "Näher heran", () => ZoomBy(1));
        AddChild(_buttons = row);
    }

    public static void ZoomBy(int steps) => GameSettings.MiniMapZoom *= Math.Pow(MapRules.ZoomStep, steps);

    /// <summary>Für ein paar Sekunden vor alle Fenster, damit man sieht, was man verstellt.</summary>
    public void ComeForward() => _front = 3;

    private void CanvasInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (PointerMode && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            _canvas.AcceptEvent();
            Clicked?.Invoke();
            return;
        }
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel) return;
        ZoomBy(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
        ComeForward();
        _canvas.AcceptEvent();
    }

    private void DrawSigns()
    {
        var view = View();
        MapMarkPainter.Draw(_canvas, view, _client, true);
        var field = new Rect2(Vector2.Zero, view.Size);
        foreach (var (at, yaw, _) in Others())
        {
            var p = view.ToScreen(at.X, at.Z);
            if (field.HasPoint(p)) MapSigns.Other(_canvas, p, yaw, 4, null);
        }
        MapSigns.Me(_canvas, view.Size / 2, Me().Yaw, 8.5f);
        MapSigns.North(_canvas, new Vector2(view.Size.X / 2, 4));
    }

    private MapView View()
    {
        var (x, z, _) = Me();
        return new MapView(x, z, _scale, _canvas.Size);
    }

    private RealDelta _clock;

    public override void _Process(double delta)
    {
        delta = _clock.Of(delta); // auch in der Pause, neben der Seite „Karte“
        // Auf einem kleinen Spielfenster lässt sie den Platz in der Mitte und unten frei
        var screen = GetViewport().GetVisibleRect().Size;
        float side = MathF.Floor(Math.Min(GameSettings.MiniMapSize, Math.Min(screen.X * 0.30f, screen.Y * 0.55f))) + 2 * Frame;
        var place = new Rect2(screen.X - Edge - side, Edge, side, side);

        _front = Math.Max(0, _front - delta);
        var big = BigMap();
        bool shown = Shown && !Away && _client.MapAllowed && (_front > 0 || !big.Intersects(place));
        bool front = shown && (KeepInFront || _front > 0), hands = front && !big.HasArea();
        if (_box.Visible != shown) _box.Visible = shown;
        int layer = front ? FrontLayer : PlainLayer;
        if (Layer != layer) Layer = layer;
        if (_buttons.Visible != hands) _buttons.Visible = hands;
        var filter = hands || PointerMode ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (_canvas.MouseFilter != filter) _canvas.MouseFilter = filter;
        if (!shown)
        {
            _scale = GameSettings.MiniMapZoom;
            MakeRoom(default);
            return;
        }

        _box.Size = place.Size;
        _box.Position = place.Position;
        float below = MakeRoom(place);
        if (hands)
        {
            _buttons.Position = new Vector2(screen.X - Edge - _buttons.Size.X, below + 4);
            var mouse = Pad.PadDriver.PointerOnScreen ?? _box.GetGlobalMousePosition();
            if (!MouseCapture.Virtual && (_box.GetGlobalRect().HasPoint(mouse) || _buttons.GetGlobalRect().HasPoint(mouse))) ComeForward(); // solange die Maus darauf ist
        }

        double wish = GameSettings.MiniMapZoom;
        _scale = Math.Abs(_scale / wish - 1) < 0.002 ? wish : wish + (_scale - wish) * Math.Exp(-delta * 16);
        var view = View();
        _sheets.Need(view, false);
        _surface.Show(view, _client.MapColor ? MapLook.Color : MapLook.Parchment);
        _canvas.QueueRedraw();
    }
}
