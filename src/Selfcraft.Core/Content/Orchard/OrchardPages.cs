using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>Die Lexikonseite zum Obstgarten.</summary>
public static class OrchardPages
{
    public static LexiconPage Trees() =>
        new("guide:obstbaeume", Lexicon.Farm, "Obstbäume",
        [
            LexiconPart.Text("Obstbäume wachsen wild und selten in lichtem Wald, jede Sorte nur in ihrem Klima. Sie sind klein: höchstens sechs Blöcke hoch, "
                + "das Laub kann man durchschreiten."),
            LexiconPart.Heading("Das Jahr"),
            LexiconPart.List(
                "Laubwerfende halten im Winter Ruhe. Im Frühjahr blühen sie nur, wenn sie genug Kälte bekamen; danach wachsen Früchte und reifen. "
                    + "Zu warm gepflanzt, tragen sie nie.",
                "Immergrüne blühen einmal im Jahr zu ihrer Zeit. In Kälte werden sie kahl, unter ihrer Frostgrenze erfrieren die Äste.",
                "Reife Früchte holt man mit Rechtsklick aus dem Laub. Lässt man sie hängen, fallen sie irgendwann ab.",
                "Beim Ansehen sagt der Baum, wie weit er ist. Im Gewächshaus ist es wärmer."),
            LexiconPart.Heading("Stecklinge und Veredeln"),
            LexiconPart.List(
                "Ein Ast, mit dem Beil abgeschlagen, gibt einen Steckling, ein erfrorener nur Feuerholz; den Stamm zu fällen wirft den ganzen Baum um.",
                "In Erde, Sand oder Kies gesetzt, schlägt der Steckling in etwa fünf warmen Tagen Wurzeln, aber nur vier von zehn. Zu nah an einem anderen Obstbaum geht es nicht.",
                "Auf einen Ast oder Stamm gepfropft, wächst er sechsmal von zehn an und trägt seine eigene Sorte. So hat ein Baum mehrere Sorten.",
                "Laubwerfende und immergrüne Bäume lassen sich nicht mischen.",
                "Junge Bäume wachsen alle vier bis sechs warme Tage um einen Ast; unter zwölf Grad am Mittag und in der Winterruhe wächst nichts."),
            LexiconPart.Heading("Die Sorten"),
            LexiconPart.Table(["Baum|Jahresmittel|erfriert unter",
                .. FruitTrees.All.Select(v => $"{v.Tree}|{v.MinTemperature:0} bis {v.MaxTemperature:0} °C|{v.DieBelow:0} °C")]),
            LexiconPart.Text("Die Obstpresse macht aus sechzehn Früchten fünf Liter Saft, aus Oliven fünf Liter Olivenöl für die Öllampe; im Fass wird Saft zu Wein."),
            LexiconPart.Show([.. FruitTrees.All.Select(v => OrchardItems.Fruit(v.Kind))]),
            LexiconPart.See("guide:getraenke", "guide:kochtopf", "guide:ackerbau"),
        ],
        [.. FruitTrees.All.Select(v => OrchardItems.Fruit(v.Kind)), .. FruitTrees.All.Select(v => OrchardItems.Cutting(v.Kind))]);
}
