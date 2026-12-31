using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Eine Aktion im Reiter „Tasten“: links der Name, rechts die Belegung als Knopf. Sie sieht aus wie eine <see cref="SettingRow"/>: roter Strich und Pfeil zurück,
/// wenn sie geändert ist; liegt die Taste doppelt, steht sie rot da. Mit <c>pad</c> ist es der Knopf am Gamepad. Ein Klick auf die Zeile oder den Knopf, dann nimmt das Fenster die nächste Taste.
/// </summary>
public partial class KeyRow : PanelContainer
{
    private const int ControlWidth = 304, ButtonWidth = 236;
    private static readonly Color OnWood = new("ff9a80"); // das Rot der Warnung für dunkles Holz; UiTheme.Warn ist für Pergament

    private readonly Panel _mark = new() { CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _name = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center, ClipText = true };
    private readonly ResetMark _reset = new();
    private readonly Button _bind;
    private bool _hovered;

    public KeyRow(GameAction action, bool pad = false)
    {
        Action = action;
        Pad = pad;
        CustomMinimumSize = new Vector2(0, 38);
        FocusMode = FocusModeEnum.All;

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        _mark.AddThemeStyleboxOverride("panel", UiTheme.RowMark);
        row.AddChild(_mark);
        _name.Text = KeyActions.Of(action).Name;
        row.AddChild(_name);
        _reset.Pressed += () =>
        {
            if (Pad) GameSettings.ResetPadBinding(Action);
            else GameSettings.ResetBinding(Action);
        };
        row.AddChild(_reset);

        var side = new HBoxContainer { CustomMinimumSize = new Vector2(ControlWidth, 0), Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(side);
        // Pass: Auch über dem Knopf bleibt die Zeile die überfahrene. Der Text ist schon übersetzt (KeyTexts)
        _bind = Speech.Own(new Button { FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(ButtonWidth, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter, ClipText = true });
        if (pad) _bind.AddThemeFontSizeOverride("font_size", 20); // Knopfzeichen brauchen mehr Platz als Buchstaben
        _bind.Pressed += () => Picked?.Invoke(this);
        side.AddChild(_bind);

        MouseEntered += () => { _hovered = true; Paint(); Looked?.Invoke(this); };
        MouseExited += () => { _hovered = false; Paint(); };
        FocusEntered += () => { Paint(); Looked?.Invoke(this); };
        FocusExited += Paint;
        Paint();
    }

    public GameAction Action { get; }

    /// <summary>Zeigt die Zeile den Knopf am Gamepad statt der Taste?</summary>
    public bool Pad { get; }

    /// <summary>Angeklickt: Die nächste Taste oder Maustaste soll diese Aktion bekommen.</summary>
    public event Action<KeyRow>? Picked;

    /// <summary>Überfahren oder mit der Tastatur erreicht: Die Erklärung gilt jetzt dieser Zeile.</summary>
    public event Action<KeyRow>? Looked;

    /// <summary>Der Knopf mit der Belegung und der Pfeil zurück (für den Probelauf).</summary>
    public (Button Bind, Button Back) Handles => (_bind, _reset);

    /// <summary>Ist die Taste auch an eine andere Aktion vergeben, die am selben Ort gilt?</summary>
    public bool Doubled { get; private set; }

    /// <param name="waiting">Das Fenster wartet auf die neue Taste dieser Zeile.</param>
    public void Show(bool waiting)
    {
        bool changed = !(Pad ? GameSettings.PadBinds.IsDefault(Action) : GameSettings.Binds.IsDefault(Action));
        Doubled = (Pad ? GameSettings.PadBinds.Clashes(Action) : GameSettings.Binds.Clashes(Action)).Any();
        _mark.SelfModulate = changed ? Colors.White : Colors.Transparent;
        _name.AddThemeFontOverride("font", changed ? UiFont.Heading : UiFont.Text);
        _reset.Offered = changed;
        _bind.Text = waiting ? Lang.Say(Pad ? "Knopf drücken …" : "Taste drücken …") : Pad ? KeyTexts.Of(GameSettings.PadBinds[Action]) : KeyTexts.Of(GameSettings.Binds[Action]);
        foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            if (Doubled && !waiting) _bind.AddThemeColorOverride(color, OnWood);
            else _bind.RemoveThemeColorOverride(color);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        // Was auf dem Knopf oder dem Pfeil losgelassen wird, gehört denen (sie reichen es nur weiter, damit die Zeile überfahren bleibt)
        if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } mb && GetGlobalRect().HasPoint(mb.GlobalPosition)
            && !_bind.GetGlobalRect().HasPoint(mb.GlobalPosition) && !_reset.GetGlobalRect().HasPoint(mb.GlobalPosition)) Picked?.Invoke(this);
        // Beim Drücken, nicht beim Loslassen: Wer Enter oder die Leertaste als Belegung drückt, finge sonst gleich wieder an zu warten
        else if (HasFocus() && e is InputEventKey && e.IsActionPressed("ui_accept")) Picked?.Invoke(this);
        else return;
        AcceptEvent();
    }

    // HasFocus(true): wie bei SettingRow, der Rahmen gehört nur zur Tastatur
    private void Paint() => AddThemeStyleboxOverride("panel", HasFocus(true) ? UiTheme.RowFocus : _hovered ? UiTheme.RowHover : UiTheme.RowQuiet);
}
