using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Game.Ui;
using Book = Selfcraft.Core.Help.Lexicon;

namespace Selfcraft.Game;

/// <summary>
/// Sprache. „English“ in <c>--only</c> stellt am Anfang um: Die übrigen Schritte laufen dann englisch, und am Ende stehen alle gezeigten Texte im Bericht, an denen noch etwas
/// deutsch ist (<c>deutsch.txt</c>). Schritt „LanguageLook“ schaltet im Hauptmenü und im Spiel um und misst, was die Übersetzung ein Bild kostet.
/// </summary>
public partial class Probe
{
    private static void UseEnglish() => GameSettings.Set(GameOptions.Language, 1);

    /// <summary>Ein Suchwort in der eingestellten Sprache: Gesucht wird in den Namen, die der Spieler sieht.</summary>
    private static string InTongue(string german, string english) => GameSettings.Language == GameLanguage.English ? english : german;

    /// <summary>Überall die Vorgabe, nur die Sprache bleibt die dieses Laufs.</summary>
    private void Defaults()
    {
        GameSettings.UseDefaults();
        if (Only is not null && Want("English")) UseEnglish();
    }

    /// <summary>So steht ein Text gerade auf dem Bildschirm; im Knoten selbst bleibt er deutsch.</summary>
    private static string Shown(Control c) => c switch
    {
        Button b => Seen(b, b.Text),
        Label l => Seen(l, l.Text),
        _ => AllBelow(c).OfType<Label>().First(l => l.IsVisibleInTree() && l.Text.Length > 0) is var l ? Seen(l, l.Text) : "",
    };

    /// <summary>Was der Knoten zeigt: Steht schon eine Übersetzung in ihm (Tabellen des Lexikons), wird sie nicht noch einmal übersetzt.</summary>
    private static string Seen(Node n, string text) => n.CanAutoTranslate() ? n.Atr(text) : text;

    private void NoteOpenTexts()
    {
        string[] open = [.. Phrasebook.English.Open.Order()];
        File.WriteAllLines(Path.Combine(_dir, "deutsch.txt"), open.Select(t => $"{t.Replace("\n", "\\n")}\n    {Phrasebook.English.Say(t).Replace("\n", "\\n")}"));
        Note($"Noch nicht ganz übersetzt: {open.Length} Texte, siehe deutsch.txt");

        // Reste, die keiner gezählt hat: Wörter, die in keiner Übersetzung vorkommen, in allem, was gezeigt oder gefragt wurde (Namen von Spielern und Welten stehen mit da)
        var words = new Vocabulary(PhraseFile.Embedded("en"));
        var asked = Phrasebook.English.Asked.ToList();
        string[] odd = [.. asked.Select(a => a.English).Concat(_english).Distinct().Select(t => (Text: t, Words: string.Join(", ", words.Strange(t)))).Where(t => t.Words.Length > 0)
            .OrderBy(t => t.Words, StringComparer.Ordinal).Select(t => $"[{t.Words}]  {Flat(t.Text)}")];
        File.WriteAllLines(Path.Combine(_dir, "reste.txt"), odd);
        // Zweimal übersetzt: Es wurde nach etwas gefragt, das selbst schon eine Übersetzung war („Stufe“ → „Tier“ → „Animal“). Manches Wort gibt es in beiden Sprachen, das zeigt erst das Lesen
        var from = asked.Where(a => a.English != a.German).ToLookup(a => a.English, a => a.German);
        string[] twice = [.. asked.Where(a => a.English != a.German && from.Contains(a.German)).Select(a => $"{Flat(string.Join(" / ", from[a.German]))} -> {Flat(a.German)} -> {Flat(a.English)}").Order(StringComparer.Ordinal)];
        File.WriteAllLines(Path.Combine(_dir, "doppelt.txt"), twice);
        Note($"Fremde Wörter in {odd.Length} von {asked.Count + _english.Count} Texten, siehe reste.txt; vielleicht zweimal übersetzt: {twice.Length}, siehe doppelt.txt");
    }

