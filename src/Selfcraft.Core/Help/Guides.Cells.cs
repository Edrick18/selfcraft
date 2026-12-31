using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Speicherzellen und Laufwerk, Fertiger und Aufträge, Handterminal.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> CellsPages()
    {
        // ---------------- Speicherzellen und Laufwerk ----------------
        yield return new LexiconPage("guide:zellen", Storage, "Speicherzellen und Laufwerk",
            [
                LexiconPart.Text($"Eine Speicherzelle fasst {Cells.CellPieces} Stück aus bis zu {Cells.CellKinds} Sorten. Sie arbeitet in einem Laufwerk, das Strom hat und am Lager hängt."),
                LexiconPart.Recipes(ItemIds.StorageCell, Cells.Drive),
                LexiconPart.Heading("Aufbauen"),
                LexiconPart.List(
                    "Das Laufwerk verbindet sich mit Truhen, Lagerleitungen und Fertigern, wenn sie Seite an Seite stehen. Auch ein Funkbrett findet es.",
                    $"Rechtsklick öffnet es: {Cells.DriveSlots} Schächte für Zellen. Es darf beliebig viele Laufwerke geben.",
                    $"Es braucht {Cells.DriveWatts:0} W und {Cells.WattsPerCell:0} W je Zelle. Ein Akku daneben genügt, eine Leitung geht auch."),
                LexiconPart.Heading("Einlagern"),
                LexiconPart.List(
                    "Zellen gehören zum Lager wie eine Truhe mit der Regel „Alles“. Alles aus den Zellen steht im Lagerfenster bei den Dingen aus den Truhen.",
                    "Gleiche Dinge zählen als eine Sorte, auch wenn sie sich sonst nicht stapeln. Verschieden stark abgenutzte Werkzeuge sind verschiedene Sorten.",
                    "Essen verdirbt darin wie in einer Truhe, Werkzeuge behalten ihre Haltbarkeit. Eine Zelle passt nicht in eine andere."),
                LexiconPart.Heading("Lämpchen"),
                LexiconPart.Table(
                    "Leuchtet|Füllstand",
                    "keines|leer",
                    "eines|bis zur Hälfte",
                    "zwei|mehr als zur Hälfte",
                    "alle drei, rot|voll"),
                LexiconPart.Text("Es zählt, was zuerst ausgeht: Stück oder Sorten."),
                LexiconPart.Heading("Ohne Strom und unterwegs"),
                LexiconPart.List(
                    "Ohne Strom erlöschen die Lämpchen, und der Inhalt fehlt im Lagerfenster. Verloren geht nichts: Mit Strom ist alles wieder da.",
                    "Eine herausgenommene Zelle behält ihren Inhalt. In jedem anderen Laufwerk geht es damit weiter.",
                    "Baut man ein Laufwerk ab, fallen die Zellen mit ihrem Inhalt heraus. Volle Zellen verschwinden am Boden nicht von selbst."),
                LexiconPart.See("guide:lager", "guide:fertiger", "guide:handterminal", "guide:strom"),
            ],
            [ItemIds.StorageCell, Cells.Drive]);

        // ---------------- Fertiger und Aufträge ----------------
        yield return new LexiconPage("guide:fertiger", Storage, "Fertiger und Aufträge",
            [
                LexiconPart.Text("Der Fertiger stellt von allein her, was sonst im Raster entsteht. Er kennt alle Rezepte, holt sich die Zutaten aus dem Lager und legt das Ergebnis zurück."),
                LexiconPart.Recipes(Cells.Crafter),
                LexiconPart.List(
                    "Er gehört an eine Truhe, eine Lagerleitung oder ein Laufwerk oder in den Umkreis eines Funkbretts.",
                    $"Er braucht {Cells.CrafterWatts:0} W beim Arbeiten und {Cells.CrafterIdleWatts:0} W in Bereitschaft. Einmal Herstellen dauert {Cells.CraftSeconds:0.#} Sekunde."),
                LexiconPart.Heading("Aufträge"),
                LexiconPart.List(
                    "Hängt ein Fertiger am Lager, steht oben im Lagerfenster „Vorrätig“ und „Herstellbar“.",
                    "„Herstellbar“ zeigt, was sich aus dem Vorrat machen lässt. Mit einem Suchwort erscheinen blass auch Dinge, für die noch etwas fehlt.",
                    "Klick auf ein Ding, Menge eintragen, „Herstellen“: Der Auftrag steht rechts in der Liste. Fehlt etwas, steht es dabei; sobald es im Lager liegt, geht es weiter.",
                    "Das Kreuz bricht einen Auftrag ab. Zutaten, die schon im Fertiger liegen, kommen zurück ins Lager.",
                    "„Vorrat halten“ sorgt dafür, dass immer mindestens so viele im Lager liegen."),
                LexiconPart.Heading("Was er selbst erledigt"),
                LexiconPart.List(
                    "Zwischenschritte: Für eine Truhe sägt er aus Stämmen erst Bretter, wenn eine Säge im Lager liegt.",
                    "Werkzeuge, die ein Rezept braucht, nimmt er aus dem Lager und nutzt sie ab: das einfachste zuerst, davon das am meisten abgenutzte.",
                    "Mehrere Fertiger am selben Lager teilen sich die Schritte. Die Liste arbeiten sie von oben nach unten ab, was gerade geht, zuerst."),
                LexiconPart.Heading("Aufträge an Maschinen"),
                LexiconPart.List(
                    "Steht eine Maschine an einer Lagerleitung oder an einem Fertiger, legt er ihr die Zutaten ein, wartet und holt das Ergebnis. Neben einer Truhe allein gehört sie nicht dazu.",
                    "So arbeiten Mühle, Pochwerk, Sägewerk, Drahtziehbank, Elektroofen, Walzwerk, Drehbank, Presse, Fräse und Bearbeitungszentrum für das Lager. Kraft oder Strom brauchen sie wie sonst auch.",
                    "Barren für das Walzwerk glüht er vorher im Elektroofen, der muss also auch am Lager stehen.",
                    "Ketten plant er mit: Aus Erz wird erst ein Barren, daraus Blech oder Draht, daraus das bestellte Gerät.",
                    "Steht eine Maschine still, sagt es der Auftrag: keine Kraft, kein Strom, belegt. Brichst du ihn ab, kommt alles aus der Maschine zurück ins Lager.",
                    "Solange sie für das Lager arbeitet, nehmen Greifer und Trichter ihr nichts weg."),
                LexiconPart.Heading("Was er nicht macht"),
                LexiconPart.List(
                    "Schmieden bleibt am Amboss, und Öfen mit Feuer beschickst du weiter selbst. Fehlt etwas davon, wartet der Auftrag, bis es im Lager liegt.",
                    "Ausrüstung zerlegt er nicht, und zusammengebaute Rüstungen verbraucht er nicht."),
                LexiconPart.See("guide:lager", "guide:zellen", "guide:herstellen", "guide:maschinen", "guide:strom"),
            ],
            [Cells.Crafter]);

        // ---------------- Handterminal ----------------
        yield return new LexiconPage("guide:handterminal", Storage, "Handterminal",
            [
                LexiconPart.Text($"Das Handterminal öffnet das Lager per Funk: Rechtsklick, und das Lagerfenster des nächsten Funkbretts geht auf, solange man höchstens {Electrics.RadioRange} Blöcke davon entfernt ist und es Strom hat."),
                LexiconPart.Recipes(ItemIds.HandTerminal),
                LexiconPart.List(
                    "Einlagern, herausnehmen und Aufträge geben geht wie am Funkbrett selbst.",
                    $"Eine Ladung reicht {Cells.TerminalSeconds / 60} Minuten bei offenem Fenster. In der Ladestation lädt es wieder auf.",
                    "Geht man aus der Reichweite oder ist es leer, schließt sich das Fenster."),
                LexiconPart.See("guide:stromgeraete", "guide:lager", "guide:fertiger"),
            ],
            [ItemIds.HandTerminal]);
    }
}
