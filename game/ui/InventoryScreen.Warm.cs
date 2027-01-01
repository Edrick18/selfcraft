using System.Linq;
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
    /// <summary>Was nacheinander gezeigt wird. Der Herd je Bauart, denn Rahmen werden für ihre genaue Größe gemalt und jede hat ihre eigene.</summary>
    private static readonly (ContainerKind Kind, StoveKind? Stove)[] WarmKinds =
    [
        .. Stoves.Kinds.DistinctBy(k => (k.Pots, k.Steam, k.Electric)).Select(k => (ContainerKind.Stove, (StoveKind?)k)),
        (ContainerKind.Forge, null), (ContainerKind.Smelter, null), (ContainerKind.Campfire, null),
    ];

    /// <summary>So meldet sie der Server, wenn sie aus sind: mit Temperaturband.</summary>
    private static readonly ContainerGauges Cold = new(HeatState.Out, (float)Heat.Ambient);

    private bool _warming;
    private int _warmStep;
    /// <summary>Beim Vorwärmen steht kein Herd in der Welt: dann dieser.</summary>
    private StoveKind? _warmStove;

    /// <summary>In jedem Bild ein Schritt; falsch, wenn alles getan ist.</summary>
    public bool Warm()
    {
        // Der letzte Schritt (Nummer Length + 2) räumt auf. Blieb er aus, lag das Fenster unsichtbar über dem ganzen Bild und fing jeden Mausklick ab, bis man es öffnete
        if (_warmStep > WarmKinds.Length + 2 || IsOpen) return false;
        switch (_warmStep++)
        {
            case 0:
                RebuildListCells();
                (_page, _listCreative) = (0, _client.Creative);
                Filter();
                return true;
            case 1:
                // wie offen, samt Gegenstandsliste daneben: Sie gibt dem Rahmen seine Breite
                (_warming, _root.Modulate, _root.Visible, _center.Visible, _mainOpen, _rearrange) = (true, Colors.Transparent, true, true, true, true);
                Refresh();
                return true;
            case var n when n - 2 < WarmKinds.Length:
                (var kind, _warmStove) = WarmKinds[n - 2];
                RefreshContainer(new ContainerMsg(kind, default, new ItemStack[ContainerRules.SlotCount(kind)], false, 0, 0, Gauges: Cold));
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
        (_warming, _root.Visible, _root.Modulate, _mainOpen, _warmStove) = (false, false, Colors.White, false, null);
        _warmStep = int.MaxValue;
    }
}
