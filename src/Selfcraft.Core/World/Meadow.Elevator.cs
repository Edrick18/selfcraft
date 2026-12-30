using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Aufzug (Vintage Story: elevatorrail, elevatorcontrol, elevator): Schienen an der Wand, eine Plattform zwei mal zwei, Rufschalter an den Haltepunkten
public static partial class BlockIds
{
    /// <summary>Je vier Richtungen (Facings: wo die Wand ist, bei der Winde die Welle).</summary>
    public const ushort ElevatorRail = MeadowFrom + 300, ElevatorSwitch = ElevatorRail + 4, ElevatorWinch = ElevatorRail + 8;
}

public static partial class Meadow
{
    public static bool IsElevatorRail(ushort id) => id is >= BlockIds.ElevatorRail and < BlockIds.ElevatorRail + 4;

    public static bool IsElevatorSwitch(ushort id) => id is >= BlockIds.ElevatorSwitch and < BlockIds.ElevatorSwitch + 4;

    public static bool IsElevatorWinch(ushort id) => id is >= BlockIds.ElevatorWinch and < BlockIds.ElevatorWinch + 4;

    /// <summary>Hängt an der Wand und braucht sie als Halt.</summary>
    public static bool OnElevatorWall(ushort id) => id is >= BlockIds.ElevatorRail and < BlockIds.ElevatorWinch;

    public static bool IsElevatorPart(ushort id) => id is >= BlockIds.ElevatorRail and < BlockIds.ElevatorWinch + 4;

    /// <summary>Wohin ein Teil des Aufzugs zeigt.</summary>
    public static int ElevatorFacing(ushort id) => id - BlockIds.ElevatorRail & 3;

    /// <summary>Der Gegenstand zu einem Teil in beliebiger Richtung.</summary>
    public static ushort ElevatorItem(ushort id) => (ushort)(id - ElevatorFacing(id));

    /// <summary>So viele Teile einer Größe (vier Richtungen) aus einem Kasten für die Nordwand.</summary>
    private static (byte, byte, byte, byte, byte, byte) AtWall(int facing, byte x0, byte y0, byte x1, byte y1, byte deep) => facing switch
    {
        0 => (x0, y0, 0, x1, y1, deep),
        1 => ((byte)(16 - deep), y0, x0, 16, y1, x1),
        2 => ((byte)(16 - x1), y0, (byte)(16 - deep), (byte)(16 - x0), y1, 16),
        _ => (0, y0, (byte)(16 - x1), deep, y1, (byte)(16 - x0)),
    };

    private static IEnumerable<BlockDef> ElevatorDefs()
    {
        const int wood = BlockRegistry.TileBarrelSide, end = BlockRegistry.TileBarrelTop;
        for (int f = 0; f < 4; f++)
            yield return new((ushort)(BlockIds.ElevatorRail + f), "elevator_rail_" + f, "Aufzugsschiene", RenderKind.Model, false, 0.8f, BlockIds.ElevatorRail, wood, wood, wood)
                { Material = BlockMaterial.Wood, Box = AtWall(f, 5, 0, 11, 16, 3) };
        for (int f = 0; f < 4; f++)
            yield return new((ushort)(BlockIds.ElevatorSwitch + f), "elevator_switch_" + f, "Rufschalter", RenderKind.Model, false, 0.5f, BlockIds.ElevatorSwitch, wood, wood, wood)
                { Interactable = true, Material = BlockMaterial.Wood, Box = AtWall(f, 5, 4, 11, 12, 4) };
        for (int f = 0; f < 4; f++)
            yield return new((ushort)(BlockIds.ElevatorWinch + f), "elevator_winch_" + f, "Aufzugswinde", RenderKind.Model, false, 1.5f, BlockIds.ElevatorWinch, wood, end, wood)
                { Solid = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 16, 16) };
    }
}

