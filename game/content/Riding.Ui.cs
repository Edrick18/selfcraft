using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

// Das Sattelzeug-Fenster (Content/Riding): Sattel, Zaumzeug und Taschen in einer eigenen Reihe über der Ladung.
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

    /// <summary>Die Art des offenen Fensters hat gewechselt.</summary>
    private void ArrangeGear(ContainerKind kind)
    {
        if (_gearRow is null) return;
        _gearRow.Visible = kind == ContainerKind.SaddleBags;
        if (!_gearRow.Visible)
            foreach (var child in _gearRow.GetChildren()) { _gearRow.RemoveChild(child); child.QueueFree(); }
    }
}
