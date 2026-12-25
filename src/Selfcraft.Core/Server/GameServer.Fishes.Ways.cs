using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Eigenheiten einzelner Fischarten (<see cref="FishWays"/>): am Grund liegen, am Riff weiden, bei der Anemone bleiben. Zahlen vorläufig.</summary>
public sealed partial class GameServer
{
    /// <summary>So lange liegt ein Grundfisch, bis er ein Stück weiterzieht (Sekunden), und so weit zieht er dann (Blöcke).</summary>
    private const double LieFrom = 8, LieTo = 26, LieHopFrom = 1.5, LieHopTo = 5;

    /// <summary>So oft geht das nächste Ziel an eine Koralle, so weit sieht er sich danach um, und so lange zupft er daran (Sekunden).</summary>
    private const double GrazeChance = 0.7, GrazeFrom = 2, GrazeTo = 5;
    private const int GrazeRange = 6, GrazeLooks = 24;

    /// <summary>Tut die Art hier etwas Eigenes, statt umherzuschwimmen? Aufgerufen, wenn sie ein neues Ziel braucht.</summary>
    private bool FollowWay(ServerEntity e, FishState f)
    {
        var kind = f.Def.Kind;
        if (FishWays.KeepsHome(kind)) return StayHome(e, f);
        if (FishWays.Lies(kind, _calendar.HourOfDay is > 6 and < 18)) return LieDown(e, f);
        return FishWays.Grazes(kind) && Graze(e, f);
    }

    /// <summary>So hoch über dem Grund, wie die Art gern ist, in der Säule dieser Stelle; null ohne Wasser.</summary>
    private double? FishGround(FishState f, Vec3d at)
    {
        int x = (int)System.Math.Floor(at.X), y = (int)System.Math.Floor(at.Y), z = (int)System.Math.Floor(at.Z);
        if (!BlockRegistry.IsLiquid(_world.GetBlock(x, y, z))) return null;
        for (int i = 0; i < 16 && BlockRegistry.IsLiquid(_world.GetBlock(x, y - 1, z)); i++) y--;
        return y + FishHabitat.Extent(f.Def, f.Size).High + FishWays.AboveGround(f.Def.Kind);
    }

    /// <summary>Er liegt am Grund; ab und zu schwimmt er dicht darüber ein Stück weiter und legt sich wieder hin.</summary>
    private bool LieDown(ServerEntity e, FishState f)
    {
        var p = e.Body.Position;
        var m = f.Mind;
        if (FishGround(f, p) is not { } ground) return false;
        if (p.Y - ground > 0.15) // noch nicht unten: erst hinab
        {
            f.Goal = p with { Y = System.Math.Max(ground, p.Y - 4) };
            f.Pace = f.Def.Swim;
            m.GoalTime = 1;
            return true;
        }
        if (_rng.NextDouble() < 0.5 && m.Speed < 0.1)
        {
            (f.Goal, f.Pace, m.GoalTime) = (p with { Y = ground }, 0.1, LieFrom + _rng.NextDouble() * (LieTo - LieFrom));
            return true;
        }
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        double yaw = e.Yaw + (_rng.NextDouble() - 0.5) * 2.4, far = LieHopFrom + _rng.NextDouble() * (LieHopTo - LieHopFrom);
        var goal = p + new Vec3d(-System.Math.Sin(yaw) * far, 0.02, -System.Math.Cos(yaw) * far);
        double free = FishHabitat.Reach(_world, p, goal, half, high);
        if (free < 0.4 || PassesSwimmer(p, goal))
        {
            (f.Goal, f.Pace, m.GoalTime) = (p, 0.1, 1 + _rng.NextDouble() * 3);
            return true;
        }
        goal = p + (goal - p).Normalized() * free;
        f.Goal = goal with { Y = FishGround(f, goal) ?? goal.Y };
        f.Pace = f.Def.Swim * (0.8 + _rng.NextDouble() * 0.5);
        m.GoalTime = free / f.Pace + 0.6;
        return true;
    }

