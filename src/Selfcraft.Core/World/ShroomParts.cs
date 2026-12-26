namespace Selfcraft.Core.World;

/// <summary>
/// Kacheln der Pilze ab <see cref="BlockRegistry.TileShroom0"/>, gemalt in <c>TextureAtlas.Mushrooms.cs</c>: je Art ein Hut in seinen Farben, dazu Unterseiten, Stiele und kleine Teile,
/// die sich viele Arten teilen.
/// </summary>
public static class ShroomParts
{
    /// <summary>So viele Hüte, je Art einer (<see cref="Mushrooms.All"/>).</summary>
    public const int Caps = 45;
    public const int Under0 = Caps, Stalk0 = Under0 + (int)ShroomUnder.None, Bit0 = Stalk0 + (int)ShroomStalk.None, TileCount = Bit0 + (int)ShroomBit.None;

    public static int Tile(int part) => BlockRegistry.TileShroom0 + part;
    public static bool IsTile(int tile) => tile >= BlockRegistry.TileShroom0 && tile < BlockRegistry.TileShroom0 + TileCount;

    public static int Cap(Mushroom kind) => Tile(kind.Index);
    public static int Under(ShroomUnder under) => Tile(Under0 + (int)under);
    public static int Stalk(ShroomStalk stalk) => Tile(Stalk0 + (int)stalk);
    public static int Bit(ShroomBit bit) => Tile(Bit0 + (int)bit);
}
