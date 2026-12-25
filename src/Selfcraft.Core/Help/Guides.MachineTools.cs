using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: „Genau arbeiten“ mit der Tabelle der Güten und eine Seite je Werkzeugmaschine. Alle Zahlen kommen aus <see cref="Machining"/> und <see cref="MachineTools"/>.</summary>
public static partial class Lexicon
{
    private const string PrecisionGuide = "guide:genau";

    private static string ToolGuide(MachineTool tool) => tool switch
    {
        MachineTool.Lathe => "guide:drehbank",
        MachineTool.CasePress => "guide:huelsenpresse",
        MachineTool.MillingMachine => "guide:fraesmaschine",
        _ => "guide:fertigungszentrum",
    };

    private static string ToolMath(double v) => v.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

    /// <summary>Alle Programme einer Maschine mit dem, was ein Stück kostet und wie lange es dauert.</summary>
    private static string[] ProgramRows(MachineTool tool) =>
    [
        "Programm|aus|gibt|Dauer|Späne",
        .. Machining.For(tool).Select(j =>
        {
            string cost = string.Join(", ", j.Parts.Select(p => MachineTools.Amount(p.Count, p.Item)).Prepend(MachineTools.Amount(j.BlankCount, j.Blank)));
            int swarf = Machining.Swarf(tool, j);
            return $"{j.Name}|{cost}|{MachineTools.Amount(j.Count, j.Output)}|{ToolMath(Machining.Seconds(tool, j))} s|{(swarf == 0 ? "keine" : swarf.ToString())}";
        }),
    ];

    private static IEnumerable<LexiconPage> MachineToolPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string W(double watts) => $"{watts:0} W";
        static string Range(MachineTool t) => string.Join(" und ", Machining.Ops.Where(o => (Machining.Info(t).Ops & o) != 0).Select(Machining.OpName));

        var grades = new List<string> { "Güte|womit|kann" };
        grades.Add($"{(int)MachiningGrade.Anvil}|{N(BlockIds.Anvil)}, {N(BlockIds.TripHammer)}, {N(BlockIds.SteamHammer)}|schmieden");
        grades.Add($"{(int)MachiningGrade.Hand}|Handarbeit an Werkbank und Waffenbank|feilen, zusammensetzen");
        grades.AddRange(Machining.Tools.GroupBy(t => t.Grade).SelectMany(g => g).Select(t => $"{(int)t.Grade}|{t.Name}|{Range(t.Tool)}"));
        var better = new List<string> { "genauer als nötig um|Dauer|vom Rohling bleibt übrig|Späne je Stück" };
        int most = Machining.All.Max(j => Machining.Tools.Where(t => Machining.Can(t.Tool, j)).Max(t => Machining.Better(t.Tool, j)));
        for (int b = 0; b <= most; b++)
            better.Add($"{(b == 0 ? "nichts" : b == 1 ? "eine Stufe" : $"{b} Stufen")}|{100 / (1 + Machining.SpeedPerGrade * b):0} %|{Machining.RestPerGrade * b} %|{(b == 0 ? "wie angegeben" : $"{b} weniger")}");
        var swarfs = MachiningItems.Swarfs.Select(s => $"{N(s.Swarf)}|{N(s.Ingot)}|"
            + (MachiningItems.MeltUnits(s.Swarf, out _) > 0 ? "Tiegel" : $"{N(BlockIds.ElectricFurnace)}{(s.Swarf is ItemIds.SwarfIron or ItemIds.SwarfSteel ? " oder gebündelt am Amboss" : "")}")).Prepend("Späne|geben wieder|wo").ToArray();
        MachineToolInfo I(MachineTool t) => Machining.Info(t);
        var drives = Machining.Tools.Select(t => $"{t.Name}|{(MachineTools.IsElectric(t.Tool) ? $"{W(MachineTools.Watts(t.Tool, true))} Strom" : $"{MachineTools.Demand(MachineTools.Block(t.Tool))} Kraft an der Welle")}|"
            + $"{(MachineTools.Wide(t.Tool) == 2 ? "breit" : "")}{(MachineTools.Wide(t.Tool) == 2 && MachineTools.High(t.Tool) == 2 ? " und " : "")}{(MachineTools.High(t.Tool) == 2 ? "hoch" : "")}").Prepend("Maschine|Antrieb|zwei Blöcke").ToArray();

