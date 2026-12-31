using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

// Teil „Shelf“ von Bauen und Deko: Bücher- und Schriftrollenregal, Satteldecke, Schmuck.
public sealed partial class DecoPack
{
    private const int ShelfTileCount = ShelfArt.Count;

    /// <summary>Atlasplatz der Kachel <paramref name="k"/> aus <see cref="ShelfArt"/>.</summary>
    internal static int ShelfTile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Deco) + StoneTileCount + GlazeTileCount + TrophyTileCount + k;

    private (byte R, byte G, byte B, byte A) ShelfTexel(int index, int x, int y) => ShelfArt.Texel(index, x, y);

    private IEnumerable<ItemDef> ShelfItems()
    {
        for (int k = 0; k < DecoBlankets.Count; k++)
            yield return new ItemDef(DecoBlankets.Of(k), DecoBlankets.All[k].Key, DecoBlankets.All[k].Name, ShelfTile(ShelfArt.BlanketIcon0 + k));
        for (int k = 0; k < DecoJewels.Count; k++)
            yield return new ItemDef(DecoJewels.Of(k), DecoJewels.All[k].Key, DecoJewels.All[k].Name, ShelfTile(ShelfArt.JewelIcon0 + k));
    }

    /// <summary>
    /// Armbänder (14164–14183), Amulette (14184–14191) und das Zerlegen mit dem Meißel (14192–14199). Vintage Story: Leder über dem Samen, Seil über
    /// dem Anhänger, die Schienen aus zweimal zwei Leder und Zwirn.
    /// </summary>
    private IEnumerable<Recipe> JewelRecipes()
    {
        ushort leather = ItemIds.Leather, rope = ItemIds.Rope;
        ushort Seed(TreeKind kind) => TreeSeeds.SeedOf(kind);
        (string Key, ushort[] With)[] bracelets =
        [
            ("bracelet_seed_oak", [ItemIds.OakSeed]), ("bracelet_seed_birch", [Seed(TreeKind.Birch)]), ("bracelet_seed_pine", [Seed(TreeKind.Pine)]), ("bracelet_seed_maple", [Seed(TreeKind.Maple)]),
            ("bracelet_seed_larch", [Seed(TreeKind.Larch)]), ("bracelet_seed_walnut", [Seed(TreeKind.Walnut)]), ("bracelet_seed_acacia", [Seed(TreeKind.Acacia)]),
            ("bracelet_seed_cypress", [Seed(TreeKind.BaldCypress), Seed(TreeKind.MedCypress)]), ("bracelet_seed_redwood", [Seed(TreeKind.Redwood)]), ("bracelet_seed_kapok", [Seed(TreeKind.Kapok)]),
            ("bracelet_seed_ebony", [Seed(TreeKind.Ebony)]), ("bracelet_seed_purpleheart", [Seed(TreeKind.Purpleheart)]), ("bracelet_seed_crimson", [Seed(TreeKind.CrimsonKing)]),
            ("bracelet_seed_bamboo", [TreeSeeds.SaplingOf(TreeKind.GreenBamboo), TreeSeeds.SaplingOf(TreeKind.BrownBamboo)]), ("bracelet_seed_cattail", [ItemIds.CattailRoot]),
            ("bracelet_seed_feather", [ItemIds.Feather]), ("bracelet_seed_flint", [ItemIds.Flint]),
        ];
        int n = 14164;
        foreach (var (key, with) in bracelets)
        foreach (ushort seed in with)
            yield return new Recipe(n++, new ItemStack(DecoJewels.Of(key), 1), [leather, seed]) { Shape = "#/#" };
        yield return new Recipe(n++, new ItemStack(DecoJewels.Of("leather_bracers"), 1), [leather, ItemIds.Cordage, leather]) { Shape = "###", Amounts = [2, 1, 2] };
        (string Key, ushort[] With)[] amulets =
        [
            ("amulet_acorn", [ItemIds.OakSeed]), ("amulet_pinecone", [Seed(TreeKind.Pine)]), ("amulet_larch", [Seed(TreeKind.Larch)]), ("amulet_redwood", [Seed(TreeKind.Redwood)]),
            ("amulet_walnut", [Seed(TreeKind.Walnut)]), ("amulet_cypress", [Seed(TreeKind.BaldCypress), Seed(TreeKind.MedCypress)]), ("amulet_seashell", [BlockIds.Shells]),
        ];
        foreach (var (key, with) in amulets)
        foreach (ushort seed in with)
            yield return new Recipe(n++, new ItemStack(DecoJewels.Of(key), 1), [rope, seed]) { Shape = "#/#" };
        // Vintage Story (metalbit-jewelryscrap.json): Meißel und Schmuck geben Metallstücke zurück
        (string Key, ushort Bits, int Count)[] scrap =
        [
            ("royal_collar", ItemIds.GoldNugget, 20), ("noble_necklace", ItemIds.GoldNugget, 10), ("golden_necklace", ItemIds.GoldNugget, 10),
            ("gold_coronet", ItemIds.GoldNugget, 10), ("silver_diadem", OreIds.SilverNugget, 6), ("silver_chain", OreIds.SilverNugget, 2),
            ("silver_bracelet", OreIds.SilverNugget, 2), ("copper_torc", ItemIds.CopperNugget, 10),
        ];
        foreach (var (key, bits, count) in scrap)
            yield return new Recipe(n++, new ItemStack(bits, count), [DecoJewels.Of(key)], ToolKind.Chisel) { Shape = "T#" };
    }

    /// <summary>Rezeptnummern: 14150–14153 die Bücherregale (nach Bauart), 14154 das Schriftrollenregal, 14155–14163 die Satteldecken.</summary>
    private const int ShelfRecipe0 = 14150, RackRecipe = 14154, BlanketRecipe0 = 14155;

    private static readonly (string Key, string Name)[] ShelfKinds =
    [
        ("bookshelf_plain", "Bücherregal"), ("bookshelf_divided", "Bücherregal mit Mittelwand"), ("bookshelf_double", "Bücherregal mit Boden"),
        ("bookshelf_quad", "Bücherregal mit vier Fächern"), ("scroll_rack", "Schriftrollenregal"),
    ];

    private IEnumerable<BlockDef> ShelfBlocks()
    {
        const int wood = BlockRegistry.TilePlanks;
        for (int k = 0; k < ShelfKinds.Length; k++)
        for (int f = 0; f < 4; f++)
        {
            ushort first = (ushort)(DecoShelf.BookShelf0 + k * 4), id = (ushort)(first + f);
            var box = DecoShelf.Box(id);
            yield return new BlockDef(id, ShelfKinds[k].Key + (f == 0 ? "" : "_" + f), ShelfKinds[k].Name, RenderKind.Model, true, 1.5f, first, wood, wood, wood)
                { Interactable = true, Material = BlockMaterial.Wood, Box = (box.X0, box.Y0, box.Z0, box.X1, box.Y1, box.Z1) };
        }
    }

    private IEnumerable<Recipe> ShelfRecipes()
    {
        // Vintage Story (bookshelf.json): aus Brettern, die Form im Raster bestimmt die Bauart
        ushort board = Grid.AnyBoard, nails = Grid.AnyNails;
        string[] shapes = ["###/#_#/###", "###/_#_/###", "#_#/###/#_#", "#_#/_#_/#_#"];
        for (int type = 0; type < DecoShelf.Types; type++)
        {
            int boards = shapes[type].Count(c => c == '#');
            yield return new Recipe(ShelfRecipe0 + type, new ItemStack(DecoShelf.BookShelf(type), 1), [.. Enumerable.Repeat(board, boards)]) { Shape = shapes[type] };
        }
        // Vintage Story (scrollrack.json): fünf Bretter und ein Bund Nägel
        yield return new Recipe(RackRecipe, new ItemStack(DecoShelf.ScrollRack0, 1), [board, board, nails, board, board, board]) { Shape = "#_#/##_/#_#" };

        // Satteldecken (Vintage Story blanket.json): Tuch und Zwirn, die verzierten mit Nähzeug; die Schneiderklasse fällt weg, seit es keine Klassen gibt
        ushort cord = ItemIds.Cordage, kit = ItemIds.SewingKit, plain = ItemIds.Linen;
        ushort black = ItemIds.LinenOf(Dye.Black), brown = ItemIds.LinenOf(Dye.Brown), blue = ItemIds.LinenOf(Dye.Blue), gray = ItemIds.LinenOf(Dye.Gray),
            green = ItemIds.LinenOf(Dye.Green), yellow = ItemIds.LinenOf(Dye.Yellow), red = ItemIds.LinenOf(Dye.Red);
        Recipe Cloth(int k, params ushort[] inputs) => new(BlanketRecipe0 + k, new ItemStack(DecoBlankets.Of(k), 1), inputs) { Shape = inputs.Length == 6 ? "###/###" : "###/_#_" };
        yield return new Recipe(BlanketRecipe0, new ItemStack(DecoBlankets.Of(0), 1), [ItemIds.Hide, cord], ToolKind.Knife) { Shape = "#T#" };
        yield return Cloth(1, plain, plain, plain, cord);
        yield return Cloth(2, brown, blue, brown, cord);
        yield return Cloth(3, black, brown, black, kit);
        yield return Cloth(4, blue, gray, blue, kit);
        yield return Cloth(5, blue, blue, blue, cord, kit, cord);
        yield return Cloth(6, green, yellow, green, kit);
        yield return Cloth(7, plain, plain, plain, kit);
        yield return Cloth(8, red, blue, red, kit);
        foreach (var r in JewelRecipes()) yield return r;
    }

    private IEnumerable<(int Size, ushort[] Items)> ShelfStacks()
    {
        yield return (DecoBlankets.Stack, [.. Enumerable.Range(0, DecoBlankets.Count).Select(DecoBlankets.Of)]);
        yield return (1, [.. Enumerable.Range(0, DecoJewels.Count).Select(DecoJewels.Of)]);
    }

    private IEnumerable<(int Size, ushort[] Items)> ShelfStackRows() => ShelfStacks();

    /// <summary>Regale stapeln wie in Vintage Story bis 64.</summary>
    private IEnumerable<ushort> ShelfWholeStacks() => [.. Enumerable.Range(0, 4).Select(i => (ushort)(DecoShelf.BookShelf0 + i * 4)), DecoShelf.ScrollRack0];

    private IEnumerable<LexiconPage> ShelfPages()
    {
        ushort[] shelves = [.. Enumerable.Range(0, DecoShelf.Types).Select(DecoShelf.BookShelf), DecoShelf.ScrollRack0];
        yield return new LexiconPage("guide:buecherregal", Lexicon.Craft, "Bücher- und Schriftrollenregal",
            LexiconPart.Text("Ein Bücherregal zeigt, was darin steht: Jedes Buch hat den Rücken in der Farbe seines Einbands. Das Schriftrollenregal ist ein schräges Gitter für "
                + "Pergamente, Schatzkarten und Gleiterpläne."),
            LexiconPart.List(
                "Rechtsklick mit einem Buch stellt es an die angezielte Stelle, mit leerer Hand nimmt es das nächste heraus.",
                "Beide sind nur einen halben bis drei viertel Block tief, die Vorderseite zeigt zu dir.",
                "Geschriebenes und Signiertes behält seinen Inhalt.",
                "Wird das Regal abgebaut, fällt alles heraus."),
            LexiconPart.Show(shelves),
            LexiconPart.Recipes(shelves));

        ushort[] blankets = [.. DecoBlankets.Every];
        yield return new LexiconPage("guide:satteldecken", Lexicon.Craft, "Satteldecken",
            LexiconPart.Text("Eine Satteldecke liegt unter dem Sattel und ist reine Zierde. Die meisten nähst du selbst, die aus Wolle gibt es auch beim Kleiderhändler, die Decken von Prinz, König, Hochadel und Alchemist beim Luxushändler."),
            LexiconPart.List(
                "Mit der Decke in der Hand das zahme Reittier rechts anklicken, auch ohne Sattel.",
                "Sie liegt am Tier in ihrem eigenen Feld, neben Sattel, Zaumzeug und Taschen, und lässt sich dort jederzeit wieder nehmen."),
            LexiconPart.Show(blankets),
            LexiconPart.Recipes(blankets));

        ushort[] jewels = [.. Enumerable.Range(0, DecoJewels.Count).Select(DecoJewels.Of), NatureItems.Bracelet];
        yield return new LexiconPage("guide:schmuck", Lexicon.Craft, "Schmuck",
            LexiconPart.Text("Schmuck ist reine Zierde: Er wärmt nicht, schützt nicht und nutzt sich nicht ab. Armbänder und Amulette aus Samen bindest du selbst, "
                + "Schmuck aus Metall bringen Händler, Ruinen und die Waschrinne. Mit Strom arbeitest du ihn auch selbst: Armbanduhr, Kette, Armreif und Diadem."),
            LexiconPart.Heading("Schmuck anlegen"),
            LexiconPart.List(
                "Im Charakterfenster liegen unter „Zubehör“ die Felder für Hals und Handgelenk.",
                "Diadem und Krone gehören ins Feld für die Kopfbedeckung; ein Helm verdeckt sie.",
                "Alles ist an der Figur zu sehen, auch für die anderen."),
            LexiconPart.Heading("Zerlegen"),
            LexiconPart.Text("Ein Meißel neben einem Stück aus Gold, Silber oder Kupfer im Raster gibt Metallstücke zurück."),
            LexiconPart.Show(jewels),
            LexiconPart.Recipes(jewels));
    }

    private string? ShelfSource(ushort id)
    {
        if (id == DecoBlankets.Of(9)) return "Aus Wollstoff und Wollgarn, oder beim Kleiderhändler zu kaufen.";
        return DecoJewels.Info(id) switch
        {
            { Craft: true } => null,
            { Sold: true, Found: true } => "Beim Händler zu kaufen, seltener in alten Gefäßen oder im Waschsand.",
            { Sold: true } => "Beim Händler zu kaufen.",
            { Found: true } => "Liegt selten in alten Gefäßen oder im Waschsand.",
            _ => null,
        };
    }

    private string? ShelfUses(ushort id) => DecoBlankets.Is(id) ? "Ziert ein zahmes Reittier unter dem Sattel." : DecoJewels.Info(id)?.Place switch
    {
        JewelPlace.Neck => "Schmuck für den Hals.",
        JewelPlace.Wrist => "Schmuck für das Handgelenk.",
        JewelPlace.Head => "Schmuck für den Kopf.",
        _ => null,
    };

    private IReadOnlyList<ModelBox>? ShelfItemForm(ushort id) =>
        DecoBlankets.Is(id) ? Models.BlanketForm(id - DecoBlankets.First) : DecoJewels.Info(id) is { } jewel ? Models.JewelForm(jewel) : null;

    private IReadOnlyList<ModelBox>? ShelfBlockModel(ushort id) => DecoShelf.Is(id) ? Models.DecoShelfForm(id) : null;

    private bool ShelfUseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseDecoShelf(player, pos, block);
}
