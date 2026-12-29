using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Teil „Glaze“ von Bauen und Deko: Keramikfliesen, Quarzglas, Quarzkristalle, gefärbtes Leder und Rosa.
// Vorbild Vintage Story; Kennungen in GlazeIds, Bilder in TextureAtlas.Glaze.cs, Körper in Models.Glaze.cs, Fundorte in TerrainGenerator.Glaze.cs.
public sealed partial class DecoPack
{
    private const int GlazeTileCount = GlazeTiles.Count;

    /// <summary>Kachel <paramref name="k"/> des Teils (<see cref="GlazeTiles"/>) im Atlas.</summary>
    internal static int GlazeTile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Deco) + StoneTileCount + k;

    /// <summary>Ist das eine Fläche aus farbigem Quarzglas? Die zeichnet das Spiel durchsichtig wie das übrige Glas.</summary>
    public static bool IsGlazeGlassTile(int tile) => tile - GlazeTile(GlazeTiles.Glass) is >= 0 and < 2 * GlazeIds.GlassKinds;

    /// <summary>Farbe des Glases im Symbol, zur Kachel aus <see cref="IsGlazeGlassTile"/>.</summary>
    internal static (byte R, byte G, byte B, byte A) GlazeIcon(int tile, int x, int y) => TextureAtlas.GlazeInIcon((tile - GlazeTile(GlazeTiles.Glass)) / 2, x, y);

    internal static int CrystalTile(ushort crystal) => GlazeTile(GlazeIds.IsRoseCrystal(crystal) ? GlazeTiles.RoseCrystal : GlazeTiles.SmokyCrystal);

    private (byte R, byte G, byte B, byte A) GlazeTexel(int index, int x, int y) => TextureAtlas.GlazeTexel(index, x, y);

    // ---------------- Namen ----------------

    private static readonly string[] TileKeys = ["_orange", "_blue", "_fire", "_red", "_red_centre", "_red_circle"];

    private static readonly string[] TileNames = ["Fliese in Erdorange", "Blaue Fliese", "Feuertonfliese", "Rote Fliese", "Rote Fliese mit Mitte", "Rote Fliese mit Kreis"];

    private static readonly string[] TileBlockNames =
        ["Fliesenblock in Erdorange", "Blauer Fliesenblock", "Feuertonfliesenblock", "Roter Fliesenblock", "Roter Fliesenblock mit Mitte", "Roter Fliesenblock mit Kreis"];

    private static string LeatherName(int k) => k < GlazeIds.LeatherDyes.Length ? Dyes.Adjective(GlazeIds.LeatherDyes[k]) + "es Leder" : "Rosa Leder";

    private static string LeatherKey(int k) => "leather_" + (k < GlazeIds.LeatherDyes.Length ? Dyes.Key(GlazeIds.LeatherDyes[k]) : "pink");

    // ---------------- Gegenstände und Blöcke ----------------

    private IEnumerable<ItemDef> GlazeItems()
    {
        yield return new ItemDef(GlazeIds.RawTileBlue, "raw_clay_tile_blue", "Rohe Fliese", BlockRegistry.TileClay);
        yield return new ItemDef(GlazeIds.RawTileRed, "raw_clay_tile_red", "Rohe rote Fliese", BlockRegistry.TileRedClay);
        yield return new ItemDef(GlazeIds.RawTileFire, "raw_clay_tile_fire", "Rohe Feuertonfliese", BlockRegistry.TileFireClayFace);
        for (int k = 0; k < GlazeIds.TileKinds; k++)
            yield return new ItemDef(GlazeIds.Tiles[k], "clay_tile" + TileKeys[k], TileNames[k], GlazeTile(GlazeTiles.Single + k));
        yield return new ItemDef(GlazeIds.RoseQuartz, "rose_quartz", "Rosenquarz", GlazeTile(GlazeTiles.RoseCrystal));
        yield return new ItemDef(GlazeIds.SmokyQuartz, "smoky_quartz", "Rauchquarz", GlazeTile(GlazeTiles.SmokyCrystal));
        yield return new ItemDef(GlazeIds.Amethyst, "amethyst", "Amethyst", BlockRegistry.TileCrystalAmethyst);
        yield return new ItemDef(GlazeIds.PinkBath, "dye_bath_pink", "Färbebad in Rosa (Liter)", GlazeTile(GlazeTiles.PinkBath));
        yield return new ItemDef(GlazeIds.PinkBucket, "bucket_dye_pink", "Eimer mit Färbebad in Rosa", GlazeTile(GlazeTiles.PinkBath));
        yield return new ItemDef(GlazeIds.PinkLinen, "linen_pink", "Rosa Leinen", GlazeTile(GlazeTiles.PinkCloth));
        for (int k = 0; k < GlazeIds.LeatherKinds; k++)
            yield return new ItemDef(GlazeIds.Leathers[k], LeatherKey(k), LeatherName(k), GlazeTile(GlazeTiles.Leather + k));
    }

    private IEnumerable<BlockDef> GlazeBlocks()
    {
        for (int k = 0; k < GlazeIds.TileKinds; k++)
        {
            ushort id = GlazeIds.TileBlocks[k];
            int wall = GlazeTile(GlazeTiles.Wall + k);
            yield return new BlockDef(id, "tile_block" + TileKeys[k], TileBlockNames[k], RenderKind.Opaque, true, 2.2f, id, wall, wall, wall)
                { Material = BlockMaterial.Stone };
        }
        yield return Glass(GlazeIds.QuartzGlass, "quartz_glass", "Quarzglas", 0);
        yield return Glass(GlazeIds.RoseGlass, "rose_quartz_glass", "Rosenquarzglas", 1);
        yield return Glass(GlazeIds.SmokyGlass, "smoky_quartz_glass", "Rauchquarzglas", 2);
        yield return Glass(GlazeIds.GreenGlass, "green_glass", "Grünes Glas", 3);
        yield return Glass(GlazeIds.VioletGlass, "violet_glass", "Violettes Glas", 4);
        yield return Glass(GlazeIds.BlueGlass, "blue_glass", "Blaues Glas", 5);
        yield return Glass(GlazeIds.RedGlass, "red_glass", "Rotes Glas", 6);
        yield return Glass(GlazeIds.YellowGlass, "yellow_glass", "Gelbes Glas", 7);
        yield return Glass(GlazeIds.BrownGlass, "brown_glass", "Braunes Glas", 8);
        yield return Cluster(GlazeIds.RoseCrystal, "rose_quartz_cluster", "Rosenquarzkristalle", GlazeTiles.RoseCrystal, hanging: false);
        yield return Cluster(GlazeIds.RoseCrystalHanging, "rose_quartz_cluster_hanging", "Rosenquarzkristalle", GlazeTiles.RoseCrystal, hanging: true);
        yield return Cluster(GlazeIds.SmokyCrystal, "smoky_quartz_cluster", "Rauchquarzkristalle", GlazeTiles.SmokyCrystal, hanging: false);
        yield return Cluster(GlazeIds.SmokyCrystalHanging, "smoky_quartz_cluster_hanging", "Rauchquarzkristalle", GlazeTiles.SmokyCrystal, hanging: true);
    }

    /// <summary>Ein voller Block Glas wie der Glasblock: läuft mit seinesgleichen zu einer Fläche zusammen.</summary>
    private static BlockDef Glass(ushort id, string key, string name, int k)
    {
        int sheet = GlazeTile(GlazeTiles.Glass + 2 * k);
        return new BlockDef(id, key, name, RenderKind.Pipe, true, 0.6f, id, sheet, sheet, sheet) { Material = BlockMaterial.None };
    }

    /// <summary>Kristallgruppe in Höhlen wie die aus Quarz (leuchtet schwach); was sie gibt, steht in <c>BlockDrops</c>.</summary>
    private static BlockDef Cluster(ushort id, string key, string name, int tile, bool hanging)
    {
        int t = GlazeTile(tile);
        return new BlockDef(id, key, name, RenderKind.Model, false, 0.6f, BlockIds.Air, t, t, t)
        {
            Material = BlockMaterial.Stone, LightEmission = BlockRegistry.CrystalLight, Box = hanging ? ((byte)2, (byte)4, (byte)2, (byte)14, (byte)16, (byte)14) : ((byte)2, (byte)0, (byte)2, (byte)14, (byte)12, (byte)14),
        };
    }

    private IReadOnlyList<ModelBox>? GlazeItemForm(ushort id) => Models.GlazeForm(id);

    private IReadOnlyList<ModelBox>? GlazeBlockModel(ushort id) =>
        GlazeIds.IsGlass(id) ? Models.GlazeCube(id, 0) : GlazeIds.IsCrystal(id) ? Models.GlazeCluster(id) : null;

    // ---------------- Rezepte, Verfahren und Stapel ----------------

    private IEnumerable<Recipe> GlazeRecipes()
    {
        int r = FirstRecipe + 50;
        const ushort mortar = ItemIds.Mortar, stick = ItemIds.Stick;
        for (int k = 0; k < GlazeIds.TileKinds; k++)
        {
            ushort t = GlazeIds.Tiles[k];
            yield return new Recipe(r++, new ItemStack(GlazeIds.TileBlocks[k], GlazeIds.BlocksPerTiles), [t, t, t, t, mortar, t, t, t, t]) { Shape = "###/###/###" };
        }
        // Vintage Story: nur klares Quarzglas entsteht im Raster; rosa und rauchiges Glas allein im Rennofen
        yield return new Recipe(r++, new ItemStack(GlazeIds.QuartzGlass, 1), [stick, stick, ItemIds.Quartz, stick, stick])
            { Shape = "_#_/###/_#_", Amounts = [1, 1, GlazeIds.QuartzPerGlass, 1, 1] };
        // Bunte Bücher auch mit gefärbtem Einband statt Farbpulver (Vintage Story: zwei Stück gefärbtes Leder)
        foreach (var dye in WritingIds.CoverDyes)
        {
            ushort leather = GlazeIds.LeatherOf(dye)!.Value;
            yield return new Recipe(r++, new ItemStack(WritingIds.BookOf(dye), 1), [leather, WritingIds.Parchment, leather]) { Shape = "#/#/#", Amounts = [1, 8, 1] };
        }
    }

    /// <summary>Die rote Fliese formt man wie die blaue, nur mit rotem Ton (die Werkstatt zeigt sonst nur den blauen).</summary>
    private IEnumerable<ProcessRecipe> GlazeProcesses() =>
    [
        new ProcessRecipe(ContainerKind.ClayForming, ItemIds.RedClayBall, GlazeIds.RawTileRed, (4 * 7 * 6 + Workpieces.VoxelsPerClay - 1) / Workpieces.VoxelsPerClay, GlazeIds.TilesFormed,
            Note: "Roten Tonklumpen in die Hand, Rechtsklick auf festen Boden, die Vorlage der rohen Fliese wählen und Schicht für Schicht formen."),
        .. GlazeIds.Melts.Select(m => new ProcessRecipe(ContainerKind.Bloomery, m.Input, m.Glass, m.Count, GlazeIds.GlassPerMelt,
            BlockIds.BloomeryChimney, BloomeryGlassNote(m.Input), Deed: "schmelzen")),
        .. MoreTiles.Processes(),
    ];

    private static string BloomeryGlassNote(ushort input) => input switch
    {
        OreIds.Olivine => $"Der Rennofen mit Kamin: je {GlazeIds.OlivinePerMelt} Olivin und ein Stück Holzkohle, Koks, Steinkohle oder Anthrazit geben {GlazeIds.GlassPerMelt} Blöcke grünes Glas. ",
        GlazeIds.Amethyst => $"Der Rennofen mit Kamin: je {GlazeIds.QuartzPerMelt} Amethyst und ein Stück Holzkohle, Koks, Steinkohle oder Anthrazit geben {GlazeIds.GlassPerMelt} Blöcke violettes Glas. ",
        _ => $"Der Rennofen mit Kamin: je {GlazeIds.QuartzPerMelt} Quarz einer Sorte und ein Stück Holzkohle, Koks, Steinkohle oder Anthrazit geben {GlazeIds.GlassPerMelt} Blöcke. ",
    } + $"Je Brand gehen höchstens {Smithing.MaxBlooms} Portionen hinein, ein Brand dauert {Smithing.BloomHours:0} Spielstunden. Im Tiegel geht es nicht.";

    private IEnumerable<(int Size, ushort[] Items)> GlazeStackRows() => [(32, [GlazeIds.PinkLinen])];

    private IEnumerable<ushort> GlazeWholeStacks() =>
        [.. GlazeIds.RawTiles, .. MoreTiles.Items, GlazeIds.RoseQuartz, GlazeIds.SmokyQuartz, GlazeIds.Amethyst, .. GlazeIds.Leathers, .. GlazeIds.Glasses];

    private bool GlazeUseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => false;

    // ---------------- Lexikon ----------------

    private string? GlazeSource(ushort id) => id switch
    {
        GlazeIds.RawTileBlue => $"Aus blauem Ton geformt, {GlazeIds.TilesFormed} auf einmal; in der Brenngrube werden daraus blaue Fliesen",
        GlazeIds.RawTileRed => $"Aus rotem Ton geformt, mit derselben Vorlage, {GlazeIds.TilesFormed} auf einmal; in der Brenngrube werden daraus Fliesen in Erdorange",
        GlazeIds.RawTileFire => $"Aus Feuerton geformt, {GlazeIds.TilesFormed} auf einmal; in der Brenngrube werden daraus Feuertonfliesen",
        GlazeIds.TileOrange or GlazeIds.TileBlue or GlazeIds.TileFire => $"Rohe Fliesen in der Brenngrube brennen, bis zu {GlazeIds.TilesPerPit} in einer Grube",
        GlazeIds.TileRed => "Rohe Fliesen aus rotem Ton im Bienenkorbofen brennen, zwei Klappen offen, oder beim Handwerkshändler kaufen",
        GlazeIds.TileCentre or GlazeIds.TileCircle => "Beim Handwerkshändler kaufen",
        _ when id >= GlazeIds.TileBlockFrom && id < GlazeIds.TileBlockFrom + GlazeIds.TileKinds =>
            $"{GlazeIds.TilesPerBlocks} gleiche Fliesen um einen Mörtel geben im Herstellraster {GlazeIds.BlocksPerTiles} Blöcke",
        GlazeIds.QuartzGlass => $"Im Herstellraster: {GlazeIds.QuartzPerGlass} Quarz in der Mitte, {GlazeIds.SticksPerGlass} Stöcke über Kreuz; lässt Tageslicht durch und schließt einen Raum ab",
        GlazeIds.RoseGlass => $"Aus dem Rennofen: {GlazeIds.QuartzPerMelt} Rosenquarz geben {GlazeIds.GlassPerMelt} Blöcke; lässt Tageslicht durch und schließt einen Raum ab",
        GlazeIds.SmokyGlass => $"Aus dem Rennofen: {GlazeIds.QuartzPerMelt} Rauchquarz geben {GlazeIds.GlassPerMelt} Blöcke; lässt Tageslicht durch und schließt einen Raum ab",
        GlazeIds.GreenGlass => $"Aus dem Rennofen: {GlazeIds.OlivinePerMelt} Olivin geben {GlazeIds.GlassPerMelt} Blöcke; auch beim Möbel- und beim Luxushändler zu kaufen",
        GlazeIds.VioletGlass => $"Aus dem Rennofen: {GlazeIds.QuartzPerMelt} Amethyst geben {GlazeIds.GlassPerMelt} Blöcke; auch beim Möbel- und beim Luxushändler zu kaufen",
        _ when GlazeIds.TraderGlasses.Contains(id) => "Beim Möbelhändler oder beim Luxushändler kaufen; lässt Tageslicht durch und schließt einen Raum ab",
        GlazeIds.Amethyst => "Amethystkristalle in Höhlen abschlagen; sie wachsen nur tief unter dem Meeresspiegel",
        GlazeIds.RoseQuartz => $"Rosenquarzkristalle in Höhlen abschlagen, ab {TerrainGenerator.CrystalDepth} Blöcken unter der Oberfläche; sie wachsen in seltenen Nestern",
        GlazeIds.SmokyQuartz => $"Rauchquarzkristalle in Höhlen abschlagen, ab {TerrainGenerator.CrystalDepth} Blöcken unter der Oberfläche; noch seltener als Rosenquarz",
        GlazeIds.PinkBath => $"Im Fass: Wasser und Moosbeeren, je Liter eine, {DyeItems.Hours:0} Spielstunden",
        GlazeIds.PinkBucket => "Mit dem Eimer aus dem Fass mit dem rosa Färbebad schöpfen",
        GlazeIds.PinkLinen => $"Gebeiztes Leinen {DyeItems.Hours:0} Spielstunden ins rosa Färbebad legen, {DyeItems.LitersPerLinen} l je Stück",
        _ when GlazeIds.IsDyedLeather(id) => $"Leder {DyeItems.Hours:0} Spielstunden in ein Färbebad legen, {GlazeIds.LitersPerLeather} l je Stück",
        _ => null,
    };

    private string? GlazeUses(ushort id) => id switch
    {
        ItemIds.Cranberries => "Im Fass mit Wasser ein Färbebad in Rosa ansetzen",
        ItemIds.Leather => $"Im Fass bunt färben: {GlazeIds.LitersPerLeather} l Färbebad je Stück",
        ItemIds.Quartz => $"Im Rennofen geben {GlazeIds.QuartzPerMelt} Stück {GlazeIds.GlassPerMelt} Glasblöcke; {GlazeIds.QuartzPerGlass} Stück und {GlazeIds.SticksPerGlass} Stöcke geben Quarzglas",
        GlazeIds.RoseQuartz => $"Im Rennofen geben {GlazeIds.QuartzPerMelt} Stück {GlazeIds.GlassPerMelt} Blöcke Rosenquarzglas",
        GlazeIds.SmokyQuartz => $"Im Rennofen geben {GlazeIds.QuartzPerMelt} Stück {GlazeIds.GlassPerMelt} Blöcke Rauchquarzglas",
        GlazeIds.Amethyst => $"Im Rennofen geben {GlazeIds.QuartzPerMelt} Stück {GlazeIds.GlassPerMelt} Blöcke violettes Glas",
        OreIds.Olivine => $"Im Rennofen geben {GlazeIds.OlivinePerMelt} Stück {GlazeIds.GlassPerMelt} Blöcke grünes Glas",
        _ when GlazeIds.IsTileItem(id) && !GlazeIds.IsRawTile(id) =>
            $"{GlazeIds.TilesPerBlocks} gleiche um einen Mörtel geben {GlazeIds.BlocksPerTiles} Fliesenblöcke, {MoreTiles.TilesPerSlabs} und ein Mörtel {MoreTiles.SlabsMade} Halbblöcke",
        _ when GlazeIds.IsDyedLeather(id) && id != GlazeIds.PinkLeather => "Zwei Stück und acht Pergament geben ein Buch in dieser Farbe",
        _ => null,
    };

    private IEnumerable<LexiconPage> GlazePages()
    {
        yield return new LexiconPage("guide:fliesen", Lexicon.Craft, "Fliesen und farbiges Glas",
        [
            LexiconPart.Text("Fliesen und farbiges Glas sind zum Bauen und Verzieren da: ein Boden aus Fliesen, ein Fenster aus Glas, das Licht durchlässt."),
            LexiconPart.Heading("Keramikfliesen"),
            LexiconPart.List(
                $"Aus Ton formst du die Vorlage „Rohe Fliese“: {GlazeIds.TilesFormed} Fliesen auf einmal, aus zwei Platten.",
                "In der Brenngrube brennt blauer Ton blau, roter Erdorange, Feuerton hell.",
                $"In der Brenngrube brennen bis zu {GlazeIds.TilesPerPit} rohe Fliesen auf einmal.",
                "Im Bienenkorbofen bestimmen die offenen Klappen die Farbe. Blauer Ton: keine offen gibt cremefarbene Fliesen, eine graue, zwei oder drei schwarze. Roter Ton: keine offen gibt hellbraune, eine orange, zwei rote, drei braune.",
                $"{GlazeIds.TilesPerBlocks} gleiche Fliesen um einen Mörtel geben {GlazeIds.BlocksPerTiles} Fliesenblöcke, {MoreTiles.TilesPerSlabs} und ein Mörtel {MoreTiles.SlabsMade} Halbblöcke.",
                "Rote Fliesen mit Mitte oder Kreis gibt es nur beim Handwerkshändler."),
            LexiconPart.Heading("Travertinfliesen"),
            LexiconPart.Text($"Ein Block Travertin gibt unter der Säge {MoreTiles.PerRock} Fliesen. Verlegt werden sie wie die aus Ton."),
            LexiconPart.Show([.. MoreTiles.Items, .. MoreTiles.Blocks]),
            LexiconPart.Heading("Quarzglas"),
            LexiconPart.Text($"{GlazeIds.QuartzPerGlass} Quarz und {GlazeIds.SticksPerGlass} Stöcke geben im Herstellraster einen Block Quarzglas. "
                + $"Im Rennofen geben {GlazeIds.QuartzPerMelt} Quarz einer Sorte {GlazeIds.GlassPerMelt} Blöcke: aus Quarz gewöhnliche Glasblöcke, aus Rosenquarz oder Rauchquarz farbige. "
                + "Glas lässt das Tageslicht durch und schließt einen Raum ab, ein Gewächshaus darf daraus sein."),
            LexiconPart.Text($"Rosenquarz und Rauchquarz wachsen als leuchtende Kristallgruppen in Höhlen, ab {TerrainGenerator.CrystalDepth} Blöcken Tiefe und nur in seltenen Nestern. "
                + "Sie stehen am Boden oder hängen von der Decke."),
            LexiconPart.Heading("Farbiges Glas"),
            LexiconPart.List(
                $"Grünes Glas schmilzt der Rennofen aus Olivin: {GlazeIds.OlivinePerMelt} Stück geben {GlazeIds.GlassPerMelt} Blöcke.",
                $"Violettes Glas schmilzt er aus Amethyst: {GlazeIds.QuartzPerMelt} Stück geben {GlazeIds.GlassPerMelt} Blöcke. Amethyst schlägst du aus den violetten Kristallen tief in Höhlen.",
                "Blaues, rotes, gelbes und braunes Glas macht hier niemand selbst: Möbel- und Luxushändler verkaufen es, und grünes und violettes auch."),
            LexiconPart.Show([ItemIds.Quartz, GlazeIds.RoseQuartz, GlazeIds.SmokyQuartz, GlazeIds.Amethyst, .. GlazeIds.Glasses]),
            LexiconPart.Recipes([.. MoreTiles.Blocks, MoreTiles.Travertine, .. GlazeIds.Glasses]),
            LexiconPart.See("guide:farben", "guide:brenngrube", "guide:glas"),
        ],
        [.. GlazeIds.RawTiles, .. MoreTiles.Items, .. MoreTiles.Blocks, GlazeIds.RoseQuartz, GlazeIds.SmokyQuartz, GlazeIds.Amethyst, .. GlazeIds.Glasses]);
        yield return new LexiconPage("guide:rosa_leder", Lexicon.Craft, "Rosa und gefärbtes Leder",
        [
            LexiconPart.Heading("Rosa"),
            LexiconPart.Text($"Moosbeeren färben Wasser im Fass rosa: je Liter eine Beere, {DyeItems.Hours:0} Spielstunden. Darin wird gebeiztes Leinen rosa."),
            LexiconPart.Heading("Gefärbtes Leder"),
            LexiconPart.Text($"Leder kommt für {DyeItems.Hours:0} Spielstunden in ein Färbebad, {GlazeIds.LitersPerLeather} l je Stück. "
                + "Braun braucht man nicht zu färben, so ist es ja. Gefärbtes Leder gibt bunte Bücher, auch ohne Farbpulver."),
            LexiconPart.Show([GlazeIds.PinkLinen, .. GlazeIds.Leathers]),
            LexiconPart.See("guide:farben", "guide:schreiben"),
        ],
        [GlazeIds.PinkBath, GlazeIds.PinkLinen, .. GlazeIds.Leathers]);
    }
}
