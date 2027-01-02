using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>
/// Die Gegenstände des Obstgartens: zwölf Früchte, ihre Stecklinge, Saft und Wein aus neun davon (die drei Äpfel geben denselben) und Olivenöl. Kennungen ab
/// <see cref="ContentPacks"/>-Bereich des Pakets, nie umnummerieren.
/// </summary>
public static class OrchardItems
{
    public const ushort First = (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Orchard * ContentPacks.ItemsPerPack);

    private const ushort CuttingsFrom = First + FruitTrees.Count;

    public const ushort OliveOil = First + 90, BucketOliveOil = First + 91;

    /// <summary>Frucht des Saguaro (Paket Flora: die Pflanze). Vintage Story (fruit.json): 60 Sättigung.</summary>
    public const ushort SaguaroFruit = First + 160;

    public const float SaguaroSatiety = 60, SaguaroInDish = 90;

    public static ushort Fruit(FruitKind kind) => kind == FruitKind.Mulberry ? DyeingIds.MulberryFruit : (ushort)(First + (int)kind);

    public static ushort Cutting(FruitKind kind) => kind == FruitKind.Mulberry ? DyeingIds.MulberryCutting : (ushort)(CuttingsFrom + (int)kind);

    public static FruitKind? FruitOf(ushort id) => id >= First && id < First + FruitTrees.Count ? (FruitKind)(id - First) : id == DyeingIds.MulberryFruit ? FruitKind.Mulberry : null;

    public static FruitKind? CuttingKind(ushort id) => id >= CuttingsFrom && id < CuttingsFrom + FruitTrees.Count ? (FruitKind)(id - CuttingsFrom) : id == DyeingIds.MulberryCutting ? FruitKind.Mulberry : null;

    /// <summary>Alle drei Äpfel pressen sich zu demselben Saft.</summary>
    public static ushort Canonical(ushort id) => FruitOf(id) is FruitKind.PinkApple or FruitKind.YellowApple ? Fruit(FruitKind.RedApple) : id;

    // ---------------- Kochtopf und Pastete ----------------

    /// <summary>
    /// Jede Frucht in Kochtopf und Pastete: ihr Name dort („Marmelade aus …“) und was sie je Portion bringt, in der Reihenfolge der Sorten. Die Reihenfolge steckt in
    /// Spielständen: nicht umstellen.
    /// </summary>
    public static readonly (ushort Id, string Name, bool Vegetable, float Satiety)[] InPot =
    [
        (Fruit(FruitKind.PinkApple), "Rosenäpfeln", false, 120), (Fruit(FruitKind.RedApple), "Rotäpfeln", false, 120),
        (Fruit(FruitKind.YellowApple), "Gelbäpfeln", false, 120), (Fruit(FruitKind.Cherry), "Kirschen", false, 60),
        (Fruit(FruitKind.Mango), "Mangos", false, 120), (Fruit(FruitKind.Olive), "Oliven", true, 150),
        (Fruit(FruitKind.Orange), "Orangen", false, 120), (Fruit(FruitKind.Peach), "Pfirsichen", false, 120),
        (Fruit(FruitKind.Pear), "Birnen", false, 120), (Fruit(FruitKind.Breadfruit), "Brotfrüchten", false, 250),
        (Fruit(FruitKind.Lychee), "Litschis", false, 60), (Fruit(FruitKind.Pomegranate), "Granatäpfeln", false, 120),
    ];

    // ---------------- Säfte und Weine ----------------

    /// <summary>Eine Sorte Saft mit ihrem Wein: die Namen und die Farbe des Spiegels.</summary>
    public sealed record Juice(FruitKind Fruit, string Key, string Name, string Wine, (byte R, byte G, byte B) Color, (byte R, byte G, byte B) WineColor);

