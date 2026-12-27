using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Eisbrecher (<see cref="BoatDef.BreaksIce"/>): Eis unter und vor dem Rumpf wird zu Schollen (<see cref="IceFloes"/>), und bei Frost wächst die
/// Rinne wieder zu. Der Fahrer wartet darauf nicht (<see cref="BoatBody"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So weit vor dem Bug und neben dem Rumpf bricht das Eis (Blöcke).</summary>
    private const double BreakAhead = 0.35, BreakBeside = 0.35;

    /// <summary>Nach so viel Weg und so vielen Takten sieht er wieder nach; was dabei bricht, geht zusammen hinaus.</summary>
    private const double BreakEvery = 0.3;
    private const int BreakTicks = 3;

    /// <summary>So lange (Takte) nach dem Ende des Dampfs gelten Fahrten durchs Eis noch: Das Spiel des Fahrers erfährt es später.</summary>
    private const int SteamLinger = TicksPerSecond * 3;

    /// <summary>In jedem Takt, nachdem das Boot seine neue Lage hat.</summary>
    private void BreakIce(ServerEntity e, BoatRide ride)
    {
        var hull = ride.Hull;
        var track = ride.Ice;
        if (ride.Power >= IceFloes.SteamFrom) track.Steam = SteamLinger;
        else if (track.Steam > 0) track.Steam--;
        hull.Steam = ride.Driven && track.Steam > 0; // ohne Fahrer treibt es nur, dann ist Eis eine Wand
        if (++track.Waited < BreakTicks || !hull.Steam || hull is { Speed: 0, Slide: 0, Spin: 0 }) return;
        if (Flat(hull.Position - track.At) + System.Math.Abs(hull.Yaw - track.Yaw) * ride.Def.HalfLength < BreakEvery) return;
        (track.Waited, track.At, track.Yaw) = (0, hull.Position, hull.Yaw);

        int y = (int)System.Math.Floor(hull.Position.Y + ride.Def.Draft - 0.4);
        foreach (var pos in hull.Cells(hull.Position, hull.Yaw, y, hull.Speed < -0.05 ? -1 : 1, BreakAhead, BreakBeside).ToList())
        {
            if (!IceFloes.Breaks(_world, pos.X, pos.Y, pos.Z)) continue;
            var top = pos.Offset(0, 1, 0);
            bool snow = SnowLayers.Is(_world.GetBlock(top));
            // Wo die Jahreszeit das Eis nicht gemacht hat, käme auch kein Frost mehr zurück: dort bleibt gleich Wasser
            bool freezes = !_world.Seasons || IsLakeSurface(pos);
            SetPlant(pos, freezes ? IceFloes.Make(snow || _world.GetBlock(pos) == BlockIds.SnowyIce) : _world.Generator.WaterAt(pos));
            if (snow) SetPlant(top, _underSnow.Remove(top, out var plant) ? plant : BlockIds.Air); // danach: so sieht das Spiel, dass er mit eingebrochen ist
        }
    }

    /// <summary>
    /// Eine Scholle in der Rinne. Bei Frost friert sie erst mit den anderen zusammen und ist am Tag darauf wieder Eis, sonst wird sie zu Wasser.
    /// Um ein Boot, einen Schwimmer und unter Dach bleibt sie, wie sie ist. Der Chunk gehört dann gespeichert: Aus dem Datum allein kämen die
    /// Schollen anders heraus.
    /// </summary>
    private void SettleFloe(SeasonPass pass, in SeasonSpot spot, BlockPos pos, ushort now, bool frost)
    {
        ushort next = spot.Thawed;
        if (frost && !KeptOpen(pass, pos))
        {
            if (BoatAt(pos, IceGap) || !OpenSky(pos.Offset(0, 1, 0)) || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, pos))) return;
            next = IceFloes.After(now, pass.Days, spot.Frozen);
        }
        if (next == now) return;
        SetSeason(pass, pos, next);
        pass.Chunk.Dirty = true;
    }
}

/// <summary>Was der Server sich zu einem Eisbrecher merkt.</summary>
internal sealed class IceTrack
{
    /// <summary>Takte, die der Dampf noch gilt.</summary>
    public int Steam { get; set; }

    /// <summary>Wo er zuletzt nach Eis gesehen hat, und wie viele Takte das her ist.</summary>
    public Vec3d At { get; set; }
    public double Yaw { get; set; }
    public int Waited { get; set; }
}