/// <summary>
/// Wo die Plattform an ihrer Schiene sitzt: Säule der Schiene, Richtung der Wand dahinter, und auf welcher Seite der Schiene (von vorn gesehen −1 oder 1) die zweite
/// Hälfte liegt. Zwei Felder breit, zwei tief.
/// </summary>
public readonly record struct ElevatorDeck(int X, int Z, int Facing, int Side)
{
    private (int X, int Z) Wall => Facings.Dir(Facing);

    private (int X, int Z) Along => Facings.Dir(Facing + 1) is var (x, z) ? (x * Side, z * Side) : default;

    /// <summary>Die kleinere Ecke; die Plattform reicht von dort zwei Blöcke weit.</summary>
    public int X0 => X + System.Math.Min(0, Along.X - Wall.X);

    public int Z0 => Z + System.Math.Min(0, Along.Z - Wall.Z);

    public Vec3d Center(double y) => new(X0 + 1, y, Z0 + 1);

    /// <summary>Steht diese Stelle über der Plattform, höchstens um <paramref name="margin"/> daneben?</summary>
    public bool Over(double x, double z, double margin = 0) => System.Math.Abs(x - X0 - 1) <= 1 + margin && System.Math.Abs(z - Z0 - 1) <= 1 + margin;

    /// <summary>Die Mitte des Hebelpfostens: vor der Schiene.</summary>
    public (double X, double Z) Post => (X + 0.5 + Wall.X * 0.19, Z + 0.5 + Wall.Z * 0.19);
}

/// <summary>Was ein Klick an der Plattform trifft.</summary>
public enum ElevatorPart : byte { Deck, Up, Down }

/// <summary>
/// Regeln des Aufzugs, für Server und Spiel gleich. Vintage Story kennt Schienen, Schalter und Plattform, aber weder Rezept noch Antrieb: Von Hand gekurbelt geht es
/// langsam, mit einer Winde an der Welle schnell. Alle Höhen meinen die Unterkante der Plattform.
/// </summary>
public static class Elevators
{
    /// <summary>So dick ist die Plattform; am Boden steigt man ohne Sprung darauf.</summary>
    public const double Thick = 3.0 / 16;

    /// <summary>Blöcke je Sekunde: von Hand gekurbelt, mit voller Kraft an der Winde.</summary>
    public const double HandSpeed = 0.6, FullSpeed = 2.5;

    /// <summary>Hinter einem großen Zahnrad läuft auch die Winde schneller, bis zu diesem Faktor.</summary>
    public const double MostRate = 1.4;

    public const double Accel = 1.6;

    /// <summary>So weit (Blöcke) darf ein Rufschalter von der Plattform weg sein.</summary>
    public const int SwitchReach = 3;

    /// <summary>Höchste Schiene.</summary>
    public const int MostRails = 96;

    /// <summary>So viel Platz braucht, wer auf der Plattform steht (ganze Blöcke über ihrem Feld).</summary>
    private const int HeadRoom = 2;

    /// <summary>So viele Blöcke weit trägt eine Wand die Schiene über und unter sich mit.</summary>
    private const int Spans = 4;

    /// <summary>Widerstand der Winde, wie ein Hammerwerk.</summary>
    public const int Demand = 5;

    public static double SpeedAt(double rate) => rate <= 0 ? HandSpeed : HandSpeed + (FullSpeed - HandSpeed) * System.Math.Min(rate, MostRate);

    /// <summary>
    /// Ein Stück Fahrt auf <paramref name="target"/> zu: weich anfahren, weich bremsen, genau dort stehen. Server und Spiel rechnen damit dieselbe Bahn. Falsch, wenn sie steht.
    /// </summary>
    public static bool Step(ref double y, ref double v, double target, double speed, double dt)
    {
        double way = target - y;
        if (System.Math.Abs(way) < 0.002 && System.Math.Abs(v) < 0.2)
        {
            bool settled = y == target && v == 0;
            (y, v) = (target, 0);
            return !settled;
        }
        double want = System.Math.Sign(way) * System.Math.Min(speed, System.Math.Sqrt(2 * Accel * System.Math.Abs(way)));
        bool brakes = System.Math.Abs(want) < System.Math.Abs(v) || want * v < 0;
        double most = Accel * (brakes ? 4 : 1) * dt;
        v += System.Math.Clamp(want - v, -most, most);
        double next = y + v * dt;
        if ((target - next) * way <= 0 && System.Math.Abs(v) < speed + 0.01) (y, v) = (target, 0);
        else y = next;
        return true;
    }

