using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Der Artikel „Fallen“ im Lexikon.</summary>
public static class TrapPages
{
    public static IEnumerable<LexiconPage> All()
    {
        ushort basket = Traps.EmptyOf(TrapKind.Basket), crate = Traps.EmptyOf(TrapKind.Crate);
        var rows = new List<string> { "Tier|Korbfalle|Kastenfalle" };
        rows.AddRange(Traps.Prey.Select(p => $"{p.Name}|{Share(p.Basket)}|{Share(p.Crate)}"));
        yield return new LexiconPage("guide:fallen", Lexicon.Farm, "Fallen und gefangene Tiere",
        [
            LexiconPart.Text("Mit einer Falle holst du ein Tier lebend heim. Die Korbfalle aus Schilf nimmt Hühner, Hasen und die kleinsten Jungtiere, die Kastenfalle aus Brettern Füchse, Kitze, Kälber, Lämmer und Zicklein."),
            LexiconPart.Heading("Stellen und beködern"),
            LexiconPart.List(
                "Auf festen Boden setzen und mit Rechtsklick Futter hineinlegen. In die Kastenfalle kommen keine Körner, die rutschen durch die Latten.",
                "Dann weggehen: Solange du näher als 6 Blöcke stehst, traut sich kein Tier heran. Was frisst, was du hineingelegt hast, kommt aus bis zu 18 Blöcken.",
                "Das Tier ist gefangen, oder es frisst nur den Köder, oder es zerlegt die Falle. Ausgewachsene Tiere außer Huhn, Hase und Fuchs fängst du nie, sie zerlegen sie nur.",
                "Eine zerbrochene Korbfalle gibt beim Abbauen noch ein paar Schilfhalme."),
            LexiconPart.Heading("Tragen und freilassen"),
            LexiconPart.List(
                "Mit leerer Hand nimmst du eine Falle wieder auf, die volle samt Tier.",
                "Mit der vollen Falle in der Hand lässt ein Rechtsklick auf den Boden das Tier frei, die leere Falle bleibt dir. Mit Umschalt stellst du sie stattdessen ab.",
                "Ein Rechtsklick mit Umschalt und leerer Hand auf eine abgestellte volle Falle lässt das Tier dort frei.",
                $"Länger als {Traps.LiveHours:0} Stunden übersteht kein Tier die Falle: Danach liegt ein Kadaver drin. Wer es vorher freilässt und gleich wieder fängt, hat so viel weniger Zeit.",
                "Ein freigelassenes Tier ist so wild wie zuvor. In einem Pferch bleibt es, frei zieht es weiter."),
            LexiconPart.Table([.. rows]),
            LexiconPart.Recipes(basket, crate),
            LexiconPart.See("guide:herden", "guide:jagd", "guide:kadaver"),
        ],
        [basket, crate]);
    }

    private static string Share((double Catch, double Break) c) => c.Catch > 0 ? $"{c.Catch * 100:0} %" : "–";
}
