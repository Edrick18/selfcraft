using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// „Aktionen“ (View halten): alles, was man mit einem Druck auslösen kann, mit seinem Knopf, dazu die Makros. So kommt man am Gamepad auch an das, was keinen
/// Knopf hat. Wählen schließt das Fenster, danach geschieht es.
/// </summary>
public sealed partial class PadActionMenu : CanvasLayer
{
    private const int CellWidth = 262;

    private Control _root = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;

    public PadActionMenu() => Layer = 6;

    public bool IsOpen => _root.Visible;

    public event Action? Closed;

    /// <summary>Gewählt; das Fenster ist dann schon zu.</summary>
    public event Action<GameAction>? Chosen;
    public event Action<Macro>? MacroChosen;

    /// <summary>Der Knopf zu einer Aktion (für den Probelauf).</summary>
    public Button? ButtonOf(GameAction action) => _list.FindChild($"do_{action}", owned: false) as Button;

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
        box.AddChild(UiTheme.TitlePlate("Aktionen"));
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        box.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(_list);
    }

    /// <param name="at">Wo man gerade ist: Was dort nichts täte, fehlt.</param>
    public void Open(BindWhere at)
    {
        foreach (var old in _list.GetChildren())
        {
            _list.RemoveChild(old);
            old.QueueFree();
        }
        foreach (var group in KeyActions.All.Where(a => !a.Held && a.Action != GameAction.ChatAlt && (a.Where & at) != 0).GroupBy(a => a.Group))
            Fill(group.Key, group.Select(a => (Lang.Say(a.Name), GameSettings.PadBinds[a.Action].Button == PadButton.None ? "" : KeyTexts.Of(GameSettings.PadBinds[a.Action]), $"do_{a.Action}", (Action)(() => Take(() => Chosen?.Invoke(a.Action))))));
        var macros = GameSettings.Macros.Where(m => m.Lines.Any()).ToList();
        if (macros.Count > 0)
            Fill("Makros", macros.Select((m, i) => (m.Name.Trim().Length > 0 ? m.Name : Lang.Say("ohne Namen"), "", $"macro_{i}", (Action)(() => Take(() => MacroChosen?.Invoke(m))))));
        var room = _root.GetViewportRect().Size;
        int across = Math.Clamp((int)((room.X - 90) / (CellWidth + 6)), 1, 4);
        foreach (var grid in _list.GetChildren().OfType<GridContainer>()) grid.Columns = across;
        _scroll.CustomMinimumSize = new Vector2(across * (CellWidth + 6) + 14, Math.Min(_list.GetCombinedMinimumSize().Y + 4, room.Y - 150));
        _scroll.ScrollVertical = 0;
        _root.Visible = true;
    }

    private void Fill(string heading, IEnumerable<(string Name, string Key, string Id, Action Act)> cells)
    {
        var title = new Label { Text = heading };
        title.AddThemeFontOverride("font", UiFont.Heading);
        title.AddThemeColorOverride("font_color", UiTheme.Gold);
        _list.AddChild(title);
        var grid = new GridContainer();
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 4);
        _list.AddChild(grid);
        foreach (var (name, key, id, act) in cells)
        {
            var button = Speech.Own(new Button { Name = id, Text = name, Alignment = HorizontalAlignment.Left, ClipText = true, CustomMinimumSize = new Vector2(CellWidth, 32) });
            button.Pressed += act;
            grid.AddChild(button);
            if (key.Length == 0) continue;
            var sign = Speech.Own(new Label { Text = key, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
            sign.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            sign.OffsetRight = -10;
            button.AddChild(sign);
        }
    }

    private void Take(Action act)
    {
        RequestClose();
        act();
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public void Close() => _root.Visible = false;

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || !MouseCapture.Accepts(e) || !KeyMap.Closes(e)) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
