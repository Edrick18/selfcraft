using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Eine Wahl in <see cref="WallPicker"/>: Nummer, Name, Bild und der Reiter, unter dem sie steht (leer: ohne Reiter).</summary>
public sealed record WallChoice(int Number, string Name, Texture2D Picture, string Tab = "");

/// <summary>
/// Welches Bild an die Wand kommt: Malerei, Putz, Moos, Reliefs, Schnitzereien. Jedes Muster als Bild auf Stein oder Holz; ein Klick wählt es und schließt das Fenster,
/// angebracht wird danach in der Welt.
/// </summary>
public partial class WallPicker : CanvasLayer
{
    private const int Wide = 118, High = 132, Picture = 92;

    private Control _root = null!;
    private HBoxContainer _tabs = null!;
    private GridContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private Label _title = null!;
    private IReadOnlyList<WallChoice> _choices = [];
    private Action<int> _chosen = _ => { };
    private string _tab = "";
    private int _now;

    public WallPicker() => Layer = 6;

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    /// <summary>Für den Probelauf: was gerade zur Wahl steht.</summary>
    public IEnumerable<WallChoice> Shown => _choices.Where(c => c.Tab == _tab);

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
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);
        var plate = UiTheme.TitlePlate("");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);
        _tabs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _tabs.AddThemeConstantOverride("separation", 6);
        box.AddChild(_tabs);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(_scroll);
        _list = new GridContainer();
        _list.AddThemeConstantOverride("v_separation", 6);
        _list.AddThemeConstantOverride("h_separation", 6);
        _scroll.AddChild(_list);
        var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddChild(foot);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 34) };
        close.Pressed += RequestClose;
        foot.AddChild(close);
    }

    public void Open(string title, IReadOnlyList<WallChoice> choices, int now, Action<int> chosen)
    {
        (_title.Text, _choices, _now, _chosen) = (title, choices, now, chosen);
        _tab = (choices.FirstOrDefault(c => c.Number == now) ?? choices[0]).Tab;
        _root.Visible = true;
        Refresh();
    }

    public void Close() => _root.Visible = false;

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    /// <summary>Wie ein Klick auf das Bild (auch für den Probelauf).</summary>
    public void Choose(int number)
    {
        _chosen(number);
        RequestClose();
    }

    /// <summary>Den Reiter wechseln (auch für den Probelauf).</summary>
    public void ShowTab(string tab)
    {
        _tab = tab;
        Refresh();
    }

    private void Refresh()
    {
        Empty(_tabs);
        var tabs = _choices.Select(c => c.Tab).Distinct().ToList();
        _tabs.Visible = tabs.Count > 1;
        foreach (string name in tabs)
        {
            var tab = new Button { Text = name, ToggleMode = true, ButtonPressed = name == _tab, CustomMinimumSize = new Vector2(0, 34) };
            tab.Pressed += () => ShowTab(name);
            _tabs.AddChild(tab);
        }
        Empty(_list);
        var shown = Shown.ToList();
        var screen = _root.GetViewportRect().Size;
        // die Breite richtet sich nach dem vollsten Reiter, sonst spränge das Fenster beim Wechseln
        int most = _choices.GroupBy(c => c.Tab).Max(g => g.Count());
        _list.Columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(most * 1.6f)), 1, Math.Max(1, (int)((screen.X - 120) / (Wide + 6))));
        foreach (var c in shown) _list.AddChild(Entry(c));
        int Rows(int n) => (n + _list.Columns - 1) / _list.Columns;
        float high = Rows(most) * (High + 6), room = screen.Y - 260;
        _scroll.CustomMinimumSize = new Vector2(_list.Columns * (Wide + 6) + (high > room ? 14 : 0), Mathf.Min(high, room));
    }

    private static void Empty(Node node)
    {
        foreach (var c in node.GetChildren()) { node.RemoveChild(c); c.QueueFree(); }
    }

    private Button Entry(WallChoice c)
    {
        var b = new Button { CustomMinimumSize = new Vector2(Wide, High), ToggleMode = true, ButtonPressed = c.Number == _now, Name = $"look_{c.Number}" };
        b.Pressed += () => Choose(c.Number);
        b.AddChild(new TextureRect
        {
            Texture = c.Picture, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new Vector2((Wide - Picture) / 2f, 8), Size = new Vector2(Picture, Picture),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var name = new Label
        {
            Text = c.Name, Position = new Vector2(4, Picture + 10), Size = new Vector2(Wide - 8, High - Picture - 14), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true,
        };
        name.AddThemeFontSizeOverride("font_size", 12);
        name.AddThemeConstantOverride("line_spacing", -2);
        b.AddChild(name);
        return b;
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || !KeyMap.Closes(e)) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
