using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Feuer, Eis und Vorräte am Raumklima (GameServer.Thermal.cs): was im Raum heizt und kühlt, und wie lange Eis darin hält.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Feuer im Raum und in seinen Wänden, und was darin raucht oder als Gefäß dasteht.</summary>
    private void FindHeaters(ClimateRoom room, ClimateRoom? before)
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

        void Look(BlockPos p)
        {
            ushort id = _world.GetBlock(p);
            if (id == BlockIds.Air) return;
            if (RoomHeat.IsHeater(id)) found.Add(p);
            if (RoomSmoke.IsSmoky(id)) smoky.Add(p);
        }
    }

    /// <summary>Kälteleistung aller Fässer und Eimer im Raum, in denen Eis liegt.</summary>
    private double IceWatts(ClimateRoom room) => room.Vessels.Sum(p => VesselWithIce(p)?.Watts ?? 0);

    /// <summary>
    /// So viele Spielstunden hält in diesem Fass oder Eimer gerade ein Eisklumpen, unendlich viele bei Frost: im geschlossenen Raum nach der Kühlung, die das
    /// Gefäß leistet, höchstens so lange wie in Luft von der Wärme des Raums.
    /// </summary>
    private double VesselMeltHours(BlockPos p, IceVessels.Vessel v)
    {
        if (RoomWith(p) is not { } room) return IceVessels.OpenAirHours(v, StoreClimate(p).Temperature);
        AirRoom(room);
        double all = IceWatts(room);
        if (VesselWithIce(p) is null) all += v.Watts; // noch leer: so lange hielte es
        // Ist es wärmer als das Ziel, läuft es voll; sonst schmilzt nur, was nötig ist, um die Kälte zu halten
        double share = room.State.T > RoomHeat.IceTarget + 0.5 ? 1
            : System.Math.Clamp(-Thermal.Loss(RoomHeat.IceTarget, LinksOf(room, Outdoor(room))) / (all * Thermal.PowerPerWatt), 0, 1);
        return IceVessels.RoomHours(v, room.State.T, share);
    }

    /// <summary>Zeile im Fenster eines Fasses mit Eis: was es dem Raum bringt.</summary>
    private string VesselRoomText(BlockPos p)
    {
        if (RoomWith(p) is not { } room) return "Kein geschlossener Raum";
        AirRoom(room);
        return $"Raum: {Degrees(room.State.T)}";
    }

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
        double rate = Farming.PerishRate(t) * (c.Kind == ContainerKind.Amphora ? Content.VariantBlocks.AmphoraKeeps : 1);
        bool cellar = room.IsCellar && room.SoilWeight > 0.5;
        if (rate <= 0) return cellar ? $"Keller, {Degrees(t)}: gefroren" : $"{Degrees(t)}: gefroren";
        return cellar ? $"Keller, {Degrees(t)}: Essen verdirbt mit {rate * 100:0} %" : $"{Degrees(t)}: Essen verdirbt mit {rate * 100:0} %";
    }
}
