using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Heizkörper (<see cref="Steam"/>) am Raumklima (GameServer.Thermal.cs): Solange er Dampf hat, ist er ein Heizer wie in RimWorld mit
/// <see cref="Steam.RadiatorTarget"/> als Wunschtemperatur. Läuft im selben Raum ein Klimagerät, bestimmt das allein.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Will der Heizkörper Dampf: Ist sein Raum geschlossen und nicht schon so warm, wie er ihn macht?</summary>
    private bool RadiatorWants(BlockPos p)
    {
        if (ClimateRoomAt(p) is not { IsRoom: true } room || room.Units.Any(ClimateRuns)) return false;
        AirRoom(room);
        // im Sommer bleibt er kalt, auch wenn ein Raum dann noch kühl ist wie ein Keller
        return Outdoor(room) < Steam.RadiatorTarget && room.State.T < Steam.RadiatorTarget + Estate.ClimateSlack;
    }

    /// <summary>Ein Takt der Mechanik: den Block warm oder kalt zeigen und die Luft seines Raums nachführen.</summary>
    private void HeatRoom(BlockPos p, ushort id)
    {
        bool hot = _steamed.Contains(p);
        if (Modern.IsOn(id) != hot) SetSteamBlock(p, Modern.With(id, hot));
        if (hot && ClimateRoomAt(p) is { IsRoom: true } room) AirRoom(room);
    }
}
