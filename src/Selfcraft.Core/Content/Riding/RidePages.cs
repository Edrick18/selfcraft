using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Der Artikel „Reiten“ im Lexikon.</summary>
public static class RidePages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:reiten", Lexicon.Farm, "Reiten und Sattelzeug",
        [
            LexiconPart.Text("Auf einem Wapiti reist du schneller als zu Fuß und trägst viel mit. Zahm wird nur, wer als Kalb bei dir groß wird."),
            LexiconPart.Heading("Zähmen"),
            LexiconPart.List(
                "Fange ein Wapitikalb mit der Kastenfalle und bring es in einen Pferch.",
                $"Gib ihm Körner oder Gemüse auf den Boden oder in einen Futtertrog. Nach {Mounts.TamePortions} Portionen ist es ausgewachsen und halb zahm. Wird es ohne Futter groß, bleibt es wild.",
                "Leg ihm Sattel und Zaumzeug an und sitz mit leerer Hand auf. Es geht mit dir durch und wirft dich nach ein paar Sekunden ab.",
                $"Jeder Tag zählt nur einmal. Nach etwa {Mounts.BreaksAverage} Tagen ist es zahm und gehorcht dir.",
                "Rothirsche, die du früher gezähmt hast, bleiben Reittiere. Neue lassen sich nicht zähmen."),
            LexiconPart.Heading("Reiten"),
            LexiconPart.List(
                "Mit ~forward~ trabt es, mit ~sprint~ dazu galoppiert es, mit ~back~ geht es zurück. ~left~ und ~right~ lenken.",
                "~jump~ setzt über einen Block, Stufen von einem Block nimmt es im Gang, durchs Wasser schwimmt es.",
                "~sneak~ steigt ab. Ein gesatteltes Tier bleibt stehen, wo du es lässt."),
            LexiconPart.Heading("Kandare für lange Ritte"),
            LexiconPart.List(
                "Das Zaumzeug mit Kandare kommt an dieselbe Stelle wie das einfache.",
                "Einmal ~forward~ genügt: Das Tier trabt weiter, auch wenn du die Taste loslässt. Ein Druck auf ~sprint~ lässt es galoppieren, der nächste wieder traben.",
                "~back~ bremst es bis zum Stand. Zurück geht es erst, wenn du die Taste danach noch einmal drückst."),
            LexiconPart.Recipes(Curbs.Bridle),
            LexiconPart.Heading("Sattelzeug"),
            LexiconPart.List(
                "Mit Sattel, Zaumzeug, Satteltaschen und den anderen Stücken in der Hand legst du sie mit Rechtsklick an. Satteltaschen und Sozius-Sitz brauchen den Sattel.",
                $"Feste Satteltaschen aus robustem Leder fassen {Mounts.SturdyLoad} statt {Mounts.Load} Stapel.",
                $"~sneak~ + Rechtsklick mit leerer Hand öffnet das Sattelzeug: Hier nimmst du alles ab und packst bis zu {Mounts.Load} Stapel in die Taschen. Im Sattel geht es mit ~hold~."),
            LexiconPart.Recipes(Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags, Content.Chemistry.ChemistryItems.SturdySaddlebags),
            LexiconPart.Heading("Medaillon und Knochenflöte"),
            LexiconPart.List(
                "Ein Medaillon an der Stirn eines zahmen Tiers macht es zu deinem: Nur du reitest es und öffnest sein Sattelzeug, und beide Karten zeigen, wo es steht. Jeder hat höchstens eines.",
                "Die vier Muster unterscheiden sich nur im Aussehen. Abnehmen kannst du das Medaillon im Sattelzeug-Fenster; stirbt das Tier, liegt es mit dem Sattelzeug am Boden.",
                $"Blase mit Rechtsklick die Knochenflöte: Dein Tier läuft zu dir, solange die Gegend um es geladen ist. Kommt es {Mounts.CallStuckSeconds} Sekunden lang nicht näher oder braucht es länger als {Mounts.CallSeconds} Sekunden, steht es plötzlich bei dir."),
            LexiconPart.Recipes(Tacks.Medal(0), Tacks.Medal(1), Tacks.Medal(2), Tacks.Medal(3), Tacks.Flute),
            LexiconPart.Heading("Zu zweit und bei Nacht"),
            LexiconPart.List(
                "Ein Sozius-Sitz hinter dem Sattel trägt einen zweiten: Rechtsklick mit leerer Hand auf ein zahmes Tier, auf dem schon jemand sitzt. Das geht auch auf fremden Reittieren; hinten lenkt man nicht, und ~sneak~ steigt ab.",
                "Abnehmen lässt sich der Sitz nur, wenn niemand darauf sitzt.",
                "Eine Eisenlaterne in der Hand hängst du mit Rechtsklick an den Hals des Tiers: Sie leuchtet dir unterwegs, und Monster scheuen ihr Licht."),
            LexiconPart.Recipes(Tacks.Pillion, Tacks.SturdyPillion),
            LexiconPart.See("guide:wapitis", "guide:fallen", "guide:herden"),
        ],
        [Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags, Tacks.Medal(0), Tacks.Medal(1), Tacks.Medal(2), Tacks.Medal(3), Tacks.Flute, Tacks.Pillion, Tacks.SturdyPillion, Curbs.Bridle]);
    }
}
