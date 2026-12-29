using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Timberwork am Server: wie die Blöcke gesetzt werden und dass Banner und Tapeten mit ihrer Wand fallen.</summary>
public sealed partial class GameServer
{
    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn es hier nicht geht.</summary>
    private ushort? TimberPlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        int look = Doors.FacingFromYaw(s.Yaw);
        int side = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 }; // die Richtung zur angeklickten Wand
        if (TimberworkPack.IsBeam(item))
        {
            int wood = TimberworkPack.BeamWood(item);
            // Strebe: sie steigt von der angeklickten Seite weg, auf dem Boden angeklickt in Blickrichtung
            if (s.Sneaking) return TimberworkPack.BeamId(wood, TimberworkPack.Brace + (side >= 0 ? (side + 2) & 3 : look));
            return TimberworkPack.BeamId(wood, face is 0 or 1 ? TimberworkPack.BeamX : face is 4 or 5 ? TimberworkPack.BeamZ : TimberworkPack.Post);
        }
        if (TimberworkPack.IsTimber(item)) return (ushort)(item + LaidLogs.AxisFor(face, s.Sneaking, s.Yaw));
        if (TimberworkPack.IsCorner(item)) return (ushort)(item + look); // die Enden stehen zum Betrachter hin über
        if (TimberworkPack.IsBanner(item))
        {
            int design = TimberworkPack.BannerDesign(item);
            if (side >= 0 && TimberWallHolds(pos, side)) return TimberworkPack.BannerId(design, 2 + side);
            if (BlockRegistry.IsSolid(_world.GetBlock(pos.Offset(0, -1, 0)))) return TimberworkPack.BannerId(design, look & 1);
            refusal = "Das Banner braucht eine Wand oder festen Boden.";
            return null;
        }
        if (TimberworkPack.IsCover(item))
        {
            foreach (int f in side >= 0 ? (int[])[side] : [look, (look + 1) & 3, (look + 3) & 3, (look + 2) & 3])
                if (TimberWallHolds(pos, f)) return TimberworkPack.CoverId(TimberworkPack.CoverPattern(item), f);
            refusal = "Die Tapete braucht eine feste Wand.";
            return null;
        }
        if (TimberworkPack.IsChair(item))
        {
            // wie der Stuhl der Möbel: zum Tisch daneben, sonst zum Spieler
            foreach (int f in (int[])[look, look + 1, look + 3, look + 2])
            {
                var (dx, dz) = Facings.Dir(f);
                ushort table = _world.GetBlock(pos.X + dx, pos.Y, pos.Z + dz);
                if (Furniture.IsTable(table) || TimberworkPack.IsTable(table)) return TimberworkPack.ChairFacing(f & 3);
            }
            return TimberworkPack.ChairFacing((look + 2) & 3);
        }
        return item;
    }

    /// <summary>Steht in Richtung <paramref name="facing"/> eine Wand, die etwas trägt?</summary>
    private bool TimberWallHolds(BlockPos pos, int facing)
    {
        var (x, z) = Facings.Dir(facing);
        ushort wall = _world.GetBlock(pos.X + x, pos.Y, pos.Z + z);
        byte toward = facing switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return BlockRegistry.IsOpaque(wall) && BlockRegistry.IsSolid(wall) || Shapes.FaceFull(wall, toward) || ChiseledSideHolds(pos.Offset(x, 0, z), facing);
    }

    /// <summary>Nach jedem Entfernen: Wandbanner und Tapeten an dieser Stelle fallen ab.</summary>
    private void TimberRemoved(BlockPos pos, ushort removed)
    {
        // Auch wenn Tisch oder Stuhl selbst fällt: was darauf stand, hat keinen Halt mehr
        if (TimberworkPack.IsTable(removed) || TimberworkPack.IsChair(removed)) DropStanding(pos, removed);
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = pos.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            bool hangs = TimberworkPack.IsWallBanner(id) && TimberworkPack.BannerState(id) - 2 == facing
                || TimberworkPack.IsCover(id) && TimberworkPack.CoverFacing(id) == facing;
            if (!hangs || TimberWallHolds(at, facing)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropFromBlock(at, new ItemStack(TimberworkPack.ItemOf(id), 1));
        }
    }
}
