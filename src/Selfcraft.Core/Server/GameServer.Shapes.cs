using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauteile: Treppen, Halbblöcke und Schornsteine setzen (<see cref="Shapes"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Kommt das Ding in der Hand in den Block hinein, der schon dort steht? <c>true</c>, wenn das Setzen damit erledigt ist.
    /// Ein zweiter Halbblock desselben Baustoffs macht den ersten voll: Dort steht dann der volle Block.
    /// </summary>
    private bool PlaceInto(PlayerSession s, BlockPos pos, ushort current, byte slot, byte face, PlaceSpot spot)
    {
        if (!Shapes.IsSlab(current) || s.Dead || slot >= Inventory.FirstContent || !Shapes.Completes(current, s.Inventory[slot].Id)) return false;
        if (!InReach(s, pos) || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, pos)))
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return true;
        }
        s.Inventory.TakeOne(slot);
        ushort full = Shapes.MaterialOf(current);
        _world.SetByPlayer(pos, full);
        BroadcastBlock(pos, full);
        EmitPlaced(pos, full);
        SendInventory(s);
        return true;
    }

    /// <summary>Kennung, die das Bauteil beim Setzen bekommt; null, wenn dort jemand steht.</summary>
    private ushort? PlaceShape(PlayerSession s, BlockPos pos, ushort item, int look, byte face, PlaceSpot spot, out string refusal)
    {
        refusal = "";
        ushort placed = Shapes.PlacedAt(_world, pos, item, look, face, spot, s.Sneaking);
        return _players.Values.Any(p => !Spectating(p) && PlayerBody.IntersectsShape(p.Position, pos, placed)) ? null : placed;
    }
}
