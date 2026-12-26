using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Wahl des Modus am Werkstück und am Amboss (Taste F), wie die Werkzeugmodi in Vintage Story: Bilder in einer Reihe, darunter für sich „von
/// selbst“. Klick oder Zifferntaste wählt und schließt, F, E und Esc schließen nur. Eines für Ton, Stein, Holz und Metall.
/// </summary>
public partial class WorkModeMenu : CanvasLayer
{
    private const int Hole = 104;

    private Control _root = null!;
    private Label _title = null!;
    private readonly HBoxContainer[] _rows = new HBoxContainer[2];
    private readonly List<WorkMode> _shown = [];

    public WorkModeMenu() => Layer = 6;

    /// <summary>Ein Modus wurde gewählt.</summary>
    public event Action<WorkMode>? Chosen;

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
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(310, 0) }; // auch über einem einzelnen Bild hat der Titel Platz zwischen den Beschlägen
        box.AddThemeConstantOverride("separation", 14);
        frame.AddChild(box);
        var plate = UiTheme.TitlePlate("");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);
        for (int i = 0; i < _rows.Length; i++)
        {
            _rows[i] = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _rows[i].AddThemeConstantOverride("separation", 0);
            box.AddChild(_rows[i]);
        }
    }

    /// <summary>Zeigt die Modi zu diesem Stoff; der gewählte ist hervorgehoben.</summary>
    public void Open(string title, WorkKind kind, IReadOnlyList<WorkMode> modes, WorkMode current)
    {
        _title.Text = title;
        _shown.Clear();
        foreach (var row in _rows)
            foreach (var old in row.GetChildren())
            {
                row.RemoveChild(old);
                old.QueueFree();
            }
        foreach (var mode in modes)
        {
            _shown.Add(mode);
            _rows[WorkModes.IsAuto(mode) ? 1 : 0].AddChild(new Cell(mode, kind, _shown.Count, mode == current, () => Choose(mode)));
        }
        _root.Visible = true;
        MouseCapture.Release();
    }

    public void Close()
    {
        _root.Visible = false;
        MouseCapture.Capture();
    }

    public void Choose(WorkMode mode)
    {
        Chosen?.Invoke(mode);
        Close();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || !KeyMap.IsPress(e)) return;
        int number = KeyMap.Slot(e, BindWhere.Window) + 1; // die Tasten der Schnellleiste, ohne die zehnte
        if (number is >= 1 and <= 9 && number <= _shown.Count) Choose(_shown[number - 1]);
        else if (KeyMap.Closes(e, tool: true)) Close();
        else return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Ein Modus: das Bild im Fach, darin klein seine Ziffer, darunter der Name. Man trifft ihn überall.</summary>
    private sealed partial class Cell : Button
    {
        private const int Wide = 174;

        public Cell(WorkMode mode, WorkKind kind, int number, bool chosen, Action pressed)
        {
            (Name, CustomMinimumSize) = ($"mode_{mode}", new Vector2(Wide, Hole + 32));
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" }) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            var hole = new Panel { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2((Wide - Hole) / 2f, 0), Size = new Vector2(Hole, Hole) };
            AddChild(hole);
            var icon = BlockMaterials.Icon(mode, kind);
            var picture = new TextureRect
            {
                Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = BlockMaterials.IconFilter(icon), MouseFilter = MouseFilterEnum.Ignore,
            };
            picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 9);
            hole.AddChild(picture);
            var key = Speech.Own(new Label { Text = number <= 9 ? KeyTexts.Short(GameAction.Slot1 + number - 1) : number.ToString(), Theme = UiTheme.OverWorld, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(9, 5) });
            key.AddThemeFontSizeOverride("font_size", 13);
            key.AddThemeColorOverride("font_color", UiTheme.LightSoft);
            hole.AddChild(key);
            var name = new Label
            {
                Text = WorkModes.Name(mode), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
                Position = new Vector2(0, Hole + 4), Size = new Vector2(Wide, 26),
            };
            if (chosen) name.AddThemeColorOverride("font_color", UiTheme.Gold);
            AddChild(name);
            void Look(bool pointed) => hole.AddThemeStyleboxOverride("panel", chosen ? UiTheme.SlotSelected : pointed ? UiTheme.SlotHover : UiTheme.Slot);
            Look(false);
            MouseEntered += () => Look(true);
            MouseExited += () => Look(false);
            FocusEntered += () => Look(true);
            FocusExited += () => Look(false);
            Pressed += pressed;
        }
    }
}
