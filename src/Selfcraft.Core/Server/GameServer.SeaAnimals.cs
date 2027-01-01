using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was ein Großer im Meer oder ein Vogel am Wasser gerade tut.</summary>
internal enum SeaMood : byte { Roam, Rest, Breathe, Leap, Swoop, Land }

/// <summary>Zustand der großen Meerestiere und der Vögel am Wasser; Zeiten in Sekunden, Tempo in Blöcken je Sekunde.</summary>
internal sealed class SeaMind
{
    public SeaMood Mood { get; set; }
    public double Time { get; set; }          // so lange noch
    public Vec3d Goal { get; set; }
    public double GoalTime { get; set; }      // bis zum nächsten Ziel
    public double Pace { get; set; }          // so schnell will es
    public double Speed { get; set; }         // so schnell ist es
    public double Rise { get; set; }
    public double Breath { get; set; }        // bis es wieder Luft holt
    public double Next { get; set; }          // bis zum nächsten Sprung, Stoß oder Tintenstoß
    public double Look { get; set; }          // bis es sich wieder nach Boot, Schwimmer und Gruppe umsieht
    public int Follows { get; set; }          // Kennung des Boots oder des Anführers
    public Vec3d? Home { get; set; }          // Liegeplatz der Robbe, Mitte der Kreise einer Möwe, Ufer des Reihers
    public int Side { get; set; } = 1;        // in welche Richtung es kreist
}

