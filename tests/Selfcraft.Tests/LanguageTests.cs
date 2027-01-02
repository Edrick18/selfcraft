using System.Text.RegularExpressions;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Players;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Deutsch bleibt die Quelle, Englisch entsteht beim Zeigen (<see cref="Phrasebook"/>).</summary>
public static class LanguageTests
{
    private static Phrasebook Book(params (string German, string English)[] phrases) =>
        new([.. phrases.Select(p => new Phrase(p.German.EndsWith(']') ? PhraseFile.Extra : "test", p.German, p.English)), .. PhraseFile.Embedded("en").Where(p => p.Area is PhraseFile.Proper or PhraseFile.Units)]);

    private static void Says(Phrasebook book, string german, string english)
    {
        Assert.Equal(english, book.Say(german), german);
        Assert.True(book.Knows(german), $"„{german}“ gilt als ganz übersetzt");
    }

    [Test]
    public static void GermanStaysExactlyAsItIs()
    {
        Assert.Equal(GameLanguage.German, Lang.Current, "ohne Zutun");
        foreach (var d in ItemRegistry.All) Assert.True(ReferenceEquals(d.Name, Lang.Say(d.Name)), $"{d.Name}: derselbe Text, nicht einmal eine Abschrift");
    }

    [Test]
    public static void SentencesAreTakenApartAndPutTogetherInEnglish()
    {
        var book = Book(("Kupfer", "Copper"), ("spitzhacke", "pickaxe"), ("Eiche", "Oak"), ("{0} (Stufe {1})", "{0} (tier {1})"), ("Mindestens {0}", "At least {0:a}"), ("Amboss", "Anvil"),
            ("{0}. {1}, Jahr {2}", "{1} {0}, Year {2}"), ("Mai", "May"), ("{0} ist beigetreten.", "{0!} has joined."), ("{0} Tage", "{0} {0?day|days}"), ("noch {0}", "{0} left"),
            ("Treppe aus {0}", "{0} stairs"), ("Eichenholz", "Oak wood"), ("leer", "empty"), ("Braucht {0}", "Needs {0}"), ("Von Hand", "By hand"), ("schneller mit {0}", "faster with {0:a}"), ("{0}Es fehlt {1} {2}.", "{0}Missing {1} {2}."), ("3 da. ", "3 there. "),
            ("kurzer", "short"), ("schwerer", "heavy"), ("Stück ", "Slice of "), ("-Rabenschnabel", "-war pick"), ("Visier", "Visor"), ("Visier [Waffe]", "Sights"), ("Platz", "Slot"),
            ("Ohne {0} geht es nicht.", "It does not work without {0@Waffe}."), ("Taschen\\neinlagern", "Store\\nbags"),
            ("{0} aus {1}", "{1} {0}"), ("dann {0}", "then {0}"), ("aus", "off"), ("{0} ist {1}.", "{0} is {1}."), ("Ein Dach aus Blech auf Trägern. Es hält {0} Tage", "A roof of sheet metal on beams. It lasts {0} {0?day|days}"),
            ("Der Regen läuft außen daran ab.", "The rain runs off on the outside."), ("{0} Gebaut wird es am Amboss.", "{0} It is built at the anvil."));
        Says(book, "Kupferspitzhacke", "Copper pickaxe");
        Says(book, "Mindestens Kupferspitzhacke (Stufe 2)", "At least a copper pickaxe (tier 2)");
        Says(book, "Mindestens Amboss", "At least an anvil");
        Says(book, "1. Mai, Jahr 1", "May 1, Year 1");
        Says(book, "noch 1 Tage", "1 day left");
        Says(book, "noch 2,5 Tage", "2.5 days left");
        Says(book, "Treppe aus Eichenholz", "Oak wood stairs");
        Says(book, "Leer", "Empty");
        // Eine Lücke darf leer sein, Eigenschaften stehen vor dem Namen, und ein Wort kann zwei Bedeutungen haben
        Says(book, "Es fehlt 1 Amboss.", "Missing 1 anvil.");
        Says(book, "3 da. Es fehlt 1 Amboss.", "3 there. Missing 1 anvil.");
        Says(book, "Kurzer schwerer Amboss", "Short heavy anvil");
        Says(book, "Stück Amboss", "Slice of anvil");
        Says(book, "Kupfer-Rabenschnabel", "Copper war pick");
        Says(book, "Visier", "Visor");
        Assert.Equal("Sights", book.Say("Visier", "Waffe"), "an der Waffe");
        Assert.Equal("Visor", book.Say("Visier", "Anderswo"), "ohne eigenen Eintrag wie sonst");
        Says(book, "Ohne Visier geht es nicht.", "It does not work without sights.");
        Says(book, "Platz|Visier", "Slot|Visor");
        Says(book, "Taschen\neinlagern", "Store\nbags");
        Says(book, "Braucht Treppe aus Eichenholz, Amboss und Kupferspitzhacke", "Needs oak wood stairs, anvil and copper pickaxe");
        Says(book, "Von Hand · schneller mit Kupferspitzhacke", "By hand · faster with a copper pickaxe");
        Says(book, "12.000 l", "12,000 l");
        Says(book, "2 Amboss", "2 anvil");
        Says(book, "Amboss +2,5 %", "Anvil +2.5%");
        Says(book, "Kupferspitzhacke (Treppe aus Eichenholz (Stufe 2))", "Copper pickaxe (oak wood stairs (tier 2))");
        Says(book, "3 × Amboss\nLeer", "3 × Anvil\nEmpty");
        // Was in Klammern hinter einem Namen steht, bleibt dahinter, auch wenn der Name sich umstellt
        Says(book, "Amboss aus Kupfer (3/4)", "Copper anvil (3/4)");
        Says(book, "2 × Amboss aus Kupfer", "2 × Copper anvil");
        Says(book, "2 × Amboss aus Kupfer, dann Amboss (Leer)", "2 × Copper anvil, then anvil (empty)");
        // Ein Komma in einer Klammer trennt nicht, was draußen aufgezählt ist
        Says(book, "Amboss (Kupfer, Eiche), Kupferspitzhacke (Leer)", "Anvil (copper, oak), copper pickaxe (empty)");
        // Sätze stehen zu zweit, einzeln oder hinter einer Lücke in den Dateien
        Says(book, "Ein Dach aus Blech auf Trägern. Es hält 3 Tage. Der Regen läuft außen daran ab. Gebaut wird es am Amboss.",
            "A roof of sheet metal on beams. It lasts 3 days. The rain runs off on the outside. It is built at the anvil.");
        // Was ein Spieler sich ausgedacht hat, bleibt, auch wenn es ein deutsches Wort ist
        Says(book, "Eiche ist beigetreten.", "Eiche has joined.");
        // Unbekanntes bleibt deutsch, der Rest nicht
        Assert.Equal("Needs Windfahne", book.Say("Braucht Windfahne"), "ein Wort fehlt");
        Assert.Equal("Die Windfahne klemmt.", book.Say("Die Windfahne klemmt."), "alles fehlt");
        Assert.True(!book.Knows("Braucht Windfahne") && !book.Knows("Die Windfahne klemmt."), "und das merkt man");
    }

