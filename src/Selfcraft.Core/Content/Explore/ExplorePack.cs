using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Explore (16): Erkunden. Unterirdische Anlagen mit Fallen und Beutekrügen, Schatzkarten, der Gleitschirm und als eigenes Gegenstück zu den
/// Translokatoren aus Vintage Story der Versetzer, ein elektrisches Gerät, das repariert und geladen wird. Baulisten: mechaniken.md 1.9, 1.10, 1.17, 1.20,
/// 2.10 und items.md 12.1. Ausführliches in Content/Explore/.
/// </summary>
public sealed class ExplorePack : ContentPack
{
    public override ContentId Id => ContentId.Explore;

    public override int TileCount => ExploreArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ExploreArt.Texel(index, x, y);

    // ---------------- Gegenstände und Blöcke ----------------

    public override IEnumerable<ItemDef> Items()
    {
        int t = FirstTile;
        yield return new(ExploreIds.GliderPlan, "explore_glider_plan", "Bauplan Gleitschirm", t + ExploreArt.PlanIcon);
        yield return new(ExploreIds.Glider, "explore_glider", "Gleitschirm", t + ExploreArt.GliderIcon);
        yield return new(ExploreIds.TreasureMap, "explore_treasure_map", "Alte Schatzkarte", t + ExploreArt.MapIcon);
        yield return new(ExploreIds.ResonanceCore, "explore_resonance_core", "Resonanzkern", t + ExploreArt.CoreIcon);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        int t = FirstTile;
        (string Key, string Name, int Tile)[] jars =
        [
            ("explore_jar_supply", "Vorratskrug", ExploreArt.ClaySupply), ("explore_jar_craft", "Werkkrug", ExploreArt.ClayCraft),
            ("explore_jar_ore", "Erzkrug", ExploreArt.ClayOre), ("explore_jar_treasure", "Schmuckkrug", ExploreArt.ClayTreasure),
            ("explore_jar_machine", "Maschinenkrug", ExploreArt.ClayTech), ("explore_jar_tool", "Werkzeugkrug", WareTiles.Tile(WareTiles.Jar0) - t),
            ("explore_jar_farm", "Bauernkrug", WareTiles.Tile(WareTiles.Jar0 + 1) - t),
        ];
        for (int i = 0; i < jars.Length; i++)
        {
            var (key, name, tile) = jars[i];
            yield return new BlockDef((ushort)(ExploreIds.JarFrom + i), key, name, RenderKind.Model, true, 0.35f, BlockIds.Air, t + tile, t + tile, t + tile)
            { Box = (2, 0, 2, 14, 14, 14), ItemTile = t + tile };
        }

        (VersetzerState State, string Key, string Name, int Top)[] devices =
        [
            (VersetzerState.Broken, "explore_versetzer_broken", "Zerstörter Versetzer", ExploreArt.PlateRust),
            (VersetzerState.Plates, "explore_versetzer_plates", "Versetzer ohne Spulen", ExploreArt.Plate),
            (VersetzerState.Coils, "explore_versetzer_coils", "Versetzer ohne Kern", ExploreArt.Plate),
            (VersetzerState.Idle, "explore_versetzer", "Versetzer", ExploreArt.CoreDull),
            (VersetzerState.Ready, "explore_versetzer_ready", "Geladener Versetzer", ExploreArt.CoreGlow),
        ];
        foreach (var d in devices)
            yield return new BlockDef(ExploreIds.Versetzer(d.State), d.Key, d.Name, RenderKind.Model, true, -1f, BlockIds.Air, t + d.Top, t + ExploreArt.Plate, t + ExploreArt.Plate)
            { Box = (0, 0, 0, 16, 4, 16), Interactable = true, Material = BlockMaterial.Stone, ItemTile = t + d.Top, LightEmission = d.State == VersetzerState.Ready ? (byte)9 : (byte)0 };

        yield return new BlockDef(ExploreIds.BrittleFloor, "explore_brittle_floor", "Morsche Steinplatte", RenderKind.Opaque, true, 1.5f, BlockIds.Air,
            t + ExploreArt.Brittle, t + ExploreArt.Brittle, t + ExploreArt.Brittle) { Material = BlockMaterial.Stone };
        yield return new BlockDef(ExploreIds.Spikes, "explore_spikes", "Rostige Spitzen", RenderKind.Model, false, 1.2f, BlockIds.Air,
            t + ExploreArt.Rust, t + ExploreArt.Rust, t + ExploreArt.Rust) { Box = (1, 0, 1, 15, 8, 15), Material = BlockMaterial.Stone, ItemTile = t + ExploreArt.Rust };
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => ExploreModels.Block(id, FirstTile);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => ExploreModels.Item(id, FirstTile);

    // ---------------- Rezepte und Stapel ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        // Sechs Stöcke, zwei Bahnen Leinen, Leder als Gurt, zwei Metallbeschläge und der Bauplan in der Mitte oben; der Plan bleibt erhalten
        yield return new Recipe(FirstRecipe, new ItemStack(ExploreIds.Glider, 1),
            [ItemIds.Stick, ExploreIds.GliderPlan, ItemIds.Stick, ItemIds.Linen, ItemIds.Leather, ItemIds.Linen, Selfcraft.Core.Items.Recipes.AnyNails, ItemIds.Stick, Selfcraft.Core.Items.Recipes.AnyNails])
        { Shape = "###/###/###", Amounts = [2, 1, 2, 1, 1, 1, 1, 2, 1] };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
        [(1, [ExploreIds.GliderPlan, ExploreIds.Glider]), (8, [ExploreIds.TreasureMap]), (4, [ExploreIds.ResonanceCore])];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        .. Enumerable.Range(ExploreIds.JarFrom, ExploreIds.JarEnd - ExploreIds.JarFrom).Select(i => (ushort)i),
        .. Enumerable.Range(ExploreIds.VersetzerFrom, ExploreIds.VersetzerEnd - ExploreIds.VersetzerFrom).Select(i => (ushort)i),
        ExploreIds.BrittleFloor, ExploreIds.Spikes,
    ];

