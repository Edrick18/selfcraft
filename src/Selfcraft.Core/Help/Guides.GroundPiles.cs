using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Dinge auf den Boden legen, stapeln und an die Wand lehnen.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> GroundPilesPages()
    {
        string Row(string what, ushort item) => GroundPiles.HeapOf(item) is { } heap ? $"{what}|{heap.Size}|{heap.Click}|{heap.Many}" : throw new InvalidOperationException(what);
        yield return new LexiconPage("guide:boden", Craft, "Haufen und Ablagen am Boden",
            [
                LexiconPart.Text("Fast alles, was kein Block ist, lässt sich auf den Boden oder auf einen Tisch legen. Dort liegt es, bis es jemand aufhebt; Essen verdirbt wie in einer Truhe."),
                LexiconPart.Heading("Hinlegen und aufheben"),
                LexiconPart.List(
                    "Umschalt + Rechtsklick oben auf einen festen Block legt hin, mit Strg dazu viele auf einmal.",
                    "Rechtsklick mit leerer Hand oder derselben Sorte nimmt so viel auf, wie ein Klick hinlegt, mit Strg mehr. Umschalt + Rechtsklick mit leerer Hand nimmt einen ganzen Stapel.",
                    "Mit Feuerstein, losen Steinen und Ton beginnst du auf freiem Boden ein Werkstück. Einen Haufen daraus beginnst du mit Umschalt + Strg + Rechtsklick."),
                LexiconPart.Heading("Haufen"),
                LexiconPart.Text("Was sich stapeln lässt, wächst zu einem Haufen, eine Sorte je Haufen. Man kann darauf stehen."),
                LexiconPart.Table("Was|Voller Haufen|Ein Klick|Mit Strg",
                    Row("Barren, Ziegel", ItemIds.Brick), Row("Dachziegel, Schindeln, Schieferplatten", ItemIds.RoofTile), Row("Stöcke, Bambusstangen", ItemIds.Stick), Row("Knochen, Stahlstangen, Schienenprofile", ItemIds.Bone),
                    Row("Schilf", ItemIds.ReedStalk), Row("Bogenholz, Gusseisenrohre", ItemIds.BowStave), Row("Leder, Tuch, Bleche, Glas", ItemIds.Leather), Row("Felle", ItemIds.Hide),
                    Row("Fasern, Zwirn, Draht", ItemIds.Cordage), Row("Wachs, Fett, Waben", ItemIds.Beeswax), Row("Kohle, Koks", ItemIds.Charcoal), Row("Steine, Feuerstein", ItemIds.StoneChunk),
                    Row("Erz, Ton, Mist, Zahnräder", ItemIds.ClayBall), Row("Mehl, Körner, Pulver, Späne", ItemIds.Flour), Row("Schrauben, Federn, Kettenringe", ItemIds.Feather)),
                LexiconPart.List(
                    "Ist ein Haufen voll, stapelst du darauf weiter, auch etwas anderes. Auf Mehl und Kleinteile passt nichts.",
                    "Vom Turm nimmst du immer das Oberste, egal, worauf du klickst.",
                    "Gräbst du den Boden darunter weg, rutscht alles zusammen nach unten."),
                LexiconPart.Heading("Einzelnes"),
                LexiconPart.List(
                    "Kleines liegt in dem Viertel des Blocks, auf das du zeigst, bis zu vier Dinge je Block.",
                    "Werkzeuge, Waffen, Schilde, Angeln und Paddel liegen zu zweit. Zeigst du auf die Seite eines Blocks, lehnen sie daran; ist die Wand weg, liegen sie am Boden.",
                    "Pflug, Schleppnetz und Schiffsschraube brauchen einen Block für sich.",
                    "Öllampen und stehende Lampen leuchten auch so."),
                LexiconPart.See("guide:ablagen", "guide:taschen", "guide:brenngrube"),
            ],
            []);
    }
}
