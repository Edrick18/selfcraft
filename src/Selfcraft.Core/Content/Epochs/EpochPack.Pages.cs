using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Epochs: die fünf Seiten im Lexikon. Gummiband und Induktionsherd stehen bei Förderband und Kochherden.</summary>
public sealed partial class EpochPack
{
    private static ushort[] Range(ushort first, int count) => [.. Enumerable.Range(first, count).Select(i => (ushort)i)];

    public override IEnumerable<LexiconPage> Pages() => [RubberPage(), CruciblePage(), ToolPage(), LateArmorPage(), ClothesPage(), .. LatePages.Pages()];

    private static LexiconPage RubberPage() => new("guide:gummi", Lexicon.Craft, "Gummi",
    [
        LexiconPart.Text("Gummi ist zäh, dicht und leitet keinen Strom. Es kommt von den Lianen des Regenwalds, später aus dem Elektroofen."),
        LexiconPart.List(
            $"Lianen abschneiden und je {VinesPerRubber} Stränge mit 1 l Wasser ins Fass legen. Nach {RubberHours:0} Spielstunden ist der Milchsaft zu Rohkautschuk geronnen.",
            "Kunstkautschuk macht der Elektroofen aus 2 Anthrazit und 1 Kalk, je Schmelze 3 Stück.",
            "Rohkautschuk wird in der Kälte hart und in der Hitze klebrig. Mit Schwefelpulver und Holzkohle verknetet und erhitzt bleibt er elastisch: Das ist Gummi.",
            "Die Mischung braucht nur 150 °C, jede Feuerstelle genügt."),
        LexiconPart.Recipes(EpochIds.RubberMix),
        LexiconPart.Heading("Wofür"),
        LexiconPart.List(
            "Das Gummiförderband läuft doppelt so schnell wie das hölzerne und darf doppelt so lang sein.",
            "Akkublöcke, Schutzgewebe, Funktionsstoff, Sohlen, Stiefel und Arbeitshandschuhe brauchen Gummi."),
        LexiconPart.Recipes(EpochIds.RubberBelt, EpochIds.RubberRoller, EpochIds.Aramid, EpochIds.Membrane, EpochIds.BatteryPack),
        LexiconPart.See("guide:foerdern", "guide:akkugeraete", "guide:moderne_kleidung", "guide:spaete_ruestung"),
    ],
        [EpochIds.RawRubber, EpochIds.RubberMix, EpochIds.Rubber, EpochIds.Aramid, EpochIds.Membrane, EpochIds.BatteryPack]);

    private static LexiconPage CruciblePage() => new("guide:tiegelstahl", Lexicon.Metals, "Tiegelstahl, Schleifmittel und Keramik",
    [
        LexiconPart.Text("Die seltenen Minerale haben ihren Platz in den späten Epochen."),
        LexiconPart.Heading("Manganstahl aus dem Graphittiegel"),
        LexiconPart.List(
            "Aus Graphit und Feuerton einen Tiegel formen und in der Brenngrube brennen.",
            "Flussspat in der Mühle oder im Pochwerk zu Flussmittel mahlen: Es hält die Schmelze dünn und bindet die Schlacke.",
            $"Den Tiegel mit {PlatesPerCrucible} Stahlbarren, Rhodochrosit für das Mangan und Flussmittel beschicken.",
            "Bei 1300 °C ausschmelzen, über Holzkohle, Koks oder Anthrazit, später im Elektroofen.",
            $"Mit dem Hammer zerschlagen: Der Tiegel ist verloren, {PlatesPerCrucible} Manganstahlbleche bleiben."),
        LexiconPart.Recipes(EpochIds.RawCrucible, EpochIds.FilledCrucible, EpochIds.ManganesePlate),
        LexiconPart.Heading("Schleifmittel"),
        LexiconPart.List(
            "Korund ist zu hart für Mühlsteine. Das Pochwerk zerstößt ihn zu Schleifkorn.",
            "Diamanten gibt das Pochwerk als Staub zurück, je Stein vier. Silberlot hält sie auf dem Stahl von Trennscheibe und Bohrkrone.",
            $"Eine Schleifscheibe reicht für {CutsPerDisc} Schnitte, eine Diamanttrennscheibe für {CutsPerDiamondDisc}, eine Bohrkrone für {HolesPerCrown} Blöcke."),
        LexiconPart.Recipes(EpochIds.GrindingDisc, EpochIds.DiamondDisc, EpochIds.DiamondCrown),
        LexiconPart.Heading("Keramik und Schweißglas"),
        LexiconPart.List(
            "Rohe Keramikplatten aus Schleifkorn und Feuerton brennt nur der Elektroofen.",
            "Mit einem Peridot färbt er eine Glasscheibe zu grünem Schweißglas."),
        LexiconPart.Recipes(EpochIds.RawCeramic),
        LexiconPart.See("guide:akkugeraete", "guide:spaete_ruestung", "guide:stromgeraete"),
    ],
        [EpochIds.RawCrucible, EpochIds.Crucible, EpochIds.FilledCrucible, EpochIds.CastCrucible, EpochIds.ManganesePlate, EpochIds.Grit, EpochIds.DiamondDust, EpochIds.Flux,
            EpochIds.GrindingDisc, EpochIds.DiamondDisc, EpochIds.DiamondCrown, EpochIds.RawCeramic, EpochIds.Ceramic, EpochIds.WelderGlass]);

