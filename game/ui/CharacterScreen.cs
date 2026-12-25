using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Players;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Figur-Editor im Hauptmenü (Knopf „Charakter“): links die Figur zum Drehen und Heranholen, rechts der Name und je Merkmal
/// eine Zeile. Die Zeilen entstehen aus <see cref="Feature"/> selbst, ein neues Merkmal erscheint hier von allein. Erst „Fertig“
/// speichert; „Abbrechen“ und Esc verwerfen alles.
/// </summary>
public partial class CharacterScreen : Control
{
    private const int OptionsWidth = 590, LabelWidth = 104, ColorNameWidth = 92, ChoiceWidth = 200;
    private const float TurnStep = Mathf.Pi / 4, DragSpeed = 0.012f;

    private readonly Appearance _original;
    private readonly string _startName;
    private readonly Dictionary<Feature, Action<int>> _rows = new(); // zeigt in der Zeile die gewählte Nummer

    private PanelContainer _frame = null!;
    private FigureView _view = null!;
    private LineEdit _name = null!;
    private Label _message = null!;
    private Button _face = null!;
    private bool _finished;

    /// <param name="name">Was gerade im Namensfeld des Hauptmenüs steht.</param>
    public CharacterScreen(string name)
    {
        _startName = name;
        _original = Look = GameSettings.Look;
    }

    /// <summary>Der äußere Rahmen (für den Probelauf: Er muss ganz im Bild liegen).</summary>
    public Control Frame => _frame;

    /// <summary>Das gerade eingestellte Aussehen (gespeichert erst mit „Fertig“).</summary>
    public Appearance Look { get; private set; }

    /// <summary>Nach „Fertig“ (wahr) oder „Abbrechen“ (falsch); danach nimmt sich das Fenster selbst weg.</summary>
    public event Action<bool>? Closed;

    // ---------------- Bedienung (auch für den Probelauf) ----------------

    public void Choose(Feature feature, int value) => SetLook(Look.With(feature, value));

    public void Turn(float radians) => _view.Turn(radians);

    public void ZoomFace(bool zoom)
    {
        _view.Face = zoom;
        _face.SetPressedNoSignal(zoom);
    }

    /// <summary>Schließen; mit <paramref name="save"/> werden Name und Aussehen übernommen. Ein ungültiger Name hält das Fenster offen.</summary>
    public void Finish(bool save)
    {
        if (_finished) return;
        if (save)
        {
            string name = _name.Text.Trim();
            if (!MainMenu.IsValidName(name))
            {
                _message.Text = MainMenu.NameRule;
                _message.Visible = true;
                return;
            }
            GameSettings.PlayerName = name;
            GameSettings.Look = Look;
        }
        _finished = true;
        Visible = false;
        Closed?.Invoke(save);
        QueueFree();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || _finished) return;
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Finish(false);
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
        Resized += Fit;
        Fit();
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(window);

