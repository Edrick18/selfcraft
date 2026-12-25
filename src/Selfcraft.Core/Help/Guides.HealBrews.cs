using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>
    /// Abschnitt im Artikel „Heilmittel und Verarzten“ darüber, wie man Heilkräutertee kocht (Zahlen aus <see cref="Cooking"/>). Nur, wenn der Tee unter
    /// diesen Heilmitteln ist; sonst leer.
    /// </summary>
    private static IEnumerable<LexiconPart> HealTeaParts(IReadOnlyList<ItemDef> heals)
    {
        if (!heals.Any(d => d.Id == ItemIds.HerbTea)) return [];
        string herbs = string.Join(", ", ItemRegistry.All.Where(d => HealingHerbs.IsHerb(d.Id)).Select(d => d.Name).Order());
        return
        [
            P.Heading("Heilkräutertee kochen"),
            P.List(
                $"In den Kochtopf gehören je Becher {Cooking.TeaHerbsPerCup} Heilkräuter und 1 Liter Wasser aus dem Eimer, höchstens {Cooking.MaxServings} Becher auf einmal.",
                $"Heilkräuter sind: {herbs}. Du kannst sie beliebig mischen, der Tee wird gleich gut.",
                "Den fertigen Tee schöpfst du mit dem leeren Tonbecher.",
                "Süßholz taugt nur für den Tee, nicht für Umschlag, Salbe, Tinktur oder Trank. Es wächst auf dem Acker und hält sich lange (Artikel Ackerbau)."),
            P.See("guide:kochtopf", "guide:ackerbau"),
        ];
    }

    /// <summary>
    /// Abschnitt im Artikel „Heilmittel und Verarzten“ darüber, wie man Kräutertinktur und Heiltrank im Fass ansetzt und was sie je Becher kosten. Die Zahlen kommen
    /// aus <see cref="HealingTinctures"/>, <see cref="Barrels"/> und <see cref="Distilling"/>. Nur, wenn es unter diesen Heilmitteln die Tinktur oder den Trank gibt; sonst leer.
    /// </summary>
    private static IEnumerable<LexiconPart> HealBrewParts(IReadOnlyList<ItemDef> heals)
    {
        if (!heals.Any(d => d.Id is ItemIds.Tincture or ItemIds.HealingDraught)) return [];
        string Name(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : "Kraut";
        int yield = HealingTinctures.YieldPerLiter;
        double spiritSeconds = Distilling.BeerPerSpirit * Distilling.SecondsPerLiter;
        return
        [
            P.Heading("Tinktur und Heiltrank herstellen"),
            P.Text("Beide entstehen im Fass aus Wodka und werden mit dem Tonbecher geschöpft: ein Liter ist ein Becher."),
            P.List(
                $"{Name(ItemIds.Tincture)}: Wodka mit dem Eimer ins Fass gießen (höchstens {Barrels.CapacityOf(ItemIds.VodkaLiquid)} Liter) und {HealingTinctures.HerbsPerLiter} {Name(ItemIds.HerbYarrow)} oder {Name(ItemIds.HerbLavender)} "
                + $"je Liter Wodka ins Feld „Zutat“ legen. Fertig {Barrels.After(HealingTinctures.SteepHours)}. Aus 1 Liter Wodka werden {yield} Liter, also {yield} Becher.",
                $"{Name(ItemIds.HealingDraught)}: die Tinktur zuerst mit {HealingTinctures.CombsPerLiter} Honigwaben je Liter ansetzen (oder mit 1 Liter Honig je Liter aus dem Eimer, es muss für alles reichen: höchstens {Barrels.BucketLiters} Liter), "
                + $"dann mit {HealingTinctures.LavenderPerLiter} {Name(ItemIds.HerbLavender)} je Liter, fertig {Barrels.After(HealingTinctures.SteepHours)}. Wieder ist ein Liter ein Becher; aus 1 Liter Wodka werden {yield} Becher Heiltrank.",
                $"Der Wodka ist das Teure: 1 Liter braucht {Distilling.BeerPerSpirit} Liter Bier und {spiritSeconds:0} Sekunden an der Destille (Artikel Getränke). Er reicht für {yield} Becher; "
                + "der Heiltrank kostet je Becher mehr als die Tinktur, weil Honig und Lavendel dazukommen."),
        ];
    }
}
