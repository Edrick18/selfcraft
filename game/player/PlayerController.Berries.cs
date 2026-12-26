using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Beerensträucher: rechte Maustaste halten pflückt, mit dem Messer in der Hand schneidet sie einen Steckling.</summary>
public partial class PlayerController
{
    private BlockPos? _tendTarget;
    private bool _tendCut, _tendDone;
    private double _tendProgress;

    /// <summary>Wie weit das Pflücken oder Schneiden ist (0 bis 1).</summary>
    public double TendProgress => _tendProgress;

    /// <summary>Blickt man auf einen Strauch, an dem Halten jetzt etwas tut? Mit Dünger in der Hand wird gedüngt.</summary>
    private bool AimingAtBush(out BlockPos pos, out bool cut)
    {
        (pos, cut) = (default, false);
        if (TargetCreature is not null || Target is not { } t) return false;
        ushort id = _client.World.GetBlock(t.Block), held = _client.Inventory.SelectedStack.Id;
        if (!BerryBushes.Is(id) || Nutrients.IsFertilizer(held)) return false;
        (pos, cut) = (t.Block, BerryBushes.Cuts(held));
        return cut || BerryBushes.StageOf(id) == BushStage.Ripe;
    }

    /// <summary>Beim Drücken und nach der Haltezeit geht je eine Nachricht an den Server, der Zeit und Strauch nachprüft. Loslassen oder Wegschauen bricht ab.</summary>
    private void HandleTend(double delta)
    {
        if (!KeyMap.Held(GameAction.Use) || !AimingAtBush(out var pos, out bool cut))
        {
            StopTend();
            return;
        }
        var known = _client.Bush is { } b && b.Pos == pos ? b : null;
        if (_tendTarget != pos || _tendCut != cut)
        {
            StopTend();
            (_tendTarget, _tendCut) = (pos, cut);
            _client.TendBush(pos, false);
            var stage = BerryBushes.StageOf(_client.World.GetBlock(pos));
            _tendDone = cut && (stage is BushStage.Young or BushStage.Cutting || known is { CuttingMonths: > 0 }); // der Server sagt, warum nicht
        }
        if (_tendDone) return;
        if (cut) Work(delta, Sound.Carve, pos.Center, 0.95);
        _tendProgress += delta / (cut ? BerryBushes.CutSeconds : BerryBushes.PickSeconds * BerryBushes.PickFactor(known?.Traits ?? BushTraits.None));
        if (_tendProgress < 1) return;
        (_tendDone, _tendProgress) = (true, 0);
        _client.TendBush(pos, true);
    }

    private void StopTend()
    {
        if (_tendTarget is not null) _workBeat = 0;
        (_tendTarget, _tendProgress, _tendDone) = (null, 0, false);
    }

    /// <summary>Rechtsklick mit einem Steckling oben auf einen Boden, in dem er wurzelt.</summary>
    private bool PlantClick(ushort held, in RayHit hit, ushort block)
    {
        if (BerryItems.CuttingKind(held) is null || hit.NormalY != 1 || !BerryBushes.Roots(block)) return false;
        _client.UseBlock(hit.Block);
        _placeTimer = 0.4;
        return true;
    }
}