    public static readonly Juice[] Juices =
    [
        new(FruitKind.RedApple, "apple", "Apfelsaft", "Apfelwein", (214, 158, 58), (226, 196, 100)),
        new(FruitKind.Cherry, "cherry", "Kirschsaft", "Kirschwein", (150, 18, 42), (118, 14, 52)),
        new(FruitKind.Mango, "mango", "Mangosaft", "Mangowein", (240, 160, 34), (232, 188, 76)),
        new(FruitKind.Orange, "orange", "Orangensaft", "Orangenwein", (244, 140, 24), (234, 170, 60)),
        new(FruitKind.Peach, "peach", "Pfirsichsaft", "Pfirsichwein", (238, 164, 92), (232, 190, 124)),
        new(FruitKind.Pear, "pear", "Birnensaft", "Birnenwein", (196, 190, 92), (214, 212, 140)),
        new(FruitKind.Breadfruit, "breadfruit", "Brotfruchtsaft", "Brotfruchtwein", (206, 198, 134), (200, 196, 156)),
        new(FruitKind.Lychee, "lychee", "Litschisaft", "Litschiwein", (232, 214, 208), (226, 204, 192)),
        new(FruitKind.Pomegranate, "pomegranate", "Granatapfelsaft", "Granatapfelwein", (176, 24, 66), (136, 20, 72)),
    ];

    public static ushort JuiceLiquid(int j) => (ushort)(First + 30 + j);
    public static ushort JuiceBucket(int j) => (ushort)(First + 40 + j);
    public static ushort JuiceCup(int j) => (ushort)(First + 50 + j);
    public static ushort WineLiquid(int j) => (ushort)(First + 60 + j);
    public static ushort WineBucket(int j) => (ushort)(First + 70 + j);
    public static ushort WineCup(int j) => (ushort)(First + 80 + j);

    // ---------------- Obstbrände ----------------

    /// <summary>Ein Obstbrand: Name, Weinflüssigkeit, aus der ihn die Destille macht, und die Farbe des Spiegels.</summary>
    public sealed record Brandy(string Key, string Name, ushort Wine, (byte R, byte G, byte B) Color);

    /// <summary>
    /// Zu jedem Obstwein ein Brand wie in Vintage Story (cider.json: zehn Liter geben einen Liter Schnaps): erst Traube, Beere und Ananas aus
    /// den Kernweinen, dann die neun Weine des Obstgartens. Traubenwein gibt es dort nicht; die Reihenfolge steckt in den Kennungen.
    /// </summary>
    public static readonly Brandy[] Brandies =
    [
        new("grape", "Traubenbrand", ItemIds.GrapeWineLiquid, (232, 214, 150)),
        new("berry", "Beerenbrand", ItemIds.BerryWineLiquid, (226, 196, 196)),
        new("pineapple", "Ananasbrand", ItemIds.PineappleWineLiquid, (240, 222, 140)),
        new("apple", "Apfelbrand", WineLiquid(0), (232, 208, 130)),
        new("cherry", "Kirschbrand", WineLiquid(1), (228, 202, 210)),
        new("mango", "Mangobrand", WineLiquid(2), (242, 214, 132)),
        new("orange", "Orangenbrand", WineLiquid(3), (244, 204, 122)),
        new("peach", "Pfirsichbrand", WineLiquid(4), (240, 212, 170)),
        new("pear", "Birnenbrand", WineLiquid(5), (230, 232, 176)),
        new("breadfruit", "Brotfruchtwodka", WineLiquid(6), (222, 224, 206)),
        new("lychee", "Litschibrand", WineLiquid(7), (232, 228, 222)),
        new("pomegranate", "Granatapfelbrand", WineLiquid(8), (224, 184, 190)),
    ];

    public static ushort BrandyLiquid(int b) => (ushort)(First + 100 + b);
    public static ushort BrandyBucket(int b) => (ushort)(First + 120 + b);
    public static ushort BrandyCup(int b) => (ushort)(First + 140 + b);

    /// <summary>Saft aus der Presse, Wein aus dem Fass, Brand aus der Destille und Olivenöl (ohne Becher, für die Öllampe).</summary>
    public static IEnumerable<Drinks.Drink> DrinkList()
    {
        for (int j = 0; j < Juices.Length; j++)
            yield return new(Juices[j].Name, JuiceLiquid(j), JuiceBucket(j), JuiceCup(j), Fruit(Juices[j].Fruit), WineLiquid(j)) { Surface = OrchardArt.JuiceSurface + j };
        for (int j = 0; j < Juices.Length; j++)
            yield return new(Juices[j].Wine, WineLiquid(j), WineBucket(j), WineCup(j), Alcohol: Drinks.FermentedAlcohol)
            { Surface = OrchardArt.WineSurface + j, Distils = BrandyLiquid(3 + j) };
        for (int b = 0; b < Brandies.Length; b++)
            yield return new(Brandies[b].Name, BrandyLiquid(b), BrandyBucket(b), BrandyCup(b), Alcohol: Drinks.DistilledAlcohol, Distilled: true) { Surface = OrchardArt.BrandySurface + b };
        yield return new("Olivenöl", OliveOil, BucketOliveOil, 0, Fruit(FruitKind.Olive)) { Surface = OrchardArt.OilSurface };
    }

