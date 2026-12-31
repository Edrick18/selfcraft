using System;
using System.IO;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Feld des Fotomodus am rechten Rand: Blickwinkel, Tiefenunschärfe, Helligkeit, Farbstimmung und, allein in der Welt, die Tageszeit im Bild. Auf keinem Foto ist
/// es zu sehen. Die Kamera selbst bewegt die Spielsitzung (GameSession.Photo.cs).
/// </summary>
public sealed partial class PhotoScreen : CanvasLayer, IPadCamera
{
    private const int Wide = 520;

    private static readonly float[] Blurs = [0, 0.25f, 0.6f, 1], Sharp = [0, 1, 2, 3, 5, 8, 12, 20, 35], Lights = [0.5f, 0.65f, 0.8f, 0.9f, 1, 1.1f, 1.25f, 1.45f, 1.7f];
    private static readonly float[] Fovs = [.. Enumerable.Range(0, (int)(PhotoCamera.WideFov - PhotoCamera.NarrowFov) / 5 + 1).Select(i => PhotoCamera.NarrowFov + 5 * i)];
    private const int NormalLight = 4, HalfHours = 48;

    private PanelContainer _panel = null!;
    private Label _saved = null!;
    private SettingRow _fov = null!, _blur = null!, _sharp = null!, _light = null!, _mood = null!, _time = null!;
    private int _fovAt, _blurAt, _sharpAt, _lightAt = NormalLight, _moodAt, _timeAt; // Tageszeit 0: wie in der Welt
    private string _last = "";
    private bool _alone;

    public bool IsOpen => Visible;

    /// <summary>Das Feld weggenommen (Taste für die Oberfläche).</summary>
    public bool Hidden { get; set; }

    public event Action? CloseRequested;

    /// <summary>Die Maus dreht die Kamera um so viele Bildpunkte.</summary>
    public event Action<Vector2>? Turned;

    /// <summary>Der rechte Stick des Gamepads dreht die Kamera.</summary>
    public event Action<Vector2>? TurnedByPad;

    /// <summary>Der linke Stick (nach rechts, nach vorn) und die Trigger (hoch, runter); ohne Gamepad null.</summary>
    public (Vector2 Move, float Lift) PadPush { get; private set; }

    public bool PadPointerHidden => IsOpen && Hidden;

    public bool PadCamera(Vector2 move, Vector2 turn, float lift)
    {
        if (!IsOpen) return false;
        PadPush = (move, lift);
        if (turn != Vector2.Zero) TurnedByPad?.Invoke(turn);
        return true;
    }

