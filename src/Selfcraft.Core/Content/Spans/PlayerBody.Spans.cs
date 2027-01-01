using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>Der Körper an Seilen und auf Klappen (Content/Spans): hängt an der Laufrolle, stößt ans Geländer, wird von einer Klappe angehoben statt eingeklemmt.</summary>
public sealed partial class PlayerBody
{
    /// <summary>Die Fahrt an der Laufrolle, solange er hängt.</summary>
    public CableRide? Ride { get; private set; }

    // Beim Einhängen gleitet er von seiner Stelle unter das Seil
    private Vec3d _rideOff;

    /// <summary>Hängt ihn mit der Laufrolle ein. Falsch: Unter dem Seil ist an dieser Stelle kein Platz.</summary>
    public bool HangOn(IBlockAccess world, Cable cable, double t)
    {
        var ride = new CableRide(cable, t);
        if (Collides(world, ride.Feet)) return false;
        ride.Enter(Velocity);
        _rideOff = Position - ride.Feet;
        Ride = ride;
        OnGround = false;
        return true;
    }

    public void LetGo() => Ride = null;

    /// <summary>Ein Schritt am Seil; falsch, wenn er nicht (mehr) daran hängt.</summary>
    private bool RideCable(IBlockAccess world, MoveInput input, double dt)
    {
        if (Ride is not { } ride) return false;
        if (world is not ChunkMap { Spans: { } spans } || spans.CableOf(ride.Cable.Id) is null || input.Jump || input.Sneak)
        {
            Ride = null;
            return false;
        }
        double sin = System.Math.Sin(Yaw), cos = System.Math.Cos(Yaw);
        var way = (ride.Cable.B.At - ride.Cable.A.At) with { Y = 0 };
        way = way.Normalized();
        double pull = (-sin * input.Forward + cos * input.Strafe) * way.X + (-cos * input.Forward - sin * input.Strafe) * way.Z;
        var (on, before) = (ride.Cable, ride.Feet);
        bool goes = ride.Step(spans, pull, dt);
        if (ride.Cable != on) _rideOff += before - ride.Feet; // über die Stütze hinweg gleitet er hinüber
        _rideOff *= System.Math.Exp(-9 * dt);
        var next = ride.Feet + _rideOff;
        if (Collides(world, next) && _rideOff.Length < 0.05) goes = false;
        else Position = next;
        Velocity = ride.Velocity;
        OnGround = InWater = OnLadder = BlockedSideways = false;
        FollowEye(dt);
        if (goes) return true;
        Ride = null;
        Velocity = Vec3d.Zero;
        return true;
    }

    /// <summary>
    /// Eine Klappe schwenkt beim Server nur, solange niemand im Weg ist; kommt man ihr durch die Verzögerung doch in die Quere, hebt sie einen auf ihre Fläche oder schiebt
    /// einen ein Stück weg.
    /// </summary>
    private void ClearFlap(IBlockAccess world)
    {
        if (world is not ChunkMap { Spans: { HasBodies: true } spans }) return;
        foreach (var flap in spans.Flaps)
        {
            if (!flap.Touches(Position.X - HalfWidth, Position.Y, Position.Z - HalfWidth, Position.X + HalfWidth, Position.Y + Height, Position.Z + HalfWidth)) continue;
            var (dx, dz) = flap.Dir;
            for (int k = 1; k <= 24; k++)
            {
                double by = k / 16.0;
                foreach (var way in (Vec3d[])[new(0, by, 0), new(dx * by, 0, dz * by), new(-dx * by, 0, -dz * by)])
                {
                    if (Collides(world, Position + way)) continue;
                    Position += way;
                    if (way.Y > 0) Stepped(way.Y);
                    return;
                }
            }
        }
    }

    /// <summary>Stößt der Körper an dieser Stelle an ein Geländerseil?</summary>
    private static bool AtRail(IBlockAccess world, Vec3d pos) => world is ChunkMap { Spans: { HasRails: true } spans }
        && spans.Rails(pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth, tall: false);
}