    /// <summary>Hauptmenü: mit den Knöpfen oben rechts hin und zurück.</summary>
    private async Task LanguageMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        await Seconds(0.5);
        var tongues = Below<Button>(menu.LanguageBoard).ToDictionary(b => b.Text);
        string[] german = Written(menu);
        Shot("s01_menue_deutsch");
        // Ohne gespeicherten Namen heißt der Spieler in jeder Sprache anders, wie beim allerersten Start
        string named = GameSettings.PlayerName;
        bool had = GameSettings.IsNamed;
        var field = AllBelow(menu).OfType<LineEdit>().First(e => e.IsVisibleInTree() && e.Text == named);
        GameSettings.ForgetName();
        field.Text = GameSettings.PlayerName;
        await Click(tongues["English"]);
        await Seconds(0.4);
        Shot("s02_menue_englisch");
        if (field.Text != "Player") Fail($"Ohne eigenen Namen steht auf Englisch „{field.Text}“ statt „Player“ da");
        string[] english = Written(menu);
        Note($"Hauptmenü: {string.Join(" | ", german)} -> {string.Join(" | ", english)}");
        if (!english.Contains("Settings") || Lang.Current != GameLanguage.English) Fail("Das Hauptmenü ist nicht englisch");
        await Click(tongues["Deutsch"]);
        await Seconds(0.4);
        if (!Written(menu).SequenceEqual(german)) Fail("Zurück auf Deutsch steht nicht dasselbe da wie vorher");
        if (field.Text != "Spieler") Fail($"Ohne eigenen Namen steht auf Deutsch „{field.Text}“ statt „Spieler“ da");
        if (had) GameSettings.PlayerName = named; // im Probelauf nur im Speicher
        field.Text = named;
        Shot("s03_menue_wieder_deutsch");

