using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Pilze, alle Arten in Tabellen, und warum es sich lohnt, an dieselbe Stelle zurückzukommen.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MushroomPages()
    {
        yield return new LexiconPage("guide:pilze", World, "Pilze",
        [
            P.Text("Was du pflückst, ist nur die Frucht. Der eigentliche Pilz ist das Myzel, ein feines Geflecht in der Erde oder im Holz, und das lebt weiter."),
            P.Heading("Wiederkommen lohnt sich"),
            P.List(
                $"Merk dir gute Stellen. Pflücken schadet dem Myzel nicht: Nach zehn bis zwanzig Tagen Ruhe stehen dort neue Pilze derselben Art, im Umkreis von {Mycelium.GroundReach} Blöcken um das Myzel.",
                $"Es ruht nur an warmen Tagen aus, über {Mycelium.WarmDay:0} °C. Im Winter wächst also nichts.",
                "Bei Frost vergehen die Pilze, und auch ohne Frost stehen sie höchstens zwanzig bis vierzig Tage. Das Myzel überlebt beides.",
                "Wer den Boden umgräbt, in dem das Myzel sitzt, zerstört die Stelle für immer. Bei Baumpilzen sitzt es im Stamm: Wird der Baum gefällt, fallen die Pilze mit herunter, und neue kommen dort nicht mehr.",
                $"Eine Art ist hart wie Holz und vergeht nie von selbst: {string.Join(", ", Mushrooms.All.Where(m => m.Lasts).Select(m => m.Name))}."),
            P.Heading("Sammeln und essen"),
            P.List(
                "Pilze pflückst du mit der Hand, jeder gibt einen. Roh machen sie ein wenig satt, in Suppe und Eintopf mehr. Sie zählen als Gemüse und halten sich fast drei Wochen.",
                "Nicht jede Art gibt es überall: In einer Gegend wachsen nur manche. Weiter weg stehen andere.",
                "In jeder Welt sind andere Pilze giftig, und auch ihre Namen sind neu verteilt. Weder Name noch Aussehen verraten etwas, da hilft nur Probieren. Der falsche tötet.",
                "Hast du einen gegessen, roh oder in einem Gericht, dann weißt du für immer, was er tut. Von da an steht es bei seinem Namen und in den Tabellen hier. Deine Mitspieler wissen es nicht, sag es ihnen.",
                "Kochen hilft nicht, im Eintopf verteilt sich das Gift nur auf die Bissen.",
                "Pilze vom Boden passen in den Blumentopf, Baumpilze nicht. Zurück in die Erde setzen kannst du keinen, aber seine Brut."),
            P.Heading("Unter Bäumen"), Table(ShroomPlace.Woods),
            P.Heading("Auf der Wiese"), Table(ShroomPlace.Meadow),
            P.Heading("Am Stamm"), Table(ShroomPlace.Trunk),
            P.See("guide:pilzzucht", "guide:kochtopf", "guide:naturstoffe", "guide:landschaften"),
        ], [.. Mushrooms.All.Select(m => m.Id)]);

        static P Table(ShroomPlace place) => P.Table([place == ShroomPlace.Meadow ? "Pilz|Jahresmittel|Wirkung" : "Pilz|Baum|Jahresmittel|Wirkung",
            .. Mushrooms.All.Where(m => m.Place == place).Select(m => $"{m.Name}|{(place == ShroomPlace.Meadow ? "" : TreeOf(m) + "|")}{MushroomItems.Climate(m)}|{Effect(m)}")]);

        static string TreeOf(Mushroom m) => m.Wood switch { ShroomWood.Leaf => "Laub", ShroomWood.Needle => "Nadel", ShroomWood.Tropical => "Tropen", _ => "alle" };

        static string Effect(Mushroom m) => ShroomLore.Here.Effect(m) is not { } e ? "unbekannt"
            : string.Join(", ", new[] { e.Toxic ? $"giftig, −{e.Harm:0.#} Leben" : "", e.Heady ? "berauscht" : "" }.Where(t => t.Length > 0)) is { Length: > 0 } text ? text : "essbar";
    }
}