    // ---------------- Gegenstände ----------------

    public static IEnumerable<ItemDef> Defs(int firstTile)
    {
        foreach (var v in FruitTrees.Fruits)
        {
            var food = new FoodInfo(v.Satiety, v.Kind == FruitKind.Olive ? FoodGroup.Vegetable : FoodGroup.Fruit);
            yield return new ItemDef(Fruit(v.Kind), v.Key, v.Fruit, firstTile + OrchardArt.Skin(v.Kind), food);
            yield return new ItemDef(Cutting(v.Kind), v.Key + "_cutting", v.Cutting, firstTile + OrchardArt.Leaf(v.Kind, 0));
        }
        for (int j = 0; j < Juices.Length; j++)
        {
            var d = Juices[j];
            var juice = new FoodInfo(Drinks.CupSatiety, FoodGroup.Fruit);
            var wine = new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit);
            int tile = firstTile + OrchardArt.JuiceSurface + j, red = firstTile + OrchardArt.WineSurface + j;
            yield return new ItemDef(JuiceLiquid(j), d.Key + "_juice_liquid", d.Name + " (Liter)", tile);
            yield return new ItemDef(JuiceBucket(j), "bucket_" + d.Key + "_juice", "Eimer mit " + d.Name, tile);
            yield return new ItemDef(JuiceCup(j), "cup_" + d.Key + "_juice", "Becher " + d.Name, tile, juice);
            yield return new ItemDef(WineLiquid(j), d.Key + "_wine_liquid", d.Wine + " (Liter)", red);
            yield return new ItemDef(WineBucket(j), "bucket_" + d.Key + "_wine", "Eimer mit " + d.Wine, red);
            yield return new ItemDef(WineCup(j), "cup_" + d.Key + "_wine", "Becher " + d.Wine, red, wine);
        }
        for (int b = 0; b < Brandies.Length; b++)
        {
            var d = Brandies[b];
            int tile = firstTile + OrchardArt.BrandySurface + b;
            yield return new ItemDef(BrandyLiquid(b), d.Key + "_brandy_liquid", d.Name + " (Liter)", tile);
            yield return new ItemDef(BrandyBucket(b), "bucket_" + d.Key + "_brandy", "Eimer mit " + d.Name, tile);
            // wie beim Wodka: Gebranntes sättigt, nährt aber nicht (Drinks.NoNutrition)
            yield return new ItemDef(BrandyCup(b), "cup_" + d.Key + "_brandy", "Becher " + d.Name, tile, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit));
        }
        yield return new ItemDef(SaguaroFruit, "saguaro_fruit", "Saguarofrucht",
            ContentPacks.Of(ContentId.Flora).FirstTile + FloraArt.SaguaroFruit, new FoodInfo(SaguaroSatiety, FoodGroup.Fruit));
        yield return new ItemDef(OliveOil, "olive_oil", "Olivenöl (Liter)", firstTile + OrchardArt.OilSurface);
        yield return new ItemDef(BucketOliveOil, "bucket_olive_oil", "Eimer mit Olivenöl", firstTile + OrchardArt.OilSurface);
    }

    /// <summary>Haltbarkeit wie in Vintage Story; ein Steckling hält zwei Wochen. Saft und Wein stehen bei den Getränken (<see cref="Drinks.ShelfHours"/>).</summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id)
    {
        if (FruitOf(id) is { } kind) return (FruitTrees.Of(kind).FreshHours, kind is FruitKind.Cherry or FruitKind.Peach ? 12 : 48, 0.5);
        if (CuttingKind(id) is not null) return (336, 48, 0);
        if (id == SaguaroFruit) return (240, 48, 0.5);
        return null;
    }
}
