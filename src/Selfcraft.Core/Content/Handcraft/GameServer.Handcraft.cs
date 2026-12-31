using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Handcraft: Schrankteile benutzen und setzen. Freie Stützbalken stehen in Beam.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick auf ein Schrankteil: Türen in der Hand werden eingehängt, geschlossene gehen auf. Offen oder ohne Türen ist es ein Regal; die leere Hand
    /// auf einem leeren Platz macht zu, mit Umschalt hängt sie die Türen aus.
    /// </summary>
    internal bool HandcraftUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!Cabinets.Is(block) || PlayerById(player) is not { } s) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var doors = Cabinets.DoorsOf(block);
        if (HandIds.IsCabinetDoor(held.Id))
        {
            if (doors != CabinetDoors.None) Reply(s, "Hier hängen schon Türen.");
            else if (HandIds.WoodOf(held.Id) != Cabinets.WoodOf(block)) Reply(s, "Die Türen müssen aus demselben Holz sein wie der Schrank.");
            else
            {
                s.Inventory.Take(s.Inventory.Selected, 1);
                SendInventory(s);
                SetCabinet(pos, Cabinets.With(block, held.Id >= HandIds.GlassDoor ? CabinetDoors.GlassOpen : CabinetDoors.SolidOpen));
                EmitPlaced(pos, block);
            }
            return true;
        }
        if (sneak && held.IsEmpty && doors != CabinetDoors.None)
        {
            SetCabinet(pos, Cabinets.With(block, CabinetDoors.None));
            GiveOrDrop(s, new ItemStack(Cabinets.DoorItem(block), 1), pos.Center);
            EmitSound(Sound.BreakWood, pos.Center, 0.5f, 1.4f);
            return true;
        }
        if (Cabinets.IsShut(block))
        {
            SwingCabinet(pos, block);
            return true;
        }
        int place = Cabinets.PlaceAt(block, s.UseSpot);
        if (held.IsEmpty && c.Slots[place].IsEmpty && doors != CabinetDoors.None)
        {
            SwingCabinet(pos, block);
            return true;
        }
        if (!UseGrowBag(s, c, place)) UsePlace(s, c, place, sneak);
        return true;
    }

    private void SwingCabinet(BlockPos pos, ushort block)
    {
        var now = Cabinets.Swung(Cabinets.DoorsOf(block));
        SetCabinet(pos, Cabinets.With(block, now));
        EmitSound(now is CabinetDoors.SolidOpen or CabinetDoors.GlassOpen ? Sound.DoorOpen : Sound.DoorClose, pos.Center, 0.6f, 1.2f);
    }

    private void SetCabinet(BlockPos pos, ushort now)
    {
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
    }

    /// <summary>Kennung beim Setzen eines Schrankteils.</summary>
    private ushort? CabinetPlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        return Cabinets.Placed(_world, pos, item, Doors.FacingFromYaw(s.Yaw), face);
    }

    /// <summary>Der Block ist weg: Inhalt und eingehängte Türen fallen heraus.</summary>
    private void HandcraftRemoved(BlockPos pos, ushort removed)
    {
        if (!Cabinets.Is(removed)) return;
        DropContainerContents(pos);
        if (Cabinets.DoorItem(removed) is > 0 and var door) DropFromBlock(pos, new ItemStack(door, 1));
    }
}
