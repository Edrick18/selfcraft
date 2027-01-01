using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Die Artikel des Pakets im Lexikon: Kreativmodus, Zuschauen, Lava und heiße Quellen, Gewitter und Blitzableiter.</summary>
public static class ModePages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:kreativ", Lexicon.Start, "Kreativmodus",
        [
            LexiconPart.Text("Im Kreativmodus baust du ohne Grenzen: alles, was es gibt, kein Hunger und kein Schaden. Dein Gepäck ist dasselbe wie im Überleben: Was du nimmst oder verbaust, bleibt auch danach so. Leben, Sättigung und Wirkungen kommen beim Zurückschalten wieder, wie sie waren."),
            LexiconPart.Heading("Wechseln"),
            LexiconPart.List(
                "/gamemode kreativ und /gamemode überleben, kurz /gm 2 und /gm 1.",
                "/gamemode kreativ <Spieler> schaltet jemand anderen um.",
                "Umschalten dürfen nur der Besitzer der Welt und Admins, Gäste nicht."),
            LexiconPart.Heading("Fliegen"),
            LexiconPart.List(
                "Zweimal ~jump~ schaltet das Fliegen an und aus.",
                "~flymode~ wechselt die Flugart: aus, Fliegen, Fliegen durch Blöcke.",
                "~jump~ steigt, ~sneak~ sinkt, ~sprint~ ist doppelt so schnell.",
                "~flyslower~ langsamer, ~flyfaster~ schneller, in kleinen Schritten mit ~flyslowerfine~ und ~flyfasterfine~. Das Tempo zählt auch beim Gehen."),
            LexiconPart.Heading("Bauen"),
            LexiconPart.List(
                "Abbauen geht sofort, auch mit leerer Hand; der Block gibt dabei nichts her.",
                "Gesetzte Blöcke und Saatgut werden nicht verbraucht, und nichts nutzt sich ab. Einlegen, Gießen, Füttern und Schießen verbrauchen wie im Überleben.",
                "~pickblock~ holt den angesehenen Block in die Hand, auch wenn du keinen hast."),
            LexiconPart.Heading("Kreativinventar"),
            LexiconPart.List(
                "Im Inventar (~inventory~) hat die Liste rechts alle Gegenstände, jeden Baustoff einzeln, mit Suchfeld. Herstellraster und Tascheninhalt sind solange nicht zu sehen.",
                "Linksklick nimmt einen vollen Stapel, Rechtsklick ein Stück, Umschalt und Linksklick legt ihn gleich ins Inventar.",
                "Was du in der Hand hältst und in die Liste klickst, verschwindet. Eine volle Tasche bleibt."),
            LexiconPart.Text("Tiere und Monster beachten dich nicht."),
            LexiconPart.See("guide:bereiche", "guide:zuschauen", "guide:mehrspieler", "guide:steuerung"),
        ],
        []);

        yield return new LexiconPage("guide:zuschauen", Lexicon.Start, "Zuschauen",
        [
            LexiconPart.Text("Wer zuschaut, sieht sich die Welt an, ohne sie zu berühren. Die anderen sehen ihn nicht, weder als Figur noch auf der Karte, und Tiere beachten ihn nicht."),
            LexiconPart.List(
                "/gamemode zuschauen schaltet um, kurz /gm 3; /gamemode überleben oder /gamemode kreativ holt dich zurück.",
                "Du fliegst immer. ~flymode~ wechselt zwischen durch Blöcke und gegen Blöcke.",
                "Nichts fasst du an: kein Bauen, kein Abbauen, kein Gepäck, keine Behälter.",
                "Du hungerst und frierst nicht und nimmst keinen Schaden. Beim Schlafen der anderen zählst du nicht mit."),
            LexiconPart.Text("Zurück im Überleben ist alles so, wie du es verlassen hast, auch Leben und Sättigung."),
            LexiconPart.See("guide:kreativ"),
        ],
        []);

        yield return new LexiconPage("guide:lava", Lexicon.World, "Lava und heiße Quellen",
        [
            LexiconPart.Text("Tief im Fels steht Lava in den Höhlen, in unruhigen Gegenden reicht sie höher. Dort liegen auch heiße Quellen: flache Becken mit dampfendem Wasser, am Rand Kieselsinter und bunte Bakterienmatten."),
            LexiconPart.Heading("Lava"),
            LexiconPart.List(
                "Sie fließt zäh und höchstens sieben Blöcke weit. Neue Quellen entstehen nicht.",
                "Trifft Wasser auf eine Lavaquelle, wird Obsidian daraus, auf fließende Lava Basalt.",
                "Wer hineingerät, verbrennt rasch. Heraus kommt man nur langsam; Liegengebliebenes ist verloren.",
                "Lava leuchtet und wärmt wie ein Feuer, zündet aber kein Holz an."),
            LexiconPart.Heading("Heiße Quellen"),
            LexiconPart.List(
                "Das Wasser kocht: Wer darin steht, verbrüht sich langsam.",
                "In der Kälte wärmt es schon am Rand."),
            LexiconPart.Text("Ob es Erdwärme gibt, legt die Welteinstellung beim Erstellen fest."),
        ],
        []);

        yield return new LexiconPage("guide:blitz", Lexicon.World, "Gewitter und Blitzableiter",
        [
            LexiconPart.Text("Im Gewitter schlägt es ab und zu ein. Wer in der Nähe des Einschlags steht, nimmt Schaden, ob Mensch oder Tier."),
            LexiconPart.Heading("Blitzableiter"),
            LexiconPart.Text("Drei Kupferbarren übereinander geben einen Blitzableiter. Er muss das Höchste in seiner Säule sein, also nichts über ihm. Je höher er über der Umgebung steht, desto weiter fängt er Blitze ein, höchstens 40 Blöcke."),
            LexiconPart.Recipes(ModeBlocks.Rod),
            LexiconPart.Text("Mit der Welteinstellung „Blitze zünden“ kann ein Einschlag Holz, Laub und Gras anzünden. Der Regen löscht es meist bald; vor dem Ableiter ist nichts zu befürchten."),
        ],
        []);

        yield return new LexiconPage("guide:bereiche", Lexicon.Start, "Bereiche bauen",
        [
            LexiconPart.Text("Mit dem Fluchtstab wählst du ganze Bereiche aus und füllst, ersetzt, kopierst oder verschiebst sie. Er liegt im Kreativinventar. Bauen dürfen damit alle im Kreativmodus und wer Serverrechte hat; fremdes Land bleibt geschützt."),
            LexiconPart.Heading("Das Fenster"),
            LexiconPart.Text("~toolmode~ öffnet mit dem Stab in der Hand das Fenster „Bauen“. Der Reiter dort bestimmt auch, was die Maustasten tun. Der Stab reicht 200 Blöcke weit."),
            LexiconPart.Table(
                "Reiter|~attack~|~use~|~sprint~ und Mausrad",
                "Auswahl|erste Ecke|zweite Ecke|angeschaute Seite verschieben",
                "Einfügen|Zwischenablage drehen|an der blassen Vorschau einfügen|höher oder tiefer",
                "Kugel, Zylinder|–|bauen|Radius",
                "Pinsel|andersherum|Gelände formen, gehalten weiter|Radius"),
            LexiconPart.List(
                "Mit ~sprint~ gilt für die Ecken das freie Feld vor dem Block statt des Blocks.",
                "~pickblock~ macht den angeschauten Block zum Baustoff, mit ~sprint~ zu dem, der ersetzt wird.",
                "Der Rahmen zeigt die Maße. Rot ist die erste Ecke, weiß die zweite.",
                "Der Pinsel hebt an, senkt ab, glättet oder legt einen Stoff obenauf."),
            LexiconPart.Heading("Kopieren und Vorlagen"),
            LexiconPart.Text("Kisten behalten ihren Inhalt, Schilder ihre Schrift, gemeißelte Blöcke ihre Form. Türen, Betten und Maschinen drehen sich mit. Was in fremden, verschlossenen Kisten liegt, kommt nicht mit."),
            LexiconPart.Text("Eine Vorlage ist eine Kopie unter einem Namen. Sie liegt auf deinem Rechner und lässt sich in jeder Welt laden."),
            LexiconPart.Heading("Zurück"),
            LexiconPart.Text("Die letzten 50 Schritte lassen sich im Fenster zurücknehmen und wiederholen, bis du die Welt verlässt. Das überschreibt auch, was andere inzwischen dort gebaut haben."),
            LexiconPart.Heading("Grenzen"),
            LexiconPart.List(
                "Höchstens 256 Blöcke je Seite und 1 000 000 Blöcke im Ganzen.",
                "Große Bereiche wachsen nach und nach; im Fenster steht, wie weit es ist, und du kannst abbrechen.",
                "Grundgestein bleibt stehen. Beim Umbauen fällt nichts zu Boden."),
            LexiconPart.Heading("Befehle"),
            LexiconPart.Text("/bau allein zählt alle auf. Ohne Block gilt der in der Hand, ohne Richtung die Blickrichtung."),
            LexiconPart.Table(
                "Befehl|Wirkung",
                "/bau 1, /bau 2|Ecken an deinen Füßen setzen",
                "/bau füllen Granit|füllen; ebenso wände, hülle, leeren",
                "/bau ersetzen Erde durch Granit|einen Block durch einen anderen ersetzen",
                "/bau kopieren, /bau einfügen|an deinen Füßen einfügen",
                "/bau drehen 180, /bau spiegeln ost|die Zwischenablage",
                "/bau verschieben 5 ost|ebenso wiederholen und auswahl",
                "/bau kugel 6 Granit hohl|ebenso zylinder mit Radius und Höhe",
                "/bau speichern Turm|ebenso laden und löschen; vorlagen zählt sie auf",
                "/bau zurück, /bau vor, /bau abbruch|Schritte"),
            LexiconPart.See("guide:kreativ"),
        ],
        [PoleItems.Pole]);

        yield return new LexiconPage("guide:schadensprotokoll", Lexicon.Start, "Schadensprotokoll",
        [
            LexiconPart.Text("Im offenen Chat (~chat~) steht neben dem Eingabefeld der Reiter „Schaden“. Strg und Tab wechselt ebenfalls. Er zeigt, was dich getroffen hat und was du getroffen hast, das Neueste unten."),
            LexiconPart.List(
                "Die Zahl ist der Schaden, der ankam. Dahinter steht, was Rüstung und Schild abgefangen haben.",
                "Hunger, Kälte, Feuer und Atemnot zählen in einer Zeile weiter.",
                "Mit dem Mausrad blätterst du zurück. Das Protokoll gilt, bis du die Welt verlässt."),
        ],
        []);
    }
}
