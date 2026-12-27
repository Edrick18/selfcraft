using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Gruppe „Taschen und Rucksäcke“ (<see cref="Bags"/>): So steht eine Tasche am Boden. Sie ist ein Behälter mit ihren Plätzen, den man öffnet und samt
/// Inhalt wieder aufnimmt (GameServer.Bags.cs). Kennungen ab <see cref="BlockIds.BagsFrom"/>, je Tasche vier Richtungen.
/// </summary>
public static class BagBlocks
{
    public static readonly ModernKind[] Kinds =
    [
        .. Bags.All.Select(b => new ModernKind(b.Block, "standing_" + b.Key, b.Name)
        {
            Faced = true, Container = b.Container, Material = BlockMaterial.Plant, Hardness = 0.3f, Tile = TileOf(b), Box = n => BoxOf(b, (n & 1) == 0),
            Tune = (def, _) => def with { NeedsSupport = true, Drop = BlockIds.Air }, // was herausfällt, ist die Tasche mit ihrem Inhalt
        }),
        .. GroundPiles.Kinds, // Haufen am Boden: dieselbe Gruppe, damit keine neue nötig ist
    ];

    /// <summary>
    /// Kacheln der Gruppe: Korbgeflecht, sein Rand, Fell, Leinen, Leder, dunkles Leder, Riemen, Naht, Holz, Messing, Stahlrohr, Kunstfaser, ihr dunkles
    /// Futter, Gurtband, Schilf, Kunstfaser als Garn, grünes Tuch, Kupferblech, Schatten im Inneren, Leuchtstreifen.
    /// </summary>
    public const int TileWicker = 0, TileWickerRim = 1, TileFur = 2, TileLinen = 3, TileLeather = 4, TileLeatherDark = 5, TileStrap = 6, TileSeam = 7, TileWood = 8, TileBrass = 9,
        TileTube = 10, TileSynthetic = 11, TileSyntheticDark = 12, TileWebbing = 13, TileReed = 14, TileYarn = 15, TileCanvas = 16, TileCopper = 17, TileInside = 18, TileReflect = 19;

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Bags, k);

    internal static int TileOf(BagDef b) => b.Id switch
    {
        ItemIds.Basket => TileWicker,
        ItemIds.HidePouch => TileFur,
        ItemIds.LinenBag or ItemIds.OreBag or ItemIds.PackFrame => TileLinen,
        ItemIds.HerbBag => TileCanvas,
        ItemIds.SyntheticPack => TileSynthetic,
        ItemIds.SturdyBackpack or ItemIds.SturdyOreBag => TileLeatherDark,
        _ => TileLeather,
    };

    /// <summary>Kasten zum Anfassen, so groß wie die Form in <c>Models.BagForm</c> (Richtung nach Norden oder Süden: <paramref name="along"/>).</summary>
    private static (byte, byte, byte, byte, byte, byte) BoxOf(BagDef b, bool along)
    {
        var (wide, high, deep) = b.Id switch
        {
            ItemIds.Basket => (10, 12, 8),
            ItemIds.HidePouch => (9, 12, 7),
            ItemIds.LinenBag or ItemIds.HerbBag => (10, 12, 6),
            ItemIds.SturdyBackpack => (12, 15, 10),
            ItemIds.OreBag or ItemIds.SturdyOreBag => (10, 11, 10),
            ItemIds.Quiver => (5, 14, 5),
            ItemIds.ToolBelt => (12, 4, 12),
            ItemIds.PackFrame => (10, 15, 8),
            ItemIds.SyntheticPack => (12, 14, 8),
            _ => (10, 13, 8), // Lederrucksack
        };
        var (x, z) = along ? (wide, deep) : (deep, wide);
        return ((byte)(8 - x / 2), 0, (byte)(8 - z / 2), (byte)(8 + (x + 1) / 2), (byte)high, (byte)(8 + (z + 1) / 2));
    }
}