    /// <summary>Zur nächsten Koralle und dort eine Weile zupfen.</summary>
    private bool Graze(ServerEntity e, FishState f)
    {
        if (_rng.NextDouble() >= GrazeChance || _calendar.HourOfDay is < 5.5 or > 18.5) return false;
        var p = e.Body.Position;
        var here = p.ToBlockPos();
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        for (int i = 0; i < GrazeLooks; i++)
        {
            var at = new BlockPos(here.X + _rng.Next(-GrazeRange, GrazeRange + 1), here.Y + _rng.Next(-5, 2), here.Z + _rng.Next(-GrazeRange, GrazeRange + 1));
            if (!Waterlife.IsCoral(_world.GetBlock(at))) continue;
            // davor stehen, das Maul an der Koralle
            var centre = at.Center;
            var side = (p - centre) with { Y = 0 };
            var goal = side.Length < 0.3 ? centre + new Vec3d(0, 0.6 + high, 0) : centre + side.Normalized() * (0.55 + half) + new Vec3d(0, 0.15, 0);
            var way = goal - p;
            if (way.Length < 0.7 || !FishHabitat.Fits(_world, goal, half, high) || FishHabitat.Reach(_world, p, goal, half, high) < way.Length - 0.3 || PassesSwimmer(p, goal)) continue;
            f.Goal = goal;
            f.Pace = f.Def.Swim * (0.8 + _rng.NextDouble() * 0.4);
            f.Mind.GoalTime = way.Length / f.Pace + GrazeFrom + _rng.NextDouble() * (GrazeTo - GrazeFrom);
            return true;
        }
        return false;
    }

    /// <summary>Er tänzelt um seine Anemone. Ohne eine schwimmt er umher wie andere und sucht.</summary>
    private bool StayHome(ServerEntity e, FishState f)
    {
        var m = f.Mind;
        if (m.Home is not { } home || _world.GetBlock(home) != BlockIds.SeaAnemone)
        {
            m.Home = AnemoneNear(e.Body.Position.ToBlockPos(), FishWays.HomeSearch);
            if (m.Home is null) return false;
            home = m.Home.Value;
        }
        var p = e.Body.Position;
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        for (int i = 0; i < 4; i++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, r = 0.35 + _rng.NextDouble() * (FishWays.HomeRange - 0.35);
            var goal = home.Center + new Vec3d(System.Math.Cos(a) * r, 0.25 + _rng.NextDouble() * 1.1, System.Math.Sin(a) * r);
            if (!FishHabitat.Fits(_world, goal, half, high) || FishHabitat.Reach(_world, p, goal, half, high) < (goal - p).Length - 0.05) continue;
            f.Goal = goal;
            break;
        }
        f.Pace = f.Def.Swim * (0.7 + _rng.NextDouble() * 0.9);
        m.GoalTime = 0.6 + _rng.NextDouble() * 1.8;
        return true;
    }

    /// <summary>Die nächste Seeanemone in diesem Würfel, oder null.</summary>
    private BlockPos? AnemoneNear(BlockPos at, int range)
    {
        BlockPos? best = null;
        int near = int.MaxValue;
        for (int dy = -range; dy <= range; dy++)
        for (int dx = -range; dx <= range; dx++)
        for (int dz = -range; dz <= range; dz++)
        {
            int far = dx * dx + dy * dy + dz * dz;
            if (far >= near || _world.GetBlock(at.X + dx, at.Y + dy, at.Z + dz) != BlockIds.SeaAnemone) continue;
            (best, near) = (new BlockPos(at.X + dx, at.Y + dy, at.Z + dz), far);
        }
        return best;
    }

    /// <summary>Anemonenfische erscheinen nur dort, wo eine Anemone steht: höchstens ein Paar mit einem Jungen an jeder.</summary>
    private int SpawnAtAnemone(FishDef def, BlockPos floor, int count)
    {
        if (AnemoneNear(floor, FishWays.HomeSearch) is not { } home || !UnseenByAll(home.Center)) return 0;
        foreach (var e in _fishes)
            if (!e.Removed && e.Fish!.Mind.Home == home) return 0;
        int shoal = _nextShoal++, came = 0;
        double size = FishSize();
        for (int i = 0; i < count; i++)
        {
            double own = System.Math.Clamp(size - i * 0.12, SmallestFish, BiggestFish); // der größte führt
            var (half, high) = FishHabitat.Extent(def, own);
            for (int k = 0; k < 8; k++)
            {
                var at = home.Center + new Vec3d((_rng.NextDouble() - 0.5) * 1.6, 0.2 + _rng.NextDouble() * 0.8, (_rng.NextDouble() - 0.5) * 1.6);
                if (!FishHabitat.Fits(_world, at, half, high)) continue;
                var mind = AddFish(def, at, own, shoal).Fish!.Mind;
                (mind.Home, mind.Cruise) = (home, 0);
                came++;
                break;
            }
        }
        return came;
    }
}
