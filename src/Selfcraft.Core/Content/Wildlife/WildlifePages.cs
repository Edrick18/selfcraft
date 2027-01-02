using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Content;

/// <summary>Die Artikel im Lexikon zu Fuchs, Waschbär, Hyäne, Gazelle, Wapiti und den Schmetterlingen.</summary>
public static class WildlifePages
{
    /// <summary>Wo welche Falter fliegen: je Lebensraum eine Zeile, in der Reihenfolge von <see cref="Entities.Butterflies.All"/>.</summary>
    private static LexiconPage Butterfly()
    {
        var homes = Entities.Butterflies.All.Select(s => s.Home).Distinct().ToArray();
        var parts = new List<P>
        {
            P.Text("Tagsüber flattern Schmetterlinge um Blumen und hohes Gras. Welche es sind, hängt davon ab, wo du bist. Bei Nacht, Regen und Kälte siehst du keine."),
            P.Heading("Kescher"),
            P.Recipes(ItemIds.ButterflyNet),
            P.List(
                "Nimm den Kescher in die Hand und schlag mit der linken Maustaste nach dem Falter.",
                "Schleiche dich an: Wer aufrecht läuft, scheucht ihn schon von Weitem auf.",
                "Gefangene Falter kannst du in eine Vitrine oder ins Regal legen."),
        };
        foreach (var home in homes)
        {
            var species = Enumerable.Range(0, Entities.Butterflies.All.Length).Where(i => Entities.Butterflies.All[i].Home == home).ToArray();
            parts.Add(P.Heading(char.ToUpper(home[0]) + home[1..]));
            parts.Add(P.Show([.. species.Select(Entities.Butterflies.ItemOf)]));
        }
        parts.Add(P.See("guide:tiere", "guide:ablagen"));
        return new LexiconPage("guide:schmetterlinge", Lexicon.Farm, "Schmetterlinge und Kescher", [.. parts], [ItemIds.ButterflyNet]);
    }