    private static bool Rail(IBlockAccess w, in ElevatorDeck d, int y) => w.GetBlock(d.X, y, d.Z) is var id && Meadow.IsElevatorRail(id) && Meadow.ElevatorFacing(id) == (d.Facing & 3);

    /// <summary>Geht die Plattform durch dieses Feld? Dünnes wie Fackeln und Schalter stört nicht.</summary>
    private static bool Open(ushort id) => !BlockRegistry.IsSolid(id) && !Bulk.Has(id);

    /// <summary>Sind alle vier Felder in dieser Höhe frei?</summary>
    public static bool Open(IBlockAccess w, in ElevatorDeck d, int y)
    {
        int x0 = d.X0, z0 = d.Z0;
        return Open(w.GetBlock(x0, y, z0)) && Open(w.GetBlock(x0 + 1, y, z0)) && Open(w.GetBlock(x0, y, z0 + 1)) && Open(w.GetBlock(x0 + 1, y, z0 + 1));
    }

    /// <summary>Unterste und oberste Schiene der Säule, an der die Plattform in der Höhe <paramref name="y"/> sitzt; null, wo keine ist.</summary>
    public static (int Low, int High)? Rails(IBlockAccess w, in ElevatorDeck d, double y)
    {
        int at = (int)System.Math.Floor(y + 1e-6);
        if (!Rail(w, d, at)) return null;
        int low = at, high = at;
        while (at - low < MostRails && Rail(w, d, low - 1)) low--;
        while (high - at < MostRails && Rail(w, d, high + 1)) high++;
        return (low, high);
    }

    /// <summary>Wie tief und wie hoch die Plattform von hier aus frei fahren kann, mit Platz für die Köpfe darauf. Null, wenn die Schiene fehlt.</summary>
    public static (double Low, double High)? Range(IBlockAccess w, in ElevatorDeck d, double y)
    {
        if (Rails(w, d, y) is not { } rails) return null;
        int at = (int)System.Math.Floor(y + 1e-6);
        if (!Open(w, d, at)) return (y, y);
        int low = at;
        while (low > rails.Low && Open(w, d, low - 1)) low--;
        double high = y;
        if (Open(w, d, at + 1))
            for (int k = at; Open(w, d, k + HeadRoom); k++)
            {
                high = System.Math.Max(high, k + 1 - Thick);
                if (k == rails.High) break;
                high = System.Math.Max(high, k + 1);
            }
        return (low, high);
    }

    /// <summary>Der Fußboden, über dem ein Rufschalter hängt: die Oberseite des nächsten festen Blocks darunter.</summary>
    public static int FloorUnder(IBlockAccess w, int x, int y, int z)
    {
        for (int d = 1; d <= 3; d++)
            if (BlockRegistry.IsSolid(w.GetBlock(x, y - d, z))) return y - d + 1;
        return y - 1;
    }

    /// <summary>Alle Haltepunkte, von unten nach oben: bündig mit dem Boden unter jedem Rufschalter, dazu die Enden der Schiene, wo kein Schalter in der Nähe ist.</summary>
    public static List<double> Stops(IBlockAccess w, in ElevatorDeck d, double y)
    {
        var stops = new List<double>();
        if (Rails(w, d, y) is not { } rails) return stops;
        double top = rails.High + 1 - Thick;
        for (int sy = rails.Low; sy <= rails.High + 3; sy++)
        for (int x = d.X0 - SwitchReach; x < d.X0 + 2 + SwitchReach; x++)
        for (int z = d.Z0 - SwitchReach; z < d.Z0 + 2 + SwitchReach; z++)
            if (Meadow.IsElevatorSwitch(w.GetBlock(x, sy, z)) && StopAt(w, rails, x, sy, z) is { } stop && !stops.Any(s => System.Math.Abs(s - stop) < 0.3)) stops.Add(stop);
        foreach (double end in (double[])[rails.Low, top])
            if (!stops.Any(s => System.Math.Abs(s - end) < 2.5)) stops.Add(end);
        stops.Sort();
        return stops;
    }