    /// <summary>Maus neben dem Feld: rechts halten und umsehen, Rad zoomt. Über dem Feld gehört sie dem Feld.</summary>
    /// <returns>Ob sie damit verbraucht ist.</returns>
    public bool TakesMouse(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseMotion motion when MouseCapture.Captured:
                Turned?.Invoke(motion.Relative);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                if (right.Pressed) MouseCapture.Capture();
                else MouseCapture.Release();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                break;
            default: return false;
        }
        return true;
    }

    public PhotoScreen()
    {
        Layer = 9;
        Visible = false;
    }

    public float Fov => Fovs[_fovAt];
    public float Blur => Blurs[_blurAt];
    public float SharpAt => Sharp[_sharpAt];
    public (float Light, PhotoCamera.Mood Mood) Look => (Lights[_lightAt], PhotoCamera.Moods[_moodAt]);

    /// <summary>Die Uhrzeit im Bild (Stunden), null: die der Welt. Nur allein in der Welt.</summary>
    public double? Hour => _alone && _timeAt > 0 ? (_timeAt - 1) * 24.0 / HalfHours : null;

    /// <summary>Für den Probelauf.</summary>
    public Control Panel => _panel;
    public (SettingRow Fov, SettingRow Blur, SettingRow Sharp, SettingRow Light, SettingRow Mood, SettingRow Time) Rows => (_fov, _blur, _sharp, _light, _mood, _time);

    public override void _Ready()
    {
        var root = new Control { Theme = UiTheme.Window, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(Wide, 0) };
        _panel.AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        _panel.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        (_panel.GrowHorizontal, _panel.GrowVertical) = (Control.GrowDirection.Begin, Control.GrowDirection.Begin);
        _panel.Position += new Vector2(-14, -14);
        root.AddChild(_panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(column);
        column.AddChild(UiTheme.TitlePlate("Fotomodus", 24));

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(10));
        column.AddChild(sheet);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 0);
        sheet.AddChild(rows);
        SettingRow Row(string name, string[] steps, int normal, Action<int> set)
        {
            var row = new SettingRow(name, steps, normal, isScale: steps.Length > 10);
            row.Chosen += at => { set(at); ShowRows(); };
            rows.AddChild(row);
            return row;
        }
        _fov = Row("Blickwinkel", [.. Fovs.Select(f => $"{f:0} °")], -1, at => _fovAt = at);
        _blur = Row("Tiefenunschärfe", ["aus", "leicht", "mittel", "stark"], 0, at => _blurAt = at);
        _sharp = Row("Scharf bei", ["Bildmitte", .. Sharp.Skip(1).Select(d => d == 1 ? "1 Block" : $"{d:0} Blöcken")], 0, at => _sharpAt = at);
        _light = Row("Helligkeit", [.. Lights.Select(l => $"{l * 100:0} %")], NormalLight, at => _lightAt = at);
        _mood = Row("Farbstimmung", [.. PhotoCamera.Moods.Select(m => m.Name)], 0, at => _moodAt = at);
        _time = Row("Tageszeit im Bild", ["wie jetzt", .. Enumerable.Range(0, HalfHours).Select(i => $"{i / 2}:{i % 2 * 30:00}")], 0, at => _timeAt = at);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 10);
        column.AddChild(buttons);
        Button Knob(string text, Action pressed)
        {
            // kein Fokus: Die Leertaste hebt die Kamera und soll nicht auslösen
            var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 40) };
            b.Pressed += pressed;
            buttons.AddChild(b);
            return b;
        }
        Knob("Aufnehmen", () => Screenshots.Take(this, doubled: false)).TooltipText = "Speichert das Bild so groß wie das Fenster.";
        Knob("Doppelt so groß", () => Screenshots.Take(this, doubled: true)).TooltipText = "Zeichnet die Welt für das Bild noch einmal in doppelter Auflösung.";
        Knob("Beenden", () => CloseRequested?.Invoke());

        column.AddChild(_keys = Small());
        column.AddChild(_saved = Small());
    }

    private Label _keys = null!;

    private static Label Small()
    {
        var l = Speech.Own(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(Wide - 40, 0) });
        l.AddThemeFontSizeOverride("font_size", 13);
        return l;
    }

    public void Open(float fov, bool alone)
    {
        _fovAt = Nearest(fov);
        (_blurAt, _sharpAt, _lightAt, _moodAt, _timeAt) = (0, 0, NormalLight, 0, 0);
        _last = Screenshots.Last;
        _saved.Text = "";
        Hidden = false;
        Visible = true;
        SetAlone(alone);
        string Keys(params GameAction[] actions) => string.Join(' ', actions.Select(KeyTexts.Short));
        _keys.Text = PadDriver.Active ? KeyTexts.Fill(Lang.Say("~padleftstick~ schiebt die Kamera, ~padrightstick~ dreht sie, ~padlt~ runter, ~padrt~ hoch.")) + "\n"
            + KeyTexts.Fill(Lang.Say("~padcross~ wählt und verstellt, ~padhideui~ nimmt dieses Feld weg, ~padscreenshot~ nimmt auf, ~padb~ beendet."))
            : Lang.Say("Rechte Maustaste halten: umsehen. Mausrad: Blickwinkel.") + "\n"
            + Lang.Say($"{Keys(GameAction.Forward, GameAction.Left, GameAction.Back, GameAction.Right)}: Kamera schieben, {Keys(GameAction.Jump)} hoch, {Keys(GameAction.Sneak)} runter.") + "\n"
            + Lang.Say($"{Keys(GameAction.HideUi)} nimmt dieses Feld weg, {Keys(GameAction.Screenshot)} nimmt auf, Esc beendet.");
        ShowRows();
        _fov.GrabFocus(true); // die Pfeiltasten gehen gleich, der Rahmen kommt erst mit ihnen
    }

    public void Close()
    {
        Visible = false;
        PadPush = default;
    }

    /// <summary>Betritt jemand die Welt, gilt wieder ihre eigene Zeit.</summary>
    public void SetAlone(bool alone)
    {
        _alone = alone;
        if (_time.Visible != alone) _time.Visible = alone;
    }

    private static int Nearest(float fov) => (int)Math.Round((Math.Clamp(fov, PhotoCamera.NarrowFov, PhotoCamera.WideFov) - PhotoCamera.NarrowFov) / 5);

    /// <summary>Mausrad: näher heran (positiv) oder weiter.</summary>
    public void Zoom(int steps)
    {
        _fovAt = Math.Clamp(_fovAt - steps, 0, Fovs.Length - 1);
        ShowRows();
    }

    private void ShowRows()
    {
        _fov.Show(_fovAt);
        _blur.Show(_blurAt);
        _sharp.Show(_sharpAt, _blurAt > 0);
        _light.Show(_lightAt);
        _mood.Show(_moodAt);
        _time.Show(_timeAt);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (!PadDriver.Active) PadPush = default;
        bool shown = !Hidden && !Screenshots.Busy; // auf dem Foto selbst ist es nie
        if (_panel.Visible != shown) _panel.Visible = shown;
        if (Screenshots.Last == _last) return;
        _last = Screenshots.Last;
        _saved.Text = $"{Lang.Say("Gespeichert:")} {Path.GetFileName(_last)}";
    }
}
