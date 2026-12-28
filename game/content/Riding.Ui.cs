using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

// Das Sattelzeug-Fenster (Content/Riding): Sattel, Zaumzeug, Taschen, Medaillon, Sozius-Sitz und Laterne in einer eigenen Reihe über der Ladung.
public partial class InventoryScreen
{
    private HBoxContainer? _gearRow;

    private Control GearHost()
    {
        if (_gearRow is null)
        {
            _gearRow = new HBoxContainer();
            _gearRow.AddThemeConstantOverride("separation", 14);
            _containerSection.AddChild(_gearRow);
            _containerSection.MoveChild(_gearRow, _containerSlotsBox.GetIndex());
        }
        return _gearRow;
    }

    /// <summary>Die Felder über den gewöhnlichen 16 gibt es nur mit festen Satteltaschen (oder solange noch etwas darin liegt).</summary>
    private void ShowSaddleLoad(IReadOnlyList<Core.Items.ItemStack> slots)
    {
        int shown = System.Math.Max(Mounts.Load, Tacks.Capacity(slots[Mounts.BagsSlot]));
        for (int i = Mounts.FirstLoad + Mounts.Load; i < Mounts.BlanketSlot && i < _containerCells.Count; i++) _containerCells[i].Visible = i < Mounts.FirstLoad + shown || !slots[i].IsEmpty;
    }

    /// <summary>Die Art des offenen Fensters hat gewechselt.</summary>
    private void ArrangeGear(ContainerKind kind)
    {
        if (_gearRow is null) return;
        _gearRow.Visible = kind == ContainerKind.SaddleBags;
        if (!_gearRow.Visible)
            foreach (var child in _gearRow.GetChildren()) { _gearRow.RemoveChild(child); child.QueueFree(); }
    }
}
