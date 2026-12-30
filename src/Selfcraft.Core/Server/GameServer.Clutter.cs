using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public partial class GameServer
{
    /// <summary>Wie ein Stück gesetzt steht: Was an die Wand gehört, kehrt der angeklickten Seite den Rücken, alles andere richtet sich nach dem Blick.</summary>
    private static ushort ClutterPlaced(PlayerSession s, ushort id, int face) =>
        Clutter.PieceOf(id) is { Spot: ClutterSpot.Wall or ClutterSpot.Lean } && Clutter.FacingFromFace(face) is { } onWall
            ? Clutter.Make(Clutter.IndexOf(id), true, onWall)
            : Facings.Make(Facings.Base(id), Doors.FacingFromYaw(s.Yaw));

    /// <summary>Ragte ein großes Stück hier in feste Blöcke? Dann bleibt es in der Hand.</summary>
    private bool ClutterCrowded(PlayerSession s, BlockPos pos, ushort id, int face)
    {
        if (Clutter.PieceOf(id) is not { Over.Any: true } piece || ClutterFits(pos, ClutterPlaced(s, id, face))) return false;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{piece.Name}: Hier ist nicht genug Platz, das Stück ragt über seinen Block hinaus."));
        return true;
    }

    private bool ClutterFits(BlockPos pos, ushort id)
    {
        foreach (var (dx, dy, dz) in Clutter.ReachOf(id))
            if (BlockRegistry.IsSolid(_world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz))) return false;
        return true;
    }

    /// <summary>
    /// Ruinen-Zierat (<see cref="Clutter"/>) mit Pechleim in der Hand wiederherstellen (Vintage Story): Ein Stück davon genügt, die Blickrichtung bleibt.
    /// Danach lässt es sich abbauen und woanders aufstellen.
    /// </summary>
    private bool UseClutter(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Clutter.IsBrittle(id) || s.Inventory.SelectedStack.Id != ItemIds.Pitch) return false;
        ushort mended = Clutter.Repaired(id);
        if (!Creative(s))
        {
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
        }
        _world.SetByPlayer(pos, mended);
        BroadcastBlock(pos, mended);
        EmitSound(Sounds.Placed(mended), pos.Center);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{BlockRegistry.Get(mended).Name}: wiederhergestellt."));
        return true;
    }
}
