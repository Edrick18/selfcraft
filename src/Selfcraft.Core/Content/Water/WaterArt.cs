using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Einfarbige Kacheln für die Körper der Wildblumen (Reihenfolge wie <see cref="WaterArt.Swatches"/>).</summary>
public enum Swatch
{
    White, Cream, SkyBlue, Blue, BlueViolet, Violet, PaleViolet, Pink, Red, Orange, Gold, Yellow, Bud, Rust, Stem, GreyLeaf, SilverLeaf, BlueLeaf, Leaf,
    Horsetail, Node, WaxWhite, WaxPink, WaxRed,
}

/// <summary>Die Kacheln des Pakets Water: je späterer Fischart vier (<see cref="FishPaint"/>), dann je Wildblume eine, dann die Farbfelder.</summary>
internal static class WaterArt
{
    private const int FishTiles = Fishes.LateCount * FishPaint.PerKind;

    public const int FirstFlower = FishTiles, FirstSwatch = FirstFlower + WildFlowers.Count;

    /// <summary>Grundfarben der <see cref="Swatch"/>.</summary>
    private static readonly (int R, int G, int B)[] Swatches =
    [
        (240, 240, 232), (232, 232, 200), (112, 172, 246), (70, 104, 216), (94, 94, 204), (142, 74, 196), (172, 142, 218), (236, 160, 186), (206, 44, 58),
        (236, 122, 36), (248, 170, 30), (246, 216, 54), (176, 150, 80), (172, 90, 78), (100, 140, 74), (128, 150, 108), (156, 178, 148), (108, 144, 126), (70, 128, 56),
        (94, 146, 72), (56, 70, 36), (228, 234, 228), (236, 184, 192), (190, 78, 74),
    ];

    public static readonly int Count = FirstSwatch + Swatches.Length;

    /// <summary>Erste Kachel des Pakets (dort die Art <see cref="Fishes.LateFrom"/>).</summary>
    public static int FirstTile => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Water);

    public static int FlowerTile(int index) => FirstTile + FirstFlower + index;

    public static int Tile(Swatch swatch) => FirstTile + FirstSwatch + (int)swatch;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index < 0 || index >= Count) return default;
        if (index < FishTiles) return FishPaint.Of((FishKind)(Fishes.LateFrom + index / FishPaint.PerKind)).Pixel(index % FishPaint.PerKind, x, y);
        if (index < FirstSwatch) return TextureAtlas.WildFlowerTexel(index - FirstFlower, x, y);
        var (r, g, b) = Swatches[index - FirstSwatch];
        // leichtes Korn, damit die Flächen nicht wie Plastik wirken
        int grain = ((x * 7 + y * 13 + x * y) % 5 - 2) * 4;
        return ((byte)System.Math.Clamp(r + grain, 0, 255), (byte)System.Math.Clamp(g + grain, 0, 255), (byte)System.Math.Clamp(b + grain, 0, 255), 255);
    }
}