    // ---------------- Texte ----------------

    /// <summary>Was man dem reparierten Versetzer beim Anschauen ansieht (BlockInfo).</summary>
    public static string Look(ushort id) => ExploreIds.StateOf(id) == VersetzerState.Ready ? "Geladen" : "Nicht geladen";

    public override string? Source(ushort id) => id switch
    {
        ExploreIds.GliderPlan => "In Krügen verschütteter Anlagen und beim Schatzsucher",
        ExploreIds.Glider => "Auf der Schulter getragen; im Fallen die Sprungtaste drücken",
        ExploreIds.TreasureMap => "In Krügen und beim Schatzsucher; zeigt mit der rechten Maustaste die nächste verschüttete Anlage",
        ExploreIds.ResonanceCore => "Nur in Krügen verschütteter Anlagen; das letzte Ersatzteil eines Versetzers",
        _ when ExploreIds.IsJar(id) => "Unter der Erde, manche auch beim Schatzsucher; zerbrechen gibt den Inhalt frei",
        _ when ExploreIds.IsVersetzer(id) => "Im Maschinenraum verschütteter Anlagen; braucht Reparatur und Strom",
        ExploreIds.BrittleFloor => "Liegt über Fallgruben; bricht unter den Füßen",
        ExploreIds.Spikes => "Am Grund der Fallgruben",
        _ => null,
    };

    public override bool Explains(ushort id) => id != ItemIds.Coil && Source(id) is not null; // die Texte stehen für sich, ohne „Fundort:“

