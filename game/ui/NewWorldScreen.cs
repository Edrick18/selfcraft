using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Seite „Neue Welt“ im Hauptmenü: Name und Startzahl, darunter die Vorlagen und worin sie sich unterscheiden. Wer nichts einstellen will,
/// drückt gleich „Welt erstellen“. „Eigene Regeln“ klappt alle Regeln auf (<see cref="RuleList"/>) und beginnt mit der Vorlage, die gerade
/// gewählt war; was man dort umstellt, bleibt erhalten, auch wenn man zwischendurch wieder eine Vorlage ansieht.
/// </summary>
public partial class NewWorldScreen : Control
{
    private const int SmallWidth = 1040, WideWidth = 1180, WideHeight = 740;

    /// <summary>Luft bis zum Bildrand: Die Hülle steht zwölf Bildpunkte über, das Schild mit der Überschrift links und rechts zwanzig.</summary>
    private const int EdgeX = 22, EdgeY = 14;

    private readonly Dictionary<string, Card> _cards = new();
    private readonly List<(WorldRule Rule, Label Name, Label Value)> _telling = [];

    private WorldPreset? _preset = WorldPresets.All[0]; // null: eigene Regeln
    private WorldSettings? _own; // die eigenen Regeln, sobald eine davon umgestellt ist

    private PanelContainer _frame = null!;
    private LineEdit _name = null!, _seed = null!;
    private RuleList? _rules;
    private Control _compare = null!;
    private PanelContainer _slip = null!;
    private Label _message = null!, _count = null!;
    private Button _reset = null!;
    private Card _ownCard = null!;

    /// <summary>„Zurück“ oder Esc; danach nimmt sich die Seite selbst weg.</summary>
    public event Action? Closed;

    /// <summary>„Welt erstellen“: Name, Startzahl als Text (leer: zufällig) und die gewählten Regeln.</summary>
    public event Action<string, string, WorldSettings>? Create;

    /// <summary>Die Regeln, mit denen die Welt gerade erstellt würde.</summary>
    public WorldSettings Settings { get; private set; } = WorldPresets.All[0].Create();

    // ---------------- Bedienung (auch für den Probelauf) ----------------

    /// <summary>Alle Regeln; entsteht erst mit „Eigene Regeln“, denn sie braucht länger als der ganze Rest der Seite.</summary>
    public RuleList Rules
    {
        get
        {
            if (_rules is not null) return _rules;
            _rules = new RuleList(_ => RuleAccess.Change);
            _rules.Chosen += Set;
            var window = _slip.GetParent();
            window.AddChild(_rules);
            window.MoveChild(_rules, _slip.GetIndex());
            return _rules;
        }
    }

    /// <summary>Der äußere Rahmen (für den Probelauf: Er muss ganz im Bild liegen).</summary>
    public Control Frame => _frame;

    public void Choose(WorldPreset preset)
    {
        _preset = preset;
        Settings = preset.Create();
        Refresh();
    }

    public void ChooseOwn()
    {
        if (_preset is null) return;
        Settings = _own ?? WorldPresets.Copy(Settings);
        _preset = null;
        Refresh();
    }

    public void Set(WorldRule rule, RuleChoice choice)
    {
        rule.Set(Settings, choice.Value);
        _own = Settings;
        Refresh();
    }

    /// <summary>Alle Regeln wieder auf die Vorgabe; danach beginnen die eigenen Regeln wieder mit der gewählten Vorlage.</summary>
    public void ResetAll()
    {
        WorldPresets.Reset(Settings);
        _own = null;
        Refresh();
    }

    public void ShowMessage(string text)
    {
        _message.Text = text;
        _slip.Visible = text.Length > 0;
    }

    public void Finish()
    {
        string name = _name.Text.Trim();
        if (name.Length == 0)
        {
            ShowMessage("Die Welt braucht einen Namen.");
            return;
        }
        Create?.Invoke(name, _seed.Text.Trim(), Settings);
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        Closed?.Invoke();
        QueueFree();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !Visible) return;
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    // ---------------- Aufbau ----------------

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = UiTheme.Window;
        var bg = new ColorRect { Color = MainMenu.Dim };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _frame = new PanelContainer();
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(_frame);
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(window);

