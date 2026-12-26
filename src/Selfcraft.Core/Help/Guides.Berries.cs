using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Beerensträucher, alle Zahlen aus <see cref="BerryBushes"/>.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> BerryPages()
    {
        static string D(double degrees) => BerryItems.Degrees(degrees);
        static string Months(BushStage stage) => BerryBushes.Months(stage).Mid is 0.5 ? "einen halben Monat" : BerryBushes.Months(stage).Mid is 1 ? "etwa einen Monat" : $"etwa {BerryBushes.Months(stage).Mid:0} Monate";
        static string Names(IEnumerable<BerryKind> kinds) => string.Join(" und ", kinds.Select(k => k.Name));

        var kinds = BerryBushes.Kinds;
        var usual = kinds[0];
        var currant = kinds.First(k => k.Key == "redcurrant");
        var rows = new List<string> { "Beeren|Jahresmittel (°C)|wild|Strauch|je Ernte" };
        rows.AddRange(kinds.Select(k => $"{k.Name}|{D(k.Wild.MinT)} bis {D(k.Wild.MaxT)}|{BerryItems.Woods(k)}|{k.Size switch { BushSize.Low => "niedrig", BushSize.Medium => "mittel", _ => "groß" }}|{k.Yield:0.#}"));
        var traits = new List<string> { "Eigenschaft|Wirkung" };
        traits.AddRange(BerryBushes.TraitNames.Select(t => $"{t.Name}|{t.Effect}"));

        yield return new LexiconPage("guide:beeren", Farm, "Beerensträucher",
        [
            P.Text($"{kinds.Length} Arten wachsen wild, jede in ihrem Klima. Sie blühen, tragen und ruhen im Lauf des Jahres, und du kannst sie im eigenen Garten ziehen."),
            P.Show([.. BerryItems.Berries.Where(id => BerryItems.KindOf(id) is not null)]),
            P.Heading("Pflücken"),
            P.List(
                "Sind die Beeren reif, halte die rechte Maustaste auf den Strauch. Danach ist er leer und trägt bald wieder, solange es warm genug ist.",
                $"Reife Beeren hängen {Months(BushStage.Ripe)}, dann fallen sie ab.",
                "An Blüten und Früchten siehst du, wie viel er trägt: ein karger Strauch gar nichts, ein üppiger am meisten.",
                "Bienen in der Nähe bringen mehr Beeren.",
                "Schlägst du einen Strauch ab, fallen nur seine reifen Beeren heraus. Den Strauch selbst bekommst du nie.",
                $"Durch {Names(kinds.Where(k => k.Pace < 1))} kommst du nur langsam hindurch.",
                "Hungrige Tiere, die Früchte mögen, fressen reife Beeren ab. Ein Zaun hält sie fern."),
            P.Heading("Ein Jahr am Strauch"),
            P.List(
                $"Leer ist er {Months(BushStage.Empty)}, dann blüht er {Months(BushStage.Blossom)}, und die Früchte brauchen {Months(BushStage.Ripening)}, bis sie reif sind.",
                $"Unter {D(BerryBushes.GrowFrom)} °C und über {D(BerryBushes.GrowTo)} °C steht alles still. Unter {D(BerryBushes.LoseBelow)} °C und über {D(BerryBushes.LoseAbove)} °C verliert er Blüten und Früchte.",
                $"Unter {D(usual.RestBelow)} °C geht er in die Winterruhe und treibt erst über {D(usual.WakeAbove)} °C wieder aus; Johannisbeeren ruhen schon unter {D(currant.RestBelow)} °C und treiben ab {D(currant.WakeAbove)} °C aus.",
                "Das Infofeld sagt dir, in welcher Stufe er steht und wie lange noch. Im Gewächshaus zählt die Wärme dort."),
            P.Text($"Im Winter und bis in den Frühling gibt es draußen fast nirgends frische Beeren. Koch dir vorher einen Vorrat: Marmelade hält {Cooking.ShelfLifeDays(MealKind.Jam):0} Tage, im versiegelten Steintopf {Farming.ShelfLifeDays(Cooking.CrockMeal(MealKind.Jam, seal: true)):0}. "
                + "Sie braucht Honig und mindestens zwei Felder Beeren."),
            P.Heading("Stecklinge"),
            P.List(
                $"Nimm ein Messer in die Hand und halte die rechte Maustaste {BerryBushes.CutSeconds:0} Sekunden auf einen ausgewachsenen Strauch: Das gibt einen Steckling, von jedem Strauch einmal im Jahr.",
                $"Rechtsklick auf Erde, Gras oder Acker setzt ihn ein. Er hält {BerryItems.CuttingHours / 24:0} Tage, danach ist er nur noch ein Stock.",
                "Nach zwei bis vier Monaten ist er ein junger Strauch, nach weiteren zwei bis vier trägt er wie ein großer.",
                "Gräbst du ihn vorher wieder aus, bekommst du ihn heil zurück.",
                "Manche Sträucher haben Eigenschaften. Der Steckling erbt sie: Such dir die besten aus."),
            P.Table([.. traits]),
            P.Heading("Boden und Dünger"),
            P.List(
                "Wilde Sträucher brauchen nichts von dir. Ein gepflanzter lebt vom Boden unter ihm, auf Erde und Gras genauso wie auf dem Acker.",
                $"Was zählt, ist das Mittel aus {Nutrients.Names[0]}, {Nutrients.Names[1]} und {Nutrients.Names[2]}: unter 10 ist der Strauch karg, unter 30 kümmerlich, unter 80 gesund, darüber üppig. Ein üppiger trägt das Anderthalbfache, ein kümmerlicher die Hälfte.",
                $"Jedes Mal, wenn Beeren reif werden, zehrt er an allen dreien, bei {Names(kinds.Where(k => k.Frugal))} nur halb so viel, bei alten Sträuchern von Jahr zu Jahr weniger.",
                "Von selbst erholt sich der Boden unter einem Strauch nicht. Dünger in die Hand und Rechtsklick auf den Strauch."),
            P.Heading("Welche wo wachsen"),
            P.Table([.. rows]),
            P.Text("Die Zahl der Beeren gilt für einen gesunden Strauch, im Mittel."),
            P.Heading("Wofür"),
            P.List(
                "Wo Beeren verlangt werden, geht jede: im Kochtopf und Kuchen, auf dem Brot, in der Presse, im Speiseeis, für Farbe und Kranz. Auch die Kaktusfeige zählt dazu.",
                "Moosbeeren halten doppelt so lange wie die anderen, machen aber weniger satt.",
                "Saft und Wein schmecken aus allen gleich."),
            P.Recipes(ItemIds.CupBerryJuice),
            P.See("guide:ackerbau", "guide:bienen", "guide:gewaechshaus", "guide:kochtopf", "guide:getraenke", "guide:herden", "guide:landschaften"),
        ],
        [
            BlockIds.BerryBush, BlockIds.BerryBushRipe, .. BlockRegistry.All.Where(b => BerryBushes.Is(b.Id)).Select(b => b.Id), .. BerryItems.Berries, .. BerryItems.Cuttings,
        ]);
    }
}
