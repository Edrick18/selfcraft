using System.Collections.Generic;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Bauen und Deko, Teil „Trophy“ am Server: die Geweihhalterung.</summary>
public sealed partial class GameServer
{
    /// <summary>Kennung beim Setzen der Halterung: an die angeklickte Wand, sonst an die Wand in Blickrichtung; null ohne Wand.</summary>
    private ushort? TrophyPlaceFor(BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        refusal = "Die Halterung braucht eine Wand.";
        int facing = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        ushort mount = (ushort)(TrophyIds.MountFacingBase(item) + facing);
        return TrophyHolds(TrophyWall(pos, mount), mount) ? mount : null;
    }

    private static BlockPos TrophyWall(BlockPos pos, ushort mount)
    {
        var (x, z) = Facings.Dir(TrophyIds.MountFacing(mount));
        return pos.Offset(x, 0, z);
    }

    /// <summary>Trägt der Block an <paramref name="wall"/> diese Halterung?</summary>
    private bool TrophyHolds(BlockPos wall, ushort mount)
    {
        ushort id = _world.GetBlock(wall);
        byte toMount = TrophyIds.MountFacing(mount) switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return BlockRegistry.IsOpaque(id) || Shapes.FaceFull(id, toMount) || ChiseledSideHolds(wall, TrophyIds.MountFacing(mount));
    }

    /// <summary>Nach jedem Entfernen: Halterungen an dieser Wand fallen herunter, samt dem, was daran hängt.</summary>
    private void TrophyRemoved(BlockPos pos)
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = pos.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            if (!TrophyIds.IsMount(id) || TrophyIds.MountFacing(id) != facing || TrophyHolds(pos, id)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropContainerContents(at);
            DropFromBlock(at, new ItemStack(TrophyIds.MountFacingBase(id), 1));
        }
    }

    // ---------------- Galionsfigur ----------------

    /// <summary>Am Boden merkt sich die Figur, wohin der Spieler beim Aufstellen sah: Ihr Gesicht zeigt zu ihm.</summary>
    private void TrophyPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (TrophyIds.IsFigurehead(id) && ContainerAt(pos) is { Kind: ContainerKind.TrophyFigure } c) c.Setting = Doors.FacingFromYaw(s.Yaw) + 1;
    }

    /// <summary>Am fertigen Segelboot (wie in Vintage Story): eine Figur an den Bug; eine andere kommt dafür zurück.</summary>
    private bool FitFigurehead(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !TrophyIds.IsFigurehead(held.Id) || ride.Def.Kind != BoatKind.SailBoat) return false;
        int at = ride.Parts.FindIndex(p => TrophyIds.IsFigurehead(p.Id));
        var old = at >= 0 ? ride.Parts[at] : ItemStack.Empty;
        if (old.Id == held.Id) return false; // dieselbe hängt schon: der Klick gehört dem Boot
        var taken = s.Inventory.Take(s.Inventory.Selected, 1);
        if (at >= 0) ride.Parts[at] = taken; else ride.Parts.Add(taken); // kommt beim Zerlegen zurück
        if (!old.IsEmpty) GiveOrDrop(s, old, e.Body.Position, send: false);
        SendInventory(s);
        ride.Still = 0;
        EmitSound(Audio.Sound.PlaceWood, e.Body.Position);
        return true;
    }

    /// <summary>Für den Probelauf: die Figur am Boden in eine Richtung drehen.</summary>
    public void FigureheadForTest(BlockPos pos, int facing) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.TrophyFigure } c) c.Setting = (facing & 3) + 1;
    });

    /// <summary>Wem welche Figur und welche Laterne an welchem Boot schon gemeldet ist.</summary>
    private Dictionary<(int Player, int Entity, bool Lantern), ushort> _boatDressSent = new();

    /// <summary>
    /// Sagt jedem, der ein Boot mit Figur oder Laterne kennt, welche es ist: beim Anbringen, und wenn das Boot neu in Sicht kommt. Die Bootsmeldung selbst
    /// bleibt, wie sie ist.
    /// </summary>
    internal void TrophyTick()
    {
        if (_tickCount % 10 != 0) return;
        var now = new Dictionary<(int, int, bool), ushort>();
        foreach (var e in _entities.All)
        {
            if (e is not { Removed: false, Boat: { } ride }) continue;
            ushort figure = ride.Parts.Find(p => TrophyIds.IsFigurehead(p.Id)).Id, lantern = LanternOf(ride); // GameServer.Boats.Lantern.cs
            if (figure == 0 && lantern == 0) continue;
            foreach (var s in _players.Values)
            {
                if (!s.KnownEntities.Contains(e.Id)) continue;
                if (figure != 0 && Fresh((s.Id, e.Id, false), figure)) s.Conn.Send(new FigureheadMsg(e.Id, figure));
                if (lantern != 0 && Fresh((s.Id, e.Id, true), lantern)) s.Conn.Send(new BoatLanternMsg(e.Id, lantern));
            }
        }
        _boatDressSent = now;

        bool Fresh((int, int, bool) key, ushort item)
        {
            now[key] = item;
            return _boatDressSent.GetValueOrDefault(key) != item;
        }
    }

    /// <summary>Mit einem passenden Stück in der Hand hängt man es auf, mit leerer Hand nimmt man es wieder herunter.</summary>
    internal bool TrophyUseMount(int player, BlockPos pos)
    {
        if (PlayerById(player) is not { } s) return false;
        if (ContainerAt(pos) is not { Kind: ContainerKind.TrophyMount } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty)
        {
            if (c.Slots[0].IsEmpty) return true;
            var taken = c.Slots[0];
            c.Slots[0] = ItemStack.Empty;
            s.Inventory.SetSlot(s.Inventory.Selected, taken);
            EmitPut(taken.Id, pos.Center, taken: true);
        }
        else if (!TrophyIds.Mountable(held.Id))
        {
            Reply(s, "An die Halterung kommen Geweih, Trophäe, Axt, Schwert, Keule, Speer, Bogen oder Schild.");
            return true;
        }
        else if (!c.Slots[0].IsEmpty)
        {
            Reply(s, "An der Halterung hängt schon etwas.");
            return true;
        }
        else
        {
            var taken = s.Inventory.Take(s.Inventory.Selected, 1);
            c.Slots[0] = taken;
            EmitPut(taken.Id, pos.Center);
        }
        SendInventory(s);
        return true;
    }
}
