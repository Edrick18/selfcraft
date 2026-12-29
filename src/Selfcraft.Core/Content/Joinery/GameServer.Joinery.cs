using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>Eine Kerze aus der Hand zu der Kerze oder dem Bund an dieser Stelle stellen (bis <see cref="Lamps.MaxBunch"/>).</summary>
    /// <summary>Hohe Vitrine: hineinstellen und herausnehmen wie bei den Ablagen (<see cref="Shelves"/>).</summary>
    internal bool UseTallCase(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (ContainerAt(pos) is not { } c) return true;
        UsePlace(s, c, Shelves.PlaceAt(block, s.UseSpot, c.Slots, s.Inventory.SelectedStack.Id), sneak);
        return true;
    }

    internal bool UseCandleBunch(int player, BlockPos pos, ushort block)
    {
        int n = Lamps.BunchCount(block);
        if (n == 0 || PlayerById(player) is not { } s || s.Inventory.SelectedStack is not { IsEmpty: false } held || held.Id != Lamps.Candle) return false;
        if (n >= Lamps.MaxBunch)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Mehr als {Lamps.MaxBunch} Kerzen passen nicht zusammen."));
            return true;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        SetPlant(pos, Lamps.Bunch(n + 1));
        EmitSound(Sound.Pluck, pos.Center);
        return true;
    }
}
