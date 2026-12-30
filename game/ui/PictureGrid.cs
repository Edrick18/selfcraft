using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Wahl nach Bildern: jedes Stück liegt groß in einem Loch, Name und Kosten stehen darunter, sobald die Maus darauf zeigt. Für die Vorlagen am
/// Boden (Steinschlagen, Töpfern, Schnitzen) und am Amboss.
/// </summary>
public partial class PictureGrid : VBoxContainer
{
    public const int Hole = 72, Gap = 6;

    private readonly GridContainer _grid = new() { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
    private readonly Label _name = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Label _cost = new() { HorizontalAlignment = HorizontalAlignment.Center };

    public PictureGrid()
    {
        AddThemeConstantOverride("separation", 2);
        _grid.AddThemeConstantOverride("h_separation", Gap);
        _grid.AddThemeConstantOverride("v_separation", Gap);
        AddChild(_grid);
        AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _name.AddThemeFontSizeOverride("font_size", 20);
        _name.AddThemeColorOverride("font_color", UiTheme.Gold);
        AddChild(_name);
        AddChild(_cost);
    }

    /// <summary>Ein Loch mit Bild. Die Löcher bleiben und bekommen beim nächsten Mal andere Stücke; sie jedes Mal neu zu bauen hielt das Bild an.</summary>
    private sealed class Cell
    {
        public required Button Button;
        public required TextureRect Picture;
        public Label? Many;
        public string Name = "", Cost = "";
        public Action? Pressed;
    }

    private readonly List<Cell> _cells = [];
    private int _used;

    /// <summary>So viele Löcher schon einmal bauen (beim Laden), damit das erste Öffnen schnell geht.</summary>
    public void Warm(int count)
    {
        while (_cells.Count < count) Build().Button.Visible = false;
    }

    /// <summary>Leeren und so breit machen, dass <paramref name="count"/> Bilder aufs Bild passen: möglichst quadratisch, höchstens so hoch wie Platz ist.</summary>
    public void Begin(int count, Control on)
    {
        _used = 0;
        for (int i = 0; i < _cells.Count; i++)
        {
            _cells[i].Button.Name = $"free_{i}"; // sonst stießen sich alte und neue Namen
            if (i >= count) _cells[i].Button.Visible = false;
        }
        int rows = Math.Max(1, (int)((on.GetViewportRect().Size.Y - 300) / (Hole + Gap)));
        _grid.Columns = Math.Max(Math.Max(4, (int)Math.Ceiling(Math.Sqrt(count * 1.8))), (count + rows - 1) / rows);
        Say("", "");
    }

    private Cell Build()
    {
        var b = new Button { CustomMinimumSize = new Vector2(Hole, Hole), Name = $"free_{_cells.Count}" };
        b.AddThemeStyleboxOverride("normal", UiTheme.Slot);
        b.AddThemeStyleboxOverride("disabled", UiTheme.Slot);
        b.AddThemeStyleboxOverride("hover", UiTheme.SlotHover);
        b.AddThemeStyleboxOverride("focus", UiTheme.SlotHover);
        b.AddThemeStyleboxOverride("pressed", UiTheme.SlotSelected);
        var picture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
        };
        picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 8);
        b.AddChild(picture);
        var cell = new Cell { Button = b, Picture = picture };
        b.MouseEntered += () => Say(cell.Name, cell.Cost);
        b.FocusEntered += () => Say(cell.Name, cell.Cost);
        b.Pressed += () => cell.Pressed?.Invoke();
        _grid.AddChild(b);
        _cells.Add(cell);
        return cell;
    }

    /// <summary>Ein Stück; was fehlt, liegt blass im Loch und lässt sich nicht wählen. Kommen mehrere heraus, steht die Zahl in der Ecke wie im Gepäck.</summary>
    public Button Add(string name, string cost, ushort output, int id, Action pressed, bool enough = true, int count = 1)
    {
        var cell = _used < _cells.Count ? _cells[_used] : Build();
        _used++;
        (cell.Name, cell.Cost, cell.Pressed) = (name, cost, pressed);
        var b = cell.Button;
        (b.Name, b.Disabled, b.Visible) = ($"recipe_{id}", !enough, true);
        cell.Picture.ShowIcon(BlockMaterials.Icon(output));
        cell.Picture.Modulate = enough ? Colors.White : new Color(1, 1, 1, 0.4f);
        if (count > 1 && cell.Many is null)
        {
            var many = cell.Many = InventoryScreen.OutlinedLabel();
            (many.HorizontalAlignment, many.Position, many.Size) = (HorizontalAlignment.Right, new Vector2(2, Hole - 26), new Vector2(Hole - 9, 22));
            b.AddChild(many);
        }
        if (cell.Many is not null) (cell.Many.Visible, cell.Many.Text) = (count > 1, count > 1 ? count.ToString() : "");
        return b;
    }

    /// <summary>Name und Kosten; leer bleibt die Höhe stehen, damit das Fenster beim Zeigen nicht springt.</summary>
    private void Say(string name, string cost) => (_name.Text, _cost.Text) = (name.Length > 0 ? name : " ", cost.Length > 0 ? cost : " ");
}
