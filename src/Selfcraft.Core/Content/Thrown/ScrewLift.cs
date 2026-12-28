using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Thrown;

/// <summary>
/// Archimedische Schraube wie in Vintage Story (archimedesscrew): fördert Gegenstände mit Drehkraft nach oben. Sie nimmt aus dem Behälter darunter (oder
/// was dort liegt) und gibt nach oben ab; die mit Anschluss gibt, wenn oben nichts hingeht, zur Seite ab und nimmt auch von dort an. Ein Feld, ein Stück
/// je <see cref="Items.Mechanics.TransferSeconds"/> Sekunden bei voller Drehzahl. Die Welle geht senkrecht hindurch.
/// </summary>
public static class ScrewLift
{
    /// <summary>Kennungen: gerade, dann die mit Anschluss in den vier Richtungen (0 = Norden).</summary>
    public const ushort Straight = (ushort)(BlockIds.ContentFrom + (int)ContentId.Thrown * ContentPacks.BlocksPerPack);

    public const ushort Ported = Straight + 1;

    private const ushort End = Ported + 4;

    /// <summary>So viel Drehmoment zieht eine Schraube, wie ein Greifer (vorläufig, Claude).</summary>
    public const int Demand = 2;

    public static bool Is(ushort id) => id >= Straight && id < End;

    public static bool IsPorted(ushort id) => id >= Ported && id < End;

    /// <summary>Wohin der Anschluss zeigt.</summary>
    public static int Facing(ushort id) => IsPorted(id) ? id - Ported : 0;

    /// <summary>Der Gegenstand dazu.</summary>
    public static ushort ItemOf(ushort id) => IsPorted(id) ? Ported : id;

    /// <summary>Die Nachbarzelle am Anschluss.</summary>
    public static BlockPos PortCell(ushort id, BlockPos screw)
    {
        var (dx, dz) = Facings.Dir(Facing(id));
        return screw.Offset(dx, 0, dz);
    }

    /// <summary>Nimmt die Schraube von dort an? Von unten, mit Anschluss auch von dessen Seite.</summary>
    public static bool Takes(ushort id, BlockPos screw, BlockPos from) =>
        from == screw.Offset(0, -1, 0) || IsPorted(id) && from == PortCell(id, screw);
}
