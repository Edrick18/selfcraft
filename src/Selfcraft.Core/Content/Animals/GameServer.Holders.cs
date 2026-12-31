using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Halter vorn und Bettrolle hinten am Reittier (Content/Animals/Holders.cs)
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick mit einer Bettrolle schnallt sie hinter den Sattel; mit Umschalt steckt man Waffe, Werkzeug oder Topf in einen Halter, zuerst auf der Seite,
    /// auf der man steht. True: Der Klick ist verbraucht.
    /// </summary>
    private bool HangOn(PlayerSession s, ServerEntity e, Steed m, ItemStack held, bool sneak)
    {
        bool roll = Holders.IsBedroll(held.Id);
        if (held.IsEmpty || !roll && !(sneak && Holders.Takes(held.Id))) return false;
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        if (!MayUseMount(s, m)) { DenyMount(s); return true; }
        Bind(e, m);
        int slot;
        if (roll)
        {
            slot = Mounts.PillionSlot;
            if (!m.Slots[slot].IsEmpty) { Say("Hinter dem Sattel ist schon etwas festgeschnallt."); return true; }
            if (m.Slots[Mounts.SaddleSlot].IsEmpty) { Say("Die Bettrolle hängt am Sattel: Leg zuerst den Sattel auf."); return true; }
        }
        else
        {
            var way = s.Position - e.Body.Position;
            bool right = way.X * System.Math.Cos(e.Yaw) - way.Z * System.Math.Sin(e.Yaw) >= 0;
            slot = right ? Mounts.RightHolder : Mounts.LeftHolder;
            if (!m.Slots[slot].IsEmpty) slot = right ? Mounts.LeftHolder : Mounts.RightHolder;
            if (!m.Slots[slot].IsEmpty) { Say("Beide Halter sind besetzt."); return true; }
        }
        m.Slots[slot] = held with { Count = 1 };
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.Pickup, e.Body.Position + new Vec3d(0, 1.2, 0));
        LootChanged(e);
        SendMounts();
        return true;
    }

    /// <summary>Für den Probelauf: was in den Haltern steckt und hinten aufliegt.</summary>
    public void SetMountGearForTest(int entity, ItemStack right, ItemStack left, ushort bedroll) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is not { } e || MountOf(e) is not { } m) return;
        (m.Slots[Mounts.RightHolder], m.Slots[Mounts.LeftHolder]) = (right, left);
        m.Slots[Mounts.PillionSlot] = bedroll == 0 ? ItemStack.Empty : new ItemStack(bedroll, 1);
        ResendEntity(e);
        SendMounts();
    });
}
