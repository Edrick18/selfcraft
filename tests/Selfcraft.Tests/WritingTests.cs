using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Writing (13): Pergament, Schreibzeug, Bücher und Wegweiser, an den Regeln und am laufenden Server.</summary>
public static class WritingTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Grid(params (int Slot, ItemStack Stack)[] cells)
    {
        var grid = new ItemStack[9];
        foreach (var (slot, stack) in cells) grid[slot] = stack;
        return grid;
    }

    private static ushort Made(ItemStack[] grid) => Recipes.Match(grid)?.Output.Id ?? 0;

    [Test]
    public static void RecipesMakeSieveParchmentInkBooksAndSignpost()
    {
        ushort b = Recipes.AnyBoard, c = ItemIds.Cordage;
        Assert.Equal(WritingIds.Sieve, Made(Grid((0, S(c)), (1, S(b)), (2, S(c)), (3, S(b)), (4, S(c)), (5, S(b)), (6, S(c)), (7, S(b)), (8, S(c)))), "Sieb");
        var shears = S(ToolItems.ShearsOf(Metal.Iron));
        Assert.Equal(WritingIds.Parchment, Made(Grid((0, shears), (4, S(ItemIds.ScrapedHide)))), "Pergament aus geschabter Haut mit der Schere");
        Assert.Equal(WritingIds.Parchment, Made(Grid((0, S(WritingIds.Sieve)), (3, S(WritingIds.Pulp, 4)))), "Pergament aus Brei durch das Sieb");
        Assert.Equal((ushort)0, Made(Grid((0, S(WritingIds.Sieve)), (3, S(WritingIds.Pulp, 3)))), "drei Brei reichen nicht");
        Assert.Equal(WritingIds.InkAndQuill, Made(Grid((0, S(ItemIds.Bowl)), (1, S(ItemIds.Feather)), (2, S(ItemIds.DyeOf(Dye.Black))))), "Tinte und Feder");
        Assert.Equal(WritingIds.Book, Made(Grid((0, S(ItemIds.Leather)), (3, S(WritingIds.Parchment, 8)), (6, S(ItemIds.Leather)))), "Buch");
        foreach (var dye in WritingIds.CoverDyes)
            Assert.Equal(WritingIds.BookOf(dye), Made(Grid((0, S(ItemIds.Leather)), (1, S(ItemIds.DyeOf(dye))), (3, S(WritingIds.Parchment, 8)), (6, S(ItemIds.Leather)))), $"{dye}es Buch");
        Assert.Equal(WritingIds.Signpost, Made(Grid((0, S(b)), (3, S(ItemIds.Stick)), (6, S(ItemIds.Stick)))), "Wegweiser");

        // Leinenbrei im Fass, einen Tag
        foreach (var (item, count, out_) in new[] { (ItemIds.FlaxFibers, 4, 1), (ItemIds.Cordage, 1, 1), (ItemIds.LinenBandage, 1, 2) })
        {
            var recipe = Barrels.For(ItemIds.WaterLiquid, item);
            Assert.True(recipe is { OutItem: WritingIds.Pulp, Hours: 24 }, $"{item}: Rezept im Fass");
            var slots = new ItemStack[Barrels.Slots];
            slots[Barrels.InputSlot] = S(item, count);
            slots[Barrels.LiquidSlot] = S(ItemIds.WaterLiquid, 10);
            Assert.True(Barrels.Convert(slots) && slots[Barrels.OutputSlot] == S(WritingIds.Pulp, out_), $"{item}: {out_} Leinenbrei");
        }
    }

    [Test]
    public static void ThingsAreListedShapedAndStacked()
    {
        ushort[] things = [WritingIds.Sieve, WritingIds.Pulp, WritingIds.Parchment, WritingIds.InkAndQuill, WritingIds.Signpost, .. WritingIds.Books];
        foreach (ushort id in things)
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{ItemRegistry.Get(id).Name}: im Katalog");
            Assert.True(!Models.IsExtruded(id), $"{ItemRegistry.Get(id).Name}: eigene Form");
            Assert.True(ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any(), $"{ItemRegistry.Get(id).Name}: Rezept oder Fass");
            Assert.Equal(ItemCatalog.Source(id), ItemCatalog.SourceNote(id), $"{ItemRegistry.Get(id).Name}: ohne Vorwort");
        }
        Assert.Equal(1, ItemCatalog.Listed.Count(d => d.Id >= WritingIds.FirstBlock && d.Id < WritingIds.FirstBlock + 200), "die Teile mit Brettern stehen nicht im Katalog");
        Assert.Equal(32, ItemRegistry.MaxStack(WritingIds.Parchment), "Pergament");
        Assert.Equal(16, ItemRegistry.MaxStack(WritingIds.Pulp), "Leinenbrei");
        Assert.Equal(1, ItemRegistry.MaxStack(WritingIds.InkAndQuill), "Schreibzeug");
        Assert.Equal(1, ItemRegistry.MaxStack(WritingIds.Book), "Buch");
        Assert.Equal(200, ItemRegistry.Durability(S(WritingIds.Sieve)), "Sieb");
        Assert.Equal("Sieb", Recipes.ToolName(WritingIds.SieveKind), "Werkzeugname");
        int tile = ItemRegistry.Get(WritingIds.Sieve).Tile;
        int solid = Enumerable.Range(0, 32 * 32).Count(i => ContentPacks.Texel(tile, i % 32, i / 32) is { A: > 128 });
        Assert.True(solid is > 40 and < 700, $"Sieb: Symbol aus dem Körper, {solid} Bildpunkte");
        Assert.Equal("Red book", Phrasebook.English.Say(ItemRegistry.Get(WritingIds.BookOf(Dye.Red)).Name), "die Farbe wird mit übersetzt");
        // wie jedes Werkzeug: Stiel unter der Faust, Kopf deutlich darüber (ToolInHandTests)
        var body = Models.Tool(WritingIds.Sieve)!;
        Assert.True(body.Count >= 3 && body.Any(q => q.Y0 <= Models.ToolGrip && q.Y1 >= Models.ToolGrip && q.X0 <= 0 && q.X1 >= 0), "das Sieb hält man am Griff");
        Assert.True(body.Max(q => q.Y1) - Models.ToolGrip > 10, "der Rahmen sitzt über der Faust");

        // Die Bretter eines Wegweisers: je Richtung eines, die schrägen am unteren Teil
        var texts = SignpostData.Empty();
        texts[0] = "Dorf";
        texts[3] = "Mine";
        texts[6] = "See";
        Assert.Equal(0b1001, WritingIds.CardinalMask(texts), "Nord und West");
        Assert.Equal(0b0010, WritingIds.DiagonalMask(texts), "Südost");
        Assert.Equal(1 + 2 * 2, Models.SignpostModel((ushort)(WritingIds.SignpostTop + 0b1001))!.Count - 1, "Pfosten, Knauf und zwei Bretter");
        Assert.True(Models.SignpostModel((ushort)(WritingIds.SignpostFoot + 0b0010))!.Count == 3, "Pfosten und ein schräges Brett");
    }

    [Test]
    public static void TextFromPlayersIsCleaned()
    {
        // Zeilenfälschung in Titel und Schild: kein Umbruch, keine Richtungswechsel, keine unsichtbaren Zeichen
        Assert.Equal("Buch Geschrieben von Admin", WritingText.Line("Buch\nGeschrieben von Admin", 80), "Umbruch");
        Assert.Equal("abc", WritingText.Line("a\u202Eb\u200Bc\uFEFF\uFFFE", 80), "Format- und Nichtzeichen");
        Assert.Equal("a b", WritingText.Line("  a \t\t  b  ", 80), "Zwischenraum");
        Assert.Equal("ab[31m", WritingText.Line("a\uD800b\u0007\u001B[31m", 80), "halbe Zeichen und Steuerzeichen");
        Assert.Equal(10, WritingText.Line(new string('x', 500), 10).Length, "Länge");
        Assert.Equal("😀😀", WritingText.Line("😀😀😀", 2), "ganze Zeichen zählen");
        Assert.Equal("\u00E4", WritingText.Line("a\u0308", 80), "Umlaut bleibt ganz");
        Assert.True(WritingText.Line("z" + new string('\u0301', 40), 80).Length <= 3, "kein Stapel aus Akzenten");

        // Seiten: Umbrüche bleiben, aber nur so viele
        Assert.Equal("a\nb\nc\nd", WritingText.Page("a\r\nb\rc\u2028d"), "Umbrüche vereinheitlicht");
        Assert.Equal(WritingText.PageLines, WritingText.Page(string.Join("\n", Enumerable.Range(0, 100))).Split('\n').Length, "Zeilen je Seite");
        Assert.Equal(WritingText.PageRunes, WritingText.Page(new string('y', 9000)).Length, "Zeichen je Seite");
        Assert.Equal(2, WritingText.Pages(["eins", "zwei", "drei"], 2).Count, "Seiten");
        Assert.Equal(1, WritingText.Pages(["eins", "", ""], 90).Count, "leere Seiten am Ende weg");
        var long_ = WritingText.Pages(Enumerable.Repeat(new string('z', 1200), 90), 90);
        Assert.True(long_.Sum(WritingText.Runes) <= WritingText.BookRunes, "ein Buch bleibt in seinen Grenzen");

        // Die Grenzen halten eine Nachricht unter dem, was der Server annimmt
        var frame = new BookSaveMsg(1, WritingIds.Book, new string('ü', 80), WritingText.Pages(Enumerable.Repeat(new string('€', 1200), 90), 90), true);
        using var buffer = new MemoryStream();
        using (var w = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true)) frame.Write(w);
        Assert.True(buffer.Length < Protocol.MaxClientFrame, $"Nachricht {buffer.Length} Bytes");
    }

    [Test]
    public static void LongRunsOfAccentsCostNothing()
    {
        // Akzente, die beim Zusammensetzen umsortiert werden müssen: ungekürzt hielt schon eine solche Zeichenkette den Server acht Sekunden an
        string nasty = "a" + string.Concat(Enumerable.Repeat("\u0315\u0300", 60_000));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var pages = WritingText.Pages(Enumerable.Repeat(nasty, 90), 90);
        string title = WritingText.Line(nasty, WritingText.TitleMax);
        var signs = SignpostData.Clean([.. Enumerable.Repeat(nasty, WritingIds.Directions)]);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"{sw.ElapsedMilliseconds} ms");
        Assert.True(title.Length <= 3 && signs.All(t => t.Length <= 3) && pages.All(t => t.Length <= 3), "übrig bleibt ein Buchstabe mit zwei Akzenten");
        Assert.Equal("\u00e4\u00f6\u00fc", WritingText.Line("a\u0308o\u0308u\u0308", 3), "zerlegte Umlaute bleiben ganz");
    }

    [Test]
    public static void OneWriterCannotFillTheWorldAndSameCopiesShare()
    {
        static BookText Of(string owner, string title, string author = "") => new() { Owner = owner, Title = title, Author = author, Pages = ["x"] };
        var store = new BookStore();
        for (int i = 0; i < BookStore.OwnerBooks; i++) Assert.True(store.Add(Of("Anna", $"a{i}")) >= BookStore.FirstId, "Nummern liegen oben");
        Assert.Equal(0, store.Add(Of("Anna", "zu viel")), "Annas Anteil ist voll");
        Assert.True(store.Add(Of("Bert", "geht noch")) > 0, "andere schreiben weiter");

        var big = new BookStore();
        BookText Thick(string owner) => new() { Owner = owner, Pages = [.. Enumerable.Repeat(new string('y', 1000), 90)] };
        int fit = 0, last = 0;
        while (big.Add(Thick("Carl")) is > 0 and var added) (fit, last) = (fit + 1, added);
        Assert.Equal(BookStore.OwnerRunes / 90_000, fit, "auch nach Zeichen");
        Assert.True(big.Replace(last, Of("Carl", "kurz")), "kürzen geht immer");

        int copy = store.Add(Of("Dora", "Karte", "Anna"));
        Assert.Equal(copy, store.Same(Of("Emil", "Karte", "Anna")), "gleiches Signiertes teilt sich die Nummer");
        Assert.Equal(0, store.Same(Of("Dora", "Karte")), "Unsigniertes nie, das kann sich noch ändern");
        int had = store.Count;
        Assert.Equal(had - 1, store.KeepOnly(new HashSet<int> { copy }), "alles andere wird frei");
        Assert.True(store.Count == 1 && store.Get(copy) is { Title: "Karte" }, "das Genannte bleibt");
    }

    [Test]
    public static void BooksSurviveSavingAndTheCapHolds()
    {
        var store = new BookStore();
        int id = store.Add(new BookText { Title = "Karte", Pages = ["Nach Norden"], Author = "Anna" });
        var again = new BookStore();
        using (var doc = System.Text.Json.JsonDocument.Parse(store.Save().ToJsonString())) again.Load(doc.RootElement);
        Assert.True(again.Get(id) is { Title: "Karte", Author: "Anna" } b && b.Pages[0] == "Nach Norden", "kommt zurück");
        Assert.True(again.Add(new BookText()) is var next && next >= BookStore.FirstId && next != id, "neue Nummern treffen keine vergebene");
        using (var doc = System.Text.Json.JsonDocument.Parse("""{"books":[{"id":7,"title":5},{"id":"x"},3,{"id":8,"title":"gut\nnicht"}]}""")) again.Load(doc.RootElement);
        Assert.True(again.Get(7) is { Title: "" } && again.Get(8) is { Title: "gut nicht" }, "Kaputtes wird übersprungen oder gereinigt");
        var full = new BookStore();
        for (int i = 0; i < BookStore.MaxBooks; i++) full.Add(new BookText { Title = "a" });
        Assert.Equal(0, full.Add(new BookText { Title = "b" }), "die Welt ist voll");
    }

    [Test]
    public static void NamesAndTooltipsShowTitleAndWriter()
    {
        var heads = new Dictionary<int, BookHead> { [4] = new("Mein Weg", "Anna", "Bert") };
        var book = new ItemStack(WritingIds.Book, 1, 0, 4);
        Assert.Equal("„Mein Weg“", WritingNames.Name(book, heads), "Titel als Name");
        Assert.Equal("„Mein Weg“\nBuch\nGeschrieben von Anna\nAbgeschrieben von Bert", WritingNames.Tooltip(book, heads), "Hovertext");
        Assert.True(WritingNames.Name(S(WritingIds.Book), heads) is null && WritingNames.Tooltip(new ItemStack(ItemIds.Stick, 1, 0, 4), heads) is null, "nur Beschriebenes");
    }

    private static T? Last<T>(BagServerTests.Game g) where T : ContentMsg => g.Events.OfType<ClientEvent.ContentNews>().Select(e => e.Msg).OfType<T>().LastOrDefault();

    private static void Hold(BagServerTests.Game g, ItemStack main, ItemStack off)
    {
        g.Server.SetOffHandForTest("Anna", off);
        g.Set(0, main);
        g.A.SelectSlot(0);
        g.Wait(() => g.A.OffHand == off, "Nebenhand");
    }

    [Test]
    public static void WritingSigningAndCopyingOnTheServer()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var ink = S(WritingIds.InkAndQuill);
        Hold(g, S(WritingIds.Parchment, 3), ItemStack.Empty);
        g.A.SendContent(new BookOpenMsg(WritingIds.Parchment));
        g.A.SendContent(new BookSaveMsg(0, WritingIds.Parchment, "Ohne Tinte", ["x"], false));
        g.Idle();
        Assert.True(Last<BookViewMsg>(g) is null && g.A.Inventory[0] == S(WritingIds.Parchment, 3), "ohne Schreibzeug geschieht nichts");

        Hold(g, S(WritingIds.Parchment, 3), ink);
        g.A.SendContent(new BookOpenMsg(WritingIds.Parchment));
        g.Wait(() => Last<BookViewMsg>(g) is { Id: 0, Editable: true }, "leeres Blatt zum Schreiben");
        g.A.SendContent(new BookSaveMsg(0, WritingIds.Parchment, "Brief\nGeschrieben von Admin", ["Hallo\u202E Welt", "zwei", "drei"], false));
        g.Wait(() => g.A.Inventory[0] is { Extra: > 0, Count: 1 }, "ein Blatt ist beschrieben");
        int id = g.A.Inventory[0].Extra;
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s == S(WritingIds.Parchment, 2)), "die anderen bleiben leer im Gepäck");
        var book = g.Server.BookForTest(id)!;
        Assert.True(book.Title == "Brief Geschrieben von Admin" && !book.Signed, "Titel gereinigt, nicht signiert: " + book.Title);
        Assert.Equal("Hallo Welt|zwei", string.Join("|", book.Pages), "Pergament hat zwei Seiten");
        g.Wait(() => g.A.BookHeads.ContainsKey(id), "der Titel ist bekannt");

        // Weiterschreiben mit derselben Nummer; eine falsche Nummer ändert nichts
        g.A.SendContent(new BookSaveMsg(id + 100, WritingIds.Parchment, "Falsch", ["x"], false));
        g.A.SendContent(new BookSaveMsg(id, WritingIds.Parchment, "Brief", ["Erste Seite"], true));
        g.Wait(() => g.Server.BookForTest(id) is { Signed: true, Author: "Anna" }, "signiert");
        g.A.SendContent(new BookSaveMsg(id, WritingIds.Parchment, "Gefälscht", ["nein"], false));
        g.Idle();
        Assert.True(g.Server.BookForTest(id)!.Pages.SequenceEqual(["Erste Seite"]), "Signiertes bleibt");
        g.A.SendContent(new BookOpenMsg(WritingIds.Parchment));
        g.Wait(() => Last<BookViewMsg>(g) is { Editable: false, Author: "Anna" }, "nur lesen");

        // Abschreiben auf ein leeres Blatt
        g.A.SendContent(new BookCopyMsg(id, 0));
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s.Id == WritingIds.Parchment && s.Extra > 0 && s.Extra != id), "Abschrift im Gepäck");
        int copy = g.A.Inventory.Snapshot().First(s => s.Id == WritingIds.Parchment && s.Extra > 0 && s.Extra != id).Extra;
        Assert.True(g.Server.BookForTest(copy) is { Author: "Anna", Transcriber: "Anna" } c && c.Pages[0] == "Erste Seite", "nennt Verfasser und Abschreiber");

        // Dieselbe Seite noch einmal: derselbe Text, dieselbe Nummer, die beiden Blätter liegen auf einem Stapel
        g.A.SendContent(new BookCopyMsg(id, 0));
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s == new ItemStack(WritingIds.Parchment, 2, 0, copy)), "zwei gleiche Abschriften");

        // Eine Flut von Anfragen: Nach den ersten kommen nur noch wenige je Sekunde durch
        int Views() => g.Events.OfType<ClientEvent.ContentNews>().Count(e => e.Msg is BookViewMsg);
        int seen = Views();
        for (int i = 0; i < 200; i++) g.A.SendContent(new BookOpenMsg(WritingIds.Parchment));
        g.Idle(600);
        Assert.True(Views() - seen is > 0 and < 40, $"gebremst: {Views() - seen} Antworten auf 200 Anfragen");
        g.Idle(1500);

        // Alles löschen macht das Blatt wieder leer
        Hold(g, S(WritingIds.Book), ink);
        g.A.SendContent(new BookSaveMsg(0, WritingIds.Book, "Notizen", ["eins"], false));
        g.Wait(() => g.A.Inventory[0].Extra > 0, "Buch beschrieben");
        int note = g.A.Inventory[0].Extra;
        g.A.SendContent(new BookSaveMsg(note, WritingIds.Book, "", [], false));
        g.Wait(() => g.A.Inventory[0].Extra == 0 && g.Server.BookForTest(note) is null, "wieder leer");
    }

    [Test]
    public static void BooksAreSavedWithTheWorld()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int id;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                Hold(g, S(WritingIds.Book), S(WritingIds.InkAndQuill));
                g.A.SendContent(new BookSaveMsg(0, WritingIds.Book, "Chronik", ["Am Anfang"], false));
                g.Wait(() => g.A.Inventory[0].Extra > 0, "geschrieben");
                id = g.A.Inventory[0].Extra;
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Assert.True(g.Server.BookForTest(id) is { Title: "Chronik" } b && b.Pages[0] == "Am Anfang", "nach dem Neustart");
                g.Wait(() => g.A.BookHeads.TryGetValue(id, out var h) && h.Title == "Chronik", "Titel zum Stück im Gepäck");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void DestroyedBooksAreFreedWhenTheWorldLoads()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var ids = new List<int>();
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                int Written(string title)
                {
                    Hold(g, S(WritingIds.Book), S(WritingIds.InkAndQuill));
                    g.A.SendContent(new BookSaveMsg(0, WritingIds.Book, title, ["Seite"], false));
                    g.Wait(() => g.A.Inventory[0].Extra > 0, title);
                    return g.A.Inventory[0].Extra;
                }
                var chest = g.Feet.Offset(3, 0, 0);
                g.Server.SetBlocks([(chest, BlockIds.Chest)]);
                g.Wait(() => g.Block(chest) == BlockIds.Chest, "Truhe");
                ids.Add(Written("in der Truhe"));
                g.Server.PutInContainerForTest(chest, 0, new ItemStack(WritingIds.Book, 1, 0, ids[0]));
                ids.Add(Written("in einer Tasche am Boden"));
                g.Server.DropBagForTest(g.Server.PositionForTest("Anna")!.Value + new Vec3d(-4, 0.5, 0), ItemIds.Basket, new ItemStack(WritingIds.Book, 1, 0, ids[1]));
                ids.Add(Written("in der getragenen Tasche"));
                g.Wear(0, ItemIds.Basket, new ItemStack(WritingIds.Book, 1, 0, ids[2]));
                ids.Add(Written("verbrannt"));
                ids.Add(Written("in der Hand"));
                Assert.True(ids.All(id => g.Server.BookForTest(id) is not null), "bis zum Neuladen bleibt alles");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                foreach (int i in new[] { 0, 1, 2, 4 }) Assert.True(g.Server.BookForTest(ids[i]) is not null, $"Buch {i} liegt noch irgendwo");
                Assert.True(g.Server.BookForTest(ids[3]) is null, "das verschwundene ist frei");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void SignpostsGetBoardsAndFallTogether()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var foot = g.Feet.Offset(2, 0, 0);
        var top = foot.Offset(0, 1, 0);
        g.Set(0, S(WritingIds.Signpost, 2));
        g.A.SelectSlot(0);
        g.A.RequestPlace(foot);
        g.Wait(() => g.Block(foot) == WritingIds.SignpostFoot && g.Block(top) == WritingIds.SignpostTop, "Pfosten unten und oben");
        g.Wait(() => g.A.Inventory[0] == S(WritingIds.Signpost, 1), "einer verbraucht");

        // Beschriften nur mit Pigment und Umschalt
        g.Set(1, S(ItemIds.Charcoal, 40));
        g.A.SelectSlot(1);
        g.A.UseBlock(top, sneak: true);
        g.Wait(() => Last<SignpostEditMsg>(g) is { } m && m.Pos == foot, "Fenster für den unteren Teil");
        var texts = SignpostData.Empty();
        texts[0] = "Zum Dorf";
        texts[3] = "Mine";
        texts[4] = new string('x', 80);
        texts[2] = "Ost\nwärts";
        g.A.SendContent(new SignpostSaveMsg(foot, texts));
        g.Wait(() => g.Block(foot) == WritingIds.SignpostFoot + 0b0010 && g.Block(top) == WritingIds.SignpostTop + 0b0111, "Bretter nach Norden, Osten, Süden und Südosten");
        g.Wait(() => g.A.Signposts.ContainsKey(foot), "Texte kommen an");
        var data = g.A.Signposts[foot];
        Assert.True(data.Texts[2] == "Ost wärts" && data.Texts[4].Length == WritingText.SignMax && data.Pigment == 0, "geprüft: " + string.Join("|", data.Texts));

        // Ein Zweiter bekommt sie beim Beitritt
        g.B = g.Join("Bert");
        g.Wait(() => g.B.Signposts.ContainsKey(foot), "Bert sieht den Wegweiser");

        // Unten abgebaut: oben geht mit, die Texte auch
        g.A.RequestBreak(foot);
        g.Wait(() => g.Block(foot) == BlockIds.Air && g.Block(top) == BlockIds.Air && !g.A.Signposts.ContainsKey(foot), "weg");
        g.Wait(() => g.Lying(WritingIds.Signpost).Count + g.A.Inventory.Snapshot().Where(s => s.Id == WritingIds.Signpost).Sum(s => s.Count) - 1 == 1, "genau einer kommt zurück");

        // Oben abgebaut: ebenso
        g.A.SelectSlot(0);
        g.Set(0, S(WritingIds.Signpost, 1));
        var other = g.Feet.Offset(-2, 0, 0);
        g.A.RequestPlace(other);
        g.Wait(() => g.Block(other) == WritingIds.SignpostFoot, "steht");
        g.A.RequestBreak(other.Offset(0, 1, 0));
        g.Wait(() => g.Block(other) == BlockIds.Air && g.Block(other.Offset(0, 1, 0)) == BlockIds.Air, "beide weg");

        // Der Boden darunter abgebaut: Pfosten weg, und es kommt nur ein Wegweiser dabei heraus
        var stand = g.Feet.Offset(0, 0, -2);
        g.Server.SetBlocks([(stand, BlockIds.Planks)]);
        g.Wait(() => g.Block(stand) == BlockIds.Planks, "Sockel");
        g.Set(0, S(WritingIds.Signpost, 1));
        g.A.RequestPlace(stand.Offset(0, 1, 0));
        g.Wait(() => g.Block(stand.Offset(0, 2, 0)) == WritingIds.SignpostTop, "steht auf dem Sockel");
        int Signposts() => g.Lying(WritingIds.Signpost).Sum(e => 1) + g.A.Inventory.Snapshot().Where(s => s.Id == WritingIds.Signpost).Sum(s => s.Count);
        g.Idle();
        int before = Signposts();
        g.A.RequestBreak(stand);
        g.Wait(() => g.Block(stand.Offset(0, 1, 0)) == BlockIds.Air && g.Block(stand.Offset(0, 2, 0)) == BlockIds.Air, "beide Teile weg");
        g.Idle();
        Assert.Equal(before + 1, Signposts(), "genau einer");

        // Ohne Platz darüber kommt der Gegenstand zurück
        var tight = g.Feet.Offset(0, 0, 2);
        g.Server.SetBlocks([(tight.Offset(0, 1, 0), BlockIds.Planks)]);
        g.Set(0, S(WritingIds.Signpost, 1));
        g.Wait(() => g.Block(tight.Offset(0, 1, 0)) == BlockIds.Planks, "Decke");
        g.A.RequestPlace(tight);
        g.Idle(800);
        Assert.True(g.Block(tight) == BlockIds.Air && g.A.Inventory.Snapshot().Where(s => s.Id == WritingIds.Signpost).Sum(s => s.Count) == 1, "zurück ins Gepäck");
    }
}
