using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Steuerkasten mit Fühlern, Beregner. Alle Zahlen und die Beispielsätze kommen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ControlsPages()
    {
        static string W(double watts) => $"{watts:0} W";
        static string Row(string where, ControlRule rule) => $"{where}|{rule.Sentence()}";

        // ---------------- Steuerkasten ----------------
        yield return new LexiconPage("guide:steuerkasten", Power, "Steuerkasten",
            [
                LexiconPart.Text("Der Steuerkasten hängt an der Wand in der Leitung und schaltet, was hinter ihm liegt: Lampen, Motoren, Kühlschränke, Beregner. Wann, sagt seine Regel. Sie ist ein einziger Satz: Wenn das zutrifft, dann an, sonst aus."),
                LexiconPart.Heading("Aufhängen"),
                LexiconPart.List(
                    "Der Strom kommt von einer Seite an den Kasten, auf einer anderen geht das Kabel zum Gerät weiter. Nur solange der Kasten an ist, sind beide verbunden.",
                    "Führt noch ein zweites Kabel am Kasten vorbei zum Gerät, schaltet er nichts.",
                    $"Er selbst braucht {W(Controls.BoxWatts)}, auch wenn er aus ist. Ganz ohne Strom misst er nichts und bleibt aus.",
                    "Neu aufgehängt ist er ein Dämmerungsschalter: Eine Lampe dahinter brennt von selbst die ganze Nacht.",
                    "Das Lämpchen vorn leuchtet, wenn die Bedingung zutrifft. Das Schauzeichen daneben zeigt, ob die Leitung verbunden ist."),
                LexiconPart.Heading("Die Regel"),
                LexiconPart.List(
                    "Rechtsklick öffnet das Blatt mit dem Satz. Die farbigen Stellen sind Lücken: Anklicken zeigt, was hineinpasst.",
                    "Zahlen stellst du mit − und + ein. Gedrückt halten läuft weiter, das Mausrad geht auch.",
                    "Den Gegenstand für den Vorrat nimmst du aus dem, was du bei dir trägst, oder aus der Liste rechts.",
                    "Mit „dann aus“ dreht sich die Regel um: Alles läuft, bis die Bedingung zutrifft.",
                    "Zwei Kästen hintereinander heißen „und“: Strom kommt nur an, wenn beide an sind. Zwei Kästen nebeneinander zum selben Gerät heißen „oder“."),
                LexiconPart.Heading("Was er messen kann"),
                LexiconPart.Table(
                    "Fühler|was er misst",
                    $"{Controls.SensorName(ControlCondition.Light)}|das Tageslicht an seinem Platz. Dunkel ist es bis {Controls.DarkUpTo:0} von 15, hell ab {Controls.BrightFrom:0}. Lampen zählen nicht. In einem Raum ohne Tageslicht ist es für ihn immer dunkel, also gehört er nach draußen oder nah ans Fenster",
                    $"{Controls.SensorName(ControlCondition.Moisture)}|die Äcker im Umkreis von {Controls.SoilRadius} Blöcken. Trocken sind sie, wenn die meisten unter {Controls.DryBelow * 100:0} % feucht sind, feucht ab {Controls.MoistFrom * 100:0} %",
                    $"{Controls.SensorName(ControlCondition.Temperature)}|die Temperatur an seinem Platz. In einem geschlossenen Raum ist es die Raumtemperatur",
                    $"{Controls.SensorName(ControlCondition.Stock)}|wie viel von einem Gegenstand in der Truhe direkt daneben liegt. Hängt er an einem Lager, zählt das ganze Lager",
                    $"{Controls.SensorName(ControlCondition.Clock)}|die Uhrzeit in halben Stunden, auch über Mitternacht hinweg",
                    $"{Controls.SensorName(ControlCondition.Motion)}|Spieler und Tiere im Umkreis von {Controls.MotionRange:0} Blöcken. {Controls.MotionSeconds:0} Sekunden nachdem niemand mehr da ist, fällt er ab"),
                LexiconPart.Text($"Damit nichts flackert, schaltet er erst zurück, wenn der Wert ein Stück über die Grenze ist: bei der Temperatur um {Controls.TemperatureBand:0} °C, beim Vorrat um ein Zehntel der Zahl."),
                LexiconPart.Heading("Beispiele"),
                LexiconPart.Table(
                    "Wofür|Satz",
                    Row("Hoflampe bei Dunkelheit", new ControlRule()),
                    Row("Beregner bei trockenem Acker", new ControlRule(ControlCondition.Moisture)),
                    Row("Mühle am Elektromotor, nur bei wenig Mehl", new ControlRule(ControlCondition.Stock, Item: ItemIds.Flour, Number: 64)),
                    Row("Tor bei Bewegung", new ControlRule(ControlCondition.Motion)),
                    Row("Heizung bei Kälte", new ControlRule(ControlCondition.Temperature, Number: 18)),
                    Row("Werkstatt nur am Tag", new ControlRule(ControlCondition.Clock, Number: 7 * 2, Until: 20 * 2)),
                    Row("Kühlschrank im Winter aus", new ControlRule(ControlCondition.Temperature, Number: 2, ThenOff: true))),
                LexiconPart.Heading("Türen, Tore und Kupplungen"),
                LexiconPart.List(
                    "Direkt daneben wirkt der Kasten wie ein Hebel: Schaltet er ein, gehen Türen, Falltüren, Zauntore und Hubtore auf und Kupplungen greifen. Schaltet er aus, ist es umgekehrt.",
                    "Er tut das nur im Augenblick des Umschaltens. Was du danach von Hand stellst, bleibt so bis zum nächsten Mal.",
                    "Steht jemand im Weg, schließt er, sobald der Weg frei ist."),
                LexiconPart.Heading("Herstellen"),
                LexiconPart.Recipes(BlockIds.ControlBox),
                LexiconPart.See("guide:beregner", "guide:strom", "guide:stromgeraete", "guide:lager", "guide:ackerbau"),
            ],
            [BlockIds.ControlBox]);

        // ---------------- Beregner ----------------
        yield return new LexiconPage("guide:beregner", Power, "Beregner",
            [
                LexiconPart.Text($"Der Beregner gießt das Feld. Sein Kopf dreht sich und wirft Wasser auf alle Äcker im Umkreis von {Controls.SprinklerRadius} Blöcken, auch auf mehrere Beete auf einmal."),
                LexiconPart.Heading("Anschließen"),
                LexiconPart.List(
                    $"Wasser: Eine Pumpe schickt es durch Rohre. Der Beregner steht auf einem Rohr oder hat eines an der Seite. Er braucht {Controls.SprinklerUse:0} Liter je Minute, eine Pumpe bei voller Kraft fördert {WaterNet.PumpFlow:0}.",
                    $"Strom: ein Kabel am Fuß, {W(Controls.SprinklerWatts)}, solange er läuft.",
                    "Fehlt eines von beiden, steht er still."),
                LexiconPart.Heading("Auf dem Feld"),
                LexiconPart.List(
                    $"Ein ganz trockener Acker ist nach etwa {Controls.SprinklerSeconds:0} Sekunden nass.",
                    $"Beete dürfen bis zu {Controls.SprinklerBelow} Blöcke tiefer liegen oder {Controls.SprinklerAbove} Block höher.",
                    "Der Strahl kommt über alles, was nicht höher ist als er selbst: Zäune, Pflanzen, andere Beregner. Hinter einer Mauer oder einem Haus bleibt der Acker trocken.",
                    $"Bei {Controls.SprinklerFrost:0} °C und darunter bleibt er aus, dann liegt Reif auf ihm.",
                    $"Warst du weit weg, gilt ein Feld als gegossen, wenn der Beregner dort in den letzten {Controls.KeptDays:0} Tagen lief."),
                LexiconPart.Heading("Pilze"),
                LexiconPart.List(
                    "Er gießt auch Strohbeete, Pilzkästen und Stämme mit Kerben, dazu Zuchtsäcke im Regal. Dort läuft das Wasser durch alle Bretter nach unten.",
                    "Unter einem Dach geht das auch, nur direkt über seinem Kopf muss ein Block frei bleiben."),
                LexiconPart.Heading("Ein Feld ohne Handarbeit"),
                LexiconPart.List(
                    $"Häng einen Steuerkasten an das Kabel zum Beregner, höchstens {Controls.SoilRadius} Blöcke neben den Acker.",
                    $"Sein Satz: „{new ControlRule(ControlCondition.Moisture).Sentence()}“",
                    "So läuft der Beregner nur, wenn das Feld ihn braucht."),
                LexiconPart.Text($"Für ein einzelnes Beet genügt ein Rieselrohr: Es braucht keinen Strom, reicht aber nur {Farming.IrrigatorRadius} Blöcke weit."),
                LexiconPart.Heading("Herstellen"),
                LexiconPart.Recipes(BlockIds.Sprinkler),
                LexiconPart.See("guide:steuerkasten", "guide:ackerbau", "guide:pilzzucht", "guide:dampf", "guide:strom"),
            ],
            [BlockIds.Sprinkler]);
    }
}
