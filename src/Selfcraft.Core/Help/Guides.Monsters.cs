using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Seite über die Monster: wer wo erscheint, wie jedes angreift und was dagegen hilft. Zahlen kommen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MonsterPages()
    {
        const int Ground = WorldConstants.SeaLevel;
        (EntityKind Kind, string Where)[] homes =
        [
            (EntityKind.Mudwalker, "nachts draußen, selten auch in Höhlen"),
            (EntityKind.Crawler, "in Höhlen und dunklen Räumen, bei Tag und Nacht"),
            (EntityKind.Spitter, $"nachts draußen, frühestens am {MonsterNights.SpitterDays + 1}. Tag"),
            (EntityKind.Scurrier, $"nachts draußen, zu dritt, frühestens am {MonsterNights.ScurrierDays + 1}. Tag"),
            (EntityKind.Hulk, $"in tiefen Höhlen, ab {Ground - MonsterNights.HulkDepth} Blöcken unter dem Meeresspiegel, bei Tag und Nacht"),
        ];
        var rows = new List<string> { "Monster|Wo und wann|Leben|Schaden|Hilft am besten" };
        rows.AddRange(homes.Select(h =>
        {
            var c = Creatures.Get(h.Kind);
            return $"{c.Name}|{h.Where}|{c.Health:0.#}|{c.Damage:0.#}|{DamageTypes.Name(DamageTypes.All.OrderBy(c.ArmorAgainst).First())}";
        }));

        yield return new LexiconPage("guide:monster", Farm, "Monster",
        [
            P.Text($"Monster sind Wesen der Dunkelheit. Sie erscheinen nur, wo das Licht höchstens {Darkness.MaxLight} von {LightRegion.MaxLight} beträgt, und betreten kein helleres. "
                   + "Wer im Licht steht, ist vor allen sicher: Sie lauern dann am dunklen Rand. Das gilt auch für die Fackel oder Lampe in der Hand."),
            P.Text($"Nur wer eines trifft, macht es wütend: Dann geht es {Darkness.FurySeconds:0} Sekunden lang auf ihn los, auch mitten im Licht, und jeder weitere Treffer lässt diese Zeit neu beginnen. "
                   + $"Das Licht verbrennt es dabei langsam, in hellem Licht um {Darkness.BurnPerSecond * 100:0.#} % seines Lebens je Sekunde. Danach flieht es zurück ins Dunkle. Alle anderen Monster und Mitspieler betrifft das nicht."),
            P.Table([.. rows]),
            P.Heading("Schlickgänger und Klüftling"),
            P.List(
                "Der Schlickgänger ist langsam und schlägt hart zu. Schneide oder stich ihn, ein Hammer versinkt im Schlamm.",
                "Der Klüftling ist flach und schnell. An seinen Steinplatten gleiten Klingen ab, ein Hammer zerbricht sie."),
            P.Heading("Dornspucker"),
            P.List(
                "Er bleibt auf Abstand und schießt lange Dornen aus dem Dunkeln. Vorher bläht er sich auf: Dann hast du einen Augenblick Zeit.",
                "Er zielt dorthin, wo du beim Schuss stehst. Ein paar Schritte zur Seite genügen. Auch ein Schild und jede Mauer halten den Dorn ab, und im Licht welkt er im Flug, außer du hast den Dornspucker gerade getroffen.",
                "Gehst du auf ihn zu, weicht er zurück, aber langsamer, als du läufst. Eine Klinge schneidet ihn schnell um.",
                "Dornen, die danebengehen, bleiben stecken. Sammle sie auf: Jeder Bogen schießt sie wie Pfeile."),
            P.Heading("Huscher"),
            P.List(
                $"Sie kommen zu {(MonsterNights.PackSize == 3 ? "dritt" : MonsterNights.PackSize.ToString())}, umkreisen dich, schnellen vor, beißen und springen gleich wieder weg. Ein Biss tut wenig, viele schon.",
                "Ein Treffer genügt fast immer. Fällt einer, stieben die anderen auseinander. Nach einigen Sekunden kommen sie zurück, außer du stehst dann im Licht.",
                "Mit einer Wand im Rücken können sie dich nicht umkreisen."),
            P.Heading("Erzrücken"),
            P.List(
                "Er wohnt tief unten beim Eisen und trägt Erz auf dem Rücken. Klingen und Pfeile richten wenig aus, ein Hammer oder Streitkolben bricht ihn auf. Treffer halten ihn nicht auf.",
                $"Er richtet sich auf und stampft: Nach {AnimalMotion.QuakeLead:0.0} Sekunden bebt der Boden in {Creatures.Get(EntityKind.Hulk).AttackRange:0.#} Blöcken Umkreis. Spring im rechten Augenblick oder geh vorher weg.",
                "Er ist langsam und passt in keinen Gang, der nur einen Block breit ist."),
            P.See("guide:gegendmonster", "guide:monsterbeute", "guide:kampf", "guide:licht", "guide:schaden", "guide:ruinen", "guide:jagd", "guide:schlafen"),
        ],
        [ItemIds.Thorn]);
        foreach (var page in RegionalMonsterPages()) yield return page; // Guides.NewMonsters.cs
    }
}
