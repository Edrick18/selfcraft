using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Zimtfarn, Hirschfarn und Hirschzungenfarn (Vintage Story „fern“): wachsen je nach Klima (<see cref="Gen.TerrainGenerator.Undergrowth"/>), lassen
/// sich wie in Vintage Story mitnehmen, setzen und in Töpfe stellen.
/// </summary>
public sealed partial class JoineryPack
{
    private static IEnumerable<BlockDef> FernBlocks()
    {
        BlockDef Fern(ushort id, string key, string name, int tile) =>
            new(id, key, name, RenderKind.Plant, false, 0.05f, id, Tile(tile), Tile(tile), Tile(tile))
            {
                NeedsSupport = true, SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant,
            };
        yield return Fern(JoineryIds.CinnamonFern, "cinnamon_fern", "Zimtfarn", TileCinnamon);
        yield return Fern(JoineryIds.DeerFern, "deer_fern", "Hirschfarn", TileDeer);
        yield return Fern(JoineryIds.HartsTongue, "harts_tongue", "Hirschzungenfarn", TileHart);
    }

    private static string? FernSource(ushort id) => id switch
    {
        JoineryIds.CinnamonFern => "In kühlen, sehr feuchten Wäldern; mit seinen zimtbraunen Sporenwedeln eine Zierde für Garten und Topf",
        JoineryIds.DeerFern => "Auf dem Boden milder, sehr feuchter Wälder; flache Rosette mit Kammwedeln, für Garten und Topf",
        JoineryIds.HartsTongue => "Wo es warm und sehr feucht ist, mit ungeteilten glänzenden Blättern; für Garten und Topf",
        _ => null,
    };
}
