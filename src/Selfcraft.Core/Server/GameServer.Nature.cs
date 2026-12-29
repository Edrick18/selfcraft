using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Die Gruppe Natur (<see cref="Nature"/>): setzen, was im Wasser steht, schwimmt oder hängt, die Teichbinse schneiden und Flechten fallen lassen.</summary>
public sealed partial class GameServer
{
    /// <summary>Spielstunden, bis eine geschnittene Teichbinse wieder steht, und die Kälte, unter der sie wartet (Vintage Story, tule).</summary>
    public const double TuleHours = 168, TuleTemperature = 4;

    /// <summary>
    /// Wo ein Stück der Gruppe oder eine Schwimmpflanze steht, wenn es an <paramref name="pos"/> gesetzt wird; null mit Begründung, wo es nicht hält.
    /// </summary>
    private ushort? NaturePlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        refusal = "";
        string name = BlockRegistry.Get(item).Name;
        ushort now = _world.GetBlock(pos), below = _world.GetBlock(pos.Offset(0, -1, 0));
        if (Nature.IsDead(item))
        {
            if (!BlockRegistry.IsLiquid(now)) return item; // an Land hält sie jeder feste Grund, das ist schon geprüft
            item = (ushort)(item - BlockIds.DeadCoral0 + BlockIds.DeadCoralInWater0);
        }
        if (Nature.IsWet(item))
        {
            ushort? wet = null;
            PlaceWaterlife(pos, item, look, ref wet, ref refusal);
            return wet;
        }
        if (Nature.Swims(item))
        {
            if (BlockRegistry.IsStillWater(below) && Streams.IndexOf(below) < 0 && !Waterlife.Is(below)) return item;
            refusal = $"{name}: schwimmt nur auf ruhigem Wasser.";
            return null;
        }
        if (Nature.IsLichen(item))
        {
            if (!BlockRegistry.IsLiquid(now) && LichenHolds(pos, item)) return item;
            refusal = $"{name}: hängt nur unter Laub, Holz oder einer festen Decke.";
            return null;
        }
        // die Wurzel der Teichbinse
        if (Soil.CanPlant(below) && !BlockRegistry.IsLiquid(now)) return BlockIds.TuleCut;
        refusal = $"{name}: wächst nur an Land in Erde.";
        return null;
    }

    private bool LichenHolds(BlockPos pos, ushort id)
    {
        ushort above = _world.GetBlock(pos.Offset(0, 1, 0));
        return above == id || Trees.IsLeaves(above) || Trees.IsAnyLog(above) || BlockRegistry.IsOpaque(above);
    }

    /// <summary>Was unter <paramref name="pos"/> hing und nun keinen Halt mehr hat, fällt mit allem darunter.</summary>
    private void DropLichenBelow(BlockPos pos)
    {
        for (var p = pos.Offset(0, -1, 0); _world.GetBlock(p) is var id && Nature.IsLichen(id) && !LichenHolds(p, id); p = p.Offset(0, -1, 0))
        {
            _world.SetByPlayer(p, BlockIds.Air);
            BroadcastBlock(p, BlockIds.Air);
            foreach (var drop in BlockDrops.Roll(id, null, _rng)) DropFromBlock(p, drop);
        }
    }

    /// <summary>Beim ersten Schnitt gibt die Teichbinse Dachstroh und lässt Stoppeln stehen; beim zweiten kommt die Wurzel heraus.</summary>
    private bool CutTule(BlockPos pos, ushort block)
    {
        if (block != BlockIds.Tule) return false;
        SetPlant(pos, BlockIds.TuleCut);
        StartBlockTimer(pos, BlockIds.TuleCut, TuleHours);
        return true;
    }
}