    private static LexiconPage ToolPage()
    {
        ushort[] tools = Range(EpochIds.Spade, EpochIds.Tools);
        return new LexiconPage("guide:akkugeraete", Lexicon.Power, "Akkugeräte",
        [
            LexiconPart.Text("Sechs Geräte neben Bohrhammer und Kettensäge, jedes für eine Arbeit. Alle laden an der Ladestation, zerbrechen nie und taugen leer nur so viel wie die bloße Hand."),
            LexiconPart.List([.. tools.Select(id => $"{ItemRegistry.Get(id).Name}: {EpochTools.Task(id)}")]),
            LexiconPart.Text("Mit Schleichen nimmt jedes nur den Block, auf den du zielst."),
            LexiconPart.Table([.. tools.Select(id => $"{ItemRegistry.Get(id).Name}|{ItemRegistry.Tool(id)!.Durability}").Prepend("Gerät|Schläge je Ladung")]),
            LexiconPart.Recipes(tools),
            LexiconPart.See("guide:stromgeraete", "guide:tiegelstahl", "guide:gummi"),
        ],
            tools);
    }

    private static LexiconPage LateArmorPage()
    {
        ushort[] parts = Range(EpochIds.Armor, EpochIds.ArmorCount);
        static string Percent(float share) => $"{share * 100:0} %";
        var rows = ArmorParts.LateSets.Select(x => $"{ArmorParts.FormName(x.Form)}|{ArmorParts.Protection(x.Form, x.Stuff) * 100:0} %|{ArmorParts.GuardOf(x.Form, x.Stuff).Level}|{ArmorParts.LoadOf(x.Form) * 100:0} %")
            .Prepend("Rüstung|Schutz|Schutzstufe|bremst").ToArray();
        return new LexiconPage("guide:spaete_ruestung", Lexicon.Craft, "Splitterschutz, Schweißerschutz und Schutzweste",
        [
            LexiconPart.Text("Drei Rüstungen für die späten Epochen. Keine ist einfach besser als Stahl, jede kann etwas, das die anderen nicht können."),
            LexiconPart.Table(rows),
            LexiconPart.Heading("Industrie: Splitterschutz"),
            LexiconPart.List(
                "Stahlhelm und Splitterweste aus Manganstahl. Ein Polster darunter genügt, eine Kette braucht es nicht.",
                $"Ein voller Satz hält {Percent(ArmorParts.SplinterHolds)} von Sprengungen und Steinschlag ab."),
            LexiconPart.Recipes(Range(EpochIds.Armor, ArmorParts.BodySpots)),
            LexiconPart.Heading("Strom: Schweißerschutz"),
            LexiconPart.List(
                "Dickes Spaltleder direkt über der Kleidung. Gegen Zähne und Klingen hilft es wenig.",
                $"Ein voller Satz hält {Percent(ArmorParts.WeldingHolds)} von Feuer, Lava, Glut, heißen Quellen und Blitz ab."),
            LexiconPart.Recipes(Range((ushort)(EpochIds.Armor + ArmorParts.BodySpots), ArmorParts.BodySpots)),
            LexiconPart.Heading("Moderne: Schutzweste"),
            LexiconPart.List(
                "Schutzgewebe mit Keramikplatten, ebenfalls direkt über der Kleidung. Sie bremst kaum und stört beim Zielen nicht.",
                $"Zum gewöhnlichen Schutz nimmt ein voller Satz jeder Kugel noch {Percent(ArmorParts.CeramicHolds)} der Wucht."),
            LexiconPart.Recipes(Range((ushort)(EpochIds.Armor + 2 * ArmorParts.BodySpots), ArmorParts.BodySpots)),
            LexiconPart.Heading("Visiere"),
            LexiconPart.Recipes(Range((ushort)(EpochIds.Armor + 3 * ArmorParts.BodySpots), 3)),
            LexiconPart.Text("Fehlt ein Teil, zählt der Vorteil nur für die Stellen, die bedeckt sind. Abgenutzte Teile flickst du am Rüstungsständer."),
            LexiconPart.See("guide:ruestung", "guide:zweite_ruestung", "guide:tiegelstahl", "guide:gummi"),
        ],
            parts);
    }

    private static LexiconPage ClothesPage()
    {
        ushort[] all = [.. EpochClothes.Ids];
        static string Name(ushort id) => ItemRegistry.Get(id).Name;
        return new LexiconPage("guide:moderne_kleidung", Lexicon.Craft, "Moderne Kleidung",
        [
            LexiconPart.Text("Mit Kunstfaser, Gummi und Funktionsstoff kommt eine neue Garderobe. Genäht wird sie im Raster mit dem Nähzeug."),
            LexiconPart.Table([.. all.GroupBy(id => ArmorRules.SlotOf(id)).OrderBy(g => g.Key).Select(g => $"{ArmorRules.SlotName(g.Key)}|{string.Join(", ", g.Select(Name))}").Prepend("Feld|Stücke")]),
            LexiconPart.Heading("Was zusammenpasst"),
            LexiconPart.List([.. EpochClothes.Outfits.Select(o => $"{o.Name}: {string.Join(", ", o.Keys.Select(k => Name(Wardrobe.Of(k))))}.")]),
            LexiconPart.Heading("Farben"),
            LexiconPart.Text("Diese Stücke nehmen im Fass jede Farbe an, wie die Leinenkleider. Aus gefärbtem Leinen genäht sind sie gleich farbig:"),
            LexiconPart.Show([.. all.Where(id => Wardrobe.Dyeable.Contains(id))]),
            LexiconPart.Heading("Rezepte"),
            LexiconPart.Recipes(all),
            LexiconPart.See("guide:garderobe", "guide:kleidung", "guide:gummi", "guide:wetter"),
        ],
            all);
    }
}
