using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Preserves: Herkunft, Hinweise und die beiden Lexikonseiten.</summary>
public sealed partial class PreservesPack
{
    public override string? Source(ushort id) => PreserveIds.Is(id) ? SourceOf(PreserveIds.ItemOf(id)) : id switch
    {
        PreserveIds.Jar => "Abstellen und mit Rechtsklick füllen: vier Stücke Obst, Gemüse oder Fleisch, oder zwei Portionen aus dem Kochtopf.",
        PreserveIds.JarOpen => "Ein gefülltes, offenes Glas. Mit Gummiring und Glasdeckel oder mit einem Korken verschließen.",
        PreserveIds.JarRing => "Der Gummiring liegt auf dem Rand. Jetzt fehlt der Glasdeckel.",
        PreserveIds.JarClosed => $"Gummiring und Glasdeckel sitzen. Eingekocht hält es {Canning.GlassYears:0} Jahre.",
        PreserveIds.JarLoose => "Hier fehlt der Gummiring unter dem Deckel. Es zieht Luft und hält nur wenige Tage.",
        PreserveIds.JarCork => "Mit Korken verschlossen. Nach dem Einkochen mit Bienenwachs abdichten.",
        PreserveIds.JarWaxed => "Korken und Wachs halten das eingekochte Glas ein Jahr lang dicht.",
        PreserveIds.Ring => "Kommt zwischen Glas und Glasdeckel. Beim Öffnen bekommst du ihn zurück.",
        PreserveIds.Lid => "Gehört mit einem Gummiring auf ein volles Einmachglas.",
        PreserveIds.Cork => "Aus Eichenrinde geschnitten. Verschließt ein volles Einmachglas ohne Gummi.",
        PreserveIds.Tinplate => "Eisenblech mit einer Haut aus Zinn. Es rostet nicht und taugt für Dosen.",
        PreserveIds.Can => "Abstellen und wie ein Einmachglas füllen, dann Deckel auflegen und verschließen.",
        PreserveIds.CanLid => "Auf eine volle Dose legen, dann mit Lot oder Hammer verschließen.",
        PreserveIds.CanOpen => "Eine gefüllte, offene Dose. Ihr fehlt der Deckel.",
        PreserveIds.CanLidded => "Der Deckel liegt nur auf. Mit Lot verlöten oder mit dem Hammer falzen.",
        PreserveIds.CanSealed => $"Im Druckkessel eingekocht hält sie {Canning.CanYears:0} Jahre. Abstellen und mit dem Dosenöffner öffnen.",
        PreserveIds.CanUsed => "Bleibt von einer leer gegessenen Dose. Daraus wird Weißblech, ein Blechbecher oder eine Laterne.",
        PreserveIds.Label => "Auf ein verschlossenes Glas oder eine Dose kleben. Seine Farbe zeigt, was darin ist.",
        PreserveIds.Opener => $"Öffnet eine abgestellte Dose in {Canning.OpenerTurns} Zügen. Mit dem Messer sind es {Canning.KnifeCuts}.",
        PreserveIds.TinCup => "Aus einer leeren Dose gehämmert. Trinkgefäß wie der Tonbecher.",
        _ => null,
    };

    private static string? SourceOf(ushort id) => id switch
    {
        PreserveIds.Bath => $"Auf eine Feuerstelle oder einen Herd stellen und {Canning.KettleLiters} l Wasser eingießen. Kocht vier Einmachgläser ein.",
        PreserveIds.Cooker => $"Unter Druck wird das Wasser heißer. Kocht {Canning.Places * Canning.CansPerPlace} Dosen oder vier Bügelgläser ein, schneller als der Einkochkessel.",
        PreserveIds.Seamer => "Füllt Dosen und falzt die Deckel. Die Welle sitzt hinten und läuft mit Dampf, Strom, Wind oder Wasser.",
        PreserveIds.CanLantern => "Eine gelöcherte Dose mit einer Kerze darin.",
        _ => null,
    };

