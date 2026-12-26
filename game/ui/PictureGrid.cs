using System;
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

    /// <summary>Leeren und so breit machen, dass <paramref name="count"/> Bilder aufs Bild passen: möglichst quadratisch, höchstens so hoch wie Platz ist.</summary>
    public void Begin(int count, Control on)
    {
        foreach (var c in _grid.GetChildren()) c.QueueFree();
        int rows = Math.Max(1, (int)((on.GetViewportRect().Size.Y - 300) / (Hole + Gap)));
        _grid.Columns = Math.Max(Math.Max(4, (int)Math.Ceiling(Math.Sqrt(count * 1.8))), (count + rows - 1) / rows);
        Say("", "");
    }

    /// <summary>Ein Stück; was fehlt, liegt blass im Loch und lässt sich nicht wählen. Kommen mehrere heraus, steht die Zahl in der Ecke wie im Gepäck.</summary>
    public Button Add(string name, string cost, ushort output, int id, Action pressed, bool enough = true, int count = 1)
    {
        var b = new Button { CustomMinimumSize = new Vector2(Hole, Hole), Name = $"recipe_{id}", Disabled = !enough };
        b.AddThemeStyleboxOverride("normal", UiTheme.Slot);
        b.AddThemeStyleboxOverride("disabled", UiTheme.Slot);
        b.AddThemeStyleboxOverride("hover", UiTheme.SlotHover);
        b.AddThemeStyleboxOverride("focus", UiTheme.SlotHover);
        b.AddThemeStyleboxOverride("pressed", UiTheme.SlotSelected);
        var icon = BlockMaterials.Icon(output);
        var picture = new TextureRect
        {
            Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = BlockMaterials.IconFilter(icon), MouseFilter = MouseFilterEnum.Ignore, Modulate = enough ? Colors.White : new Color(1, 1, 1, 0.4f),
        };
        picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 8);
        b.AddChild(picture);
        if (count > 1)
        {
            var many = InventoryScreen.OutlinedLabel();
            (many.Text, many.HorizontalAlignment, many.Position, many.Size) = (count.ToString(), HorizontalAlignment.Right, new Vector2(2, Hole - 26), new Vector2(Hole - 9, 22));
            b.AddChild(many);
        }
        b.MouseEntered += () => Say(name, cost);
        b.FocusEntered += () => Say(name, cost);
        b.Pressed += pressed;
        _grid.AddChild(b);
        return b;
    }

    /// <summary>Name und Kosten; leer bleibt die Höhe stehen, damit das Fenster beim Zeigen nicht springt.</summary>
    private void Say(string name, string cost) => (_name.Text, _cost.Text) = (name.Length > 0 ? name : " ", cost.Length > 0 ? cost : " ");
}
