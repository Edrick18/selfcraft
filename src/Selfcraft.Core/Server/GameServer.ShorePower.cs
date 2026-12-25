using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Ladesäulen (<see cref="ShorePower"/>): Boot anhängen, laden, loslassen. Gerechnet wird mit dem Stromnetz zweimal je Sekunde; ob ein Boot am
/// Kabel zieht, sieht sein eigener Takt nach (<c>GameServer.Boats.Engine.cs</c>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Strom will die Säule nur, solange ein Boot daran hängt, das noch nicht voll ist.</summary>
    private double ShoreWatts(BlockPos post) =>
        BoatOnCable(post) is { Boat: { } ride } && ride.Fuel < BoatEngine.Room(ride.Def) ? ShorePower.Watts : 0;

    private void ServeShore(BlockPos post, ushort id, GridShare share, double dt)
    {
        var state = ShoreState.Free;
        if ((BoatOnCable(post) ?? Plug(post)) is { Boat: { } ride })
        {
            double room = BoatEngine.Room(ride.Def);
            ride.Fuel = System.Math.Min(room, ride.Fuel + share.Got * dt);
            state = ride.Fuel >= room ? ShoreState.Full : share.Got > 1 ? ShoreState.Loading : ShoreState.Dead;
        }
        SetElectricBlock(post, id, ShorePower.With(id, state));
    }

    private ServerEntity? BoatOnCable(BlockPos post)
    {
        foreach (var e in _entities.All)
            if (e is { Removed: false, Boat: { Cable: { } at } } && at == post) return e;
        return null;
    }

    /// <summary>Das nächste Boot mit Akku, das still neben der Säule liegt und noch an keiner hängt, kommt ans Kabel.</summary>
    private ServerEntity? Plug(BlockPos post)
    {
        ServerEntity? best = null;
        double near = ShorePower.Reach;
        foreach (var e in _entities.All)
        {
            if (e is not { Removed: false, Boat: { Finished: true, Cable: null, Def.Drive: BoatDrive.Battery } ride }) continue;
            if (System.Math.Abs(ride.Hull.Speed) > ShorePower.StillSpeed || CableLength(ride, post) is var gap && gap > near) continue;
            (best, near) = (e, gap);
        }
        if (best is null) return null;
        best.Boat!.Cable = post;
        EmitSound(Sound.SwitchClick, ShorePower.Outlet(post), 0.9f, 0.85f);
        ShowEngine(best, best.Boat);
        return best;
    }

    /// <summary>Waagerechter Abstand der Säule vom Rumpf; unendlich, wenn sie viel höher oder tiefer steht.</summary>
    private static double CableLength(BoatRide ride, BlockPos post) =>
        System.Math.Abs(post.Y - ride.Hull.Position.Y - ride.Def.Draft) > ShorePower.Climb ? double.PositiveInfinity : HullGap(ride, post.Center);

    private bool StillMoored(BoatRide ride, BlockPos post) =>
        System.Math.Abs(ride.Hull.Speed) <= ShorePower.PullSpeed && CableLength(ride, post) <= ShorePower.Reach + ShorePower.Slack && ShorePower.Is(_world.GetBlock(post));

    /// <summary>Das Boot ist weggefahren oder die Säule ist fort; die Säule merkt es beim nächsten Durchgang des Netzes.</summary>
    private void Unplug(BoatRide ride)
    {
        if (ride.Cable is { } post) EmitSound(Sound.SwitchClick, ShorePower.Outlet(post), 0.5f, 0.85f); // Ausstecken klackt leiser
        ride.Cable = null;
    }
}
