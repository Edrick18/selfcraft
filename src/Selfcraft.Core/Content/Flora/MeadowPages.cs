using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Lexikonseiten der Gruppe Wiese (<see cref="Meadow"/>).</summary>
public static class MeadowPages
{
    public static IEnumerable<LexiconPage> All() => [HerbPage(), ButterPage(), ElevatorPage()];

    private static LexiconPage HerbPage()
    {
        ushort[] shown = [.. Herbs.All.Select(h => h.Id), HerbBundles.Fresh(0), HerbBundles.Dried(0), MeadowItems.KitchenHerbs, MeadowItems.WoundHerbs];
        return new LexiconPage("guide:kraeuter", Lexicon.World, "Kräuter",
        [
            LexiconPart.Heading("Wo sie wachsen"),
            LexiconPart.Table(["Kraut|Wächst", .. Herbs.All.Select(h => $"{h.Name}|{h.Where}")]),
            LexiconPart.List("Von Hand gepflückt gibt jedes sich selbst. Auf Erde und Gras lässt es sich wieder einpflanzen, dazu in Blumentopf, Schale und Kasten."),
            LexiconPart.Heading("Trocknen"),
            LexiconPart.List(
                $"{HerbBundles.PerBundle} Kräuter einer Sorte und eine Schnur geben ein Bündel. Auch Lavendel, Schafgarbe und Beifuß lassen sich binden.",
                $"Unter eine Decke, einen Balken oder Laub gehängt ist es nach {HerbBundles.DryHours:0} Spielstunden trocken, in warmer Luft früher. Das Trockengestell taugt ebenso.",
                $"Ein trockenes Bündel bleibt als Schmuck hängen oder gibt im Raster {HerbBundles.Portions} Portionen getrocknete Kräuter; die verderben nicht."),
            LexiconPart.Heading("Würzen"),
            LexiconPart.List(
                $"Ein Feld Würzkraut im Kochtopf macht Eintopf, Suppe, Brei und Rührei um {MeadowItems.SeasonBonus * 100:0} % nahrhafter. Mehr als ein Feld gehört nicht hinein.",
                "Fertig Gebratenes reibt man im Raster damit ein. Mit Butter verknetet gibt es Kräuterbutter.",
                "Würzkräuter sind Basilikum, Koriander, Majoran, Minze, Safran, Salbei, Thymian, Engelwurz, Wegwarte, Rosmarin, Borretsch und Beifuß."),
            LexiconPart.Heading("Tee und Umschläge"),
            LexiconPart.Table(["Tee|Aus|Wirkung",
                "Kamillentee|Kamille|heilt langsam, dafür am meisten", "Minztee|Minze|hilft schnell, wärmt kaum", "Hustentee|Thymian, Salbei, Huflattich, Andorn|wärmt doppelt so gut, heilt dafür langsam",
                "Heilkräutertee|Schafgarbe, Lavendel, Süßholz, Ringelblume oder Gemischtes|von allem etwas"]),
            LexiconPart.List(
                $"Je Becher {Cooking.TeaHerbsPerCup} Kräuter und ein Liter Wasser in den Kochtopf.",
                "Ringelblume, Arnika und Zistrose taugen für Umschlag und Wundsalbe wie Schafgarbe; getrocknete Wundkräuter ebenso."),
            LexiconPart.Heading("Fingerhut"),
            LexiconPart.List("Er ist giftig. Ins Essen gerät er nur, wer ihn hineinlegt: Jede Portion kostet dann Leben. Als Zierde schadet er nicht."),
            LexiconPart.Show(shown),
        ],
        shown);
    }

