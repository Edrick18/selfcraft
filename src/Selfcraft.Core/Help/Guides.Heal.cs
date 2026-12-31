using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> HealPages()
    {
        yield return HealPage([.. Enum.GetValues<Epoch>().SelectMany(Healing.OfEpoch)]);
    }

    /// <summary>Alle Spalten der Tabelle der Heilmittel; die erste Zeile ist der Kopf.</summary>
    public const string HealHead = "Heilmittel|Sofort|Über Zeit|Dauer|Besonderheit|Herstellung oder Fundort";

    /// <summary>
    /// Die Zeilen der Tabelle dieser Heilmittel (die erste ist der Kopf): Name, Leben sofort, Leben über Zeit, wie lange man die Taste hält, was sie
    /// sonst bringen, und wie man sie herstellt oder wo man sie findet. Ohne Heilmittel bleibt nur der Kopf.
    /// </summary>
    public static IReadOnlyList<string> HealRows(IEnumerable<ItemDef> defs) =>
    [
        HealHead,
        .. defs.Where(d => d.Heal is not null).Select(d =>
        {
            var h = d.Heal!;
            return $"{d.Name}|{(h.Instant > 0 ? $"{h.Instant:0.#}" : "–")}|{(h.Over > 0 ? $"{h.Over:0.#} in {h.Seconds:0} s" : "–")}|{h.UseSeconds:0.#} s|{HealExtras(d)}|{HealHow(d)}";
        }),
    ];

    /// <summary>Was ein Heilmittel außer dem Leben bringt: Wärme, Rausch, mehrere Anwendungen, was übrig bleibt, und ob es verdirbt (kurz, die Spalte ist schmal).</summary>
    private static string HealExtras(ItemDef d)
    {
        var h = d.Heal!;
        var extras = new List<string>();
        if (h.Warmth > 0) extras.Add($"wärmt um {h.Warmth:0.#} °C");
        if (h.Alcohol > 0) extras.Add("steigt zu Kopf");
        if (h.Uses > 1) extras.Add($"{h.Uses} Anwendungen");
        if (h.Leftover != 0 && ItemRegistry.Exists(h.Leftover)) extras.Add($"lässt {ItemRegistry.Get(h.Leftover).Name} zurück");
        extras.Add(Farming.ShelfLifeDays(d.Id) is var days and > 0 ? $"verdirbt nach {(days == 1 ? "1 Tag" : $"{days:0.#} Tagen")}" : "verdirbt nicht");
        return string.Join(", ", extras);
    }

    /// <summary>Die Epochen, in deren reichen alten Truhen dieser Gegenstand liegen kann.</summary>
    private static IEnumerable<Epoch> ChestEpochs(ushort id) => RuinChests.Epochs.Where(e => Loot.ItemsOf(e, true).Contains(id));

    /// <summary>Wie man es herstellt oder wo man es findet, kurz: das Raster, sonst ein Verfahren, sonst der Fundort aus dem Katalog; dazu die alten Truhen.</summary>
    private static string HealHow(ItemDef d)
    {
        string how = "";
        if (ItemCatalog.RecipesFor(d.Id).FirstOrDefault() is { } recipe)
            how = $"Raster: {recipe.InputText}{(recipe.Output.Count > 1 ? $", ergibt {recipe.Output.Count}" : "")}";
        else if (ItemCatalog.ProcessesFor(d.Id).FirstOrDefault() is { } process && ItemRegistry.Exists(process.Input))
            how = $"{process.StationName}: {ItemRegistry.Get(process.Input).Name}{(process.Needs != 0 && ItemRegistry.Exists(process.Needs) ? $" mit {ItemRegistry.Get(process.Needs).Name}" : "")}";
        else if (ItemRegistry.Exists(d.Id) && ItemCatalog.Source(d.Id) is { Length: > 0 } source)
        {
            int cut = source.IndexOf(';');
            how = (cut > 0 ? source[..cut] : source).Trim().TrimEnd('.');
            if (how.Length > 110) how = how[..107].TrimEnd() + " …";
        }
        var chests = ChestEpochs(d.Id).Select(RuinChests.EpochName).ToArray();
        if (chests.Length > 0) how += (how.Length > 0 ? "; " : "") + $"alte Truhen ({string.Join(", ", chests)})";
        return how.Length > 0 ? how.Replace('|', '/') : "–";
    }

    /// <summary>
    /// Der Artikel „Heilmittel und Verarzten“ für diese Heilmittel (im Spiel: alle mit <see cref="ItemDef.Heal"/>, nach Epochen geordnet). Die Tabellen entstehen
    /// zur Laufzeit aus den Gegenständen, die Zahlen aus <see cref="Healing"/>; Hinweise zu Rausch, Wärme und Anwendungen stehen nur da, wenn es Heilmittel
    /// damit gibt. Ohne Heilmittel steht ein Satz statt der Tabellen.
    /// </summary>
    public static LexiconPage HealPage(IReadOnlyList<ItemDef> defs)
    {
        var heals = defs.Where(d => d.Heal is not null).ToList();
        string Names(IEnumerable<ItemDef> list) => string.Join(", ", list.Select(d => d.Name));

        var parts = new List<LexiconPart>
        {
            P.Text("Wer verletzt ist, kann sich verarzten. Heilmittel bringen Lebenspunkte schneller zurück als die natürliche Heilung: Verbände, Umschläge, Salben, Tees, Tinkturen und Tränke. Je jünger die Epoche, aus der sie stammen, desto besser heilen sie."),
            P.Heading("So verarztest du dich"),
            P.List(
                "Das Heilmittel in die Hand nehmen und die rechte Maustaste halten, bis die Anwendung fertig ist (die Zeit steht in der Spalte „Dauer“). Lässt du früher los, geschieht nichts, und das Heilmittel bleibt dir.",
                $"In Rüstung dauert das Anlegen länger, in voller Plattenrüstung {Healing.SlowestUse:0} Sekunden. Die Heilung bleibt gleich.",
                "Es geht nur, wenn du verletzt bist. Bei vollem Leben bleibt das Heilmittel unberührt in der Hand.",
                "Ist die Anwendung fertig, heilt ein Teil sofort. Den Rest gibt das Heilmittel gleichmäßig über die Zeit ab (Spalte „Über Zeit“). Solange eine Heilung läuft, steht ein kleines grünes Kreuz am Ende der Lebensleiste.",
                $"Mehrere Anwendungen häufen sich: Was noch aussteht, zählt zusammen, höchstens {Healing.PoolCap:0} Lebenspunkte. Die Heilung dauert so lange wie die längste der Anwendungen. Zwischen zwei Anwendungen liegt eine Pause von {Healing.Pause:0.#} Sekunden.",
                "Was über das volle Leben hinausginge, verpufft. Stirbst du, ist die Wirkung zu Ende."),
            P.Heading("Natürliche Heilung und Heilmittel"),
            P.List(
                "Ohne Heilmittel heilst du von selbst, solange du nicht hungerst: etwa ein Lebenspunkt je 30 Sekunden (die Welt kann das ändern). Im Schlaf geht es schneller, im guten Bett am schnellsten (Artikel Schlafen).",
                "Die natürliche Heilung kostet Sättigung: 5 Punkte je Lebenspunkt. Heilmittel kosten keine Sättigung; sie wirken zusätzlich zur natürlichen Heilung."),
        };
        parts.AddRange(HealOthersParts(heals));  // Guides.HealOthers.cs: andere Spieler verarzten
        parts.AddRange(HealSpoilParts(heals));   // Guides.HealSpoil.cs: was verdirbt und was nicht
        parts.AddRange(HealTeaParts(heals));     // Guides.HealBrews.cs: Heilkräutertee im Kochtopf
        parts.AddRange(HealBrewParts(heals));    // Guides.HealBrews.cs: Tinktur und Heiltrank im Fass
        parts.AddRange(OutfitHealParts(heals));  // Guides.Outfit.cs: Kühlkompresse und Sprühverband
        parts.AddRange(Content.LatePages.HealParts(heals)); // Infusion und Autoinjektor

        // Rausch und Wärme: nur, wenn es Heilmittel damit gibt
        var drunk = heals.Where(d => d.Heal!.Alcohol > 0).ToList();
        var warm = heals.Where(d => d.Heal!.Warmth > 0).ToList();
        var many = heals.Where(d => d.Heal!.Uses > 1).ToList();
        if (drunk.Count + warm.Count + many.Count > 0)
        {
            parts.Add(P.Heading("Rausch, Wärme und mehrere Anwendungen"));
            var lines = new List<string>();
            if (drunk.Count > 0)
                lines.Add($"{Names(drunk)}: auf Branntwein angesetzt. Sie steigen zu Kopf wie Wein oder Bier, nur stärker: Die Sicht schwankt, und es dauert bis zu {Vitals.SoberSeconds / 60:0} Minuten, bis der Rausch verfliegt (Artikel Getränke).");
            if (warm.Count > 0)
                lines.Add($"{Names(warm)}: wärmen den Körper um die Gradzahl der Tabelle, höchstens bis auf {Vitals.NormalBodyTemperature:0} °C. Im Winter hilft das gegen die Kälte (Artikel Wetter).");
            if (many.Count > 0)
                lines.Add($"{Names(many)}: halten mehrere Anwendungen. Bei jeder nutzen sie sich ab; wie viele noch übrig sind, steht am Gegenstand.");
            parts.Add(P.List([.. lines]));
        }

        // die Tabellen je Epoche
        parts.Add(P.Heading("Die Heilmittel nach Zeit"));
        var epochs = Enum.GetValues<Epoch>().Where(e => heals.Any(d => d.Heal!.Epoch == e)).ToList();
        if (epochs.Count == 0) parts.Add(P.Text("In dieser Welt gibt es noch keine Heilmittel."));
        else
        {
            parts.Add(P.Text("Je Epoche kommt Besseres dazu. „Sofort“ und „Über Zeit“ sind Lebenspunkte; „Dauer“ ist, wie lange du die rechte Maustaste hältst."));
            foreach (var epoch in epochs)
            {
                var these = heals.Where(d => d.Heal!.Epoch == epoch).ToList();
                parts.Add(P.Heading(RuinChests.EpochName(epoch)));
                parts.Add(P.Table([.. HealRows(these)]));
                ushort[] shown = [.. these.Where(d => ItemRegistry.Exists(d.Id)).Select(d => d.Id)];
                if (shown.Length > 0) parts.Add(P.Show(shown));
            }

            // welche Art wofür: nach dem Klang, den sie machen (Healing.SoundOf)
            var kinds = new (string Title, Sound Sound)[]
            {
                ("Verbände (werden angelegt)", Sound.Bandage), ("Umschläge und Salben (werden aufgetragen)", Sound.Salve), ("Sprays (werden aufgesprüht)", Sound.Spray),
                ("Tees, Tinkturen und Tränke (werden getrunken)", Sound.Drink), ("Kräuter (werden gekaut)", Sound.Eat),
            };
            var kindLines = kinds.Select(k => (k.Title, Names: Names(heals.Where(d => Healing.SoundOf(d) == k.Sound)))).Where(k => k.Names.Length > 0)
                .Select(k => $"{k.Title}: {k.Names}.").ToArray();
            if (kindLines.Length > 0)
            {
                parts.Add(P.Heading("Arten"));
                parts.Add(P.List(kindLines));
            }
        }

        // alte Truhen: nur, wenn Heilmittel in ihrer Beute liegen
        var inChests = heals.Where(d => ChestEpochs(d.Id).Any()).ToList();
        if (inChests.Count > 0)
        {
            parts.Add(P.Heading("Beute"));
            parts.Add(P.Text($"In den alten Truhen der Bauwerke liegt manches davon: {Names(inChests)}. Welche Zeit was bringt, steht in der Spalte „Herstellung oder Fundort“ und im Artikel Ruinen und Bauwerke."));
        }

        // Rat
        var rat = new List<string>();
        var bandages = heals.Where(d => Healing.SoundOf(d) == Sound.Bandage).ToList();
        if (bandages.Count > 0)
            rat.Add($"Steck Verbände ein, bevor du kämpfst, und leg sie in die Schnellleiste ({Names(bandages)}): Mitten im Kampf bleibt keine Zeit, in den Taschen zu suchen. Verarzte dich, sobald die Gefahr vorbei ist.");
        else
            rat.Add("Verarzte dich, sobald die Gefahr vorbei ist: Die Anwendung braucht ihre Zeit.");
        rat.Add($"Zwei Heilmittel hintereinander heilen mehr als eines, aber nie mehr, als dem vollen Leben fehlt, und das, was aussteht, zählt nur bis {Healing.PoolCap:0} Lebenspunkte.");
        if (warm.Count > 0) rat.Add($"Was wärmt ({Names(warm)}), ist im Winter doppelt nützlich: Es heilt und wärmt zugleich.");
        if (drunk.Count > 0)
        {
            var others = heals.Except(drunk).ToList();
            bool stronger = others.Count > 0 && drunk.Average(d => d.Heal!.Total) > others.Average(d => d.Heal!.Total);
            rat.Add($"{Names(drunk)}: {(stronger ? "heilen mehr als die meisten anderen, aber nicht ohne Rausch" : "steigen zu Kopf")}. Wer beschwipst ist, dem schwankt die Sicht: Nimm sie, solange Ruhe ist.");
        }
        parts.Add(P.Heading("Rat"));
        parts.Add(P.List([.. rat]));
        parts.Add(P.See("guide:schaden", "guide:kampf", "guide:ruestung", "guide:ruinen", "guide:wetter", "guide:getraenke", "guide:schlafen", "guide:erste-tage"));
        return new LexiconPage("guide:heilen", Life, "Heilmittel und Verarzten", parts, [.. heals.Where(d => ItemRegistry.Exists(d.Id)).Select(d => d.Id)]);
    }
}
