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
                    "Umschalt + Rechtsklick oben auf einen festen Block legt hin, mit Strg dazu mehr auf einmal.",
                    "Rechtsklick nimmt so viel auf, wie ein Klick hinlegt, mit Strg mehr. Umschalt + Rechtsklick mit leerer Hand nimmt einen ganzen Stapel.",
                    "Mit Feuerstein, losen Steinen und Ton beginnst du auf freiem Boden ein Werkstück. Einen Haufen daraus beginnst du mit Umschalt + Strg + Rechtsklick."),
                LexiconPart.Heading("Haufen"),
                LexiconPart.Text("Was sich stapeln lässt, wächst zu einem Haufen, eine Sorte je Haufen. Man kann darauf stehen."),
                LexiconPart.Table("Was|Voller Haufen|Ein Klick|Mit Strg",
                    Row("Barren", ItemIds.PigIron), Row("Ziegel", ItemIds.Brick), Row("Torf", ItemIds.PeatPiece), Row("Bretter", ItemIds.Board0), $"Feuerholz|{FireRules.PileMax}|{Piles.PerClick(false)}|{Piles.PerClick(true)}",
                    Row("Dachziegel, Schindeln", ItemIds.RoofTile), Row("Schieferplatten", ItemIds.SlatePlate), Row("Stöcke", ItemIds.Stick), Row("Bambusstangen", ItemIds.BambooStakes), Row("Knochen", ItemIds.Bone),
                    Row("Schilf", ItemIds.ReedStalk), Row("Stahlstangen, Schienenprofile", ItemIds.SteelRod), Row("Fasern", ItemIds.PlantFiber), Row("Gusseisenrohre", ItemIds.CastIronPipe),
                    Row("Leder, Bleche, Glas", ItemIds.Leather), Row("Tuch, Wachsplatten", ItemIds.Linen), Row("Segel", ItemIds.Sail), Row("Große Segel", ItemIds.LargeSail), Row("Zwirn, Draht", ItemIds.Cordage),
                    Row("Bienenwachs", ItemIds.Beeswax), Row("Fett", ItemIds.Tallow), Row("Honigwaben", ItemIds.Honeycomb), Row("Kohle, Koks", ItemIds.Charcoal), Row("Steine, Feuerstein", ItemIds.StoneChunk),
                    Row("Zahnräder", ItemIds.Gear), Row("Erz, Pulver, Ton, Kleinteile", ItemIds.CopperNugget)),
                LexiconPart.List(
                    "Erz, Pulver und Kleinteile liegen lose verstreut, jedes Stück für sich.",
                    "Füllt ein Haufen den ganzen Block, stapelst du darauf weiter, auch etwas anderes.",
                    "Vom Turm nimmst du immer das Oberste, egal, worauf du klickst.",
                    "Gräbst du den Boden darunter weg, rutscht alles zusammen nach unten."),
                LexiconPart.Heading("Einzelnes"),
                LexiconPart.List(
                    "Kleines liegt in dem Viertel des Blocks, auf das du zeigst, bis zu vier Dinge je Block.",
                    "Werkzeuge, Waffen, Schilde, Angeln und Paddel liegen zu zweit. Zeigst du auf die Seite eines Blocks, lehnen sie daran; ist die Wand weg, liegen sie am Boden.",
                    "Felle, Bogenholz, Pflug, Schleppnetz und Schiffsschraube brauchen einen Block für sich.",
                    "Öllampen und stehende Lampen leuchten auch so."),
                LexiconPart.See("guide:ablagen", "guide:taschen", "guide:brenngrube"),
            ],
            []);
    }
}
