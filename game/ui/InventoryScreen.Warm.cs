using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Vorwärmen beim Laden: das Fenster und die Stationen mit Feuer je ein Bild lang durchsichtig zeigen. Rahmen, Felder und Schrift sind danach gezeichnet, und
/// das erste Öffnen hält das Bild nicht an.
/// </summary>
public partial class InventoryScreen
{
    private static readonly ContainerKind[] WarmKinds = [ContainerKind.Stove, ContainerKind.Forge, ContainerKind.Smelter, ContainerKind.Campfire];

    private bool _warming;
    private int _warmStep;

    /// <summary>In jedem Bild ein Schritt; falsch, wenn alles getan ist.</summary>
    public bool Warm()
    {
        if (_warmStep > WarmKinds.Length + 1 || IsOpen) return false;
        switch (_warmStep++)
        {
            case 0:
                RebuildListCells();
                (_page, _listCreative) = (0, _client.Creative);
                Filter();
                return true;
            case 1:
                (_warming, _root.Modulate, _root.Visible, _center.Visible) = (true, Colors.Transparent, true, true);
                Refresh();
                return true;
            case var n when n - 2 < WarmKinds.Length:
                var kind = WarmKinds[n - 2];
                RefreshContainer(new ContainerMsg(kind, default, new ItemStack[ContainerRules.SlotCount(kind)], false, 0, 0));
                return true;
            default:
                RefreshContainer(null);
                EndWarm();
                return false;
        }
    }

    private void EndWarm()
    {
        if (!_warming) return;
        (_warming, _root.Visible, _root.Modulate) = (false, false, Colors.White);
        _warmStep = int.MaxValue;
    }
}
