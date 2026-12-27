using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Classes;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Klasse wählen, beim ersten Beitritt in eine Welt (und wieder mit /klasse): links die sechs Klassen, rechts auf Pergament, was die gewählte kann.
/// Esc schließt ohne Wahl; dann bleibt man vorerst Bürger und kann mit /klasse zurück. Es geht erst auf, wenn die Welt geladen ist und kein anderes
/// Fenster davorliegt.
/// </summary>
public partial class ClassWindow : CanvasLayer
{
    private readonly Func<bool> _ready, _interrupted;
    private Control _root = null!;
    private VBoxContainer _lines = null!;
    private Label _name = null!, _text = null!;
    private Button _confirm = null!;
    private readonly List<Button> _picks = new();
    private ClassId _picked;
    private bool _waiting; // eine Wahl steht an, das Fenster wartet, bis es passt

    public ClassWindow(Func<bool> ready, Func<bool> interrupted)
    {
        (_ready, _interrupted) = (ready, interrupted);
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Knöpfe zum Anklicken (Probelauf).</summary>
    public Button PickButton(ClassId id) => _picks[(int)id];
    public Button ConfirmButton => _confirm;

    /// <summary>Die gerade angezeigte Klasse (Probelauf).</summary>
    public ClassId Picked => _picked;

    public event Action<ClassId>? Chosen;
    public event Action? Closed;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window, MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.45f), MouseFilter = Control.MouseFilterEnum.Ignore };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        var title = new Label { Text = "Wähle deine Klasse", HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(title, 23);
        plate.AddChild(title);
        box.AddChild(plate);

        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 12);
        box.AddChild(sides);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 6);
        sides.AddChild(list);
        var group = new ButtonGroup();
        foreach (var c in CharacterClasses.All)
        {
            var id = c.Id;
            var pick = new Button { Text = c.Name, ToggleMode = true, ButtonGroup = group, CustomMinimumSize = new Vector2(180, 40), FocusMode = Control.FocusModeEnum.None };
            pick.Pressed += () => Show(id);
            _picks.Add(pick);
            list.AddChild(pick);
        }

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(16));
        sides.AddChild(sheet);
        var page = new VBoxContainer { CustomMinimumSize = new Vector2(470, 0) };
        page.AddThemeConstantOverride("separation", 6);
        sheet.AddChild(page);
        _name = new Label();
        _name.AddThemeFontOverride("font", UiFont.Heading);
        _name.AddThemeFontSizeOverride("font_size", 22);
        page.AddChild(_name);
        _text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(470, 56) };
        _text.AddThemeFontSizeOverride("font_size", 15);
        page.AddChild(_text);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(470, 330) };
        page.AddChild(scroll);
        _lines = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _lines.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_lines);

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 10);
        box.AddChild(bottom);
        bottom.AddChild(new Label { Text = "Die Wahl gilt für immer.", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _confirm = new Button { Text = "Wählen", FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 38) };
        _confirm.Pressed += () =>
        {
            Chosen?.Invoke(_picked);
            RequestClose();
        };
        bottom.AddChild(_confirm);
    }

    /// <summary>Jetzt ist eine Wahl fällig.</summary>
    public void Offer() => _waiting = true;

    /// <summary>Die Wahl ist nicht mehr fällig (schon gewählt oder Klassen abgestellt).</summary>
    public void Withdraw()
    {
        _waiting = false;
        if (IsOpen) RequestClose();
    }

    public override void _Process(double delta)
    {
        if (IsOpen && _interrupted())
        {
            Close(); // die Maus bleibt, wie sie ist; das Fenster kommt danach wieder
            _waiting = true;
        }
        else if (_waiting && !IsOpen && _ready()) Open();
    }

    private void Open()
    {
        _waiting = false;
        Show(_picked);
        _picks[(int)_picked].SetPressedNoSignal(true);
        _root.Visible = true;
        MouseCapture.Release();
    }

    /// <summary>Auch für den Probelauf: diese Klasse zeigen, als hätte man sie angeklickt.</summary>
    public void Show(ClassId id)
    {
        _picked = id;
        var c = CharacterClasses.Get(id);
        _picks[(int)id].SetPressedNoSignal(true);
        _name.Text = c.Name;
        _text.Text = c.Text;
        foreach (var child in _lines.GetChildren()) child.QueueFree();
        foreach (var t in c.Traits)
        {
            var head = new Label { Text = t.Name };
            head.AddThemeFontOverride("font", UiFont.Heading);
            head.AddThemeFontSizeOverride("font_size", 16);
            head.AddThemeColorOverride("font_color", t.Good ? UiTheme.Good : UiTheme.Warn);
            _lines.AddChild(head);
            foreach (var line in t.Lines)
            {
                var effect = new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(450, 0) };
                effect.AddThemeFontSizeOverride("font_size", 14);
                _lines.AddChild(effect);
            }
        }
    }

    public void Close() => _root.Visible = false;

    public void RequestClose()
    {
        _waiting = false;
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || e is not InputEventKey key) return;
        // Bildschirmfoto und Vollbild gehen weiter; sonst gehört jede Taste diesem Fenster
        if (KeyMap.Pressed(GameAction.Screenshot, e) || KeyMap.Pressed(GameAction.BigScreenshot, e) || KeyMap.Pressed(GameAction.Fullscreen, e)) return;
        if (key is { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
