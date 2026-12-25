namespace Selfcraft.Core.Items;

/// <summary>
/// Getränke, Teil 1: was die Obstpresse aus einer Frucht macht und wie es in Eimer, Fass und Becher vorkommt. Vintage Story presst Obst
/// in der Fruchtpresse (rund 3 Früchte je Liter) und lässt den Saft im Fass gären; hier 4 Früchte je Liter, alle Zahlen vorläufig.
/// </summary>
public static class Drinks
{
    /// <summary>So viele Früchte geben einen Liter; so viele fasst der Presskorb (zusammen ein voller Eimer).</summary>
    public const int FruitPerLiter = 4, PressFruit = 40;

    /// <summary>So lange dreht man die Spindel für eine Pressung (Sekunden).</summary>
    public const double PressSeconds = 4;

    /// <summary>Sättigung eines Bechers Saft (vorläufig; 4 Beeren roh wären 280).</summary>
    public const float CupSatiety = 200;

    /// <summary>So lange steht Saft im Fass, bis er Wein ist, und Würze, bis sie Bier ist (Vintage Story: 7 und 14 Tage).</summary>
    public const double WineHours = 168, AleHours = 336;

    /// <summary>So lange steht Honig im Fass, bis er Met ist (Vintage Story: 14 Tage), und so viele Waben geben einen Liter Honig.</summary>
    public const double MeadHours = 336;
    public const int CombsPerLiter = 3;

    /// <summary>So viele Liter Würze geben einen Liter Bier (Vintage Story: 5 l Wasser und 5 Mehl geben 1 l).</summary>
    public const int AleLiters = 5;

    /// <summary>Sättigung eines Bechers Vergorenes (Vintage Story: 80 je Liter) und wie stark er zu Kopf steigt (1 = höchster Rausch, vorläufig).</summary>
    public const float FermentedSatiety = 80, FermentedAlcohol = 0.25f;

    /// <summary>So stark steigt ein Becher Gebranntes zu Kopf (Vintage Story: zehnmal Vergorenes; hier dreimal, vorläufig).</summary>
    public const float DistilledAlcohol = 0.75f;

    /// <summary>Plätze der Obstpresse: Früchte im Korb, darunter der Eimer.</summary>
    public const int FruitSlot = 0, BucketSlot = 1, Slots = 2;

    /// <summary>
    /// Ein Getränk: Flüssigkeit im Fass, Eimer und Becher damit (0 = noch nicht trinkbar), dazu die Frucht, aus der man es presst (0 =
    /// nicht zu pressen), was daraus im Fass wird (0 = nichts), nach wie vielen Spielstunden und aus wie vielen Litern einer, und wie
    /// stark ein Becher zu Kopf steigt.
    /// </summary>
    public sealed record Drink(string Name, ushort Liquid, ushort Bucket, ushort Cup, ushort Fruit = 0, ushort Ferments = 0, float Alcohol = 0,
        double Hours = WineHours, int Per = 1, bool Distilled = false, int FruitCount = FruitPerLiter, bool Plain = false)
    {
        /// <summary>Gibt nur Sättigung, keine Nährwerte (Gebranntes und Met).</summary>
        public bool NoNutrition => Distilled || Plain;
    }

