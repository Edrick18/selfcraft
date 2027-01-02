using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fische und die Ebbe (<see cref="Tides"/>): Fällt das Meer und wird es um einen Fisch flach, zieht er hinaus, solange er noch kann. Ohne das strandete bei
/// jeder Ebbe die Hälfte aller Fische im Flachen.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ab so wenig Wasser über dem Grund bricht er auf, und so viel braucht er am Ende der Ebbe noch (Blöcke, dazu seine eigene Höhe).</summary>
    private const double EbbLeaves = 1.3, EbbRoom = 0.5;

    /// <summary>In diesen Entfernungen sieht er sich nach tieferem Grund um, in so vielen Richtungen.</summary>
    private static readonly double[] EbbLooks = [3, 6, 11, 18, 28];
    private const int EbbTurns = 16;

    /// <summary>Höhe der Meeresfläche am Ende dieser Ebbe; null, solange das Wasser steigt oder die Welt keine Gezeiten hat.</summary>
    private double? _ebbTo;

    private void WatchEbb() =>
        _ebbTo = _info.Settings.Tides && !Tides.Turning(_calendar.TotalDays, _calendar.DaysPerMonth).Rising
            ? Tides.High + Tides.LowestAround(_calendar.TotalDays, _calendar.DaysPerMonth) : null;

    /// <summary>Oberkante des Grunds unter dem Wasser dieser Stelle; null, wo keines steht.</summary>
    private double? SeaGround(double x, double z, double y)
    {
        if (Waters.SurfaceAt(_world, x, y, z, 2, 3) is not { } top) return null;
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z), by = (int)System.Math.Ceiling(top) - 1;
        return by + 1 - FishHabitat.DepthBelow(_world, bx, by, bz, 8);
    }

    /// <summary>Zieht er gerade aus dem Flachen hinaus? Gesucht wird der tiefste Grund, zu dem ein gerader Weg durchs Wasser führt.</summary>
    private bool LeaveWithEbb(ServerEntity e, FishState f)
    {
        var p = e.Body.Position;
        if (_ebbTo is not { } low || p.Y < Tides.Lowest - 1) return false;
        var (half, high) = FishHabitat.Extent(f.Def, f.Size);
        if (!Waters.IsSea(_world, (int)System.Math.Floor(p.X), WorldConstants.SeaLevel, (int)System.Math.Floor(p.Z))
            || SeaGround(p.X, p.Z, p.Y) is not { } ground || low - ground > EbbRoom + high * 2
            || Waters.SurfaceAt(_world, p.X, p.Y, p.Z) is not { } top || top - ground > EbbLeaves + high * 2) return false;
        var m = f.Mind;
        m.HuntTime = 0;
        if (m.GoalTime > 0 && (f.Goal - p).Length > 0.6) return true; // schon unterwegs
        double y = System.Math.Max(ground + high + 0.03, System.Math.Min((ground + top) / 2, top - high - 0.05)), best = 0;
        for (int i = 0; i < EbbTurns; i++)
        {
            double turn = i * System.Math.Tau / EbbTurns;
            var dir = new Vec3d(System.Math.Cos(turn), 0, System.Math.Sin(turn));
            foreach (double far in EbbLooks)
            {
                var to = p + dir * far;
                if (SeaGround(to.X, to.Z, p.Y) is not { } there || (ground - there) / (4 + far) is var gain && gain <= best) continue;
                double free = FishHabitat.Reach(_world, p with { Y = y }, to with { Y = y }, half, high);
                if (free < System.Math.Min(far, 2)) break; // in dieser Richtung ist gleich Schluss
                if (free < far * 0.8) continue;
                best = gain;
                f.Goal = p with { Y = y } + dir * free;
                m.GoalTime = free / (f.Def.Swim * 1.2) + 1;
            }
        }
        if (best <= 0) return false;
        f.Pace = f.Def.Swim * 1.2;
        m.Cruise = -1;
        return true;
    }
}
