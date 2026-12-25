using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Strommast (Fuß, Stange, Kopf, je in zwei Richtungen) und Isolator (an sechs Seiten), siehe <see cref="Overheads"/>; hinter dem Konstruktionsblock.</summary>
    public const ushort PowerPole = Construct + 1, Insulator = PowerPole + 6, OverheadEnd = Insulator + 6;
}

/// <summary>
/// Ein gespannter Draht zwischen zwei Enden (Mastkopf oder Isolator). Die Kennungen der beiden Blöcke stehen dabei, damit das Bild auch
/// stimmt, wenn ein Ende in einem Chunk liegt, den der Spieler nicht hat. <see cref="Of"/> ordnet die Enden: Derselbe Draht ist immer gleich.
/// </summary>
public readonly record struct Wire(BlockPos A, ushort FormA, BlockPos B, ushort FormB)
{
    public static Wire Of(BlockPos a, ushort formA, BlockPos b, ushort formB) =>
        Before(a, b) ? new Wire(a, formA, b, formB) : new Wire(b, formB, a, formA);

    private static bool Before(BlockPos a, BlockPos b) => a.X != b.X ? a.X < b.X : a.Z != b.Z ? a.Z < b.Z : a.Y < b.Y;

    public BlockPos Other(BlockPos end) => end == A ? B : A;

    public double Length => System.Math.Sqrt(Overheads.Squared(A, B));
}

/// <summary>Welt, die ihre Freileitungen kennt.</summary>
public interface IWireAccess
{
    /// <summary>Die Drähte an diesem Ende (leer, wenn dort keiner hängt).</summary>
    IReadOnlyList<Wire> WiresAt(BlockPos p);
}

/// <summary>Alle Freileitungen einer Welt, auch zwischen Chunks, die gerade nicht geladen sind. Es sind wenige; sie liegen nicht in den Chunks.</summary>
public sealed class WireMap
{
    private static readonly Wire[] None = [];
    private readonly HashSet<Wire> _all = new();
    private readonly Dictionary<BlockPos, List<Wire>> _at = new();

    public IReadOnlyCollection<Wire> All => _all;

    /// <summary>Steigt mit jeder Änderung (das Bild und der Server merken daran, dass sie neu rechnen müssen).</summary>
    public int Version { get; private set; }

    /// <summary>Alle Enden, an denen ein Draht hängt.</summary>
    public IReadOnlyCollection<BlockPos> Ends => _at.Keys;

    public IReadOnlyList<Wire> At(BlockPos p) => _at.TryGetValue(p, out var list) ? list : None;

    public Wire? Between(BlockPos a, BlockPos b)
    {
        foreach (var w in At(a))
            if (w.Other(a) == b) return w;
        return null;
    }

    public bool Add(Wire wire)
    {
        if (wire.A == wire.B || !_all.Add(wire)) return false;
        Hang(wire.A, wire);
        Hang(wire.B, wire);
        Version++;
        return true;
    }

    public bool Remove(Wire wire)
    {
        if (!_all.Remove(wire)) return false;
        Unhang(wire.A, wire);
        Unhang(wire.B, wire);
        Version++;
        return true;
    }

    public void Clear()
    {
        _all.Clear();
        _at.Clear();
        Version++;
    }

    private void Hang(BlockPos p, Wire wire)
    {
        if (!_at.TryGetValue(p, out var list)) _at[p] = list = new List<Wire>(2);
        list.Add(wire);
    }

    private void Unhang(BlockPos p, Wire wire)
    {
        if (!_at.TryGetValue(p, out var list)) return;
        list.Remove(wire);
        if (list.Count == 0) _at.Remove(p);
    }
}