    public override string? Uses(ushort id) => id switch
    {
        ExploreIds.ResonanceCore => "Repariert zuletzt einen zerstörten Versetzer",
        ExploreIds.GliderPlan => "Zum Bauen eines Gleitschirms; der Plan bleibt erhalten",
        ItemIds.Coil => "Zwei Spulen reparieren einen Versetzer",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages() =>
    [
        new LexiconPage("guide:erkunden", Lexicon.World, "Verschüttete Anlagen",
            LexiconPart.Heading("Unter der Erde"),
            LexiconPart.Text("Tief unter dem Boden liegen alte gemauerte Anlagen: Lagerräume, Werkstätten, eine Kammer und ein Maschinenraum. Manche haben "
                + "oben noch die Reste eines Eingangs mit Leiter. Dazwischen gibt es kleine Gewölbe, und in Höhlen stehen hier und da Krüge. Je weiter vom "
                + "Start, desto besser der Inhalt."),
            LexiconPart.Text("Größer sind drei andere Orte, jeder auf drei Ebenen, die Treppen verbinden:"),
            LexiconPart.List("Altes Bergwerk: Stollen mit Stempeln und Gleisen, ein Füllort mit Loren, Erzkammern, Schmiede und Stube. Oben steht meist noch das Fördergerüst mit der Halde; im Schacht führt eine Leiter hinab.",
                "Katakomben: Gänge voller Nischen mit Urnen und Schädeln, dazu Grabkammern, Beinhaus und Kapelle. Man findet sie unter alten Gräberfeldern.",
                "Alter Keller: Weinkeller, Speisekammer, Lagerhalle, Küche und Bibliothek unter den Grundmauern eines Hauses. Die unterste Ebene steht unter Wasser."),
            LexiconPart.Text("In Katakomben und Keller geht es über eine Wendeltreppe hinunter. In jedem dieser Orte steht genau eine besonders gute Truhe, "
                + "immer weit vom Eingang. In den Wänden der Erzkammern sitzt noch Erz."),
            LexiconPart.List("Vorratskrug: Saat und Vorräte.", "Werkkrug: Rohstoffe für das Handwerk.", "Erzkrug: Erz und Kohle.", "Werkzeugkrug: ein Werkzeug aus Feuerstein, weiter draußen selten eins aus Kupfer.", "Bauernkrug: Korb, Fasern, Federn und Saat vom Hof.", "Schmuckkrug: Münzen und Kostbares.", "Maschinenkrug: Teile alter Maschinen."),
            LexiconPart.Heading("Fallen"),
            LexiconPart.Text("Manche Platten im Boden sind morsch und brechen unter den Füßen ein. Darunter sind eine Grube und rostige Spitzen. An der Wand "
                + "führt eine Leiter wieder hinauf."),
            LexiconPart.Heading("Schatzkarten"),
            LexiconPart.Text("Eine alte Schatzkarte nennt die nächste Anlage, die noch keine Karte genannt hat, und markiert sie auf der Karte."),
            LexiconPart.Show(ExploreIds.TreasureMap, ExploreIds.Jar(JarKind.Supply), ExploreIds.Jar(JarKind.Tool), ExploreIds.Jar(JarKind.Farm), ExploreIds.Jar(JarKind.Treasure))),
        new LexiconPage("guide:versetzer", Lexicon.World, "Der Versetzer",
            LexiconPart.Text("Im Maschinenraum der meisten Anlagen steht ein zerstörter Versetzer. Er ist fest mit einem zweiten in einer anderen Anlage "
                + "gekoppelt, meist ein paar tausend Blöcke weit weg, und von dort führt der Weg wieder zurück. Ist das Gegenstück zugebaut, trägt er "
                + "niemanden."),
            LexiconPart.Heading("Reparieren"),
            LexiconPart.List("2 Metallbleche (Kupfer, Bronze, Eisen oder Stahl)", "2 Kupferspulen", "1 Resonanzkern aus den Krügen der Anlagen"),
            LexiconPart.Heading("Laden und benutzen"),
            LexiconPart.Text("Ein reparierter Versetzer lädt sich aus dem Stromnetz, wie ein Gerät direkt daneben oder am Kabel. Geladen leuchtet er; wer "
                + "drei Sekunden darauf stehen bleibt, ist am Gegenstück, und auch die Sachen, die darauf liegen. Beim ersten Mal wird das Gegenstück mit "
                + "instandgesetzt und hat Ladung für den Rückweg, danach braucht auch dort jemand Strom."),
            LexiconPart.Show(ExploreIds.Versetzer(VersetzerState.Idle), ExploreIds.ResonanceCore)),
        new LexiconPage("guide:gleitschirm", Lexicon.World, "Gleitschirm",
            LexiconPart.Text("Der Gleitschirm wird auf der Schulter getragen. Wer fällt und die Sprungtaste drückt, breitet ihn aus. Er fliegt in "
                + "Blickrichtung: nach unten sehen macht schneller und sinkt, nach oben sehen bremst und trägt kurz. Zu langsam sackt er durch. Noch "
                + "einmal die Sprungtaste, der Boden, Wasser oder eine Leiter schließen ihn."),
            LexiconPart.Text("Bei mäßigem Sinken gibt es keinen Fallschaden; wer im Sturzflug aufschlägt, verletzt sich trotzdem. Den Bauplan gibt es in "
                + "den Krügen und beim Schatzsucher."),
            LexiconPart.Recipes(ExploreIds.Glider)),
    ];

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        GlideMsg.Number => GlideMsg.Read(r),
        GlideStateMsg.Number => GlideStateMsg.Read(r),
        ReadMapMsg.Number => ReadMapMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is GlideMsg glide) server.ExploreGlide(player, glide.On);
        else if (msg is ReadMapMsg) server.ExploreReadMap(player);
    }

    // ---------------- Server ----------------

    public override void Tick(GameServer server) => server.TickExplore();

    public override bool UseBlock(GameServer server, int player, Math.BlockPos pos, ushort block, bool sneak) => server.ExploreUse(player, pos, block, sneak);

    public override void PlayerJoined(GameServer server, int player) => server.ExploreJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.ExploreLeft(player);

    public override void PlayerDied(GameServer server, int player) => server.ExploreGlide(player, false);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveExplore();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadExplore(data);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveExplorePlayer(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadExplorePlayer(player, data);
}
