using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Abschnitt der Seite „Boote“: das Luftkissenboot. Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPart> HoverParts()
    {
        var hover = Boats.Get(BoatKind.Hover);
        yield return LexiconPart.Heading("Auf Luft fahren");
        yield return LexiconPart.List(
            $"Sitzt jemand am Steuer und hat der Akku Ladung, bläst das {hover.Name} seine Schürze auf und schwebt. Dann ist es gleich, ob Wasser, Eis, Sand oder Wiese darunter liegt.",
            $"Stufen von einem Block schafft es, verliert dabei aber Fahrt. Vor einer höheren Wand bleibt es stehen. Über eine Kante hinaus fällt es sanft.",
            "Nichts hält es seitlich fest: Lenk früh, es rutscht in der Kurve weiter geradeaus.",
            $"Das Gebläse frisst auch im Stand Strom, etwa {BoatEngine.FanDraw * 100:0} % der vollen Fahrt. Steigst du aus, setzt es auf und braucht nichts mehr.",
            "Ist der Akku an Land leer, liegt es fest. Eine Ladesäule daneben hilft, oder du zerlegst es mit der Säge.");
    }
}
