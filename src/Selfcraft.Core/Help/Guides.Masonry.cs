using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Baustoffe und Farben.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MasonryPages()
    {
        ushort[] ashlar = [.. Enumerable.Range(0, Masonry.Rocks.Length).Select(Masonry.Ashlar)], polished = [.. Enumerable.Range(0, Masonry.Rocks.Length).Select(Masonry.Polished)];
        ushort[] plaster = [.. Dyes.All.Select(Masonry.Plaster)];
        yield return new LexiconPage("guide:quader", Craft, "Quader, polierter Stein und Kalkputz",
            [
                LexiconPart.Text("Gestein behält beim Abbauen seine Art: Aus Granit werden Quader aus Granit. Du brauchst dafür eine Spitzhacke und einen Meißel, also Metall."),
                LexiconPart.Heading("Quadermauer"),
                LexiconPart.List(
                    $"Zwei polierte Halbblöcke eines Gesteins und ein Mörtel geben mit Hammer und Meißel {MasonryItems.PerRocks} Quadermauern.",
                    $"Graue Quader gibt es auch aus Steinbrocken: {MasonryItems.ChunksPerAshlar} und ein Mörtel geben einen Block.",
                    "Die Steine liegen in jeder Mauer anders. Fugen laufen über die Blöcke hinweg."),
                LexiconPart.Recipes(ashlar[0], ashlar[2]),
                LexiconPart.Show(ashlar),
                LexiconPart.Heading("Polierter Stein"),
                LexiconPart.Text("Ein Block eines Gesteins gibt mit Hammer und Meißel einen polierten Block. Er zeigt die Zeichnung des Gesteins: Adern, Körner, Bänder. Geteilt wird er mit dem Meißel zu zwei Halbblöcken."),
                LexiconPart.Recipes(polished[0]),
                LexiconPart.Show(polished),
                LexiconPart.Heading("Kalkputz"),
                LexiconPart.List(
                    "Weißer Kalkputz entsteht aus Branntkalk und Sand, oder aus Mörtel und Sand.",
                    "Farbig wird er im Herstellraster: vier weiße und eine Farbe. Oder du streichst die fertige Wand (siehe Fachwerk und Streichen)."),
                LexiconPart.Recipes(plaster[0], plaster[1]),
                LexiconPart.Show(plaster),
                LexiconPart.Text("Quader, Platten und Putz lassen sich mit dem Meißel weiter bearbeiten. Sie halten einen Raum dicht wie jede volle Wand. Die Mengen sind vorläufig."),
                LexiconPart.See("guide:fachwerk", "guide:farben", "guide:meisseln", "guide:bauen"),
            ],
            [.. ashlar, .. polished, .. plaster]);

        ushort[] timber = [Masonry.Timber(null), .. Dyes.All.Select(d => Masonry.Timber(d))];
        yield return new LexiconPage("guide:fachwerk", Craft, "Fachwerk und Streichen",
            [
                LexiconPart.Text("Fachwerk ist eine Wand aus Balken, dazwischen Lehm oder Kalkputz. Mit Lehm baust du es schon in der Steinzeit: Du brauchst nur Stämme, Stöcke, Lehmputz und ein Beil."),
                LexiconPart.Recipes(timber[0], timber[1]),
                LexiconPart.Heading("Muster"),
                LexiconPart.List(
                    "Jeder Block hat ein Muster: Rahmen, Strebe nach links, Strebe nach rechts, Andreaskreuz oder Riegel.",
                    "Rechtsklick mit leerer Hand oder mit dem Hammer schaltet zum nächsten Muster.",
                    "Ein neuer Block nimmt das Muster des Fachwerks an, gegen das du ihn setzt.",
                    "Steht Fachwerk neben Fachwerk, teilen sich beide einen Balken."),
                LexiconPart.Heading("Streichen"),
                LexiconPart.List(
                    "Farbe in die Hand nehmen und rechts auf Kalkputz oder Fachwerk klicken: Der Putz hat dann diese Farbe. Weiße Farbe macht ihn wieder weiß.",
                    "Auch Lehm im Fachwerk lässt sich streichen.",
                    $"Ein Schälchen reicht für {Masonry.BlocksPerPaint} Blöcke (vorläufig). Leer ist es mit dem letzten Strich."),
                LexiconPart.Show(timber),
                LexiconPart.Text("Fachwerk hält einen Raum dicht und lässt kein Licht durch. Es ist Holz und kann Feuer fangen, Quader und Kalkputz nicht."),
                LexiconPart.See("guide:quader", "guide:farben", "guide:bauen"),
            ],
            [.. Enumerable.Range(0, (1 + Dyes.Count) * Masonry.Patterns).Select(i => (ushort)(Masonry.Timber0 + i))]);

        yield return new LexiconPage("guide:farben", Craft, "Farben und gefärbtes Leinen",
            [
                LexiconPart.Text("Farbe rührst du aus Pflanzen, Ton, Kohle, Asche oder Kalk an. Sie steht in kleinen Schälchen aus Ton und wird nie schlecht. Die ersten Farben gibt es schon in der Steinzeit."),
                LexiconPart.Heading("Farbe anrühren"),
                LexiconPart.Text($"Im Herstellraster zwei gleiche Farbstoffe und einen Klumpen Ton für die Schälchen: Das gibt {DyeItems.PerPigment} Schälchen."),
                LexiconPart.Table(
                [
                    "Farbe|Farbstoff",
                    .. Dyes.All.Select(d => (Dye: d, From: DyeItems.PigmentsOf(d))).Where(p => p.From.Count > 0)
                        .Select(p => $"{Dyes.Noun(p.Dye)}|{string.Join(" oder ", p.From.Select(id => ItemRegistry.Get(id).Name))}"),
                ]),
                LexiconPart.List(
                    "Mohn, Kornblume, Margerite und Hahnenfuß pflückst du auf der Wiese, mit der Hand oder dem Messer. Auf Erde und Gras kannst du sie wieder einpflanzen, etwa vor dem Haus.",
                    "Lavendel und Schafgarbe geben dabei ihr Heilkraut. Auch das färbt."),
                LexiconPart.Show(DyeItems.Poppy, DyeItems.Cornflower, DyeItems.Daisy, DyeItems.Buttercup, ItemIds.HerbYarrow, ItemIds.HerbLavender),
                LexiconPart.Heading("Farben mischen"),
                LexiconPart.Text("Zwei Farben zusammen im Raster geben zwei Schälchen einer dritten."),
                LexiconPart.Table(["Farbe|gemischt aus", .. DyeItems.MixList.Select(m => $"{Dyes.Noun(m.Dye)}|{Dyes.Noun(m.A)} und {Dyes.Noun(m.B)}")]),
                LexiconPart.Heading("Leinen färben"),
                LexiconPart.List(
                    $"Zuerst beizen: Leinen in ein Fass mit schwacher Gerbbrühe legen, {DyeItems.LitersPerLinen} Liter je Stück. Nach {DyeItems.Hours:0} Spielstunden ist es gebeizt, und die Farbe hält darauf. Wie du die Brühe ansetzt, steht unter „Leder gerben“.",
                    $"Inzwischen das Färbebad: in ein zweites Fass Wasser gießen und Farbe ins Feld „Zutat“ legen, {(DyeItems.LitersPerDye == 1 ? "eine je Liter" : $"eine für je {DyeItems.LitersPerDye} Liter")}. Sie muss für alles Wasser reichen. Es zieht {DyeItems.Hours:0} Spielstunden.",
                    $"Das gebeizte Leinen ins Färbebad legen, wieder {DyeItems.LitersPerLinen} Liter je Stück. Nach {DyeItems.Hours:0} Spielstunden ist es bunt.",
                    "Braun geht ohne Farbe und ohne Beize: Leinen in starke Gerbbrühe legen, gleich viel und gleich lang.",
                    "Was vom Färbebad übrig bleibt, schöpfst du mit dem leeren Holzeimer heraus. Zwei Färbebäder lassen sich nicht mischen: Misch die Farben vorher."),
                LexiconPart.Show([ItemIds.MordantLinen, .. Dyes.All.Select(ItemIds.LinenOf)]),
                LexiconPart.See("guide:fachwerk", "guide:quader", "guide:gerben"),
            ],
            [.. DyeItems.Ids, ItemIds.MordantLinen, DyeItems.Poppy, DyeItems.Cornflower, DyeItems.Daisy, DyeItems.Buttercup]);
    }
}
