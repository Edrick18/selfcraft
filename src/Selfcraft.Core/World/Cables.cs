using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Eine Kabelart: Verlust je Block (Anteil) und wie viele Watt höchstens hindurchgehen.</summary>
public sealed record CableKind(string Key, string Name, double Loss, double MaxWatts)
{
    /// <summary>Erste Kennung (am Boden); zugleich der Gegenstand.</summary>
    public ushort First { get; init; }

    public int Index { get; init; }
}

/// <summary>
/// Stromkabel. Ein Kabel ist an einer Seite seines Blocks befestigt (Boden, Decke oder Wand) und braucht dort Halt; jede Seite ist eine
/// eigene Kennung. Es verbindet sich von selbst mit allem Strom ringsum: mit Nachbarn an den sechs Seiten und, um eine Außenkante herum,
/// mit einem Kabel, das am selben Block hängt (oben auf der Mauer und außen an der Wand). Vorgabe des Nutzers: Kabel haben Verlust,
/// bessere haben weniger Verlust und mehr Durchsatz. Ohne Verlust leitet nur das Supraleiterkabel der Moderne (Paket Steel). Zahlen vorläufig.
/// </summary>
public static class Cables
{
    public static readonly CableKind[] Kinds = Number(
    [
        new("copper_cable", "Kupferkabel", 0.01, 120),
        new("insulated_cable", "Isoliertes Kabel", 0.004, 300),
        new("heavy_cable", "Starkstromkabel", 0.001, 1000),
        new("superconductor_cable", "Supraleiterkabel", 0, FittingMaxWatts),
    ]);

    /// <summary>So viele Kabelarten liegen im Bereich der Elektrik; das Supraleiterkabel hat seine Kennungen im Paket Steel.</summary>
    public const int Early = 3;

    private static CableKind[] Number(CableKind[] kinds)
    {
        for (int i = 0; i < kinds.Length; i++)
            kinds[i] = kinds[i] with { First = i < Early ? (ushort)(BlockIds.CableFrom + i * 6) : Content.SteelIds.Cable, Index = i };
        return kinds;
    }

    /// <summary>Durchführung und Schalter lassen durch, was das beste Kabel trägt, und verlieren nichts.</summary>
    public const double FittingMaxWatts = 1800;

    /// <summary>Seite der Befestigung je Kennung (Richtungen wie <see cref="PowerNet.Dirs"/>): zuerst der Boden, das ist auch der Gegenstand.</summary>
    internal static readonly int[] Mounts = [3, 2, 0, 1, 4, 5];

    public static bool Is(ushort id) => id >= BlockIds.CableFrom && id < BlockIds.CableDuct || Content.SteelIds.IsCable(id);

    public static CableKind Of(ushort id) => Kinds[Content.SteelIds.IsCable(id) ? Early : (id - BlockIds.CableFrom) / 6];

    public static ushort ItemOf(ushort id) => Of(id).First;

    /// <summary>Zu dieser Seite hin ist das Kabel befestigt.</summary>
    public static int MountDir(ushort id) => Mounts[(id - (Content.SteelIds.IsCable(id) ? Content.SteelIds.Cable : BlockIds.CableFrom)) % 6];

    public static ushort Make(CableKind kind, int mountDir) => (ushort)(kind.First + System.Array.IndexOf(Mounts, mountDir));

    /// <summary>Verlust (Anteil) in diesem leitenden Block.</summary>
    public static double Loss(ushort id) => Is(id) ? Of(id).Loss : Constructs.IsInWall(id) ? Constructs.InWallKind(id).Loss : Estate.IsRail(id) ? Estate.RailLoss : 0;

    /// <summary>So viele Watt gehen höchstens durch diesen leitenden Block.</summary>
    public static double MaxWatts(ushort id) => Is(id) ? Of(id).MaxWatts : Constructs.IsInWall(id) ? Constructs.InWallKind(id).MaxWatts
        : Overheads.Is(id) ? Overheads.MaxWatts : Electrics.PartOf(id) == ElectricPart.Transformer ? Overheads.HighWatts : Estate.IsRail(id) ? Estate.RailMaxWatts : FittingMaxWatts;

    // ---------------- Halt ----------------

    /// <summary>
    /// Trägt der Block an dieser Stelle ein Kabel oder eine Lampe? Alles Feste, auch Maschinen und Akkus, aber keine Türen, keine
    /// Rüstungsständer und an der Seite kein Zaun; Treppen und Halbblöcke nur an einer ganzen Seite. <paramref name="dir"/>: Richtung vom
    /// Kabel zum Block, falls bekannt.
    /// </summary>
    public static bool Carries(IBlockAccess world, BlockPos p, bool side, int dir = -1) => Lamps.Solid(world, p, side, dir);

    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id) => Carries(world, PowerNet.Step(pos, MountDir(id)), PowerNet.AxisOf(MountDir(id)) != 1, MountDir(id));

    /// <summary>
    /// Kennung beim Setzen: an die angeklickte Seite <paramref name="face"/> (die Seite des Nachbarn, auf die geklickt wurde), sonst auf
    /// den Boden, an eine Wand (zuerst in Blickrichtung) oder an die Decke. Null: hier hält nichts.
    /// </summary>
    public static ushort? Place(IBlockAccess world, BlockPos pos, ushort item, int look, int face)
    {
        var kind = Of(item);
        ushort? Try(int dir) => Carries(world, PowerNet.Step(pos, dir), PowerNet.AxisOf(dir) != 1, dir) ? Make(kind, dir) : null;
        if (face is >= 0 and < 6 && Try(PowerNet.Opposite(face)) is { } clicked) return clicked;
        if (Try(3) is { } floor) return floor;
        foreach (int turn in (int[])[0, 1, 3, 2])
            if (Try(PowerNet.FacingDir(look + turn)) is { } wall) return wall;
        return Try(2);
    }

    // ---------------- Verbindungen ----------------

    /// <summary>
    /// Sind die Blöcke über die Seite <paramref name="dir"/> verbunden (Bild und Netz)? Der offene Schalter gehört dazu: Das Kabel führt
    /// zu ihm hin, er leitet nur nicht weiter.
    /// </summary>
    public static bool Touches(ushort from, int dir, ushort to) => Electrics.HasSocket(from, dir) && Electrics.HasSocket(to, PowerNet.Opposite(dir));

    /// <summary>
    /// Verbindung um eine Außenkante: Beide hängen am selben Block, <paramref name="from"/> an seiner einen, der andere an der angrenzenden
    /// Fläche. <paramref name="dir"/> läuft von <paramref name="from"/> über die Kante; der andere steht dann eins weiter und eins in
    /// Richtung der Befestigung. Die Stelle über der Kante muss frei sein.
    /// </summary>
    public static bool TouchesAround(ushort from, int dir, ushort edge, ushort to)
    {
        int mount = Electrics.MountDir(from);
        return mount >= 0 && PowerNet.AxisOf(mount) != PowerNet.AxisOf(dir) && (Is(from) || Is(to)) && !BlockRegistry.IsOpaque(edge)
               && !Constructs.IsInWall(edge) && edge != BlockIds.Construct && Electrics.MountDir(to) == PowerNet.Opposite(dir);
    }

    /// <summary>Stelle des Partners um die Außenkante (siehe <see cref="TouchesAround"/>).</summary>
    public static BlockPos Around(BlockPos p, int mount, int dir) => PowerNet.Step(PowerNet.Step(p, dir), mount);
}