/// <summary>
/// Freileitung für weite Strecken: <b>Strommasten</b> (fünf Blöcke hoch, das Kabel kommt an den Fuß) und <b>Isolatoren</b> (an Wand, Decke
/// oder Boden, der Anschluss am Haus) tragen einen Draht, den man von Ende zu Ende spannt. Er trägt mehr als jedes Kabel, kostet je Block
/// weit weniger Kupfer und verliert kaum etwas, aber nicht nichts: Eine Leitung ganz ohne Verlust ist der Moderne vorbehalten.
/// Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class Overheads
{
    /// <summary>So viele Blöcke hoch ist ein Mast.</summary>
    public const int PoleHeight = 5;

    /// <summary>Weiteste Spannweite (Blöcke) und so viele Drähte höchstens an einem Ende.</summary>
    public const int MaxSpan = 32, MaxWires = 4;

    /// <summary>Verlust je Block Draht (Anteil) und höchster Durchsatz eines Endes in Watt.</summary>
    public const double LossPerBlock = 0.0002, MaxWatts = 2000;

    /// <summary>So viel tragen Umspanner und die Leitung zwischen zweien, dann ohne Verlust (<see cref="HighLine"/>).</summary>
    public const double HighWatts = 5000;

    /// <summary>Ein Stück Freileitung reicht für so viele Blöcke.</summary>
    public const int BlocksPerPiece = 8;

    // ---------------- Kennungen ----------------

    public static bool Is(ushort id) => id >= BlockIds.PowerPole && id < BlockIds.OverheadEnd;

    public static bool IsPole(ushort id) => id >= BlockIds.PowerPole && id < BlockIds.Insulator;

    public static bool IsInsulator(ushort id) => id >= BlockIds.Insulator && id < BlockIds.OverheadEnd;

    /// <summary>0 Fuß, 1 Stange, 2 Kopf.</summary>
    public static int PolePart(ushort id) => (id - BlockIds.PowerPole) / 2;

    /// <summary>Der Querträger liegt entlang X (0) oder Z (1).</summary>
    public static int PoleAxis(ushort id) => (id - BlockIds.PowerPole) & 1;

    public static bool IsHead(ushort id) => IsPole(id) && PolePart(id) == 2;

    public static ushort Pole(int part, int axis) => (ushort)(BlockIds.PowerPole + part * 2 + (axis & 1));

    /// <summary>Kennung des Teils in dieser Höhe über dem Fuß.</summary>
    public static ushort PoleAt(int level, int axis) => Pole(level == 0 ? 0 : level == PoleHeight - 1 ? 2 : 1, axis);

    /// <summary>Seite der Befestigung je Kennung, in der Reihenfolge der Kabel: zuerst der Boden, das ist auch der Gegenstand.</summary>
    public static int InsulatorMount(ushort id) => Cables.Mounts[id - BlockIds.Insulator];

    public static ushort InsulatorOn(int mountDir) => (ushort)(BlockIds.Insulator + System.Array.IndexOf(Cables.Mounts, mountDir));

    /// <summary>Hängt an diesem Block Draht (Mastkopf oder Isolator)?</summary>
    public static bool IsEnd(ushort id) => IsHead(id) || IsInsulator(id);

    /// <summary>
    /// Das Ende zu einem angeklickten Block: der Isolator selbst, beim Mast sein Kopf, egal welchen Teil man trifft. Null: kein Mast, kein
    /// Isolator oder der Mast ist nicht ganz.
    /// </summary>
    public static BlockPos? EndOf(IBlockAccess world, BlockPos p)
    {
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        if (IsInsulator(id)) return p;
        for (int i = 0; i < PoleHeight && IsPole(id); i++)
        {
            if (IsHead(id)) return p;
            p = p.Offset(0, 1, 0);
            id = world.GetBlock(p.X, p.Y, p.Z);
        }
        return null;
    }

    // ---------------- Der Draht ----------------

    public static double Squared(BlockPos a, BlockPos b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    /// <summary>So viele Stück Freileitung kostet die Strecke.</summary>
    public static int Pieces(double length) => System.Math.Max(1, (int)System.Math.Ceiling(length / BlocksPerPiece - 1e-9));

    /// <summary>Verlust (Anteil) auf einer Strecke.</summary>
    public static double Loss(double length) => 1 - System.Math.Pow(1 - LossPerBlock, length);

    /// <summary>Die beiden Stellen (Blockmaß ab der Blockecke), an denen die Drähte dieses Endes sitzen.</summary>
    public static (Vec3d First, Vec3d Second) Knobs(ushort form)
    {
        if (IsPole(form))
        {
            const double reach = 13 / 16.0, y = 13.2 / 16.0;
            return PoleAxis(form) == 0 ? (new(0.5 - reach, y, 0.5), new(0.5 + reach, y, 0.5)) : (new(0.5, y, 0.5 - reach), new(0.5, y, 0.5 + reach));
        }
        // Isolator: zwei Glocken nebeneinander, eine gute halbe Blocktiefe vor der Fläche
        const double wide = 4 / 16.0, deep = 7.6 / 16.0;
        int mount = InsulatorMount(form);
        var n = PowerNet.Dirs[mount];
        var middle = new Vec3d(0.5 + n.X * (0.5 - deep), 0.5 + n.Y * (0.5 - deep), 0.5 + n.Z * (0.5 - deep));
        var side = PowerNet.AxisOf(mount) == 0 ? new Vec3d(0, 0, wide) : new Vec3d(wide, 0, 0);
        return (middle - side, middle + side);
    }

    /// <summary>Anfang und Ende der beiden Drähte in der Welt, so gepaart, dass sie sich nicht kreuzen.</summary>
    public static (Vec3d From, Vec3d To)[] Strands(Wire w)
    {
        var (a0, a1) = Knobs(w.FormA);
        var (b0, b1) = Knobs(w.FormB);
        Vec3d At(BlockPos p, Vec3d o) => new(p.X + o.X, p.Y + o.Y, p.Z + o.Z);
        Vec3d p0 = At(w.A, a0), p1 = At(w.A, a1), q0 = At(w.B, b0), q1 = At(w.B, b1);
        bool straight = (q0 - p0).Length + (q1 - p1).Length <= (q1 - p0).Length + (q0 - p1).Length;
        return straight ? [(p0, q0), (p1, q1)] : [(p0, q1), (p1, q0)];
    }

    /// <summary>So tief hängt der Draht in der Mitte durch (Blöcke): eine Handbreit bei kurzen, gut anderthalb Blöcke bei der weitesten Strecke.</summary>
    public static double Sag(double length) => 0.0016 * length * length;

    /// <summary>Punkt des durchhängenden Drahts (<paramref name="t"/> von 0 bis 1).</summary>
    public static Vec3d Point(Vec3d from, Vec3d to, double t)
    {
        var p = from + (to - from) * t;
        return new Vec3d(p.X, p.Y - 4 * Sag((to - from).Length) * t * (1 - t), p.Z);
    }

    /// <summary>
    /// Das Erste, was auf dem Weg des Drahts steht, null: alles frei. Laub und dünne Teile stören nicht, volle Blöcke schon. Die beiden
    /// Enden selbst zählen nicht.
    /// </summary>
    public static BlockPos? Blocked(IBlockAccess world, Wire w)
    {
        foreach (var (from, to) in Strands(w))
        {
            int steps = System.Math.Max(2, (int)System.Math.Ceiling((to - from).Length * 4));
            for (int i = 1; i < steps; i++)
            {
                var at = Point(from, to, i / (double)steps);
                var p = at.ToBlockPos();
                if (p == w.A || p == w.B) continue;
                ushort id = world.GetBlock(p.X, p.Y, p.Z);
                if (BlockRegistry.IsOpaque(id) && !Trees.IsLeaves(id) || Shapes.FilledAt(world, at)) return p;
            }
        }
        return null;
    }
}
