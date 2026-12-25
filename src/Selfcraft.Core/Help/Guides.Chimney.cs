using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Schornstein (<see cref="Flues"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ChimneyPages()
    {
        ushort chimney = Shapes.Chimney(Shapes.ChimneyMaterials[0]);
        yield return new LexiconPage("guide:schornstein", Fire, "Schornstein",
            [
                LexiconPart.Text("Ein Schornstein führt den Rauch eines Feuers aus dem Haus. Die Wärme bleibt dabei im Raum."),
                LexiconPart.Heading("Drei Bauarten"),
                LexiconPart.List(
                    $"Schornsteinblöcke: Aus {ShapeItems.BlocksPerChimneys} Blöcken fester Erde, Mauerwerk oder Stein werden {ShapeItems.ChimneysMade} Schornsteinblöcke. Setz sie übereinander.",
                    "Gemeißelt: Meißle ein Loch von unten nach oben durch einen Block. Seine vier Seiten müssen zu bleiben.",
                    $"Gemauert: Lass eine Säule frei und zieh ringsum Wände hoch, mindestens {Flues.ShaftHeight} Blöcke. Aufrechte Halbblöcke reichen als Wand.",
                    "Alle drei passen aufeinander, in jeder Reihenfolge."),
                LexiconPart.Heading("Herstellung"),
                LexiconPart.Recipes([.. ShapeItems.Examples(chimney)]),
                LexiconPart.List(
                    "Leg die Blöcke in zwei Säulen, die Mitte bleibt frei. Aus verdichteter Erde geht es am ersten Tag und ohne Werkzeug. Für Ziegel und Schlackenstein brauchst du einen Hammer, für Quader und polierten Stein einen Meißel.",
                    "Aus einem Schornsteinblock wird im Herstellraster wieder ein Block. Aus Holz gibt es keinen."),
                LexiconPart.Heading("Damit er zieht"),
                LexiconPart.List(
                    "Er gehört über das Feuer: in die Decke darüber oder gleich auf Ofen, Herd oder Esse.",
                    "Er geht gerade nach oben. Ein Knick unterbricht ihn.",
                    "Er muss bis ins Freie reichen. Über der Mündung darf kein Dach und kein Block sein.",
                    "Zieht er, steigt der Rauch oben sichtbar heraus."),
                LexiconPart.Heading("Der Raum bleibt dicht"),
                LexiconPart.List(
                    "Ein Schornstein, der zieht, ist für den Raum wie eine Decke. Die Wärme bleibt drin, ein Keller bleibt ein Keller.",
                    "Ein bloßes Loch im Dach ist kein Schornstein. Dort geht auch die Wärme hinaus."),
                LexiconPart.Heading("Am Haus"),
                LexiconPart.List(
                    "Auf dem obersten Schornsteinblock sitzt von selbst ein Kranz.",
                    "Fackeln, Lampen und Leitern halten an seinen Seiten."),
                LexiconPart.See("guide:erdbau", "guide:rauch", "guide:raumwaerme", "guide:feuerstelle", "guide:kochherde", "guide:treppen", "guide:meisseln"),
            ],
            [.. Shapes.ChimneyMaterials.Select(Shapes.Chimney)]);
    }
}
