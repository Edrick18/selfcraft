using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Book = Selfcraft.Core.Help.Lexicon; // Lexicon heißt hier schon ein Schritt

namespace Selfcraft.Game;

/// <summary>
/// Dieselbe Pilzart in zwei Welten, vor und nach dem ersten Bissen: am Boden, im Fach und im Lexikon. Der Wechsel geht über das Hauptmenü wie beim Spieler, und am Ende wieder in die
/// erste Welt zurück: Dort weiß er noch, was er gegessen hat.
/// </summary>
public partial class Probe
{
    private const long OtherWorld = 20261442; // hier ist die Art giftig, in der gewöhnlichen Probenwelt harmlos

    /// <summary>Gibt die Sitzung zurück, die danach läuft.</summary>
    private async Task<GameSession> ShroomSecrets(GameSession s)
    {
        var kind = Mushrooms.All.Single(m => m.Key == "fly_agaric");
        string first = await ShroomBeforeAndAfter(s, kind, "a");
        await ShroomWhileReading(s, Mushrooms.All.Single(m => m.Key == "chanterelle"));
        var known = s.Client.Shrooms.Known.ToList();

        s = await ShroomWorld("pilze_andere_welt", "Andere Welt", OtherWorld);
        if (s.Client.Shrooms.Known.Any()) Fail("In der neuen Welt ist schon ein Pilz bekannt");
        string second = await ShroomBeforeAndAfter(s, kind, "b");
        Note($"Dieselbe Art: {first} in der ersten Welt, {second} in der zweiten");
        if (first == second) Fail("Die Art heißt in beiden Welten gleich");

        s = await ShroomWorld("probe", "Probewelt", null);
        if (!s.Client.Shrooms.Known.SequenceEqual(known)) Fail("Zurück in der ersten Welt ist nicht mehr dasselbe bekannt");
        if (kind.Name != first) Fail($"Zurück in der ersten Welt heißt die Art {kind.Name} statt {first}");
        return s;
    }

    /// <summary>Über das Hauptmenü in eine andere Welt; dort heißen alle Pilze sofort überall neu.</summary>
    private async Task<GameSession> ShroomWorld(string folder, string name, long? seed)
    {
        var before = Mushrooms.All.Select(m => m.Name).ToArray();
        LeaveForMenu();
        await Until(() => _main.Menu!.Scene.IsShown, 20, "Hauptmenü");
        if (!ReferenceEquals(ShroomLore.Here, ShroomLore.None)) Fail("Im Hauptmenü gelten noch die Namen der letzten Welt");
        _main.StartLocal(folder, name, seed, "Probe");
        var s = _main.Session!;
        await Until(() => s.Loaded, 60, "die nächste Welt ist geladen");
        int same = 0;
        for (int i = 0; i < before.Length; i++)
        {
            var m = Mushrooms.All[i];
            if (m.Name == before[i]) same++;
            string title = Book.Find(Book.ItemPageId(m.Id))!.Title;
            if (m.Name != s.Client.Shrooms.Name(m) || title != m.Name || ItemRegistry.Get(m.Id).Name != m.Name || Book.Search(m.Name)[0].Id != Book.ItemPageId(m.Id))
                Fail($"{m.Key} heißt in „{name}“ nicht überall {s.Client.Shrooms.Name(m)}: Lexikon {title}, Gegenstand {ItemRegistry.Get(m.Id).Name}");
        }
        Note($"„{name}“: {same} von {before.Length} Arten heißen wie in der Welt davor");
        return s;
    }

