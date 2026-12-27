using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Chemistry;

/// <summary>Welches Kochrezept der Chemie im Topf liegt.</summary>
public enum ChemistryCook : byte { None, Acid, Sulfate, ChromeHide, SturdyLeather }

/// <summary>
/// Chemie im Kochtopf (Vintage Story, <c>recipes/cooking</c>): Schwefelsäure aus Wasser, Salpeter und Schwefelpulver, Chromsulfat aus Säure und
/// zerstoßenem Chromit, die Chrombeize geschabter Häute und zuletzt robustes Leder mit Bienenwachs. Je Portion sind es die Mengen des Vorbilds je Leder.
/// <para>Eine Flüssigkeit als Ergebnis braucht ein Gefäß: Den leert der Eimer, aus dem sie entsteht, wenn er ganz verbraucht wird, sonst muss ein leerer
/// Eimer dabeiliegen. Das Ergebnis kommt neben den Topf, und der bleibt stehen.</para>
/// </summary>
public static class ChemistryPot
{
    /// <summary>So viele Stück kommen je Portion in ein Feld (Schwefelpulver und Chromit zwei); die anderen Zutaten eines.</summary>
    public static int PerServing(ushort id) => id is ChemistryItems.SulfurPowder or ChemistryItems.CrushedChromite ? 2 : 1;

    public static bool IsIngredient(ushort id) => id is ItemIds.Saltpeter or ItemIds.ScrapedHide or ItemIds.Bucket or ChemistryItems.SulfurPowder
        or ChemistryItems.CrushedChromite or ChemistryItems.BucketAcid or ChemistryItems.BucketChromium or ChemistryItems.ChromeHide;

    public static bool IsProduct(ushort id) => id is ChemistryItems.ChromeHide or ChemistryItems.SturdyLeather or ChemistryItems.BucketAcid or ChemistryItems.BucketChromium;

    /// <summary>Gehört dieser Topf zur Chemie? Wachs und Wasser allein nicht: die machen Kerzen und Mahlzeiten.</summary>
    public static bool Claims(IEnumerable<ItemStack> filled) => filled.Any(s => IsIngredient(s.Id));

    /// <summary>Spielsekunden am Feuer: eine Grundzeit und je Portion dazu (vorläufig, Claude).</summary>
    public const double BaseSeconds = 30, SecondsPerServing = 10;

