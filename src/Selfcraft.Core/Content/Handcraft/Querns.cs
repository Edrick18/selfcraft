using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Handmühlen aus den Gesteinen, die Vintage Story dafür kennt (quern): die alte (<see cref="BlockIds.Millstone"/>) ist aus Granit, dazu kommen Basalt, Andesit und
/// Peridotit. Alle mahlen gleich, nur der Stein sieht anders aus.
/// </summary>
public static class Querns
{
    private static readonly (string Key, string Of, ushort Rock)[] Kinds =
        [("basalt", "Basalt", BlockIds.Basalt), ("andesite", "Andesit", Rocks.Andesite), ("peridotite", "Peridotit", OreIds.Peridotite)];

    public static readonly int Count = Kinds.Length;

    public static bool Is(ushort id) => id == BlockIds.Millstone || IsNew(id);

    public static bool IsNew(ushort id) => id >= HandIds.Quern && id < HandIds.Quern + Count;

    public static ushort Block(int kind) => (ushort)(HandIds.Quern + kind);

    public static ushort RockOf(int kind) => Kinds[kind].Rock;

    /// <summary>Bodenstein und Läufer in den Farben des Gesteins; die Kacheln der alten Mühle bleiben die ihren.</summary>
    public static int Tile(ushort id, int tile) => !IsNew(id) ? tile
        : tile == BlockRegistry.TileQuernStone || tile == BlockRegistry.TileProcStoneEdge ? HandcraftPack.Tile(HandcraftPack.TileQuern + (id - HandIds.Quern) * 2)
        : tile == BlockRegistry.TileProcRunnerTop ? HandcraftPack.Tile(HandcraftPack.TileQuern + (id - HandIds.Quern) * 2 + 1) : tile;

    public static IEnumerable<BlockDef> Blocks() => Enumerable.Range(0, Count).Select(k =>
        new BlockDef(Block(k), $"millstone_{Kinds[k].Key}", $"Handmühle aus {Kinds[k].Of}", RenderKind.Model, true, 2f, Block(k), HandcraftPack.Tile(HandcraftPack.TileQuern + k * 2),
            HandcraftPack.Tile(HandcraftPack.TileQuern + k * 2), HandcraftPack.Tile(HandcraftPack.TileQuern + k * 2))
        {
            Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 13, 15),
        });
}
