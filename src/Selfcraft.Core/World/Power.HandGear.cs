using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Geräte für die Hand, die auch an der Welle laufen: Obstpresse (Spindel von oben) und Butterfass (Kurbelscheibe an der Seite)
public static partial class PowerNet
{
    /// <summary>So viel Kraft brauchen Presse und Butterfass, während sie arbeiten; leer laufen sie ohne Bedarf mit.</summary>
    public const int HandGearDemand = 2;

    public static bool IsPress(ushort id) => id is >= BlockIds.FruitPress and < BlockIds.FruitPressDown + 4;

    public static bool HandGear(ushort id) => IsPress(id) || Meadow.IsChurn(id);

    /// <summary>An welcher Seite treibt eine Welle das Butterfass an (Richtung wie <see cref="Dirs"/>), oder −1?</summary>
    public static int ChurnShaft(IBlockAccess w, BlockPos pos)
    {
        ushort id = w.GetBlock(pos.X, pos.Y, pos.Z);
        foreach (int d in (int[])[0, 1, 4, 5])
        {
            var n = Step(pos, d);
            if (Links(id, d, w.GetBlock(n.X, n.Y, n.Z))) return d;
        }
        return -1;
    }
}
