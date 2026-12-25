using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Painting;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die vier Taschenplätze rechts neben der Schnellleiste, immer im Bild. Ein leerer Platz zeigt blass einen Korb, unter einer Tasche
/// steht als Kreidestrich, wie voll sie ist.
/// </summary>
public sealed class BagBar
{
    private const int SlotSize = 52;

    private readonly Panel[] _slots = new Panel[Inventory.BagSlots];
    private readonly TextureRect[] _icons = new TextureRect[Inventory.BagSlots];
    private readonly PaintedBar[] _fill = new PaintedBar[Inventory.BagSlots];

    private static readonly StyleBox FillGroove = new PaintedBox(Carvings.Track);

    /// <summary>So sieht das Bild in einem leeren Taschenplatz aus.</summary>
    public static readonly Color Ghost = new(0.62f, 0.5f, 0.4f, 0.42f);

    public BagBar(HBoxContainer row)
    {
        for (int i = 0; i < Inventory.BagSlots; i++)
        {
            var slot = _slots[i] = new Panel { CustomMinimumSize = new Vector2(SlotSize, SlotSize), MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.AddThemeStyleboxOverride("panel", UiTheme.Slot);
            slot.AddChild(_icons[i] = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Position = new Vector2(8, 8), Size = new Vector2(36, 36), MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            slot.AddChild(_fill[i] = new PaintedBar(new Vector2(44, 8), new Rect2I(1, 1, 20, 2), Stuff.Chalk, FillGroove) { Position = new Vector2(4, SlotSize - 11), Visible = false });
            row.AddChild(slot);
        }
    }

    public void Update(Inventory inv)
    {
        for (int i = 0; i < Inventory.BagSlots; i++)
        {
            var s = inv[Inventory.FirstBag + i];
            _icons[i].ShowIcon(BlockMaterials.Icon(s.IsEmpty ? ItemIds.Basket : s.Id));
            _icons[i].Modulate = s.IsEmpty ? Ghost : Colors.White;
            _fill[i].Visible = Bags.IsFilled(s);
            if (_fill[i].Visible) _fill[i].Set(s.Data / (float)Bags.Of(s.Id)!.Slots);
            var style = inv.Selected == Inventory.FirstBag + i ? UiTheme.SlotSelected : UiTheme.Slot;
            if (_slots[i].GetThemeStylebox("panel") != style) _slots[i].AddThemeStyleboxOverride("panel", style);
        }
    }

    /// <summary>Für den Probelauf: das Rechteck aller vier Plätze.</summary>
    public Rect2 RectForProbe => _slots[0].GetGlobalRect().Merge(_slots[^1].GetGlobalRect());
}
