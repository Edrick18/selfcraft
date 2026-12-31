using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static readonly string[] EpochNames = ["Stein", "Kupfer", "Bronze", "Eisen", "Mechanik", "Industrie", "Strom", "Moderne"];

    private static string EpochName(Epoch epoch) => EpochNames[(int)epoch];

    private static IEnumerable<LexiconPage> RuinPages()
    {
        yield return RuinsPage(StructureRegistry.All);
        yield return WrecksPage();
        yield return ClutterPage();
    }

    /// <summary>
    /// Die Zeilen der Tabelle aller Bauwerke (die erste ist der Kopf): Name, Epoche und was man dort findet, die älteren zuerst.
    /// Ohne Bauwerke bleibt nur der Kopf.
    /// </summary>
    public static IReadOnlyList<string> RuinRows(IEnumerable<StructureDef> defs) =>
    [
        "Bauwerk|Epoche|Was man dort findet",
        .. defs.OrderBy(d => d.Epoch).Select(d => $"{d.Name}|{EpochName(d.Epoch)}|{d.About}"),
    ];

    /// <summary>
    /// Der Artikel „Ruinen und Bauwerke“ für diese Bauwerke (im Spiel: <see cref="StructureRegistry.All"/>). Die Tabelle entsteht aus den
    /// Bauwerken, die Zahlen aus den Regeln der Welt (<see cref="StructureGrid"/>) und der Bewohner (<see cref="StructureLife"/>).
    /// </summary>
    public static LexiconPage RuinsPage(IReadOnlyList<StructureDef> defs)
    {
        // wie wahrscheinlich ein Feld ein Bauwerk trägt: vom Rand des freien Bereichs um den Start bis dorthin, wo es am höchsten ist
        int clear = StructureGrid.SpawnClear, full = Enumerable.Range(clear, 4000).First(d => StructureGrid.Chance(d) >= StructureGrid.MaxChance - 1e-9);
        int[] distances = [clear, clear + (full - clear) / 3, clear + 2 * (full - clear) / 3, full];
        var chanceRows = distances.Select(d => $"{d} Blöcke|{StructureGrid.Chance(d) * 100:0} %").Prepend("Abstand vom Start|Wahrscheinlichkeit für ein Bauwerk je Feld").ToArray();

        // die Zonen der Epochen
        int band = (int)StructureGrid.EpochBand;
        var zoneRows = new List<string> { "Epoche|Abstand vom Start|Mitte der Zone" };
        foreach (var epoch in RuinChests.Epochs)
        {
            int lo = (int)epoch * band;
            zoneRows.Add($"{EpochName(epoch)}|{(epoch == Epoch.Industry ? $"ab {lo} Blöcke" : $"{lo} bis {lo + band} Blöcke")}|{lo + band / 2} Blöcke");
        }

        // wer dort wohnt, mit den Werten aus den Tieren und Monstern
        (EntityKind Kind, string Where)[] residents =
        [
            (EntityKind.Crawler, $"im Dunkeln (Licht höchstens {StructureLife.DarkLight}), bei Tag und bei Nacht"),
            (EntityKind.Mudwalker, "im Freien, nachts"),
            (EntityKind.Urnback, $"manchmal statt eines Klüftlings oder Schlickgängers, frühestens am {RegionalMonsters.FirstDay(EntityKind.Urnback) + 1}. Tag"),
            (EntityKind.Wolf, "im Freien, in Bauwerken der Stein- und Kupferzeit"),
        ];
        var residentRows = new List<string> { "Bewohner|Er erscheint|Greift an mit|Am leichtesten zu verwunden mit" };
        foreach (var (kind, where) in residents)
        {
            var c = Creatures.Get(kind);
            var easiest = DamageTypes.All.OrderBy(t => c.ArmorAgainst(t)).First();
            residentRows.Add($"{c.Name}|{where}|{DamageTypes.Name(c.Attack)}|{Verb(easiest)}");
        }
        var graves = defs.Where(StructureLife.IsGrave).Select(d => d.Name).ToArray();
        static string Hits(DamageType type) => type switch { DamageType.Slash => "haut", DamageType.Pierce => "sticht", _ => "wuchtet" };
        string attacks = string.Join(", ", residents.Select(r => $"der {Creatures.Get(r.Kind).Name} {Hits(Creatures.Get(r.Kind).Attack)}"));

        // die Gegenstände, die der Artikel zeigt, soweit das Lexikon sie kennt (die Seite der alten Truhe schreibt ein anderer Teil des Spiels)
        ushort[] chests = [.. ItemCatalog.Listed.Where(d => RuinChests.Is(d.Id)).Select(d => d.Id).Take(1)];
        ushort[] holders = [.. ItemCatalog.Listed.Where(d => d.Id == TorchHolders.Old.First).Select(d => d.Id)];

        var parts = new List<LexiconPart>
        {
            P.Text("Die Welt ist nicht leer. Wer weit genug vom Start wandert, findet Bauwerke, die schon da waren: Lager, Ruinen, Türme und Burgen. In ihnen stehen alte Truhen mit Beute und alte Fackelhalter, und in ihnen wohnen Monster. Je weiter vom Start, desto jünger ist die Epoche des Bauwerks. Was in den Truhen blieb, sind Vorräte und altes Werkzeug: nützlich, aber keine Abkürzung."),
            P.Heading("Wo sie liegen"),
            P.List(
                $"Die Welt ist in Felder von {StructureGrid.CellSize} × {StructureGrid.CellSize} Blöcken geteilt. Jedes Feld trägt höchstens ein Bauwerk, und es bleibt ganz in seinem Feld. Die großen Orte weiter unten reichen über mehrere Felder.",
                $"Näher als {clear} Blöcke am Start gibt es keines. Danach werden sie häufiger; ab {full} Blöcken trägt bis zu jedes dritte Feld eins ({StructureGrid.MaxChance * 100:0} von 100).",
                "Sie stehen nur auf trockenem, ziemlich ebenem Grund: nicht im Wasser, nicht im Sumpf, nicht am steilen Hang. Der Boden darunter wird meist geebnet.",
                "Die Orte folgen aus der Startzahl der Welt: Dieselbe Welt hat sie immer an denselben Stellen."),
            P.Table([.. chanceRows]),
            P.Heading("Je weiter, desto jünger"),
            P.Text($"Die Epoche eines Bauwerks richtet sich nach dem Abstand vom Start: je {band} Blöcke eine Epoche mehr. Die Zonen gehen ineinander über: Am häufigsten ist eine Epoche in der Mitte ihrer Zone, zu den Rändern hin mischen sich Bauwerke der Nachbarzonen darunter. Ab {StructureGrid.Epochs * band} Blöcken stehen Bauwerke aus allen Zeiten durcheinander."),
            P.Table([.. zoneRows]),
            P.Heading("Alle Bauwerke"),
            defs.Count > 0
                ? P.Table([.. RuinRows(defs)])
                : P.Text("In dieser Welt gibt es noch keine Bauwerke."),
            P.Heading("Große Orte"),
            P.Text($"Manche Orte sind größer als ein einzelnes Bauwerk. Es gibt sie ab {StructureSites.SpawnClear} Blöcken vom Start, auf je {StructureSites.CellSize} × {StructureSites.CellSize} Blöcken höchstens einen. An ihnen erscheinen keine eigenen Bewohner; nachts und im Dunkeln gelten nur die gewöhnlichen Regeln für Monster."),
            P.Table(["Ort|Was man dort findet", .. StructureRegistry.Parts.Where(d => d.About.Length > 0).Select(d => $"{d.Name}|{d.About}")]),
            P.Text("Maschinen, Öfen, Ambosse und Fässer sind dort nur noch Trümmer. Was von ihnen zu holen ist, steht im Artikel „Trümmer“."),
            P.Heading("Alte Truhen"),
            P.List(
                "Eine alte Truhe sieht verwittert aus. Rechtsklick öffnet sie wie jede Truhe.",
                "Beim ersten Öffnen füllt sie sich mit Vorräten, Saat und altem Werkzeug; reiche Truhen geben mehr. Metall ist selten: ab und zu Kupfer oder Zinn, fast nie Bronze, nie Eisen oder Stahl. Danach ist sie eine gewöhnliche Truhe: Was darin bleibt, gehört dir, und du kannst selbst etwas hineinlegen.",
                "Die Beute gibt es nur einmal. Eine leere Truhe füllt sich nicht wieder. Wer eine ungeöffnete Truhe zerschlägt, bekommt die Beute auch.",
                "Was in einer Truhe liegt, folgt aus der Startzahl und dem Ort: Dieselbe Truhe ist in jeder Kopie der Welt gleich gefüllt."),
        };
        if (chests.Length > 0) parts.Add(P.Show(chests));
        parts.Add(P.Heading("Alte Fackelhalter"));
        parts.Add(P.List(
            "An den Wänden hängen alte Fackelhalter. Manche brennen noch: Eine Fackel im Halter brennt ewig, nur Nässe löscht sie (Regen unter freiem Himmel, Wasser über oder neben dem Halter).",
            "Erloschene Fackeln zündet man mit Feuerbohrer oder brennender Fackel an (rechte Maustaste halten).",
            "Den alten Halter kann man nicht herstellen, nur in Bauwerken finden. Wer ihn abbaut, bekommt ihn als Gegenstand."));
        if (holders.Length > 0) parts.Add(P.Show(holders));
        parts.Add(P.Heading("Wer dort wohnt"));
        parts.Add(P.Text("Bauwerke sind nicht leer. Solange du in der Nähe bist, erscheinen an bestimmten Stellen der Bauwerke von Zeit zu Zeit Monster, in Lagern der Stein- und Kupferzeit auch Wölfe."));
        parts.Add(P.List(
            $"Es erscheint nur etwas an Stellen, die {StructureLife.MinDistance:0} bis {StructureLife.MaxDistance:0} Blöcke von dir entfernt liegen und nicht direkt vor dir: Du siehst nichts aus dem Nichts auftauchen.",
            $"Um jede dieser Stellen stehen im Umkreis von {StructureLife.CrowdRadius:0} Blöcken höchstens {StructureLife.MaxResidents} Bewohner auf einmal. Dazu gelten die gewöhnlichen Grenzen für Monster und Tiere um den Spieler.",
            "Sie bleiben nicht für immer: Wer sich weit entfernt, dem verschwinden sie wieder, und Schlickgänger zerfallen im Tageslicht.",
            "Wo Monster ausgeschaltet sind (Weltoption) und in der Schonfrist am Anfang erscheint niemand."));
        parts.Add(P.Table([.. residentRows]));
        if (graves.Length > 0) parts.Add(P.Text($"{string.Join(" und ", graves)}: Hier wohnen nur Klüftlinge, im Freien erscheint nichts."));
        parts.Add(P.Heading("Licht mitbringen"));
        parts.Add(P.List(
            $"Dunkle Räume sind das Revier der Klüftlinge: Wo das Licht höchstens {StructureLife.DarkLight} von 15 ist, erscheinen sie, auch am hellen Tag. Ohne Licht ist ein Bauwerk nie sicher.",
            $"Feuerlicht hält alle fern: Wo eine Fackel, ein brennender Halter oder eine Lampe das Licht über {StructureLife.DarkLight} hebt, erscheint niemand. Stell Fackeln auf und zünde die erloschenen Halter an, bevor du dich an einer Truhe zu schaffen machst.",
            $"Monster, die schon da sind, betreten kein Licht über {Darkness.MaxLight} und greifen niemanden an, der darin steht. Sie lauern am dunklen Rand. Eine brennende Fackel in der Hand schützt dich genauso. Die Wölfe in den Lagern stört Licht nicht.",
            "Draußen kommen nachts die Schlickgänger. Bei Tageslicht lassen sie dich in Ruhe."));
        parts.Add(P.Heading("Rat"));
        parts.Add(P.List(
            "Weit draußen liegt nichts, was dir eine Epoche erspart. Der Weg lohnt sich für Vorräte, Saat, Leder, Kerzen und die alten Fackelhalter; ohne Rüstung und Proviant ist er gefährlich.",
            $"Zieh Rüstung an, die zum Bewohner passt: {attacks}. Der Artikel „Schadensarten“ sagt, was dagegen hilft.",
            "Nimm Fackeln und etwas zu essen mit. Leuchte zuerst den Raum aus, dann öffne die Truhe."));
        parts.Add(P.See([.. new[] { "guide:truemmer", "guide:ruestung", "guide:schaden", "guide:kampf", "guide:heilen", "guide:licht", "guide:jagd" }, .. chests.Select(ItemPageId)]));
        return new LexiconPage("guide:ruinen", Craft, "Ruinen und Bauwerke", parts, []);
    }
}
