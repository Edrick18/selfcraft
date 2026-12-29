using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public partial class GameServer
{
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