        window.AddChild(UiTheme.TitlePlate("Charakter"));
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 14);
        window.AddChild(columns);
        BuildStage(columns);
        BuildOptions(columns);
        Refresh();
    }

    /// <summary>In einem kleinen Bild bis an den Rand (Hülle und Schild stehen noch über), sonst so groß, dass ringsum die Kulisse zu sehen ist.</summary>
    private void Fit() => _frame.CustomMinimumSize = new Vector2(Mathf.Min(1180, Size.X - 44), Mathf.Min(780, Size.Y - 28));

    /// <summary>Linke Seite: die Figur, darunter Drehen und Gesicht.</summary>
    private void BuildStage(Control parent)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 10);
        parent.AddChild(column);

        var stage = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseDefaultCursorShape = CursorShape.Move };
        stage.AddThemeStyleboxOverride("panel", UiTheme.Pit(4));
        stage.GuiInput += Drag;
        column.AddChild(stage);
        _view = new FigureView(Look);
        stage.AddChild(_view);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 10);
        column.AddChild(buttons);
        buttons.AddChild(MakeButton("◀ Drehen", () => Turn(-TurnStep), 108, 40));
        _face = new Button { Text = "Gesicht", ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(108, 40) };
        _face.Toggled += ZoomFace;
        buttons.AddChild(_face);
        buttons.AddChild(MakeButton("Drehen ▶", () => Turn(TurnStep), 108, 40));
    }

    /// <summary>Ziehen mit der linken Maustaste dreht die Figur.</summary>
    private void Drag(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0) Turn(motion.Relative.X * DragSpeed);
    }

    /// <summary>Rechte Seite: auf Pergament Name und Merkmale, darunter die Knöpfe.</summary>
    private void BuildOptions(Control parent)
    {
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(OptionsWidth, 0) };
        column.AddThemeConstantOverride("separation", 10);
        parent.AddChild(column);

        var sheet = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsVertical = SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(16));
        column.AddChild(sheet);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        sheet.AddChild(content);

        var nameRow = Row(content, "Name");
        _name = new LineEdit { Text = _startName, MaxLength = 16, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _name.TextChanged += _ => _message.Visible = false;
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        nameRow.AddChild(_name);
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false, CustomMinimumSize = new Vector2(OptionsWidth - 32, 0) };
        _message.AddThemeColorOverride("font_color", UiTheme.Warn);
        content.AddChild(_message);
        var line = new Panel { CustomMinimumSize = new Vector2(0, 6), MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeStyleboxOverride("panel", UiTheme.PenLine);
        content.AddChild(line);

        // rollt nur, wenn die Zeilen einmal nicht mehr ins Fenster passen
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        content.AddChild(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(rows);
        foreach (var feature in Enum.GetValues<Feature>())
        {
            var row = Row(rows, Appearance.NameOf(feature));
            if (Appearance.ChoicesOf(feature)[0].Rgb is null) BuildStepper(row, feature);
            else BuildSwatches(row, feature);
        }

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 10);
        column.AddChild(bottom);
        bottom.AddChild(MakeButton("Zufall", () => SetLook(Appearance.Random(System.Random.Shared)), 110, 44));
        bottom.AddChild(MakeButton("Zurücksetzen", () => SetLook(_original), 130, 44));
        bottom.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bottom.AddChild(MakeButton("Abbrechen", () => Finish(false), 120, 44));
        bottom.AddChild(MakeButton("Fertig", () => Finish(true), 130, 44));
    }

    private static HBoxContainer Row(Control parent, string label)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 32) };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(LabelWidth, 0), VerticalAlignment = VerticalAlignment.Center });
        parent.AddChild(row);
        return row;
    }

    /// <summary>◀ Name ▶, über das Ende hinaus geht es vorn weiter.</summary>
    private void BuildStepper(Control row, Feature feature)
    {
        var choices = Appearance.ChoicesOf(feature);
        row.AddChild(MakeButton("◀", () => Choose(feature, Look[feature] - 1), 40, 30));
        var chosen = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new Vector2(ChoiceWidth, 0),
        };
        row.AddChild(chosen);
        row.AddChild(MakeButton("▶", () => Choose(feature, Look[feature] + 1), 40, 30));
        _rows[feature] = value => chosen.Text = choices[value].Name;
    }

    /// <summary>Farbfelder zum Anklicken, daneben der Name der gewählten Farbe.</summary>
    private void BuildSwatches(Control row, Feature feature)
    {
        var choices = Appearance.ChoicesOf(feature);
        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        flow.AddThemeConstantOverride("h_separation", 2);
        flow.AddThemeConstantOverride("v_separation", 3);
        row.AddChild(flow);
        var swatches = new Swatch[choices.Count];
        for (int i = 0; i < choices.Count; i++)
        {
            int value = i, rgb = choices[i].Rgb!.Value;
            swatches[i] = new Swatch(rgb, (uint)i + 1);
            swatches[i].Pressed += () => Choose(feature, value);
            flow.AddChild(swatches[i]);
        }
        var chosen = new Label { VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(ColorNameWidth, 0) };
        row.AddChild(chosen);
        _rows[feature] = value =>
        {
            for (int i = 0; i < swatches.Length; i++) swatches[i].Selected = i == value;
            chosen.Text = choices[value].Name;
        };
    }

    private static Button MakeButton(string text, Action onPressed, int width, int height)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(width, height) };
        b.Pressed += onPressed;
        return b;
    }

    private void SetLook(Appearance look)
    {
        Look = look;
        _view.Apply(look);
        Refresh();
    }

    private void Refresh()
    {
        foreach (var (feature, show) in _rows) show(Look[feature]);
    }

    /// <summary>Ein Klecks auf dem Pergament; um den gewählten ist ein Rötelstrich gezogen, der unter der Maus liegt etwas höher.</summary>
    private sealed partial class Swatch : Button
    {
        private static readonly Vector2I Dab = new(24, 24);

        private readonly ImageTexture _dab;
        private bool _selected;

        public Swatch(int rgb, uint seed)
        {
            _dab = UiTheme.Dab(Dab, rgb, seed);
            CustomMinimumSize = new Vector2(32, 32);
            FocusMode = FocusModeEnum.None;
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" }) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        public bool Selected
        {
            set
            {
                _selected = value;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            DrawTexture(_dab, (Size - Dab) / 2 - (IsHovered() ? new Vector2(0, 2) : Vector2.Zero));
            if (_selected) DrawStyleBox(UiTheme.DabRing, new Rect2(Vector2.Zero, Size - Vector2.One * 4));
        }
    }
}
