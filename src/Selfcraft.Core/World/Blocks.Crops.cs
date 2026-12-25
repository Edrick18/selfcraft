using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockRegistry
{
    /// <summary>
    /// Vintage-Treue 8, Teil 3 (482–551): Reis, Maniok, Ananas, Kürbis, Fenchel und Süßholz mit der Stufenzahl aus dem
    /// Vintage-Story-Wiki (10, 9, 16, 8, 9, 9). Der Kürbis wächst wie in Vintage Story als Mutterpflanze auf dem Acker, die Ranken
    /// treibt; an blühenden Ranken wachsen Kürbisse in vier Größen am Boden (Spieldaten: pumpkin/motherplant, vine, fruit).
    /// </summary>
    private static IEnumerable<BlockDef> CropBlocks()
    {
        foreach (var d in CropStages(BlockIds.Rice0, "rice", "Reis", TileRice0, ItemIds.RiceSeeds, 10)) yield return d;
        foreach (var d in CropStages(BlockIds.Cassava0, "cassava", "Maniok", TileCassava0, ItemIds.CassavaSeeds, 9)) yield return d;
        foreach (var d in CropStages(BlockIds.Pineapple0, "pineapple", "Ananas", TilePineapple0, ItemIds.PineappleSeeds, 16)) yield return d;
        foreach (var d in CropStages(BlockIds.Pumpkin0, "pumpkin", "Kürbispflanze", TilePumpkin0, ItemIds.PumpkinSeeds, 8)) yield return d;
        foreach (var d in CropStages(BlockIds.Fennel0, "fennel", "Fenchel", TileFennel0, ItemIds.FennelSeeds, 9)) yield return d;
        foreach (var d in CropStages(BlockIds.Licorice0, "licorice", "Süßholz", TileLicorice0, ItemIds.LicoriceSeeds, 9)) yield return d;

        string[] vines = ["Junge Kürbisranke", "Kürbisranke", "Kürbisranke", "Blühende Kürbisranke", "Verwelkte Kürbisranke"];
        for (int i = 0; i < vines.Length; i++)
        {
            int tile = TilePumpkinVine0 + i;
            yield return new BlockDef((ushort)(BlockIds.PumpkinVine0 + i), $"pumpkin_vine_{i}", vines[i], RenderKind.Plant, false, 0.05f,
                BlockIds.Air, tile, tile, tile) { NeedsSupport = true, Material = BlockMaterial.Plant, ItemTile = tile };
        }
        // Kürbis am Boden: Maße der Kästen aus pumpkin/fruit.json (Pixel); nur der ausgewachsene gibt einen Kürbis
        (byte, byte, byte, byte, byte, byte)[] boxes = [(6, 0, 6, 10, 3, 10), (5, 0, 5, 11, 6, 11), (4, 0, 4, 12, 9, 12), (2, 0, 2, 14, 12, 14)];
        for (int i = 0; i < boxes.Length; i++)
            yield return new BlockDef((ushort)(BlockIds.PumpkinFruit0 + i), $"pumpkin_fruit_{i}", i == 3 ? "Kürbis" : "Junger Kürbis",
                RenderKind.Model, false, 0.5f, i == 3 ? ItemIds.Pumpkin : BlockIds.Air, TilePumpkinTop, TilePumpkinSide, TilePumpkinSide)
                { NeedsSupport = true, Material = BlockMaterial.Plant, Box = boxes[i], ItemTile = TilePumpkinItem };
    }
}
