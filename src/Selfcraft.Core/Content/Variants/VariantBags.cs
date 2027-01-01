using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Content;

/// <summary>Wie die vier späteren Taschen am Boden stehen (<see cref="Items.Bags.More"/>): ihre Kachel und der Kasten, so groß wie die Form in <c>Models.BagForm</c>.</summary>
public static class VariantBags
{
    public static int TileOf(ushort bag) => bag switch { VariantIds.PackBasket => T.Willow, VariantIds.CourierBag => T.CourierHide, VariantIds.TravelBag => T.Duffel, _ => T.ToolCanvas };

    internal static (byte, byte, byte, byte, byte, byte) BoxOf(ushort bag, bool along)
    {
        var (wide, high, deep) = bag switch { VariantIds.PackBasket => (12, 15, 10), VariantIds.CourierBag => (12, 13, 6), VariantIds.TravelBag => (16, 13, 8), _ => (14, 11, 8) };
        var (x, z) = along ? (wide, deep) : (deep, wide);
        return ((byte)(8 - x / 2), 0, (byte)(8 - z / 2), (byte)(8 + x / 2), (byte)high, (byte)(8 + z / 2));
    }
}
