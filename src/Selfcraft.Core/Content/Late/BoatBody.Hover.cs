using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Luftkissen: Läuft das Gebläse, schwebt der Rumpf knapp über allem, was unter ihm liegt, über Wasser wie über Eis, Sand und Wiese. Stufen von einem
/// Block kommt er hinauf und verliert dabei Fahrt. Nichts hält ihn seitlich fest, darum rutscht er in der Kurve weiter.
/// </summary>
public sealed partial class BoatBody
{
    /// <summary>So hoch schwebt der Rumpf über Wasser und Boden, und so hoch ist die höchste Stufe, über die er kommt (Blöcke).</summary>
    public const double CushionRise = 0.14, CushionClimb = 1.12;

    /// <summary>Tiefer als das unter ihm trägt ihn nichts mehr: Er fällt, bis der Boden nahe ist.</summary>
    private const double CushionReach = 2.5;

    /// <summary>So weit schaut das Kissen voraus (Sekunden Fahrt): Vor einer Stufe hebt er sich schon.</summary>
    private const double CushionAhead = 0.35;

    /// <summary>So viel Fahrt bleibt nach einer Stufe, an der er hängen blieb.</summary>
    private const double ClimbKeeps = 0.7;

    /// <summary>So viel der Richtung behält er in der Kurve bei, und so rasch hört das Rutschen auf (je Sekunde).</summary>
    private const double DriftShare = 0.55, DriftFade = 0.9;

    /// <summary>Läuft das Gebläse? Setzt, wer das Boot rechnet: Es braucht Ladung und jemanden am Steuer.</summary>
    public bool Cushion { get; set; }

    private bool Hovers => Def.Hovers && Cushion;

    /// <summary>Höhe des Bodens, auf der der Rumpf dort schweben würde; null, wenn darunter nur Luft ist.</summary>
    public double? CushionAt(IBlockAccess world, Vec3d at, double yaw)
    {
        double top = double.MinValue;
        foreach (var (_, _, p) in Points(at, yaw))
            if (GroundAt(world, p.X, p.Z, at.Y) is { } g && g > top) top = g;
        return top == double.MinValue ? null : top + CushionRise;
    }

    /// <summary>Die Fläche, die das Kissen trägt: Wasser oder die Oberkante des obersten festen Blocks, der keine Wand ist.</summary>
    private double? GroundAt(IBlockAccess world, double x, double z, double from)
    {
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
        for (int y = (int)System.Math.Floor(from + CushionClimb); y >= from - CushionReach - 1 && y >= 0; y--)
        {
            ushort id = world.GetBlock(bx, y, bz);
            if (id == BlockIds.Air) continue;
            if (BlockRegistry.IsLiquid(id))
            {
                if (Waters.Fill(world, bx, y, bz) is > 0 and var fill) return y + fill;
                continue; // bei Ebbe leer: Das Kissen liegt auf dem Watt
            }
            if (!Blocks(new BlockPos(bx, y, bz), id)) continue;
            return y + 1 <= from + CushionClimb ? y + 1 : null; // höher ist es eine Wand
        }
        return null;
    }

    /// <summary>Wie <see cref="Float"/>: die Höhe, aus der sich mit dem Tiefgang die Lage ergibt. Zählt auch, was gleich unter den Bug kommt.</summary>
    private double? Ride(IBlockAccess world)
    {
        Wet = 1; // das Kissen trägt überall
        double? here = CushionAt(world, Position, Yaw);
        var ahead = Position + (Forward * Speed + Right * Slide) * CushionAhead;
        if (CushionAt(world, ahead, Yaw) is { } next && next > (here ?? double.MinValue) && !Collides(world, ahead with { Y = next }, Yaw)) here = next;
        return here + Def.Draft;
    }

    /// <summary>Hängt der Rumpf an einer Stufe, die er schaffen kann, hebt ihn das Kissen darüber.</summary>
    private bool ClimbTo(IBlockAccess world, Vec3d next)
    {
        if (!Hovers || CushionAt(world, next, Yaw) is not { } top || top <= next.Y || top > next.Y + CushionClimb + CushionRise) return false;
        var up = next with { Y = top };
        if (Collides(world, up, Yaw) || Collides(world, Position with { Y = top }, Yaw)) return false;
        Position = up;
        Rise = 0;
        Speed *= ClimbKeeps;
        Slide *= ClimbKeeps;
        return true;
    }

    /// <summary>Nach einer Drehung um <paramref name="angle"/> zeigt der Bug woanders hin, die Fahrt geht zum Teil weiter wie vorher.</summary>
    private void Drift(double angle)
    {
        double sin = System.Math.Sin(angle * DriftShare), cos = System.Math.Cos(angle * DriftShare);
        (Speed, Slide) = (Speed * cos - Slide * sin, Speed * sin + Slide * cos);
    }
}
