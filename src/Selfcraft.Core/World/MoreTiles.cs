using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Die übrigen Fliesen (Vintage Story: claytile, tile-stone): sechs Farben aus dem Bienenkorbofen und Fliesen aus Travertin, je mit ihrem Block. Halbblöcke
/// gibt es von allen dreizehn Sorten (<see cref="Shapes"/>), Treppen wie dort keine. Die ersten sechs Sorten stehen in <see cref="GlazeIds"/>.
/// </summary>
public static class MoreTiles
{
    public const ushort Black = ItemIds.MoreFrom, Brown = Black + 1, Cream = Black + 2, Gray = Black + 3, Orange = Black + 4, Tan = Black + 5, Travertine = Black + 6;

    private const ushort Block0 = BlockIds.MoreFrom + 300;

    public const int Count = 7, TravertineAt = 6;

    /// <summary>So viele Travertinfliesen sägt man aus einem Block; fünf Fliesen und ein Mörtel geben vier Halbblöcke.</summary>
    public const int PerRock = 4, SlabsMade = 4, TilesPerSlabs = 5;

    private static readonly (string Key, string Item, string Block, string Of)[] Names =
    [
        ("black", "Schwarze Fliese", "Schwarze Fliesen", "schwarzen Fliesen"), ("brown", "Braune Fliese", "Braune Fliesen", "braunen Fliesen"),
        ("cream", "Cremefarbene Fliese", "Cremefarbene Fliesen", "cremefarbenen Fliesen"), ("gray", "Graue Fliese", "Graue Fliesen", "grauen Fliesen"),
        ("bright_orange", "Orange Fliese", "Orange Fliesen", "orangen Fliesen"), ("tan", "Hellbraune Fliese", "Hellbraune Fliesen", "hellbraunen Fliesen"),
        ("travertine", "Travertinfliese", "Travertinfliesen", "Travertinfliesen"),
    ];

    /// <summary>Alle dreizehn gebrannten oder gesägten Fliesen, erst die sechs aus <see cref="GlazeIds.Tiles"/>.</summary>
    public static readonly ushort[] Items = [.. GlazeIds.Tiles, .. Enumerable.Range(0, Count).Select(Item)];

    /// <summary>Der Block zu jeder Fliese aus <see cref="Items"/>.</summary>
    public static readonly ushort[] Blocks = [.. GlazeIds.TileBlocks, .. Enumerable.Range(0, Count).Select(Block)];

    /// <summary>Wie die Sorten im Namen der Halbblöcke heißen („Halbblock aus blauen Fliesen“).</summary>
    public static string Of(int kind) => kind >= GlazeIds.TileKinds ? Names[kind - GlazeIds.TileKinds].Of
        : kind switch { 0 => "erdorangen Fliesen", 1 => "blauen Fliesen", 2 => "Feuertonfliesen", 3 => "roten Fliesen", 4 => "roten Fliesen mit Mitte", _ => "roten Fliesen mit Kreis" };

    public static ushort Item(int i) => (ushort)(Black + i);
    public static ushort Block(int i) => (ushort)(Block0 + i);

    public static bool IsItem(ushort id) => id is >= Black and <= Travertine;
    public static bool IsBlock(ushort id) => System.Array.IndexOf(Blocks, id) >= 0;

    /// <summary>Was der Bienenkorbofen bei so vielen offenen Klappen (0 bis 3) aus einer rohen Fliese macht, sonst 0.</summary>
    public static ushort BeehiveFired(ushort raw, int open) => raw switch
    {
        GlazeIds.RawTileBlue => open switch { 0 => Cream, 1 => Gray, _ => Black },
        GlazeIds.RawTileRed => open switch { 0 => Tan, 1 => Orange, 2 => GlazeIds.TileRed, _ => Brown },
        _ => 0,
    };

    // ---------------- Kacheln ----------------

    /// <summary>Je Sorte die Wand aus vier Fliesen, dahinter je Sorte die Fläche einer einzelnen.</summary>
    public const int TileCount = 2 * Count;

    public static int WallTile(int i) => MoreBlocks.Tile(MoreBlocks.TileFloor + i);
    public static int FaceTile(int i) => MoreBlocks.Tile(MoreBlocks.TileFloor + Count + i);

