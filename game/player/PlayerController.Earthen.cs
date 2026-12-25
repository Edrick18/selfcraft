using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Holzstampfer in der Hand: rechte Taste halten, Schlag folgt auf Schlag. Ein Schlag zählt erst, wenn der Klotz auftrifft; Klang und Krümel kommen vom Server.</summary>
public partial class PlayerController
{
    private (ushort Rammer, BlockPos Pos, double In)? _ram;
    private double _ramRest;

    private void StepRam(double delta)
    {
        _ramRest -= delta;
        if (_ram is not { } r) return;
        if (_client.Inventory.SelectedStack.Id != r.Rammer) { _ram = null; return; } // weggesteckt, bevor er traf
        if ((r.In -= delta) > 0) { _ram = r; return; }
        _ram = null;
        _client.UseBlock(r.Pos);
    }

    /// <summary>Wahr, wenn der Klick damit erledigt ist: Der Stampfer trifft Erde, die er verdichten kann.</summary>
    private bool RamClick(ushort held, BlockPos pos)
    {
        if (!Earthen.IsRammer(held) || Earthen.Rammed(_client.World, pos) is null) return false;
        _placeTimer = 0.03;
        if (_ramRest > 0) return true;
        _ramRest = Earthen.BlowPause;
        _ram = (held, pos, Motion.HitSeconds(SwingStyle.Ram));
        SwingHand();
        return true;
    }
}