    /// <summary>Vor und nach dem ersten Bissen, mit Bildern; gibt den Namen in dieser Welt zurück.</summary>
    private async Task<string> ShroomBeforeAndAfter(GameSession s, Mushroom kind, string world)
    {
        var (server, window) = (s.Server!, s.InventoryScreen);
        server.KeepBagsForTest = false;
        var feet = await CleanGround(s);
        var truth = server.ShroomsForTest.Effect(kind)!.Value;
        string name = kind.Name, page = Book.ItemPageId(kind.Id);
        var spots = new[] { (0, 4), (-1, 5), (1, 5), (-2, 4), (2, 6) }.Select(p => feet.Offset(p.Item1, 0, p.Item2)).ToArray();
        server.SetBlocks([.. spots.Select(p => (p, kind.Id))]);
        await Until(() => s.Client.World.GetBlock(spots[^1]) == kind.Id, 5, "die Pilze stehen");
        LookFrom(s, Spot(feet, 0, 0, 2.3), Spot(feet, 0, 0.15, 4));
        await Seconds(0.6);
        Shot($"wuerfeln_{world}_1_boden");
        Note($"{world}: Blickziel „{s.Hud.LookAtText}“");
        if (!s.Hud.LookAtText.StartsWith(name) || s.Hud.LookAtText.Contains("giftig")) Fail($"Blickziel: {s.Hud.LookAtText}");

        async Task Slot(string shot, bool known)
        {
            s.SetInventoryOpen(true);
            await Seconds(0.4);
            window.ProbeMouse = window.SlotCenterForProbe(kind.Id) ?? throw new Exception($"{name} liegt in keinem Fach");
            await Until(() => window.TooltipForProbe.StartsWith(name), 3, $"Infofeld zu {name}");
            await Seconds(0.3);
            string text = window.TooltipForProbe;
            Shot($"wuerfeln_{world}_{shot}");
            Note($"{world}: Infofeld „{text.Replace("\n", " / ")}“");
            if (text.Contains("unbekannt") == known || text.Contains("giftig") != (known && truth.Toxic)) Fail($"Infofeld von {name}, {(known ? "bekannt" : "unbekannt")}: {text}");
            window.ProbeMouse = null;
            s.SetInventoryOpen(false);
        }

        async Task Page(string id, string shot, bool known)
        {
            s.OpenLexicon(id);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == id, 3, "Lexikon: " + id);
            await Seconds(0.6);
            if (id != page)
            {
                // bis zur Zeile dieser Art in der Tabelle „Unter Bäumen“
                Label? Row() => s.LexiconScreen.FindChildren("*", nameof(Label), true, false).OfType<Label>().LastOrDefault(l => l.IsVisibleInTree() && l.Text == name);
                float middle = s.LexiconScreen.GetViewport().GetVisibleRect().Size.Y / 2;
                for (int i = 0; i < 12 && Row() is var row && (row is null || row.GlobalPosition.Y > middle); i++)
                {
                    s.LexiconScreen.ScrollForProbe(row is null ? 500 : (int)(row.GlobalPosition.Y - middle) + 1);
                    await Seconds(0.2);
                }
                if (Row() is null) Note($"{world}: Zeile {name} nicht als eigenes Textfeld gefunden, das Bild ansehen");
            }
            Shot($"wuerfeln_{world}_{shot}");
            string text = PageText(s);
            if (id == page && (text.Contains("unbekannt") == known || text.Contains("Gift") != (known && truth.Toxic))) Fail($"Lexikonseite von {name}, {(known ? "bekannt" : "unbekannt")}: {text}");
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }

        await Holding(s, new ItemStack(kind.Id, 5), 0, 0.1);
        await Slot("2_fach_vorher", false);
        await Page("guide:pilze", "3_tabelle_vorher", false);
        await Page(page, "4_lexikon_vorher", false); // zuletzt gelesen: Nach dem Bissen muss dieselbe Seite neu dastehen

        s.Client.SendChat("/satt 400");
        await Until(() => s.Client.Stats is { Satiety: > 300 and < 450 }, 4, "hungrig");
        LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.2, 7));
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        s.Client.SelectSlot(0); // der Name steht jetzt über der Schnellleiste
        await Seconds(0.3);
        Note($"{world}: vor dem Bissen „{s.Hud.ItemNameShown}“");
        float life = s.Client.Stats!.Health;
        RightButton(true);
        try { await Until(() => s.Client.Shrooms.Effect(kind) is not null, 6, $"{name} gegessen"); }
        finally { RightButton(false); }
        await Seconds(0.25);
        Shot($"wuerfeln_{world}_5_erster_bissen");
        Note($"{world}: nach dem Bissen „{s.Hud.ItemNameShown}“, {s.Client.Inventory[0].Count} übrig");
        if (s.Hud.ItemNameShown.Contains("unbekannt")) Fail($"Nach dem Bissen steht noch {s.Hud.ItemNameShown} da");
        await Slot("6_fach_nachher", true);
        await Page(page, "7_lexikon_nachher", true);
        await Page("guide:pilze", "8_tabelle_nachher", true);
        await Seconds(10);
        Note($"{world}: {name} nimmt {truth.Harm:0.#} Leben, Rausch {truth.High:0.#}; Leben {life:0.0} → {s.Client.Stats?.Health:0.0}");
        if (truth.Toxic == (life - (s.Client.Stats?.Health ?? 0) < 1)) Fail($"{name} wirkt nicht, wie die Welt es sagt");
        s.Client.SendChat("/heilen");
        server.SetBlocks([.. spots.Select(p => (p, BlockIds.Air))]);
        server.ClearInventoryForTest("Probe");
        return name;
    }

    /// <summary>Kommt das Wissen, während die Seite offen ist, steht es gleich da.</summary>
    private async Task ShroomWhileReading(GameSession s, Mushroom kind)
    {
        s.Client.SendChat("/satt 400");
        await Holding(s, new ItemStack(kind.Id, 2));
        s.OpenLexicon(Book.ItemPageId(kind.Id));
        await Until(() => PageText(s).Contains("unbekannt"), 3, "die offene Seite nennt die Wirkung noch nicht");
        s.Client.Eat();
        await Until(() => s.Client.Shrooms.Effect(kind) is not null, 5, $"{kind.Name} gegessen");
        await Until(() => !PageText(s).Contains("unbekannt"), 2, "die offene Seite schreibt sich neu");
        s.CloseLexicon();
        s.Client.SendChat("/heilen");
    }

    /// <summary>Alles, was auf der offenen Lexikonseite steht, samt Liste daneben.</summary>
    private static string PageText(GameSession s) => string.Join(" ", s.LexiconScreen.FindChildren("*", "", true, false).Select(n => n switch
    {
        Label l when l.IsVisibleInTree() => l.Text,
        RichTextLabel r when r.IsVisibleInTree() => r.GetParsedText(),
        _ => "",
    }).Where(t => t.Length > 0));
}
