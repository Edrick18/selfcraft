using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Dächer und Deckstoffe.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> RoofsPages()
    {
        var kinds = Enum.GetValues<RoofKind>();
        ushort[] slopes = [.. kinds.Select(k => Roofs.Slope(k))], ridges = [.. kinds.Select(k => Roofs.Ridge(k))];
        yield return new LexiconPage("guide:dach", Craft, "Dächer",
            [
                LexiconPart.Text("Ein schräges Dach hält Regen, Schnee und Tageslicht ab und schließt einen Raum ab wie eine Wand. Darunter ist Platz zum Stehen, und man kann es von außen hinauflaufen."),
                LexiconPart.Heading("Zwei Bauteile, alles andere entsteht von selbst"),
                LexiconPart.List(
                    "Die Dachschräge steigt in Blickrichtung an. Setz die erste Reihe auf die Außenwand, die nächste einen Block höher und einen weiter hinten.",
                    "Ist das Haus eine gerade Zahl Blöcke breit, stoßen die Schrägen oben zusammen und bekommen eine Kappe. Bei ungerader Breite kommt in die Mitte der First. Er richtet sich nach dem Dach, auf dem er sitzt.",
                    "Steht an der Ecke eine Schräge, die zur Seite ansteigt, wird daraus ein Grat (außen) oder eine Kehle (innen). So entstehen Walmdächer, Anbauten und Gauben.",
                    "Freie Enden schließen sich mit einem Giebel, freie Unterkanten stehen über die Wand hinaus.",
                    "Alle Deckungen passen aneinander, auch die Glasdach-Schräge: So bekommt ein Dach ein Fenster."),
                LexiconPart.Heading("Die Deckungen"),
                LexiconPart.Table(
                    "Dach|woraus|brennt",
                    "Erddach|verdichtete Erde und Stöcke|nein",
                    "Strohdach|Trockengras und Stöcke|ja",
                    "Schindeldach|Holzschindeln und Stöcke|ja",
                    "Bretterdach in zwölf Hölzern|nur Bretter einer Holzart|ja",
                    "Altes Bretterdach|alte Bretter aus Ruinen|ja",
                    "Ziegeldach|Dachziegel und Bretter|nein",
                    "Schieferdach|Schieferplatten und Ton|nein",
                    "Kupferdach|Kupferblech und Bretter|nein",
                    "Blechdach|Stahlblech und Bretter|nein",
                    "Ziegeldach in weiteren Farben|farbige Dachziegel und Bretter|nein",
                    "Bambusdach|Bambusstangen|ja",
                    "Altes Strohdach|Strohdach, im Wasserfass verwittert|ja"),
                LexiconPart.Text("Das Erddach kannst du dir am ersten Tag leisten (siehe Bauen mit Erde)."),
                LexiconPart.Recipes(slopes),
                LexiconPart.Text($"Der First braucht dieselben Zutaten wie die Schräge, nur anders gelegt. Beim Strohdach ist er dicker: {RoofingItems.ThatchRidge} statt {RoofingItems.ThatchSlope} Trockengras."),
                LexiconPart.Recipes(ridges),
                LexiconPart.Heading("Deckstoffe"),
                LexiconPart.List(
                    $"Holzschindeln: einen Stamm mit dem Beil spalten, das Beil liegt im Raster rechts neben dem Stamm. Ein Stamm gibt {RoofingItems.ShinglesPerLog}.",
                    $"Dachziegel: aus Ton formen, {RoofingItems.TilesFormed} auf einmal, dann in der Brenngrube brennen. In eine Grube passen {RoofingItems.TilesPerPit}.",
                    $"Schieferplatten: einen Block Schiefer mit dem Meißel spalten. Ein Block gibt {RoofingItems.PlatesPerSlate}.",
                    "Farbige Dachziegel brennt der Bienenkorbofen, wie die Ziegel je nach Ton und offenen Klappen. Feuerton gibt helle Dachziegel mit dunklen Flecken.",
                    "Kupferblech und Stahlblech schmiedest du am Amboss oder im Hammerwerk.",
                    "Altes Strohdach: Schrägen oder Firste vom Strohdach zwei Tage in ein Fass mit Wasser legen. Ein Liter reicht für vier."),
                LexiconPart.Recipes(ItemIds.WoodShingle, ItemIds.SlatePlate, ItemIds.RoofTile),
                LexiconPart.Heading("Wetter und Feuer"),
                LexiconPart.List(
                    "Im Winter bleibt Schnee auf dem Dach liegen und taut, wenn es wärmer wird.",
                    "Stroh, Bambus, Schindeln und Bretter fangen Feuer. Halte Brenngruben und Meiler fern oder decke mit Erde, Ziegeln, Schiefer oder Blech."),
                LexiconPart.See("guide:erdbau", "guide:bauen", "guide:brenngrube", "guide:glas"),
            ],
            [.. slopes, .. ridges, ItemIds.WoodShingle, ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.SlatePlate, .. Content.DecoRoofIds.All]);
    }
}