    public static IEnumerable<LexiconPage> All()
    {
        yield return Butterfly();

        yield return new LexiconPage("guide:fuechse", Lexicon.Farm, "Füchse",
        [
            P.Text("Der Fuchs lebt in Wiese, Heide und Tundra, wo es kühl bis mild ist. Er ist nachts unterwegs und ruht am Tag. In der bitterkalten Tundra und hoch oben im kalten Bergwald lebt statt seiner der weiße Polarfuchs; er benimmt sich wie der Fuchs."),
            P.List(
                "Er flieht vor dir. In die Enge getrieben, getroffen oder bei seinen Welpen beißt er zu.",
                "Er jagt Hühner und Hasen. Ein Zaun hält ihn ab.",
                "Er gibt Fleisch, Fell und etwas Talg.",
                "Gefüttert vermehrt er sich: Er braucht zwei Stück Fleisch oder Ei vom Boden, nach fünf Tagen kommen ein bis vier Welpen.",
                "Die Kastenfalle fängt ihn auch ausgewachsen, die Welpen gehen in die Korbfalle."),
            P.See("guide:tiere", "guide:fallen", "guide:jagd"),
        ], []);

        yield return new LexiconPage("guide:waschbaeren", Lexicon.Farm, "Waschbären",
        [
            P.Text("Waschbären sind nachts unterwegs."),
            Lexicon.BreedTable(EntityKind.Raccoon, "feuchtes, mildes Land", "heißes, nasses Land", "heiße, nasse Küste"),
            P.Text("Abstände in Blöcken, wenn du gehst. Schleichst du, sind sie halb so groß."),
            P.List(
                "Der Krabbenwaschbär ist hochbeinig, kurzhaarig und dunkel. Er geht aus dem Weg, droht aber dem, der ihm folgt.",
                "Der Cozumel-Waschbär ist der kleinste, blass mit goldgelbem Schwanz. Er ist neugierig und kommt von selbst heran."),
            P.List(
                "Der Waschbär flieht vor dir, wehrt sich aber, wenn du ihn triffst.",
                "Nachts holt er sich reife Beeren vom Strauch und sammelt Honigwaben, Beeren und Eier vom Boden. Eine Truhe oder ein Zaun hält ihn ab.",
                "Er gibt Fleisch, Fell und etwas Talg.",
                "Er vermehrt sich nicht. Seine Jungen gehen in die Korbfalle und wachsen in zwei Wochen heran."),
            P.See("guide:tiere", "guide:fallen", "guide:beeren"),
        ], []);

        yield return new LexiconPage("guide:hyaenen", Lexicon.Farm, "Hyänen",
        [
            Lexicon.BreedTable(EntityKind.Hyena, "heiße Savanne", "trockene Savanne", "Küste und kühleres Hochland"),
            P.Text("Abstände in Blöcken, wenn du gehst. Schleichst du, sind sie halb so groß."),
            P.List(
                "Tüpfelhyänen leben im Rudel. Wer ihnen näher als zehn Blöcke kommt, wird bedroht und dann angegriffen. Hungrig greifen sie schon ab 14 Blöcken an.",
                "Die Streifenhyäne ist klein und scheu, allein oder zu zweit. Sie sträubt die Mähne und rennt fast immer nur zum Schein auf dich zu; auch hungrig greift sie niemanden an.",
                "Die Schabrackenhyäne trägt einen langen, dunklen Mantel mit hellem Kragen. Sie lebt allein und droht lange, bevor sie zubeißt.",
                "Tüpfel- und Schabrackenhyäne jagen Gazellen, Ziegen, Hasen und Jungtiere, die Streifenhyäne nur Hasen, Hühner und Jungtiere.",
                "Sie geben Fleisch, Fell und Talg.",
                "Welpen fängst du mit der Korbfalle. Gefüttert werden sie zahm und vermehren sich."),
            P.See("guide:tiere", "guide:fallen", "guide:kampf"),
        ], []);

        yield return new LexiconPage("guide:gazellen", Lexicon.Farm, "Gazellen",
        [
            Lexicon.BreedTable(EntityKind.Gazelle, "Savanne", "trockenste Savanne", "heiße, trockene Savanne, selten"),
            P.Text("Abstände in Blöcken, wenn du gehst. Schleichst du, sind sie halb so groß."),
            P.List(
                "Sie bemerken dich von Weitem, fliehen früh und schlagen dabei Haken. Schleich dich an oder jage sie aus der Deckung mit dem Bogen.",
                "Die Dorkasgazelle ist klein, blass und die schnellste. Sie flieht als Erste und am weitesten.",
                "Die Damagazelle ist die größte, vorn rostrot und hinten weiß. Sie sieht lange her, bevor die Herde flieht, und gibt gut anderthalbmal so viel Fleisch.",
                "Sie fressen junge Feldfrüchte.",
                "Sie geben viel Fleisch, ein Fell und Talg.",
                "Sie vermehren sich nicht. Kitze fängt die Kastenfalle."),
            P.See("guide:tiere", "guide:fallen", "guide:jagd"),
        ], []);

        yield return new LexiconPage("guide:wapitis", Lexicon.Farm, "Wapitis",
        [
            P.Text("Der Wapiti ist der große Hirsch des Nordens und der Hügel und dein Reittier. Er lebt, wo es regnet und kühl ist: in der Heide, der Tundra und im kühlen Wald, im milden Land erst hoch in den Hügeln."),
            Lexicon.BreedTable(EntityKind.Wapiti, "kühles Land und Hügel", "nasser, kühler Wald", "trockenes, offenes Land"),
            P.Text("Abstände in Blöcken, wenn du gehst. Schleichst du, sind sie halb so groß."),
            P.List(
                "Der Roosevelt-Wapiti ist der schwerste und dunkelste, mit dickem Geweih. Er flieht spät, und der Hirsch stellt sich oft.",
                "Der Tule-Wapiti ist klein, hell und schnell. Er zieht in großen Herden und flieht früh und weit."),
            P.List(
                "Der Wapiti flieht vor dir. Der Hirsch wehrt sich jedes zweite Mal, wenn du ihn triffst, und hält in der Brunft stand.",
                "Den Hirsch hörst du weit röhren.",
                "Er gibt Fleisch, Fell, Talg und Sehnen, der Hirsch auch sein Geweih.",
                "Er vermehrt sich nicht. Ein Kalb fängst du mit der Kastenfalle und ziehst es groß."),
            P.See("guide:reiten", "guide:fallen", "guide:hirsche", "guide:tiere"),
        ], []);
    }
}
