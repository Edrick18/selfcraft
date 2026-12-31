using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Schmuck für die Stube.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> DecorPages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        yield return new LexiconPage("guide:teppiche", Craft, "Matten, Felle und Teppiche",
            [
                LexiconPart.Text("Ein Teppich liegt flach auf dem Boden, du läufst darüber. Er dämpft den Schritt: Darauf bist du leiser zu hören als auf Holz oder Stein."),
                LexiconPart.Heading("Was es gibt"),
                LexiconPart.Table(
                    "Stück|woraus",
                    "Schilfmatte|acht Schilfhalme, mit dem Messer geschnitten; geht vom ersten Tag an",
                    "Strohmatte|Trockengras; geht vom ersten Tag an",
                    "Fellteppich|zwei Rohfelle, mit dem Messer zugeschnitten",
                    "Gewebter Teppich|gefärbtes Leinen, in zehn Farben"),
                LexiconPart.Recipes(Decor.ReedMat, Decor.StrawMat, Decor.FurRug, Decor.RugOf(Dye.Red)),
                LexiconPart.Heading("Legen"),
                LexiconPart.List(
                    "Der Boden darunter braucht eine ganze Oberseite. Ein Halbblock geht, wenn er oben im Block liegt.",
                    "Gleiche Teppiche nebeneinander werden zu einem großen: Die Bordüre läuft nur außen herum, das Muster geht durch.",
                    "Die Fransen sitzen an zwei Seiten: vor dir und gegenüber. Legst du an einen Teppich an, richtet sich das neue Stück nach ihm.",
                    "Mit einer anderen Farbe in der Hand tauschst du ein Stück aus.",
                    "Nimmst du den Boden darunter weg, fällt der Teppich herunter."),
                LexiconPart.Heading("Möbel darauf"),
                LexiconPart.Text("Was du auf einen Teppich stellst, kommt an seine Stelle, und das Stück Teppich kommt zu dir zurück. Liegt ringsum noch derselbe Teppich, sieht es aus, als liefe er unter Tisch, Truhe oder Lampe weiter. Nimmst du das Möbel weg, legst du das Stück wieder hin."),
                LexiconPart.Text("Stroh, Fell und Stoff brennen. Halte offenes Feuer davon fern."),
            ],
            [.. Decor.Kinds.Select(k => k.First).Where(Decor.IsRug)]);

        yield return new LexiconPage("guide:blumentopf", Craft, "Pflanzen in der Stube",
            [
                LexiconPart.Text("Blumen, Farne, Pilze, kleine Kakteen und junge Eichen gedeihen auch im Haus."),
                LexiconPart.Table(
                    "Gefäß|Platz|woraus",
                    "Blumentopf|eine Pflanze|Ton formen und brennen",
                    "Blumenschale|drei kleine|Ton formen und brennen",
                    "Pflanzkübel|drei|Bretter und Erde; mehrere nebeneinander werden zu einem Kasten"),
                LexiconPart.Recipes(Decor.Planter),
                LexiconPart.Text("Topf und Schale gibt es in neun weiteren Tonfarben, je nach Ton und Brand, und mit Glasur. Glasierte verkauft der Handwerkshändler, manche liegen in alten Truhen."),
                LexiconPart.Heading("Bepflanzen"),
                LexiconPart.List(
                    "Mit der Pflanze in der Hand Rechtsklick auf das Gefäß. Ein Eichensamen steht gleich als junge Eiche da.",
                    "Pflanzen, die man nicht pflücken kann, etwa Farn, Heidekraut oder Kaktus: Nimm das Gefäß in die Hand und klicke mit rechts auf die Pflanze. Dann steht es an ihrer Stelle, und sie wächst darin.",
                    "Mit leerer Hand Rechtsklick nimmt die letzte Pflanze wieder heraus. Du kannst sie in ein anderes Gefäß stellen."),
                LexiconPart.Text("Die Pflanzen brauchen kein Wasser und kein Licht und verblühen nicht. Baust du das Gefäß ab, fällt alles heraus."),
            ],
            [ItemIds.RawFlowerPot, ItemIds.RawFlowerBowl, Decor.FlowerPot, Decor.FlowerBowl, Decor.Planter]);

        yield return new LexiconPage("guide:wandbehang", Craft, "Schmuck für die Wand",
            [
                LexiconPart.Text("Ein Wandbehang ist ein Tuch an einer Stange. Jede Farbe trägt ihr eigenes Zeichen."),
                LexiconPart.Table("Farbe|Zeichen", "Weiß|Stern", "Rot|Hirsch", "Blau|Anker", "Gelb|Sonne", "Grün|Baum mit Früchten", "Orange|Feuer", "Lila|Blüte", "Braun|Auerochse",
                    "Schwarz|Adler", "Grau|Turm"),
                LexiconPart.List(
                    "Er hängt an jeder festen Wand.",
                    "Rechtsklick mit demselben Behang verlängert ihn nach unten. Was unten dranhängt, braucht keine Wand; so wird daraus ein Vorhang vor einer Öffnung.",
                    "Gleiche nebeneinander, die gleich lang sind, werden zu einem breiten Tuch. Verschiedene teilen sich die Stange."),
                LexiconPart.Recipes([.. Dyes.All.Select(Decor.HangingOf)]),
                LexiconPart.Heading("Schon in der Steinzeit"),
                LexiconPart.List(
                    "Rehböcke, Hirsche, Elche und Rentiere werfen ihr Geweih einmal im Jahr ab, und beim Ausnehmen gibt es ein ausgewachsenes. Auf ein Brett gesetzt, hängt es an der Wand.",
                    "Aus Trockengras und Beeren wird ein Strohkranz."),
                LexiconPart.Recipes(Decor.Antlers, Decor.Wreath),
            ],
            [.. Dyes.All.Select(Decor.HangingOf), Decor.Antlers, Decor.Wreath, ItemIds.Antler]);

        yield return new LexiconPage("guide:bilder", Craft, "Bilder",
            [
                LexiconPart.Text("Ein Bild hängt an jeder festen Wand. Du brauchst Leinen für die Leinwand, Bretter für den Rahmen und eine Farbe."),
                LexiconPart.Table(["Motiv|Farbe", .. Decor.Motifs.Select((m, i) => $"{m.Name}{(i < Decor.PictureCount ? "" : " (breit)")}|{string.Join(" und ", m.Dyes.Select(d => NameOf(ItemIds.DyeOf(d))))}")]),
                LexiconPart.List(
                    "Rechtsklick mit leerer Hand auf ein Bild zeigt das nächste Motiv.",
                    "Ein breites Bild geht über zwei Blöcke. Es hängt nach rechts, und wenn dort kein Platz ist, nach links.",
                    "Nimmst du die Wand dahinter weg, fällt das Bild herunter."),
                LexiconPart.Recipes([.. Enumerable.Range(0, Decor.Motifs.Length).Select(Decor.PictureOf)]),
            ],
            [.. Enumerable.Range(0, Decor.Motifs.Length).Select(Decor.PictureOf)]);
    }
}