        // Die Tafel mit der Sprache liegt in jeder Bildgröße ganz im Bild, gleich weit vom Rand, auch nachdem das Bild größer oder kleiner wurde
        var window = GetWindow();
        var whole = window.Size;
        foreach (string tongue in new[] { "Deutsch", "English" })
        {
            await Click(tongues[tongue]);
            foreach (var size in new Vector2I[] { new(1024, 600), new(3840, 2160), new(1280, 720), new(1920, 1080), new(2560, 1440), whole })
            {
                window.Size = size;
                await Seconds(0.4);
                var (board, view) = (menu.LanguageBoard.GetGlobalRect(), menu.GetGlobalRect());
                Note($"  Tafel mit der Sprache, {tongue}, {size.X} × {size.Y}: {board}");
                if (Math.Abs(view.End.X - 16 - board.End.X) > 1 || board.Position.X < view.Position.X || tongues.Values.Any(b => !board.Encloses(b.GetGlobalRect()))) Fail($"Tafel mit der Sprache, {size}: {board} in {view}");
                Shot($"s04_tafel_{tongue}_{size.X}x{size.Y}");
            }
        }
        var world = menu.ShowNewWorld();
        await Seconds(0.4);
        Shot("s04_neue_welt_englisch");
        if (!AllBelow(world).OfType<LineEdit>().Any(e => e.Text == "New world")) Fail("Die neue Welt heißt auf Englisch nicht „New world“");
        world.Close();
        await Seconds(0.2);
        var figure = menu.OpenCharacter();
        await Seconds(0.4);
        Shot("s04_figur_englisch");
        figure.Finish(false);
        await Seconds(0.2);
        await Click(tongues["Deutsch"]);
        await Seconds(0.3);
    }

    private static string[] Written(Node top) => [.. AllBelow(top).OfType<Control>().Where(c => c is Button or Label && c.IsVisibleInTree()).Select(Shown).Where(t => t.Length > 0)];

    /// <summary>Im Spiel: über die Einstellungen umschalten, jedes große Fenster in beiden Sprachen, dabei die Bildzeiten.</summary>
    private async Task LanguageLook(GameSession s)
    {
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        (string Name, int Count)[] things = [("Kupferspitzhacke", 1), ("Feuersteinbeil", 1), ("Fackel", 24), ("Eichenbretter", 64), ("Fladenbrot", 4), ("Kochtopf", 1), ("Lederharnisch", 1), ("Tonklumpen", 12)];
        for (int i = 0; i < things.Length; i++)
            if (ItemNamed(things[i].Name) is var id and not 0) s.Server!.SetSlotForTest("Probe", i, new ItemStack(id, things[i].Count));
        await Seconds(1);

        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        bool wasEnglish = Lang.Current == GameLanguage.English;
        foreach (var language in new[] { GameLanguage.German, GameLanguage.English, GameLanguage.German })
        {
            await SwitchInGame(s, language);
            string end = language == GameLanguage.German ? "deutsch" : "englisch";
            var close = await Frames(120, _ => { });
            var walk = await Frames(120, _ => s.Player.Body.Yaw += 0.01);
            s.SetInventoryOpen(true);
            await Seconds(0.6);
            var inventory = await Frames(200, _ => { });
            Shot("s10_inventar_" + end);
            string inInventory = AskAll(s.InventoryScreen);
            string[] looks = ["Kupfer", "Topf", "Bogen", "", "Eisen", "Pot", ""];
            var search = await Frames(looks.Length * 6, k => { if (k % 6 == 0) s.InventoryScreen.SearchForProbe(looks[k / 6]); });
            s.SetInventoryOpen(false);
            s.OpenLexicon(null);
            await Seconds(0.8);
            var lexicon = await Frames(200, _ => { });
            var pages = Book.Pages.Where((_, i) => i % 37 == 0).Take(30).ToList();
            var turn = await Frames(pages.Count * 8, k => { if (k % 8 == 0) s.LexiconScreen.ShowPage(pages[k / 8].Id); });
            s.LexiconScreen.ShowPage("guide:erdbau");
            await Seconds(0.5);
            string inLexicon = AskAll(s.LexiconScreen);
            Shot("s11_lexikon_" + end);
            s.CloseLexicon();
            Note($"{end}: Spiel {Ms(close)}, drehen {Ms(walk)}, Inventar {Ms(inventory)}, darin suchen {Ms(search)}, Lexikon {Ms(lexicon)}, blättern {Ms(turn)}");
            Note($"  alle sichtbaren Texte nachschlagen: Inventar {inInventory}, Lexikon {inLexicon}");
        }
        DisplayServer.WindowSetVsyncMode(sync);
        PhraseCost();
        await SwitchInGame(s, GameLanguage.English);
        await EnglishTalk(s);
        await EnglishFight(s);
        await SwitchInGame(s, wasEnglish ? GameLanguage.English : GameLanguage.German);

        static string Ms((double Mean, double Longest) t) => $"{t.Mean:0.00}/{t.Longest:0.0} ms";
    }

    /// <summary>Pausenmenü, Einstellungen, oberste Zeile: Das Fenster selbst steht sofort in der anderen Sprache.</summary>
    private async Task SwitchInGame(GameSession s, GameLanguage language)
    {
        s.SetPaused(true);
        await Seconds(0.3);
        var screen = s.Pause.OpenSettings();
        await Seconds(0.3);
        var row = screen.Row(GameOptions.Language);
        if (row.At != (int)language)
        {
            long from = Stopwatch.GetTimestamp();
            row.Step((int)language - row.At);
            await Frame();
            Note($"Umschalten auf {language}: {Stopwatch.GetElapsedTime(from).TotalMilliseconds:0} ms für das Bild danach");
        }
        await Seconds(0.3);
        Shot($"s05_einstellungen_{(language == GameLanguage.German ? "deutsch" : "englisch")}");
        if (Lang.Current != language) Fail($"Die Sprache ist nicht {language}");
        s.SetPaused(false);
        await Seconds(0.2);
    }

    /// <summary>Mehr kann die Übersetzung ein Bild nicht kosten: jeden sichtbaren Text einmal nachschlagen. Anders als die Bildzeit hängt das nicht vom Rest des Spiels ab.</summary>
    private static string AskAll(Node window)
    {
        const int rounds = 200;
        string[] texts = [.. AllBelow(window).OfType<Control>().Where(c => c.IsVisibleInTree()).Select(c => c switch { Button b => b.Text, Label l => l.Text, _ => "" }).Where(t => t.Length > 0)];
        foreach (string t in texts) Lang.Say(t);
        long from = Stopwatch.GetTimestamp();
        for (int k = 0; k < rounds; k++)
            foreach (string t in texts) Lang.Say(t);
        return $"{texts.Length} in {Stopwatch.GetElapsedTime(from).TotalMilliseconds / rounds:0.000} ms";
    }

    /// <summary>Alle Gegenstände wie beim Zeigen, einmal ungemerkt und einmal gemerkt. Dreimal mit frischem Buch: Der kleinste Wert je Text ist seiner, der Rest sind Pausen des Spiels.</summary>
    private void PhraseCost()
    {
        string[] texts = [.. ItemRegistry.All.Select(d => ItemRegistry.Describe(new ItemStack(d.Id, 1)))];
        long before = GC.GetTotalMemory(true), from = Stopwatch.GetTimestamp();
        var book = new Phrasebook(PhraseFile.Embedded("en"));
        double load = Stopwatch.GetElapsedTime(from).TotalMilliseconds, longest = 0, all = 0;
        double[] own = [.. texts.Select(_ => double.MaxValue)];
        foreach (var fresh in new[] { book, new Phrasebook(PhraseFile.Embedded("en")), new Phrasebook(PhraseFile.Embedded("en")) })
            for (int i = 0; i < texts.Length; i++)
            {
                from = Stopwatch.GetTimestamp();
                fresh.Say(texts[i]);
                double ms = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                (own[i], longest) = (Math.Min(own[i], ms), Math.Max(longest, ms));
            }
        all = own.Sum();
        from = Stopwatch.GetTimestamp();
        foreach (string t in texts) book.Say(t);
        double again = Stopwatch.GetElapsedTime(from).TotalMicroseconds / texts.Length;
        Note($"Phrasenbuch: laden {load:0} ms, {(GC.GetTotalMemory(true) - before) / 1048576.0:0.0} MB mit {texts.Length} Gegenständen; erstes Mal {1000 * all / texts.Length:0} Tausendstel ms, längstens {own.Max():0.0} ms (mit Pausen des Spiels {longest:0.0} ms); danach {again:0.00} Tausendstel ms");
        GC.KeepAlive(book);
    }

    /// <summary>Chat, Hilfe und ein Schild auf Englisch.</summary>
    private async Task EnglishTalk(GameSession s)
    {
        foreach (string line in new[] { "/help", "/time noon", "/weather clear", "/rule hunger", "/map", "/give copper_pickaxe", "/temp" }) s.Client.SendChat(line);
        await Seconds(1);
        s.Hud.AddChat(ChatKind.Player, "Birk: Ton, Stein und Kupfer liegen am Fluss.");
        await Seconds(0.3);
        Shot("s20_chat_englisch");
        // Die Schritte an der Waffenbank, aus vielen Stücken zusammengesetzt
        s.OpenLexicon(Book.ItemPageId(ItemIds.Musket));
        await Seconds(0.8);
        s.LexiconScreen.ScrollToCardsForProbe();
        await Seconds(0.3);
        Shot("s21_waffenbank_englisch");
        s.CloseLexicon();
        await Seconds(0.3);
        if (Written(s.Hud).Any(t => t.Contains("clay", StringComparison.OrdinalIgnoreCase))) Fail("Was ein Spieler schreibt, darf nicht übersetzt werden");
    }

    /// <summary>Kampf auf Englisch: Rüstungsteil, Schwert, Speer und Schild unter der Maus, danach die Artikel mit Raubtieren und Eisbär, zur Rüstung und zu den Haufen, jeder bis zum Ende.</summary>
    private async Task EnglishFight(GameSession s)
    {
        (ushort Id, string Name)[] things =
        [
            (ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron), "kette"), (Metals.Tool(Metal.Iron, MetalTool.Sword), "schwert"),
            (ItemIds.FlintSpear, "speer"), (Shields.Of(Metal.Iron, ShieldSize.Round), "schild"),
        ];
        s.Server!.ClearInventoryForTest("Probe");
        for (int i = 0; i < things.Length; i++) s.Server.SetSlotForTest("Probe", i, new ItemStack(things[i].Id, 1));
        var window = GetWindow();
        var whole = window.Size;
        var pack = s.InventoryScreen;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.6);
            s.SetInventoryOpen(true);
            await Seconds(0.6);
            foreach (var (id, name) in things)
            {
                pack.ProbeMouse = pack.SlotCenterForProbe(id) ?? throw new Exception($"{name} in keinem Feld");
                await Until(() => pack.HoveredItem == id && pack.TooltipForProbe.Length > 0, 3, $"Text zu {name}");
                await Seconds(0.3);
                if (!pack.GetViewport().GetVisibleRect().Grow(1).Encloses(pack.TooltipRectForProbe)) Fail($"Englischer Text zu {name} ragt aus dem Bild: {pack.TooltipRectForProbe}");
                Note($"  {name}, {size.X}: {Flat(pack.TooltipForProbe)}");
                Shot($"s22_kampf_{name}_{size.X}");
            }
            pack.ProbeMouse = null;
            s.SetInventoryOpen(false);
            foreach (string page in new[] { "kampf", "ruestung", "boden" })
            {
                s.OpenLexicon("guide:" + page);
                await Seconds(0.6);
                int part = 0;
                do
                {
                    await Seconds(0.2);
                    if (s.LexiconScreen.Overflow() is { } over) Fail($"Lexikon englisch, {page}: {over}");
                    Shot($"s23_{page}_{part++}_{size.X}");
                }
                while (part < 10 && s.LexiconScreen.ScrollForProbe(520));
                s.CloseLexicon();
                await Seconds(0.3);
            }
        }
        window.Size = whole;
        await Seconds(0.4);
    }
}