    private static LexiconPage ButterPage()
    {
        ushort[] shown = [BlockIds.Churn, MeadowItems.Butter, MeadowItems.SaltButter, MeadowItems.HerbButter, MeadowItems.RawPemmican, MeadowItems.Pemmican, MeadowItems.SaltPemmican];
        return new LexiconPage("guide:butter", Lexicon.Fire, "Butter und Pemmikan",
        [
            LexiconPart.Heading("Buttern"),
            LexiconPart.List(
                $"Rechtsklick mit einem Eimer Milch füllt das Butterfass, bis zu {Churning.Liters} Liter. Mit leerer Hand die rechte Taste halten: Der Stößel geht auf und ab.",
                $"Unter {Churning.LeastLiters} Litern ballt sich nichts zusammen. Ein volles Fass gibt {Churning.ButterFrom(Churning.Liters, false)} Butter.",
                $"Milch, die {Churning.CreamHours:0} Spielstunden im Fass gestanden hat, rahmt auf: Das gibt {Churning.ButterFrom(Churning.Liters, true)} Butter in der halben Zeit.",
                "Die fertige Butter liegt auf dem Deckel. Rechtsklick nimmt sie herunter, ein Greifer ebenso.",
                $"Eine Welle an einer seiner vier Seiten ({PowerNet.HandGearDemand} Kraft) hebt den Stößel über eine Kurbelscheibe."),
            LexiconPart.Recipes(BlockIds.Churn),
            LexiconPart.Heading("Butter verwenden"),
            LexiconPart.List(
                "Butter kommt aufs Brot und in den Kochtopf wie Fett. Mit Salz verknetet hält sie doppelt so lange, mit Würzkraut wird sie zu Kräuterbutter."),
            LexiconPart.Heading("Pemmikan"),
            LexiconPart.List(
                "Gebratenes, ausgelassenes Fett und Beeren stampft man im Raster zu rohem Pemmikan. Gepökeltes ergibt gesalzenen.",
                $"Nach {MeadowItems.PemmicanDryHours:0} Spielstunden am Trockengestell ist er fertig und hält sich auf langen Reisen."),
            LexiconPart.Recipes(MeadowItems.RawPemmican),
            LexiconPart.Show(shown),
        ],
        shown);
    }

    private static LexiconPage ElevatorPage()
    {
        ushort[] shown = [BlockIds.ElevatorRail, MeadowItems.ElevatorPlatform, BlockIds.ElevatorSwitch, BlockIds.ElevatorWinch];
        return new LexiconPage("guide:aufzug", Lexicon.Craft, "Aufzug",
        [
            LexiconPart.Heading("Aufbauen"),
            LexiconPart.List(
                "Ein Aufzug braucht einen Schacht von zwei mal zwei Feldern und an einer Wand eine durchgehende Schiene.",
                "Die Plattform mit Rechtsklick an die Schiene hängen. Umschalt und Rechtsklick mit leerer Hand nimmt sie wieder ab, solange sie steht.",
                "Fackeln, Schalter und Leitern im Schacht stören nicht, feste Blöcke halten sie auf. Über der Plattform bleiben zwei Blöcke für die Köpfe frei."),
            LexiconPart.Heading("Fahren"),
            LexiconPart.List(
                "Am Pfosten zieht der obere Hebel sie zum nächsten Halt hinauf, der untere hinab. Der Hebel lässt sich auch während der Fahrt umlegen.",
                $"Ein Rufschalter, höchstens {Elevators.SwitchReach} Blöcke neben der Plattform, holt sie zu sich: bündig mit dem Boden darunter. Ohne Schalter hält sie nur an den Enden der Schiene.",
                "Mitspieler, Tiere, Reittiere und liegende Dinge fahren mit. Steht jemand darunter, wartet sie über seinem Kopf."),
            LexiconPart.Heading("Antrieb"),
            LexiconPart.List(
                $"Von Hand gekurbelt schafft sie {Elevators.HandSpeed:0.0} Blöcke je Sekunde, das geht immer.",
                $"Mit einer Aufzugswinde neben oder über der Schiene sind es bis zu {Elevators.FullSpeed:0.0}. Ihre Welle hängt an Wasserrad, Windrad, Göpel oder Dampfmaschine und braucht nur während der Fahrt Kraft."),
            LexiconPart.Recipes(BlockIds.ElevatorRail),
            LexiconPart.Recipes(MeadowItems.ElevatorPlatform),
            LexiconPart.Recipes(BlockIds.ElevatorSwitch),
            LexiconPart.Recipes(BlockIds.ElevatorWinch),
            LexiconPart.Show(shown),
        ],
        shown);
    }
}
