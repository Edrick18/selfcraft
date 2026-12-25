using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Abschnitt der Seite „Boote“: Schleppnetz. Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPart> BoatNetParts()
    {
        var boat = Boats.Get(BoatKind.Trawler);
        return
        [
            LexiconPart.Heading("Schleppnetz"),
            LexiconPart.Text($"Der {boat.Name} zieht ein Netz hinter sich her. Damit fängst du viel mehr als mit der Angel, brauchst aber weites, tiefes Wasser."),
            LexiconPart.List(
                "F legt das Netz aus, von jedem Platz an Bord. Noch einmal F holt es ein; je voller es ist, desto länger dreht die Winde.",
                "Gefangen wird nach der Strecke, nicht nach der Zeit. Im Stand bleibt das Netz leer, und rückwärts fällt es zusammen.",
                $"Unter dem Netz müssen {BoatNet.LeastDepth} Blöcke Wasser stehen. Wo es flacher ist, schleift es über den Grund: Es fängt nichts und bremst noch mehr.",
                "Hinein geht, was dort lebt. Im Meer ziehen Heringe in Schwärmen, da ist das Netz nach rund 150 Blöcken voll. Im See dauert es länger. Auch Fische, die du schwimmen siehst, geraten hinein, und manchmal ein paar Krebse.",
                $"Das Netz ist schwer. Statt {boat.Speed:0.#} schafft der Kutter leer noch {BoatNet.Pace(boat, 0):0.#} und voll noch {BoatNet.Pace(boat, 1):0.#} Blöcke je Sekunde.",
                "Beim Einholen kommt der Fang in den Laderaum. Was keinen Platz hat, bleibt im Netz am Galgen hängen. Räum aus und drück noch einmal F, vorher geht das Netz nicht wieder hinaus.",
                "Im Laderaum hält Fisch so lange wie in einer Truhe an derselben Stelle. Im Wasser bleibt der Fang frisch, am Galgen verdirbt er."),
            LexiconPart.Heading("Leer gefischt"),
            LexiconPart.List(
                $"Das Meer ist nicht unerschöpflich. Jede Gegend von {FishStock.Size} × {FishStock.Size} Blöcken hat so viele Fische, wie ihr Wasser ernährt, und jeder Fang nimmt davon. Wer nur angelt, merkt das kaum.",
                "Füllt sich das Netz immer langsamer und schwimmen dort kaum noch Fische, ist die Bucht leer gefischt.",
                $"Fahr dann woanders hin. Nach {FishStock.RecoverDays:0} Tagen Ruhe ist alles wieder da, nach der Hälfte schon halb so viel."),
        ];
    }
}
