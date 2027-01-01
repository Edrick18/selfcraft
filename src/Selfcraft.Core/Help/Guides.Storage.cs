using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> StoragePages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;

        // ---------------- Truhen, Lagerbrett und Lagerhaus ----------------
        yield return new LexiconPage("guide:lager", Storage, "Truhen, Lagerbrett und Lagerhaus",
            [
                LexiconPart.Text($"Ein Standkorb aus Schilf hat {ReedBaskets.Slots} Felder, ein Vorratsgefäß aus Ton {ContainerRules.SlotCount(ContainerKind.Vessel)}, eine Truhe aus Brettern {ContainerRules.ChestSlots}. Verbindet man sie über Lagerleitungen mit einem Lagerbrett, sieht und nutzt man alles an einer Stelle: das Lager."),
                LexiconPart.Heading("Aufbauen"),
                LexiconPart.List(
                    "Truhen, Vorratsgefäße, Standkörbe, Annahme- und Ausgabetruhen und Lagerleitungen verbinden sich, wenn sie Seite an Seite stehen.",
                    "Lagerbrett, Lagerbuch, Lagerkontor, Lagerhaus, Lagerzugang und Lagermelder sind keine eigenen Blöcke: mit Rechtsklick an eine Seite einer Lagerleitung setzen. Abbauen gibt das Teil zurück.",
                    "Rechtsklick auf das Lagerbrett öffnet das große Raster. Wer mehr als 8 Blöcke weggeht, schließt es."),
                LexiconPart.Heading("Bedienen"),
                LexiconPart.Table(
                    "Aktion|Wirkung",
                    "Klick auf einen Eintrag|ein Stapel an den Mauszeiger",
                    "Rechtsklick|ein halber Stapel",
                    "Umschalt+Klick|direkt ins Inventar",
                    "Mit Gegenstand am Mauszeiger ins Raster klicken|einlagern (Rechtsklick: nur eines)",
                    "Umschalt+Klick im eigenen Gepäck|diesen Stapel einlagern",
                    "Knopf „Taschen einlagern“|alles aus den Taschen (nicht aus der Schnellleiste)",
                    "Strg+Klick (ab Lagerbuch)|oben anheften"),
                LexiconPart.Text("Oben sucht man im Feld „Im Lager suchen“ und sortiert nach Name oder Menge (ab dem Lagerbuch auch nach Sorte und zuletzt genutzt). Am Lagerbrett lässt sich auch herstellen: Fehlende Zutaten holt das Rezept aus dem Lager, Werkzeuge aus dem Inventar; leere Rasterfelder füllen sich danach nach."),
                LexiconPart.Heading("Die vier Stufen"),
                LexiconPart.Table(
                    "Stufe|neu dazu",
                    "Lagerbrett|Suche, Sortieren nach Name und Menge",
                    "Lagerbuch|Reiter nach Sorten, Anheften, Raster größer oder kleiner, Sortieren auch nach Sorte und zuletzt genutzt",
                    "Lagerkontor|Annahme- und Ausgabetruhen arbeiten",
                    "Lagerhaus|Lagerzugänge nehmen von Trichtern, Rutschen, Bändern und Greifern an, Lagermelder warnen"),
                LexiconPart.Recipes(BlockIds.ReedBasket, BlockIds.Chest, BlockIds.StoragePipe, BlockIds.Terminal1, BlockIds.Terminal2, BlockIds.Terminal3, BlockIds.Terminal4),
                LexiconPart.Text($"Mit Strom kommt das Funkbrett dazu. Es kann so viel wie das Lagerhaus und findet Truhen bis {Electrics.RadioRange} Blöcke weit ohne Leitung (siehe Elektrische Lampen und Geräte)."),
                LexiconPart.Heading("Truhen und Regeln"),
                LexiconPart.List(
                    "Rechtsklick auf eine Truhe öffnet sie. Umschalt+Klick legt Dinge schnell hinein oder heraus.",
                    "Jede Truhe hat eine Regel: Alles, Rohstoffe, Essen, Bauen, Werkzeug, Acker oder „Nur Sorte am Mauszeiger“ (dafür den Gegenstand zuerst aufnehmen, dann den Knopf drücken).",
                    "Beim Einlagern bekommen zuerst die Truhen mit passender Regel die Dinge, dann eine „Alles“-Truhe, die die Sorte schon enthält, dann irgendeine „Alles“-Truhe. Truhen mit unpassender Regel bekommen nichts."),
                .. Content.VariantPages.Stores(),
                LexiconPart.Heading("Annahme- und Ausgabetruhe (ab Lagerkontor)"),
                LexiconPart.List(
                    "Annahmetruhe: Was hineinkommt und zu ihrer Regel passt, wandert jede Sekunde ins Lager.",
                    "Ausgabetruhe: Sorte am Mauszeiger halten und „Sorte vom Mauszeiger“ drücken (mit leerem Zeiger: keine), Menge mit den Knöpfen für 1, 8 oder 64 einstellen. Sie hält diesen Vorrat bereit, aus Truhen und Gefäßen."),
                LexiconPart.Recipes(BlockIds.InputChest, BlockIds.OutputChest),
                LexiconPart.Heading("Lagerzugang und Lagermelder (ab Lagerhaus)"),
                LexiconPart.List(
                    "Lagerzugang: Was Trichter, Rutschen, Bänder und Greifer bringen, geht ins Lager. Mit gewählter Sorte und Vorrat füllt er Behälter direkt daneben bis dahin auf. Sitzt er an einer Leitung, nur den Behälter vor seiner Front. Greifer holen aus ihm nur die gewählte Sorte.",
                    "Lagermelder: Sorte und Grenze wählen (mit leerem Mauszeiger: keine Sorte). Sinkt der Vorrat darunter, leuchtet er und meldet es im Chat.",
                    "Beide arbeiten erst mit einem Lagerhaus im selben Lager oder mit einem Funkbrett im Umkreis."),
                LexiconPart.Recipes(BlockIds.StoragePort, BlockIds.StorageAlarm),
                LexiconPart.See("guide:foerdern", "guide:karren", "guide:stromgeraete", "guide:zellen", "guide:fertiger", "guide:herstellen", "guide:steuerung"),
            ],
            [
                BlockIds.Chest, BlockIds.StoragePipe, BlockIds.Terminal1, BlockIds.Terminal2, BlockIds.Terminal3, BlockIds.Terminal4,
                BlockIds.InputChest, BlockIds.OutputChest, BlockIds.StoragePort, BlockIds.StorageAlarm, .. Content.VariantPages.StoreIds,
            ]);

        // ---------------- Förderband, Rutschen und Greifer ----------------
        yield return new LexiconPage("guide:foerdern", Storage, "Förderband, Rutschen und Greifer",
            [
                LexiconPart.Text("Diese Teile bewegen Gegenstände von selbst, von Kisten zu Maschinen und ins Lager. Alle Dinge, die auf dem Boden oder auf einem Band liegen, lassen sich so weiterreichen."),
                LexiconPart.Heading("Trichter"),
                LexiconPart.List(
                    "Braucht keine Kraft. Jede halbe Sekunde nimmt er ein Stück aus den Ergebnisfeldern des Behälters über ihm oder liest liegende Dinge oben auf.",
                    "Er gibt eines nach unten weiter: in einen Behälter, Lagerzugang, ein Band oder eine Rutsche.",
                    $"Er hat {ContainerRules.HopperSlots} Felder."),
                LexiconPart.Heading("Rutsche"),
                LexiconPart.List(
                    "Braucht keine Kraft und speichert nichts. Was oben darauf fällt, rutscht hinab. Das untere Ende zeigt in deine Blickrichtung beim Setzen.",
                    "Am Ende gehen die Dinge in einen Behälter oder Lagerzugang davor oder eine Stufe tiefer, oder in die nächste, tiefer gesetzte Rutsche, sonst fallen sie heraus. Vor einer Wand bleiben sie liegen."),
                LexiconPart.Recipes(BlockIds.Hopper, BlockIds.Chute),
                LexiconPart.Heading("Förderband"),
                LexiconPart.List(
                    "Das Band wird von der Rolle angetrieben. Die Kraft kommt an der Rolle von der Seite, quer zur Bahn.",
                    $"Eine Bahn ist eine gerade Reihe in gleicher Richtung. Sie läuft mit der schnellsten angetriebenen Rolle darin, höchstens {Belt.MaxLane} Blöcke weit von ihr.",
                    $"Eine Rolle braucht {Mechanics.Demand(BlockIds.BeltRoller)} Kraft. Mit Dampfantrieb läuft das Band etwa {Belt.Speed(PowerNet.SteamSpin):0.0} Blöcke je Sekunde. Dinge und Spieler fahren mit.",
                    $"Das Gummiförderband der Industrie läuft auf Stahlrollen {BeltKind.Rubber.SpeedFactor:0}-mal so schnell, trägt bis {BeltKind.Rubber.MaxLane} Blöcke weit und lässt sich bis {BeltKind.Rubber.MaxLink} Blöcke lang ziehen. Mit Holz verbindet es sich nicht.",
                    "Am Ende fallen die Dinge in Behälter oder Lagerzugang davor (gleiche Höhe oder eins höher) oder in eine Rutsche davor. Vor niedrigen Blöcken bleiben sie am Bandende liegen."),
                LexiconPart.Heading("Band mit dem Bandverbinder ziehen"),
                LexiconPart.List(
                    "Zwei Rollen derselben Sorte in gerader Linie setzen (nach Norden-Süden oder Osten-Westen), auf gleicher Höhe oder in einer Schräge von 45 Grad (Höhenunterschied so groß wie der Abstand, mindestens 2).",
                    "Mit dem Bandverbinder in der Hand Rechtsklick auf die erste, dann auf die zweite Rolle. Die fehlenden Förderbänder kommen aus dem Inventar. Die Bahn läuft von der ersten zur zweiten.",
                    "Noch ein Rechtsklick auf die erste Rolle bricht ab.",
                    $"Höchstens {Belt.MaxLinkLength} Blöcke mit beiden Rollen. Über Schrägen müssen 3 Blöcke frei bleiben. Schrägen baut nur der Bandverbinder."),
                LexiconPart.Recipes(BlockIds.Conveyor, BlockIds.BeltRoller, Content.EpochIds.RubberBelt, Content.EpochIds.RubberRoller, ItemIds.BandLink),
                LexiconPart.Heading("Greifer"),
                LexiconPart.List(
                    $"Braucht Kraft von oben ({Mechanics.Demand(BlockIds.Grabber)}). Er greift hinter sich und legt vor sich ab; beim Setzen zeigt er von dir weg.",
                    "Bei voller Kraft ein Stück je halbe Sekunde.",
                    "Er nimmt aus Truhen, Maschinen und anderen Behältern (bei Maschinen nur aus den Ergebnisfeldern, aus der Esse nur Durchgeglühtes, vom Amboss nur Fertiges vor einem Hammerwerk), aus einem Lagerzugang (nur mit gewählter Sorte) oder lose Dinge am Boden und auf einem Band.",
                    "Öfen und Gestelle geben ihm nur, was fertig ist: Backofen, Zementationsofen, offener Steinsarg, Waschmaschine, Räucher- und Trockengestell, Reuse, Butterfass und der volle Eimer der Obstpresse. Halbgares, Rohes und Köder bleiben liegen.",
                    "In Obstpresse, Räucher- und Trockengestell, Reuse und Dreschmaschine legt er auch nach.",
                    "Im Fenster: „Nur Sorte vom Mauszeiger“. Mit leerem Mauszeiger nimmt er wieder alles."),
                LexiconPart.Recipes(BlockIds.Grabber),
                LexiconPart.Heading("Archimedische Schraube"),
                LexiconPart.List(
                    $"Fördert nach oben und braucht Kraft ({Content.Thrown.ScrewLift.Demand}); die Welle geht senkrecht hindurch, mehrere übereinander drehen sich gemeinsam.",
                    "Sie nimmt aus dem Behälter darunter (bei Maschinen nur Ergebnisse) oder was dort liegt, und gibt in den Behälter, das Band, die Rutsche oder die Schraube darüber.",
                    "Die mit Anschluss nimmt zusätzlich von der Seite ihres Stutzens an und gibt dort ab, wenn oben nichts hingeht. Von anderen Seiten nimmt keine etwas."),
                LexiconPart.Recipes(Content.Thrown.ScrewLift.Straight, Content.Thrown.ScrewLift.Ported),
                LexiconPart.See("guide:lager", "guide:raeder", "guide:maschinen"),
            ],
            [BlockIds.Conveyor, BlockIds.BeltRoller, Content.EpochIds.RubberBelt, Content.EpochIds.RubberRoller, ItemIds.BandLink, BlockIds.Chute, BlockIds.Hopper, BlockIds.Grabber, Content.Thrown.ScrewLift.Straight, Content.Thrown.ScrewLift.Ported]);

        // ---------------- Karren ----------------
        yield return new LexiconPage("guide:karren", Storage, "Karren",
            [
                LexiconPart.Text($"Der Karren trägt {ContainerRules.CartSlots} Felder Ladung und folgt dir, wenn du ihn anspannst. Er bremst dich nicht."),
                LexiconPart.List(
                    $"Mit {N(ItemIds.Cart)} in der Hand Rechtsklick auf festen Boden: abstellen.",
                    "Rechtsklick auf den Karren: Ladung öffnen.",
                    "Umschalt+Rechtsklick: anspannen oder abspannen. Führst du gerade ein Tier, kommt er hinter das Tier.",
                    "Linksklick auf einen leeren Karren: wieder aufheben. Einen beladenen muss man erst ausräumen.",
                    "Angespannt folgt er dir, sobald du ein paar Schritte weg bist, und nimmt Stufen von einem Block.",
                    "Weiter als 12 Blöcke, oder wenn du stirbst, reißt er sich los."),
                LexiconPart.Recipes(ItemIds.Cart),
                LexiconPart.See("guide:lager", "guide:steuerung"),
            ],
            [ItemIds.Cart]);
    }
}
