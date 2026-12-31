using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Lexikonseite der abgestorbenen Bäume (<see cref="DeadWood"/>).</summary>
public static class DeadWoodPages
{
    public static LexiconPage Page()
    {
        ushort[] shown = [DeadWood.DryLog, DeadWoodItems.DryFirewood, Boards.OfLog(DeadWood.DryLog)];
        return new LexiconPage("guide:totholz", Lexicon.World, "Totholz",
        [
            LexiconPart.Heading("Abgestorbene Bäume"),
            LexiconPart.List(
                "Manche Bäume stehen tot da: mit Rinde, ohne Rinde und grau, oder mit Moos bewachsen. Einige sind abgebrochen, andere umgestürzt, und von manchen ist nur der Stumpf übrig.",
                "Am häufigsten sind sie im Sumpf und dicht unter der Baumgrenze. Im Wald steht nur hier und da einer.",
                "Sie tragen kein Laub und lassen keine Setzlinge fallen."),
            LexiconPart.Heading("Trockenes Holz"),
            LexiconPart.List(
                "Mit dem Beil gefällt gibt ein toter Baum trockene Stämme, gleich welche Art er war. Seine Äste geben Stöcke.",
                $"Ein trockener Stamm gibt {DeadWoodItems.FirewoodPerLog} trockenes Feuerholz oder {Boards.PerLog} alte Bretter. Er wird wie jeder Stamm am Boden gespalten oder gesägt.",
                $"Trockenes Feuerholz brennt wie anderes ({Heat.FuelTemperature(DeadWoodItems.DryFirewood):0} °C, {FireRules.FuelSeconds(DeadWoodItems.DryFirewood):0} Sekunden) und taugt überall, wo Feuerholz brennt.",
                "Auch totes Holz fängt Feuer: Wer neben einem toten Baum lagert, hält Abstand."),
            LexiconPart.Heading("Was darauf wächst"),
            LexiconPart.List("Auf Totholz wachsen Moos und Baumpilze. Wer Baumpilze sucht, geht die toten Stämme im Wald ab."),
            LexiconPart.Show(shown),
        ],
        shown);
    }
}