        yield return new LexiconPage(PrecisionGuide, Power, "Genau arbeiten",
            [
                LexiconPart.Text("Was man bauen kann, hängt davon ab, wie genau die Maschine arbeitet. Jedes Teil verlangt eine Güte; jede Maschine, die mindestens so genau ist und die Arbeit beherrscht, macht es."),
                LexiconPart.Table([.. grades]),
                LexiconPart.Heading("Bessere Maschinen"),
                LexiconPart.Text("Eine genauere Maschine macht auch die gröbere Arbeit, schneller und mit weniger Abfall. Was vom Rohling übrig bleibt, sammelt sich in ihr: Ist ein ganzer beisammen, kostet das nächste Stück einen weniger."),
                LexiconPart.Table([.. better]),
                LexiconPart.Table(drives),
                LexiconPart.Text("Heißes nimmt keine von ihnen an. Was glühend aus dem Walzwerk kommt, muss erst abkühlen; Greifer, Band und Trichter warten von allein darauf."),
                LexiconPart.Heading("Bauteile"),
                LexiconPart.List(
                    $"{N(ItemIds.SteelRod)}: im Walzwerk {Rolling.RodsPerIngot} aus einem Stahlbarren, an der Drehbank {Machining.Job(1)!.Count}.",
                    $"{N(ItemIds.Screws)}: an der Drehbank {Machining.Job(2)!.Count} aus einer Stahlstange.",
                    $"{N(ItemIds.PrecisionPart)}: nur das {I(MachineTool.MachiningCenter).Name}. Damit geht zum Beispiel der {N(Cells.Crafter)} einfacher."),
                LexiconPart.Show(ItemIds.SteelRod, ItemIds.Screws, ItemIds.PrecisionPart),
                LexiconPart.Heading("Messing"),
                LexiconPart.Text(MachiningItems.BrassNote + $" Glühend wird der Barren im Walzwerk zu Blech, und das ist weich genug für die {I(MachineTool.CasePress).Name}."),
                LexiconPart.Show(ItemIds.BrassIngot, ItemIds.BrassSheet),
                LexiconPart.Heading("Späne"),
                LexiconPart.Text($"Beim Drehen, Fräsen und Pressen fallen Späne. Sie sammeln sich in der Maschine und kommen mit den fertigen Teilen heraus; {MachiningItems.SwarfPerIngot} geben wieder einen Barren. Holz gibt keine."),
                LexiconPart.Table(swarfs),
                LexiconPart.See([.. Machining.Tools.Select(t => ToolGuide(t.Tool)), "guide:walzwerk", "guide:tiegel"]),
            ],
            [.. MachiningItems.Ids]);

