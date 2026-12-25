using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Räume heizen mit Feuer und kühlen mit Eis (<see cref="RoomHeat"/>), auf dem Raumklima von GameServer.Estate.Climate.cs. Die Luft ändert sich
/// allmählich und nur, wenn jemand danach fragt. Nach dem Laden gilt ein Raum, in dem es brennt, als schon warm.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Feuer im Raum und in seinen Wänden; die Luft übernimmt er von dem Raum, der bisher hier war (<paramref name="before"/>).</summary>
    private void FindHeaters(ClimateRoom room, BlockPos at, ClimateRoom? before)
    {
        var found = new HashSet<BlockPos>();
        var smoky = new HashSet<BlockPos>();
        foreach (var c in room.Cells)
        {
            Look(c);
            for (int d = 0; d < 6; d++) Look(PowerNet.Step(c, d));
        }
        FindSmokers(room, smoky, before);
        room.Heaters = [.. found];
        room.Vessels = [.. room.Cells.Where(c => IceVessels.Of(_world.GetBlock(c)) is not null)];
        if (before is null)
        {
            var (heat, chill) = AirGoals(room, AirTemperature(at.X, at.Y, at.Z));
            (room.Heat, room.Chill) = (heat, chill);
        }
        else if (before.IsRoom) (room.Heat, room.Chill) = (before.Heat, before.Chill);
        room.Aired = before is { IsRoom: true, Aired: >= 0 } ? before.Aired : _tickCount;

        void Look(BlockPos p)
        {
            ushort id = _world.GetBlock(p);
            if (id == BlockIds.Air) return;
            if (RoomHeat.IsHeater(id)) found.Add(p);
            if (RoomSmoke.IsSmoky(id)) smoky.Add(p);
        }
    }

    /// <summary>Wohin Feuer und Eis die Luft des Raums gerade bringen (Grad wärmer, Grad kälter).</summary>
    private (double Heat, double Chill) AirGoals(ClimateRoom room, double air)
    {
        double natural = NaturalClimate(room, air), watts = 0;
        bool house = false;
        foreach (var p in room.Heaters)
        {
            ushort id = _world.GetBlock(p);
            double own = RoomHeat.Watts(id);
            if (own <= 0 && Stoves.Of(id) is { } stove && EmbersAt(p)) own = RoomHeat.StoveWatts(stove) * RoomHeat.EmberShare;
            watts += own;
            house |= own > 0 && HeatsRoom(p);
        }
        double heat = watts > 0 ? RoomHeat.HeatGoal(natural, watts, room.Info.Cells, house) : 0;
        double cold = IceWatts(room);
        return (heat, cold > 0 ? RoomHeat.ChillGoal(natural + heat, cold, room.Info.Cells) : 0);
    }

    /// <summary>Kälteleistung aller Fässer und Eimer im Raum, in denen Eis liegt.</summary>
    private double IceWatts(ClimateRoom room) => room.Vessels.Sum(p => VesselWithIce(p)?.Watts ?? 0);

    /// <summary>Macht Eis diesen Raum gerade spürbar kälter, als er sonst wäre?</summary>
    private static bool IsIced(ClimateRoom room, double air) =>
        room.Chill > 0 && RoomHeat.Air(NaturalClimate(room, air), room.Heat, 0) - AiredClimate(room, air) > 0.05;

    /// <summary>
    /// So viele Spielstunden hält in diesem Fass oder Eimer gerade ein Eisklumpen, unendlich viele bei Frost: im geschlossenen Raum nach der Kühlung, die das
    /// Gefäß leistet, höchstens so lange wie im Freien bei der Wärme, die der Raum ohne Eis hätte.
    /// </summary>
    private double VesselMeltHours(BlockPos p, IceVessels.Vessel v)
    {
        if (RoomWith(p) is not { } room) return IceVessels.OpenAirHours(v, StoreClimate(p).Temperature);
        double air = AirTemperature(p.X, p.Y, p.Z);
        AirRoom(room, air);
        double without = RoomHeat.Air(NaturalClimate(room, air), room.Heat, 0);
        double all = IceWatts(room);
        if (VesselWithIce(p) is null) all += v.Watts; // noch leer: so lange hielte es
        return IceVessels.RoomHours(v, without, room.Info.Cells, all);
    }

    /// <summary>Zeile im Fenster eines Fasses mit Eis: was es dem Raum bringt.</summary>
    private string VesselRoomText(BlockPos p)
    {
        if (RoomWith(p) is not { } room) return "Kein geschlossener Raum";
        double air = AirTemperature(p.X, p.Y, p.Z);
        AirRoom(room, air);
        return $"Raum: {Degrees(KeptClimate(room, air, store: true) ?? NaturalClimate(room, air))}";
    }

    /// <summary>Die Luft des Raums nachführen, höchstens einmal je Takt.</summary>
    private void AirRoom(ClimateRoom room, double air)
    {
        if (!room.IsRoom || room.Aired == _tickCount) return;
        double seconds = room.Aired < 0 ? 0 : (_tickCount - room.Aired) * _options.FireSpeed / TicksPerSecond;
        room.Aired = _tickCount;
        if (room.Heat <= 0 && room.Chill <= 0 && room.Heaters.Count == 0 && room.Vessels.Count == 0) return;
        var (heat, chill) = AirGoals(room, air);
        room.Heat = Estate.Regulate(room.Heat, heat, heat > 0 ? RoomHeat.Rate : Estate.DriftRate, seconds);
        room.Chill = Estate.Regulate(room.Chill, chill, chill > 0 ? RoomHeat.Rate : Estate.DriftRate, seconds);
    }

    /// <summary>Luft, die der Raum ohne Heizkörper und Klimagerät hat: <see cref="NaturalClimate"/>, dazu Feuer und Eis.</summary>
    private static double AiredClimate(ClimateRoom room, double air) => RoomHeat.Air(NaturalClimate(room, air), room.Heat, room.Chill);

    /// <summary>Hier brennt neu etwas, das den Raum wärmt: Er soll seine Feuer neu suchen. Geht eines aus, merkt er es von selbst.</summary>
    private void HeaterChanged(BlockPos pos, ushort id)
    {
        bool heats = RoomHeat.IsHeater(id), smokes = RoomSmoke.IsSmoky(id);
        if (!heats && !smokes) return;
        if (_climateRooms.TryGetValue(pos, out var room) && New(room)) room.Stale = true;
        for (int d = 0; d < 6; d++)
            if (_climateRooms.TryGetValue(PowerNet.Step(pos, d), out var beside) && New(beside)) beside.Stale = true;

        bool New(ClimateRoom r) => heats && !r.Heaters.Contains(pos) || smokes && !r.Smokers.Contains(pos);
    }

    /// <summary>Zeile im Fenster eines Vorrats: wie warm es dort ist und wie schnell Essen verdirbt. Leer, wenn in dieser Welt nichts verdirbt.</summary>
    private string StoreText(BlockContainer c)
    {
        if (_info.Settings.FoodSpoilSpeed <= 0) return "";
        var (t, room) = StoreClimate(c.Pos);
        return $"{(room.IsCellar && room.SoilWeight > 0.5 ? "Keller, " : "")}{Degrees(t)}: Essen verdirbt mit {Farming.PerishRate(t) * 100:0} %";
    }

    /// <summary>Für Tests: freie Blöcke des Raums, wie sie die Heizung rechnet; 0 ohne Raum.</summary>
    public int RoomCellsForTest(BlockPos p)
    {
        int cells = 0;
        RunOnTick(() => cells = ClimateRoomAt(p) is { IsRoom: true } room ? room.Info.Cells : 0);
        return cells;
    }
}
