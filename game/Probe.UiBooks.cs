using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Book = Selfcraft.Core.Help.Lexicon;

namespace Selfcraft.Game;

/// <summary>
/// Lexikon, große Karte, Markerfenster, Schildfenster und Bohrkern in allen Zuständen (Schritt „UiBooks“), je in zwei Bildgrößen, dazu die Schrift auf Schildern
/// in der Welt. Gemessen wird, wie lange Öffnen, Blättern und Suchen dauern.
/// </summary>
public partial class Probe
{
    private async Task UiBooks(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        await BookSigns(s, feet);
        await BookMarks(s, feet);

        var window = GetWindow();
        var whole = window.Size;
        var sync = DisplayServer.WindowGetVsyncMode();
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
            await Seconds(1);
            string end = $"_{size.X}";
            await BookPages(s, end);
            await BookMap(s, feet, end);
            await BookSmall(s, feet, end);
            await BookBoards(s, feet, end);
            DisplayServer.WindowSetVsyncMode(sync);
        }
        window.Size = whole;
        await Seconds(0.3);
    }

    // ---------------- Messen ----------------

    /// <summary>So lange dauert ein gewöhnliches Bild gerade, und das längste der vier Bilder ab <paramref name="act"/>; Millisekunden.</summary>
    private async Task<(double Usual, double Longest, double Paint)> BookCost(Action act)
    {
        var times = new List<double>();
        for (int k = 0; k < 6; k++)
        {
            long from = Stopwatch.GetTimestamp();
            await Frame();
            times.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        }
        times.Sort();
        double paint = PaintedBox.Work.Milliseconds, longest = 0;
        for (int k = 0; k < 4; k++)
        {
            long from = Stopwatch.GetTimestamp();
            if (k == 0) act();
            await Frame();
            longest = Math.Max(longest, Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        }
        return (times[times.Count / 2], longest, PaintedBox.Work.Milliseconds - paint);
    }

    private async Task BookTime(string what, Action act)
    {
        var (usual, longest, paint) = await BookCost(act);
        Note($"  {what}: längstes Bild {longest:0.0} ms (sonst {usual:0.0}), davon {paint:0.0} ms malen");
    }

    // ---------------- Lexikon ----------------

    private async Task BookPages(GameSession s, string end)
    {
        var book = s.LexiconScreen;
        void Check(string what)
        {
            if (book.Overflow() is { } over) Fail($"Lexikon, {what}: {over}");
        }
        async Task Picture(string name)
        {
            await Seconds(0.3);
            Check(name);
            Shot(name + end);
        }
        await BookTime("Lexikon öffnen, erstes Mal", () => s.OpenLexicon(Book.Guides[0].Id));
        await Picture("lexikon_01_start");
        s.CloseLexicon();
        await Seconds(0.2);
        await BookTime("Lexikon öffnen, wieder", () => s.OpenLexicon(null));

        // Jeder Artikel einmal und dann noch einmal: umblättern
        foreach (string round in new[] { "erste Runde", "zweite Runde" })
        {
            var costs = new List<(string Title, double Over, double Paint)>();
            foreach (var page in Book.Guides)
            {
                var (usual, longest, paint) = await BookCost(() => book.ShowPage(page.Id));
                costs.Add((page.Title, longest - usual, paint));
                Check(page.Title);
            }
            var worst = costs.OrderByDescending(c => c.Over).Take(3);
            Note($"  Umblättern, {round}, {costs.Count} Artikel: im Mittel {costs.Average(c => c.Over):0.0} ms über einem gewöhnlichen Bild, davon {costs.Average(c => c.Paint):0.0} ms malen; am längsten "
                 + string.Join(", ", worst.Select(c => $"{c.Title} {c.Over:0.0} ({c.Paint:0.0})")));
        }

        // Lange Artikel zum Lesen, Tabellen, Rezeptkarten, eine Gegenstandsseite
        foreach (var (page, name) in new[] { ("guide:karte", "02_absaetze"), ("guide:marker", "03_liste"), (BookLongest().Id, "04_laengster"), ("guide:bohrkern", "05_tabelle") })
        {
            if (Book.Find(page) is null) { Fail($"Artikel {page} fehlt"); continue; }
            book.ShowPage(page);
            await Picture("lexikon_" + name);
            for (int k = 1; k <= 2 && book.ScrollForProbe(520); k++) await Picture($"lexikon_{name}_{k}");
        }
        var cards = Book.Guides.First(p => p.Parts.Any(x => x.Kind == Core.Help.PartKind.Recipes && x.Ids.Any(id => ItemCatalog.RecipesFor(id).Any())));
        book.ShowPage(cards.Id);
        await Seconds(0.3);
        book.ScrollToCardsForProbe();
        await Picture("lexikon_06_rezepte");
        await BookTime("Gegenstandsseite", () => book.ShowPage(Book.ItemPageId(ItemIds.FlintAxe)));
        await Picture("lexikon_07_gegenstand");

        // Suche: viele Treffer, einer, keiner
        await BookTime("Suche „e“ (viele Treffer)", () => book.SearchForProbe("e"));
        await BookTime("Suche „ofen“", () => book.SearchForProbe("ofen"));
        await Picture("lexikon_08_suche");
        book.SearchForProbe("xyzxyz");
        await Picture("lexikon_09_nichts");
        book.SearchForProbe("");
        await Seconds(0.2);

        // Alle Gegenstände aufgeklappt, die Maus auf einer Zeile, ein Kurztext
        var list = Below<LexiconList>(book).First();
        var scroll = (ScrollContainer)list.GetParent();
        async Task Things()
        {
            int at = list.Rows.ToList().FindIndex(r => r.Page is null && r.Text == Book.Things);
            float row = list.Size.Y / list.Rows.Count;
            scroll.ScrollVertical = (int)(at * row);
            await Seconds(0.2);
            await MouseAt(list.GlobalPosition + new Vector2(80, (at + 0.5f) * row), MouseButton.Left);
        }
        int shown = book.EntriesShown;
        await Things();
        if (book.EntriesShown <= shown) Fail("Die Gegenstände klappen nicht auf");
        // dasselbe Füllen gemessen: Die Suche mit einem Leerzeichen zeigt die ganze Liste neu
        await BookTime($"Liste mit {book.EntriesShown} Einträgen füllen", () => book.SearchForProbe(" "));
        scroll.ScrollVertical = (int)(list.Rows.ToList().FindIndex(r => r.Page is null && r.Text == Book.Things) * list.Size.Y / list.Rows.Count);
        await MouseAt(scroll.GlobalPosition + new Vector2(90, 176));
        await Picture("lexikon_10_gegenstaende");
        await MouseAt(scroll.GlobalPosition + new Vector2(90, 176), MouseButton.Left);
        await Seconds(0.2);
        if (book.PageId is not { } picked || !picked.StartsWith("item:")) Fail($"Der Klick auf eine Zeile öffnet {book.PageId}");
        await Things();
        if (book.EntriesShown != shown) Fail("Die Gegenstände klappen nicht wieder zu");
        s.CloseLexicon();
        await Seconds(0.2);
    }

    /// <summary>Der Artikel mit dem meisten Text.</summary>
    private static Core.Help.LexiconPage BookLongest() => Book.Guides.MaxBy(p => p.Parts.Sum(x => x.Lines.Sum(l => l.Length)))!;

    // ---------------- Karte ----------------

    private async Task BookMarks(GameSession s, BlockPos feet)
    {
        foreach (var old in s.Client.Marks.ToArray()) { s.Client.RemoveMark(old); await Seconds(0.26); }
        // jedes Zeichen einmal, in seiner Farbe, dazu ein paar dunkle und helle
        int n = 0;
        foreach (var icon in MarkRules.Choices)
        {
            int col = n % 6, row = n / 6;
            string name = n == 2 ? "Tropfsteinhöhle hinter dem großen See" : MarkRules.Icons[(int)icon].Name;
            s.Client.AddMark(feet.X - 130 + col * 52, feet.Y, feet.Z - 78 + row * 52, name, MarkRules.ColorOf(icon), icon, n % 7 == 1);
            n++;
            await Seconds(0.26);
        }
        for (int i = 6; i < MarkRules.Colors.Length; i++)
        {
            s.Client.AddMark(feet.X - 150 + (i - 6) * 40, feet.Y, feet.Z + 110, MarkRules.Colors[i].Name, MarkRules.Colors[i].Rgb, i % 2 == 0 ? MarkIcon.Pin : MarkIcon.Home, false);
            await Seconds(0.26);
        }
        for (int gz = -2; gz <= 2; gz++)
        for (int gx = -3; gx <= 3; gx++)
        {
            var levels = new byte[OreScan.Kinds.Length];
            levels[(gx + 3) % levels.Length] = (byte)Math.Clamp(gz + 3, 0, OreTraces.MaxLevel);
            if (gx == 2) levels[1] = levels[2 % levels.Length] = 3;
            s.Server!.RecordSampleForTest("Probe", new OreSample(gx == 0 ? SampleSource.Pan : SampleSource.Hammer, feet.X + gx * 36 + 14, feet.Z + gz * 34 + 14, levels));
        }
        byte[] core = [.. Enumerable.Repeat(OreTraces.Unknown, OreScan.Kinds.Length)], deep = new byte[core.Length];
        (core[0], deep[0]) = (5, 23);
        s.Server!.RecordSampleForTest("Probe", new OreSample(SampleSource.Core, feet.X + 70, feet.Z - 100, core, deep));
        await Until(() => s.Client.Samples.Count > 0, 5, "die Proben kommen an");
    }

    private async Task BookMap(GameSession s, BlockPos feet, string end)
    {
        var map = s.MapScreen;
        bool color = s.Client.MapColor, samples = GameSettings.MapSamples;
        int part = GameSettings.MapWindow;
        async Task Picture(string name)
        {
            await Seconds(0.4);
            Shot("karte_" + name + end);
        }
        async Task Look(bool colored)
        {
            s.Client.SendChat(colored ? "/karte farbig" : "/karte pergament");
            await Until(() => s.Client.MapColor == colored, 5, "Aussehen der Karte");
        }
        async Task Samples(bool on)
        {
            if (GameSettings.MapSamples != on) await ClickOn(map.SamplesButtonForTest);
        }
        await BookTime("Karte öffnen, erstes Mal", () => s.SetMapOpen(true));
        map.SetZoom(2);
        await Seconds(0.6);
        for (double waited = 0; waited < 10 && !s.MapSheets.Complete; waited += 0.2) await Seconds(0.2);
        await Samples(false);
        await Picture("01_pergament");
        var cave = s.Client.Marks.First(m => m.Name.StartsWith("Tropfstein"));
        await MouseAt(OnMap(s, cave.X + 0.5, cave.Z + 0.5));
        await Picture("02_name");
        await Look(true);
        await MouseAt(new Vector2(3, 3));
        await Picture("03_farbig");
        await Samples(true);
        await MouseAt(OnMap(s, feet.X + 70.5, feet.Z - 99.5));
        await Picture("04_proben_farbig");
        await Look(false);
        await ClickOn(map.OreButtonForTest(1));
        await MouseAt(OnMap(s, feet.X + 2 * 36 + 14.5, feet.Z + 34 + 14.5));
        await Picture("05_proben_zinn");
        await ClickOn(map.OreButtonForTest(-1));
        await Samples(false);

        // Liste: Maus auf einer Zeile, Suche, nichts gefunden
        await MouseAt(map.MarkListForTest.GlobalPosition + new Vector2(60, 74));
        await Picture("06_liste");
        await ClickOn(map.MarkSearchForTest);
        await TypeText("wa");
        await Picture("07_suche");
        await Tap(Key.Escape);
        await Seconds(0.2);

        // Markerfenster: neu, bearbeiten mit Maus auf einem Zeichen
        await BookTime("Markerfenster öffnen", () => MapMouse(OnMap(s, feet.X + 20, feet.Z - 20), MouseButton.Right));
        MapMouse(OnMap(s, feet.X + 20, feet.Z - 20), MouseButton.Right, false);
        await Until(() => map.MarkWindowForTest is not null, 2, "das Markerfenster geht auf");
        await Picture("08_marker_neu");
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.TooltipText == "Gefahr"));
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.TooltipText == "Violett"));
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.ToggleMode));
        await MouseAt(Below<Button>(map.MarkWindowForTest!).First(x => x.TooltipText == "Bienen").GetGlobalRect().GetCenter());
        await Seconds(0.7); // bis der Kurztext da ist
        await Picture("09_marker_gewaehlt");
        await Tap(Key.Escape);
        await MouseAt(OnMap(s, cave.X + 0.5, cave.Z + 0.5), MouseButton.Right);
        await Until(() => map.MarkWindowForTest is not null, 2, "das Fenster zum Bearbeiten");
        await Picture("10_marker_bearbeiten");
        await Tap(Key.Escape);

        // Kleinstes und größtes Fenster
        foreach (int percent in new[] { Core.Maps.MapRules.MinWindow, Core.Maps.MapRules.MaxWindow })
        {
            GameSettings.MapWindow = percent;
            await Samples(true);
            await MouseAt(new Vector2(3, 3));
            await Picture($"11_fenster_{percent}");
        }
        GameSettings.MapWindow = part;
        if (GameSettings.MapSamples != samples) await ClickOn(map.SamplesButtonForTest);
        await Look(color);
        s.SetMapOpen(false);
        await Seconds(0.2);
        await BookTime("Karte öffnen, wieder", () => s.SetMapOpen(true));
        s.SetMapOpen(false);
        await Seconds(0.2);
    }

    // ---------------- Bohrkern und Schild beschriften ----------------

    private async Task BookSmall(GameSession s, BlockPos feet, string end)
    {
        ushort dirt = Soil.Dirt(Soil.DefaultTier);
        ushort[] ground =
        [
            Soil.Grass(2), dirt, dirt, BlockIds.Gravel, BlockIds.Sandstone, BlockIds.Sandstone, BlockIds.Sandstone, BlockIds.Stone, BlockIds.Stone, BlockIds.CoalOre, BlockIds.CoalOre,
            BlockIds.Stone, BlockIds.Air, BlockIds.Air, BlockIds.Air, BlockIds.Slate, BlockIds.Slate, BlockIds.IronOre, BlockIds.IronOre, BlockIds.Slate, BlockIds.Granite, BlockIds.Water,
            BlockIds.Granite, BlockIds.Granite,
        ];
        ushort[] layers = [.. ground.Select(Prospecting.LayerOf)];
        ushort[] deep = [.. Enumerable.Range(0, Prospecting.MaxDrillReach).Select(i => layers[i * 7 % layers.Length])];
        foreach (var (name, core, foot) in new (string, ushort[], BlockPos?)[] { ("01_kiste", layers, feet), ("02_tief", deep, null), ("03_leer", [], null) })
        {
            await BookTime("Bohrkern " + name, () => s.ShowCore(new DrillCore(feet.X, feet.Y - 1, feet.Z, core), foot));
            await Seconds(0.3);
            Shot("bohrkern_" + name + end);
            s.CoreScreen.RequestClose();
            await Seconds(0.2);
        }

        var sign = BookSignSpot(feet, 1);
        await BookTime("Schildfenster öffnen", () => { s.SignWindow.Open(sign, ""); MouseCapture.Release(); });
        await Seconds(0.3);
        Shot("schild_01_leer" + end);
        s.SignWindow.Close();
        s.SignWindow.Open(sign, BookSignTexts[1]);
        await Seconds(0.3);
        Shot("schild_02_voll" + end);
        s.SignWindow.RequestClose();
        await Seconds(0.2);
    }

    // ---------------- Schilder in der Welt ----------------

    private static readonly string[] BookSignTexts =
    [
        "Schmiede", "WWWWWWWWWWWWWWWW\nDonaudampfschiff\nÄpfel, Öl, Übung\nvierte Zeile gjy", "Werkzeug\nbitte zurück\nan die Wand!", "Käse", "Zum\nVorrat", "Fluss 90 Schritt\nBrücke, Mühle",
        "Größe: 4 × 7 m\n„Süßes“ & Salz\n(50 %) – 3,5 l?",
    ];

    private static BlockPos BookSignSpot(BlockPos feet, int i) => i < 4 ? feet.Offset(-3 + 2 * i, 2, -5) : feet.Offset(-3 + 3 * (i - 4), 0, -3);

    private async Task BookSigns(GameSession s, BlockPos feet)
    {
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= 7; x++)
        for (int z = -9; z <= 5; z++)
        {
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = z == -6 && y <= 4 ? BlockIds.Planks : BlockIds.Air;
        }
        for (int i = 0; i < BookSignTexts.Length; i++) b[BookSignSpot(feet, i)] = (ushort)(Shelves.Sign + (i < 4 ? 0 : 4));
        s.Server!.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => Enumerable.Range(0, BookSignTexts.Length).All(i => Shelves.IsSign(s.Client.World.GetBlock(BookSignSpot(feet, i)))), 10, "die Schilder hängen");
        for (int i = 0; i < BookSignTexts.Length; i++)
        {
            var at = BookSignSpot(feet, i);
            s.Player.Teleport(Spot(at, 0, 0, 1.6) with { Y = feet.Y });
            await Seconds(0.4);
            s.Client.EditSign(at, BookSignTexts[i]);
            await Until(() => s.SignView.TextAt(at) == BookSignTexts[i], 3, $"Schild „{BookSignTexts[i].Replace('\n', ' ')}“");
        }
        s.Player.Teleport(Spot(feet, 0, 0, 0));
        await Seconds(0.3);
    }

    private async Task BookBoards(GameSession s, BlockPos feet, string end)
    {
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 0, 0.6), Spot(feet, 0, 2, -5));
        await Seconds(0.6);
        Shot("schilder_01_alle" + end);
        for (int i = 0; i < BookSignTexts.Length; i++)
        {
            if (i is not (1 or 2 or 6)) continue;
            var at = BookSignSpot(feet, i);
            LookFrom(s, Spot(at, 0, 0, i < 4 ? 1.1 : 1.5) with { Y = feet.Y }, Spot(at, 0, i < 4 ? 0.5 : 0.65, 0));
            await Seconds(0.5);
            Shot($"schilder_0{i + 2}_nah" + end);
        }
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.6, -5));
        s.Hud.Visible = true;
        await Seconds(0.2);
    }
}
