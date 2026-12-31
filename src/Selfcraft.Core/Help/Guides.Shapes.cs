using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Treppen und Halbblöcke.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ShapesPages()
    {
        ushort stair = Shapes.Stair(0), slab = Shapes.Slab(0);
        string Named(ToolKind tool) => string.Join(", ", Shapes.Materials.Take(Shapes.FirstCount).Where(m => ShapeItems.ToolOf(m.Block) == tool && !Trees.IsPlanks(m.Block)).Select(m => ItemRegistry.Get(m.Block).Name));
        yield return new LexiconPage("guide:treppen", Craft, "Treppen und Halbblöcke",
            [
                LexiconPart.Text("Treppen und Halbblöcke gehst du hinauf, ohne zu springen. Du machst sie aus Bretterblöcken, fester Erde, Stampflehm, Trockenmauerwerk, Lehmziegeln, Ziegeln, Quadern, poliertem Stein, Bruchstein und Schindelblöcken."),
                LexiconPart.Heading("Baustoffe und Werkzeug"),
                LexiconPart.List(
                    $"Aus {ShapeItems.BlocksPerStairs} Blöcken werden {ShapeItems.StairsMade} Treppen, aus 1 Block werden {ShapeItems.SlabsPerBlock} Halbblöcke (vorläufig).",
                    "Zwei gleiche Halbblöcke werden im Herstellraster wieder ein Block. Es geht nichts verloren.",
                    "Gleich aus dem Baustoff geht es auch: 3 Bretter geben eine Treppe, 2 übereinander einen Halbblock; 7 Steine und 1 Ton 2 Treppen, 3 Steine und 1 Ton 2 Halbblöcke aus Trockenmauerwerk; 7 Ziegel und 1 Mörtel 4 Ziegeltreppen, 5 Ziegel und 1 Mörtel 4 Halbblöcke (ebenso Feuerziegel).",
                    "Nimm überall denselben Baustoff. Gemischt geht es nicht, auch nicht mit zwei Holzarten."),
                LexiconPart.Table("Baustoff|Werkzeug",
                    "alle Bretterblöcke|keines",
                    $"{Named(ToolKind.None)}|keines",
                    "Bruchstein jedes Gesteins|keines",
                    "Ton- und Kupferschindeln|Hammer",
                    "Beton in allen Farben, Asphalt|Hammer",
                    "Glas und Quarzglas (nur Halbblöcke)|Säge",
                    $"{Named(ToolKind.Hammer)}|Hammer",
                    "Quadermauern und polierter Stein|Meißel"),
                LexiconPart.Recipes([.. ShapeItems.Examples(stair), .. ShapeItems.Examples(slab)]),
                LexiconPart.Heading("Treppen setzen"),
                LexiconPart.List(
                    "Eine Treppe steigt in die Richtung an, in die du schaust.",
                    "Setzt du zwei Treppen quer aneinander, bilden sie von selbst eine Ecke, außen herum oder innen herum.",
                    "Klickst du an eine Decke oder an die obere Hälfte einer Wand, hängt die Treppe kopfüber. So baust du Gesimse und Dachränder.",
                    "Auch kopfüber bilden sie Ecken."),
                LexiconPart.Heading("Halbblöcke setzen"),
                LexiconPart.List(
                    "Auf dem Boden liegt der Halbblock unten im Block, an der Decke oben.",
                    "An einer Wand zählt, ob du ihre untere oder ihre obere Hälfte triffst.",
                    "Mit Umschalt steht er aufrecht: an der Wand, die du anklickst, oder frei auf dem Boden und unter der Decke. Dort steht er an der Blockkante, die deinem Klick am nächsten ist.",
                    "Klickst du mit Umschalt an die schmale Seite oder die Oberkante eines aufrechten Halbblocks, geht es in derselben Flucht weiter: eine dünne Mauer.",
                    "Ein zweiter Halbblock vom selben Baustoff füllt den Block. Klick dafür auf die Fläche in der Mitte des Blocks."),
                LexiconPart.Heading("Was sie aushalten"),
                LexiconPart.List(
                    "Sie verhalten sich wie ihr Baustoff: Holz brennt, Stein nicht. Abbauen geht mit demselben Werkzeug.",
                    "Fackeln, Lampen, Kabel und Leitern halten nur an einer ganzen Seite, Türen und Pflanzen nur auf einer ganzen Oberseite. Also auf dem oberen Halbblock, nicht auf dem unteren.",
                    "Eine Decke aus Treppen oder Halbblöcken hält Regen und Tageslicht ab. Auch ein Keller bleibt damit dicht.",
                    "Tiere und Monster kommen die Treppe ebenso hinauf. Eine Tür hält sie auf."),
                LexiconPart.See("guide:bauen", "guide:erdbau", "guide:meisseln", "guide:schornstein"),
            ],
            [.. Shapes.Ids.Where(i => !Shapes.IsChimney(i))]);
    }
}
