using System.Collections.Generic;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Fenster der Grubenlok: Feuer und Brennstoff wie an der Dampfmaschine, darunter Wasser und Dampf.</summary>
public partial class InventoryScreen
{
    private static readonly Godot.Color TankWater = new("5d8390");

    private void ShowLoco(ContainerMsg c)
    {
        _melt.Visible = true;
        _melt.Set(c.Setting2 / (float)Wagons.TankLitres, $"Wasser: {c.Setting2} von {Wagons.TankLitres:0} Litern", TankWater, -1);
        bool dry = c.Setting2 <= 0, cold = c.Progress < Wagons.LeastSteam;
        var (head, tone) = dry ? ("Kein Wasser", UiTheme.Warn) : cold ? ("Kein Dampf", UiTheme.InkSoft) : ($"Dampf {c.Progress * 100:0} %", UiTheme.Good);
        ShowState(head, tone, new List<string>(), false);
    }
}
