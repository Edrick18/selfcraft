using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Bogenbau und Armbrustbau. Wege, Mengen und Zahlen kommen aus den Bauplänen und Regeln (<see cref="Bowyer"/>, <see cref="WeaponBench"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> BowyerPages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Signed(double share) => share == 0 ? "–" : $"{(share > 0 ? "+" : "−")}{System.Math.Abs(share) * 100:0} %";
        static string Tools(BenchPlan plan) => string.Join(", ", plan.Steps.Select(s => s.Tool).Distinct().Select(WeaponBenchTool));
        static string Way(ushort item)
        {
            var plan = WeaponBench.For(item)!;
            return $"{NameOf(item)}|{string.Join(", ", plan.Parts.Select(p => (p.Count > 1 ? p.Count + " × " : "") + Recipes.IngredientName(p.Item).Replace(" (beliebig)", "")))}|{Tools(plan)}|{plan.Seconds:0}";
        }
        var bows = Hunting.Launchers.Where(l => Bowyer.IsStrung(l.Item) && !l.Crossbow && l.Item != ItemIds.SimpleBow).Select(l => l.Item).ToList();
        var crossbows = Hunting.Launchers.Where(l => Bowyer.IsStrung(l.Item) && l.Crossbow).Select(l => l.Item).ToList();
        bool Early(ushort item) => WeaponBench.For(item)!.OnHorse;

        // Holzarten, die man an ihrem Stamm erkennt, die stärksten zuerst
        var woods = Enum.GetValues<TreeKind>().Where(k => GunWood.OfLog(Trees.LogOf(k)) == (int)k + 1).OrderByDescending(k => Bowyer.Trait(k).Power).ThenByDescending(k => Bowyer.Trait(k).Endurance);
        var woodRows = new List<string> { "Holz|Kraft|Haltbarkeit|taugt für" };
        woodRows.AddRange(woods.Select(k => (Kind: k, Is: Bowyer.Trait(k))).Select(w => $"{Trees.Name(w.Kind)}|{Signed(w.Is.Power)}|{Signed(w.Is.Endurance)}|"
            + (w.Is.Power >= 0.08 ? "starke Schüsse" : w.Is.Endurance >= 0.08 ? "lange Dienste" : w.Is.Power <= -0.08 ? "höchstens den Anfang" : "alles")));

        var dryRows = new List<string> { "Vorher|Danach|Spielstunden" };
        dryRows.AddRange(Bowyer.DryJobs.Select(j => $"{NameOf(j.Raw)}|{NameOf(j.Dried)}|{j.Hours:0}"));

        yield return new LexiconPage("guide:bogenbau", Craft, "Bogenbau",
        [
            P.Text("Ein Bogen beginnt mit einem Stamm. Den einfachen Bogen baust du in ein paar Minuten ohne jede Werkbank. Alle besseren brauchen einen trockenen Stab, eine Sehne und einen festen Platz zum Arbeiten."),
            P.Heading("Der einfache Bogen"),
            P.List(
                $"Spalte zwei Stämme mit dem Beil zu {NameOf(ItemIds.BowStave)}.",
                $"Nimm das {NameOf(ItemIds.BowStave)} in die Hand, klick mit rechts oben auf festen Boden und wähle „{NameOf(ItemIds.ShapedStave)}“.",
                "Nimm ein Messer in die Hand und schnitze mit der linken Taste weg, was dunkel ist. F öffnet wie beim Klopfen die Wahl zwischen „Von Hand“ und „Von selbst“.",
                "Wer in den hellen Stab schneidet, zerbricht ihn.",
                $"Drehe aus zwei {NameOf(ItemIds.Cordage)} eine Sehne und lege sie im Raster rechts neben den Stab. Trocknen muss er dafür nicht."),
            P.Recipes(ItemIds.BowStave, ItemIds.FlaxString, ItemIds.SimpleBow),
            P.Heading("Stäbe trocknen"),
            P.Text($"Für alle anderen Bögen hängst du den geschnitzten Stab an ein {NameOf(BlockIds.DryRack)}. Bei gutem Wetter dauert es so lange:"),
            P.Table([.. dryRows]),
            P.Heading("Schnitzbock und Waffenbank"),
            P.List(
                $"Der {NameOf(BlockIds.CarvingHorse)} ist die Bank der Steinzeit. An ihm entstehen {string.Join(", ", bows.Where(Early).Select(NameOf))}.",
                $"Für alles Spätere brauchst du die {NameOf(BlockIds.WeaponBench)}. Sie kann auch, was der Schnitzbock kann.",
                "Rechtsklick wählt den Bauplan, weitere Rechtsklicks legen die Teile auf. Dann nimmst du das Werkzeug in die Hand und hältst die linke Taste.",
                "Mit leerer Hand nimmst du das letzte Teil zurück, mit Umschalt alles."),
            P.Recipes(BlockIds.CarvingHorse),
            P.Heading("Die Bögen"),
            P.Table(["Bogen|Teile|Werkzeug|Arbeit (s)", .. bows.Select(Way)]),
            P.Heading("Leim, Horn und Kompositarme"),
            P.List(
                $"{NameOf(ItemIds.HideGlue)}: {NameOf(ItemIds.Hide)} und einen Eimer Wasser in den Kochtopf, je Fell ein Liter. Ein Fell gibt {Bowyer.GluePerHide}.",
                $"{NameOf(ItemIds.HornPlates)} gibt es von Auerochse, Ziegenbock und Widder. Aus einem Geweih schneidest du mit dem Messer {Bowyer.PlatesPerAntler}.",
                $"{NameOf(ItemIds.CuredLimbs)} klebst du auf der Waffenbank aus Holz, Horn und Sehnen und lässt sie dann am Trockengestell ruhen. {NameOf(ItemIds.CompositeBow)}, {NameOf(ItemIds.RiderBow)} und {NameOf(ItemIds.CompoundBow)} beginnen damit.",
                $"Die {NameOf(ItemIds.BowCam)} schmiedest du am Amboss aus Stahl."),
            P.Table("Teile|Zutaten|Werkzeug|Arbeit (s)", Way(ItemIds.GluedLimbs)),
            P.Heading("Welches Holz"),
            P.Text("Bogen und Armbrust behalten die Holzart ihres Stabs. Du siehst sie am Namen, am Bild und in der Hand. Biegsames Holz schießt stärker, hartes hält länger, weiches taugt kaum."),
            P.Table([.. woodRows]),
            P.List(
                $"Beim {NameOf(ItemIds.LongBow)} wirkt die Kraft des Holzes um {(Bowyer.WoodShare(BowKind.Long) - 1) * 100:0} % stärker, beim {NameOf(ItemIds.CompoundBow)} nur halb so stark. Mehr als {Bowyer.MostTrait * 100:0} % macht das Holz nie aus.",
                "Der Langstab braucht zwei Stück Bogenholz aus derselben Holzart."),
            P.Heading("Welche Sehne"),
            P.Table("Sehne|aus|bei trockenem Wetter|im Regen",
                $"{NameOf(ItemIds.FlaxString)}|2 {NameOf(ItemIds.Cordage)}|normal|normal",
                $"{NameOf(ItemIds.SinewString)}|2 {NameOf(ItemIds.RawSinew)}|{(Bowyer.SinewSpeed - 1) * 100:0} % schneller|{(1 - Bowyer.SinewWetSpeed) * 100:0} % langsamer"),
            P.Text($"{NameOf(ItemIds.RawSinew)} bekommst du, wenn du großes Wild und Vieh mit dem Messer ausnimmst. Nass wird die Sehne nur unter freiem Himmel."),
            P.Heading("Neu bespannen"),
            P.Text("Ein abgenutzter Bogen wird mit einer frischen Sehne wieder ganz. Nimm ihn in die Hand, klick auf die Bank und wähle ihn zum Ausbessern. Holzart und Ladung bleiben."),
            P.See("guide:jagd", "guide:armbrustbau", "guide:klopfen", "guide:trocknen", "guide:kadaver", "guide:amboss"),
        ],
        [
            ItemIds.BowStave, ItemIds.ShapedStave, ItemIds.SeasonedStave, ItemIds.GreenFlatStave, ItemIds.FlatStave, ItemIds.GreenLongStave, ItemIds.LongStave, ItemIds.FlaxString, ItemIds.SinewString,
            ItemIds.RawSinew, ItemIds.HideGlue, ItemIds.HornPlates, ItemIds.GluedLimbs, ItemIds.CuredLimbs, ItemIds.BowCam, BlockIds.CarvingHorse,
        ]);

        yield return new LexiconPage("guide:armbrustbau", Craft, "Armbrust bauen",
        [
            P.Text($"Eine Armbrust setzt du auf der {NameOf(BlockIds.WeaponBench)} zusammen. Wie das geht und wie du Stäbe trocknest, steht unter Bogenbau."),
            P.Heading("Die Teile"),
            P.List(
                $"{NameOf(ItemIds.CrossbowTiller)}: auf der Waffenbank aus einem Stamm geschnitzt. Sie behält ihre Holzart.",
                $"Bogen: ein {NameOf(ItemIds.SeasonedStave)} aus Holz, sonst ein {NameOf(ItemIds.IronProd)} oder {NameOf(ItemIds.SteelProd)} vom Amboss.",
                $"Nuss: Sie hält die Sehne, bis du abdrückst. {NameOf(ItemIds.BoneNut)} schnitzt du mit dem Messer, {NameOf(ItemIds.BronzeNut)} schmiedest du aus Bronze.",
                "Abzug, Winde und Ladehebel entstehen beim Zusammenbau aus Blech und Zahnrädern."),
            P.Table("Teil|Zutaten|Werkzeug|Arbeit (s)", Way(ItemIds.CrossbowTiller)),
            P.Recipes(ItemIds.BoneNut, ItemIds.IronProd, ItemIds.SteelProd, ItemIds.BronzeNut),
            P.Heading("Zusammenbauen"),
            P.Table(["Armbrust|Teile|Werkzeug|Arbeit (s)", .. crossbows.Select(Way)]),
            P.List(
                "Hat die Armbrust einen hölzernen Bogen, zählt die Holzart seines Stabs, sonst die der Säule.",
                "Ein Bogen aus Eisen oder Stahl schießt mit jedem Holz gleich stark. Dort ändert das Holz nur, wie lange die Waffe hält.",
                "Auch eine Armbrust wird mit einer frischen Sehne wieder ganz. Ein eingelegter Bolzen bleibt dabei liegen."),
            P.Heading("Harpune und Betäubungsgewehr"),
            P.Text("Beide baust du ebenfalls auf der Waffenbank, aus Rohr, Blech und elektrischen Teilen. Sie haben einen Akku statt einer Sehne und nutzen sich nicht ab."),
            P.Table("Gerät|Teile|Werkzeug|Arbeit (s)", Way(ItemIds.AirHarpoon), Way(ItemIds.DartRifle)),
            P.See("guide:bogenbau", "guide:jagd", "guide:amboss", "guide:raeder"),
        ],
        [ItemIds.CrossbowTiller, ItemIds.IronProd, ItemIds.SteelProd, ItemIds.BoneNut, ItemIds.BronzeNut]);
    }

    private static string WeaponBenchTool(BenchTool tool) => tool switch
    {
        BenchTool.Knife => "Messer",
        BenchTool.Hammer => "Hammer",
        BenchTool.Drill => ItemRegistry.Get(ItemIds.SpoonBit).Name,
        _ => ItemRegistry.Get(ItemIds.GunFile).Name,
    };
}
