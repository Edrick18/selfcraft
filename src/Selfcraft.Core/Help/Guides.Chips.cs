using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Silizium, Platinen, Löten, Solarzelle, Umspanner. Alle Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ChipsPages()
    {
        static string W(double watts) => $"{watts:0} W";
        static string Sun(double height, double cloud = 0, double rain = 0) => W(Chips.SolarWatts(height, cloud, rain, false, true));
        int boards = Soldering.PointsPerIngot / Soldering.PointsPerBoard;

        // ---------------- Silizium und Chips ----------------
        yield return new LexiconPage("guide:chips", Power, "Silizium und Chips",
            [
                LexiconPart.Text("In jedem Gerät der Moderne steckt eine Steuerplatine. Der Weg dorthin beginnt mit einem Stück Quarz und führt über Maschinen, die du schon hast."),
                LexiconPart.Heading("Vom Quarz zum Chip"),
                LexiconPart.List(
                    $"Elektroofen: Quarz in den Eingang, Koks in die Zugabe. Heraus kommt Silizium, je Stück {ChipsItems.SiliconSeconds:0} Sekunden bei vollem Strom.",
                    $"Sägewerk: Ein Stück Silizium gibt {ChipsItems.WafersPerSilicon} Siliziumscheiben.",
                    $"Drahtzieherei: Ein Goldbarren gibt {ChipsItems.WirePerGold} Golddraht. Das reicht für {ChipsItems.WirePerGold} Chips.",
                    "Im Raster wird aus einer Siliziumscheibe und einem Golddraht ein Chip."),
                LexiconPart.Recipes(ItemIds.Chip),
                LexiconPart.Heading("Die Platine"),
                LexiconPart.Text("Der Träger ist Leinen, mit Fett getränkt. Darauf kommen Leiterbahnen aus Kupferblech und Lötstellen aus Kupferdraht."),
                LexiconPart.Recipes(ItemIds.CircuitBoard),
                LexiconPart.Text($"Mit {Soldering.ChipsPerBoard} Chips darauf wird am Lötplatz eine Steuerplatine daraus. Scheiben braucht auch die Solarzelle, heb also einige auf."),
                LexiconPart.See("guide:loeten", "guide:solarzelle", "guide:stromgeraete"),
            ],
            [ItemIds.Silicon, ItemIds.SiliconWafer, ItemIds.GoldWire, ItemIds.Chip, ItemIds.CircuitBoard]);

        // ---------------- Löten ----------------
        yield return new LexiconPage("guide:loeten", Power, "Löten",
            [
                LexiconPart.Text("Aus Platine, Chips und Zinn wird eine Steuerplatine. Die ersten lötest du von Hand, später macht es der Lötautomat."),
                LexiconPart.Heading("Lötplatz: von Hand"),
                LexiconPart.List(
                    $"Der Lötplatz braucht {W(Chips.SolderTableWatts)}, und nur, solange eine Platine mit Chips darauf liegt.",
                    $"Mit Rechtsklick auflegen: eine Platine, {Soldering.ChipsPerBoard} Chips und einen Zinnbarren.",
                    $"Die {Soldering.Pads.Length} offenen Lötstellen glänzen kupfern. Ein kurzer Linksklick auf eine Stelle setzt einen Punkt aus Zinn.",
                    "Daneben gedrückt gibt es einen Klecks, ebenso, wenn du zu lange auf derselben Stelle bleibst. Ein Klick auf den Klecks nimmt ihn wieder ab. Er kostet nur etwas mehr Zinn.",
                    "Sitzen alle Punkte und ist kein Klecks mehr da, ist die Steuerplatine fertig. Rechtsklick nimmt sie ab. Mit einer Platine in der Hand liegt gleich die nächste da.",
                    $"Ein Zinnbarren reicht für {boards} Platinen, einer aus Weichlot für {Soldering.PointsOf(Content.OreIds.LeadSolder) / Soldering.PointsPerBoard}. Was übrig ist, bleibt auf der Rolle.",
                    "Mit leerer Hand kommt eine Platine zurück, an der noch nichts gelötet ist. Umschalt und Rechtsklick räumt den ganzen Tisch ab; schon gesetztes Zinn ist dann weg.",
                    "Zum Abbauen auf den Rand oder die Beine des Tisches zielen, nicht auf die Platine."),
                LexiconPart.Recipes(BlockIds.SolderTable),
                LexiconPart.Heading("Lötautomat: von allein"),
                LexiconPart.List(
                    $"Er lötet eine Platine in {Chips.RobotSeconds:0} Sekunden und braucht dabei {W(Chips.SolderRobotWatts)}. Mit weniger Strom wird er langsamer, ohne Arbeit braucht er keinen.",
                    "Trichter und Greifer legen Platinen, Chips und Zinn von selbst in das passende Feld und nehmen nur die fertigen Steuerplatinen heraus. Er macht keine Kleckse.",
                    "In ihm stecken selbst Steuerplatinen. Die musst du vorher von Hand löten."),
                LexiconPart.Recipes(BlockIds.SolderRobot),
                LexiconPart.See("guide:chips", "guide:strom", "guide:foerdern"),
            ],
            [BlockIds.SolderTable, BlockIds.SolderRobot, ItemIds.ControlBoard]);

        // ---------------- Solarzelle ----------------
        yield return new LexiconPage("guide:solarzelle", Power, "Solarzelle",
            [
                LexiconPart.Text($"Strom ohne Rad und ohne Kohle: Eine Solarzelle macht bis {W(Chips.SolarMaxWatts)}, solange die Sonne scheint. Stell sie unter freien Himmel und leg ein Kabel daneben."),
                LexiconPart.Heading("Wie viel sie macht"),
                LexiconPart.Table(
                    "Sonne|klarer Himmel|bedeckt|dichter Regen",
                    $"Mittag im Sommer|{Sun(1)}|{Sun(1, 1)}|{Sun(1, 1, 1)}",
                    $"Mittag im Winter|{Sun(0.67)}|{Sun(0.67, 1)}|{Sun(0.67, 1, 1)}",
                    $"tief am Himmel|{Sun(0.35)}|{Sun(0.35, 1)}|{Sun(0.35, 1, 1)}",
                    $"nachts|{W(0)}|{W(0)}|{W(0)}"),
                LexiconPart.List(
                    "Was sie gerade macht, steht da, wenn du sie ansiehst.",
                    $"Stehen mehrere aneinander, genügt ein Kabel für alle. {Cables.Kinds[0].Name} schafft bei voller Sonne {Cables.Kinds[0].MaxWatts / Chips.SolarMaxWatts:0} davon, {Cables.Kinds[2].Name} {System.Math.Floor(Cables.Kinds[2].MaxWatts / Chips.SolarMaxWatts):0}.",
                    "In welche Richtung sie zeigt, ist egal. Ein Dach, ein Baum oder ein Block darüber nimmt ihr das Licht.",
                    "Bei Schneefall schneit sie zu und macht nichts mehr. Rechtsklick wischt den Schnee ab. Taut es, wird sie von selbst frei.",
                    "Für die Nacht gehört ein Akku ins selbe Netz: Er lädt mit dem, was tagsüber übrig ist."),
                LexiconPart.Recipes(BlockIds.SolarPanel),
                LexiconPart.See("guide:strom", "guide:chips"),
            ],
            [BlockIds.SolarPanel]);

        // ---------------- Umspanner ----------------
        yield return new LexiconPage("guide:umspanner", Power, "Umspanner",
            [
                LexiconPart.Text($"Steht an beiden Enden einer Freileitung ein Umspanner, läuft sie mit Hochspannung: Unterwegs geht nichts mehr verloren, und sie trägt {W(Overheads.HighWatts)} statt {W(Overheads.MaxWatts)}."),
                LexiconPart.List(
                    "Den Umspanner direkt an den Fuß des Strommasts oder an den Isolator setzen, am anderen Ende noch einen. Zwischen Mast und Umspanner gehört kein Kabel.",
                    "Masten dazwischen brauchen keinen. Zweigt eine Leitung ab, braucht auch das Ende des Abzweigs einen; ohne ihn bleibt der Abzweig eine gewöhnliche Freileitung.",
                    "Leuchtet das Glas auf der Vorderseite, steht die Hochspannung.",
                    $"Ein Starkstromkabel trägt nur {W(Cables.Kinds[2].MaxWatts)}, das Supraleiterkabel {W(Cables.Kinds[3].MaxWatts)}. Willst du mehr aus der Leitung holen, leg mehrere Kabel an verschiedene Seiten des Umspanners, jedes zu eigenen Geräten."),
                LexiconPart.Recipes(BlockIds.Transformer),
                LexiconPart.See("guide:strom"),
            ],
            [BlockIds.Transformer]);
    }
}
