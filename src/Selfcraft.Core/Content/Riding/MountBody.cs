using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Was der Reiter will: vorwärts oder rückwärts, links oder rechts drehen, Galopp, Sprung.</summary>
public readonly record struct MountInput(double Forward, double Turn, bool Fast, bool Jump);

/// <summary>
/// Körper eines Reittiers mit Reiter: Er nimmt Stufen bis zu einem Block im Gang, springt gut einen Block hoch und schwimmt. Ungeladene Blöcke sind für ihn
/// eine Wand, so überholt auch der Galopp das Nachladen nicht. Er rechnet im Spiel des Reiters; der Server prüft nach.
/// </summary>
public sealed partial class MountBody
{
    public const double HalfWidth = 0.45, Height = 2.45, Gravity = 28, JumpSpeed = 9, StepUp = 1.05, MaxFall = 50;
    private const double Accel = 10, Brake = 16, TurnSlow = 2.4, TurnFast = 1.7, Slice = 0.2;

    public Vec3d Position { get; set; }
    public double Yaw { get; set; }

    /// <summary>Tempo in Blickrichtung (rückwärts negativ) und nach oben.</summary>
    public double Speed { get; set; }
    public double Rise { get; private set; }

    public bool OnGround { get; private set; }
    public bool InWater { get; private set; }

    /// <summary>Kam es eben nicht vorwärts?</summary>
    public bool Blocked { get; private set; }

    /// <summary>So weit hinkt der Blick einer Stufe nach (Blöcke, kleiner werdend).</summary>
    public double Lag { get; private set; }

    public void Step(IBlockAccess world, MountInput input, double dt)
    {
        if (dt < 1e-9 || !Loaded(world, Position)) return;
        InWater = Liquid(world, Position with { Y = Position.Y + 0.7 });
        double top = InWater ? Mounts.SwimSpeed : (input.Fast ? Mounts.GallopSpeed : Mounts.TrotSpeed) * Footing.Pace(world, Position); // Schnee bremst, Wege beschleunigen
        double want = input.Forward > 0 ? top : input.Forward < 0 ? -Mounts.BackSpeed : 0;
        double rate = System.Math.Abs(want) > System.Math.Abs(Speed) && want * Speed >= 0 ? Accel : Brake;
        Speed += System.Math.Clamp(want - Speed, -rate * dt, rate * dt);
        Yaw -= System.Math.Clamp(input.Turn, -1, 1) * (System.Math.Abs(Speed) > Mounts.TrotSpeed + 1 ? TurnFast : TurnSlow) * dt;

        bool grounded = OnGround;
        if (InWater)
        {
            double up = Liquid(world, Position with { Y = Position.Y + 1.1 }) ? 2.5 : 0;
            Rise += (up - Rise) * System.Math.Min(1, 5 * dt);
            if (input.Jump) Rise = System.Math.Max(Rise, 4);
        }
        else
        {
            Rise = System.Math.Max(-MaxFall, Rise - Gravity * dt);
            if (input.Jump && OnGround) Rise = JumpSpeed;
        }
        bool hitY = !Move(world, 0, Rise * dt, 0, false);
        OnGround = hitY && Rise < 0;
        if (hitY) Rise = 0;

        double dx = -System.Math.Sin(Yaw) * Speed * dt, dz = -System.Math.Cos(Yaw) * Speed * dt;
        bool step = grounded || OnGround || InWater;
        bool x = Move(world, dx, 0, 0, step), z = Move(world, 0, 0, dz, step);
        Blocked = Speed != 0 && !x && !z;
        if (Blocked) Speed = System.Math.Clamp(Speed, -1.5, 1.5);
        // bergab am Boden bleiben, statt an jeder Stufe zu fliegen
        if (grounded && !OnGround && _deck is null && Rise <= 0 && !InWater && !input.Jump && Lower(world, 1.05) is var down && down > 0)
        {
            OnGround = true;
            Lag = System.Math.Clamp(Lag + down, -1.1, 1.1);
        }
        Lag *= System.Math.Exp(-12 * dt);
    }

    /// <summary>Verschieben in kleinen Stücken; false, wenn etwas im Weg ist. Am Boden steigt es dabei auf eine Stufe.</summary>
    private bool Move(IBlockAccess world, double dx, double dy, double dz, bool step)
    {
        double length = System.Math.Max(System.Math.Abs(dx), System.Math.Max(System.Math.Abs(dy), System.Math.Abs(dz)));
        int slices = System.Math.Max(1, (int)System.Math.Ceiling(length / Slice));
        var way = new Vec3d(dx / slices, dy / slices, dz / slices);
        for (int i = 0; i < slices; i++)
        {
            var next = Position + way;
            if (!Collides(world, next)) { Position = next; continue; }
            if (dy != 0)
            {
                // bis an das Hindernis heran
                for (int k = 0; k < 6; k++)
                {
                    way *= 0.5;
                    if (!Collides(world, Position + way)) Position += way;
                }
                return false;
            }
            if (!step || Climb(world, next) is not { } climbed) return false;
            Lag = System.Math.Clamp(Lag - (climbed.Y - Position.Y), -1.1, 1.1);
            Position = climbed;
        }
        return true;
    }

    private Vec3d? Climb(IBlockAccess world, Vec3d next)
    {
        for (int k = 1; k <= (int)(StepUp * 16); k++)
        {
            double up = k / 16.0;
            var at = next with { Y = next.Y + up };
            if (Collides(world, at) || Collides(world, Position with { Y = Position.Y + up })) continue;
            return at;
        }
        return null;
    }

    private double Lower(IBlockAccess world, double reach)
    {
        for (int k = 1; k <= (int)(reach * 16) + 1; k++)
        {
            if (!Collides(world, Position with { Y = Position.Y - k / 16.0 })) continue;
            double down = (k - 1) / 16.0;
            Position = Position with { Y = Position.Y - down };
            return down;
        }
        return 0;
    }

    private static bool Loaded(IBlockAccess world, Vec3d at) =>
        world.IsLoaded((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Y), (int)System.Math.Floor(at.Z));

    private static bool Liquid(IBlockAccess world, Vec3d at) =>
        Waters.IsWet(world, (int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Y), (int)System.Math.Floor(at.Z));

    /// <summary>Würde der Körper an dieser Stelle etwas Festes (oder Ungeladenes) berühren?</summary>
    public static bool Collides(IBlockAccess world, Vec3d pos)
    {
        int x0 = (int)System.Math.Floor(pos.X - HalfWidth), x1 = (int)System.Math.Floor(pos.X + HalfWidth - 1e-9);
        int y0 = (int)System.Math.Floor(pos.Y), y1 = (int)System.Math.Floor(pos.Y + Height - 1e-9);
        int z0 = (int)System.Math.Floor(pos.Z - HalfWidth), z1 = (int)System.Math.Floor(pos.Z + HalfWidth - 1e-9);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (y < 0 || !world.IsLoaded(x, y, z)) return true;
            if (Chiseled.SolidIn(world, x, y, z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth, true)) return true;
        }
        if (world is ChunkMap { Spans: { HasRails: true } spans } // Geländer einer Hängebrücke (Content/Spans)
            && spans.Rails(pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth, true)) return true;
        return false;
    }
}
