using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Ernte-Portal, Klimagerät, Gewächshaus, Pflanzerde.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> EstatePages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string W(double watts) => $"{watts:0} W";
        // was ein Gerät in einem freistehenden Raum braucht, um die Wunschtemperatur bei diesem Wetter zu halten
        static string Keeps(int target, int outdoor, int x, int y, int z) =>
            W(Estate.ClimateWatts(System.Math.Abs(Thermal.Loss(target, Hut(x, y, z, outdoor))) / Estate.ClimatePower));
        static string Room(string name, int x, int y, int z) => $"{name}|{x} × {z}, {y} hoch|{Keeps(20, -10, x, y, z)}|{Keeps(20, -30, x, y, z)}|{Keeps(-10, 25, x, y, z)}";

        // ---------------- Ernte-Portal ----------------
        yield return new LexiconPage("guide:portal", Farm, "Ernte-Portal",
            [
                LexiconPart.Text("Ein Kran, der auf zwei Schienen über den Acker fährt. Er erntet, was reif ist, sät dieselbe Sorte nach und düngt, wo es fehlt. Du füllst nur Saatgut und Dünger auf."),
                LexiconPart.Heading("Aufbauen"),
                LexiconPart.List(
                    $"Leg links und rechts vom Acker je eine Reihe {NameOf(BlockIds.FieldRail)}, gleich hoch wie die Pflanzen und auf festen Boden. Zwischen den Reihen dürfen {Estate.MinWidth} bis {Estate.MaxWidth} Felder liegen, lang darf der Acker sein, wie du willst.",
                    $"Setz das {NameOf(BlockIds.FieldGantry)} mit Rechtsklick auf eine der Schienen oder an ihr Ende. Es sucht die zweite Reihe selbst. Je Schienenpaar gibt es eines.",
                    $"Zwischen den Schienen bleiben {Estate.ClearHeight} Blöcke über dem Acker frei: Du gehst darunter hindurch, und auch Rieselrohre und Beregner haben Platz. Darüber und über den Schienen selbst darf bis {Estate.Height} Blöcke Höhe nichts stehen, sonst fährt es nur bis dorthin."),
                LexiconPart.Heading("Strom"),
                LexiconPart.List(
                    $"Schließ ein Kabel irgendwo an die Schiene mit dem Schaltkasten an oder an den Kasten selbst. Die Schiene leitet den Strom weiter.",
                    $"Beim Fahren braucht es {W(Estate.DriveWatts)}, im Stand {W(Estate.IdleWatts)}. Reicht der Strom nicht, bleibt es stehen, wo es ist, und macht später dort weiter."),
                LexiconPart.Heading("Arbeiten"),
                LexiconPart.List(
                    "Es nimmt nur Reifes, mit demselben Ertrag wie von Hand. Samen aus der Ernte füllen zuerst den eigenen Vorrat auf.",
                    "Den ersten Samen säst du selbst. Das Portal merkt sich, was wo wuchs, und sät dasselbe nach, auch wenn das Saatgut erst später kommt. Unkraut und Erfrorenes räumt es dabei weg.",
                    "Säst du von Hand etwas anderes, übernimmt es die neue Sorte.",
                    "In den Frost sät es nicht. Es wartet, bis es für die Pflanze warm genug ist.",
                    $"Gedüngt wird, wenn der Pflanze ihr wichtigster Nährstoff ausgeht (unter {Estate.FertilizeBelow:0}) und ein passendes Mittel im Kasten liegt.",
                    "Reife Kürbisse nimmt es auch neben der Pflanze. Verwelkte Kürbispflanzen räumt es erst weg, wenn keine Ranke mehr grünt."),
                LexiconPart.Heading("Abladen"),
                LexiconPart.List(
                    "Die Ernte bringt es an ein Ende der Schienen. Stell dort direkt hinter die letzte Schiene, an einem der vier Enden, eine Truhe, einen Lagerzugang, ein Förderband oder eine Rutsche.",
                    "Abgeladen wird, wenn nichts mehr zu tun ist oder die Erntefelder voll sind.",
                    "Ist überall voll, lässt es die Pflanzen stehen. Verloren geht nichts."),
                LexiconPart.Recipes(BlockIds.FieldRail, BlockIds.FieldGantry),
                LexiconPart.See("guide:ackerbau", "guide:strom", "guide:pflanzerde", "guide:gewaechshaus", "guide:lager"),
            ],
            [BlockIds.FieldGantry, BlockIds.FieldRail]);

        // ---------------- Klimagerät ----------------
        yield return new LexiconPage("guide:klima", Power, "Klimagerät und Räume",
            [
                LexiconPart.Text($"Das Klimagerät hält einen Raum auf der Temperatur, die du einstellst: von −{-Estate.MinTarget} °C für Vorräte bis {Estate.MaxTarget} °C für den Winter. Es kühlt und heizt."),
                LexiconPart.List(
                    "Es hängt an einer Wand oder steht am Boden und braucht ein Kabel. Rechtsklick öffnet das Fenster mit der Wunschtemperatur.",
                    "Der Lüfter dreht sich, solange es arbeitet. Ein blaues Lämpchen heißt kühlen, ein orangefarbenes heizen.",
                    "Beim Kühlen gibt es die Wärme hinter der Wand ab, zu der es zeigt, auch wenn die zwei Blöcke dick ist. Ist dort ein Raum, wird er warm. Je heißer es dort ist, desto schwächer kühlt es. Ohne Wand in seinem Rücken verpufft die Wärme."),
                LexiconPart.Heading("Was ein Raum ist"),
                LexiconPart.List(
                    $"Rundum feste Blöcke, Glas, Türen, Fenster und Lüftungsklappen. Offene lassen die Wärme schnell durch, im Dach darf weniger als ein Viertel offen sein. Innen darf er höchstens {Rooms.MaxSize} Blöcke lang, breit und hoch sein. Wie Wärme durch Wände geht, steht bei „Räume heizen und kühlen“.",
                    "Geräte, Zäune und Möbel darin stören nicht. Kabel kommen durch eine Kabeldurchführung oder einen Konstruktionsblock hinein."),
                LexiconPart.Heading("Was es bringt"),
                LexiconPart.List(
                    $"Kühlraum: In Truhen und Gefäßen darin verdirbt Essen so langsam, wie es kalt ist. Bei 5 °C geht es mit {Farming.PerishRate(5) * 100:0} % der Geschwindigkeit bei Wärme, bei 0 °C und darunter ist es gefroren.",
                    "Warmes Haus: Im ganzen Raum ist es so warm wie eingestellt, auch ohne Feuer. In einem Kühlraum brauchst du dagegen warme Kleidung.",
                    "Gewächshaus: Auf dem Acker darin wächst alles auch im Winter."),
                LexiconPart.Heading("Verbrauch"),
                LexiconPart.Text($"Je mehr Wärme durch Wände, Dach und Öffnungen verloren geht, desto mehr Strom braucht es, höchstens {W(Estate.ClimateMaxWatts)}; beim Aufheizen läuft es voll. Reicht ein Gerät nicht, stell ein zweites dazu: Sie teilen sich die Arbeit und haben dieselbe Wunschtemperatur. In einem freistehenden Raum braucht ein Gerät:"),
                LexiconPart.Table(
                    "Raum|innen|20 °C bei −10 °C|20 °C bei −30 °C|−10 °C bei 25 °C",
                    Room("Kammer", 3, 3, 3),
                    Room("Stube", 5, 3, 5),
                    Room("Saal", 8, 4, 8),
                    Room("Großes Gewächshaus", 12, 4, 12)),
                LexiconPart.List(
                    "Ohne Strom kühlt oder wärmt sich der Raum langsam wieder zurück.",
                    "Ein Keller aus Stein und Erde ist im Sommer schon von selbst kühl. Dort braucht ein Kühlraum am wenigsten."),
                LexiconPart.Recipes(BlockIds.ClimateUnit),
                LexiconPart.See("guide:raumwaerme", "guide:gewaechshaus", "guide:vorraete", "guide:wetter", "guide:strom", "guide:kesselhaus"),
            ],
            [BlockIds.ClimateUnit]);

        // ---------------- Gewächshaus ----------------
        yield return new LexiconPage("guide:gewaechshaus", Farm, "Gewächshaus",
            [
                LexiconPart.Text($"Ein geschlossener Raum, dessen Dach überwiegend aus Glas ist und über dem der Himmel frei bleibt. Die Sonne macht ihn {Estate.GreenhouseWarmth:0} °C wärmer als draußen; die Wärme von Öfen, Heizkörper oder Klimagerät kommt dazu."),
                LexiconPart.List(
                    "Mehr als die Hälfte des Dachs muss Glas sein. Die Wände dürfen aus allem bestehen, was dicht ist.",
                    $"Innen höchstens {Rooms.MaxSize} Blöcke lang und breit, Tür zu.",
                    "Die Pflanzen auf dem Acker darin richten sich nach der Luft im Raum. Schon das Glas allein bringt sie über die ersten und letzten Fröste.",
                    "Mit einem Klimagerät wächst alles auch im tiefsten Winter. Stell es so ein, wie die Pflanze es mag, meist genügen 15 °C.",
                    "Licht kommt durch das Glas, Regen nicht verlässlich: Leg Wasser oder ein gefülltes Rieselrohr neben den Acker.",
                    $"Ein Ernte-Portal passt hinein. Es braucht {Estate.Height} Blöcke Höhe."),
                LexiconPart.See("guide:klima", "guide:portal", "guide:ackerbau", "guide:pflanzerde"),
            ],
            []);

        // ---------------- Pflanzerde ----------------
        yield return new LexiconPage("guide:pflanzerde", Farm, "Pflanzerde",
            [
                LexiconPart.Text($"Selbst gemischte Erde, besser als alles, was die Natur hergibt: {Soil.MadePercent} % Fruchtbarkeit, mit Dünger bis {Nutrients.MadeMax:0} %. Gewöhnlicher Acker trägt höchstens {Nutrients.Max:0}."),
                LexiconPart.List(
                    "Setz sie wie jede Erde und lockere sie mit der Hacke zu Acker.",
                    "Je mehr Nährstoffe über 100 liegen, desto schneller wächst alles darauf.",
                    $"Der Boden erholt sich von selbst bis {Soil.MadePercent} %. Was du mit Dünger darüber hinaus gibst, sinkt mit der Zeit wieder.",
                    "Wie jeder gelockerte Acker gibt sie beim Abbauen nichts zurück. Überleg dir den Platz also vor dem Hacken."),
                LexiconPart.Table([
                    "Nährstoff im Boden|Wachstum",
                    .. new[] { 40, 60, 100, 150, 200 }.Select(n => $"{n}|{Farming.NutrientFactor(n) * 100:0} %")]),
                LexiconPart.Recipes(BlockIds.PlantingSoil, ItemIds.Fertilizer, ItemIds.BoneMeal),
                LexiconPart.See("guide:ackerbau", "guide:portal", "guide:gewaechshaus"),
            ],
            [BlockIds.PlantingSoil, BlockIds.PlantingField]);
    }
}
