using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>
/// Lexikon: Erzscanner und Stirnlampe als eigene Artikel, dazu die Abschnitte über Betten, Fernwaffen und Heilmittel für Strom und Moderne
/// in den vorhandenen Artikeln (Schlafen, Jagd, Heilmittel). Alle Zahlen aus den Regeln.
/// </summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> OutfitPages()
    {
        double seconds = ElectricItems.ChargePerSecond;

        yield return new LexiconPage("guide:erzscanner", Metals, "Erzscanner",
            [
                LexiconPart.Text("Der Erzscanner horcht in den Fels und zeigt auf seinem kleinen Schirm, wo ungefähr Erz liegt. Er führt dich in die richtige Gegend; den Block findest du selbst."),
                LexiconPart.Heading("Bedienen"),
                LexiconPart.List(
                    "In die Hand nehmen, in die Richtung schauen, die dich interessiert, und rechts klicken. Der Ping läuft über den Schirm, dahinter bleiben die Leuchtpunkte stehen.",
                    $"Er hört {OreScan.Range} Blöcke weit, vor allem dorthin, wohin du schaust, auch schräg nach oben und unten. Hinter dir hört er nichts.",
                    "Auf dem Schirm ist oben, wohin du schaust. Drehst du dich, drehen sich die Punkte mit, und das N zeigt nach Norden. Die Ringe liegen je vier Blöcke auseinander.",
                    "Nach einer Weile verblassen die Punkte. Bist du ein Stück gegangen, schick einen neuen Ping."),
                LexiconPart.Heading("Was die Punkte sagen"),
                LexiconPart.Table([
                    "Erz|Farbe des Punkts",
                    .. OreScan.Kinds.Select(k => $"{k.Name}|{DotColour(k.Name)}")]),
                LexiconPart.List(
                    "Ein heller Punkt ist nah, ein schwacher weit weg oder tief unter dir. Ob das Erz über oder unter dir liegt, sagt er nicht: Schau steiler nach unten oder oben und schick noch einen Ping.",
                    "Zwei Pings von verschiedenen Stellen aus verraten mehr als einer: Wo sich die Richtungen kreuzen, lohnt der Schacht.",
                    "Lose Erzbrocken und alles, was kein Erz ist, zeigt er nicht."),
                LexiconPart.Heading("Akku"),
                LexiconPart.List(
                    $"Eine Ladung reicht für {Outfit.ScannerCharge - 1} Pings. Wie voll er ist, steht unten rechts auf dem Schirm. Blinkt es dort rot, ist er leer.",
                    $"Die Ladestation lädt ihn in {(Outfit.ScannerCharge - 1) / seconds:0} Sekunden, wenn sie vollen Strom hat."),
                LexiconPart.Recipes(ItemIds.OreScanner),
                LexiconPart.See("guide:erze", "guide:stirnlampe", "guide:stromgeraete", "guide:hoehlen"),
            ],
            [ItemIds.OreScanner]);

        yield return new LexiconPage("guide:stirnlampe", Life, "Stirnlampe",
            [
                LexiconPart.Text("Eine elektrische Lampe am Kopf: Beide Hände bleiben frei, und das Licht fällt dorthin, wohin du schaust."),
                LexiconPart.Heading("Tragen und schalten"),
                LexiconPart.List(
                    "Im Charakterfenster (~character~) hat sie ein eigenes Feld, „Stirn“, oben bei der Kleidung. Umschalt+Klick im Inventar setzt sie auf. Mütze, Hut, Kapuze oder Helm trägst du dazu wie immer.",
                    "F schaltet sie ein und aus. Am Amboss, beim Meißeln und beim Tonformen gehört F dem Werkzeug; dort hilft ein Rechtsklick auf das Feld „Stirn“."),
                LexiconPart.Heading("Licht"),
                LexiconPart.List(
                    $"Sie ist so hell wie die hellste Lampe in der Hand (Licht {Outfit.HeadlampLight} von {LightRegion.MaxLight}). Ihr Strahl reicht etwa {Outfit.BeamRange:0} Blöcke weit.",
                    "Sie schützt dich vor Monstern genau wie eine Lampe in der Hand: Solange sie brennt, stehst du im Licht, und kein Monster verfolgt dich oder greift dich an, solange du es nicht triffst. Wölfe und Bären stört sie nicht.",
                    "Regen und Wasser machen ihr nichts aus."),
                LexiconPart.Heading("Akku"),
                LexiconPart.List(
                    $"Voll leuchtet sie {(Outfit.HeadlampCharge - 1) / Outfit.HeadlampDrain / 60:0} Minuten. Ausgeschaltet verbraucht sie nichts.",
                    $"Ist der Akku leer, geht sie aus. Zum Laden kommt sie in die Ladestation ({(Outfit.HeadlampCharge - 1) / seconds:0} Sekunden bei vollem Strom). Für lange Wege unter der Erde gehören Fackeln trotzdem ins Gepäck."),
                LexiconPart.Recipes(ItemIds.Headlamp),
                LexiconPart.See("guide:licht", "guide:hoehlen", "guide:stromgeraete", "guide:erzscanner"),
            ],
            [ItemIds.Headlamp]);
    }

    /// <summary>Wie der Leuchtpunkt dieses Erzes aussieht, in Worten (die Farbe selbst steht in <see cref="OreScan.Kinds"/>).</summary>
    private static string DotColour(string ore) => ore switch
    {
        "Kupfer" => "orange", "Zinn" => "silbern", "Eisen" => "rot", "Kohle" => "violett", "Salpeter" => "blassgelb", "Phosphorit" => "grün", "Gold" => "goldgelb", "Salz" => "rosa",
        "Zink" => "hellbraun", "Wismut" => "türkis", "Chrom" => "blau", "Schwefel" => "gelbgrün", "Blei" => "graublau", "Silber" => "weiß", "Nickel" => "sandfarben", _ => "–",
    };

    /// <summary>Abschnitt im Artikel „Schlafen“: die beiden Betten mit Strom.</summary>
    private static IEnumerable<LexiconPart> OutfitBedParts() =>
    [
        LexiconPart.Heading("Betten mit Strom"),
        LexiconPart.List(
            $"Heizdeckenbett: Mit Strom wärmt die Decke um {Outfit.HeatedWarmth:0} °C. Darin schläfst du auch im tiefsten Winter und auch dann ein, wenn du durchgefroren bist. "
            + $"Sie braucht {Outfit.HeatBedWatts:0} W, aber nur in der Nacht. Ohne Strom ist es ein gewöhnliches Bett.",
            "Verstellbett: Nachts liegt es flach, und am Kopfende brennt eine Leselampe. Ihr Licht hält Monster vom Bett fern. "
            + $"In der Dämmerung klingelt der Wecker und weckt alle Schläfer im Umkreis von {Outfit.AlarmRange:0} Blöcken, dann fährt die Lehne hoch. So hast du mehr vom Tag. "
            + $"Es braucht am Tag {Outfit.ComfortDayWatts:0} W, nachts {Outfit.ComfortNightWatts:0} W. Ohne Strom liegt es immer flach, und niemand wird geweckt.",
            "Das Kabel darf an jede Seite eines der beiden Teile."),
    ];

    /// <summary>Abschnitte im Artikel „Jagd“: Druckluftharpune und Betäubungsgewehr.</summary>
    private static IEnumerable<LexiconPart> OutfitHuntParts() =>
    [
        LexiconPart.Heading("Druckluftharpune"),
        LexiconPart.List(
            "Laden und schießen wie bei der Armbrust. Die Harpune hängt an einer Leine: Was sie trifft, holt die Winde heran, lebend oder tot. Große Tiere kommen langsamer.",
            $"Die Harpune selbst kommt immer zurück, auch nach einem Fehlschuss. Eine genügt. Die Leine ist {Outfit.LineLength:0} Blöcke lang.",
            "Gut für Tiere jenseits von Wasser oder Schlucht. Monster reißen sich gleich los.",
            $"Ein Schuss kostet Ladung; voll reicht sie für {(Outfit.HarpoonCharge - 1) / Outfit.HarpoonShotCharge}. Laden in der Ladestation."),
        LexiconPart.Heading("Betäubungsgewehr"),
        LexiconPart.List(
            "Es tötet nicht. Das getroffene Tier läuft noch ein paar Schritte und legt sich dann schlafen. Der Rest der Herde merkt nichts. Ein Raubtier greift dich an, bis der Pfeil wirkt.",
            $"Kleine Tiere schlafen schneller ein und länger, etwa {Outfit.SleepSeconds:0} Sekunden, große kürzer. Ein zweiter Pfeil verlängert den Schlaf.",
            "Rechtsklick auf ein schlafendes Tier nimmt es ans Seil: Du ziehst es hinter dir her, in den Pferch oder auf die Weide. Noch ein Rechtsklick lässt es los. Wer es schlägt, weckt es.",
            $"Voll geladen reicht der Akku für {(Outfit.DartCharge - 1) / Outfit.DartShotCharge} Schüsse. Monster schlafen nicht ein."),
    ];

    /// <summary>Abschnitt im Artikel „Heilmittel und Verarzten“: Kühlkompresse und Sprühverband, wenn sie dabei sind.</summary>
    private static IEnumerable<LexiconPart> OutfitHealParts(IReadOnlyList<ItemDef> heals)
    {
        if (heals.All(d => d.Id != ItemIds.CoolPad)) return [];
        return
        [
            LexiconPart.Heading("Aus dem Kühlschrank und aus der Dose"),
            LexiconPart.List(
                $"Kühlkompresse: Im Raster entsteht eine Gelkompresse. Leg sie {Outfit.GelHours:0} Stunden in einen Kühlschrank mit Strom, dann ist sie durchgekühlt und hilft. In der Gefriertruhe geht es {Stainless.GelFaster}-mal so schnell. "
                + "Sie ist aus Kräutern gemacht und verdirbt. Im Kühlschrank hält sie sich wochenlang, im Gepäck nicht lange.",
                $"Sprühverband: Eine Dose hält {Outfit.SprayUses} Anwendungen und verdirbt nie, also das Richtige für lange Reisen. "
                + $"Der Nebel hilft auch jedem Mitspieler, der höchstens {Outfit.SprayRange:0} Blöcke entfernt steht."),
            LexiconPart.Recipes(ItemIds.GelPad, ItemIds.SprayBandage),
        ];
    }
}
