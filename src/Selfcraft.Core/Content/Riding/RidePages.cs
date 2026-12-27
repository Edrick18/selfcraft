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
            LexiconPart.Heading("Sattelzeug"),
            LexiconPart.List(
                "Mit Sattel, Zaumzeug oder Satteltaschen in der Hand legst du sie mit Rechtsklick an. Satteltaschen brauchen den Sattel.",
                $"Feste Satteltaschen aus robustem Leder fassen {Mounts.SturdyLoad} statt {Mounts.Load} Stapel.",
                $"~sneak~ + Rechtsklick mit leerer Hand öffnet das Sattelzeug: Hier nimmst du alles ab und packst bis zu {Mounts.Load} Stapel in die Taschen. Im Sattel geht es mit ~hold~."),
            LexiconPart.Recipes(Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags, Content.Chemistry.ChemistryItems.SturdySaddlebags),
            LexiconPart.See("guide:wapitis", "guide:fallen", "guide:herden"),
        ],
        [Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags]);
    }
}
