using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Hof von allein“ (<see cref="Estate"/>). Aufgerufen wird alles aus GameServer.Modern.cs. Das Ernte-Portal steht in
/// GameServer.Estate.Gantry.cs, das Raumklima in GameServer.Estate.Climate.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseEstate(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        // Das Portal auf ein liegendes Stück Schiene setzen: Das Stück kommt zurück ins Gepäck, seine Schiene bringt das Portal mit
        if (!Estate.IsRail(id) || s.Inventory.SelectedStack.Id != BlockIds.FieldGantry) return false;
        if (GantryPlace(pos, Estate.RailAxis(id), Doors.FacingFromYaw(s.Yaw), out string refusal) is not { } placed)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, refusal));
            return true;
        }
        if (_players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, pos))) return true; // der Schaltkasten ist fest
        s.Inventory.TakeOne(s.Inventory.Selected);
        SetPlant(pos, placed);
        EmitPlaced(pos, placed);
        EstatePlaced(s, pos, placed);
        GiveOrDrop(s, BlockIds.FieldRail, 1, pos.Center);
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceEstate(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        switch (item)
        {
            case BlockIds.FieldRail:
                id = Estate.Rail(_world, pos, Estate.RailAxisFor(_world, pos, look));
                return true;
            case BlockIds.FieldGantry:
                id = GantryPlace(pos, RailBeside(pos), look, out refusal);
                return true;
            case BlockIds.ClimateUnit:
            {
                int wall = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
                bool floor = Cables.Carries(_world, pos.Offset(0, -1, 0), side: false);
                foreach (int f in (int[])[wall, .. floor ? (int[])[] : [look, look + 1, look + 3, look + 2]])
                    if (f >= 0 && Cables.Carries(_world, PowerNet.Step(pos, PowerNet.FacingDir(f)), side: true, PowerNet.FacingDir(f)))
                    {
                        id = Estate.ClimateBlock(f, standing: false, heats: false, on: false);
                        return true;
                    }
                id = floor ? Estate.ClimateBlock(look, standing: true, heats: false, on: false) : null;
                refusal = "Klimagerät: braucht eine feste Wand oder festen Boden.";
                return true;
            }
        }
        return false;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void EstatePlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Estate.RailAxis(id) >= 0) JoinRails(pos);
        if (Estate.IsGantry(id)) GantryAt(pos);
    }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void EstateRemoved(BlockPos pos, ushort removed)
    {
        if (Estate.IsGantry(removed)) ForgetGantry(pos);
        if (Estate.RailAxis(removed) >= 0) JoinRails(pos);
    }

    /// <summary>In jedem Takt.</summary>
    private void TickEstate()
    {
        TickClimateRooms();
        TickGantries();
    }

    /// <summary>So viele Watt will das Gerät (<see cref="ElectricPart.Device"/>) oder gibt der Erzeuger (<see cref="ElectricPart.Solar"/>).</summary>
    private double EstateWatts(BlockPos p, ushort id) =>
        Estate.IsGantry(id) ? GantryAt(p).Busy ? Estate.DriveWatts : Estate.IdleWatts
        : Estate.IsClimateUnit(id) ? ClimateUnitWatts(p) : 0;

    /// <summary>Das Gerät bekommt seinen Strom, zweimal je Sekunde.</summary>
    private void ServeEstate(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (Estate.IsClimateUnit(id))
        {
            ServeClimate(p, id, share, dt);
            return;
        }
        if (Estate.IsGantry(id)) GantryAt(p).Granted = share.Enough && share.Want >= Estate.DriveWatts;
        SetElectric(p, id, share.Enough);
    }

    /// <summary>Erste Zeile im Fenster; null nimmt die gewöhnliche („Braucht 60 W“).</summary>
    private string? EstateText(BlockPos p, ushort id, GridShare g) =>
        Estate.IsGantry(id) ? $"{GantryText(GantryAt(p))}\n{NeedText(g)}" : Estate.IsClimateUnit(id) ? $"{ClimateText(p)}\n{NeedText(g)}" : null;

    private static string NeedText(GridShare g) => g.Enough ? $"Braucht {Watts(g.Want)}" : $"Zu wenig Strom: {Watts(g.Got)} von {Watts(g.Want)}";
}