    /// <summary>Beispiel 1: ein Gegenstand mit Zustand.</summary>
    [Test]
    public static void AnItemReadsInEnglish()
    {
        var book = Phrasebook.English;
        ushort pickaxe = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
        string german = ItemRegistry.Describe(new ItemStack(pickaxe, 1, 5));
        Assert.Equal("Copper pickaxe", book.Say(ItemRegistry.Get(pickaxe).Name), "Name");
        Assert.True(book.Knows(german), german);
    }

    /// <summary>Manche Fenster setzen Stücke der Zustandszeile selbst um; die stehen nicht im Quelltext, sondern in <c>von_hand.txt</c>.</summary>
    [Test]
    public static void WhatWindowsRewriteReadsInEnglish()
    {
        var book = Phrasebook.English;
        Says(book, "Garen 85 %", "Cooking 85%"); // am Feld heißt „Garen“ „Cook“
        Says(book, "Gebläsekraft: 3 erzeugt, 2,5 gebraucht", "Blower power: 3 produced, 2.5 needed");
        foreach (string text in new[] { "kein Platz", "leerer Kochtopf fehlt", "Kohle oder Holzkohle fehlt", "Kohle, Holzkohle oder Torf fehlt", "Brennstoff fehlt", $"{ItemRegistry.Get(ItemIds.Bread).Name} fehlt" })
            foreach (string place in new[] { "in der Kiste", "in den Vorräten" })
                Assert.True(book.Knows($"{text} {place}"), $"{text} {place}");
        // Die Karte unter dem Temperaturband beginnt jede Zeile groß
        Says(book, "Wartet: Möhre fehlt in den Vorräten, kein Platz in den Vorräten", "Waiting: Carrot is missing from the supplies, no room in the supplies");
        Says(book, "Noch 3 Spielstunden Glut", "Embers for 3 more game hours");
        Says(book, "Zu wenig Zinn für Bronze\nBlasebalg: doppelt so schnell", "Too little tin for bronze\nBellows: twice as fast");
        Says(book, "Zu viel Zinn für Bronze", "Too much tin for bronze");
        Says(book, "Bronze nicht mit anderem Metall mischen", "Do not mix bronze with other metals");
    }

    /// <summary>Was in den Dateien klein beginnt, geht auch am Anfang einer Zeile auf, wo es groß steht. Kurze wie „die {0}“ und „ab {0}“ stehen nur mitten im Satz und in Tabellen.</summary>
    [Test]
    public static void SmallPatternsAreFoundAtTheStartOfALineToo()
    {
        var book = Phrasebook.English;
        var lost = new List<string>();
        int seen = 0;
        foreach (var p in PhraseFile.Embedded("en").Where(p => p.English is not null && p.German.Contains('{') && !p.German.EndsWith(']') && char.IsLower(p.German[0])))
            foreach (string value in new[] { "3", "Amboss" })
            {
                string small = Regex.Replace(p.German.Trim().Replace("\\n", "\n"), @"\{\d+\}", value), large = char.ToUpperInvariant(small[0]) + small[1..];
                if (!book.Knows(small) || Regex.Replace(p.German, @"\{\d+\}", "").Count(char.IsLetter) <= 3) continue;
                seen++;
                if (!book.Knows(large)) lost.Add(large);
            }
        Assert.True(seen > 100, $"nur {seen} Texte geprüft");
        Assert.True(lost.Count == 0, $"{lost.Count} nicht gefunden: {string.Join(" | ", lost.Take(8))}");
    }

