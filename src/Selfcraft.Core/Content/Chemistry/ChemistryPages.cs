using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Chemistry;

/// <summary>Der Artikel „Häute, Borax und Chromleder“ im Lexikon.</summary>
public static class ChemistryPages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:chemie", Lexicon.Craft, "Häute, Borax und Chromleder",
        [
            LexiconPart.Text("Rohe Häute verderben. Wer sie haltbar macht, hat später in Ruhe Zeit zum Gerben, und mit Chromsalz wird daraus das robuste Leder."),
            LexiconPart.Heading("Häute haltbar machen"),
            LexiconPart.List(
                "Ein Rohfell hält sechs Tage, kühl gelagert länger.",
                "Mit Salz im Raster: gesalzen hält es gut hundert Tage.",
                "Mit Fett im Raster, ein Stück für bis zu vier Häute: Sie trocknen in zwei Tagen zum Pelz. Ein Pelz verdirbt nie und taugt im Raster, an der Werkbank und zum Flicken wie ein Rohfell; gerben und zu Leim kochen kann man ihn nicht."),
            LexiconPart.Show(ItemIds.Hide, ChemistryItems.SaltedHide, ChemistryItems.OiledHide, ChemistryItems.Pelt),
            LexiconPart.Heading("Borax und Alaun"),
            LexiconPart.Text("Borax liegt in dünnen Scheiben im Schichtgestein, auf Meereshöhe und darunter. Alaun liegt selten dicht unter der Oberfläche der Wüste und "
                + "der Savanne. Lose Brocken am Boden zeigen Alaun und nicht zu tiefen Borax an."),
            LexiconPart.List(
                "Borax in der Mühle oder im Pochwerk mahlen, je Brocken zwei Pulver. Alaun und Chromit zerstößt nur das Pochwerk.",
                "Im Fass: 2 Boraxpulver je 5 l Wasser geben Boraxlösung. Häute weichen darin wie in Kalkwasser, 2 l je Haut.",
                "Im Fass: 1 zerstoßener Alaun je 5 l Wasser gibt Alaunlösung. Sie beizt Leinen zum Färben.",
                "Zwei Boraxpulver und Ton im Raster geben weiße Farbe."),
            LexiconPart.Heading("Schwefelsäure und Chromsulfat"),
            LexiconPart.List(
                "Schwefel mahlen. Im Kochtopf geben je Liter Wasser ein Salpeter und zwei Schwefelpulver 1 l Schwefelsäure.",
                "Aus 2 l Säure und zwei zerstoßenem Chromit wird 1 l Chromsulfat.",
                "Das Ergebnis kommt in den Eimer, der dabei leer wird. Bleibt etwas darin, muss ein zweiter, leerer Eimer mit in den Topf."),
            LexiconPart.Heading("Chromgerbung"),
            LexiconPart.List(
                "Häute in Kalk oder Borax weichen und am Boden schaben, wie beim gewöhnlichen Gerben.",
                "Im Kochtopf je Haut 1 l Chromsulfat: chromgegerbte Haut.",
                "Im Kochtopf je Haut ein Bienenwachs: robustes Leder."),
            LexiconPart.Show(ChemistryItems.ChromeHide, ChemistryItems.SturdyLeather),
            LexiconPart.Heading("Wofür robustes Leder"),
            LexiconPart.Text("Fester Lederrucksack, feste Erztasche und feste Satteltaschen: Sie fassen mehr als die aus gewöhnlichem Leder."),
            LexiconPart.Recipes(ItemIds.SturdyBackpack, ItemIds.SturdyOreBag, ChemistryItems.SturdySaddlebags),
        ], [ChemistryItems.SturdyLeather, ChemistryItems.ChromeHide, ChemistryItems.SaltedHide, ChemistryItems.Borax, ChemistryItems.Alum]);
    }
}
