using System;
using Godot;
using Selfcraft.Core.Painting;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Eine Regel in der <see cref="RuleList"/>: links Name und Kurztext, rechts der Schalter oder ◀ Stufe ▶. Was von der Vorgabe abweicht, trägt
/// links einen Strich und lässt sich einzeln zurücksetzen. Mit der Tastatur: hoch und runter von Zeile zu Zeile, links und rechts stellt um.
/// Das Mausrad verstellt nie etwas, es rollt nur die Liste.
/// </summary>
public partial class RuleRow : PanelContainer
{
    private const int ControlWidth = 304, ArrowWidth = 34;

    private readonly Panel _mark = new() { CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _name = new(), _hint = new();
    private readonly ResetMark _reset = new();
    private readonly Button? _less, _more;
    private readonly Label? _value;
    private readonly StepPips? _pips;
    private readonly CheckButton? _switch;
    private readonly Label? _off, _on;
    private readonly RuleAccess _access;

    private bool _hovered, _applies = true;
    private RuleChoice _chosen;

    public RuleRow(WorldRule rule, RuleAccess access)
    {
        Rule = rule;
        _access = access;
        _chosen = rule.Choices[0];
        CustomMinimumSize = new Vector2(0, 48);
        FocusMode = access == RuleAccess.Change ? FocusModeEnum.All : FocusModeEnum.None;

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        _mark.AddThemeStyleboxOverride("panel", UiTheme.RowMark);
        row.AddChild(_mark);

        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        words.AddThemeConstantOverride("separation", -1);
        row.AddChild(words);
        Speech.Sense(_name, "Regel").Text = rule.Name;
        words.AddChild(_name);
        _hint.Text = rule.Hint;
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.AddThemeFontSizeOverride("font_size", 13);
        _hint.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        words.AddChild(_hint);

        _reset.Pressed += () => Choose(rule.Default);
        _reset.TooltipText = "Vorgabe: " + rule.Default.Text;
        row.AddChild(_reset);

        var side = new HBoxContainer { CustomMinimumSize = new Vector2(ControlWidth, 0), Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(side);
        if (access != RuleAccess.Change)
        {
            side.AddThemeConstantOverride("separation", 8);
            side.AddChild(_value = Middle(0));
            if (access == RuleAccess.Fixed) side.AddChild(new Lock());
        }
        else if (rule.IsSwitch)
        {
            side.AddThemeConstantOverride("separation", 12);
            side.AddChild(_off = Middle(44));
            _off.Text = rule.Choices[0].Text;
            _off.HorizontalAlignment = HorizontalAlignment.Right;
            _switch = new CheckButton { FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            _switch.Toggled += on => Choose(rule.Choices[on ? 1 : 0]);
            side.AddChild(_switch);
            side.AddChild(_on = Middle(44));
            _on.Text = rule.Choices[1].Text;
            _on.HorizontalAlignment = HorizontalAlignment.Left;
        }
        else
        {
            side.AddThemeConstantOverride("separation", 0);
            side.AddChild(_less = Arrow("◀", -1));
            var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            middle.AddThemeConstantOverride("separation", 1);
            side.AddChild(middle);
            middle.AddChild(_value = Middle(0));
            middle.AddChild(_pips = new StepPips(rule.Choices.Length, Array.IndexOf(rule.Choices, rule.Default)));
            side.AddChild(_more = Arrow("▶", 1));
        }

        MouseEntered += () => { _hovered = true; Paint(); };
        MouseExited += () => { _hovered = false; Paint(); };
        FocusEntered += Paint;
        FocusExited += Paint;
        Paint();
    }

    public WorldRule Rule { get; }

    /// <summary>Was gerade dasteht.</summary>
    public RuleChoice Shown => _chosen;

    /// <summary>Lässt sich hier und jetzt umstellen.</summary>
    public bool Usable => _access == RuleAccess.Change && _applies;

    /// <summary>Der Schalter, wenn es einer ist und er sich umstellen lässt.</summary>
    public CheckButton? Switch => _switch;

    /// <summary>Der Spieler hat eine andere Stufe gewählt.</summary>
    public event Action<RuleChoice>? Chosen;

    public void Show(WorldSettings settings)
    {
        _chosen = Rule.Chosen(settings);
        _applies = Rule.Applies(settings);
        bool changed = !Rule.IsDefault(settings);
        int at = Array.IndexOf(Rule.Choices, _chosen);
        _mark.SelfModulate = changed ? Colors.White : Colors.Transparent;
        _name.AddThemeFontOverride("font", changed ? UiFont.Heading : UiFont.Text);
        _reset.Offered = changed && Usable;
        if (_value is not null)
        {
            _value.Text = _chosen.Text;
            _value.AddThemeColorOverride("font_color", changed ? UiTheme.Warn : UiTheme.Ink);
        }
        _pips?.Show(at);
        if (_less is not null) _less.Disabled = !Usable || at == 0;
        if (_more is not null) _more.Disabled = !Usable || at == Rule.Choices.Length - 1;
        if (_switch is not null)
        {
            _switch.SetPressedNoSignal(at == 1);
            _switch.Disabled = !Usable;
            _off!.AddThemeColorOverride("font_color", at == 0 ? UiTheme.Ink : new Color(UiTheme.InkSoft, 0.55f));
            _on!.AddThemeColorOverride("font_color", at == 1 ? UiTheme.Ink : new Color(UiTheme.InkSoft, 0.55f));
        }
        // was nichts bewirkt, tritt zurück
        Modulate = new Color(1, 1, 1, _applies ? 1 : 0.45f);
        Paint();
    }

    /// <summary>Eine Stufe weiter oder zurück; am Ende ist Schluss.</summary>
    public void Step(int by)
    {
        int at = Array.IndexOf(Rule.Choices, _chosen);
        Choose(Rule.Choices[Math.Clamp(at + by, 0, Rule.Choices.Length - 1)]);
    }

    private void Choose(RuleChoice choice)
    {
        if (Usable && choice != _chosen) Chosen?.Invoke(choice);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !HasFocus() || e is not InputEventKey) return;
        if (e.IsActionPressed("ui_left", true)) Step(-1);
        else if (e.IsActionPressed("ui_right", true)) Step(1);
        else if (Rule.IsSwitch && e.IsActionPressed("ui_accept")) Step(_chosen == Rule.Choices[0] ? 1 : -1);
        else return;
        AcceptEvent();
    }

    private void Paint() => AddThemeStyleboxOverride("panel", HasFocus() ? UiTheme.RowFocus : _hovered && Usable ? UiTheme.RowHover : UiTheme.RowQuiet);

    private static Label Middle(int width) => new()
    {
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(width, 0),
    };

    private Button Arrow(string text, int by)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(ArrowWidth, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        b.Pressed += () => Step(by);
        return b;
    }

    /// <summary>Kleines Vorhängeschloss: steht fest, seit es die Welt gibt.</summary>
    private sealed partial class Lock : Control
    {
        private static readonly ImageTexture Shut = PaintedBox.Texture(Glyphs.Lock());

        public Lock()
        {
            CustomMinimumSize = Shut.GetSize();
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw() => DrawTexture(Shut, Vector2.Zero);
    }
}
