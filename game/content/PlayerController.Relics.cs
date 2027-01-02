using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Player;

// Paket Relics: Linksklick mit Meißel oder Pinsel legt ein Fossil frei, statt es zu zerschlagen.
public partial class PlayerController
{
    private const double FossilRepeat = 0.35;

    private double _fossilTimer;

    public bool AimingAtFossil(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } t || !RelicIds.IsFossil(_client.World.GetBlock(t.Block)) || !HoldingChisel && _client.Inventory.SelectedStack.Id != RelicIds.Brush) return false;
        pos = t.Block;
        return true;
    }

    private bool StrikeFossil()
    {
        if (!AimingAtFossil(out var pos)) return false;
        _fossilTimer = FossilRepeat;
        SwingHand();
        _client.UseBlock(pos);
        return true;
    }

    /// <summary>Gehaltene Taste: weiter im Takt, bis das Stück frei liegt; herausgenommen wird es mit einem eigenen Klick.</summary>
    private void HoldFossil(double delta)
    {
        if (!AimingAtFossil(out var pos) || RelicIds.StageOf(_client.World.GetBlock(pos)) == FossilStage.Clean || (_fossilTimer -= delta) > 0) return;
        StrikeFossil();
    }
}
