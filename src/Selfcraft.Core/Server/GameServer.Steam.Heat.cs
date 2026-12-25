using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Heizkörper (<see cref="Steam"/>) am Raumklima (GameServer.Estate.Climate.cs): Solange sie Dampf haben, steigt die Luft ihres geschlossenen
/// Raums auf <see cref="Steam.RadiatorTarget"/>. Um wie viel Grad sie ihn schon erwärmt haben, steht in jedem ihrer Behälter (Timer) und
/// übersteht so das Speichern. Läuft im selben Raum ein Klimagerät, bestimmt das allein.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Will der Heizkörper Dampf: Ist sein Raum geschlossen und ohne ihn kälter, als er ihn macht? Ist es draußen schon so warm, bleibt er kalt, auch
    /// wenn ein kleiner Raum dann noch kühl ist wie ein Keller.
    /// </summary>
    private bool RadiatorWants(BlockPos p) => AirTemperature(p.X, p.Y, p.Z) is var air && air < Steam.RadiatorTarget && ClimateRoomAt(p) is { IsRoom: true } room
        && !room.Units.Any(ClimateRuns) && AiredClimate(room, air) < Steam.RadiatorTarget - Estate.ClimateSlack;

    /// <summary>Ein Takt der Mechanik: den Block warm oder kalt zeigen und, einmal je Raum, dessen Luft nachführen.</summary>
    private void HeatRoom(BlockPos p, ushort id, double dt)
    {
        bool hot = _steamed.Contains(p);
        if (Modern.IsOn(id) != hot) SetSteamBlock(p, Modern.With(id, hot));
        if (!hot && !_containers.ContainsKey(p)) return; // nie warm gewesen
        if (ContainerAt(p) is not { } c) return;
        var room = ClimateRoomAt(p);
        if (!room.IsRoom)
        {
            if (!room.Unsure) c.Timer = Estate.Regulate(c.Timer, 0, Estate.OpenRate, dt);
            return;
        }
        if (room.Heated != _workTick)
        {
            room.Heated = _workTick;
            double natural = AiredClimate(room, AirTemperature(p.X, p.Y, p.Z));
            int works = room.Radiators.Count(_steamed.Contains);
            room.Warmth = Estate.Regulate(room.Warmth, Steam.RadiatorGoal(natural, room.Info.Cells, works) - natural, works > 0 ? Estate.RegulateRate : Estate.DriftRate, dt);
        }
        c.Timer = room.Warmth;
    }

    /// <summary>
    /// Luft, die der Raum ohne Klimagerät hat: <see cref="AiredClimate"/>, dazu die Wärme der Heizkörper. Die bringt ihn höchstens auf
    /// <see cref="Steam.RadiatorTarget"/> und macht ihn nie kälter.
    /// </summary>
    private static double WarmedClimate(ClimateRoom room, double air, bool past = false) =>
        (past ? NaturalClimate(room, air) : AiredClimate(room, air)) is var natural && natural < Steam.RadiatorTarget ? System.Math.Min(Steam.RadiatorTarget, natural + room.Warmth) : natural;
}
