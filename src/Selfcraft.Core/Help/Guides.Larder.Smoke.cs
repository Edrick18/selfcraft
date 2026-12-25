using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Räuchern. Zahlen aus den Regeln (<see cref="Larder"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> SmokePages()
    {
        yield return new LexiconPage("guide:raeuchern", Fire, "Räuchern",
            [
                LexiconPart.Text("Im Rauch trocknen Fleisch, Fisch und Käse und halten danach viel länger, ganz ohne Salz."),
                .. SmokeParts(),
                LexiconPart.See("guide:vorrat", "guide:trocknen", "guide:vorraete", "guide:feuerstelle", "guide:kadaver", "guide:angeln", "guide:herden"),
            ],
            SmokeAbout);
    }

    private static ushort[] SmokeAbout => [BlockIds.SmokeRack, BlockIds.SmokePan, ItemIds.SmokedMeat, ItemIds.SmokedHam, ItemIds.SmokedPoultry, ItemIds.SmokedFish, ItemIds.SmokedCheese];

    private static LexiconPart[] SmokeParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Days(ushort id) => $"{Farming.ShelfLifeDays(id):0.#}";
        static string Times(double n) => n switch { 1.5 => "anderthalbmal", 2 => "doppelt", _ => $"{n:0.#}-mal" };
        ushort rack = BlockIds.SmokeRack, pan = BlockIds.SmokePan;
        string row(ushort raw) => Larder.JobFor(raw) is { } job ? $"{NameOf(raw)}|{NameOf(job.Smoked)}|{job.Hours:0}|{job.Hours * Larder.SpaceFactor(SmokeSpace.Open):0}|{Days(raw)}|{Days(job.Smoked)}" : "";
        var rows = new List<string> { "Aus|wird|Kammer (Std.)|im Freien (Std.)|hielt (Tage)|hält (Tage)" };
        rows.AddRange(((ushort[])[ItemIds.RawFillet, ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.Cheese, ItemIds.CuredMeat]).Select(row));
        string conifers = string.Join(", ", Trees.All.Where(t => Larder.IsConifer(t.Kind)).Select(t => t.Name));

        return
        [
            LexiconPart.Heading("Die Räucherkammer"),
            LexiconPart.List(
                $"Stell eine {NameOf(pan)} auf den Boden und häng ein {NameOf(rack)} darüber. Mehr braucht es nicht.",
                $"Das {NameOf(rack)} hält unter einer Decke, zwischen zwei Wänden oder auf seinen eigenen Beinen, auch genau über der Pfanne.",
                $"Bau ringsum Wände und ein Dach, auch aus Holz: In einem geschlossenen Raum mit höchstens {Larder.DenseCells} freien Blöcken steht der Rauch dicht. Eine geschlossene Tür zählt als Wand.",
                $"Nur mit einem Dach oder in einem größeren Raum dauert es {Times(Larder.SpaceFactor(SmokeSpace.Roofed))} so lang, unter freiem Himmel {Times(Larder.SpaceFactor(SmokeSpace.Open))} so lang.",
                $"In der Kammer räuchert eine Pfanne alle Gestelle, die nicht tiefer hängen als sie steht. Ohne Wände muss sie dicht darunter stehen, höchstens {Larder.SmokeRise} Blöcke tiefer.",
                "Bleib nicht lange in der Kammer: Im dichten Rauch geht dir die Luft aus."),
            LexiconPart.Heading("Rauch machen"),
            LexiconPart.List(
                $"Rechtsklick mit {NameOf(ItemIds.Firewood)} oder einem Stamm legt Holz in die Pfanne, mit Umschalt so viel, wie passt. Mit leerer Hand nimmst du es wieder heraus.",
                $"Zünde sie mit {NameOf(ItemIds.FireDrill)} oder Fackel an. Das Holz schwelt nur: Ein {NameOf(ItemIds.Firewood)} hält {Larder.SmolderHours(ItemIds.Firewood):0} Stunden, ein Stamm {Larder.SmolderHours(Trees.LogOf(TreeKind.Oak)):0}, eine volle Pfanne {Larder.PanHours:0}.",
                $"Auch Torf räuchert: Ein {NameOf(ItemIds.PeatPiece)} schwelt {Larder.SmolderHours(ItemIds.PeatPiece):0} Stunden, und sein Rauch ist so gut wie der von {NameOf(ItemIds.Firewood)}.",
                $"Stämme von Laubbäumen geben den besten Rauch, damit geht es um {(Larder.SmokeQuality(Trees.LogOf(TreeKind.Oak)) - 1) * 100:0} % schneller. Nadelholz ({conifers}) rußt, es braucht {(1 / Larder.SmokeQuality(Trees.LogOf(TreeKind.Pine)) - 1) * 100:0} % länger.",
                "Eine Feuerstelle ist zu heiß und macht zu wenig Rauch. Regen löscht eine Pfanne, über der kein Dach ist."),
            LexiconPart.Heading("Aufhängen und abnehmen"),
            LexiconPart.List(
                $"Rechtsklick mit Fleisch, Fisch oder Käse hängt ein Stück auf, mit Umschalt so viele, wie passen. An jeden der {Larder.Hooks} Haken passen {Larder.PerHook} Stücke, ein ganzer Fisch braucht einen für sich.",
                "Mit leerer Hand nimmst du ab, was fertig ist, und danach auch, was noch roh ist. Mit Umschalt kommt alles Fertige auf einmal.",
                "Was noch nicht fertig war, fängt beim nächsten Mal von vorn an.",
                "Schau das Gestell an: Dort steht, wie lange es noch dauert. Du siehst es auch an den Stücken, sie werden immer dunkler.",
                "Solange es raucht, verdirbt an den Haken nichts. Geht der Rauch aus, bleibt der Fortschritt stehen, und Rohes wird wieder schlecht."),
            LexiconPart.Heading("Was daraus wird"),
            LexiconPart.Text("Stunden und Tage im Spiel. Die Haltbarkeit gilt im Gepäck; kühl gelagert hält alles noch länger."),
            LexiconPart.Table([.. rows]),
            LexiconPart.List(
                $"Ein ganzer Fisch gibt so viele Stücke {NameOf(ItemIds.SmokedFish)}, wie er Filets hat.",
                $"{NameOf(ItemIds.SmokedHam)} wird aus gepökeltem Fleisch. Er hält {Days(ItemIds.SmokedHam)} Tage, länger als alles andere."),
            LexiconPart.Recipes(rack, pan),
        ];
    }
}