        window.AddChild(UiTheme.TitlePlate("Neue Welt"));
        BuildSheet(window);
        _slip = new PanelContainer { Theme = UiTheme.Paper, Visible = false };
        _slip.AddThemeStyleboxOverride("panel", UiTheme.Card(10));
        _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0) };
        _message.AddThemeColorOverride("font_color", UiTheme.Warn);
        _slip.AddChild(_message);
        window.AddChild(_slip);
        BuildButtons(window);

        Resized += Fit;
        Refresh();
        _name.GrabFocus();
        _name.SelectAll();
    }

    /// <summary>Pergament mit Name, Startzahl und Vorlagen.</summary>
    private void BuildSheet(Control parent)
    {
        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(16));
        parent.AddChild(sheet);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 14);
        sheet.AddChild(content);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 12);
        content.AddChild(top);
        top.AddChild(new Label { Text = "Name der Welt" });
        top.AddChild(_name = Edit("", Lang.Say("Neue Welt")));
        top.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        top.AddChild(new Label { Text = "Startzahl" });
        top.AddChild(_seed = Edit("zufällig", ""));
        _name.SizeFlagsStretchRatio = 1.6f;

        var cards = new HBoxContainer();
        cards.AddThemeConstantOverride("separation", 10);
        content.AddChild(cards);
        var together = new ButtonGroup();
        foreach (var preset in WorldPresets.All)
        {
            var card = _cards[preset.Key] = new Card(preset.Name, preset.Hint, together);
            card.Pressed += () => Choose(preset);
            cards.AddChild(card);
        }
        cards.AddChild(_ownCard = new Card("Eigene Regeln", "", together));
        _ownCard.Pressed += ChooseOwn;

        // immer dieselben Regeln an derselben Stelle: So lassen sich die Vorlagen vergleichen, und nichts springt beim Umschalten
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 34);
        grid.AddThemeConstantOverride("v_separation", 6);
        content.AddChild(_compare = grid);
        foreach (var rule in WorldPresets.Telling)
        {
            var cell = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(268, 0) };
            var name = Speech.Sense(new Label { Text = rule.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill }, "Regel");
            var value = new Label { HorizontalAlignment = HorizontalAlignment.Right };
            cell.AddChild(name);
            cell.AddChild(value);
            grid.AddChild(cell);
            _telling.Add((rule, name, value));
        }
    }

    private LineEdit Edit(string placeholder, string text)
    {
        var edit = new LineEdit { PlaceholderText = placeholder, Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34) };
        edit.TextChanged += _ => ShowMessage("");
        edit.TextSubmitted += _ => Finish();
        return edit;
    }

    private void BuildButtons(Control parent)
    {
        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 14);
        parent.AddChild(bottom);
        bottom.AddChild(MakeButton("Zurück", Close, 130));
        bottom.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bottom.AddChild(_count = new Label { VerticalAlignment = VerticalAlignment.Center });
        bottom.AddChild(_reset = MakeButton("Zurücksetzen", ResetAll, 140));
        bottom.AddChild(MakeButton("Welt erstellen", Finish, 210));
    }

    private static Button MakeButton(string text, Action onPressed, int width)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 44) };
        b.Pressed += onPressed;
        return b;
    }

    // ---------------- Anzeigen ----------------

    private void Refresh()
    {
        bool own = _preset is null;
        int changed = WorldPresets.Changed(Settings).Count();
        foreach (var (key, card) in _cards) card.Show(key == _preset?.Key, small: own);
        _ownCard.Hint = _own is null ? "Jede Regel selbst einstellen." : $"Jede Regel selbst einstellen.\n{Count(WorldPresets.Changed(_own).Count())}";
        _ownCard.Show(own, small: own);
        _compare.Visible = !own;
        foreach (var (rule, name, value) in _telling)
        {
            bool other = !rule.IsDefault(Settings), counts = rule.Applies(Settings);
            value.Text = rule.Chosen(Settings).Text;
            value.AddThemeFontOverride("font", other ? UiFont.Heading : UiFont.Text);
            value.AddThemeColorOverride("font_color", other ? UiTheme.Warn : UiTheme.InkSoft);
            name.AddThemeColorOverride("font_color", other ? UiTheme.Ink : UiTheme.InkSoft);
            name.Modulate = value.Modulate = new Color(1, 1, 1, counts ? 1 : 0.45f);
        }
        if (own) Rules.Show(Settings);
        if (_rules is not null) _rules.Visible = own;
        _count.Visible = _reset.Visible = own;
        _count.Text = Count(changed);
        _reset.Disabled = changed == 0;
        Fit();
    }

    private static string Count(int changed) => changed switch
    {
        0 => "Alles wie vorgegeben.",
        1 => "1 Regel geändert.",
        _ => $"{changed} Regeln geändert.",
    };

    /// <summary>Mit allen Regeln so groß, wie der Bildschirm erlaubt, sonst nur so groß wie nötig.</summary>
    private void Fit()
    {
        bool own = _preset is null;
        _frame.CustomMinimumSize = new Vector2(Mathf.Min(own ? WideWidth : SmallWidth, Size.X - 2 * EdgeX), own ? Mathf.Min(WideHeight, Size.Y - 2 * EdgeY) : 0);
    }

    /// <summary>Eine Vorlage zum Anklicken: Name auf dem Brett, der Kurztext auf dem Zettel darunter; bei aufgeklappten Regeln nur der Name.</summary>
    private sealed partial class Card : Button
    {
        private readonly Label _title, _hint;

        public Card(string title, string hint, ButtonGroup group)
        {
            ToggleMode = true;
            ButtonGroup = group;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _title = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _title.AddThemeFontOverride("font", UiFont.Heading);
            AddChild(_title);
            _hint = new Label { Text = hint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(180, 0) };
            _hint.SetAnchorsPreset(LayoutPreset.FullRect);
            (_hint.OffsetLeft, _hint.OffsetTop, _hint.OffsetRight, _hint.OffsetBottom) = (18, UiTheme.NoticeHead + 2, -18, -12);
            _hint.AddThemeFontSizeOverride("font_size", 13);
            AddChild(_hint);
        }

        public string Hint { set => _hint.Text = value; }

        public void Show(bool chosen, bool small)
        {
            SetPressedNoSignal(chosen);
            Theme = small ? UiTheme.Planks : UiTheme.Notices;
            _hint.Visible = !small;
            _title.SetAnchorsPreset(small ? LayoutPreset.FullRect : LayoutPreset.TopWide);
            (_title.OffsetLeft, _title.OffsetTop, _title.OffsetRight, _title.OffsetBottom) = (8, chosen ? 2 : 0, -8, small ? 0 : UiTheme.NoticeHead);
            _title.AddThemeFontSizeOverride("font_size", small ? 15 : 18);
            _title.AddThemeColorOverride("font_color", chosen ? UiTheme.Burnt : UiTheme.Light);
            _title.AddThemeColorOverride("font_shadow_color", chosen ? Colors.Transparent : new Color(UiTheme.Burnt, 0.85f));
            CustomMinimumSize = new Vector2(0, small ? 40 : 142); // vier Zeilen Kurztext, wenn das Fenster schmal ist
        }
    }
}
