using System;
using System.Linq;
using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Markerfenster auf der großen Karte: Name, Zeichen, Farbe, anheften, löschen. Es ändert nur seinen Entwurf (<see cref="Draft"/>), den die
/// Karte gleich mit anzeigt; erst „Fertig“ oder Enter schickt ihn ab.
/// </summary>
public partial class MarkWindow : PanelContainer
{
    private const int PerRow = 6, IconPx = 30;

    private readonly string _plain;
    private readonly bool _new;
    private bool _ownColor;
    private LineEdit _name = null!;
    private TextureRect _preview = null!;
    private readonly Button[] _icons = new Button[MarkRules.Icons.Length], _colors = new Button[MarkRules.Colors.Length];
    private Button _pin = null!;

    /// <param name="mark">Der Marker, mit der Nummer 0 ein neuer.</param>
    /// <param name="plain">So heißt ein neuer Marker ohne eigenen Namen.</param>
    public MarkWindow(MapMark mark, string plain)
    {
        (Draft, _plain, _new) = (mark, plain, mark.Id == 0);
        _ownColor = !_new;
    }

    /// <summary>Wie der Marker gerade eingestellt ist.</summary>
    public MapMark Draft { get; private set; }

    public event Action<MapMark>? Saved;
    public event Action? Deleted, Dismissed;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        AddChild(sheet);
        var box = new VBoxContainer { Theme = UiTheme.Window };
        box.AddThemeConstantOverride("separation", 9);
        sheet.AddChild(box);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        box.AddChild(top);
        _preview = new TextureRect { CustomMinimumSize = new Vector2(38, 38), StretchMode = TextureRect.StretchModeEnum.KeepCentered };
        top.AddChild(_preview);
        _name = new LineEdit { Text = Draft.Shown, MaxLength = MapMark.MaxName, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CaretBlink = true };
        _name.TextChanged += t => Set(Draft with { Name = t });
        _name.TextSubmitted += _ => Finish();
        top.AddChild(_name);

        if (Draft.Icon != MarkIcon.Death) // der Ort, an dem man starb, behält sein Zeichen
        {
            var icons = Grid(box);
            foreach (var icon in MarkRules.Choices)
            {
                var b = Choice(icons, MarkRules.Icons[(int)icon].Name);
                b.Pressed += () => Set(Draft with { Icon = icon, Rgb = _ownColor ? Draft.Rgb : MarkRules.ColorOf(icon) });
                _icons[(int)icon] = b;
            }
        }
        var colors = Grid(box);
        for (int i = 0; i < _colors.Length; i++)
        {
            var (name, rgb) = MarkRules.Colors[i];
            var b = _colors[i] = Choice(colors, name);
            b.Icon = MapMarkPainter.Swatch(rgb, IconPx - 4);
            b.Pressed += () =>
            {
                _ownColor = true;
                Set(Draft with { Rgb = rgb });
            };
        }

        _pin = new CheckButton { Text = "Am Rand der kleinen Karte zeigen", ButtonPressed = Draft.Pinned, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 30) };
        _pin.AddThemeFontOverride("font", UiFont.Text);
        foreach (string state in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color"]) _pin.AddThemeColorOverride(state, UiTheme.Ink); // Tinte auf Pergament
        _pin.Toggled += on => Set(Draft with { Pinned = on });
        box.AddChild(_pin);

        BuildSharing(box); // MarkWindow.Sharing.cs
        _pin.Visible = Draft.Id >= 0; // anheften kann man nur eigene
        var last = new HBoxContainer();
        box.AddChild(last);
        if (!_new) last.AddChild(Act(Draft.Id < 0 ? "Für alle löschen" : "Löschen", () => Deleted?.Invoke()));
        last.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        last.AddChild(Act("Abbrechen", () => Dismissed?.Invoke()));
        last.AddChild(Act("Fertig", Finish));

        Set(Draft);
        _name.GrabFocus();
        _name.SelectAll();
    }

    private static GridContainer Grid(Container box)
    {
        var g = new GridContainer { Columns = PerRow };
        g.AddThemeConstantOverride("h_separation", 4);
        g.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(g);
        return g;
    }

    private static Button Choice(Container grid, string name)
    {
        var b = new Button { CustomMinimumSize = new Vector2(46, 42), TooltipText = name, FocusMode = FocusModeEnum.None, IconAlignment = HorizontalAlignment.Center };
        grid.AddChild(b);
        return b;
    }

    private static Button Act(string text, Action act)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.Pressed += act;
        return b;
    }

    private void Set(MapMark mark)
    {
        Draft = mark;
        _name.PlaceholderText = mark.Icon == MarkIcon.Pin && _new ? _plain : MarkRules.Icons[(int)mark.Icon].Name;
        _preview.Texture = MapMarkPainter.Icon(mark.Icon, mark.Rgb, 38, mark.Pinned);
        for (int i = 0; i < _icons.Length; i++)
        {
            if (_icons[i] is not { } b) continue;
            b.Icon = MapMarkPainter.Icon((MarkIcon)i, mark.Rgb, IconPx);
            Look(b, (int)mark.Icon == i);
        }
        for (int i = 0; i < _colors.Length; i++) Look(_colors[i], MarkRules.Colors[i].Rgb == mark.Rgb);
        _pin.SetPressedNoSignal(mark.Pinned);
    }

    private static void Look(Button b, bool chosen)
    {
        if (b.HasThemeStyleboxOverride("normal") && b.GetThemeStylebox("normal") == (chosen ? UiTheme.SlotSelected : UiTheme.Slot)) return; // auch beim Tippen des Namens wird alles neu gesetzt
        foreach (string state in (string[])["normal", "hover", "pressed"])
            b.AddThemeStyleboxOverride(state, chosen ? UiTheme.SlotSelected : state == "normal" ? UiTheme.Slot : UiTheme.SlotHover);
    }

    private void Finish()
    {
        string name = MarkRules.CleanName(Draft.Name);
        Saved?.Invoke(Draft with { Name = name.Length == 0 && _new && Draft.Icon == MarkIcon.Pin ? _plain : name });
    }
}
