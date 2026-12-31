using System;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Eine Einstellung im <see cref="SettingsScreen"/>: links der Name, rechts Schalter, ◀ Stufe ▶ oder bei vielen Stufen ein Regler. Sie sieht aus und bedient
/// sich wie eine <see cref="RuleRow"/>; die Erklärung steht aber daneben im Fenster, sobald die Zeile überfahren oder mit der Tastatur erreicht wird.
/// </summary>
public partial class SettingRow : PanelContainer
{
    private const int ControlWidth = 304, ArrowWidth = 34;

    private readonly Panel _mark = new() { CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _name = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
    private readonly ResetMark _reset = new();
    private readonly string[] _steps;
    private readonly int _default;
    private readonly Button? _less, _more;
    private readonly Label? _value, _off, _on;
    private readonly StepPips? _pips;
    private readonly CheckButton? _switch;
    private readonly HSlider? _slider;
    private bool _hovered;

    /// <param name="steps">Text jeder Stufe.</param>
    /// <param name="normal">Nummer der Vorgabe; −1: keine Stufe ist gewöhnlicher als die andere.</param>
    public SettingRow(string name, string[] steps, int normal, bool isSwitch = false, bool isScale = false)
    {
        _steps = steps;
        _default = normal;
        Last = steps.Length - 1;
        CustomMinimumSize = new Vector2(0, 38);
        FocusMode = FocusModeEnum.All;

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        _mark.AddThemeStyleboxOverride("panel", UiTheme.RowMark);
        row.AddChild(_mark);
        _name.Text = name;
        row.AddChild(_name);
        _reset.Pressed += () => Choose(_default);
        if (normal >= 0) _reset.TooltipText = "Vorgabe: " + steps[normal];
        row.AddChild(_reset);

        var side = new HBoxContainer { CustomMinimumSize = new Vector2(ControlWidth, 0), Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(side);
        if (isSwitch)
        {
            side.AddThemeConstantOverride("separation", 12);
            side.AddChild(_off = Text(44, HorizontalAlignment.Right));
            _off.Text = steps[0];
            _switch = new CheckButton { FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Pass, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            _switch.Toggled += on => Choose(on ? 1 : 0);
            side.AddChild(_switch);
            side.AddChild(_on = Text(44, HorizontalAlignment.Left));
            _on.Text = steps[1];
        }
        else if (isScale)
        {
            side.AddThemeConstantOverride("separation", 10);
            _slider = new HSlider
            {
                MinValue = 0, MaxValue = Last, Step = 1, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Pass, Scrollable = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _slider.ValueChanged += v => Choose((int)v);
            _slider.DragEnded += _ => Released?.Invoke();
            side.AddChild(_slider);
            side.AddChild(_value = Text(92, HorizontalAlignment.Right));
        }
        else
        {
            side.AddThemeConstantOverride("separation", 0);
            side.AddChild(_less = Arrow("◀", -1));
            var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            middle.AddThemeConstantOverride("separation", 0);
            side.AddChild(middle);
            middle.AddChild(_value = Text(0, HorizontalAlignment.Center));
            middle.AddChild(_pips = new StepPips(steps.Length, normal));
            side.AddChild(_more = Arrow("▶", 1));
        }

        MouseEntered += () => { _hovered = true; Paint(); Looked?.Invoke(); };
        MouseExited += () => { _hovered = false; Paint(); };
        FocusEntered += () => { Paint(); Looked?.Invoke(); };
        FocusExited += Paint;
        Paint();
    }

    /// <summary>Die Stufen sind keine Texte des Spiels, sondern Namen (Geräte) oder schon übersetzt.</summary>
    public bool OwnValues
    {
        init
        {
            _own = value;
            if (value && _value is not null) Speech.Own(_value);
        }
    }

    private readonly bool _own;

    /// <summary>Die gezeigte Stufe; −1, wenn keine passt.</summary>
    public int At { get; private set; }

    /// <summary>Bis zu dieser Stufe lässt sich umstellen.</summary>
    public int Last { get; private set; }

    /// <summary>Der Spieler will diese Stufe.</summary>
    public event Action<int>? Chosen;

    /// <summary>Überfahren oder mit der Tastatur erreicht: Die Erklärung gilt jetzt dieser Zeile.</summary>
    public event Action? Looked;

    /// <summary>Der Regler wurde losgelassen.</summary>
    public event Action? Released;

    /// <summary>Der Regler, der Schalter und die Pfeile, soweit es sie gibt (für den Probelauf).</summary>
    public (Control Less, Control More) Handles => _slider is not null ? (_slider, _slider) : _switch is not null ? (_switch, _switch) : (_less!, _more!);

    /// <param name="at">Stufe; −1: keine davon, dann steht <paramref name="other"/> da.</param>
    /// <param name="applies">Bewirkt gerade etwas; sonst ist sie blass, lässt sich aber umstellen.</param>
    public void Show(int at, bool applies = true, int? last = null, string other = "")
    {
        At = at;
        Last = last ?? _steps.Length - 1;
        bool changed = at != _default && _default >= 0;
        _mark.SelfModulate = changed ? Colors.White : Colors.Transparent;
        _name.AddThemeFontOverride("font", changed ? UiFont.Heading : UiFont.Text);
        _reset.Offered = changed;
        if (_value is not null)
        {
            _value.Text = at < 0 ? other : _own ? Selfcraft.Core.Language.Lang.Say(_steps[at]) : _steps[at];
            _value.AddThemeColorOverride("font_color", changed ? UiTheme.Warn : UiTheme.Ink);
        }
        _pips?.Show(at);
        _slider?.SetValueNoSignal(at);
        if (_less is not null) _less.Disabled = at == 0;
        if (_more is not null) _more.Disabled = at >= Last;
        if (_switch is not null)
        {
            _switch.SetPressedNoSignal(at == 1);
            _off!.AddThemeColorOverride("font_color", at == 0 ? UiTheme.Ink : new Color(UiTheme.InkSoft, 0.55f));
            _on!.AddThemeColorOverride("font_color", at == 1 ? UiTheme.Ink : new Color(UiTheme.InkSoft, 0.55f));
        }
        Modulate = new Color(1, 1, 1, applies ? 1 : 0.5f);
    }

    /// <summary>Eine Stufe weiter oder zurück; am Ende ist Schluss.</summary>
    public void Step(int by) => Choose(Math.Clamp(At + by, 0, Last));

    private void Choose(int step)
    {
        step = Math.Min(step, Last);
        if (step != At) Chosen?.Invoke(step);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !HasFocus() || e is not InputEventKey) return;
        if (e.IsActionPressed("ui_left", true)) Step(-1);
        else if (e.IsActionPressed("ui_right", true)) Step(1);
        else if (_switch is not null && e.IsActionPressed("ui_accept")) Step(At == 0 ? 1 : -1);
        else return;
        AcceptEvent();
    }

    // HasFocus(true): Ein Klick lässt die Tasten hier weiterarbeiten, der Rahmen gehört aber nur zur Tastatur
    private void Paint() => AddThemeStyleboxOverride("panel", HasFocus(true) ? UiTheme.RowFocus : _hovered ? UiTheme.RowHover : UiTheme.RowQuiet);

    private static Label Text(int width, HorizontalAlignment side) => new()
    {
        HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(width, 0),
    };

    private Button Arrow(string text, int by)
    {
        // Pass: Auch über dem Knopf bleibt die Zeile die überfahrene
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(ArrowWidth, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        b.Pressed += () => Step(by);
        return b;
    }
}
