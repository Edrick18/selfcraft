using System;
using System.Linq;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Amboss-Umbau, Teil C: kleine Vorlagenwahl am Amboss (ersetzt das frühere Schmiedefenster). Liegt glühendes Metall ohne Vorlage auf
/// dem Amboss, wählt man hier, was daraus werden soll; geschmiedet wird danach direkt in der Welt.
/// </summary>
public partial class AnvilPicker : CanvasLayer
{
    private readonly GameClient _client;
    private Control _root = null!;
    private Label _title = null!, _heat = null!;
    private GridContainer _list = null!;
    private string _shownKey = "";

    public AnvilPicker(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste (getippt wird in der Suche).</summary>
    public bool Covered { get; set; }

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);
        var plate = UiTheme.TitlePlate("Amboss");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);
        _heat = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 0), HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_heat);
        _list = new GridContainer();
        _list.AddThemeConstantOverride("v_separation", 4);
        _list.AddThemeConstantOverride("h_separation", 6);
        box.AddChild(_list);
        var takeOff = new Button { Text = "Vom Amboss nehmen", CustomMinimumSize = new Vector2(0, 30), Name = "take_off" };
        takeOff.Pressed += () =>
        {
            if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.TakeOff, v.Anvil);
        };
        box.AddChild(takeOff);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(0, 30) };
        close.Pressed += RequestClose;
        box.AddChild(close);
    }

    public void RequestClose()
    {
        if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.Close, v.Anvil);
        Close();
        MouseCapture.Capture();
    }

    public void Open()
    {
        _root.Visible = true;
        _shownKey = "";
        Refresh();
    }

    public void Close() => _root.Visible = false;

    /// <summary>Für den Probelauf: eine Vorlage wählen, wie mit dem Knopf.</summary>
    public void Choose(int recipe)
    {
        if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.Select, v.Anvil, recipe: recipe);
    }

    /// <summary>Neuer Stand vom Server (Temperatur sinkt, anderes Metall).</summary>
    public void Refresh()
    {
        if (_client.Smith is not { } v) return;
        string key = $"{v.Anvil}:{v.Item.Id}";
        if (key != _shownKey)
        {
            _shownKey = key;
            _title.Text = $"Amboss: {ItemRegistry.Get(v.Item.Id).Name}";
            foreach (var c in _list.GetChildren()) c.QueueFree();
            var recipes = Forging.For(v.Item.Id).ToList();
            _list.Columns = WorkScreen.Columns(recipes.Count, _root);
            foreach (var r in recipes)
            {
                int id = r.Id;
                string cost = r.FromBloom || r.FromBlister ? "Schlacke abschlagen" : $"{r.Volume} Würfel, {r.Ingots} Barren";
                _list.AddChild(WorkScreen.Template(r.Name, cost, r.Output.Id, id, () => Choose(id)));
            }
        }
        if (v.Metal is { } m)
        {
            _heat.Text = $"{Metals.Name(m)}: {Heat.Text(v.Temperature)} · " + (v.Workable
                ? $"schmiedbar (ab {Forging.WorkableFrom(m):0} °C)"
                : $"zu kalt, schmiedbar ab {Forging.WorkableFrom(m):0} °C");
            _heat.AddThemeColorOverride("font_color", v.Workable ? UiTheme.Gold : UiTheme.WarnLight);
        }
        else _heat.Text = "";
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode is not (Key.E or Key.Escape)) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }
}

/// <summary>
/// Amboss-Umbau, Teil C: Wahl des Hammer-Modus (Taste F vor dem Amboss), wie die Werkzeugmodi in Vintage Story. Klick oder 1 bis 4 wählt,
/// F, E oder Esc schließt.
/// </summary>
public partial class SmithModeMenu : CanvasLayer
{
    private Control _root = null!;
    private readonly Button[] _buttons = new Button[4];

    public SmithModeMenu() => Layer = 6;

    /// <summary>Ein Modus wurde gewählt.</summary>
    public event Action<SmithMode>? Chosen;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste (getippt wird in der Suche).</summary>
    public bool Covered { get; set; }

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);
        box.AddChild(UiTheme.TitlePlate("Hammer"));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        box.AddChild(row);
        for (int i = 0; i < _buttons.Length; i++)
        {
            var mode = (SmithMode)i;
            var b = new Button
            {
                Text = $"{i + 1}  {Selfcraft.Game.Player.PlayerController.SmithModeName(mode)}", ToggleMode = true, CustomMinimumSize = new Vector2(130, 40),
                Name = $"mode_{i}",
            };
            b.Pressed += () => Choose(mode);
            row.AddChild(b);
            _buttons[i] = b;
        }
    }

    public void Open(SmithMode current)
    {
        for (int i = 0; i < _buttons.Length; i++) _buttons[i].ButtonPressed = i == (int)current;
        _root.Visible = true;
        MouseCapture.Release();
    }

    public void Close()
    {
        _root.Visible = false;
        MouseCapture.Capture();
    }

    public void Choose(SmithMode mode)
    {
        Chosen?.Invoke(mode);
        Close();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.Key1: Choose(SmithMode.Hit); break;
            case Key.Key2: Choose(SmithMode.Upset); break;
            case Key.Key3: Choose(SmithMode.Split); break;
            case Key.Key4: Choose(SmithMode.Auto); break;
            case Key.F or Key.E or Key.Escape: Close(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}