    private static double? StopAt(IBlockAccess w, (int Low, int High) rails, int x, int y, int z)
    {
        double at = System.Math.Max(rails.Low, FloorUnder(w, x, y, z) - Thick);
        return at > rails.High + 1 - Thick + 0.01 ? null : at;
    }

    /// <summary>Wohin die Plattform fährt, wenn dieser Schalter sie ruft; null, wenn er nicht zu ihr gehört.</summary>
    public static double? CalledTo(IBlockAccess w, in ElevatorDeck d, double y, BlockPos at) =>
        at.X < d.X0 - SwitchReach || at.X >= d.X0 + 2 + SwitchReach || at.Z < d.Z0 - SwitchReach || at.Z >= d.Z0 + 2 + SwitchReach || Rails(w, d, y) is not { } rails
            || at.Y < rails.Low || at.Y > rails.High + 3 ? null : StopAt(w, rails, at.X, at.Y, at.Z);

    /// <summary>Hält eine Schiene oder ein Schalter hier an der Wand bei <paramref name="facing"/>? Eine Schiene tragen auch die über und unter ihr, wenn eine davon in der Nähe eine Wand hat.</summary>
    public static bool Holds(IBlockAccess w, BlockPos pos, ushort item, int facing)
    {
        if (Backed(w, pos, facing)) return true;
        if (!Meadow.IsElevatorRail(item)) return false;
        foreach (int way in (int[])[-1, 1])
            for (int k = 1; k <= Spans; k++)
            {
                var n = pos.Offset(0, way * k, 0);
                if (w.GetBlock(n.X, n.Y, n.Z) != BlockIds.ElevatorRail + (facing & 3)) break;
                if (Backed(w, n, facing)) return true;
            }
        return false;
    }

    private static bool Backed(IBlockAccess w, BlockPos pos, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        ushort wall = w.GetBlock(pos.X + dx, pos.Y, pos.Z + dz);
        return BlockRegistry.IsOpaque(wall) || Shapes.FaceFull(wall, PowerNet.Opposite(PowerNet.FacingDir(facing)));
    }

    /// <summary>Wo der Blick die Plattform oder ihre Hebel trifft: Teil und Entfernung.</summary>
    public static (ElevatorPart Part, double Distance)? Aim(in ElevatorDeck d, double y, Vec3d eye, Vec3d look, double reach)
    {
        var (px, pz) = d.Post;
        double top = y + Thick;
        const double r = 0.2;
        double? up = Ray(eye, look, new(px - r, top + 0.98, pz - r), new(px + r, top + 1.4, pz + r));
        double? down = Ray(eye, look, new(px - r, top + 0.4, pz - r), new(px + r, top + 0.98, pz + r));
        double? deck = Ray(eye, look, new(d.X0, y, d.Z0), new(d.X0 + 2, top, d.Z0 + 2));
        double best = System.Math.Min(up ?? double.MaxValue, System.Math.Min(down ?? double.MaxValue, deck ?? double.MaxValue));
        return best > reach ? null : (best == up ? ElevatorPart.Up : best == down ? ElevatorPart.Down : ElevatorPart.Deck, best);
    }

    private static double? Ray(Vec3d from, Vec3d dir, Vec3d min, Vec3d max)
    {
        double near = 0, far = double.MaxValue;
        foreach (var (p, d, a, b) in new[] { (from.X, dir.X, min.X, max.X), (from.Y, dir.Y, min.Y, max.Y), (from.Z, dir.Z, min.Z, max.Z) })
        {
            if (System.Math.Abs(d) < 1e-9)
            {
                if (p < a || p > b) return null;
                continue;
            }
            double t0 = (a - p) / d, t1 = (b - p) / d;
            near = System.Math.Max(near, System.Math.Min(t0, t1));
            far = System.Math.Min(far, System.Math.Max(t0, t1));
        }
        return near <= far ? near : null;
    }
}