/// <summary>
/// Die Großen im Meer (<see cref="WaterCreatures.Swims"/>): Delfine ziehen als Schule umher, springen und begleiten Boote; Robben liegen am Strand
/// und gleiten ins Wasser, wenn jemand kommt; Schildkröten weiden am Grund und holen oben Luft; Rochen gleiten über den Sand; Kraken sitzen am
/// Grund und fliehen hinter einer Tintenwolke; Riffhaie ziehen friedlich ihre Bahn, bis man sie reizt; Wale tauchen lange, kommen hoch und blasen.
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So stark zieht es den springenden Delfin zurück (Blöcke je Sekunde²), und so hoch über die Fläche kommt er (Blöcke).</summary>
    private const double LeapGravity = 14, LeapFrom = 0.6, LeapTo = 1.4;

    /// <summary>So nahe muss ein fahrendes Boot sein, damit Delfine kommen, und so schnell muss es fahren.</summary>
    private const double BoatCalls = 42, BoatRuns = 1.4;

    private void ThinkSeaAnimal(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var pos = e.Body.Position;
        var m = b.Sea ??= new SeaMind { Goal = pos, Breath = 6 + _rng.NextDouble() * 25, Next = 4 + _rng.NextDouble() * 8, Side = (e.Id & 1) * 2 - 1 };
        m.Time -= Dt;
        m.GoalTime -= Dt;
        m.Breath -= Dt;
        m.Next -= Dt;
        m.Look -= Dt;
        double? top = Waters.SurfaceAt(_world, pos.X, pos.Y + 0.1, pos.Z, 0, m.Mood == SeaMood.Leap ? 5 : 1);
        if (def.Kind == EntityKind.Seal)
        {
            ThinkSeal(e, def, b, m, top);
            return;
        }
        if (top is not { } level || e.Body.Collides(_world, pos))
        {
            Stranded(e, b, m);
            return;
        }
        b.SitSeconds = 0;
        switch (def.Kind)
        {
            case EntityKind.Dolphin: ThinkDolphin(e, def, b, m, level); break;
            case EntityKind.SeaTurtle: ThinkTurtle(e, def, b, m, level); break;
            case EntityKind.Ray: ThinkRay(e, def, b, m, level); break;
            case EntityKind.Octopus: ThinkOctopus(e, def, b, m, level); break;
            case EntityKind.ReefShark: ThinkShark(e, def, b, m, level); break;
            default: ThinkWhale(e, def, b, m, level); break;
        }
    }

    /// <summary>Auf dem Trockenen: Es robbt zum nächsten Wasser; findet es lange keines, ist es fort.</summary>
    private void Stranded(ServerEntity e, CreatureBrain b, SeaMind m)
    {
        var pos = e.Body.Position;
        if (b.Timer <= 0)
        {
            b.Timer = 2;
            b.WanderTarget = WaterCreatures.WaterNear(_world, pos.ToBlockPos(), 7)?.Center;
        }
        double wx = 0, wz = 0, speed = b.WanderTarget is null ? 0 : GoTo(b, pos, 1.1, 0.3, ref wx, ref wz);
        if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), 2 * Dt);
        e.Body.Step(_world, wx, wz, speed, speed > 0 && e.Body.Blocked && e.Body.OnGround, Dt);
        (m.Mood, m.Speed, m.Rise, m.GoalTime) = (SeaMood.Roam, 0, 0, 0);
        if ((b.SitSeconds += Dt) > 40) _entities.Remove(e);
    }

    // ---------------- Schwimmen ----------------

    /// <summary>
    /// Ein Takt Schwimmen zum Ziel: Es dreht höchstens <paramref name="turn"/> Rad je Sekunde, wird in der Kurve langsamer und beschleunigt sanft.
    /// Vor Grund und Ufer weicht es aus; über <paramref name="draft"/> unter der Fläche <paramref name="top"/> steigt es nicht.
    /// </summary>
    private void SeaSwim(ServerEntity e, CreatureDef def, SeaMind m, double top, double draft, double turn, double rise, double look)
    {
        var pos = e.Body.Position;
        var way = m.Goal - pos;
        double level = System.Math.Sqrt(way.X * way.X + way.Z * way.Z), pace = m.Mood == SeaMood.Rest ? 0 : m.Pace;
        if (level > 0.4 && pace > 0)
        {
            double want = System.Math.Atan2(-way.X, -way.Z), off = System.Math.Abs(System.Math.IEEERemainder(want - e.Yaw, System.Math.Tau));
            e.Yaw = TurnToward(e.Yaw, want, turn * Dt);
            pace *= System.Math.Max(0.35, System.Math.Cos(off));
        }
        else pace = System.Math.Min(pace, level);
        m.Speed += (pace - m.Speed) * System.Math.Min(1, (pace > m.Speed ? 1.6 : 1.1) * Dt);
        double up = System.Math.Min(System.Math.Clamp(way.Y * 0.9, -rise, rise), (top - draft - pos.Y) * 3);
        m.Rise += (up - m.Rise) * System.Math.Min(1, 3 * Dt);
        var ahead = FishAhead(e);
        if (m.Speed > 0.12 && (_seaClock + e.Id) % 5 == 0 && !SeaFree(pos, ahead, look + m.Speed * 0.6, def.Height)) SeaTurnAway(e, def, m, look);
        e.Body.Swim(_world, ahead * m.Speed + new Vec3d(0, m.Rise, 0), Dt, 1 / Dt);
        if (!e.Body.Blocked) return;
        m.Speed *= 0.7;
        if (m.Mood is SeaMood.Roam or SeaMood.Rest) m.GoalTime = System.Math.Min(m.GoalTime, 0.4);
    }

    /// <summary>Ist in dieser Richtung bis <paramref name="far"/> Blöcke Wasser, ohne Grund und Ufer davor?</summary>
    private bool SeaFree(Vec3d pos, Vec3d way, double far, double high)
    {
        for (double d = far; d > 0.5; d -= 1.6)
        {
            int x = (int)System.Math.Floor(pos.X + way.X * d), z = (int)System.Math.Floor(pos.Z + way.Z * d), y = (int)System.Math.Floor(pos.Y + 0.08);
            if (!BlockRegistry.IsLiquid(_world.GetBlock(x, y, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, (int)System.Math.Floor(pos.Y + high), z))) return false;
        }
        return true;
    }

    /// <summary>Voraus ist kein Platz: Es wendet dorthin, wo am wenigsten Drehung nötig ist, oder steigt darüber weg.</summary>
    private void SeaTurnAway(ServerEntity e, CreatureDef def, SeaMind m, double look)
    {
        var pos = e.Body.Position;
        foreach (double by in (ReadOnlySpan<double>)[0.5, -0.5, 1, -1, 1.6, -1.6, 2.3, -2.3, 3.1])
        {
            double yaw = e.Yaw + by * m.Side;
            Vec3d way = new(-System.Math.Sin(yaw), 0, -System.Math.Cos(yaw));
            if (!SeaFree(pos, way, look + 1.5, def.Height)) continue;
            m.Goal = pos + way * (look + 5) + new Vec3d(0, 0.4, 0);
            m.GoalTime = System.Math.Max(m.GoalTime, 1.4);
            return;
        }
        m.Goal = m.Goal with { Y = pos.Y + 2 };
    }

    /// <summary>
    /// Sucht ein Ziel ungefähr voraus, wo das Wasser wenigstens <paramref name="need"/> Blöcke tief ist; <paramref name="low"/> über dem Grund bis
    /// <paramref name="high"/> unter der Fläche. Ohne eines kehrt es um.
    /// </summary>
    private void SeaRoam(ServerEntity e, SeaMind m, double top, int need, double far, double low, double high, double pace)
    {
        var pos = e.Body.Position;
        int y = (int)System.Math.Ceiling(top) - 1;
        bool astray = Foreign(e.Kind, pos, top);
        for (int i = 0; i < 7; i++)
        {
            double yaw = e.Yaw + (_rng.NextDouble() - 0.5) * (1.3 + i * 0.9), way = far * (0.55 + _rng.NextDouble() * 0.45) / (1 + i * 0.3);
            double x = pos.X - System.Math.Sin(yaw) * way, z = pos.Z - System.Math.Cos(yaw) * way;
            int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
            if (!_world.IsLoaded(bx, y, bz) || !BlockRegistry.IsStillWater(_world.GetBlock(bx, y, bz))) continue;
            int depth = FishHabitat.DepthBelow(_world, bx, y, bz, 32);
            if (depth < need || !astray && i < 5 && Foreign(e.Kind, new Vec3d(x, top - 0.5, z), top)) continue;
            double floor = y + 1 - depth, from = floor + low, to = System.Math.Max(from, top - high);
            (m.Goal, m.Pace, m.GoalTime) = (new Vec3d(x, from + _rng.NextDouble() * (to - from), z), pace, way / System.Math.Max(0.3, pace) + 1.5);
            return;
        }
        double back = e.Yaw + System.Math.PI + (_rng.NextDouble() - 0.5);
        (m.Goal, m.Pace, m.GoalTime) = (pos + new Vec3d(-System.Math.Sin(back) * 6, 0.5, -System.Math.Cos(back) * 6), pace, 4);
    }

    /// <summary>Weg von einer Stelle, so schnell es kann; in der Tiefe bleibt es, wo es ist.</summary>
    private static void SeaFlee(ServerEntity e, CreatureDef def, SeaMind m, Vec3d from)
    {
        var way = (e.Body.Position - from) with { Y = 0 };
        way = way.Length < 0.1 ? FishAhead(e) : way.Normalized();
        if (m.Mood != SeaMood.Leap) m.Mood = SeaMood.Roam;
        (m.Goal, m.Pace) = (e.Body.Position + way * 9 - new Vec3d(0, 0.6, 0), def.RunSpeed);
        m.GoalTime = System.Math.Max(m.GoalTime, 0.5);
    }

    /// <summary>Höhe des Grundes unter dieser Stelle, höchstens 32 Blöcke tief.</summary>
    private double SeaFloor(Vec3d pos)
    {
        int x = (int)System.Math.Floor(pos.X), y = (int)System.Math.Floor(pos.Y + 0.1), z = (int)System.Math.Floor(pos.Z), n = 0;
        while (n < 32 && BlockRegistry.IsLiquid(_world.GetBlock(x, y - 1, z))) (y, n) = (y - 1, n + 1);
        return y;
    }

    /// <summary>Holt an der Fläche Luft: Man hört es, und wo es bläst, sieht man die Fontäne.</summary>
    private void SeaBreathe(ServerEntity e, Sound sound, double ahead, double top, float pitch = 1)
    {
        var at = e.Body.Position + FishAhead(e) * ahead;
        EmitSound(sound, at with { Y = top + 0.05 }, 1, pitch * (0.94f + (float)_rng.NextDouble() * 0.12f));
    }

    // ---------------- Delfin ----------------

    private void ThinkDolphin(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        if (m.Mood == SeaMood.Leap)
        {
            // frei im Bogen: Er behält Richtung und Tempo, nur die Schwere zieht ihn zurück
            m.Rise -= LeapGravity * Dt;
            e.Body.Swim(_world, FishAhead(e) * m.Speed + new Vec3d(0, m.Rise, 0), Dt, 1 / Dt);
            if (m.Rise < 0 && pos.Y < top - 0.7 || m.Rise < -9 || e.Body.Blocked)
            {
                (m.Mood, m.GoalTime, m.Rise) = (SeaMood.Roam, 0, m.Rise * 0.6);
                m.Next = m.Follows != 0 && _entities.Get(m.Follows)?.Boat is not null ? 3 + _rng.NextDouble() * 5 : 8 + _rng.NextDouble() * 18;
                m.Breath = 15 + _rng.NextDouble() * 20;
            }
            return;
        }
        double draft = WaterCreatures.Draft(e.Kind);
        if (b.FleeTime > 0 && b.FleeFrom is { } from) SeaFlee(e, def, m, from);
        else if (m.Look <= 0) LookAround();
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 1.5) SeaRoam(e, m, top, 5, 20, 2, 0.6, def.WalkSpeed * (0.8 + _rng.NextDouble() * 0.6));
        if (m.Breath <= 0 || m.Next <= 0) m.Goal = m.Goal with { Y = top - draft };
        if (m.Next <= 0 && m.Speed > 2.1 && pos.Y > top - 1.3 && pos.Y < top - 0.4 && MayLeap())
        {
            (m.Mood, m.Speed) = (SeaMood.Leap, System.Math.Max(m.Speed, 3.4));
            m.Rise = System.Math.Sqrt(2 * LeapGravity * (top - pos.Y + LeapFrom + _rng.NextDouble() * (LeapTo - LeapFrom)));
            return;
        }
        if (m.Next < -6) m.Next = 4 + _rng.NextDouble() * 8; // hier geht es nicht
        if (m.Next <= 0 && m.Pace < 3.4) m.Pace = 3.4; // Anlauf
        if (m.Breath <= 0 && pos.Y > top - draft - 0.2)
        {
            m.Breath = 16 + _rng.NextDouble() * 22;
            SeaBreathe(e, Sound.SeaBreath, 0.5, top);
        }
        SeaSwim(e, def, m, top, draft, b.FleeTime > 0 ? 3 : 1.7, 2, 1.6);

        void LookAround()
        {
            m.Look = 0.8 + _rng.NextDouble() * 0.4;
            // ein fahrendes Boot: neben dem Bug herziehen
            ServerEntity? boat = null;
            double near = BoatCalls;
            foreach (var other in _entities.All)
                if (other.Boat is { } ride && System.Math.Abs(ride.Hull.Speed) > BoatRuns && (other.Body.Position - pos).Length is var far && far < near) (boat, near) = (other, far);
            if (boat is not null)
            {
                double yaw = boat.Yaw + (boat.Boat!.Hull.Speed < 0 ? System.Math.PI : 0), speed = System.Math.Abs(boat.Boat.Hull.Speed);
                Vec3d ahead = new(-System.Math.Sin(yaw), 0, -System.Math.Cos(yaw)), right = new(-ahead.Z, 0, ahead.X);
                // Neben dem Boot bleibt er auf seiner Seite; ist er dem Rumpf oder den Schaufelrädern zu nahe, weicht er erst nach außen und nach unten
                var off = pos - boat.Body.Position;
                double here = off.X * right.X + off.Z * right.Z, along = off.X * ahead.X + off.Z * ahead.Z, hull = boat.Boat.Def.HalfLength + 1.5;
                if (System.Math.Abs(along) < hull + 2) m.Side = here < 0 ? -1 : 1;
                bool tight = System.Math.Abs(along) < hull && System.Math.Abs(here) < boat.Boat.Def.HalfWidth + 1.3;
                double beside = (boat.Boat.Def.HalfWidth + (tight ? 3.6 : 2.2) + e.Id % 3 * 0.8) * m.Side, front = 1 + e.Id % 4 * 1.4 + speed * 1.2;
                m.Goal = boat.Body.Position + ahead * front + right * beside;
                m.Goal = m.Goal with { Y = top - draft - (tight ? 1.4 : 0.5) };
                m.Pace = System.Math.Clamp(speed + ((m.Goal - pos).Length - speed * 1.2) * 0.5, 1.2, def.RunSpeed * 1.15);
                m.GoalTime = 1.6;
                if (m.Follows != boat.Id) m.Next = System.Math.Min(m.Next, 2 + _rng.NextDouble() * 4);
                m.Follows = boat.Id;
                return;
            }
            // ein Schwimmer in der Nähe: neugierig einmal um ihn herum
            if (NearestPlayer(pos, 13) is { } swimmer && !CalmWaterCreaturesForTest && InFishWater(swimmer) && (e.Id + (int)(_seaClock / 400)) % 3 != 0)
            {
                var out_ = (pos - swimmer.Position) with { Y = 0 };
                double at = System.Math.Atan2(out_.Z, out_.X) + 0.9 * m.Side, wide = 3.6 + e.Id % 3;
                m.Goal = new Vec3d(swimmer.Position.X + System.Math.Cos(at) * wide, System.Math.Min(swimmer.Position.Y + 0.4, top - draft), swimmer.Position.Z + System.Math.Sin(at) * wide);
                (m.Pace, m.GoalTime) = (def.WalkSpeed * 1.1, 1.6);
                return;
            }
            // sonst bei der Schule bleiben: Wer die kleinste Kennung hat, führt
            var lead = LeaderOf(e, b);
            m.Follows = lead?.Id ?? 0;
            if (lead is null || (lead.Body.Position - pos).Length < 2.2 && m.GoalTime > 0) return;
            var dir = FishAhead(lead);
            double rank = 1 + (e.Id - lead.Id) % 4;
            m.Goal = lead.Body.Position + dir * (1.5 - rank) + new Vec3d(-dir.Z, 0, dir.X) * (m.Side * (0.8 + rank * 0.5)) + new Vec3d(0, (e.Id % 3 - 1) * 0.5, 0);
            m.Goal = m.Goal with { Y = System.Math.Min(m.Goal.Y, top - draft) };
            double gap = (m.Goal - pos).Length;
            (m.Pace, m.GoalTime) = (System.Math.Clamp((lead.Brain?.Sea?.Speed ?? 2) + (gap - 1) * 0.5, 1, def.RunSpeed), 1.8);
        }

        // Platz zum Springen: voraus tiefes Wasser, darüber nichts
        bool MayLeap()
        {
            var ahead = FishAhead(e);
            for (int k = 0; k <= 3; k++)
            {
                var p = pos + ahead * (k * 1.7);
                if (!OpenWater(p.X, p.Z, top)) return false;
                int x = (int)System.Math.Floor(p.X), z = (int)System.Math.Floor(p.Z), y = (int)System.Math.Ceiling(top) - 1;
                if (!BlockRegistry.IsLiquid(_world.GetBlock(x, y - 2, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, y + 2, z))) return false;
            }
            return true;
        }
    }

    /// <summary>Wer die Gruppe führt: das Tier mit der kleinsten Kennung; null, wenn es das selbst ist oder allein lebt.</summary>
    private ServerEntity? LeaderOf(ServerEntity e, CreatureBrain b)
    {
        if (b.HerdId == 0) return null;
        ServerEntity? lead = null;
        foreach (var other in _entities.All)
            if (other.Kind == e.Kind && !other.Removed && other.Id < (lead?.Id ?? e.Id) && other.Brain?.HerdId == b.HerdId) lead = other;
        return lead;
    }

    // ---------------- Wal ----------------

    private void ThinkWhale(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        double draft = WaterCreatures.Draft(e.Kind);
        if (b.FleeTime > 0 && b.FleeFrom is { } from)
        {
            if (m.Mood == SeaMood.Breathe) m.Breath = 25;
            SeaFlee(e, def, m, from);
            m.Goal = m.Goal with { Y = pos.Y - 3 };
        }
        else if (m.Mood == SeaMood.Breathe)
        {
            // oben: ein paar Mal blasen, langsam voran, dann wieder hinunter
            m.Goal = m.Goal with { Y = top - draft };
            if (pos.Y > top - draft - 0.35 && m.Next <= 0)
            {
                m.Next = 4 + _rng.NextDouble() * 2.5;
                SeaBreathe(e, Sound.WhaleBlow, 1.8, top);
                if (--m.Follows <= 0) (m.Mood, m.Breath, m.GoalTime) = (SeaMood.Roam, 40 + _rng.NextDouble() * 35, 0);
            }
            else if (m.GoalTime <= 0) SeaRoam(e, m, top, 9, 26, 6, draft, def.WalkSpeed);
        }
        else if (m.Breath <= 0) (m.Mood, m.Next, m.Follows) = (SeaMood.Breathe, 0, 3 + _rng.Next(3));
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 5)
            SeaRoam(e, m, top, 12, 34, 2.5, 8, def.WalkSpeed * (0.8 + _rng.NextDouble() * 0.4));
        SeaSwim(e, def, m, top, draft, 0.4, 0.8, 5.5);
    }

    // ---------------- Meeresschildkröte ----------------

    private void ThinkTurtle(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        double draft = WaterCreatures.Draft(e.Kind);
        if (WaterThreat(e, b, 1.8) is { } from) SeaFlee(e, def, m, from);
        else if (m.Breath <= 0)
        {
            // hoch zur Luft, ein, zwei Atemzüge, wieder hinunter
            if (m.Mood != SeaMood.Breathe) (m.Mood, m.Next) = (SeaMood.Breathe, 0);
            (m.Goal, m.Pace, m.GoalTime) = ((pos + FishAhead(e) * 3) with { Y = top - draft }, def.WalkSpeed * 0.9, 0);
            if (pos.Y > top - draft - 0.1 && m.Next <= 0)
            {
                SeaBreathe(e, Sound.SeaBreath, 0.5, top, 1.25f);
                m.Next = 2.5;
                if (++m.Follows >= 2) (m.Mood, m.Breath, m.Follows) = (SeaMood.Roam, 40 + _rng.NextDouble() * 30, 0);
            }
        }
        else if (m.Mood == SeaMood.Rest)
        {
            if (m.Time <= 0) (m.Mood, m.GoalTime) = (SeaMood.Roam, 0);
        }
        else if (m.Follows == 1 && (m.Goal - pos).Length < 0.7) (m.Mood, m.Time, m.Follows) = (SeaMood.Rest, 5 + _rng.NextDouble() * 9, 0); // am Seegras: weiden
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 0.8)
        {
            m.Follows = 0;
            if (_rng.NextDouble() < 0.6 && Pasture(pos) is { } grass) (m.Goal, m.Pace, m.GoalTime, m.Follows) = (grass, def.WalkSpeed, (grass - pos).Length / def.WalkSpeed + 4, 1);
            else SeaRoam(e, m, top, 2, 11, 0.4, 1, def.WalkSpeed * (0.8 + _rng.NextDouble() * 0.5));
        }
        if (m.Mood == SeaMood.Rest) m.Goal = pos with { Y = SeaFloor(pos) + 0.06 };
        SeaSwim(e, def, m, top, draft, b.FleeTime > 0 ? 2 : 1, 0.8, 0.9);
    }

    /// <summary>Eine Stelle mit Seegras oder Algen in der Nähe, dicht über dem Grund.</summary>
    private Vec3d? Pasture(Vec3d pos)
    {
        var p = pos.ToBlockPos();
        for (int i = 0; i < 16; i++)
        {
            int x = p.X + _rng.Next(-9, 10), z = p.Z + _rng.Next(-9, 10), y = p.Y + 1, n = 0;
            if (!BlockRegistry.IsLiquid(_world.GetBlock(x, y, z))) continue;
            while (n < 14 && BlockRegistry.IsLiquid(_world.GetBlock(x, y - 1, z))) (y, n) = (y - 1, n + 1);
            if (_world.GetBlock(x, y, z) is BlockIds.Eelgrass or BlockIds.RedAlgae or BlockIds.Bladderwrack) return new Vec3d(x + 0.5, y + 0.12, z + 0.5);
        }
        return null;
    }

    // ---------------- Rochen und Krake ----------------

    private void ThinkRay(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        if (WaterThreat(e, b, 1.7) is { } from) SeaFlee(e, def, m, from);
        else if (m.Mood == SeaMood.Rest)
        {
            if (m.Time <= 0) (m.Mood, m.GoalTime) = (SeaMood.Roam, 0);
        }
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 0.8)
        {
            if (_rng.NextDouble() < 0.35) (m.Mood, m.Time) = (SeaMood.Rest, 9 + _rng.NextDouble() * 24); // legt sich in den Sand
            else SeaRoam(e, m, top, 2, 13, 0.25, 40, def.WalkSpeed * (0.8 + _rng.NextDouble() * 0.6));
        }
        // immer dicht über dem Grund, dem er folgt
        double floor = SeaFloor(pos + FishAhead(e) * (m.Speed * 0.5));
        m.Goal = m.Goal with { Y = floor + (m.Mood == SeaMood.Rest ? 0.01 : 0.35 + 0.15 * System.Math.Sin(_seaClock * Dt * 0.4 + e.Id)) };
        SeaSwim(e, def, m, top, 0.6, b.FleeTime > 0 ? 3 : 1.2, 1.3, 0.8);
    }

    private void ThinkOctopus(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        if (WaterThreat(e, b, 2) is { } from)
        {
            if (m.Next <= 0)
            {
                m.Next = 14;
                EmitSound(Sound.InkPuff, pos + new Vec3d(0, 0.25, 0));
            }
            // rückwärts davon, die Augen zum Feind
            var way = (pos - from) with { Y = 0 };
            way = way.Length < 0.1 ? FishAhead(e) * -1 : way.Normalized();
            e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(way.X, way.Z), 9 * Dt);
            m.Speed += (def.RunSpeed - m.Speed) * System.Math.Min(1, 5 * Dt);
            if (!SeaFree(pos, way, 1.2, def.Height)) way = new Vec3d(-way.Z, 0, way.X) * m.Side;
            e.Body.Swim(_world, way * m.Speed + new Vec3d(0, System.Math.Min(0.9, (top - 0.9 - pos.Y) * 2), 0), Dt, 1 / Dt);
            (m.Mood, m.GoalTime) = (SeaMood.Roam, 0);
            return;
        }
        if (m.Mood == SeaMood.Rest)
        {
            if (m.Time <= 0) (m.Mood, m.GoalTime) = (SeaMood.Roam, 0);
        }
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 0.6)
        {
            // tags sitzt er meist still, nachts ist er unterwegs
            if (_rng.NextDouble() < (_calendar.Daylight > 0.4 ? 0.65 : 0.25)) (m.Mood, m.Time) = (SeaMood.Rest, 7 + _rng.NextDouble() * 18);
            else SeaRoam(e, m, top, 2, 6, 0.1, 40, def.WalkSpeed);
        }
        m.Speed = System.Math.Min(m.Speed, def.WalkSpeed * 2);
        m.Goal = m.Goal with { Y = SeaFloor(pos + FishAhead(e) * 0.4) + 0.01 };
        SeaSwim(e, def, m, top, 0.6, 1.4, 1.1, 0.5);
    }

    // ---------------- Riffhai ----------------

    private void ThinkShark(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double top)
    {
        var pos = e.Body.Position;
        double draft = WaterCreatures.Draft(e.Kind);
        var foe = b.FightTime > 0 && b.TargetPlayer is { } id && _players.TryGetValue(id, out var player) && !player.Dead && InFishWater(player)
            && (player.Position - pos).Length < 20 && _info.Settings.CreatureHostility != CreatureHostility.Off ? player : null;
        if (foe is null) b.TargetDistance = double.PositiveInfinity;
        if (foe is not null && m.Next <= 0)
        {
            var at = foe.Position + new Vec3d(0, 0.5, 0);
            double dist = (at - pos).Length, reach = def.AttackRange + PlayerBody.HalfWidth;
            (m.Mood, m.Goal, m.Pace, m.GoalTime) = (SeaMood.Roam, at, def.RunSpeed, 0.3);
            if (WillStrike(def, b, dist, reach)) ShowStrike(e, b);
            b.TargetDistance = dist;
            if (dist <= reach && b.AttackCooldown <= 0)
            {
                b.AttackCooldown = def.StrikePause;
                if (b.SinceStrike > def.StrikeLead + 0.15) ShowStrike(e, b);
                HurtPlayer(foe, def.Damage * _info.Settings.CreatureStrength, DamageCause.Creature, pos, def.Attack, def.Level, who: def.Name);
                m.Next = 1.8 + _rng.NextDouble(); // vorbei und in einem Bogen zurück
                (m.Goal, m.GoalTime) = (pos + FishAhead(e) * 7, m.Next);
            }
        }
        else if (foe is null && b.FleeTime > 0 && b.FleeFrom is { } from) SeaFlee(e, def, m, from);
        else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 1.5) SeaRoam(e, m, top, 4, 18, 0.8, 1.6, def.WalkSpeed * (0.8 + _rng.NextDouble() * 0.5));
        SeaSwim(e, def, m, top, draft, foe is null ? 1.1 : 3.4, foe is null ? 0.8 : 2.4, 1.5);
    }

    // ---------------- Robbe ----------------

    /// <summary>
    /// Am Strand liegt sie, bis jemand näher kommt: Dann robbt sie ins Wasser, schwimmt eine Weile und kommt an ihren Platz zurück. Im flachen Wasser
    /// läuft sie am Grund, ihr Körper sinkt (<see cref="WaterCreatures.Buoyancy"/>).
    /// </summary>
    private void ThinkSeal(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m, double? water)
    {
        var pos = e.Body.Position;
        var threat = b.Stun > 0 ? null : WaterThreat(e, b, 3.2);
        double wx = 0, wz = 0, speed = 0;
        if (m.Mood == SeaMood.Leap)
        {
            // mit Schwung über die Uferkante
            m.Rise -= LeapGravity * Dt;
            e.Body.Swim(_world, FishAhead(e) * m.Speed + new Vec3d(0, m.Rise, 0), Dt, 1 / Dt);
            if (m.Rise >= 0) return;
            if (e.Body.OnGround && water is null) (m.Mood, m.Speed, m.Rise) = (SeaMood.Breathe, 0, 0); // oben
            else if (e.Body.OnGround || m.Rise < -9 || water is { } missed && pos.Y < missed - 0.6) (m.Mood, m.Time, m.GoalTime) = (SeaMood.Roam, 8 + _rng.NextDouble() * 8, 0);
            return;
        }
        if (water is not { } top || top - pos.Y < 0.3)
        {
            m.Speed = m.Rise = 0;
            if (m.Mood == SeaMood.Breathe) (m.Mood, m.Home, m.Time, b.WanderTarget) = (SeaMood.Rest, pos, 40 + _rng.NextDouble() * 60, null); // wieder an Land: erst ein Stück hinauf, dann liegen
            if (threat is not null) m.Time = 0; // aufgeschreckt: bis ins Wasser, auch wenn der andere stehen bleibt
            if (m.Time <= 0)
            {
                if (b.WanderTarget is null || b.Timer <= 0)
                {
                    b.Timer = 1.5;
                    var sea = WaterCreatures.WaterNear(_world, pos.ToBlockPos(), 9)?.Center;
                    b.WanderTarget = sea is { } there ? there + ((there - pos) with { Y = 0 }).Normalized() * 1.5 : null;
                }
                if (b.WanderTarget is not null) speed = GoTo(b, pos, threat is null ? def.WalkSpeed * 1.3 : 2.3, 0.3, ref wx, ref wz);
            }
            else if (m.Time > 35 && m.Mood == SeaMood.Rest && (m.Home is not { } landed || (pos - landed).Length < 2.2) && WaterCreatures.WaterNear(_world, pos.ToBlockPos(), 2) is { } edge)
            {
                // vom Wasser weg den Strand hinauf
                var up = (pos - edge.Center) with { Y = 0 };
                if (up.Length > 0.05) (wx, wz, speed) = (up.X / up.Length, up.Z / up.Length, def.WalkSpeed);
                var next = (pos + new Vec3d(wx, -0.5, wz)).ToBlockPos();
                if (!WaterCreatures.Bank(e.Kind, _world.GetBlock(next)) && !WaterCreatures.Bank(e.Kind, _world.GetBlock(next.Offset(0, 1, 0)))) speed = 0;
            }
            if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), 2.6 * Dt);
            if (m.Home is null) (m.Home, m.Time, m.Mood) = (pos, 30 + _rng.NextDouble() * 60, SeaMood.Rest);
            e.Body.Step(_world, wx, wz, speed, speed > 0 && e.Body.Blocked && e.Body.OnGround, Dt);
            return;
        }
        double depth = top - SeaFloor(pos), draft = WaterCreatures.Draft(e.Kind);
        if (threat is { } from)
        {
            SeaFlee(e, def, m, from);
            if (m.Mood != SeaMood.Rest) m.Time = System.Math.Max(m.Time, 15);
        }
        if (m.Mood == SeaMood.Rest) (m.Mood, m.Time, m.GoalTime) = (SeaMood.Roam, 35 + _rng.NextDouble() * 45, 0); // gerade hineingeglitten
        if (depth < 1.3 && (m.Mood == SeaMood.Breathe || threat is null && m.GoalTime <= 0))
        {
            // im Flachen: hinaus an Land oder hinunter ins Tiefe, zu Fuß am Grund
            if (b.WanderTarget is null || b.Timer <= 0)
            {
                b.Timer = 4;
                b.WanderTarget = m.Mood == SeaMood.Breathe && m.Home is { } bank ? bank : pos + new Vec3d((_rng.NextDouble() - 0.5) * 12, 0, (_rng.NextDouble() - 0.5) * 12);
            }
            speed = GoTo(b, pos, 1.4, 0.4, ref wx, ref wz);
            if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), 2.6 * Dt);
            e.Body.Step(_world, wx, wz, speed, speed > 0 && e.Body.Blocked && e.Body.OnGround, Dt);
            if (m.Mood == SeaMood.Breathe && m.Time < -45) (m.Mood, m.Time, m.Home) = (SeaMood.Roam, 40, null); // findet nicht hinauf: ein andermal, woanders
            return;
        }
        b.WanderTarget = null;
        if (threat is null)
        {
            if (m.Time <= 0 && m.Mood == SeaMood.Roam)
            {
                m.Home = m.Home is { } old && (old - pos).Length < 40 ? old : SealBank(pos, top);
                if (m.Home is null) m.Time = 20;
                else m.Mood = SeaMood.Breathe;
            }
            if (m.Mood == SeaMood.Breathe && m.Home is { } home)
            {
                (m.Goal, m.Pace, m.GoalTime) = (home with { Y = System.Math.Min(home.Y, top - draft) }, 2, 1);
                if (m.Time < -60) (m.Mood, m.Time, m.Home) = (SeaMood.Roam, 40, null);
            }
            else if (m.GoalTime <= 0 || (m.Goal - pos).Length < 1) SeaRoam(e, m, top, 2, 12, 0.3, draft, 1.6 + _rng.NextDouble() * 1.2);
        }
        if (m.Breath <= 0)
        {
            m.Goal = m.Goal with { Y = top - draft };
            if (pos.Y > top - draft - 0.15)
            {
                m.Breath = 14 + _rng.NextDouble() * 20;
                SeaBreathe(e, Sound.SeaBreath, 0.5, top, 1.1f);
            }
        }
        bool ashore = m.Mood == SeaMood.Breathe; // dann weicht sie dem Ufer nicht aus
        SeaSwim(e, def, m, top, draft, threat is null ? 1.8 : 3.4, 1.4, ashore ? -9 : 1);
        if (ashore && threat is null && e.Body.Blocked && e.Body.Position.Y > top - draft - 0.4) (m.Mood, m.Rise, m.Speed) = (SeaMood.Leap, 6, 2.6);
    }

    /// <summary>Ein Platz am Strand, zu dem eine Robbe schwimmen kann.</summary>
    private Vec3d? SealBank(Vec3d pos, double top)
    {
        int y = (int)System.Math.Ceiling(top) - 1;
        for (int i = 0; i < 40; i++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, far = 4 + _rng.NextDouble() * 26;
            int x = (int)System.Math.Floor(pos.X + System.Math.Cos(a) * far), z = (int)System.Math.Floor(pos.Z + System.Math.Sin(a) * far);
            for (int k = y; k <= y + 1; k++)
                if (WaterCreatures.Bank(EntityKind.Seal, _world.GetBlock(x, k, z)) && !BlockRegistry.IsSolid(_world.GetBlock(x, k + 1, z)) && !BlockRegistry.IsLiquid(_world.GetBlock(x, k + 1, z))
                    && WaterCreatures.WaterNear(_world, new BlockPos(x, k, z), 2) is not null) return new Vec3d(x + 0.5, k + 1, z + 0.5);
        }
        return null;
    }
}
