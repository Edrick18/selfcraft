using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Die Vögel am Wasser (<see cref="WaterCreatures.Flies"/>). Möwen kreisen über der Küste, stoßen nach Fischen, die dicht unter der Fläche stehen,
/// und ruhen auf den Wellen oder am Strand. Der Reiher steht lange still am Ufer, stakst ein paar Schritte, stößt mit dem Schnabel zu und fliegt an
/// ein anderes Ufer, wenn man ihm zu nahe kommt. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed partial class GameServer
{
    private void ThinkShoreBird(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        var m = b.Sea ??= new SeaMind { Time = 12 + _rng.NextDouble() * 30, Next = 3 + _rng.NextDouble() * 9, Side = (e.Id & 1) * 2 - 1, Mood = def.Kind == EntityKind.Heron ? SeaMood.Rest : SeaMood.Roam };
        m.Time -= Dt;
        m.GoalTime -= Dt;
        m.Next -= Dt;
        m.Look -= Dt;
        if (def.Kind == EntityKind.Heron) ThinkHeron(e, def, b, m);
        else ThinkGull(e, def, b, m);
    }

    // ---------------- Fliegen ----------------

    /// <summary>
    /// Ein Takt Flug zum Ziel: Der Vogel dreht höchstens <paramref name="turn"/> Rad je Sekunde, wird dabei langsamer und steigt oder sinkt sanft
    /// (höchstens <paramref name="dive"/> abwärts). Stößt er an einen Baum oder Hang, zieht er hoch und dreht ab.
    /// </summary>
    private void BirdFly(ServerEntity e, SeaMind m, double pace, double turn, double dive)
    {
        var way = m.Goal - e.Body.Position;
        double level = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
        if (level > 0.15)
        {
            double want = System.Math.Atan2(-way.X, -way.Z), off = System.Math.Abs(System.Math.IEEERemainder(want - e.Yaw, System.Math.Tau));
            e.Yaw = TurnToward(e.Yaw, want, turn * Dt);
            pace *= System.Math.Max(0.4, System.Math.Cos(off));
        }
        m.Speed += (pace - m.Speed) * System.Math.Min(1, 2.2 * Dt);
        double rise = System.Math.Clamp(way.Y * 1.3, -dive, 2.6);
        if (e.Body.Blocked) (rise, m.Rise) = (2.6, System.Math.Max(m.Rise, 1.2));
        m.Rise += (rise - m.Rise) * System.Math.Min(1, 4 * Dt);
        e.Body.Swim(_world, FishAhead(e) * m.Speed + new Vec3d(0, m.Rise, 0), Dt, 1 / Dt);
        if (!e.Body.Blocked) return;
        e.Yaw = TurnToward(e.Yaw, e.Yaw + m.Side, 2.5 * Dt);
        m.Speed *= 0.8;
    }

    /// <summary>So hoch steht hier etwas im Weg: Boden, Wasser oder Baumkronen; gesucht wird von <paramref name="from"/> höchstens 14 Blöcke abwärts.</summary>
    private double RoofBelow(double x, double z, double from)
    {
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z), y = (int)System.Math.Floor(from);
        for (int n = 0; n < 14; n++, y--)
            if (_world.GetBlock(bx, y, bz) is var id && (BlockRegistry.IsSolid(id) || BlockRegistry.IsLiquid(id))) return y + 1;
        return from - 14;
    }

    /// <summary>Auffliegen: Alle in der Schar steigen mit auf.</summary>
    private void TakeOff(ServerEntity e, CreatureBrain b, SeaMind m)
    {
        (m.Mood, m.Time, m.Rise) = (SeaMood.Roam, 25 + _rng.NextDouble() * 35, 1.8);
        m.Speed = System.Math.Max(m.Speed, 1.5);
        if (b.HerdId == 0) return;
        foreach (var other in _entities.All)
            if (other != e && other.Kind == e.Kind && other.Brain is { FleeTime: <= 0 } mate && mate.HerdId == b.HerdId && (other.Body.Position - e.Body.Position).Length < 14)
                (mate.FleeTime, mate.FleeFrom) = (1.2 + _rng.NextDouble(), b.FleeFrom ?? e.Body.Position);
    }

    // ---------------- Möwe ----------------

    private void ThinkGull(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m)
    {
        var pos = e.Body.Position;
        bool night = _calendar.Daylight < 0.25;
        if (m.Mood == SeaMood.Rest)
        {
            bool scared = b.Stun <= 0 && WaterThreat(e, b, 3) is not null;
            if (scared || m.Time <= 0 && !night)
            {
                m.Home = null;
                TakeOff(e, b, m);
            }
            else if (Waters.SurfaceAt(_world, pos.X, pos.Y + 0.02, pos.Z, 0, 0) is { } top)
            {
                // sitzt auf den Wellen und treibt ein wenig
                double drift = _seaClock * Dt * 0.07 + e.Id;
                e.Yaw = TurnToward(e.Yaw, drift * 1.7, 0.3 * Dt);
                e.Body.Swim(_world, new Vec3d(System.Math.Cos(drift) * 0.12, System.Math.Clamp((top - WaterCreatures.GullDraft - pos.Y) * 6, -2, 2), System.Math.Sin(drift) * 0.12), Dt, 2.5);
                return;
            }
            else if (pos.Y - RoofBelow(pos.X, pos.Z, pos.Y + 0.1) > 0.7)
            {
                // über die Kante getreten oder der Boden ist fort: Sie breitet die Flügel aus, statt zu fallen
                (m.Mood, m.Home, m.Time, m.Rise, m.Speed) = (SeaMood.Roam, null, 20 + _rng.NextDouble() * 30, 0.5, 1.5);
            }
            else
            {
                // am Strand: stehen, ein paar Schritte trippeln
                double wx = 0, wz = 0, speed = 0;
                if (b.Timer <= 0)
                {
                    b.Timer = 3 + _rng.NextDouble() * 6;
                    double a = _rng.NextDouble() * System.Math.Tau;
                    b.WanderTarget = _rng.NextDouble() < 0.5 ? pos + new Vec3d(System.Math.Cos(a) * 1.6, 0, System.Math.Sin(a) * 1.6) : null;
                }
                if (b.WanderTarget is not null) speed = GoTo(b, pos, def.WalkSpeed, 0.2, ref wx, ref wz);
                if (speed > 0 && (pos + new Vec3d(wx * 0.5, -0.4, wz * 0.5)).ToBlockPos() is var step && !WaterCreatures.Bank(e.Kind, _world.GetBlock(step)) && !RockPerch(step.X, step.Y, step.Z, _world.GetBlock(step))) (speed, b.WanderTarget) = (0, null);
                if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), 5 * Dt);
                e.Body.Step(_world, wx, wz, speed, false, Dt);
                return;
            }
        }
        if (m.Home is not { } home || m.Look <= 0) home = GullCircle(e, b, m);
        switch (m.Mood)
        {
            case SeaMood.Swoop:
                // hinab, streift die Fläche und zieht wieder hoch
                if (pos.Y < m.Goal.Y + 0.25 || m.GoalTime <= 0)
                {
                    (m.Mood, m.Rise) = (SeaMood.Roam, 2.2);
                    m.Next = 9 + _rng.NextDouble() * 18;
                    break;
                }
                BirdFly(e, m, def.RunSpeed, 3, 5.5);
                return;
            case SeaMood.Land:
            {
                double dx = m.Goal.X - pos.X, dz = m.Goal.Z - pos.Z, level = System.Math.Sqrt(dx * dx + dz * dz);
                if (level < 0.4 && pos.Y - m.Goal.Y < 0.12)
                {
                    (m.Mood, m.Time, m.Speed, m.Rise, b.WanderTarget) = (SeaMood.Rest, 14 + _rng.NextDouble() * 35, 0, 0, null);
                    return;
                }
                if (m.GoalTime <= 0) break; // kommt nicht hin: weiter kreisen
                var goal = m.Goal;
                if (level > 5) m.Goal = goal with { Y = System.Math.Max(goal.Y + level * 0.45, RoofBelow(pos.X, pos.Z, pos.Y) + 1.5) };
                BirdFly(e, m, System.Math.Clamp(level * 1.3, 0.35, 4), 3.4, 2);
                m.Goal = goal;
                return;
            }
        }
        // kreisen: immer ein Stück voraus auf dem Kreis um die Mitte; jede in eigener Weite, Höhe und Richtung
        m.Mood = SeaMood.Roam;
        if (m.Next <= 0 && !night)
        {
            m.Next = 2;
            if (GullPrey(e) is { } prey)
            {
                (m.Mood, m.Goal, m.GoalTime) = (SeaMood.Swoop, prey, 4.5);
                return;
            }
        }
        if (m.Time <= 0 || night)
        {
            if (GullPerch(pos, home) is { } perch)
            {
                (m.Mood, m.Goal, m.GoalTime) = (SeaMood.Land, perch, 14);
                return;
            }
            m.Time = 4;
        }
        double wide = 6 + e.Id * 7 % 8, high = 5.5 + e.Id * 5 % 6 + System.Math.Sin(_seaClock * Dt * 0.23 + e.Id), at = System.Math.Atan2(pos.Z - home.Z, pos.X - home.X) + 0.75 * m.Side;
        m.Goal = new Vec3d(home.X + System.Math.Cos(at) * wide, home.Y + high, home.Z + System.Math.Sin(at) * wide);
        m.Goal = m.Goal with { Y = System.Math.Max(m.Goal.Y, RoofBelow(m.Goal.X, m.Goal.Z, m.Goal.Y + 6) + 3) };
        BirdFly(e, m, b.FleeTime > 0 ? def.RunSpeed : def.RunSpeed * 0.68, 1.5, 2);
    }

    /// <summary>
    /// Mitte der Kreise in Höhe der Wasserfläche: in der Nähe der Schar, über Meer oder Strand. Alle paar Sekunden rückt sie ein Stück weiter.
    /// </summary>
    private Vec3d GullCircle(ServerEntity e, CreatureBrain b, SeaMind m)
    {
        var pos = e.Body.Position;
        m.Look = 9 + _rng.NextDouble() * 9;
        var middle = m.Home ?? pos with { Y = RoofBelow(pos.X, pos.Z, pos.Y) };
        if (LeaderOf(e, b)?.Brain?.Sea?.Home is { } flock && (flock - pos).Length < 40) middle = flock;
        if (_rng.NextDouble() < 0.7 && RockOver(middle) is { } rock)
        {
            m.Home = rock;
            return rock;
        }
        for (int i = 0; i < 12; i++)
        {
            // findet sich nahebei kein Wasser, etwa über einem Wald, sieht sie sich weiter um
            double a = _rng.NextDouble() * System.Math.Tau, far = 3 + _rng.NextDouble() * (i < 6 ? 9 : 28);
            int x = (int)System.Math.Floor(middle.X + System.Math.Cos(a) * far), z = (int)System.Math.Floor(middle.Z + System.Math.Sin(a) * far);
            for (int y = (int)System.Math.Floor(middle.Y) + 3, n = 0; n < 26; n++, y--)
                if (_world.IsLoaded(x, y, z) && BlockRegistry.IsStillWater(_world.GetBlock(x, y, z)) && Waters.IsWet(_world, x, y, z))
                {
                    var there = new Vec3d(x + 0.5, y + 1, z + 0.5);
                    if (Foreign(e.Kind, there, there.Y)) break;
                    m.Home = there;
                    return there;
                }
        }
        // kein Meer weit und breit: bleiben, aber nicht auf der Höhe der Baumkrone, über der sie anfing
        var ground = _world.Generator.GroundAt((int)System.Math.Floor(middle.X), (int)System.Math.Floor(middle.Z));
        middle = middle with { Y = System.Math.Min(middle.Y, System.Math.Max(ground.Height, ground.Flooded ? ground.Water : 0) + 1) };
        m.Home = middle;
        return middle;
    }

    /// <summary>So weit sieht eine Möwe einen Felspfeiler, um den sie kreist.</summary>
    private const double GullRock = 48;

    /// <summary>Über dem nächsten Felspfeiler im Meer (<c>TerrainGenerator.SeaPillars.cs</c>), knapp unter seinem Gipfel; null, wenn keiner in der Nähe steht oder er noch nicht geladen ist.</summary>
    private Vec3d? RockOver(Vec3d near)
    {
        if (_world.Generator.PillarNear(near.X, near.Z, GullRock) is not { } rock) return null;
        int x = (int)System.Math.Floor(rock.X), z = (int)System.Math.Floor(rock.Z), top = _world.Generator.GroundAt(x, z).Height;
        return top > WorldConstants.SeaLevel + 3 && _world.IsLoaded(x, top, z) ? new Vec3d(rock.X, top - 2, rock.Z) : null;
    }

    /// <summary>Oben auf einem Felspfeiler ruht sie auch auf Gras und blankem Fels.</summary>
    private bool RockPerch(int x, int y, int z, ushort under) =>
        y > WorldConstants.SeaLevel + 3 && BlockRegistry.Get(under) is { Solid: true, Render: RenderKind.Opaque } && _world.Generator.PillarNear(x + 0.5, z + 0.5, 12) is not null
        && !BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z));

    /// <summary>Wohin sie stößt: auf einen Fisch dicht unter der Fläche, sonst irgendwo voraus ins offene Wasser.</summary>
    private Vec3d? GullPrey(ServerEntity e)
    {
        var pos = e.Body.Position;
        var ahead = FishAhead(e);
        foreach (var fish in _fishes)
        {
            var way = fish.Body.Position - pos;
            double level = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
            if (fish.Removed || level is < 4 or > 13 || way.X * ahead.X + way.Z * ahead.Z < level * 0.5) continue;
            if (Waters.SurfaceAt(_world, fish.Body.Position.X, fish.Body.Position.Y, fish.Body.Position.Z, 0, 1) is { } top && OpenWater(fish.Body.Position.X, fish.Body.Position.Z, top))
                return fish.Body.Position with { Y = top - 0.12 };
        }
        if (_rng.NextDouble() < 0.7) return null;
        var spot = pos + ahead * (6 + _rng.NextDouble() * 4);
        double level2 = RoofBelow(spot.X, spot.Z, pos.Y);
        return Waters.SurfaceAt(_world, spot.X, level2 - 0.6, spot.Z, 0, 1) is { } sea && OpenWater(spot.X, spot.Z, sea) ? spot with { Y = sea - 0.12 } : null;
    }

    /// <summary>Ein Platz zum Ausruhen in der Nähe, wo niemand steht: auf den Wellen oder am Strand.</summary>
    private Vec3d? GullPerch(Vec3d pos, Vec3d home)
    {
        for (int i = 0; i < 6; i++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, far = 5 + _rng.NextDouble() * 14, x = pos.X + System.Math.Cos(a) * far, z = pos.Z + System.Math.Sin(a) * far;
            double y = RoofBelow(x, z, System.Math.Min(pos.Y, home.Y + 6));
            int bx = (int)System.Math.Floor(x), by = (int)System.Math.Floor(y) - 1, bz = (int)System.Math.Floor(z);
            ushort under = _world.GetBlock(bx, by, bz);
            var spot = new Vec3d(x, y, z);
            if (NearestPlayer(spot, 8) is not null) continue;
            if ((WaterCreatures.Bank(EntityKind.Gull, under) || RockPerch(bx, by, bz, under)) && !BlockRegistry.IsSolid(_world.GetBlock(bx, by + 2, bz))) return spot;
            if (BlockRegistry.IsStillWater(under) && Waters.SurfaceAt(_world, x, y - 0.6, z, 0, 1) is { } top && OpenWater(x, z, top)) return spot with { Y = top - WaterCreatures.GullDraft };
        }
        return null;
    }

    // ---------------- Reiher ----------------

    private void ThinkHeron(ServerEntity e, CreatureDef def, CreatureBrain b, SeaMind m)
    {
        var pos = e.Body.Position;
        if (m.Mood == SeaMood.Rest)
        {
            bool scared = b.Stun <= 0 && WaterThreat(e, b, 4.5) is not null;
            if (scared || m.Time <= -90)
            {
                if (HeronShore(pos, b.FleeFrom) is { } shore)
                {
                    (m.Mood, m.Home, m.Goal, m.GoalTime, m.Rise, m.Speed) = (SeaMood.Land, shore, shore, 30, 2, 1.2);
                    if (scared) EmitSound(Sound.CallHeron, pos + new Vec3d(0, 1, 0));
                }
                else if (scared)
                {
                    // kein anderes Ufer in Sicht: zu Fuß davon
                    double fx = 0, fz = 0, run = RunFrom(e, def, b.FleeFrom!.Value, ref fx, ref fz) * 0.45;
                    if (!HeronMayStand(pos + new Vec3d(fx, 0, fz) * 0.7)) run = 0;
                    e.Body.Step(_world, fx, fz, run, false, Dt);
                    return;
                }
                else m.Time = 30;
                if (m.Mood == SeaMood.Rest) return;
            }
            else
            {
                double wx = 0, wz = 0, speed = 0;
                if (b.Timer <= 0)
                {
                    // meist steht er; dann ein paar langsame Schritte am Ufer entlang
                    b.Timer = 6 + _rng.NextDouble() * 14;
                    b.WanderTarget = null;
                    for (int i = 0; i < 6 && b.WanderTarget is null && _rng.NextDouble() < 0.75; i++)
                    {
                        double a = _rng.NextDouble() * System.Math.Tau, far = 1.5 + _rng.NextDouble() * 3;
                        var goal = pos + new Vec3d(System.Math.Cos(a) * far, 0, System.Math.Sin(a) * far);
                        if (HeronMayStand(goal)) b.WanderTarget = goal;
                    }
                }
                if (b.WanderTarget is not null) speed = GoTo(b, pos, def.WalkSpeed, 0.2, ref wx, ref wz);
                if (speed > 0 && !HeronMayStand(pos + new Vec3d(wx, 0, wz) * 0.45)) (speed, b.WanderTarget) = (0, null);
                if (speed > 0) e.Yaw = TurnToward(e.Yaw, System.Math.Atan2(-wx, -wz), 2.5 * Dt);
                else if (WaterCreatures.WaterNear(_world, pos.ToBlockPos().Offset(0, -1, 0), 2) is { } water)
                {
                    // er steht mit dem Schnabel zum Wasser und stößt manchmal zu
                    var way = water.Center - pos;
                    double want = System.Math.Atan2(-way.X, -way.Z);
                    e.Yaw = TurnToward(e.Yaw, want, 0.9 * Dt);
                    if (m.Next <= 0 && System.Math.Abs(System.Math.IEEERemainder(want - e.Yaw, System.Math.Tau)) < 0.2)
                    {
                        m.Next = 9 + _rng.NextDouble() * 22;
                        ShowStrike(e, b);
                    }
                }
                e.Body.Step(_world, wx, wz, speed, false, Dt);
                return;
            }
        }
        // im Flug zum anderen Ufer: erst hoch, dann in weitem Bogen hinunter
        var spot = m.Home ?? pos;
        double dx = spot.X - pos.X, dz = spot.Z - pos.Z, level = System.Math.Sqrt(dx * dx + dz * dz);
        if (level < 0.45 && pos.Y - spot.Y < 0.15)
        {
            (m.Mood, m.Time, m.Speed, m.Rise, b.WanderTarget) = (SeaMood.Rest, 30 + _rng.NextDouble() * 60, 0, 0, null);
            return;
        }
        if (m.GoalTime <= 0 || NearestPlayer(spot, 5) is not null)
        {
            m.GoalTime = 20;
            if (HeronShore(pos, NearestPlayer(pos, 24)?.Position) is { } other) m.Home = spot = other;
            else if (m.Side != 0 && UnseenByAll(pos, FarBirds))
            {
                _entities.Remove(e);
                return;
            }
        }
        double cruise = System.Math.Max(spot.Y + 7, RoofBelow(pos.X + dx / System.Math.Max(1, level) * 3, pos.Z + dz / System.Math.Max(1, level) * 3, pos.Y + 5) + 3.5);
        m.Goal = spot with { Y = level > 9 ? cruise : spot.Y + System.Math.Max(0, level - 0.6) * 0.75 };
        BirdFly(e, m, level > 7 ? def.RunSpeed : System.Math.Clamp(level * 1.1, 0.35, 3.6), level > 9 ? 1.6 : 3, 1.8);
    }

    /// <summary>Kann ein Reiher hier stehen: gewachsener Boden auf dieser Höhe (oder eine Stufe daneben), höchstens zwei Blöcke vom Wasser?</summary>
    private bool HeronMayStand(Vec3d at)
    {
        var p = at.ToBlockPos();
        for (int dy = 0; dy >= -2; dy--)
        {
            ushort id = _world.GetBlock(p.X, p.Y + dy, p.Z);
            if (BlockRegistry.IsLiquid(id)) return false;
            if (!BlockRegistry.IsSolid(id)) continue;
            return WaterCreatures.Bank(EntityKind.Heron, id) && !BlockRegistry.IsSolid(_world.GetBlock(p.X, p.Y + dy + 2, p.Z)) && WaterCreatures.WaterNear(_world, p.Offset(0, dy, 0), 2) is not null;
        }
        return false;
    }

    /// <summary>Ein anderes Ufer für ihn, 12 bis 38 Blöcke weit, nicht in der Nähe eines Spielers und lieber nicht über ihn hinweg.</summary>
    private Vec3d? HeronShore(Vec3d pos, Vec3d? away)
    {
        for (int i = 0; i < 60; i++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, far = 12 + _rng.NextDouble() * 26;
            double x = pos.X + System.Math.Cos(a) * far, z = pos.Z + System.Math.Sin(a) * far;
            if (away is { } foe && i < 40 && (x - pos.X) * (foe.X - pos.X) + (z - pos.Z) * (foe.Z - pos.Z) > 0) continue;
            int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
            if (Surface(bx, bz, (int)pos.Y) is not { } y || System.Math.Abs(y - pos.Y) > 6) continue;
            var spot = new Vec3d(bx + 0.5, y, bz + 0.5);
            if (HeronMayStand(spot) && NearestPlayer(spot, 10) is null) return spot;
        }
        return null;
    }
}
