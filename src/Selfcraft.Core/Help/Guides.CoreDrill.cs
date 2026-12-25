using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Handbohrer und Bohrkern. Zahlen aus den Regeln (<see cref="Prospecting"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> CoreDrillPages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Seconds(ushort id) => $"{Prospecting.DrillSeconds(id):0.0} s";
        static string Wear(ushort id) => Prospecting.DrillWear(id) switch { 0 => "nichts", var n => $"{n}" };
        static string Row(ushort id) => $"{NameOf(id)}|{Seconds(id)}|{Wear(id)}";
        ushort drill = BlockIds.CoreDrill, iron = ItemIds.IronDrillBit, steel = ItemIds.SteelDrillBit, rod = ItemIds.DrillRod, core = ItemIds.DrillCore;
        int plain = Prospecting.DrillReach;

        yield return new LexiconPage("guide:bohrkern", Metals, "Handbohrer und Bohrkern",
            [
                LexiconPart.Text($"Der {NameOf(drill)} zeigt, wie tief das Erz liegt, bevor du gräbst. Er holt den Boden Block für Block als {NameOf(core)} herauf. Das Loch ist so dünn, dass die Welt dabei bleibt, wie sie ist."),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    $"Stell den {NameOf(drill)} auf festen Grund, über oder unter der Erde. Er ist zwei Blöcke hoch.",
                    $"Rechtsklick mit einem Bohrkopf in der Hand setzt ihn ein. Steckt schon einer darin, bekommst du den alten zurück.",
                    $"Ebenso kommen die {NameOf(rod)}n hinein, höchstens {Prospecting.MaxRods}."),
                LexiconPart.Heading("Bohren"),
                LexiconPart.List(
                    "Halt die rechte Maustaste gedrückt: Du drehst am Griff, die Stange sinkt.",
                    "Lass los, wann du willst. Später geht es an derselben Stelle weiter, auch mit einem anderen Spieler.",
                    $"Jeder Block, der im Weg liegt, kostet {Prospecting.DrillSatiety:0} Sättigung.",
                    "Sackt die Stange plötzlich durch, ist dort eine Höhle oder Wasser. Im Kern bleibt eine Lücke.",
                    "Am Grundfels ist Schluss."),
                LexiconPart.Table(["Im Weg liegt|dauert|nutzt den Bohrkopf ab", Row(Soil.Dirt(Soil.DefaultTier)), Row(BlockIds.Sandstone), Row(BlockIds.Stone), Row(BlockIds.Granite), Row(Ores.Block(2, OreGrade.Medium)),
                    $"Höhle, Wasser|{Prospecting.HollowSeconds:0.00} s|nichts"]),
                LexiconPart.Heading("Wie tief"),
                LexiconPart.Table(["Bohrkopf|hält|ohne Stange|mit " + string.Join("|mit ", Enumerable.Range(1, Prospecting.MaxRods)),
                    .. Prospecting.DrillBits.Select(b => $"{NameOf(b.Item)}|{b.Uses}|{string.Join("|", Enumerable.Range(0, Prospecting.MaxRods + 1).Select(n => Prospecting.ReachWith(b.Item, n)))}")]),
                LexiconPart.List(
                    $"Kleine Nester, Limonit und Braunkohle liegen in den ersten {plain} Blöcken. Die meisten Lager der Erzfelder liegen tiefer, dafür lohnen sich Stangen.",
                    $"In einem Stollen aufgestellt kommt der Bohrer von dort aus noch einmal {plain} Blöcke tiefer. So erreichst du auch die großen Eisenlager und den Anthrazit ganz unten.",
                    $"Tiefer als {TerrainGenerator.DeepTop} Blöcke triffst du auch kleine Lager, von denen Waschpfanne und Geologenhammer nichts wissen. In manchen Gegenden sind es viele, in anderen gibt es keine."),
                LexiconPart.Heading("Der Kern"),
                LexiconPart.List(
                    "Er liegt in der Kiste vor dem Bohrer: hinten links beginnt er mit der obersten Schicht, jede Scheibe ist ein Block.",
                    "Ein kurzer Rechtsklick zeigt ihn groß, mit Tiefe und Namen. Erze sind farbig umrandet.",
                    "Dort nimmst du ihn auch mit. Danach fängt der Bohrer ein neues Loch an.",
                    $"Mit dem {NameOf(core)} in der Hand zeigt ihn Rechtsklick jederzeit wieder. Am Namen steht, wie lang er ist und welches Erz darin steckt.",
                    "Ist das Loch zu Ende oder nimmst du den Kern mit, kommt die Probe von selbst auf deine Karte. Dort zählt die Tiefe immer ab der Oberfläche, auch wenn der Bohrer in einem Stollen stand."),
                LexiconPart.Heading("Die richtige Stelle"),
                LexiconPart.List(
                    "Bohr dort, wo die Spuren am stärksten sind.",
                    "Auch über einem Lager trifft nicht jedes Loch: Zum Rand hin ist es dünn und löchrig. Versuch es ein paar Blöcke weiter noch einmal.",
                    "Triffst du Erz, grab daneben bis zu der Tiefe, die am Kern steht."),
                LexiconPart.Recipes(drill, iron, steel, rod),
                LexiconPart.See("guide:erze", "guide:amboss", "guide:erzscanner", "guide:hoehlen", "guide:marker"),
            ],
            [drill, iron, steel, rod, core]);
    }
}