    /// <summary>Beispiel 2: eine Seite des Lexikons mit gerechneten Zahlen.</summary>
    [Test]
    public static void ALexiconPageReadsInEnglish()
    {
        var book = Phrasebook.English;
        var page = Lexicon.Find("guide:erdbau")!;
        var open = new List<string>();
        foreach (string text in page.Parts.Where(p => p.Kind != PartKind.See).SelectMany(p => p.Lines).SelectMany(l => l.Split('|')).Prepend(page.Title))
        {
            if (!book.Knows(text)) open.Add(text);
        }
        Assert.True(open.Count == 0, $"nicht übersetzt: {string.Join(" | ", open)}");
    }

    /// <summary>Beispiel 3: Der Server schickt jedem dasselbe, jeder liest es in seiner Sprache.</summary>
    [Test]
    public static void ServerMessagesReadInEnglishWithNamesUntouched()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft_lang_" + Guid.NewGuid().ToString("N"));
        var server = new GameServer(MechanicsTests.Options(dir));
        try
        {
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var heard = new List<string>();
            using var ton = GameClient.Connect("127.0.0.1", server.Port, "Ton", TimeSpan.FromSeconds(10)); // heißt wie ein deutsches Wort
            Assert.Eventually(() => heard.Any(t => t.StartsWith("Ton ")), () => { anna.Poll(e => { if (e is ClientEvent.Chat c) heard.Add(c.Text); }); ton.Poll(_ => { }); }, "Meldung vom Server");
            string news = heard.First(t => t.StartsWith("Ton "));
            Assert.Equal("Ton ist beigetreten.", news, "über das Netz deutsch");
            Assert.Equal("Ton has joined.", Phrasebook.English.Say(news), "gezeigt englisch");
        }
        finally
        {
            server.Stop();
            Directory.Delete(dir, true);
        }
    }

    private static IEnumerable<string?> Looked()
    {
        ItemStack none = ItemStack.Empty, egg = new(ItemIds.Egg, 1), fertile = new(ItemIds.FertileEgg, 1), dough = new(ItemIds.Dough, 1), wood = new(ItemIds.Firewood, 3);
        foreach (var eggs in new ItemStack[][] { [none], [egg], [fertile], [egg, fertile, fertile], [fertile, fertile], [egg, egg] }) yield return HandFed.ContentText(BlockIds.Henbox, eggs);
        yield return HandFed.ContentText(BlockIds.Trough, [new(ItemIds.Wheat, 5)]);
        foreach (var view in new HearthView[] { new(true, true, 1210, 33, 2, 0), new(false, true, 210, 15, 0, 0), new(false, false, 90, 0, 0, 0) })
        {
            var oven = new ItemStack[HearthView.OvenState + 1];
            (oven[0], oven[1], oven[HearthView.OvenWood], oven[HearthView.OvenState]) = (dough, new(ItemIds.Loaf, 2), wood, view.Marker(BlockIds.ClayOven));
            yield return HearthView.OvenText(oven);
            var bloomery = new ItemStack[HearthView.BloomeryState + 1];
            (bloomery[HearthView.Ore], bloomery[HearthView.Coal], bloomery[HearthView.Bloom], bloomery[HearthView.BloomeryState]) = (new(ItemIds.IronOreChunk, 40), new(ItemIds.Charcoal, 2), new(ItemIds.Bloom, 2), view.Marker(BlockIds.Bloomery));
            yield return HearthView.BloomeryText(bloomery);
            var forge = new ItemStack[HearthView.ForgeState + 1];
            (forge[HearthView.ForgePiece], forge[HearthView.ForgeContent], forge[HearthView.ForgeFuel], forge[HearthView.ForgeState]) = (new(Metals.Ingot(Metal.Iron), 2), new(ItemIds.IronOreChunk, 40), new(ItemIds.Charcoal, 12), view.Marker(BlockIds.Forge));
            yield return HearthView.ForgeText(forge);
        }
    }

    /// <summary>Alles, was das Spiel an festen Texten hat: Namen, Zeilen zu Gegenständen, Seiten des Lexikons.</summary>
    private static IEnumerable<(string Area, string Text)> Shown()
    {
        foreach (var d in ItemRegistry.All)
        {
            yield return ("Namen", d.Name);
            foreach (string line in ItemRegistry.Describe(new ItemStack(d.Id, 1)).Split('\n')) yield return ("Beschreibung", line);
        }
        foreach (var b in BlockRegistry.All.Where(b => b is not null)) yield return ("Blöcke", b.Name);
        foreach (var r in Recipes.All) yield return ("Rezepte", r.InputText);
        foreach (var p in ItemCatalog.Processes().Where(p => p.Note.Length > 0)) yield return ("Vermerke", p.Note);
        foreach (var p in ItemCatalog.Processes()) yield return ("Stationen", $"{p.StationName}: {p.Verb}");
        foreach (var feature in Enum.GetValues<Feature>())
            foreach (string text in Appearance.ChoicesOf(feature).Select(c => c.Name).Append(Appearance.NameOf(feature))) yield return ("Figur", text);
        foreach (var r in WorldRules.All)
            foreach (string text in r.Choices.Select(c => c.Text).Append(r.Name).Append(r.Hint)) yield return ("Regeln", text);
        foreach (var o in GameOptions.All)
            foreach (string text in o.Steps.Select(s => s.Text).Append(o.Name).Append(o.Hint)) yield return ("Einstellungen", text);
        // Fässer: jede Zutat in jeder Flüssigkeit, zu wenig, genug und zu viel, auch angehalten
        foreach (ushort item in Barrels.All.Select(r => r.Item).Distinct())
            foreach (ushort liquid in Barrels.All.Select(r => r.Liquid).Append(ItemIds.WaterLiquid).Distinct())
                foreach (var (items, liters, done) in new[] { (1, 1, 0.0), (1, 3, 0.5), (7, 1, 0), (8, 5, 0.5), (64, 50, 0) })
                {
                    var slots = new ItemStack[Barrels.Slots];
                    slots[Barrels.InputSlot] = new ItemStack(item, items);
                    if (liquid != 0) slots[Barrels.LiquidSlot] = new ItemStack(liquid, liters);
                    yield return ("Fässer", Barrels.BrewText(slots, done));
                }
        // Pilze: alles, was es zu ihnen zu lesen gibt, ehe man einen gegessen hat und danach
        foreach (var lore in new[] { ShroomLore.Of(11), ShroomLore.Of(11).Blind })
            foreach (var (where, text) in ShroomLeakTests.AllTexts(lore))
                if (where.StartsWith("Zucht von ") || where is "Lexikon guide:pilze" or "Lexikon guide:pilzzucht" || Mushrooms.All.Any(m => where == $"Gegenstand {m.Key}" || where == $"Herkunft und Nutzen {m.Key}"))
                    foreach (string line in text.Split('\n'))
                        if (!line.StartsWith("guide:") && !line.StartsWith("item:")) yield return ("Pilze", line);
        // Was beim Anschauen unter Nest, Trog, Ofen und Esse steht, aus Zahlen und Namen zusammengesetzt
        foreach (string line in Looked().OfType<string>().SelectMany(t => t.Split('\n'))) yield return ("Angeschaut", line);
        // Sträucher: jede Stufe und jeder Zustand, die Eigenschaften einzeln, mit einem halben, einem und mehreren Tagen oder Monaten
        foreach (var kind in BerryBushes.Kinds)
            foreach (var stage in Enum.GetValues<BushStage>())
                foreach (var health in Enum.GetValues<BushHealth>())
                    foreach (var (length, warmer) in new[] { (0.5f, 0f), (1f, 3f), (4f, 0f) })
                    {
                        var traits = (BushTraits)(1 << ((int)health + 4 * (length > 1 ? 1 : 0)));
                        foreach (string line in BerryBushes.InfoText(BerryBushes.BlockOf(kind, stage, health), new(default, length, health, traits, health != BushHealth.Poor, length, warmer)).Split('\n'))
                            yield return ("Sträucher", line);
                    }
        foreach (var page in Lexicon.Pages)
        {
            yield return ("Lexikon", page.Title);
            foreach (string line in page.Parts.Where(p => p.Kind != PartKind.See).SelectMany(p => p.Lines)) yield return ($"Lexikon, {page.Category}", line);
        }
    }

    [Test]
    public static void NothingShownStaysGerman()
    {
        var book = Phrasebook.English;
        var open = Shown().Where(t => t.Text.Length > 0).Distinct().Where(t => !book.Knows(t.Text)).GroupBy(t => t.Area).ToList();
        Assert.True(open.Count == 0, $"noch deutsch: {string.Join("; ", open.Select(g => $"{g.Key} {g.Count()}: {string.Join(" | ", g.Take(6).Select(t => t.Text))}"))}");
    }

    [Test]
    public static void CountedThingsAreInThePlural()
    {
        var book = Phrasebook.English;
        foreach (var (german, english) in new[]
        {
            ("Im Tiegel: 40 Hämatitbrocken, 3 Kalk", "In the crucible: 40 hematite chunks, 3 lime"), ("Fertig: 2 Dinkelbrot", "Done: 2 spelt bread"), ("2 Leder", "2 leather"),
            ("Im Trog: 12 Kupferkiesklumpen", "In the trough: 12 chalcopyrite lumps"), ("Backt: Teig 40 %", "Baking: Dough 40%"), ("1 Eisenbarren", "1 iron ingot"),
        }) Assert.Equal(english, book.Say(german), german);
    }

    /// <summary>Hinter „nach“, „in“ und ähnlichem steht der dritte Fall („nach 9 Tagen“), und eins ist Einzahl.</summary>
    [Test]
    public static void DurationsAreInTheRightCase()
    {
        var bent = new Regex(@"\b(?:nach|in|seit|vor|mit|binnen)(?: (?:etwa|rund|gut|knapp|höchstens|mindestens|weiteren))? [\d.,]+ (?:Spieltage|Tage|Monate|Jahre)\b|(?<![\d.,])1 (?:Spieltagen?|Tagen?|Spielstunden|Stunden|Minuten|Sekunden|Monaten?)\b", RegexOptions.IgnoreCase);
        static string Skep(double days) => $"Leerer Korb: Bienen haben ihn entdeckt (12 Blumen), in etwa {BerryBushes.DaysText(days)} ziehen sie ein.";
        string[] running = [Dairy.CurdText(0), Dairy.CurdText(1 - 1 / Dairy.CurdHours), Skep(0.2), Skep(2.5)];
        string[] wrong = [.. Shown().Select(t => t.Text).Concat(running).Distinct().Where(t => bent.IsMatch(t))];
        Assert.True(wrong.Length == 0, $"{wrong.Length} falsch: {string.Join("; ", wrong.Take(6))}");
        Assert.True(bent.IsMatch("Nach 9 Tage über 5 °C") && bent.IsMatch("erwachsen in 1 Tagen") && !bent.IsMatch("bei 20 °C nur 8 Tage"), "die Suche selbst");

        var book = Phrasebook.English;
        foreach (var (german, english) in new[]
        {
            (running[0], "Curd in 72 game hours."), (running[1], "Curd in 1 game hour."),
            (running[2], "Empty skep: bees have found it (12 flowers) and will move in after about a day."), (running[3], "Empty skep: bees have found it (12 flowers) and will move in after about 3 days."),
            ("Lamm, Generation 2, gut genährt, erwachsen in 2,5 Tagen", "Lamb, generation 2, well fed, grown in 2.5 days"),
            ("Mutterschaf, Generation 1, mager, trächtig (wirft in 1 Tag), gibt Milch", "Ewe, generation 1, lean, pregnant (gives birth in 1 day), gives milk"),
            ("Mutterschaf, Generation 1, mager, 3/10 Portionen, Pause noch 1 Tag", "Ewe, generation 1, lean, 3/10 portions, still resting for 1 day"),
            ("Angoraziege, Generation 2, gut genährt, 0/10 Portionen.", "Angora goat, generation 2, well fed, 0/10 portions."), // so kommt es im Chat an
            ("Mutterschaf, Generation 1, mager, 3/10 Portionen, Pause noch 2 Tage.", "Ewe, generation 1, lean, 3/10 portions, still resting for 2 days."),
        }) Assert.True(book.Say(german).Equals(english, StringComparison.OrdinalIgnoreCase), $"„{german}“: „{book.Say(german)}“ statt „{english}“");
    }

    /// <summary>Liegt Verschiedenes beieinander am Boden, liest sich jedes Stück wie allein: „Schüssel, 2 × Gussform (Barren)“ ist nicht „Bowl, 2 × Mold (ingot)“.</summary>
    [Test]
    public static void ThingsOnTheGroundReadLikeEachAlone()
    {
        var book = Phrasebook.English;
        ushort[] things = [.. ItemRegistry.All.Select(d => d.Id).Where(id => GroundPiles.Layout(id).Spots > 0)];
        Assert.True(things.Length > 500, $"nur {things.Length} Dinge");
        string Name(ushort id) => book.Say(ItemRegistry.Get(id).Name);
        for (int i = 0; i < things.Length; i++)
        {
            ushort a = things[i], b = things[(i * 31 + 7) % things.Length], c = things[(i * 17 + 3) % things.Length];
            if (a == b || b == c || a == c) continue;
            string shown = BlockInfo.OnGround([new(a, 1), new(b, 2), new(c, 12)])!.Value.State, said = book.Say(shown), each = $"{Name(a)}, 2 × {Name(b)}, 12 × {Name(c)}";
            Assert.True(said.Equals(each, StringComparison.OrdinalIgnoreCase), $"„{shown}“: „{said}“ statt „{each}“");
        }
    }

    /// <summary>Kein Rest im Englischen: weder ein deutsches Wort noch eins, das es in keiner Übersetzung gibt und das nur aus falsch zusammengesetzten Stücken stammen kann.</summary>
    [Test]
    public static void NothingGermanIsLeftInsideEnglishTexts()
    {
        var words = new Vocabulary(PhraseFile.Embedded("en"));
        Assert.Equal("Blowerk", string.Join(", ", words.Strange("Blowerk raft: 25 of 20")), "falsch zusammengesetzt");
        Assert.Equal("und, Holz", string.Join(", ", words.Strange("Stone und Holz")), "deutsch geblieben");
        var odd = Shown().Select(t => t.Text).Concat(PhraseFile.Embedded("en").Where(p => p.English is not null && !p.German.Contains('{') && !p.German.EndsWith(']')).Select(p => p.German))
            .Where(t => t.Length > 0).Distinct().Select(t => (German: t, English: Phrasebook.English.Say(t))).Select(t => (t.German, t.English, Words: string.Join(", ", words.Strange(t.English))))
            .Where(t => t.Words.Length > 0).ToList();
        Assert.True(odd.Count == 0, $"{odd.Count} mit Resten: {string.Join(" | ", odd.Take(12).Select(t => $"[{t.Words}] {t.English[..Math.Min(90, t.English.Length)]}"))}");
    }

    /// <summary>Liest den Quelltext selbst: Ein neuer deutscher Text ohne englischen ist rot, auch wenn er in keiner Datei steht. <c>Selfcraft.Texts schreiben</c> trägt ihn ein.</summary>
    [Test]
    public static void EveryTextInTheSourceIsInTheFiles()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
        var table = new Texts.PhraseTable(root);
        Assert.True(table.Areas.Sum(a => table.TextsIn(a).Count) > 8000, "Texte im Quelltext gefunden");
        var missing = table.Areas.SelectMany(table.MissingIn).ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} ohne Englisch: {string.Join(" | ", missing.Take(8).Select(t => $"{t.File}:{t.Line} {t.Text}"))}");
        var unused = table.Unused().ToList();
        Assert.True(unused.Count == 0, $"{unused.Count} nicht mehr im Quelltext: {string.Join(" | ", unused.Take(8).Select(p => $"{p.Area}: {p.German}"))}");
    }

    /// <summary>
    /// Jeder Name eines Gegenstands liest sich auch zusammengesetzt wie ein Name: vorn groß, kein Wort zweimal hintereinander („Polar bear fur fur hood“), und was zusammengehört,
    /// steht zusammen („Red facing brick stairs“, nicht „red stairs facing bricks“).
    /// </summary>
    [Test]
    public static void EveryNameReadsLikeOne()
    {
        var wrong = new List<string>();
        foreach (string german in ItemRegistry.All.Select(d => d.Name).Distinct())
        {
            string name = Phrasebook.English.Say(german);
            // „Kopf für Bronzeschaufel“ ist „Bronze shovel head“, nicht „Bronze head shovel“
            foreach (var (part, english) in new[] { ("Kopf für ", "head"), ("Klinge für ", "blade") })
                if (german.StartsWith(part, StringComparison.Ordinal) && name != $"{Phrasebook.English.Say(german[part.Length..])} {english}") wrong.Add($"{german}: {name}");
            if (char.IsLower(name[0]) && char.IsUpper(german[0]) || Regex.IsMatch(name, @"\b(\w{3,}) \1\b", RegexOptions.IgnoreCase) || Regex.IsMatch(name, @"\b(stairs|slab) \w|(shingles|tiles|bricks|planks) (slab|stairs)$")) wrong.Add($"{german}: {name}");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Namen: {string.Join(" | ", wrong.Take(12))}");
    }

    /// <summary>Jeder Text in den Dateien hat eine Übersetzung, und ihre Lücken passen.</summary>
    [Test]
    public static void EveryTextHasAnEnglishOne()
    {
        var all = PhraseFile.Embedded("en").Where(p => p.Area is not (PhraseFile.Proper or PhraseFile.Units or PhraseFile.Ignored)).ToList();
        Assert.True(all.Count > 8000, $"{all.Count} Texte eingebaut");
        var missing = all.Where(p => p.English is null).GroupBy(p => p.Area).ToList();
        Assert.True(missing.Count == 0, $"ohne Übersetzung: {string.Join("; ", missing.Select(g => $"{g.Key} {g.Count()}: {string.Join(" | ", g.Take(4).Select(p => p.German))}"))}");
        Assert.True(Phrasebook.English.Faults.Count == 0, string.Join("; ", Phrasebook.English.Faults.Take(10)));
        var umlauts = all.Where(p => p.English!.IndexOfAny([.. "äöüßÄÖÜ„"]) >= 0 && !p.German.Contains('[')).ToList();
        Assert.True(umlauts.Count == 0, $"deutsche Zeichen im Englischen: {string.Join(" | ", umlauts.Take(8).Select(p => p.English))}");
    }

    /// <summary>Jede Vorlage wird mit eingesetzten Werten wiedergefunden, auch wenn die Lücke am Anfang leer bleibt: „{0}Es fehlen {1} l {2}.“</summary>
    [Test]
    public static void EveryPatternIsFoundAgain()
    {
        var book = Phrasebook.English;
        var lost = new List<string>();
        foreach (var p in PhraseFile.Embedded("en").Where(p => p.English is not null && p.German.Contains('{') && !p.German.EndsWith(']')))
        {
            string german = p.German.Trim().Replace("\\n", "\n");
            string With(Func<int, string> value) => Regex.Replace(german, @"\{(\d+)\}", m => value(int.Parse(m.Groups[1].Value)));
            if (!new[] { With(_ => "Amboss"), With(_ => "3"), With(i => i % 2 == 0 ? "3" : "Amboss"), With(i => i % 2 == 0 ? "Amboss" : "3"), With(_ => "Kupfer") }.Any(t => book.Knows(t))) lost.Add(p.German);
        }
        Assert.True(lost.Count == 0, $"{lost.Count} nicht gefunden: {string.Join(" | ", lost.Take(8))}");
        Assert.Equal("3 l of water missing.", book.Say("Es fehlen 3 l Wasser."), "vorn leer");
        Assert.Equal("Paused: 3 l of water missing.", book.Say("Angehalten: Es fehlen 3 l Wasser."), "vorn gefüllt");
    }

    /// <summary>
    /// Zwei Stücke hintereinander geben dasselbe wie jedes für sich: „Topf B: Der Topf ist leer.“ darf nicht auf „{0} ist {1}.“ passen (das ist für „Anna ist verhungert.“), und
    /// „Im Fass ist schon {0}.“ nimmt nicht den Satz dahinter mit in die Lücke.
    /// </summary>
    [Test]
    public static void PiecesTogetherSayTheSameAsEachAlone()
    {
        var book = Phrasebook.English;
        string[] whole = [.. PhraseFile.Embedded("en").Where(p => p.English is not null && p.Area != PhraseFile.Extra && p.German is [_, _, .., '.'] && char.IsUpper(p.German[0]) && !p.German.Contains("\\n"))
            .Select(p => Regex.Replace(p.German, @"\{(\d+)\}", m => int.Parse(m.Groups[1].Value) % 2 == 1 ? "3" : "Amboss")).Where(t => book.Knows(t)).Distinct()];
        Assert.True(whole.Length > 2000, $"nur {whole.Length} Sätze");
        var wrong = new List<string>();
        for (int i = 0; i < whole.Length; i++)
        {
            string one = whole[i], before = whole[(i * 7 + 1) % whole.Length];
            Check("Topf B: " + one, "Pot B: " + book.Say(one));
            if (!char.IsAsciiDigit(before[^2])) Check($"{before} {one}", $"{book.Say(before)} {book.Say(one)}"); // hinter „… 3.“ kann auch ein Datum weitergehen
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} falsch: {string.Join("; ", wrong.Take(6))}");
        Assert.Equal("Anna starved to death.", book.Say("Anna ist verhungert."), "ein Spieler");

        void Check(string german, string english)
        {
            if (!book.Say(german).Equals(english, StringComparison.OrdinalIgnoreCase)) wrong.Add($"„{german}“: „{book.Say(german)}“ statt „{english}“");
        }
    }

    /// <summary>Kein fertiger Text darf auf zwei Vorlagen passen, die etwas Verschiedenes daraus machen.</summary>
    [Test]
    public static void NoTextFitsTwoPatternsWithDifferentMeaning()
    {
        var book = Phrasebook.English;
        var torn = new List<string>();
        foreach (string text in Shown().SelectMany(t => t.Text.Split('|', '\n')).Where(t => t.Length > 0).Distinct())
        {
            var ways = book.Ways(text);
            string said = book.Say(text);
            // Eine Vorlage mit weniger eigenen Buchstaben oder mehr Lücken ist die allgemeinere; gewählt wird die genauere, also zählen nur gleich genaue
            if (ways.Count > 1 && ways.FirstOrDefault(w => w.English != ways[0].English && Own(w.German) == Own(ways[0].German) && w.German.Count(c => c == '{') == ways[0].German.Count(c => c == '{')) is { German: not null } other)
                torn.Add($"„{text}“: „{said}“ oder über „{other.German}“ „{other.English}“");
        }
        Assert.True(torn.Count == 0, $"{torn.Count} zweideutig: {string.Join("; ", torn.Take(8))}");

        static int Own(string german) => german.Count(char.IsLetter);
    }

    /// <summary>
    /// Kein Text darf ein Bild aufhalten (Grenze: 4 ms). Gezählt wird statt gemessen, sonst hinge es am Rechner: so viele Stücke eines Textes sieht das Phrasenbuch an, bis es
    /// ihn hat. Rund 10 µs braucht eines.
    /// </summary>
    [Test]
    public static void NoTextTakesTooLongToFind()
    {
        var (most, text) = Shown().Select(t => t.Text).Where(t => t.Length > 0).Distinct().Select(t => (Phrasebook.English.Effort(t), t)).MaxBy(x => x.Item1);
        Assert.True(most <= 400, $"{most} Stücke für „{text}“");
    }

    /// <summary>
    /// Wie <see cref="CraftingTests.ComposedTextsHaveCleanSeams"/>, nur auf Englisch: kein doppeltes Satzzeichen, hinter „. “ fängt ein Satz groß an, hinter „; also “ geht er
    /// klein weiter (außer mit einem Namen, der überall groß steht).
    /// </summary>
    [Test]
    public static void SeamsAreCleanInEnglishToo()
    {
        var book = Phrasebook.English;
        var doubled = new Regex(@"\.[;,:]|(?<!\.)\.\.(?!\.)|[;,:] ?[;,:.]");
        var small = new Regex(@"(?<!\b(?:approx|incl|max|min|mil|etc|e\.g|i\.e))\. \p{Ll}");
        var big = new Regex(@"[;,] also (?!Mediterranean|Dagestan)\p{Lu}\p{Ll}");
        var wrong = new List<string>();
        void Check(string where, string german)
        {
            string text = book.Say(german);
            foreach (var seam in new[] { doubled, small, big })
                if (seam.Match(text) is { Success: true } m) wrong.Add($"{where}: „{text[Math.Max(0, m.Index - 30)..Math.Min(text.Length, m.Index + 30)]}“");
        }
        foreach (var d in ItemCatalog.Listed)
        {
            Check(d.Name, ItemCatalog.Source(d.Id));
            Check(d.Name, ItemCatalog.SourceNote(d.Id));
            Check($"{d.Name}, Verwendung", ItemCatalog.OtherUses(d.Id));
        }
        foreach (var p in ItemCatalog.Processes()) Check($"{ItemRegistry.Get(p.Output).Name}, Verfahren", p.Note);
        foreach (var page in Lexicon.Guides)
            foreach (string line in page.Parts.SelectMany(p => p.Lines)) Check(page.Title, line);
        Assert.True(wrong.Count == 0, $"{wrong.Count} Texte mit falscher Naht: {string.Join("; ", wrong.Take(12))}");
        Assert.True(book.Say(ItemCatalog.Source(ItemIds.RawFillet)).Contains(". Also from a whole fish"), book.Say(ItemCatalog.Source(ItemIds.RawFillet)));
        Assert.True(book.Say(ItemCatalog.Source(ItemIds.Thorn)).Contains(". Also loot from monsters"), book.Say(ItemCatalog.Source(ItemIds.Thorn)));
    }

    /// <summary>Gesucht wird in dem, was dasteht, und Deutsch bekommt danach wieder genau seine Texte.</summary>
    [Test]
    public static void TheLexiconIsSearchedInTheLanguageShown()
    {
        string pickaxe = Lexicon.ItemPageId(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        string[] german = [.. Lexicon.Search("spitzhacke").Select(p => p.Id)];
        Assert.True(german.Contains(pickaxe) && !Lexicon.Search("copper pickaxe").Any(), "auf Deutsch");
        try
        {
            Lang.Use(GameLanguage.English);
            Assert.True(Lexicon.Search("copper pickaxe").Any(p => p.Id == pickaxe), "auf Englisch");
            Assert.Equal("Sights", Lexicon.Say(Lexicon.Find("guide:umbauen")!, "Visier"), "im Artikel über Waffen");
            Assert.Equal("Visor", Lang.Say("Visier"), "am Helm");
        }
        finally { Lang.Use(GameLanguage.German); }
        Assert.True(Lexicon.Search("spitzhacke").Select(p => p.Id).SequenceEqual(german), "wieder auf Deutsch");
    }

    /// <summary>Was die Lexikonseite als Namen im Befehl zeigt, nimmt /rule auch an: „leben“ hieß dort „lives“, im Befehl aber „life“.</summary>
    [Test]
    public static void TheRulePageNamesWhatTheCommandTakes()
    {
        var page = Lexicon.Pages.First(p => p.Id == "guide:regeln");
        int live = 0;
        foreach (var rule in WorldRules.All.Where(r => r.Live))
        {
            string shown = Phrasebook.English.Say($"{rule.Name}|{rule.Key}|{rule.Hint}", page.Id).Split('|')[1].Trim();
            Assert.Equal(rule.Key, WorldRules.Find(shown)?.Key, $"/rule {shown}");
            Assert.True(!shown.Contains(' '), $"„{shown}“ ist für einen Befehl ein Wort zu viel");
            live++;
        }
        Assert.True(live > 10, $"nur {live} Regeln");
        Assert.Equal("Lives: 2.", Phrasebook.English.Say("Leben: 2."), "Antwort im Chat");
        Assert.Equal("Lives: unlimited.", Phrasebook.English.Say("Leben: unbegrenzt."), "Antwort im Chat");
    }

    [Test]
    public static void CommandsAndRulesTakeEnglishWords()
    {
        Assert.Equal("hunger", WorldRules.Find("hunger")!.Key, "gleiches Wort");
        Assert.Equal("feuer", WorldRules.Find("fire")?.Key, "Regel auf Englisch");
        Assert.Equal(1.0, WorldRules.Find("feuer")!.Match("on")!.Value, "an");
        ushort pickaxe = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
        Assert.Equal(pickaxe, ItemRegistry.Find("copper_pickaxe")!.Id, "/give copper_pickaxe");
        Assert.Equal(pickaxe, ItemRegistry.Find("Kupferspitzhacke")!.Id, "/gib Kupferspitzhacke");
    }
}
