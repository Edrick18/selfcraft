using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Schöpfrad, Holzrinne und Pochwerk, ein Abschnitt der Seite Maschinen. Zahlen aus den Regeln (<see cref="Draft"/>).</summary>
public static partial class Lexicon
{
    private static LexiconPart[] WorksParts()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string Row(MachineRecipe r) => $"{N(r.Input)}|{(r.OutputCount > 1 ? r.OutputCount + " × " : "")}{N(r.Output)}|{r.Seconds:0} s";
        var stamped = Mechanics.Recipes.Where(r => r.Machine == ContainerKind.StampMill).ToList();
        // Kristalle: je Sorte eine Zeile vom kleinsten bis zum größten Fund, dahinter alles andere
        var crystals = Enumerable.Range(0, Ores.Kinds).Select(kind =>
        {
            var of = stamped.Where(r => r.Output == CrystalOres.Nugget(kind) && CrystalOres.Is(r.Input)).ToList();
            int least = of.Min(r => r.OutputCount), most = of.Max(r => r.OutputCount);
            return $"{CrystalOres.Name(kind, OreGrade.Poor).Split(" (")[0]}|{(least == most ? $"{least}" : $"{least} bis {most}")} × {N(CrystalOres.Nugget(kind))}|{Draft.CrystalSeconds:0} s";
        });
        string[] rows = ["Hinein|heraus|Zeit", $"Erzklumpen, jede Sorte|so viele Brocken wie der Hammer|{Draft.StampSeconds:0} s", .. crystals,
            .. stamped.Where(r => !CrystalOres.Is(r.Input) && !OreLumps.Is(r.Input)).Select(Row)];
        int share = (int)System.Math.Round((Draft.CrystalGain - 1) * 100);

        return
        [
            LexiconPart.Heading("Schöpfrad und Holzrinne"),
            LexiconPart.Text("Das Schöpfrad hebt Wasser ohne ein Stück Eisen. Tontöpfe am Kranz tauchen unten ein und kippen oben in eine Holzrinne aus."),
            LexiconPart.List(
                "Es ist 3 × 3 groß und steht wie ein Wasserrad: Beim Setzen schaust du an der Achse entlang auf das Rad. Unter der Nabe muss Wasser sein, fließend oder still.",
                "Es gießt zu dir hin aus. Dort steht die Holzrinne: vor dem Rad, einen Block höher als die Nabe. Liegt schon eine Achse oder eine Rinne da, dreht es sich passend.",
                "Die Achse kommt von hinten oder von vorn; mehrere Räder können hintereinander an einer Achse sitzen.",
                $"Bei voller Kraft hebt es {Draft.ScoopFlow:0} Liter je Minute {Draft.ScoopLift} Blöcke hoch und braucht {Draft.ScoopDemand} Kraft. Mehrere Räder an einer Rinne zählen zusammen.",
                "Es drückt nicht wie eine Pumpe: Das Wasser läuft waagerecht weiter und fällt in eine Rinne darunter, aber es steigt nirgends.",
                $"Eine Rinne mit Wasser hält Äcker im Umkreis von {Draft.FlumeRadius} Blöcken feucht, auf gleicher Höhe oder einen Block tiefer. In jeder versickern {Draft.FlumeUse:0.#} Liter je Minute, ein Rad reicht also für {Draft.ScoopFlow / Draft.FlumeUse:0} Rinnen.",
                "Am Ende kann die Rinne auch in ein Wasserrohr laufen."),
            LexiconPart.Recipes(BlockIds.ScoopWheel, BlockIds.Flume),
            LexiconPart.Heading("Pochwerk"),
            LexiconPart.Text($"Die Nocken der Welle heben {StampMotion.Stamps} schwere Stempel an, einen nach dem anderen fallen sie in den Steintrog und zerstoßen, was darin liegt."),
            LexiconPart.List(
                "Es ist zwei Blöcke hoch, der Trog zeigt beim Setzen zu dir. Die Achse läuft quer hindurch; beide Enden gehen.",
                $"Rechtsklick legt ein Stück in den Trog, mit Strg {HandFed.Many}. Die leere Hand nimmt zuerst heraus, was fertig ist, danach den Rest. Trichter, Rutsche und Greifer füllen und leeren ihn auch.",
                $"Es braucht {Draft.StampDemand} Kraft, aber nur, solange etwas im Trog liegt. {StampMotion.Strikes}-mal je Umdrehung fällt ein Stempel.",
                "Erzklumpen zerstößt es so gut wie der Hammer, nur von allein und ohne Verschleiß.",
                $"Aus Erzkristallen holt es {share} % mehr Brocken als der Hammer, aufgerundet: Auch der Grus bleibt im Trog.",
                "Knochen und Kalkstein geben so viel wie in der Mühle. Was Mehl werden soll, gehört in die Mühle."),
            LexiconPart.Table(rows),
            LexiconPart.Recipes(BlockIds.StampMill),
        ];
    }
}
