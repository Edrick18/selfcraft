using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Gesteine und was der Untergrund verrät.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> RockPages()
    {
        static int Deep(GeoProvince kind) => TerrainGenerator.BasementDepth(kind);
        yield return new LexiconPage("guide:gestein", World, "Gestein und Untergrund",
        [
            P.Text("Das Land besteht aus fünf Arten von Großräumen, jeder ein bis zwei Kilometer weit. Jeder hat eigene Gesteine und eigene Erze. Schau zuerst, wo du stehst, und grab erst dann."),
            P.Heading("Woran du sie erkennst"),
            P.Text("Lose Steine im Gras und Geröll am Hang sind aus dem Fels gleich darunter. Felswände und Höhlen zeigen ihn offen."),
            P.Table(
                "Großraum|Steine im Gras|Was darunter liegt",
                $"Tafel|Sandstein, Kalkstein, Kreide, Schiefer bunt gemischt|dünne Schichten, unten Konglomerat; nach etwa {Deep(GeoProvince.Platform)} Blöcken Gneis und Granit",
                "Schild|Granit und Gneis|Granit und Gneis bis zum Grund, mit Linsen aus Marmor",
                $"Becken|Tonstein, Sandstein, Kreide|dicke Schichten: Ton, Kalk und Kreide, Schiefer; erst nach etwa {Deep(GeoProvince.Basin)} Blöcken Gneis und Granit",
                "Faltengürtel|Schiefer und Marmor|schräge, gefaltete Bänder; nach unten mehr Gneis, im Kern Granit",
                $"Vulkanland|Basalt|Lavaströme aus Basalt, dazwischen roter Tonstein; darunter Andesit, nach etwa {Deep(GeoProvince.Volcanic)} Blöcken Granit"),
            P.Heading("Welche Erze du dort suchst"),
            P.Table(
                "Großraum|Erze",
                "Tafel|Malachit, Zink, Blei, Limonit, etwas Braunkohle und Steinkohle, Salz",
                "Schild|Zinn, Kupferkies, Wismut, Hämatit, Gold in Quarzgängen, tief unten Chromerz",
                "Becken|Kohle aller Sorten mit Pyrit, Blei, Salz, Phosphorit, Limonit",
                "Faltengürtel|Kupfer, Zinn, Zink, Blei, Magnetit, Anthrazit, tief unten Chromerz",
                "Vulkanland|Kupfer, Wismut, Magnetit, Schwefel in den Höhlen, tief unten Chromerz"),
            P.Heading("Beim Graben"),
            P.List(
                "Tief unten liegt überall das Grundgebirge aus Gneis und Granit. Was es im Schild oben gibt, steckt anderswo in der Tiefe.",
                "Konglomerat aus runden Kieseln heißt oft: Darunter beginnt bald das Grundgebirge.",
                "Hohe Gebirge haben fast überall einen Kern aus Gneis und Granit.",
                "Tafelberge, Schluchten und Karst bestehen immer aus Schichten, auch mitten im Schild.",
                "An der Grenze greifen die Gesteine zweier Großräume ineinander. Dort findest du auf kurzem Weg beides."),
            P.Heading("Die Gesteine"),
            P.Text("Alle Gesteine brauchen eine Spitzhacke ab Kupfer. Aus jedem kannst du Quader mauern, Platten schleifen und mit dem Meißel Formen schlagen. Granit, Gneis, Andesit und Basalt sind hart, Kreide und Tonstein weich."),
            P.Show([.. Rocks.All.Where(r => r != BlockIds.Stone)]),
            P.List(
                "Kalkstein, Kreide und Marmor werden in der Mühle zu Kalk und dienen dem Hochofen als Zuschlag.",
                "Aus Schiefer spaltest du Dachplatten.",
                "Beim Abbauen zerfällt Fels in 2 bis 3 Steinbrocken. Wer dabei schleicht, bricht den Block ganz heraus.",
                "Feuerstein steckt gleich unter der Erde in Sandstein, Kalkstein, Kreide und Schiefer.",
                "Tropfsteine wachsen am dichtesten unter Kalkstein, Kreide, Marmor und Sandstein."),
            P.Heading("Schieferton, Schlackegestein und die seltenen Gesteine"),
            P.List(
                "Schieferton liegt in weiten, dünn gespaltenen Lagen zwischen Tonstein, Schiefer, Kalkstein und Sandstein. Er ist weich und lässt sich wie jeder andere Stein vermauern.",
                "Schlackegestein ist rostrote, löchrige Lava im Basalt und Andesit der Vulkanländer. Quader und Platten gibt es daraus nicht, dafür ist es zu porös.",
                "Aus Hornstein, Phyllit, Peridotit, Bauxit und Suevit mauerst du Quader und schleifst Platten. Kimberlit, roter und grüner Marmor lassen sich nur schleifen."),
            P.Show([.. MoreRocks.All]),
            P.See("guide:landschaften", "guide:travertin", "guide:quader", "guide:sand"),
        ],
        [.. Rocks.All, MoreRocks.Shale, MoreRocks.Scoria]);
    }
}
