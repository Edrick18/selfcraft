using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Writing (13): Schreiben wie in Vintage Story. Sieb und Leinenbrei (Fass) oder geschabte Haut und Schere geben Pergament, Feder, Schale und
/// schwarze Farbe das Schreibzeug, Leder und Pergament ein Buch. Geschrieben wird mit Buch oder Pergament in der Hand und dem Schreibzeug in der Nebenhand;
/// was signiert ist, bleibt, wie es ist. Dazu der Wegweiser mit Brettern in acht Richtungen. Baulisten: items.md 1.5, 8.8 bis 8.10, 14.2, mechaniken.md 1.20.
/// Dazu Fotografieren und Drucken: Kamera, Dunkelkammer, Pressen, Rahmen und Plakate (Dateien Studio… und Picture…).
/// </summary>
public sealed class WritingPack : ContentPack
{
    public override ContentId Id => ContentId.Writing;

    /// <summary>Die Kachel im Fach für das Sieb: aus seinem Körper gezeichnet, nach den Flächen aus <see cref="WritingArt"/>.</summary>
    private const int TileSieveIcon = WritingArt.Count;

    private static readonly Lazy<byte[]> SieveIcon = new(() => TextureAtlas.ToolIconRgba(WritingIds.Sieve, 0));

    public override int TileCount => StudioArt.First + StudioArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index >= StudioArt.First) return StudioArt.Texel(index - StudioArt.First, x, y); // Kamera und Druckerpresse
        if (index != TileSieveIcon) return WritingArt.Texel(index, x, y);
        int at = (y * 32 + x) * 4;
        var rgba = SieveIcon.Value;
        return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
    }

    /// <summary>Haltbarkeit des Siebs, wie in Vintage Story.</summary>
    public const int SieveDurability = 200;

    public override IEnumerable<ItemDef> Items()
    {
        int t = FirstTile;
        yield return new ItemDef(WritingIds.Sieve, "writing_sieve", "Sieb", t + TileSieveIcon,
            Tool: new ToolInfo(WritingIds.SieveKind, 1, SieveDurability, ItemRegistry.FistDamage));
        yield return new ItemDef(WritingIds.Pulp, "writing_pulp", "Leinenbrei", t + WritingArt.Pulp);
        yield return new ItemDef(WritingIds.Parchment, "writing_parchment", "Pergament", t + WritingArt.Parchment);
        yield return new ItemDef(WritingIds.InkAndQuill, "writing_ink", "Tinte und Feder", t + WritingArt.Feather);
        yield return new ItemDef(WritingIds.Book, "writing_book", "Buch", t + WritingArt.Cover0);
        foreach (var dye in WritingIds.CoverDyes)
        {
            ushort id = WritingIds.BookOf(dye);
            yield return new ItemDef(id, "writing_book_" + Dyes.Key(dye), Dyes.Adjective(dye) + "es Buch", t + WritingArt.Cover(id));
        }
        foreach (var own in StudioContent.Items()) yield return own;
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        int post = FirstTile + WritingArt.Post, board = FirstTile + WritingArt.Board;
        BlockDef Of(ushort id, string key) => new(id, key, "Wegweiser", RenderKind.Model, false, 1f, WritingIds.Signpost, post, post, post)
        {
            NeedsSupport = true, Material = BlockMaterial.Wood, ItemTile = board, Box = (6, 0, 6, 10, 16, 10),
        };
        yield return Of(WritingIds.Signpost, "writing_signpost");
        for (int mask = 0; mask < 16; mask++) yield return Of((ushort)(WritingIds.SignpostFoot + mask), "writing_signpost_foot_" + mask);
        for (int mask = 0; mask < 16; mask++) yield return Of((ushort)(WritingIds.SignpostTop + mask), "writing_signpost_top_" + mask);
        foreach (var own in StudioContent.Blocks()) yield return own;
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => StudioIds.Is(id) ? Models.StudioBlock(id) : Models.SignpostModel(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => StudioIds.IsItem(id) ? Models.StudioItem(id) : Models.WritingItemForm(id);

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        int r = FirstRecipe;
        const ushort cord = ItemIds.Cordage, board = Selfcraft.Core.Items.Recipes.AnyBoard;
        yield return new Recipe(r, new ItemStack(WritingIds.Sieve, 1), [cord, board, cord, board, cord, board, cord, board, cord]) { Shape = "###/###/###" };
        yield return new Recipe(r + 1, new ItemStack(WritingIds.Parchment, 1), [ItemIds.ScrapedHide], ToolItems.ShearsKind);
        yield return new Recipe(r + 2, new ItemStack(WritingIds.Parchment, 1), [WritingIds.Pulp], WritingIds.SieveKind) { Shape = "T/#", Amounts = [4] };
        yield return new Recipe(r + 3, new ItemStack(WritingIds.InkAndQuill, 1), [ItemIds.Bowl, ItemIds.Feather, ItemIds.DyeOf(Dye.Black)]);
        yield return new Recipe(r + 4, new ItemStack(WritingIds.Book, 1), [ItemIds.Leather, WritingIds.Parchment, ItemIds.Leather]) { Shape = "#/#/#", Amounts = [1, 8, 1] };
        int next = r + 5;
        foreach (var dye in WritingIds.CoverDyes)
            yield return new Recipe(next++, new ItemStack(WritingIds.BookOf(dye), 1), [ItemIds.Leather, ItemIds.DyeOf(dye), WritingIds.Parchment, ItemIds.Leather])
                { Shape = "##/#/#", Amounts = [1, 1, 8, 1] };
        yield return new Recipe(next, new ItemStack(WritingIds.Signpost, 1), [board, ItemIds.Stick, ItemIds.Stick]) { Shape = "#/#/#" };
        foreach (var own in StudioContent.Recipes()) yield return own;
    }

    /// <summary>Leinenbrei im Fass wie in Vintage Story: aus Fasern, Zwirn oder einem Verband, 24 Stunden.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, ItemIds.FlaxFibers, 4, 0, WritingIds.Pulp, 1, 2, Barrels.SoakHours),
        new(ItemIds.WaterLiquid, ItemIds.Cordage, 1, 0, WritingIds.Pulp, 1, 2, Barrels.SoakHours),
        new(ItemIds.WaterLiquid, ItemIds.LinenBandage, 1, 0, WritingIds.Pulp, 2, 4, Barrels.SoakHours),
        new(ItemIds.WaterLiquid, ItemIds.SterileBandage, 1, 0, WritingIds.Pulp, 2, 4, Barrels.SoakHours),
    ];

    public override IEnumerable<ProcessRecipe> Processes() => StudioContent.Processes();

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        .. StudioContent.StackRows(),
        (1, [WritingIds.InkAndQuill, .. WritingIds.Books]),
        (16, [WritingIds.Pulp]),
        (32, [WritingIds.Parchment]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [WritingIds.Signpost, .. StudioContent.WholeStacks()];

    // ---------------- Lexikon ----------------

    public override string? Source(ushort id) => id switch
    {
        WritingIds.Sieve => "Aus Brettern und Flachszwirn; damit schöpft man aus vier Leinenbrei ein Pergament, es hält 200 Mal",
        WritingIds.Pulp => "Im Fass: Flachsfasern, Flachszwirn oder ein Leinenverband einen Tag in Wasser",
        WritingIds.Parchment => "Geschabte Haut mit der Schere zuschneiden oder vier Leinenbrei durch das Sieb schöpfen; mit Schreibzeug in der Nebenhand beschreibbar (zwei Seiten)",
        WritingIds.InkAndQuill => "Gebrannte Schale, Feder und schwarzes Farbpulver; in der Nebenhand schreibt man damit, es verbraucht sich nicht",
        _ when WritingIds.IsBook(id) => "Zwei Leder und acht Pergament, mit Farbpulver im Einband gefärbt; mit Schreibzeug in der Nebenhand bis 90 Seiten beschreibbar",
        _ when id == WritingIds.Signpost => "Ein Brett über zwei Stöcken; mit Umschalt und einem Pigment in der Hand bekommt er Bretter mit Text in bis zu acht Richtungen",
        _ => StudioContent.Source(id),
    };

    public override bool Explains(ushort id) => id == WritingIds.InkAndQuill || id == WritingIds.Signpost || StudioContent.Explains(id);

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.Charcoal => "Mit Umschalt an einem Wegweiser: seine Bretter beschriften (selten geht dabei ein Stück verloren)",
        _ when WritingIds.IsPigment(id) => "Mit Umschalt an einem Wegweiser: seine Bretter in dieser Farbe beschriften (selten geht dabei etwas verloren)",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages() =>
    [
        new LexiconPage("guide:schreiben", Lexicon.Craft, "Schreiben",
            LexiconPart.Text("Wer etwas festhalten will, braucht Pergament oder ein Buch und dazu Tinte und Feder. Pergament schneidet man aus geschabter Haut zurecht "
                + "oder schöpft es aus Leinenbrei mit dem Sieb. Den Brei gibt ein Fass mit Wasser nach einem Tag aus Flachsfasern, Zwirn oder einem Verband."),
            LexiconPart.Heading("Schreiben und signieren"),
            LexiconPart.List(
                "Buch oder Pergament in die Hand, Tinte und Feder in die Nebenhand, dann Rechtsklick.",
                "Ein Pergament fasst zwei Seiten, ein Buch 90. Oben steht der Titel, so heißt das Stück dann.",
                "Speichern behält alles, man kann später weiterschreiben.",
                "Signieren macht es fest: Danach ändert niemand mehr ein Wort, und das Stück nennt seinen Verfasser.",
                "Ohne Schreibzeug öffnet Rechtsklick das Geschriebene zum Lesen."),
            LexiconPart.Heading("Abschreiben"),
            LexiconPart.Text("Beim Lesen überträgt „Abschreiben“ die aufgeschlagene Seite auf ein leeres Pergament im Gepäck; dafür braucht es das Schreibzeug in der Nebenhand. "
                + "Die Abschrift nennt den Verfasser und wer sie angefertigt hat."),
            LexiconPart.Heading("Wegweiser"),
            LexiconPart.Text("Ein Wegweiser braucht festen Boden und über sich Platz. Mit Holzkohle oder einem Farbpulver in der Hand und Umschalt öffnet Rechtsklick "
                + "seine Beschriftung: Jede der acht Richtungen mit Text bekommt ein Brett, in der Farbe des Pigments. Meist bleibt es dabei in der Hand."),
            LexiconPart.Show(WritingIds.Sieve, WritingIds.Pulp, WritingIds.Parchment, WritingIds.InkAndQuill, WritingIds.Book, WritingIds.Signpost),
            LexiconPart.Recipes(WritingIds.Parchment, WritingIds.InkAndQuill, WritingIds.Book, WritingIds.Signpost))
        { About = [WritingIds.Sieve, WritingIds.Pulp, WritingIds.Parchment, WritingIds.InkAndQuill, .. WritingIds.Books, WritingIds.Signpost] }, // die farbigen Bände auch
        .. StudioContent.Pages(), // Fotografieren und Drucken
    ];

    // ---------------- Netz und Server ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => WritingMessages.Read(kind, r);

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.WritingReceive(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyWriting(msg);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.WritingUseBlock(player, pos, block, sneak);

    public override void Tick(GameServer server) => server.TickWriting();

    public override JsonNode? SaveWorld(GameServer server) => server.SaveWritingWorld();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadWritingWorld(data);

    public override void PlayerJoined(GameServer server, int player) => server.WritingJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.WritingLeft(player);
}
