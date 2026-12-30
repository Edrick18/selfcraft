using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Die Gruppe Wiese (<see cref="Meadow"/>): Kräuterbündel aufhängen, trocknen und fallen lassen.</summary>
public sealed partial class GameServer
{
    /// <summary>Wo ein Stück der Gruppe steht oder hängt, wenn es an <paramref name="pos"/> gesetzt wird; null mit Begründung, wo es nicht hält.</summary>
    private ushort? MeadowPlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        if (Meadow.IsElevatorPart(item)) return ElevatorPlaceFor(pos, item, look, out refusal);
        refusal = "";
        if (BlockRegistry.IsLiquid(_world.GetBlock(pos)) || !BundleHolds(pos))
        {
            refusal = $"{BlockRegistry.Get(item).Name}: hängt nur unter einer Decke, einem Balken oder Laub.";
            return null;
        }
        return item;
    }

    private bool BundleHolds(BlockPos pos)
    {
        ushort above = _world.GetBlock(pos.Offset(0, 1, 0));
        return Trees.IsLeaves(above) || BlockRegistry.Get(above).Solid;
    }

    /// <summary>Ein frisches Bündel trocknet nach der Uhr, in warmer Luft schneller (<see cref="Larder.DryWarmth"/>).</summary>
    private double BundleHours(BlockPos pos) => HerbBundles.DryHours / Larder.DryWarmth(_climate.Temperature(pos.X, pos.Y, pos.Z, _calendar));

    private void DropBundleBelow(BlockPos pos)
    {
        var p = pos.Offset(0, -1, 0);
        ushort id = _world.GetBlock(p);
        if (!Meadow.IsBundle(id) || BundleHolds(p)) return;
        _world.SetByPlayer(p, BlockIds.Air);
        BroadcastBlock(p, BlockIds.Air);
        DropFromBlock(p, new ItemStack(id, 1));
    }
}