    public static readonly Drink[] All =
    [
        new("Traubensaft", ItemIds.GrapeJuiceLiquid, ItemIds.BucketGrapeJuice, ItemIds.CupGrapeJuice, ItemIds.Grapes, ItemIds.GrapeWineLiquid),
        new("Beerensaft", ItemIds.BerryJuiceLiquid, ItemIds.BucketBerryJuice, ItemIds.CupBerryJuice, ItemIds.Berries, ItemIds.BerryWineLiquid),
        new("Ananassaft", ItemIds.PineappleJuiceLiquid, ItemIds.BucketPineappleJuice, ItemIds.CupPineappleJuice, ItemIds.PineappleSlice,
            ItemIds.PineappleWineLiquid),
        new("Traubenwein", ItemIds.GrapeWineLiquid, ItemIds.BucketGrapeWine, ItemIds.CupGrapeWine, Alcohol: FermentedAlcohol),
        new("Beerenwein", ItemIds.BerryWineLiquid, ItemIds.BucketBerryWine, ItemIds.CupBerryWine, Alcohol: FermentedAlcohol),
        new("Ananaswein", ItemIds.PineappleWineLiquid, ItemIds.BucketPineappleWine, ItemIds.CupPineappleWine, Alcohol: FermentedAlcohol),
        new("Würze", ItemIds.WortLiquid, ItemIds.BucketWort, 0, Ferments: ItemIds.BeerLiquid, Hours: AleHours, Per: AleLiters),
        new("Bier", ItemIds.BeerLiquid, ItemIds.BucketBeer, ItemIds.CupBeer, Alcohol: FermentedAlcohol),
        new("Wodka", ItemIds.VodkaLiquid, ItemIds.BucketVodka, ItemIds.CupVodka, Alcohol: DistilledAlcohol, Distilled: true),
        // Teil 5: Honig aus der Presse (Vintage Story: 5 Waben je Liter, hier 3, damit ein voller Korb einen Liter gibt), Met 1 : 1 in 14 Tagen
        new("Honig", ItemIds.HoneyLiquid, ItemIds.BucketHoney, 0, ItemIds.Honeycomb, ItemIds.MeadLiquid, Hours: MeadHours, FruitCount: CombsPerLiter),
        new("Met", ItemIds.MeadLiquid, ItemIds.BucketMead, ItemIds.CupMead, Alcohol: FermentedAlcohol, Plain: true),
    ];

    public static Drink? ByLiquid(ushort id) => Find(d => d.Liquid == id);
    public static Drink? ByBucket(ushort id) => Find(d => d.Bucket == id);
    public static Drink? ByCup(ushort id) => id == 0 ? null : Find(d => d.Cup == id);
    public static Drink? ByFruit(ushort id) => id == 0 ? null : Find(d => d.Fruit == id); // leere Hand ist keine Frucht

    /// <summary>Körner, aus denen man Keimkorn und damit Malz macht.</summary>
    public static readonly ushort[] Grains = [ItemIds.Wheat, ItemIds.Rye, ItemIds.Rice, ItemIds.Amaranth];

    /// <summary>Kachel eines Getränks: je drei für Säfte und Weine, dahinter Würze, Bier, Wodka, Honig und Met.</summary>
    public static int Tile(Drink d, int juice0, int wine0, int brew0)
    {
        int i = Array.IndexOf(All, d);
        return i < 3 ? juice0 + i : i < 6 ? wine0 + i - 3 : brew0 + i - 6;
    }

    private static Drink? Find(Func<Drink, bool> match)
    {
        foreach (var d in All)
            if (match(d)) return d;
        return null;
    }

    /// <summary>Liter im Eimer unter der Presse: 0 beim leeren.</summary>
    public static int PressedLiters(ItemStack bucket) => bucket.IsEmpty || bucket.Id == ItemIds.Bucket ? 0 : Barrels.LitersIn(bucket);

    /// <summary>
    /// Wie viele Liter die Spindel jetzt in den Eimer drücken kann: genug Früchte, ein Eimer darunter, der leer ist oder denselben Saft
    /// enthält und noch Platz hat. 0 = hier gibt es nichts zu drehen.
    /// </summary>
    public static int CanPress(ItemStack fruit, ItemStack bucket)
    {
        if (fruit.IsEmpty || bucket.IsEmpty || ByFruit(fruit.Id) is not { } drink) return 0;
        if (bucket.Id != ItemIds.Bucket && bucket.Id != drink.Bucket) return 0;
        return System.Math.Min(fruit.Count / drink.FruitCount, Barrels.BucketLiters - PressedLiters(bucket));
    }
}
