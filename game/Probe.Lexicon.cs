using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Book = Selfcraft.Core.Help.Lexicon;
using PartKind = Selfcraft.Core.Help.PartKind;

namespace Selfcraft.Game;

/// <summary>
/// Lexikon: mit H öffnen (Startseite), ein Artikel mit Rezept, eine Gegenstandsseite mit „Zurück“, die Suche, H mit der Maus auf
/// einem Gegenstand im Inventar und H mit Blick auf eine Esse. Jedes Fenster muss etwas zeigen und ins Bild passen, auch jeder
/// Artikel und ein kleines Spielfenster.
/// </summary>
public partial class Probe
{
    private async Task Lexicon(GameSession s)
    {
        var server = s.Server!;
        var book = s.LexiconScreen;

        void Press(Key key)
        {
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });
        }

        async Task OpenByKey(string what)
        {
            Press(Key.H);
            await Until(() => book.IsOpen, 3, "Lexikon mit H: " + what);
            await Seconds(0.4);
        }

        async Task CloseByKey(Key key)
        {
            Press(key);
            await Until(() => !book.IsOpen, 3, $"Lexikon mit {key} schließen");
            await Seconds(0.2);
        }

        void Check(string what)
        {
            if (book.PageId is null || book.PartsShown < 1 || book.EntriesShown == 0)
                Fail($"Lexikon, {what}: leer (Seite {book.PageId ?? "keine"}, {book.PartsShown} Bausteine, {book.EntriesShown} Einträge)");
            if (book.Overflow() is { } problem) Fail($"Lexikon, {what}: {problem}");
        }

        void Expect(string page, string what)
        {
            if (book.PageId != page) Fail($"Lexikon, {what}: Seite {book.PageId ?? "keine"} statt {page}");
        }

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        // Ohne Ziel (Blick in den Himmel, darüber freigeräumt): beim ersten Mal die Startseite
        var above = s.Player.WorldPosition.ToBlockPos();
        server.SetBlocks([.. from x in Enumerable.Range(-1, 3)
            from y in Enumerable.Range(2, 7)
            from z in Enumerable.Range(-1, 3)
            select (above.Offset(x, y, z), BlockIds.Air)]);
        s.Player.Body.Pitch = 1.5;
        await Until(() => s.Player.Target is null && s.Player.TargetCreature is null, 3, "Blick in den Himmel");
        bool first = book.PageId is null;
        await OpenByKey("Startseite");
        Check("Startseite");
        if (first && Book.Guides.Count > 0) Expect(Book.Guides[0].Id, "Startseite");
        Shot("lexikon_1_start");

        // Ein Artikel mit Rezept
        var guide = Book.Guides.FirstOrDefault(p => p.Parts.Any(x => x.Kind == PartKind.Recipes
            && x.Ids.Any(id => ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any())));
        if (guide is null) Fail("Lexikon: kein Artikel mit Rezept");
        else
        {
            book.ShowPage(guide.Id);
            await Seconds(0.5);
            if (book.CardsShown == 0) Fail($"Lexikon, {guide.Title}: keine Rezeptkarte");
            book.ScrollToCardsForProbe();
            await Seconds(0.3);
            Check("Artikel mit Rezept");
            Shot("lexikon_2_artikel");
        }

        // Eine Gegenstandsseite; „Zurück“ führt wieder weg
        string axe = Book.ItemPageId(ItemIds.FlintAxe);
        book.ShowPage(axe);
        await Seconds(0.5);
        Expect(axe, "Gegenstandsseite");
        Check("Gegenstandsseite");
        Shot("lexikon_3_gegenstand");
        book.Back();
        await Seconds(0.2);
        if (book.PageId == axe) Fail("Lexikon: „Zurück“ bleibt auf derselben Seite");

        // Suche
        book.SearchForProbe("herd");
        await Seconds(0.4);
        if (book.EntriesShown == 0) Fail("Lexikon: die Suche nach „herd“ findet nichts");
        Check("Suche");
        Shot("lexikon_4_suche");
        book.SearchForProbe("");

        // Jeder Artikel passt ins Fenster
        foreach (var page in Book.Guides)
        {
            book.ShowPage(page.Id);
            await Seconds(0.15);
            Check(page.Title);
        }

        // Kleines Spielfenster
        var size = DisplayServer.WindowGetSize();
        DisplayServer.WindowSetSize(new Vector2I(1024, 600));
        await Seconds(0.8);
        book.ShowPage(axe);
        await Seconds(0.4);
        Check("kleines Spielfenster");
        Shot("lexikon_5_klein");
        DisplayServer.WindowSetSize(size);
        await Seconds(0.8);

        await CloseByKey(Key.Escape);
        if (!MouseCapture.Captured) Fail("Lexikon: nach dem Schließen ist die Maus nicht wieder eingefangen");

        // H mit der Maus auf einem Gegenstand im Inventar
        s.Client.SendChat("/gib stock 1");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Stick) > 0, 3, "Stock bekommen");
        s.SetInventoryOpen(true);
        await Seconds(0.5);
        s.InventoryScreen.ProbeMouse = s.InventoryScreen.SlotCenterForProbe(ItemIds.Stick) ?? throw new Exception("Stock in keinem Feld");
        await Until(() => s.InventoryScreen.HoveredItem == ItemIds.Stick, 3, "Maus über dem Stock");
        await OpenByKey("Stock im Inventar");
        Expect(Book.HelpFor(ItemIds.Stick), "H über dem Stock");
        Check("H über dem Stock");
        Shot("lexikon_6_inventar");
        s.InventoryScreen.ProbeMouse = null;
        await CloseByKey(Key.H);
        if (!s.InventoryScreen.IsOpen) Fail("Lexikon: H schließt das Inventar darunter mit");
        if (MouseCapture.Captured) Fail("Lexikon: Maus gefangen, obwohl das Inventar offen ist");
        s.SetInventoryOpen(false);

        // H mit Blick auf eine Station
        var feet = s.Player.WorldPosition.ToBlockPos();
        var forge = feet.Offset(0, 0, -2);
        server.SetBlocks((forge.Offset(0, -1, 0), BlockIds.Stone), (forge, BlockIds.Forge), (forge.Offset(0, 1, 0), BlockIds.Air),
            (feet.Offset(0, 0, -1), BlockIds.Air), (feet.Offset(0, 1, -1), BlockIds.Air));
        await Until(() => s.Client.World.GetBlock(forge) == BlockIds.Forge, 3, "Esse steht");
        await AimAt(s, forge, 8, 8, 8);
        await Until(() => s.Player.Target is { } t && t.Block == forge, 3, "Blick auf die Esse");
        await OpenByKey("Esse");
        Expect(Book.HelpFor(BlockIds.Forge), "H auf die Esse");
        Check("H auf die Esse");
        Shot("lexikon_7_station");
        await CloseByKey(Key.Escape);
        server.SetBlocks((forge, BlockIds.Air));
        await Seconds(0.3);
    }
}
