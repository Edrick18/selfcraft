using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Hafen: was zu den Booten gehört, aber fest steht oder nachträglich an Bord kommt. Die Teile stehen in eigenen Dateien:
/// <see cref="ShorePower"/> (Ladesäule, Kennungen 0–31 der Gruppe, Kacheln 0–13), <see cref="IceFloes"/> (Eisschollen, Kennungen 32–95,
/// Kacheln 14–23), <see cref="Sounder"/> (Echolot, Kacheln 24–33), <see cref="BoatNet"/> (Schleppnetz, Kacheln 34–39).
/// </summary>
public static class Harbor
{
    public static readonly ModernKind[] Kinds = [.. ShorePower.Kinds, .. IceFloes.Kinds];

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Harbor, k);

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}
