using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Auswahlrad der Gesten: Taste halten, mit der Maus in die Richtung zeigen und loslassen. Wer die Taste nur antippt, behält das Rad offen und wählt mit
/// Klick, Zifferntaste oder den Pfeiltasten und Enter. In der Mitte macht die eigene Figur vor, was gewählt würde.
/// </summary>
public partial class GestureWheel : CanvasLayer
{
    /// <summary>Kürzer gehalten ist angetippt (Sekunden).</summary>
    private const double Tap = 0.25;

    private const float RadiusX = 274, RadiusY = 212, Dead = 56, PlateWide = 178, PlateHigh = 44;
    private static readonly Vector2 Middle = new(206, 286);

    private readonly GameClient _client;
    private readonly Button[] _plates = new Button[Gestures.All.Length];
    private Control _root = null!, _wheel = null!;
    private FigureView? _figure;
    private int _at = -1;
    private double _open;
    private bool _held;

    public GestureWheel(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public event Action<Gesture>? Chosen;

    /// <summary>Das Rad ist zu; die Spielsitzung fängt die Maus wieder ein.</summary>
    public event Action? Closed;

    public bool IsOpen => _root is { Visible: true };

    /// <summary>Die Fläche, die das Rad einnimmt (für den Probelauf: Sie muss ganz im Bild liegen).</summary>
    public Control Wheel => _wheel;

    public Button Plate(Gesture gesture) => _plates[Array.FindIndex(Gestures.All, g => g.Gesture == gesture)];

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Planks };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _wheel = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(2 * RadiusX + PlateWide, 2 * RadiusY + PlateHigh) };
        _root.AddChild(_wheel);
        for (int i = 0; i < _plates.Length; i++)
        {
            int k = i;
            var plate = _plates[i] = new Button { Text = Gestures.All[i].Name, Size = new Vector2(PlateWide, PlateHigh), FocusMode = Control.FocusModeEnum.None, ToggleMode = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            plate.AddThemeFontSizeOverride("font_size", 17);
            plate.AddThemeColorOverride("font_pressed_color", UiTheme.Burnt); // auf dem hellen Brett
            var key = Speech.Own(new Label { Text = (i + 1).ToString(), MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(9, 12) });
            key.AddThemeFontSizeOverride("font_size", 12);
            key.AddThemeColorOverride("font_color", UiTheme.LightSoft);
            plate.AddChild(key);
            _wheel.AddChild(plate);
        }
        _root.Resized += Arrange;
    }

    private void Arrange()
    {
        _wheel.Size = _wheel.CustomMinimumSize;
        float fits = Math.Min(1, Math.Min((_root.Size.X - 16) / _wheel.Size.X, (_root.Size.Y - 16) / _wheel.Size.Y));
        _wheel.Scale = Vector2.One * fits;
        _wheel.Position = ((_root.Size - _wheel.Size * fits) / 2).Round();
        var middle = _wheel.Size / 2;
        for (int i = 0; i < _plates.Length; i++)
        {
            float turn = Mathf.Tau * i / _plates.Length;
            var at = middle + new Vector2(Mathf.Sin(turn) * RadiusX, -Mathf.Cos(turn) * RadiusY);
            _plates[i].Position = (at - new Vector2(PlateWide, PlateHigh) / 2).Round();
        }
        if (_figure is not null) (_figure.Size, _figure.Position) = (Middle, (middle - Middle / 2).Round());
    }

    public void Open()
    {
        if (IsOpen) return;
        if (_figure is null) _wheel.AddChild(_figure = new FigureView(GameSettings.Look));
        _figure.Wear([.. _client.Armor.Select(Outfit.WornId)], ArmorRules.Parts(_client.Armor, _client.Builds));
        (_open, _held) = (0, !PadDriver.Active); // am Gamepad bleibt es offen: Der Stick zeigt, A wählt
        _root.Visible = true;
        Arrange();
        Point(-1);
    }

    public void Close()
    {
        if (!IsOpen) return;
        _root.Visible = false;
        Closed?.Invoke();
    }

    private void Choose(int index)
    {
        Close();
        if (index >= 0 && index < Gestures.All.Length) Chosen?.Invoke(Gestures.All[index].Gesture);
    }

    /// <summary>Die Geste, auf die gerade gezeigt wird; −1: keine.</summary>
    private void Point(int index)
    {
        _at = index;
        for (int i = 0; i < _plates.Length; i++) _plates[i].SetPressedNoSignal(i == index);
    }

    /// <summary>Vor der Mitte zählt nur die Richtung, so weit draußen die Maus auch steht.</summary>
    private int Toward(Vector2 mouse)
    {
        var way = (mouse - _wheel.Position) / _wheel.Scale.X - _wheel.Size / 2;
        way.X *= RadiusY / RadiusX;
        if (way.Length() < Dead) return -1;
        float turn = Mathf.PosMod(Mathf.Atan2(way.X, -way.Y), Mathf.Tau);
        return Mathf.RoundToInt(turn / Mathf.Tau * _plates.Length) % _plates.Length;
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        _open += delta;
        _figure!.Demonstrate(_at >= 0 ? Gestures.All[_at].Gesture : Gesture.None, delta);
        if (!_held || KeyMap.Held(GameAction.Gestures)) return;
        _held = false;
        if (_at >= 0) Choose(_at);
        else if (_open >= Tap) Close();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || !MouseCapture.Accepts(e)) return;
        if (e is InputEventMouseMotion motion)
        {
            Point(Toward(motion.Position));
            return;
        }
        if (e is InputEventMouseButton { Pressed: true } click)
        {
            if (click.ButtonIndex == MouseButton.Left) Choose(Toward(click.Position)); // in die Mitte: keine
            else if (click.ButtonIndex == MouseButton.Right) Close();
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            int number = KeyMap.Slot(e, BindWhere.Window) + 1;
            if (number >= 1 && number <= _plates.Length) Choose(number - 1);
            else if (e.IsActionPressed("ui_right") || e.IsActionPressed("ui_down")) Point((_at + 1) % _plates.Length);
            else if (e.IsActionPressed("ui_left") || e.IsActionPressed("ui_up")) Point(_at <= 0 ? _plates.Length - 1 : _at - 1);
            else if (e.IsActionPressed("ui_accept")) Choose(_at);
            else if (key.PhysicalKeycode == Key.Escape || KeyMap.Pressed(GameAction.Gestures, e)) Close();
        }
        else return;
        GetViewport().SetInputAsHandled();
    }
}