    public override bool Explains(ushort id) => PreserveIds.IsItem(id) || PreserveIds.Is(id) && PreserveIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.Beeswax => "Dichtet den Korken eines eingekochten Einmachglases ab",
        OreIds.SilverSolder or OreIds.LeadSolder => "Verlötet den Deckel einer Konservendose",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages()
    {
        static string Span(double days) => $"{days:0} Tage";
        ushort[] jars = [PreserveIds.Jar, PreserveIds.Ring, PreserveIds.Lid, PreserveIds.Cork, PreserveIds.Label, PreserveIds.Bath],
            cans = [PreserveIds.Tinplate, PreserveIds.Can, PreserveIds.CanLid, PreserveIds.Opener, PreserveIds.Cooker, PreserveIds.Seamer, PreserveIds.TinCup, PreserveIds.CanLantern];

        yield return new LexiconPage("guide:einmachen", Lexicon.Craft, "Einmachen",
        [
            LexiconPart.Text("Im verschlossenen, eingekochten Glas hält Essen Jahre. Sobald du es öffnest, verdirbt es wie anderes auch."),
            LexiconPart.Heading("Schritt für Schritt"),
            LexiconPart.List(
                "Einmachglas mit Umschalt + Rechtsklick abstellen.",
                "Füllen: Rechtsklick mit Obst, Gemüse, Fleisch oder Fisch, vier Stücke je Glas. Mit dem Kochtopf in der Hand füllst du Suppe, Eintopf, Brei, Kompott oder Marmelade ab.",
                "Erst den Gummiring auf den Rand legen, dann den Glasdeckel.",
                $"Einkochkessel auf eine brennende Feuerstelle oder einen Herd setzen, {Canning.KettleLiters} l Wasser eingießen und die Gläser mit Rechtsklick hineinstellen.",
                "Fertige Gläser mit leerer Hand herausnehmen. Mit Umschalt kommen auch die heraus, die noch nicht fertig sind."),
            LexiconPart.Heading("Ohne Gummi"),
            LexiconPart.Text("Ein Korken aus Eichenrinde verschließt das Glas auch. Nach dem Einkochen mit Bienenwachs bestreichen, sonst hält es nur kurz. Ab und zu sitzt ein Korken nicht dicht, dann noch einmal einkochen."),
            LexiconPart.Heading("Kochzeit und Haltbarkeit"),
            LexiconPart.Table(
            [
                "Inhalt|Im Einkochkessel|Im Druckkessel",
                "Obst, Marmelade|60 Sekunden|24 Sekunden",
                "Gemüse, Suppe, Brei|90 Sekunden|36 Sekunden",
                "Fleisch, Fleischeintopf|120 Sekunden|48 Sekunden",
            ]),
            LexiconPart.Table(
            [
                "Verschluss|Hält",
                $"Gummiring und Bügel|{Canning.GlassYears:0} Jahre",
                $"Korken mit Wachs|{Canning.WaxYears:0} Jahr",
                $"Korken ohne Wachs|{Span(Canning.CorkDays)}",
                $"Zu kurz gekocht|{Span(Canning.ShortDays)}",
                $"Undicht|{Span(Canning.LeakyDays)}",
                $"Geöffnet|{Span(Canning.OpenDays)}",
            ]),
            LexiconPart.Text("Im Keller und im Kühlschrank hält alles noch länger."),
            LexiconPart.Heading("Was man am Glas sieht"),
            LexiconPart.List(
                "Klarer Saft: gut. Trüber Saft: zu kurz gekocht.",
                "Blasen unter dem Deckel und Saft am Hals: undicht.",
                "Schimmel und brauner Inhalt: verdorben. Davon wirst du krank. Umschalt + Rechtsklick mit leerer Hand kippt es aus, das Glas bleibt."),
            LexiconPart.Heading("Öffnen und Essen"),
            LexiconPart.Text("Benutzen-Taste halten öffnet das Glas in der Hand, Ring und Deckel bekommst du zurück. Danach isst du Stück für Stück daraus. Suppe schöpfst du auch mit einer Schüssel aus dem abgestellten Glas."),
            LexiconPart.Recipes(jars)
        ], [.. jars, PreserveIds.JarOpen, PreserveIds.JarRing, PreserveIds.JarClosed, PreserveIds.JarLoose, PreserveIds.JarCork, PreserveIds.JarWaxed]);

        yield return new LexiconPage("guide:konserven", Lexicon.Craft, "Konservendosen",
        [
            LexiconPart.Text($"Eine Konservendose hält {Canning.CanYears:0} Jahre und lässt sich stapeln. Dosen entstehen aus Weißblech, also verzinntem Eisenblech."),
            LexiconPart.Heading("Von Hand"),
            LexiconPart.List(
                "Leere Dose abstellen und füllen wie ein Einmachglas.",
                $"Dosendeckel auflegen. Mit Silberlot oder Bleilot verlöten oder mit {Canning.HammerBlows} Hammerschlägen falzen.",
                $"Im Druckkessel einkochen: {Canning.CansPerPlace} gleiche Dosen je Platz, vier Plätze. Der Deckel geht von selbst auf, wenn alles fertig ist.",
                "Umschalt + Rechtsklick lässt vorher den Dampf ab. Was noch nicht fertig war, hält dann nur wenige Tage."),
            LexiconPart.Heading("Mit der Falzmaschine"),
            LexiconPart.Text($"Dosen, Deckel und Füllung mit Rechtsklick einlegen oder mit Greifer und Förderband zuführen. An der Welle verschließt sie alle {CanLine.SecondsPerCan:0} Sekunden eine Dose. Die Dosen müssen danach noch in den Druckkessel. Gerichte aus dem Kochtopf füllt man von Hand ab."),
            LexiconPart.Heading("Öffnen"),
            LexiconPart.List(
                $"Dose abstellen, dann {Canning.OpenerTurns}-mal Rechtsklick mit dem Dosenöffner. Ein Messer braucht {Canning.KnifeCuts} Schnitte.",
                "Eine aufgeblähte Dose mit Rost am Falz ist verdorben."),
            LexiconPart.Heading("Leere Dosen"),
            LexiconPart.Text("Zwei leere Dosen geben wieder ein Weißblech. Aus einer wird ein Blechbecher oder mit einer Kerze eine Laterne."),
            LexiconPart.Recipes(cans)
        ], [.. cans, PreserveIds.CanOpen, PreserveIds.CanLidded, PreserveIds.CanSealed, PreserveIds.CanUsed]);
    }
}