    public static Cooking.PotResult Evaluate(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is ItemIds.Saltpeter or ChemistryItems.SulfurPowder)) return Acid(filled, maxServings);
        if (filled.Any(s => s.Id is ChemistryItems.CrushedChromite or ChemistryItems.BucketAcid)) return Sulfate(filled, maxServings);
        if (filled.Any(s => s.Id is ItemIds.ScrapedHide or ChemistryItems.BucketChromium)) return Chrome(filled, maxServings);
        if (filled.Any(s => s.Id == ChemistryItems.ChromeHide)) return Sturdy(filled, maxServings);
        return Fail("Ein leerer Eimer gehört nur zu Schwefelsäure und Chromsulfat.");
    }

    private static Cooking.PotResult Fail(string problem) => new(null, 0, 0, problem);

    private static Cooking.PotResult Done(ChemistryCook cook, int servings, ItemStack product) =>
        new(null, servings, BaseSeconds + SecondsPerServing * servings, "") { Product = product, Chemistry = cook };

    private static int Count(IReadOnlyList<ItemStack> filled, ushort id) => filled.Where(s => s.Id == id).Sum(s => s.Count);

    private static Cooking.PotResult Acid(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is not (ItemIds.Saltpeter or ChemistryItems.SulfurPowder or ItemIds.BucketWater or ItemIds.Bucket)))
            return Fail("Zur Schwefelsäure gehören nur Wasser, Salpeter und Schwefelpulver.");
        int salt = Count(filled, ItemIds.Saltpeter), sulfur = Count(filled, ChemistryItems.SulfurPowder);
        if (salt == 0) return Fail("Für die Schwefelsäure fehlt Salpeter.");
        if (sulfur != 2 * salt) return Fail($"Je Salpeter braucht es {PerServing(ChemistryItems.SulfurPowder)} Schwefelpulver.");
        if (salt > maxServings) return Fail($"Höchstens {maxServings} Salpeter.");
        return Liquid(ChemistryCook.Acid, filled, ItemIds.BucketWater, "Wasser", salt, salt, ChemistryItems.AcidLiquid);
    }

    private static Cooking.PotResult Sulfate(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is not (ChemistryItems.CrushedChromite or ChemistryItems.BucketAcid or ItemIds.Bucket)))
            return Fail("Zum Chromsulfat gehören nur Schwefelsäure und zerstoßenes Chromit.");
        int chromite = Count(filled, ChemistryItems.CrushedChromite);
        if (chromite == 0) return Fail("Für das Chromsulfat fehlt zerstoßenes Chromit.");
        if (chromite % 2 != 0) return Fail("Je Liter Chromsulfat zweimal zerstoßenes Chromit.");
        int liters = chromite / 2;
        if (liters > maxServings) return Fail($"Höchstens {2 * maxServings} zerstoßenes Chromit.");
        return Liquid(ChemistryCook.Sulfate, filled, ChemistryItems.BucketAcid, "Schwefelsäure", chromite, liters, ChemistryItems.ChromiumLiquid);
    }

    /// <summary>Gemeinsam für Säure und Sulfat: die Menge im Quelleimer und das Gefäß für das Ergebnis.</summary>
    private static Cooking.PotResult Liquid(ChemistryCook cook, IReadOnlyList<ItemStack> filled, ushort source, string sourceName, int need, int gives, ushort liquid)
    {
        var buckets = filled.Where(s => s.Id == source).ToList();
        if (buckets.Count == 0) return Fail($"Es fehlt ein Eimer {sourceName}.");
        if (buckets.Count > 1) return Fail($"Nur ein Eimer {sourceName}.");
        int has = Barrels.LitersIn(buckets[0]);
        if (has < need) return Fail($"Der Eimer braucht {need} l {sourceName}.");
        int empty = filled.Count(s => s.Id == ItemIds.Bucket);
        if (empty > 1) return Fail("Nur ein leerer Eimer.");
        if (empty == 0 && has > need) return Fail($"Für den Rest im Eimer fehlt ein leerer Eimer für das Ergebnis (oder genau {need} l im Eimer).");
        return Done(cook, gives, Barrels.Bucket(liquid, gives));
    }

    private static Cooking.PotResult Chrome(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is not (ItemIds.ScrapedHide or ChemistryItems.BucketChromium)))
            return Fail("Zur Chrombeize gehören nur geschabte Häute und ein Eimer Chromsulfat.");
        int hides = Count(filled, ItemIds.ScrapedHide);
        var buckets = filled.Where(s => s.Id == ChemistryItems.BucketChromium).ToList();
        if (hides == 0) return Fail("Für die Chrombeize fehlen geschabte Häute.");
        if (buckets.Count != 1) return Fail(buckets.Count == 0 ? "Es fehlt ein Eimer Chromsulfat." : "Nur ein Eimer Chromsulfat.");
        if (hides > maxServings) return Fail($"Höchstens {maxServings} Häute.");
        if (Barrels.LitersIn(buckets[0]) < hides) return Fail($"Für {hides} Häute braucht der Eimer {hides} l Chromsulfat.");
        return Done(ChemistryCook.ChromeHide, hides, new ItemStack(ChemistryItems.ChromeHide, hides));
    }

    private static Cooking.PotResult Sturdy(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is not (ChemistryItems.ChromeHide or ItemIds.Beeswax)))
            return Fail("Zum robusten Leder gehören nur chromgegerbte Häute und Bienenwachs.");
        int hides = Count(filled, ChemistryItems.ChromeHide), wax = Count(filled, ItemIds.Beeswax);
        if (wax != hides) return Fail("Je Haut ein Bienenwachs.");
        if (hides > maxServings) return Fail($"Höchstens {maxServings} Häute.");
        return Done(ChemistryCook.SturdyLeather, hides, new ItemStack(ChemistryItems.SturdyLeather, hides));
    }

    /// <summary>Nimmt aus den Feldern ab <paramref name="first"/>, was das Ergebnis <paramref name="r"/> verbraucht hat; Reste und leere Eimer bleiben.</summary>
    public static void Consume(ItemStack[] slots, int first, int count, in Cooking.PotResult r)
    {
        ushort source = r.Chemistry switch
        {
            ChemistryCook.Acid => ItemIds.BucketWater,
            ChemistryCook.Sulfate => ChemistryItems.BucketAcid,
            ChemistryCook.ChromeHide => ChemistryItems.BucketChromium,
            _ => 0,
        };
        int used = r.Chemistry switch
        {
            ChemistryCook.Sulfate => 2 * r.Servings,
            ChemistryCook.Acid or ChemistryCook.ChromeHide => r.Servings,
            _ => 0,
        };
        bool liquid = r.Chemistry is ChemistryCook.Acid or ChemistryCook.Sulfate;
        bool spare = false;
        for (int i = first; i < first + count; i++) spare |= slots[i].Id == ItemIds.Bucket && !slots[i].IsEmpty;
        for (int i = first; i < first + count; i++)
        {
            var s = slots[i];
            if (s.IsEmpty) continue;
            if (s.Id != source) { slots[i] = ItemStack.Empty; continue; }
            int rest = Barrels.LitersIn(s) - used;
            // ganz verbraucht und kein leerer Eimer daneben: Dieser Eimer ist jetzt das Gefäß des Ergebnisses
            slots[i] = liquid && !spare && rest <= 0 ? ItemStack.Empty : Barrels.Left(s, rest);
        }
    }
}
