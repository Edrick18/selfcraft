using System.Collections.Generic;
using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Fenster von Eistruhe und Eisschrank: links das Eisfach, daneben die Felder für die Vorräte. Darunter steht, wie kalt es ist und wie lange das Eis noch reicht.</summary>
public partial class InventoryScreen
{
    private HBoxContainer _iceRow = null!, _iceHost = null!;
    private GridContainer _iceGrid = null!;

    private void BuildIcebox(Control parent)
    {
        _iceRow = new HBoxContainer { Visible = false, Alignment = BoxContainer.AlignmentMode.Center };
        _iceRow.AddThemeConstantOverride("separation", 22);
        parent.AddChild(_iceRow);
        _iceHost = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _iceRow.AddChild(_iceHost);
        _iceGrid = new GridContainer();
        _iceGrid.AddThemeConstantOverride("h_separation", 4);
        _iceGrid.AddThemeConstantOverride("v_separation", 4);
        _iceRow.AddChild(_iceGrid);
    }

    private IEnumerable<Control> IceboxHosts() => [_iceHost, _iceGrid];

    private Control IceboxHost(ContainerKind kind, int slot) => slot == Icebox.IceSlot(kind) ? _iceHost : _iceGrid;

    /// <summary>Die Art des offenen Fensters hat gewechselt.</summary>
    private void ArrangeIcebox(ContainerKind kind)
    {
        _iceRow.Visible = Icebox.Is(kind);
        _iceGrid.Columns = kind == ContainerKind.IceCabinet ? 9 : 8;
    }
}