        yield return ToolPage(MachineTool.Lathe, "Sie spannt eine Stange, einen Barren oder einen Stamm ein und dreht ihn. Der Meißel fährt daran entlang und nimmt Schicht um Schicht ab.",
            [
                "Sie ist zwei Blöcke breit. Beim Setzen steht man vorn; der Spindelstock mit der Welle ist links.",
                "Die Welle passt links oder hinten an den Spindelstock.",
                $"Bei der Arbeit braucht sie {MachineTools.LatheDemand} Kraft, eine Dampfmaschine gibt {Mechanics.SteamEnginePower}. Mit weniger dreht sie langsamer, leer läuft sie ohne Bedarf mit.",
            ],
            [
                "Rechtsklick mit dem Rohling spannt ein, was ein Stück braucht; mit Umschalt den ganzen Stapel. Ist sie leer, stellt sie sich gleich auf ein Programm dafür ein.",
                "Rechtsklick mit leerer Hand links am Spindelstock öffnet das Fenster mit den Programmen, mit Umschalt kommt gleich das nächste. Die Tafel zeigt das Teil.",
                "Rechtsklick mit leerer Hand rechts nimmt heraus: erst Fertiges, dann Späne, dann den Rohling.",
            ]);
        yield return ToolPage(MachineTool.CasePress, "Ein Stempel drückt Blech in eine Matrize, mit jedem Hub tiefer, bis ein Becher oder eine Hülse daraus geworden ist.",
            [
                "Sie ist zwei Blöcke hoch. Die Welle geht unten quer hindurch, links und rechts passt eine Achse; liegt dort schon eine, dreht sich die Presse zu ihr.",
                $"Bei der Arbeit braucht sie {MachineTools.PressDemand} Kraft, eine Dampfmaschine gibt {Mechanics.SteamEnginePower}.",
            ],
            [
                "Rechtsklick mit Blech oder Zutat legt sie ein, mit Umschalt den ganzen Stapel.",
                "Rechtsklick mit leerer Hand oben am Kopf öffnet das Fenster mit den Programmen, mit Umschalt kommt gleich das nächste.",
                "Rechtsklick mit leerer Hand unten nimmt heraus: erst Fertiges, dann Späne, dann was eingelegt ist.",
            ]);
        yield return ToolPage(MachineTool.MillingMachine, "Ein drehender Fräser fährt über den Block im Schraubstock und gibt ihm Kanten, Nuten und Zähne.",
            [
                "Sie ist zwei Blöcke hoch. Ein Kabel an einem der beiden Teile genügt.",
                $"Bei der Arbeit zieht sie {W(MachineTools.MillWatts)}, sonst nichts. Mit weniger Strom wird sie langsamer. Die Lampe auf der Säule brennt, solange sie arbeitet.",
            ],
            ["Rechtsklick öffnet ihr Fenster: oben ein Reiter je Rohling, darunter alles, was daraus wird, dann Rohling, Zutaten, Fertiges und Späne.", "Aufgeschlagen ist, was eingelegt ist oder was du in der Hand hältst. Blasse Rohlinge hast du nicht dabei.", "Ein anderes Programm gibt zurück, was es nicht brauchen kann."]);
        yield return ToolPage(MachineTool.MachiningCenter, $"Es dreht und fräst in einem geschlossenen Gehäuse, ganz von allein. Nichts arbeitet genauer: Nur hier entsteht das {N(ItemIds.PrecisionPart)}.",
            [
                "Es ist zwei Blöcke breit und zwei hoch. Ein Kabel an einem der vier Teile genügt.",
                $"Bei der Arbeit zieht es {W(MachineTools.CenterWatts)}, für Lampe und Steuerung {W(MachineTools.CenterIdleWatts)}.",
            ],
            ["Rechtsklick öffnet sein Fenster mit allen Programmen. Der Schirm am Gehäuse zeigt das Teil.", "Es kann alles, was Drehbank und Fräsmaschine können, schneller und mit weniger Abfall."]);

        LexiconPage ToolPage(MachineTool tool, string what, string[] build, string[] use)
        {
            ushort block = MachineTools.Block(tool);
            return new LexiconPage(ToolGuide(tool), Power, I(tool).Name,
                [
                    LexiconPart.Text($"{what} Güte {(int)I(tool).Grade}."),
                    LexiconPart.Recipes(block),
                    LexiconPart.Heading("Aufstellen"),
                    LexiconPart.List(build),
                    LexiconPart.Heading("Bedienen"),
                    LexiconPart.List(use),
                    LexiconPart.Heading("Programme"),
                    LexiconPart.Table(ProgramRows(tool)),
                    LexiconPart.Heading("Von allein"),
                    LexiconPart.List(
                        "Greifer, Band, Rutsche, Trichter und Lagerzugang legen ein, was das gewählte Programm braucht, von jeder Seite.",
                        $"{(MachineTools.Wide(tool) == 2 ? "Rechts" : "Hinten")} kommen Fertiges und Späne heraus: auf Band oder Rutsche, in Trichter, Truhe oder Lagerzugang. Steht dort nichts davon, bleibt beides in der Maschine, bis nichts mehr hineinpasst."),
                    LexiconPart.See([PrecisionGuide, .. Machining.Tools.Where(t => t.Tool != tool).Select(t => ToolGuide(t.Tool)), MachineTools.IsElectric(tool) ? "guide:stromgeraete" : "guide:raeder", "guide:foerdern"]),
                ],
                [block]);
        }
    }
}
