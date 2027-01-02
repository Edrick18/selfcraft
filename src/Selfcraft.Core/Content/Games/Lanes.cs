using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Eine fertige Kegelbahn: erster Block der Bahn, Richtung des Wurfs, Länge und der Kegelstand am Ende.</summary>
public readonly record struct Lane(BlockPos Start, int Facing, int Length, BlockPos Deck)
{
    public (int X, int Z) Way => GameIds.Step(Facing);

    /// <summary>Mitte der vorderen Kante, auf der Lauffläche.</summary>
    public Vec3d Front => new(Start.X + 0.5 - Way.X * 0.5, Start.Y + Lanes.Surface, Start.Z + 0.5 - Way.Z * 0.5);

    /// <summary>Wie weit eine Stelle vor der vorderen Kante liegt (auf der Bahn größer als 0) und wie weit rechts der Mitte.</summary>
    public (double Along, double Side) Place(Vec3d at)
    {
        var d = at - Front;
        return (d.X * Way.X + d.Z * Way.Z, d.X * -Way.Z + d.Z * Way.X);
    }
}

/// <summary>Regeln der Kegelbahn: wie man sie baut, wo man steht und was ein Wurf mitbekommt.</summary>
public static class Lanes
{
    public const int Shortest = 3, Longest = 24;

    /// <summary>Höhe der Lauffläche über dem Boden des Blocks.</summary>
    public const double Surface = 0.25;

    /// <summary>So weit hinter oder auf der Bahn und neben ihrer Mitte darf der Werfer stehen.</summary>
    public const double Behind = 3, Onto = 1.2, Beside = 0.95;

    /// <summary>Langsamster und schnellster Wurf, Blöcke je Sekunde; volle Kraft nach so vielen Sekunden.</summary>
    public const double Slowest = 3.4, Fastest = 9.6, PowerSeconds = 1.4;

    /// <summary>Weiter als so schräg fliegt keine Kugel (Seite je Strecke).</summary>
    public const double Skewest = 0.2;

    /// <summary>Wo die Kugel aufsetzt, hinter der vorderen Kante.</summary>
    public const double Lay = 0.35;

    /// <summary>Die Bahn, vor deren Anfang ein Spieler steht und auf die er blickt.</summary>
    public static Lane? Before(IBlockAccess world, Vec3d feet, double yaw, out string problem)
    {
        problem = "Zum Kegeln stellt man sich vor eine Kegelbahn und blickt auf die Kegel.";
        int facing = Doors.FacingFromYaw(yaw);
        var (wx, wz) = GameIds.Step(facing);
        var cell = new Vec3d(feet.X, feet.Y + 0.1, feet.Z).ToBlockPos();
        foreach (int up in (int[])[0, -1, 1])
            for (int ahead = 0; ahead <= 3; ahead++)
                foreach (int side in (int[])[0, 1, -1])
                {
                    var at = cell.Offset(wx * ahead - wz * side, up, wz * ahead + wx * side);
                    if (!Fits(At(world, at), facing)) continue;
                    while (Fits(At(world, at.Offset(-wx, 0, -wz)), facing)) at = at.Offset(-wx, 0, -wz);
                    if (Whole(world, at, facing, out problem) is not { } lane) return null;
                    var (along, off) = lane.Place(feet);
                    if (along is >= -Behind and <= Onto && System.Math.Abs(off) <= Beside) return lane;
                    problem = "Zum Kegeln stellt man sich an den Anfang der Bahn.";
                }
        return null;
    }

    private static ushort At(IBlockAccess world, BlockPos p) => world.GetBlock(p.X, p.Y, p.Z);

    private static bool Fits(ushort id, int facing) => GameIds.IsLane(id) && (GameIds.Facing(id) & 1) == (facing & 1);

    /// <summary>Folgt der Bahn ab ihrem ersten Block bis zum Kegelstand.</summary>
    public static Lane? Whole(IBlockAccess world, BlockPos start, int facing, out string problem)
    {
        var (wx, wz) = GameIds.Step(facing);
        int length = 0;
        var at = start;
        for (; length <= Longest && Fits(At(world, at), facing); length++) at = at.Offset(wx, 0, wz);
        ushort end = At(world, at);
        problem = "";
        if (!GameIds.IsDeck(end)) problem = "Am Ende der Bahn fehlt der Kegelstand.";
        else if (length < Shortest) problem = $"Die Bahn ist zu kurz, es braucht mindestens {Shortest} Blöcke.";
        else if (length > Longest) problem = $"Die Bahn ist zu lang, mehr als {Longest} Blöcke rollt keine Kugel.";
        else if (!(GameIds.IsCatcher(At(world, at.Offset(wx, 0, wz))) && GameIds.Facing(At(world, at.Offset(wx, 0, wz))) == facing)) problem = "Hinter dem Kegelstand fehlt der Kugelfang, offen zur Bahn.";
        return problem.Length > 0 ? null : new Lane(start, facing, length, at);
    }

    /// <summary>In welche Richtung auf diesen Stand geworfen wird: dorthin, wo der Kugelfang steht.</summary>
    public static int FacingOf(IBlockAccess world, BlockPos deck)
    {
        for (int f = 0; f < 4; f++)
            if (GameIds.Step(f) is var (x, z) && At(world, deck.Offset(x, 0, z)) is var id && GameIds.IsCatcher(id) && GameIds.Facing(id) == f) return f;
        return GameIds.Facing(At(world, deck));
    }

    /// <summary>Der Kegelstand vor diesem Kugelfang.</summary>
    public static BlockPos DeckOf(BlockPos catcher, ushort id) => GameIds.Step(GameIds.Facing(id)) is var (x, z) ? catcher.Offset(-x, 0, -z) : catcher;

    /// <summary>Kraft und Blick werden zu Ort und Geschwindigkeit der Kugel; <paramref name="shake"/> ist das Zittern der Hand (etwa −1 bis 1).</summary>
    public static (double Side, double Distance, double Sideways, double Forward) Launch(Lane lane, Vec3d feet, double yaw, double power, double shake)
    {
        power = System.Math.Clamp(power, 0, 1);
        var look = Items.Hunting.Direction(yaw, 0);
        double ahead = System.Math.Max(0.2, look.X * lane.Way.X + look.Z * lane.Way.Z), right = look.X * -lane.Way.Z + look.Z * lane.Way.X;
        double skew = System.Math.Clamp(right / ahead + shake * 0.006 * (1 + 2.5 * power * power), -Skewest, Skewest), forward = Slowest + (Fastest - Slowest) * power;
        return (System.Math.Clamp(lane.Place(feet).Side, -0.22, 0.22), lane.Length + 0.5 - Lay, forward * skew, forward);
    }
}
