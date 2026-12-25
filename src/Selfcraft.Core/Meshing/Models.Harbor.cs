using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Gruppe „Hafen“ (<see cref="Harbor"/>), verteilt auf die Dateien der einzelnen Teile.</summary>
public static partial class Models
{
    /// <summary>Kacheln der Gruppe, die selbst leuchten (für <see cref="TileGlows"/>).</summary>
    private static bool HarborGlows(int tile) =>
        ShoreGlows(tile);

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? HarborBlock(ushort id) =>
        ShorePower.Is(id) ? ShorePostBlock(id) :
        IceFloes.Is(id) ? IceFloe(id, 1) :
        null;

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? HarborItem(ushort id) =>
        id == BlockIds.ShorePost ? ShorePostSmall :
        id == ItemIds.Sounder ? SounderItem() :
        null;
}