    /// <summary>Kachel der einzelnen gebrannten Fliese, auch der aus <see cref="GlazeIds"/>.</summary>
    public static int FaceOf(ushort item) => IsItem(item) ? FaceTile(item - Black) : DecoPack.GlazeTile(Meshing.GlazeTiles.Single + (item - GlazeIds.TileOrange));

    // ---------------- Blöcke, Gegenstände, Rezepte ----------------

    internal static IEnumerable<BlockDef> Defs() => Names.Select((n, i) =>
        new BlockDef(Block(i), "tile_block_" + n.Key, n.Block, RenderKind.Opaque, true, 2.2f, Block(i), WallTile(i), WallTile(i), WallTile(i)) { Material = BlockMaterial.Stone });

    internal static IEnumerable<ItemDef> ItemDefs() => Names.Select((n, i) =>
        new ItemDef(Item(i), i == TravertineAt ? "stone_tile_travertine" : "clay_tile_" + n.Key, n.Item, FaceTile(i)));

    /// <summary>Rezepte ab <see cref="MoreBlocks.FirstRecipe"/> + 40: 0–6 Fliesenblöcke, 10–22 Halbblöcke, 25 Travertinfliesen.</summary>
    internal static IEnumerable<Recipe> Recipes()
    {
        const int first = MoreBlocks.FirstRecipe + 40;
        const ushort mortar = ItemIds.Mortar;
        for (int i = 0; i < Count; i++)
        {
            ushort t = Item(i);
            yield return new Recipe(first + i, new ItemStack(Block(i), GlazeIds.BlocksPerTiles), [t, t, t, t, mortar, t, t, t, t]) { Shape = "###/###/###" };
        }
        for (int k = 0; k < Items.Length; k++)
        {
            ushort t = Items[k];
            yield return new Recipe(first + 10 + k, new ItemStack(Shapes.Slab(System.Array.FindIndex(Shapes.Materials, m => m.Block == Blocks[k])), SlabsMade), [t, mortar, t, t, t, t]) { Shape = "###/###" };
        }
        yield return new Recipe(first + 25, new ItemStack(Travertine, PerRock), [StoneRocks.Travertine], ToolKind.Saw) { Shape = "T/#" };
    }

    internal static IEnumerable<ProcessRecipe> Processes()
    {
        const string kiln = "Rohe Fliesen innen abstellen, unter jeden Rost Brennstoff legen, anzünden und die Ofentür schließen. ";
        foreach (ushort raw in new[] { GlazeIds.RawTileBlue, GlazeIds.RawTileRed })
            for (int open = 0; open < 4; open++)
                yield return new ProcessRecipe(ContainerKind.BeehiveKiln, raw, BeehiveFired(raw, open), Note: kiln + $"Offene Ofenklappen beim Fertigwerden: {open}.");
        yield return new ProcessRecipe(ContainerKind.BeehiveKiln, GlazeIds.RawTileFire, GlazeIds.TileFire, Note: kiln + "Wie viele Klappen offen stehen, ist gleich.");
    }

    internal static string? Source(ushort id) => id switch
    {
        Cream => "Rohe Fliesen aus blauem Ton im Bienenkorbofen brennen, alle Klappen zu",
        Gray => "Rohe Fliesen aus blauem Ton im Bienenkorbofen brennen, eine Klappe offen",
        Black => "Rohe Fliesen aus blauem Ton im Bienenkorbofen brennen, zwei oder drei Klappen offen",
        Tan => "Rohe Fliesen aus rotem Ton im Bienenkorbofen brennen, alle Klappen zu",
        Orange => "Rohe Fliesen aus rotem Ton im Bienenkorbofen brennen, eine Klappe offen",
        Brown => "Rohe Fliesen aus rotem Ton im Bienenkorbofen brennen, drei Klappen offen",
        Travertine => $"Travertin im Herstellraster mit der Säge schneiden: ein Block gibt {PerRock} Fliesen",
        >= Block0 and < Block0 + Count => $"{GlazeIds.TilesPerBlocks} gleiche Fliesen um einen Mörtel geben im Herstellraster {GlazeIds.BlocksPerTiles} Blöcke",
        _ => null,
    };
}
