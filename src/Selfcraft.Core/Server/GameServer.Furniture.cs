using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauen und Einrichten, Gruppe „Möbel“ (<see cref="Furniture"/>). Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseFurniture(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (sneak || !Furniture.Is(id) && !Content.TimberworkPack.IsChair(id) && !Content.HomeIds.IsSeat(id) && !Content.HouseIds.IsSeat(id) && !Content.GardenIds.IsSeat(id) && !Graves.IsBench(id)) return false;
        return CoverSeat(s, pos, id) || Sit(s, pos, id);
    }

    /// <summary>Gefärbtes Leinen auf dem Stuhl, Rohfell auf dem Baumstumpf: Das Neue kommt darauf, das Alte zurück.</summary>
    private bool CoverSeat(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Furniture.Covered(id, s.Inventory.SelectedStack.Id) is not { } covered) return false;
        s.Inventory.Take(s.Inventory.Selected, 1);
        if (Furniture.CoverOf(id) is not 0 and var old) GiveOrDrop(s, new ItemStack(old, 1), pos.Center, send: false);
        _world.SetByPlayer(pos, covered);
        BroadcastBlock(pos, covered);
        SendInventory(s);
        EmitSound(Sound.Lie, pos.Center, 0.6f, 1.3f);
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceFurniture(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        id = Furniture.Placed(_world, pos, item, look);
        return true;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void FurniturePlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        // Der zweite Tisch gibt die Richtung vor: Stand der erste noch für sich, dreht er seine Bohlen mit
        ushort item = Modern.ItemOf(id);
        if (item is not (Furniture.WoodTable or Furniture.SteelTable)) return;
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            var beside = pos.Offset(dx, 0, dz);
            ushort there = _world.GetBlock(beside);
            if (!Furniture.Is(there) || Modern.ItemOf(there) != item || there == id || !Furniture.StandsWith(_world, beside, item, 1)) continue;
            _world.SetByPlayer(beside, id);
            BroadcastBlock(beside, id);
        }
    }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void FurnitureRemoved(BlockPos pos, ushort removed)
    {
        DropStanding(pos, removed); // auch wenn der Tisch selbst fällt: Kerze und Topf darauf haben keinen Halt mehr
    }

    /// <summary>In jedem Takt.</summary>
    private void TickFurniture()
    {
        foreach (var s in _players.Values)
            if (s.Chair is { } chair && SeatOf(s) is null && _world.HasChunk(chair.At.Chunk)) StandUp(s, SitMsg.Anywhere, quiet: true); // das Möbel ist weg
    }

    // ---------------- Sitzen ----------------

    /// <summary>Der Sitz unter dem Spieler, null, wenn er nicht sitzt oder das Möbel weg ist.</summary>
    private SeatDef? SeatOf(PlayerSession s) => s.Chair is { } chair ? Furniture.SeatOf(_world.GetBlock(chair.At)) : null;

    /// <summary>Hinsetzen. Wie im Boot bestimmt von da an der Platz, wo der Spieler ist (<see cref="HandleMove"/>).</summary>
    private bool Sit(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Furniture.SeatOf(id) is not { } seat) return false;
        if (s.Chair?.At == pos) return true;
        int facing = Furniture.SitFacing(_world, pos, id, Doors.FacingFromYaw(s.Yaw));
        string? no = _players.Values.Any(p => p.Id != s.Id && p.Chair?.At == pos) ? "Hier sitzt schon jemand."
            : !Furniture.HasHeadroom(_world, pos, seat, facing) ? "Hier ist kein Platz zum Sitzen." : null;
        if (no is not null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, no));
            return true;
        }
        var from = s.Chair is null && !s.Carried ? s.Position : s.SatFrom;
        QuitSeat(s); // vom Boot oder vom Stuhl daneben
        (s.Chair, s.SatFrom) = ((pos, facing), from);
        ShiftTo(s, Furniture.SitFeet(pos, seat, facing));
        foreach (var p in _players.Values) p.Conn.Send(new SitMsg(s.Id, true, pos, (byte)facing));
        EmitSound(Sound.Lie, pos.Center, 0.45f, 1.25f);
        return true;
    }

    /// <summary>
    /// Aufstehen, am liebsten in Richtung <paramref name="wish"/> (0–3, sonst egal): auf einen freien Platz neben dem Möbel (<see cref="Furniture.StandSpot"/>),
    /// sonst dahin, wo man vor dem Hinsetzen stand. Ist auch der zugebaut, bleibt man sitzen; <paramref name="quiet"/>: ohne Absage, wenn nicht der
    /// Spieler selbst aufstehen wollte (sie käme sonst in jedem Takt).
    /// </summary>
    private void StandUp(PlayerSession s, int wish, bool quiet = false)
    {
        if (s.Chair is null) return;
        if (StandingPlace(s, wish) is var spot && PlayerBody.Collides(_world, spot))
        {
            if (!quiet) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Hier ist kein Platz zum Aufstehen."));
            return;
        }
        LeaveChair(s);
        ShiftTo(s, spot);
        s.Conn.Send(new TeleportMsg(spot));
    }

    /// <summary>Wo der Spieler steht oder nach dem Aufstehen stünde; so wird er auch gespeichert.</summary>
    private Vec3d StandingPlace(PlayerSession s, int wish = SitMsg.Anywhere) => s.Chair is not { } chair ? s.Position
        : Furniture.StandSpot(_world, chair.At, chair.Facing, wish is >= 0 and < 4 ? wish : -1) ?? s.SatFrom;

    // ---------------- Auf dem Boden ----------------

    /// <summary>So weit darf sich rühren, wer auf dem Boden sitzt; wer weiter kommt (er läuft oder fällt), ist aufgestanden.</summary>
    private const double FloorSlack = 0.6;

    /// <summary>Sich ohne Möbel hinsetzen: nur, wer weder liegt noch schon sitzt oder gefahren wird. Alle anderen sehen es.</summary>
    private void SitOnFloor(PlayerSession s)
    {
        if (s.Dead || s.SleepPos is not null || s.Carried || s.Chair is not null || s.FloorSeat is not null) return;
        s.FloorSeat = s.Position;
        foreach (var p in _players.Values) p.Conn.Send(new SitMsg(s.Id, true, default, SitMsg.Anywhere));
    }

    private void LeaveFloor(PlayerSession s)
    {
        if (s.FloorSeat is null) return;
        s.FloorSeat = null;
        foreach (var p in _players.Values) p.Conn.Send(new SitMsg(s.Id, false, default, SitMsg.Anywhere));
    }

    /// <summary>Den Platz frei machen. Wo der Spieler danach ist, bestimmt, wer das aufruft (Tod, Bett, Boot, Teleport).</summary>
    private void LeaveChair(PlayerSession s)
    {
        LeaveFloor(s);
        if (s.Chair is not { } chair) return;
        s.Chair = null;
        s.FallStartY = null;
        foreach (var p in _players.Values) p.Conn.Send(new SitMsg(s.Id, false, chair.At, SitMsg.Anywhere));
    }

    private void ShiftTo(PlayerSession s, Vec3d feet)
    {
        s.Position = s.LastTickPosition = feet;
        s.FallStartY = null;
        s.Speed = 0;
        foreach (var p in _players.Values)
            if (p.Id != s.Id) p.Conn.Send(new PlayerMovedMsg(s.Id, feet, s.Yaw, s.Pitch));
    }
}
