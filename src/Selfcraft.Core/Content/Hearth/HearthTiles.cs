using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Hearth (gemalt in TextureAtlas.Hearth.cs): nur die Muster des Parketts, grau. Der Kachelofen borgt sich die Keramik, das Mosaik braucht keine.</summary>
public static class HearthTiles
{
    public static readonly int Count = Parquet.TileCount;

    public static int Tile(int k) => BlockRegistry.TileHearth0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileHearth0 && tile < BlockRegistry.TileHearth0 + Count;

    /// <summary>Dieser Grauwert lässt die Farbe des Holzes, wie sie ist; darüber wird sie heller, darunter dunkler.</summary>
    public const int Neutral = 168;
}
