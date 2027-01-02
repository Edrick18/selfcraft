using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Seiten über die wilden Tiere: je Art ihre Rassen, wo sie leben, was sie tun und was dagegen hilft. Zahlen kommen aus <see cref="Breeds"/> und <see cref="Temper"/>.</summary>
public static partial class Lexicon
{
    /// <summary>Eine Zeile je Rasse, in der Reihenfolge ihrer Nummern; <paramref name="homes"/>: wo sie lebt, leer für eine, die nirgends vorkommt.</summary>
    internal static LexiconPart BreedTable(EntityKind kind, params string[] homes)
    {
        var rows = new List<string> { "Rasse|lebt|Leben|Schaden|bemerkt dich ab|zu nah ab" };
        rows.AddRange(Breeds.Of(kind).Where(b => homes[b.Id].Length > 0).Select(b =>
        {
            var def = Breeds.Def(kind, b.Id);
            var (notice, near) = Temper.Of(kind, b.Id) is { } t ? (t.Notice, !t.Grazer && t.Far == Act.Flee ? t.Notice : System.Math.Max(System.Math.Max(t.AvoidsAt, t.FleesAt), t.Near)) : (Hunger.PersonRange(kind, 10), Hunger.Scent);
            return $"{b.Name}|{homes[b.Id]}|{def.Health:0.#}|{(def.Damage > 0 ? $"{def.Damage:0.#}" : "–")}|{notice:0.#}|{near:0.#}";
        }));
        return P.Table([.. rows]);
    }

    private static IEnumerable<LexiconPage> BeastPages()
    {
        static TemperDef Wild(EntityKind kind, byte breed) => Temper.Of(kind, breed)!;
        const string Distances = "Abstände in Blöcken, wenn du gehst; zu nah heißt, dass es geht, flieht oder droht. Schleichst du, sind sie halb so groß, rennst du, anderthalbmal so groß.";

        yield return new LexiconPage("guide:tiere", Farm, "Wilde Tiere",
        [
            P.Text("Jede Rasse benimmt sich anders. Grundlos greift aber keine an: Du bist zu nah, das Tier hat Junge oder Hunger, es ist Brunft, es kommt nicht weg, oder du hast es getroffen. Für den Eisbären und für hungrige Wölfe und Braunbären bist du Beute."),
            P.Heading("Abstand halten"),
            P.List(
                "Schleichst du, bemerken dich Tiere erst auf die halbe Entfernung. Rennst du, hören sie dich anderthalbmal so weit. Hinter Hügeln und Mauern fällst du weniger auf.",
                "Hebt ein Tier den Kopf und sieht her, hat es dich bemerkt. Bleib stehen oder geh langsam zurück.",
                "Drohen erkennst du: Der Bär richtet sich auf und wird laut, der Wolf senkt den Kopf und knurrt, Hirsche und Rinder scharren mit dem Huf. Geh langsam zurück, dann passiert meist nichts. Wer vor einem drohenden Raubtier wegrennt, wird verfolgt.",
                "Eine Mutter mit Jungen warnt nur kurz. Halte dich von Jungtieren fern.",
                "Rohes Fleisch oder roher Fisch in der Hand lockt hungrige Raubtiere an."),
            P.Heading("Hunger und Jagd"),
            P.List(
                $"Wölfe und Bären sind {(1 - Hunger.Hungry) / Hunger.PerDay:0} Tage nach dem Fressen wieder hungrig, im Winter früher. Von Dezember bis März sind die meisten mager und gefährlicher.",
                "Hungrig jagen sie Hasen, Hühner, Schafe, Ziegen und Hirsche, dazu Frischlinge und Kälber. Danach fressen und ruhen sie.",
                "Auch dein Vieh ist Beute. Durch einen Zaun kommt kein Raubtier, und es beißt auch nicht hindurch. Nur zwischen den Drähten eines Drahtzauns schlüpfen Wölfe hindurch.",
                "In einer neuen Welt kommen Raubtiere erst nach einem halben Tag.",
                "Bei einem tiefen Sturz verletzen sich Tiere wie du, Ziegen, Schafe und Hirsche weniger."),
            P.Heading("Im Pferch"),
            P.List(
                "Eingesperrte wilde Tiere gewöhnen sich an dich und lassen dich doppelt so nah heran. An Futter und Trog stört sie nur, wer rennt.",
                "Gefüttert werden Tiere zahm. Dann benehmen sich alle Rassen gleich und laufen höchstens weg, wenn du auf sie zurennst. Rasse und Aussehen geben sie an die Jungen weiter."),
            P.See("guide:baeren", "guide:woelfe", "guide:hirsche", "guide:wildschweine", "guide:schafe", "guide:ziegen", "guide:rinder", "guide:hasen", "guide:fuechse", "guide:waschbaeren", "guide:hyaenen", "guide:gazellen", "guide:wapitis", "guide:rassen", "guide:herden", "guide:jagd", "guide:kampf"),
        ], []);

        var (brown, polar) = (Wild(EntityKind.Bear, Breeds.Brown), Wild(EntityKind.Bear, Breeds.Polar));
        var (panda, sunBear) = (Wild(EntityKind.Bear, Breeds.Panda), Wild(EntityKind.Bear, Breeds.SunBear));
        yield return new LexiconPage("guide:baeren", Farm, "Bären",
        [
            BreedTable(EntityKind.Bear, "kühler Wald, Taiga, Tundra und Gebirge", "milder, feuchter Wald", "ewiges Eis und kalte Küste", "warmer, feuchter Wald", "heißer, feuchter Wald"),
            P.Text(Distances),
            P.Heading("Braunbär"),
            P.List(
                "Er geht Menschen aus dem Weg. Kommst du ihm zu nahe, richtet er sich auf und brummt. Danach rennt er meist nur zum Schein auf dich zu und bleibt kurz vor dir stehen.",
                "Bleib dann stehen oder geh langsam zurück: Er lässt dich in Ruhe. Wer rennt oder näher kommt, wird angegriffen.",
                $"Hungrig ist er anders: Er kommt näher, droht nur kurz und greift ab {brown.HungryRange:0} Blöcken an."),
            P.Heading("Schwarzbär"),
            P.List(
                "Er flieht lieber. Er droht nur, wenn er nicht wegkommt, und rennt dann fast immer nur zum Schein auf dich zu.",
                "Hungrig schleicht er nachts zu Fleisch und Fisch am Boden. Geh auf ihn zu, dann läuft er weg."),
            P.Heading("Eisbär"),
            P.List(
                "Er schleicht sich an, hungrig schon von Weitem. Ohne Rüstung tötet dich sein erster Biss.",
                $"Vor dem Angriff droht er {polar.ThreatSeconds:0} Sekunden. Renn dann sofort weg. Ist er satt, bleib stehen oder geh langsam zurück: Er beißt nur den, der ihm noch näher kommt."),
            P.Heading("Pandabär und Sonnenbär"),
            P.List(
                "Sie jagen nicht, auch nicht hungrig, und holen sich weder Fleisch noch Fisch. Jeder ist allein unterwegs, und sie vermehren sich nicht.",
                $"Der Pandabär ist scheu und droht meist nur: Kommst du ihm näher als {panda.Near:0} Blöcke, richtet er sich auf und bellt.",
                $"Der Sonnenbär ist der kleinste Bär. Er flieht früh, und bleibst du näher als {sunBear.Near:0} Blöcke, wehrt er sich.",
                "Aus ihrem Fell nähst du Pelzrüstung wie aus den anderen Bärenfellen. Sie halten keine Winterruhe."),
            P.Heading("Stimmen"),
            P.List(
                "Du hörst, welcher Bär vor dir steht: Der Braunbär brummt, der Schwarzbär bläst und klappert mit den Zähnen, der Eisbär faucht tief und lang, der Pandabär bellt, der Sonnenbär brüllt heiser.",
                "In Ruhe grunzt der Schwarzbär, der Eisbär schnaubt, der Pandabär blökt wie ein Lamm, und der Sonnenbär summt."),
            P.Heading("Honig"),
            P.List(
                "Offen liegender Honig lockt jeden Bären, auch einen satten: Honigwaben und Eimer mit Honig am Boden. Vom Eimer bleibt nur der leere liegen.",
                "Räum Honig in eine Truhe oder hinter einen Zaun. Oder wirf eine Wabe weg: Solange der Bär frisst, ist er beschäftigt."),
            P.Heading("Mütter und Winter"),
            P.List(
                $"Oft hat eine Braun-, Schwarz- oder Eisbärin ein oder zwei Junge dabei. Braunbärin und Eisbärin greifen fast sofort an, wer ihnen näher als {brown.YoungRange:0} oder {polar.YoungRange:0} Blöcke kommt, und lassen erst ab, wenn du {Temper.YoungClear:0} Blöcke weg bist. Die Schwarzbärin droht viel und greift selten an.",
                "Braunbär und Schwarzbär halten Winterruhe: Von Mitte Dezember bis gegen Ende Februar, gut neun Wochen, kommen keine neuen. Davor und danach sind sie unterwegs und meist hungrig. Der Eisbär ist immer da."),
            P.See("guide:tiere", "guide:kampf", "guide:kadaver", "guide:jagd"),
        ], []);

        var white = Wild(EntityKind.Wolf, Breeds.White);
        yield return new LexiconPage("guide:woelfe", Farm, "Wölfe",
        [
            BreedTable(EntityKind.Wolf, "Wald, Wiese und Taiga", "ewiges Eis und Tundra im hohen Norden", "Heide und Savanne"),
            P.Text(Distances),
            P.Heading("Grauwolf"),
            P.List(
                "Er lebt im Rudel und jagt hungrig auch Menschen. Er knurrt, bevor er losläuft. Satt lässt er dich in Ruhe.",
                "Wie weit er dir folgt und wie du ihn loswirst, steht auf der Seite „Kampf, Rüstung und Schilde“."),
            P.Heading("Polarwolf"),
            P.List(
                $"Er kennt kaum Menschen. Satt kommt er aus Neugier bis auf {white.ComesTo:0} Blöcke heran, sieht eine Weile zu und geht wieder. Gehst du auf ihn zu, weicht er zurück.",
                $"Hungrig droht er ab {white.HungryRange:0} Blöcken kurz und greift dann an, das ganze Rudel mit ihm.",
                $"Die Wölfin greift jeden an, der ihren Welpen näher als {white.YoungRange:0} Blöcke kommt."),
            P.Heading("Steppenwolf"),
            P.List(
                "Er ist kleiner, lebt zu zweit und ist sehr scheu. Auch hungrig flieht er vor dir.",
                "Am Tag ruht er, nachts jagt er Hasen, Hühner und Jungtiere."),
            P.See("guide:tiere", "guide:kampf", "guide:herden", "guide:jagd"),
        ], []);

        var (stag, moose) = (Wild(EntityKind.Deer, Breeds.RedDeer).Rutting!, Wild(EntityKind.Deer, Breeds.Moose));
        yield return new LexiconPage("guide:hirsche", Farm, "Rehe, Hirsche und Elche",
        [
            BreedTable(EntityKind.Deer, "Waldrand, Wiese, Heide und Savanne", "kühler Wald und Gebirge", "Taiga und nasse Tundra", "Tundra und kalter Wald",
                "lichter Wald, kühl bis mild", "heißer, dichter Wald", "warmes, feuchtes Land", "nasses, offenes Land, mild", "kühler, dichter Wald",
                "warmes, trockenes Hochland", "warmes Land ohne dichten Wald", "kaltes, trockenes Hochland", "feuchter Wald, kühl bis mild"),
            P.Text(Distances),
            P.List(
                "Das Reh steht erst still, flieht spät und in Sprüngen und bleibt bald stehen, um zurückzusehen. Wer schleicht, kommt nah heran.",
                $"Rothirsche fliehen früh und als ganzes Rudel. In der Brunft, von Mitte September bis Ende Oktober, bleibt der Hirsch stehen: Er droht ab {stag.Near:0} Blöcken und greift ab {stag.ChargesAt:0} an.",
                $"Der Elch flieht nicht. Er grast weiter, droht ab {moose.Near:0} Blöcken und stößt den, der näher als {moose.ChargesAt:0} bleibt. Am gefährlichsten ist die Kuh mit Kalb.",
                "Rentiere ziehen in Herden und fliehen geschlossen hinter der ältesten Kuh.",
                "Ein Geweih tragen die Männchen, beim Rentier auch die Kuh. Nur dem Wasserreh fehlt es; der Bock hat dafür kleine Hauer."),
            P.Heading("Weitere Hirsche"),
            P.List(
                "Sie fliehen vor dir. Axis- und Damhirsche ziehen in Rudeln und folgen einem Leittier.",
                "Spießhirsch, Wasserreh und Pudu sind klein, leben allein und springen erst spät davon.",
                "Kein Hirsch vermehrt sich bei dir, auch nicht gefüttert."),
            P.See("guide:geweihe", "guide:tiere", "guide:jagd", "guide:bogenbau", "guide:kadaver"),
        ], []);

        var (sow, boar, warthog) = (Wild(EntityKind.Pig, Breeds.Boar), Wild(EntityKind.Pig, Breeds.Boar).Bull!, Wild(EntityKind.Pig, Breeds.Warthog));
        var (river, elder) = (Wild(EntityKind.Pig, Breeds.RiverHog).Bull!, Wild(EntityKind.Pig, Breeds.ElderBoar).Bull!);
        yield return new LexiconPage("guide:wildschweine", Farm, "Wildschweine",
        [
            BreedTable(EntityKind.Pig, "überall, wo es nicht heiß ist", "heiße Savanne", "heißer, feuchter Wald", "wie das Wildschwein, selten"),
            P.Text(Distances),
            P.List(
                $"Wildschweine traben davon, sobald sie dich bemerken. Der Keiler bleibt: Er droht ab {boar.Near:0} Blöcken und stößt ab {boar.ChargesAt:0}.",
                $"Die Bache greift jeden an, der den Frischlingen näher als {sow.YoungRange:0} Blöcke kommt.",
                "Am Tag liegt die Rotte viel und bemerkt dich später, nachts ist sie auf den Beinen.",
                $"Das Warzenschwein rennt schon ab {warthog.FleesAt:0} Blöcken weit davon. In die Enge getrieben kämpft es fast sofort.",
                $"Der alte Keiler ist grau, vernarbt und groß wie ein Kalb. Er zieht allein oder mit einer alten Bache und weicht niemandem: Er droht ab {elder.Near:0} Blöcken und stößt ab {elder.ChargesAt:0}, dreimal so zäh und doppelt so hart wie ein junger.",
                $"Das Pinselohrschwein lebt im Regenwald und ist nachts unterwegs. Der Keiler droht ab {river.Near:0} Blöcken und stößt ab {river.ChargesAt:0}."),
            P.See("guide:tiere", "guide:herden", "guide:jagd", "guide:zugtiere"),
        ], []);

        var ram = Wild(EntityKind.Sheep, Breeds.Bighorn).Rutting!;
        yield return new LexiconPage("guide:schafe", Farm, "Schafe",
        [
            BreedTable(EntityKind.Sheep, "Wiese, Hügel und Bergwald", "kahles Gebirge und Tundra", "mildes, eher trockenes Land", "Heide", "warme Steppe und Savanne", "feuchtes Hügelland, kühl bis mild"),
            P.Text(Distances),
            P.List(
                "Wildschafe traben aus dem Weg. Kommst du trotzdem näher, fliehen sie bergauf.",
                "Das Dickhornschaf steht gern auf Felsbändern und springt zwei Blöcke hohe Felsstufen hinauf.",
                $"Von Mitte September bis Ende November messen sich die Dickhornwidder: Sie nehmen Anlauf und stoßen die Hörner gegeneinander. Dann dulden sie auch dich nicht, drohen ab {ram.Near:0} Blöcken und stoßen ab {ram.ChargesAt:0}."),
            P.Heading("Hausschafe"),
            P.List(
                "Sie tragen von Anfang an dichte Wolle, lassen dich näher heran als Wildschafe und ziehen in größeren Herden.",
                "Das Merinoschaf gibt die meiste und feinste Wolle, weiß. Der Widder trägt gedrehte Hörner.",
                "Die Heidschnucke ist klein, langhaarig und grau, mit schwarzem Kopf. Ihre Wolle ist grob und wenig, dafür ist sie flink und wachsam.",
                $"Das Karakulschaf ist schwarz, hat Schlappohren und einen Fettschwanz: Es gibt viel Talg. Der Widder weicht nicht, er droht ab {Wild(EntityKind.Sheep, Breeds.Karakul).Bull!.Near:0} Blöcken.",
                "Das Fuchsschaf hat einen fuchsroten Kopf ohne Hörner und ein goldgelbes Vlies. Es flieht bergauf wie ein Wildschaf."),
            P.See("guide:tiere", "guide:wolle", "guide:rassen", "guide:herden", "guide:jagd"),
        ], []);

        var snow = Wild(EntityKind.Goat, Breeds.SnowGoat);
        var muskox = Wild(EntityKind.Goat, Breeds.Muskox);
        yield return new LexiconPage("guide:ziegen", Farm, "Ziegen und Steinböcke",
        [
            BreedTable(EntityKind.Goat, "", "kaltes Hochgebirge", "heißes, trockenes Bergland", "mildes Hochgebirge", "kalte Gipfel",
                "offene Tundra und Eis im hohen Norden", "kühles, offenes Hochland",
                "kühles, trockenes Hochland", "heißes Land mit etwas Regen", "kühles, trockenes Hügelland", "warmes, trockenes Hügelland", "mildes, auch feuchtes Hochgebirge"),
            P.Text(Distances),
            P.List(
                $"Steinböcke, Schraubenziegen und Schneeziegen fliehen bergauf und springen {snow.Climbs} Blöcke hohe Felsstufen hinauf. Ein Wolf kommt dort nicht nach.",
                "Mauern und Zäune halten sie auf wie andere Ziegen. Eingesperrte klettern auch nicht aus einer Grube.",
                $"Die Schneeziege rennt nicht weg. Sie geht langsam beiseite, droht ab {snow.Near:0} Blöcken und stößt ab {snow.ChargesAt:0}.",
                $"Moschusochsen fliehen, sobald du näher als {muskox.FleesAt:0} Blöcke kommst. Triffst du einen, wehrt sich nur der Bulle, und der in der Hälfte der Fälle; beim Goldtakin ist es genauso.",
                "Der Goldtakin ist groß und schwer, klettert aber wie ein Steinbock und flieht bergauf."),
            P.Heading("Hausziegen und Tur"),
            P.List(
                "Angoraziege, Sirohiziege, Schwarzhalsziege und Nubische Ziege fliehen früh, klettern aber nicht. Sie passen gut in einen Pferch und geben Milch wie alle Ziegen.",
                "Die Angoraziege trägt lange weiße Locken, die Schwarzhalsziege ist vorn schwarz und hinten weiß, die Sirohiziege rostbraun gefleckt mit Glöckchen an der Kehle, die Nubische Ziege hat eine gewölbte Nase und sehr lange Ohren.",
                "Der Dagestan-Tur ist eine Bergziege mit dicken, glatten Hörnern. Er springt Felsstufen hinauf wie ein Steinbock."),
            P.See("guide:tiere", "guide:herden", "guide:bogenbau", "guide:jagd"),
        ], []);

        var (bull, bison, wisent) = (Wild(EntityKind.Cattle, Breeds.Aurochs).Bull!, Wild(EntityKind.Cattle, Breeds.Bison), Wild(EntityKind.Cattle, Breeds.Wisent));
        yield return new LexiconPage("guide:rinder", Farm, "Wildrinder",
        [
            BreedTable(EntityKind.Cattle, "Wiese und Savanne, einzeln in der Heide", "feuchter, kühler Wald", "trockenes Grasland, seltener Heide"),
            P.Text(Distances),
            P.List(
                $"Auerochsen gehen dir aus dem Weg, nur der Stier bleibt: Er droht ab {bull.Near:0} Blöcken und greift ab {bull.ChargesAt:0} an.",
                $"Haben sie Kälber, stellen sich alle Großen im Ring um sie, sobald du näher als {Temper.RingAt:0} Blöcke kommst oder ein Wolf jagt. Ein Kalb im Ring holt kein Wolf.",
                $"Der Wisent ist ruhig. Er weicht aus, droht lange und stößt erst den, der näher als {wisent.ChargesAt:0} Blöcke stehen bleibt.",
                $"Erschrickt ein Bison, ab {bison.FleesAt:0} Blöcken oder nach einem Treffer, rennt die ganze Herde. Geh ihr aus dem Weg: Sie stößt um, was vor ihr steht."),
            P.See("guide:tiere", "guide:herden", "guide:zugtiere", "guide:goepel"),
        ], []);

        yield return new LexiconPage("guide:hasen", Farm, "Hasen und Kaninchen",
        [
            BreedTable(EntityKind.Hare, "offenes Land", "Tundra, Eis und kaltes Gebirge", "milde Wiesen und Heiden", "heißes, trockenes Buschland"),
            P.Text(Distances),
            P.List(
                "Feldhase und Schneehase drücken sich flach an den Boden und warten, bis du fast auf sie trittst. Dann rennen sie los und schlagen Haken.",
                "Der Schneehase ist im Winter weiß, im ewigen Eis das ganze Jahr.",
                "Wildkaninchen leben zu mehreren. Sie fliehen früh, aber nicht weit.",
                "Der Kaphase hat die längsten Löffel und lebt dort, wo es heiß und trocken ist.",
                "Alle vier vermehren sich wie Nutztiere, wenn sie zweimal Gemüse gefressen haben und ein Rammler in der Nähe ist: nach 5 Tagen ein bis vier Junge."),
            P.See("guide:tiere", "guide:jagd", "guide:kadaver"),
        ], []);
    }
}
