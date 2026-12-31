using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Zugtiere, also zähmen, anhalftern, führen und wer wie stark zieht. Zahlen aus den Regeln (<see cref="Draft"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> DraftPages()
    {
        // Göpel und Maschinen haben eigene Seiten unter „Kraft und Maschinen“ (Guides.Draft.Gin.cs, Guides.Power.cs)
        yield return new LexiconPage("guide:zugtiere", Farm, "Zugtiere",
            [.. HalterParts(), .. PlowParts(), LexiconPart.See("guide:herden", "guide:ackerbau", "guide:feldmaschinen", "guide:goepel", "guide:raeder", "guide:amboss")], [ItemIds.Halter, ItemIds.Plow]); // PlowParts: Guides.Draft.Plow.cs
    }

    private static LexiconPart[] HalterParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        var kinds = Livestock.All.Select(d => d.Kind).ToArray();
        // je Tier eine Zeile, das stärkste zuerst; gleich starke Geschlechter teilen sich eine
        var rows = kinds.Select(k => (Kind: k, Male: Draft.Strength(k, Livestock.Male), Female: Draft.Strength(k, Livestock.Female))).Where(x => x.Male > 0 || x.Female > 0)
            .SelectMany(x => x.Male == x.Female
                ? new[] { (Name: $"{Livestock.Name(x.Kind, Livestock.Female)} und {Livestock.Name(x.Kind, Livestock.Male)}", Pull: x.Male) }
                : [(Livestock.Name(x.Kind, Livestock.Male), x.Male), (Livestock.Name(x.Kind, Livestock.Female), x.Female)])
            .Where(x => x.Pull > 0).OrderByDescending(x => x.Pull).Select(x => $"{x.Name}|{x.Pull}");
        string halter = NameOf(ItemIds.Halter);

        return
        [
            LexiconPart.Text("Ein zahmes Tier arbeitet für dich: Es folgt dir am Seil und zieht. Am stärksten ist das Rind."),
            LexiconPart.Heading("Auerochsen finden"),
            LexiconPart.List(
                "Kleine Herden grasen auf Wiesen und in der Savanne, mit einem Stier, ein paar Kühen und Kälbern. In der Heide triffst du sie nur einzeln.",
                "Den Stier erkennst du am schwarzbraunen Fell mit dem hellen Strich auf dem Rücken. Kühe sind rotbraun, Kälber hell und ohne Hörner.",
                "Ein Stier wehrt sich fast immer, wenn du ihn triffst, eine Kuh manchmal. Er nimmt dich auf die Hörner."),
            LexiconPart.Heading("Zahm machen"),
            LexiconPart.List(
                "Zäun das Tier ein und füttere es, vom Boden oder aus dem Futtertrog. Hat es bei dir gefressen, ist es zahm.",
                "Was auf deinem Hof geboren wird, ist von Anfang an zahm."),
            LexiconPart.Heading("Halfter"),
            LexiconPart.List(
                $"{halter} in die Hand, Rechtsklick auf ein zahmes, ausgewachsenes Tier: Es trägt das {halter} und folgt dir am Seil.",
                "Rechtsklick mit leerer Hand lässt es stehen. Noch ein Rechtsklick, und es kommt wieder mit.",
                $"Umschalt und Rechtsklick nimmt das {halter} ab, du bekommst es zurück. Erlegst du das Tier, fällt es zu Boden.",
                $"Bleibt das Tier hinter einem Hindernis hängen, rutscht dir das Seil ab {Draft.LeadBreakAway:0} Blöcken aus der Hand.",
                "Auch im Halfter lässt sich eine Kuh melken."),
            LexiconPart.Recipes(ItemIds.Halter),
            LexiconPart.Heading("Wer wie stark zieht"),
            LexiconPart.Table(["Tier|Kraft", .. rows]),
            LexiconPart.Text("Die Kraft zählt wie bei Wasserrad und Windrotor. Jungtiere, Rehe und Wölfe ziehen nicht."),
        ];
    }
}
