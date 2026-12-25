using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Abschnitt der Seite „Boote“: Eisbrecher. Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPart> BoatIceParts()
    {
        var breaker = Boats.All.First(b => b.BreaksIce);
        yield return LexiconPart.Heading("Eis brechen");
        yield return LexiconPart.List(
            $"Das {breaker.Name} bricht Eis, solange es genug Dampf hat. Halte darauf zu: Der Bug schiebt sich hinauf, es knackt, dann gibt die Decke nach.",
            $"Dabei schaffst du etwa {IceFloes.BreakingPace:0} statt {breaker.Speed:0.#} Blöcke je Sekunde. Aus dem Stand kommst du nur mühsam los, rückwärts fast gar nicht.",
            "Hinter dir bleibt eine Rinne voller Eisschollen. Durch sie kommt jedes Boot, kleine etwas langsamer.",
            "Bei Frost wachsen die Schollen über Nacht zusammen, nach der zweiten Nacht ist die Decke wieder zu. Bei Tauwetter werden sie zu Wasser.",
            "Am Ufer liegt das Eis auf dem Grund, da kommst du nicht durch. Auch was jemand auf das Eis gestellt hat, hält dich auf, selbst eine Fackel. Schnee stört nicht.");
    }
}
