using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Waffenbank und Schnitzbock: welchen Bauplan man auflegt. Je Plan das Stück und darunter, was er braucht; was im Gepäck fehlt, ist blass. Zur Wahl steht,
/// was an diesem Block geht (<see cref="WeaponBench.PlansAt"/>), neue Pläne erscheinen von selbst. Gebaut wird danach in der Welt.
/// </summary>
public partial class BenchPicker : CanvasLayer
{
    private const int Wide = 372, High = 82, Picture = 52, Small = 32;

    private readonly GameClient _client;
    private Control _root = null!;
    private HBoxContainer _tabs = null!;
    private GridContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private Button _clear = null!;
    private Label _title = null!;
    private BenchGroup _group;

    public BenchPicker(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    /// <summary>Die Bank, für die gewählt wird.</summary>
    public BlockPos Pos { get; private set; }

    /// <summary>Für den Probelauf: die Pläne, die gerade zur Wahl stehen.</summary>
    public IReadOnlyList<int> Shown => _shown;

    private readonly List<int> _shown = [];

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
        _list.AddThemeConstantOverride("v_separation", 5);
        _list.AddThemeConstantOverride("h_separation", 6);
        _scroll.AddChild(_list);
        var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        foot.AddThemeConstantOverride("separation", 8);
        box.AddChild(foot);
        _clear = new Button { CustomMinimumSize = new Vector2(200, 34), Name = "clear" };
        _clear.Pressed += () => { _client.Bench(BenchAction.Cancel, Pos); RequestClose(); };
        foot.AddChild(_clear);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 34) };
        close.Pressed += RequestClose;
        foot.AddChild(close);
    }

    public void Open(BlockPos pos)
    {
        Pos = pos;
        _root.Visible = true;
        Refresh();
    }

    public void Close() => _root.Visible = false;

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    /// <summary>Einen Plan auflegen, wie mit dem Knopf (auch für den Probelauf).</summary>
    public void Choose(int plan)
    {
        _client.Bench(BenchAction.Choose, Pos, plan);
        RequestClose();
    }

    /// <summary>Den Reiter wechseln (auch für den Probelauf).</summary>
    public void ShowGroup(BenchGroup group)
    {
        _group = group;
        Refresh();
    }

    /// <summary>Neu zeichnen, wenn sich das Gepäck ändert.</summary>
    public void Refresh()
    {
        if (!_root.Visible) return;
        ushort block = _client.World.GetBlock(Pos);
        if (!WeaponBench.Is(block)) return; // gerade abgebaut
        _title.Text = ItemRegistry.Get(Modern.ItemOf(block)).Name;
        _clear.Text = WeaponBench.IsHorse(block) ? "Bock abräumen" : "Bank abräumen";
        var all = WeaponBench.PlansAt(block, _client.Inventory.SelectedStack).ToList();
        var groups = all.Where(p => !p.IsRepair).Select(WeaponBench.GroupOf).Distinct().Order().ToList();
        if (!groups.Contains(_group)) _group = groups[0];
        Empty(_tabs);
        _tabs.Visible = groups.Count > 1;
        foreach (var g in groups)
        {
            var tab = new Button { Text = WeaponBench.GroupName(g), ToggleMode = true, ButtonPressed = g == _group, CustomMinimumSize = new Vector2(0, 34), Name = $"group_{g}" };
            tab.Pressed += () => ShowGroup(g);
            _tabs.AddChild(tab);
        }

        Empty(_list);
        _shown.Clear();
        var plans = all.Where(p => p.IsRepair || WeaponBench.GroupOf(p) == _group).ToList(); // das abgenutzte Stück in der Hand steht zuerst
        var screen = _root.GetViewportRect().Size;
        _list.Columns = Mathf.Clamp(Mathf.CeilToInt(plans.Count / 5f), 1, Math.Max(1, Math.Min(4, (int)((screen.X - 120) / (Wide + 6)))));
        foreach (var plan in plans)
        {
            _list.AddChild(Entry(plan));
            _shown.Add(plan.Id);
        }
        int rows = (plans.Count + _list.Columns - 1) / _list.Columns;
        float high = rows * (High + 5), most = screen.Y - 260;
        _scroll.CustomMinimumSize = new Vector2(_list.Columns * (Wide + 6) + (high > most ? 14 : 0), Mathf.Min(high, most));
        _clear.Visible = _client.Benches.ContainsKey(Pos);
    }

    private static void Empty(Node node)
    {
        foreach (var c in node.GetChildren()) { node.RemoveChild(c); c.QueueFree(); }
    }

    private static readonly StyleBox Hole = UiTheme.Slot;

    private Button Entry(BenchPlan plan)
    {
        var output = plan.IsRepair ? _client.Inventory.SelectedStack : new ItemStack(plan.Output, plan.Count);
        var b = new Button { CustomMinimumSize = new Vector2(Wide, High), Name = $"plan_{plan.Id}", TooltipText = TooltipText.Wrap(ArmorUi.Tooltip(output, _client.Builds, _client.NowMinutes), 56), TooltipAutoTranslateMode = Node.AutoTranslateModeEnum.Disabled };
        b.Pressed += () => Choose(plan.Id);
        var hole = new Panel { Position = new Vector2(12, (High - Picture) / 2f - 1), Size = new Vector2(Picture, Picture), MouseFilter = Control.MouseFilterEnum.Ignore };
        hole.AddThemeStyleboxOverride("panel", Hole);
        b.AddChild(hole);
        hole.AddChild(IconAt(ArmorUi.Icon(output, _client.Builds), new Rect2(5, 5, Picture - 10, Picture - 10), 1));
        var name = new Label
        {
            Text = plan.IsRepair ? $"{ItemRegistry.Get(plan.Output).Name} ausbessern" : (plan.Count > 1 ? $"{plan.Count} × " : "") + ItemRegistry.Get(plan.Output).Name, Position = new Vector2(Picture + 22, 9),
            Size = new Vector2(Wide - Picture - 32, 24), MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true,
        };
        b.AddChild(name);
        float x = Picture + 20;
        for (int i = plan.IsRepair ? 1 : 0; i < plan.Parts.Length; i++)
        {
            var (item, count, _) = plan.Parts[i];
            int have = Enumerable.Range(0, _client.Inventory.Size).Where(s => plan.Accepts(i, _client.Inventory[s].Id)).Sum(s => _client.Inventory[s].Count);
            ushort shown = item == Recipes.AnyLog ? BlockIds.Log : item;
            var under = new Panel { Position = new Vector2(x, High - Small - 11), Size = new Vector2(Small, Small), MouseFilter = Control.MouseFilterEnum.Ignore };
            under.AddThemeStyleboxOverride("panel", Hole);
            b.AddChild(under);
            under.AddChild(IconAt(BlockMaterials.Icon(shown), new Rect2(2, 2, Small - 4, Small - 4), have >= count ? 1 : 0.38f));
            x += Small + 1;
            if (count > 1)
            {
                var times = new Label { Text = $"×{count}", Position = new Vector2(x - 2, High - Small - 3), MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, have >= count ? 1 : 0.5f) };
                times.AddThemeFontSizeOverride("font_size", 13);
                b.AddChild(times);
                x += 18;
            }
            x += 5;
        }
        return b;
    }

    private static TextureRect IconAt(Texture2D? icon, Rect2 at, float alpha)
    {
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = at.Position, Size = at.Size,
            MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, alpha),
        };
        rect.ShowIcon(icon);
        return rect;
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
