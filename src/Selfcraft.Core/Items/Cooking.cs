using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Mahlzeiten aus dem Kochtopf, wie in Vintage Story; dazu der Heilkräutertee (kein Essen: man schöpft ihn mit dem Tonbecher und trinkt ihn als Heilmittel).</summary>
public enum MealKind : byte
{
    MeatStew,
    VegetableStew,
    Porridge,
    ScrambledEggs,
    HerbTea,
    Soup,
    Jam,
    Compote,
}

/// <summary>
/// Kochen wie in Vintage Story (Vintage-Treue 1): Einzelnes gart auf der Feuerstelle, sobald es heiß genug ist; Mahlzeiten entstehen im
/// Kochtopf, der im Feld „Garen“ der Feuerstelle steht. Jedes belegte Feld des Topfes ist eine Zutat, die Stückzahl je Feld ist die Zahl der
/// Portionen (in allen Feldern gleich, höchstens 6); Wasser und Honig kommen im Eimer dazu (<see cref="LitersFor"/>). Gegessen wird
/// aus der Schüssel, und nur so viel, bis man satt ist (<see cref="Cooking.EatFrom"/>); aufheben lässt es sich im Steintopf (Cooking.Crocks.cs).
/// Jede Zutat bringt ihren Wert aus der Vorratsliste in ihre eigene Nährstoffgruppe, die Sättigung ist die Summe; die Mahlzeit merkt sich
/// ihre Zutaten in <see cref="ItemStack.Extra"/>. Werte vorläufig.
/// </summary>
public static partial class Cooking
{
    public const int PotSlots = 4, MaxServings = 6;

    /// <summary>Mindesttemperatur und Mindestzeit (Sekunden) für den Kochtopf.</summary>
    public const double PotMinTemperature = 100, PotMinSeconds = 40;

    public static readonly string[] MealNames = ["Fleischeintopf", "Gemüseeintopf", "Brei", "Rührei", "Heilkräutertee", "Suppe", "Marmelade", "Kompott"];

    /// <summary>
    /// Der Heilkräutertee (Kupferzeit, siehe <see cref="HealingHerbs"/>): je Becher <see cref="TeaHerbsPerCup"/> Heilkräuter (Schafgarbe, Lavendel
    /// oder Süßholz, beliebig gemischt) und ein Liter Wasser aus dem Eimer in den vier Feldern unter dem Topf; er zieht ab <see cref="PotMinTemperature"/> °C
    /// in <see cref="TeaSeconds"/> plus <see cref="TeaSecondsPerCup"/> Sekunden je Becher (vorläufig). Der Kochtopf mit Tee (Portionen wie beim Eintopf in
    /// <see cref="ItemStack.Data"/>) verdirbt nach <see cref="ShelfLifeDays"/> (drei Tage; verdorben bleibt der Topf);
    /// mit dem leeren Tonbecher schöpft man einen Becher heraus, der die Frist des Topfes mitnimmt.
    /// </summary>
    public const int TeaHerbsPerCup = 2;
    public const double TeaSeconds = 20, TeaSecondsPerCup = 4;

    /// <summary>Der Kochtopf mit Tee ist ein Topf wie die mit Eintopf (<see cref="IsPotMeal"/>); statt der Schüssel „Portion“ ist es ein Becher Tee.</summary>
    public static ushort PotMeal(MealKind k) => k switch
    {
        MealKind.HerbTea => ItemIds.HerbTeaPot,
        MealKind.Soup => ItemIds.PotSoup,
        MealKind.Jam => ItemIds.PotJam,
        MealKind.Compote => ItemIds.PotCompote,
        _ => (ushort)(ItemIds.PotMeal0 + (int)k),
    };

    public static ushort BowlMeal(MealKind k) => k switch
    {
        MealKind.HerbTea => ItemIds.HerbTea,
        MealKind.Soup => ItemIds.BowlSoup,
        MealKind.Jam => ItemIds.BowlJam,
        MealKind.Compote => ItemIds.BowlCompote,
        _ => (ushort)(ItemIds.BowlMeal0 + (int)k),
    };

    public static bool IsPotMeal(ushort id) => id is >= ItemIds.PotMeal0 and < ItemIds.PotMeal0 + 4 or ItemIds.HerbTeaPot or ItemIds.PotSoup or ItemIds.PotJam or ItemIds.PotCompote;
    public static bool IsBowlMeal(ushort id) => id is >= ItemIds.BowlMeal0 and < ItemIds.BowlMeal0 + 4 or ItemIds.BowlSoup or ItemIds.BowlJam or ItemIds.BowlCompote;

    /// <summary>Mahlzeit im Kochtopf, im Steintopf oder in der Schüssel.</summary>
    public static bool IsMeal(ushort id) => IsPotMeal(id) || IsBowlMeal(id) || IsCrockMeal(id);

    public static MealKind MealOf(ushort id) => id switch
    {
        ItemIds.HerbTeaPot => MealKind.HerbTea,
        ItemIds.PotSoup or ItemIds.BowlSoup => MealKind.Soup,
        ItemIds.PotJam or ItemIds.BowlJam => MealKind.Jam,
        ItemIds.PotCompote or ItemIds.BowlCompote => MealKind.Compote,
        _ when IsCrockMeal(id) => (MealKind)(id - (IsSealed(id) ? ItemIds.SealedCrock0 : ItemIds.CrockMeal0)),
        _ => (MealKind)(IsPotMeal(id) ? id - ItemIds.PotMeal0 : id - ItemIds.BowlMeal0),
    };

    /// <summary>Womit man aus diesem Kochtopf oder Steintopf schöpft: Mahlzeiten in die Schüssel, Tee in den Tonbecher.</summary>
    public static ushort ServingVessel(ushort pot) => pot == ItemIds.HerbTeaPot ? ItemIds.Cup : ItemIds.Bowl;

    /// <summary>Gefäße, die man in das Feld „Garen“ der Feuerstelle stellt; ihr Inhalt liegt dann in den vier Feldern darunter.</summary>
    public static bool IsFireVessel(ushort id) => id is ItemIds.Crucible or ItemIds.CrucibleMolten || Content.Cookware.IsPot(id) || IsPotMeal(id);

    /// <summary>Sättigung und Gruppe einer Mahlzeit ohne Zutatenliste (aus Spielständen davor).</summary>
    public static FoodInfo Serving(MealKind k) => k switch
    {
        MealKind.MeatStew => new FoodInfo(650, FoodGroup.Protein),
        MealKind.VegetableStew => new FoodInfo(350, FoodGroup.Vegetable),
        MealKind.Porridge => new FoodInfo(450, FoodGroup.Grain),
        MealKind.HerbTea => new FoodInfo(0, FoodGroup.Vegetable), // Tee nährt nicht; wird nie gegessen
        MealKind.Soup => new FoodInfo(300, FoodGroup.Vegetable),
        MealKind.Jam or MealKind.Compote => new FoodInfo(300, FoodGroup.Fruit),
        _ => new FoodInfo(400, FoodGroup.Protein),
    };

    /// <summary>
    /// Spielstunden frisch und am Verderben wie in Vintage Story (recipes/cooking, perishableProps); der Tee drei Tage im
    /// Becher (vorläufig, von Claude gesetzt).
    /// </summary>
    public static (double Fresh, double Transition) PerishHours(MealKind k) => k switch
    {
        MealKind.HerbTea => (48, 24),
        MealKind.MeatStew or MealKind.VegetableStew or MealKind.Soup => (144, 36),
        MealKind.Jam => (1080, 180),
        MealKind.Compote => (240, 72), // vorläufig, Claude
        MealKind.ScrambledEggs => (96, 36),
        _ => (96, 24),
    };

    /// <summary>So viele Tage hält eine Mahlzeit, frisch und am Verderben zusammen.</summary>
    public static double ShelfLifeDays(MealKind k) => PerishHours(k) is var (fresh, transition) ? (fresh + transition) / 24 : 0;

    /// <summary>Haltbarkeit von Kochtopf, Steintopf oder Schüssel; versiegelt hält es <see cref="SealedKeeps"/>-mal so lang.</summary>
    public static (double FreshHours, double TransitionHours, double Rot) PerishOf(ushort id)
    {
        var (fresh, transition) = PerishHours(MealOf(id));
        int times = IsSealed(id) ? SealedKeeps : 1;
        return (fresh * times, transition * times, 1);
    }

    internal static IEnumerable<ItemDef> MealDefs()
    {
        string[] keys = ["meat_stew", "vegetable_stew", "porridge", "scrambled_eggs"];
        // Kennungen in Reihenfolge: erst die vier Töpfe, dann die vier Schüsseln
        for (int i = 0; i < 4; i++)
            yield return new ItemDef(PotMeal((MealKind)i), "pot_" + keys[i], "Kochtopf mit " + MealNames[i], BlockRegistry.TilePotMeal);
        for (int i = 0; i < 4; i++)
            yield return new ItemDef(BowlMeal((MealKind)i), "bowl_" + keys[i], "Schüssel mit " + MealNames[i], BlockRegistry.TileBowlMeal, Serving((MealKind)i));
    }

    // ---------------- Zutaten ----------------

    private enum Group : byte { None, Meat, Vegetable, Grain, Egg, Fruit, Dairy, Sweet, Herb, Butter }

    /// <summary>
    /// Eine Zutat: <paramref name="Dish"/> bestimmt, welches Gericht entsteht; <paramref name="Satiety"/> und <paramref name="Food"/>, was
    /// sie darin bringt (nie weniger als allein gegessen oder gebraten).
    /// </summary>
    private readonly record struct Stock(ushort Id, string Name, Group Dish, float Satiety, FoodGroup Food)
    {
        private readonly string _name = Name;

        /// <summary>So steht sie im Namen des Gerichts; Pilze heißen in jeder Welt anders (<see cref="World.ShroomLore"/>).</summary>
        public string Name => World.Mushrooms.Of(Id) is { } shroom ? shroom.With : _name;
    }

    /// <summary>Vorratsliste. Die Reihenfolge steckt in Spielständen (<see cref="Mix"/>): nur anhängen, nie umstellen, höchstens <see cref="PantryRoom"/>.</summary>
    private static readonly Stock[] Pantry =
    [
        new(ItemIds.RawMeat, "Fleisch", Group.Meat, 420, FoodGroup.Protein),
        new(ItemIds.RawPoultry, "Geflügel", Group.Meat, 375, FoodGroup.Protein),
        new(ItemIds.Carrot, "Möhre", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Onion, "Zwiebel", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Turnip, "Rübe", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Cabbage, "Kohl", Group.Vegetable, 450, FoodGroup.Vegetable),
        new(ItemIds.Parsnip, "Pastinake", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Cassava, "Maniok", Group.Vegetable, 120, FoodGroup.Vegetable), // Vintage-Treue 8, Teil 3
        new(ItemIds.PumpkinSlice, "Kürbis", Group.Vegetable, 180, FoodGroup.Vegetable),
        new(ItemIds.Fennel, "Fenchel", Group.Vegetable, 60, FoodGroup.Vegetable),
        // Vintage-Treue 7: Sojabohnen und Erdnüsse zählen für das Gericht als Gemüse, für die Ernährung als Eiweiß (wie in Vintage Story)
        new(ItemIds.Soybean, "Sojabohnen", Group.Vegetable, 240, FoodGroup.Protein),
        new(ItemIds.Peanut, "Erdnüsse", Group.Vegetable, 210, FoodGroup.Protein),
        new(ItemIds.Wheat, "Dinkel", Group.Grain, 240, FoodGroup.Grain),
        new(ItemIds.Rye, "Roggen", Group.Grain, 240, FoodGroup.Grain),
        new(ItemIds.Amaranth, "Amaranth", Group.Grain, 240, FoodGroup.Grain),
        new(ItemIds.Sunflower, "Sonnenblumenkerne", Group.Grain, 240, FoodGroup.Grain),
        new(ItemIds.Rice, "Reis", Group.Grain, 280, FoodGroup.Grain),
        new(ItemIds.Flour, "Mehl", Group.Grain, 240, FoodGroup.Grain),
        new(ItemIds.Egg, "Ei", Group.Egg, 200, FoodGroup.Protein),
        new(ItemIds.Berries, "Beeren", Group.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.PineappleSlice, "Ananas", Group.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.BucketMilk, "Milch", Group.Dairy, Dairy.MilkSatiety, FoodGroup.Dairy),
        new(ItemIds.Quark, "Quark", Group.Dairy, Dairy.QuarkSatiety, FoodGroup.Dairy),
        new(ItemIds.Cheese, "Käse", Group.Dairy, Dairy.CheesePotSatiety, FoodGroup.Dairy),
        new(ItemIds.RawFillet, "Fisch", Group.Meat, FishItems.PotSatiety, FoodGroup.Protein),
        new(ItemIds.CuredMeat, "Pökelfleisch", Group.Meat, 420, FoodGroup.Protein), // Vorrat: Eintopf im Winter
        new(ItemIds.CuredFish, "Pökelfisch", Group.Meat, FishItems.PotSatiety, FoodGroup.Protein),
        new(ItemIds.Sauerkraut, "Sauerkraut", Group.Vegetable, 300, FoodGroup.Vegetable),
        new(ItemIds.PickledVegetables, "Eingelegtem", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Grapes, "Trauben", Group.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.BucketHoney, "Honig", Group.Sweet, HoneySatiety, FoodGroup.Fruit), // Marmelade
        new(ItemIds.RawCrab, "Krebs", Group.Meat, WaterlifeItems.CookedCrabSatiety, FoodGroup.Protein), // Wasserwelt
        new(ItemIds.RawMussel, "Muscheln", Group.Meat, WaterlifeItems.CookedMusselSatiety, FoodGroup.Protein),
        // die Sorten (Honey) in ihrer Reihenfolge: derselbe Eimer, in der Marmelade steht mit diesen Nummern, welcher es war
        new(ItemIds.BucketHoney, "Heidehonig", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        new(ItemIds.BucketHoney, "Lavendelhonig", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        new(ItemIds.BucketHoney, "Obstblütenhonig", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        new(ItemIds.BucketHoney, "Kornblumenhonig", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        // Pilze, die giftigen auch gekocht (Shrooms). Genau diese 45: Kommt eine Art dazu, bekommt sie hier unten eine eigene Zeile
        .. World.Mushrooms.All.Take(45).Select(m => new Stock(m.Id, World.ShroomLore.Nobody, Group.Vegetable, StuffItems.MushroomInPot, FoodGroup.Vegetable)),
        new(ItemIds.Cranberries, "Moosbeeren", Group.Fruit, 90, FoodGroup.Fruit), // Beerensträucher: die einzige Beere mit eigenem Wert
        // Obstbäume (Content/Orchard). Genau diese 12, dahinter steht der Blauschimmel: Kommt eine Sorte dazu, bekommt sie ganz unten eine eigene Zeile
        .. Content.Orchard.OrchardItems.InPot.Take(12).Select(f => new Stock(f.Id, f.Name, f.Vegetable ? Group.Vegetable : Group.Fruit, f.Satiety,
            f.Vegetable ? FoodGroup.Vegetable : FoodGroup.Fruit)),
        new(Content.Forage.ForageIds.BlueCheese, "Blauschimmelkäse", Group.Dairy, 300, FoodGroup.Dairy), // Vintage Story: 300 in der Mahlzeit (Content/Forage)
        // Speisen der zweiten Reihe (FareItems)
        new(ItemIds.CuredPoultry, "Pökelgeflügel", Group.Meat, 375, FoodGroup.Protein),
        new(ItemIds.RawBushmeat, "Raubtierfleisch", Group.Meat, FareItems.BushmeatPotSatiety, FoodGroup.Protein),
        new(ItemIds.CuredBushmeat, "Raubtierpökelfleisch", Group.Meat, FareItems.BushmeatPotSatiety, FoodGroup.Protein),
        new(ItemIds.PickledSoybeans, "eingelegtem Soja", Group.Vegetable, FareItems.PickledSoySatiety, FoodGroup.Protein),
        new(Content.Orchard.OrchardItems.SaguaroFruit, "Saguarofrüchten", Group.Fruit, Content.Orchard.OrchardItems.SaguaroInDish, FoodGroup.Fruit),
        // Gruppe Wiese (MeadowItems): Würzkräuter jeder Art, auch getrocknet, stehen als ein Eintrag, Fingerhut für sich; Butter jeder Art
        new(MeadowItems.KitchenHerbs, "Kräutern", Group.Herb, 0, FoodGroup.Vegetable),
        new(MeadowItems.DriedFoxglove, "Fingerhut", Group.Herb, 0, FoodGroup.Vegetable),
        new(MeadowItems.Butter, "Butter", Group.Butter, MeadowItems.ButterSatiety, FoodGroup.Dairy),
        // Paket Pantry: Zucker, Sirup und Melasse süßen wie Honig
        new(Content.PantryIds.Sugar, "Zucker", Group.Sweet, Content.PantryRules.SugarSatiety, FoodGroup.Fruit),
        new(Content.PantryIds.BucketSyrup, "Zuckersirup", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        new(Content.PantryIds.BucketMolasses, "Melasse", Group.Sweet, HoneySatiety, FoodGroup.Fruit),
        new(Content.PantryIds.SugarBeet, "Zuckerrübe", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(Content.PantryIds.VinegarPickles, "Essiggemüse", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(Content.DyeingIds.MulberryFruit, "Maulbeeren", Group.Fruit, 60, FoodGroup.Fruit), // Paket Dyeing, wie Kirschen
    ];

    /// <summary>Was der Honig je Portion Marmelade bringt, also 0,4 Liter (Vintage Story: 400 je Liter).</summary>
    public const float HoneySatiety = 160;

    private static int CodeOf(ushort id)
    {
        id = BerryItems.InFood(id); // jede Beere
        if (Breads.IsFlour(id)) id = ItemIds.Flour; // im Topf ist Mehl gleich Mehl
        id = MeadowItems.InPot(id); // Würzkräuter, Fingerhut, Butter
        for (int i = 0; i < Pantry.Length; i++)
            if (Pantry[i].Id == id) return i + 1;
        return 0;
    }

    private static Group GroupOf(ushort id) => CodeOf(id) is var code and > 0 ? Pantry[code - 1].Dish : Group.None;

    /// <summary>Was eine Zutat je Portion im Gericht bringt; null = gehört nicht in den Topf oder würzt nur (<see cref="MeadowItems.Seasons"/>).</summary>
    public static FoodInfo? Value(ushort id) => CodeOf(id) is var code and > 0 && Pantry[code - 1].Dish != Group.Herb ? new FoodInfo(Pantry[code - 1].Satiety, Pantry[code - 1].Food) : null;

    /// <summary>Die Pilze in diesem Stück oder dieser Portion, einer so oft, wie er darin steckt; auch die im Rührei auf dem Brot.</summary>
    public static IEnumerable<World.Mushroom> Shrooms(ItemStack s)
    {
        foreach (ushort id in Inside(s))
            if (World.Mushrooms.Of(id) is { } shroom) yield return shroom;
    }

    private static IEnumerable<ushort> Inside(ItemStack s) => IsMeal(s.Id) && s.Id != ItemIds.HerbTeaPot ? Ingredients(s.Extra) : Sandwiches.EggMix(s) is > 0 and var egg ? Ingredients(egg) : [s.Id];

    /// <summary>Steckt Fingerhut in diesem Gericht?</summary>
    public static bool HasFoxglove(ItemStack s) => Inside(s).Any(MeadowItems.IsFoxglove);

    /// <summary>Was diese Pilze zusammen anrichten; weiß man es von einem nicht, zählt er nicht mit. Die Wahrheit kennt nur der Server.</summary>
    public static World.ShroomEffect Effect(ItemStack s, World.ShroomLore lore)
    {
        float harm = 0, high = 0;
        foreach (var shroom in Shrooms(s))
            if (lore.Effect(shroom) is { } effect) (harm, high) = (harm + effect.Harm, high + effect.High);
        if (HasFoxglove(s)) harm += MeadowItems.FoxgloveHarm; // dass Fingerhut giftig ist, weiß jeder
        return new(harm, high);
    }

    /// <summary>Darf in den Kochtopf (Zutaten der Mahlzeiten, dazu Heilkräuter und der Wassereimer für Tee und Suppe, Rohfell für Leim, Sylvin für Pottasche, Harz und Holzkohle für Pech, Fett oder Wachs und Flachsfasern für Kerzen).</summary>
    public static bool IsIngredient(ushort id) => CodeOf(id) > 0 && id != ItemIds.BucketMilk || IsTeaPart(id) || IsCandlePart(id) || StuffItems.IsPitchPart(id) || id == ItemIds.Hide || IsPotashSource(id)
        || Content.Forage.StinkBait.Of(id) is not null || Content.Chemistry.ChemistryPot.IsIngredient(id); // Paket Forage, Chemistry

    /// <summary>Woraus man Pottasche kocht: wie in Vintage Story nur aus Sylvin, einem Kalisalz (Paket Erze).</summary>
    public static bool IsPotashSource(ushort id) => id == Content.OreIds.Sylvite;

    /// <summary>Werkstoffe aus dem Topf: Sie kommen neben den Topf, und er bleibt stehen.</summary>
    public static bool IsPotProduct(ushort id) => id is ItemIds.HideGlue or ItemIds.Potash or ItemIds.Pitch or ItemIds.RenderedFat || id != 0 && id == Candle || Content.Forage.StinkBait.Is(id) || Content.Chemistry.ChemistryPot.IsProduct(id);

    /// <summary>Gehört zum Tee: ein Heilkraut oder ein Eimer Wasser.</summary>
    public static bool IsTeaPart(ushort id) => MeadowItems.TeaOf(id) is not null || id == ItemIds.BucketWater || Content.PantryIds.IsGround(id);

    /// <summary>Was süßt: Honig aus dem Eimer, Zucker, Zuckersirup, Melasse.</summary>
    public static bool IsSweet(ushort id) => GroupOf(id) == Group.Sweet;

    /// <summary>Wird daraus Tee? Reine Heilkräuter gehören nur dorthin; Minze, Thymian und Salbei würzen auch, sie geben Tee, wenn sonst nur Wasser dabei ist.</summary>
    private static bool IsTea(List<ItemStack> filled) =>
        filled.Any(s => MeadowItems.TeaOf(s.Id) is not null && !MeadowItems.Seasons(s.Id))
        || filled.Any(s => MeadowItems.TeaOf(s.Id) is not null) && filled.All(s => IsTeaPart(s.Id));

    /// <summary>Ein Eimer, aus dem der Topf seinen Teil nimmt (<see cref="LitersFor"/>): Wasser für Suppe und Tee, Honig für Marmelade, Brei und Eintopf; er stapelt sich nie.</summary>
    public static bool IsPotBucket(ushort id) => id is ItemIds.BucketWater or ItemIds.BucketHoney or Content.PantryIds.BucketSyrup or Content.PantryIds.BucketMolasses;

    /// <summary>
    /// So viele Liter nimmt der Topf für diese Portionen aus dem Eimer: je Portion einen, vom Honig wie in Vintage Story 0,4 l je Portion Marmelade
    /// und 0,2 l obendrauf auf Brei und Fleischeintopf (aufgerundet).
    /// </summary>
    public static int LitersFor(ushort bucket, int servings, bool jam = true) =>
        bucket == ItemIds.BucketWater ? servings : jam ? (servings * 2 + 4) / 5 : (servings + 4) / 5;

    /// <summary>Reicht der Inhalt dieses Eimers für so viele Portionen? Meerwasser taugt für nichts im Topf.</summary>
    public static bool BucketServes(ItemStack bucket, int servings, bool jam = true) =>
        IsPotBucket(bucket.Id) && !Larder.IsSeaWater(bucket) && Barrels.LitersIn(bucket) >= LitersFor(bucket.Id, servings, jam);

    /// <summary>Wird aus diesen Sachen Marmelade: Honig oder Zucker und sonst nur Obst?</summary>
    public static bool IsJamRecipe(IEnumerable<ItemStack> filled)
    {
        var stacks = filled.Where(s => !s.IsEmpty).ToList();
        return stacks.Any(s => IsSweet(s.Id)) && !stacks.Any(s => s.Id == ItemIds.BucketWater) && stacks.Where(s => !IsSweet(s.Id)).All(s => GroupOf(s.Id) == Group.Fruit);
    }

    /// <summary>Wie viele Portionen ein gemerktes Rezept (Zutaten aus dem Topf, mit Stückzahlen) ergibt: die Stückzahl der festen Zutaten, beim Tee die Kräuter je Becher.</summary>
    public static int RecipeServings(IEnumerable<ItemStack> recipe)
    {
        var stacks = recipe.Where(s => !s.IsEmpty && !IsPotBucket(s.Id)).ToList();
        if (stacks.Any(s => Content.PantryIds.IsGround(s.Id))) return stacks.Sum(s => s.Count); // Kaffee: ein Pulver je Becher
        if (IsTea(stacks)) return stacks.Where(s => MeadowItems.TeaOf(s.Id) is not null).Sum(s => s.Count) / TeaHerbsPerCup;
        return stacks.FirstOrDefault().Count;
    }

    /// <summary>Die Zutaten einer Portion als Zahl für <see cref="ItemStack.Extra"/> (Cooking.Mix.cs); die Reihenfolge der Felder spielt keine Rolle.</summary>
    public static int Mix(IEnumerable<ushort> ingredients) => PackMix(ingredients.Select(CodeOf));

    /// <summary>Dasselbe aus dem Topf selbst: Die Honigsorte geht mit in die Marmelade.</summary>
    private static int Mix(List<ItemStack> filled) => PackMix(filled.Select(s => Honey.SortOf(s) is > 0 and var sort ? SortsAt + sort : CodeOf(s.Id)));

    /// <summary>Die Namen der Vorratsliste in ihrer Reihenfolge; die Nummer in Spielständen ist der Platz + 1.</summary>
    public static IReadOnlyList<string> PantryNames => [.. Pantry.Select(p => p.Name)];

    /// <summary>Wo in der Vorratsliste die Honigsorten anfangen; zwischen ihnen und dem „Honig“ darf anderes stehen.</summary>
    private static readonly int SortsAt = System.Array.FindIndex(Pantry, p => p.Name == Honey.Name(1));

    /// <summary>Steckt Honig in diesem Gericht?</summary>
    public static bool HasHoney(ItemStack meal) => IsMeal(meal.Id) && Ingredients(meal.Extra).Contains(ItemIds.BucketHoney);

    /// <summary>Welcher Honig in dieser Marmelade ist (<see cref="Honey"/>).</summary>
    public static int HoneyIn(ItemStack jam)
    {
        foreach (int code in UnpackMix(jam.Extra))
            if (code - SortsAt is > 0 and < Honey.Kinds and var sort) return sort;
        return Honey.Meadow;
    }

    /// <summary>Die Zutaten aus <see cref="Mix"/> zurück.</summary>
    public static IReadOnlyList<ushort> Ingredients(int mix) => [.. UnpackMix(mix).Where(code => code <= Pantry.Length).Select(code => Pantry[code - 1].Id)];

    /// <summary>Wie lange eine Zutat je Stück gart (Sekunden, wie „meltingDuration“ in Vintage Story).</summary>
    private static double IngredientSeconds(ushort id) => GroupOf(id) switch
    {
        Group.Meat => 30,
        Group.Grain => 30,
        Group.Vegetable => 20,
        Group.Egg => 15,
        _ => 10,
    };

    /// <summary>Was der Topfinhalt ergibt: Art, Portionen und Zutaten, oder ein Grund, warum nicht.</summary>
    public readonly record struct PotResult(MealKind? Meal, int Servings, double Seconds, string Problem, int Mix = 0)
    {
        /// <summary>Kein Essen, sondern ein Werkstoff (Hautleim, Pottasche, Kerzen, Pech): Er kommt neben den Topf, und der Topf bleibt stehen.</summary>
        public ItemStack Product { get; init; }

        /// <summary>Rezept des Pakets Chemistry: Es verbraucht den Inhalt nach seinen eigenen Regeln (<see cref="Content.Chemistry.ChemistryPot.Consume"/>).</summary>
        public Content.Chemistry.ChemistryCook Chemistry { get; init; }

        /// <summary>Wird daraus überhaupt etwas?</summary>
        public bool Cooks => Meal is not null || !Product.IsEmpty;
    }

    /// <param name="maxServings">Höchste Portionenzahl des Herds (<see cref="World.StoveKind.Servings"/>), höchstens 7.</param>
    public static PotResult Evaluate(ReadOnlySpan<ItemStack> slots, int maxServings = MaxServings)
    {
        var filled = new List<ItemStack>();
        foreach (var s in slots) if (!s.IsEmpty) filled.Add(s);
        if (filled.Count == 0) return new(null, 0, 0, "Der Topf ist leer.");
        if (filled.Any(s => !IsIngredient(s.Id))) return new(null, 0, 0, "Das lässt sich nicht kochen.");
        if (filled.Any(Larder.IsSeaWater)) return new(null, 0, 0, "Meerwasser ist zu salzig zum Kochen.");
        if (Content.Chemistry.ChemistryPot.Claims(filled)) return Content.Chemistry.ChemistryPot.Evaluate(filled, maxServings); // Paket Chemistry
        if (filled.Any(s => StuffItems.IsPitchPart(s.Id))) return EvaluatePitch(filled, maxServings);
        if (filled.Any(s => s.Id == ItemIds.Hide)) return EvaluateGlue(filled, maxServings);
        if (filled.Any(s => IsPotashSource(s.Id))) return EvaluatePotash(filled, maxServings);
        if (filled.All(s => s.Id == ItemIds.Tallow)) return EvaluateRendering(filled, maxServings); // mit Flachsfasern werden daraus Kerzen
        if (Content.Forage.StinkBait.Claims(filled)) return Content.Forage.StinkBait.Evaluate(filled, maxServings); // vor Tee (Süßholz ist ein Heilkraut) und Suppe
        if (filled.Any(s => MeadowItems.IsFoxglove(s.Id)) && filled.All(s => IsTeaPart(s.Id) || MeadowItems.IsFoxglove(s.Id)))
            return new(null, 0, 0, "Fingerhut ist giftig und gehört in keinen Tee.");
        if (filled.Any(s => Content.PantryIds.IsGround(s.Id))) return EvaluateCoffee(filled, maxServings); // Paket Pantry
        if (IsTea(filled)) return EvaluateTea(filled, maxServings);
        if (filled.Any(s => IsCandlePart(s.Id))) return EvaluateCandles(filled, maxServings);
        bool water = filled.Any(s => s.Id == ItemIds.BucketWater), honey = filled.Any(s => IsSweet(s.Id)), jam = !water && IsJamRecipe(filled);
        // Was im Eimer steckt, zählt nicht mit den Stückzahlen, sondern in Litern
        var solid = filled.Where(s => !IsPotBucket(s.Id)).ToList();
        if (solid.Count == 0)
            return new(null, 0, 0, water ? "Zum Wasser fehlt Gemüse für Suppe oder Heilkräuter für Tee." : honey ? "Zum Süßen fehlt Obst." : "Daraus wird keine Mahlzeit.");
        int servings = solid[0].Count;
        if (solid.Any(s => s.Count != servings)) return new(null, 0, 0, "Jedes Feld braucht gleich viele Stück.");
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        foreach (var s in filled)
            if (IsPotBucket(s.Id) && !BucketServes(s, servings, jam))
                return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {LitersFor(s.Id, servings, jam)} l {Barrels.LiquidName(Barrels.LiquidIn(s.Id))}.");
        // Würze und Butter kommen zu jedem Gericht dazu und bestimmen nicht, welches es wird
        if (filled.Count(s => GroupOf(s.Id) == Group.Herb) > 1) return new(null, 0, 0, "Nur ein Feld Kräuter.");
        if (filled.Count(s => GroupOf(s.Id) == Group.Butter) > 1) return new(null, 0, 0, "Nur ein Feld Butter.");
        var whole = filled;
        filled = filled.Where(s => GroupOf(s.Id) is not (Group.Herb or Group.Butter)).ToList();
        bool compote = water && honey && filled.All(s => s.Id == ItemIds.BucketWater || GroupOf(s.Id) is Group.Sweet or Group.Fruit);
        if (compote)
        {
            string wrong = CompoteProblem(filled);
            return wrong.Length > 0 ? new(null, 0, 0, wrong) : new(MealKind.Compote, servings, CookSeconds(whole, servings), "", Mix(whole.Where(s => s.Id != ItemIds.BucketWater).ToList()));
        }
        if (water && filled.Any(s => GroupOf(s.Id) == Group.Fruit) && filled.All(s => s.Id == ItemIds.BucketWater || GroupOf(s.Id) == Group.Fruit)) return new(null, 0, 0, "Für Kompott fehlt Zucker, Sirup oder Honig.");
        if (water || jam)
        {
            string problem = water ? SoupProblem(filled) : JamProblem(filled);
            if (problem.Length > 0) return new(null, 0, 0, problem);
            return new(water ? MealKind.Soup : MealKind.Jam, servings, CookSeconds(whole, servings), "", Mix(whole));
        }
        int Count(Group g) => filled.Count(s => GroupOf(s.Id) == g);
        bool AtMostOne(params Group[] gs) => gs.All(g => Count(g) <= 1);
        bool Only(params Group[] gs) => filled.All(s => gs.Contains(GroupOf(s.Id)));

        // Wie in Vintage Story: Fleischeintopf 2 Fleisch, dazu Ei, Fleisch, Gemüse je bis 2, Obst und Honig je 1; Rührei 2 Eier, dazu Eier, Käse,
        // Gemüse; Brei 2 bis 4 Getreide, dazu Obst, Gemüse, 1 Honig; Gemüseeintopf nur Gemüse
        MealKind? meal = null;
        if (Count(Group.Meat) >= 2 && Only(Group.Meat, Group.Egg, Group.Vegetable, Group.Fruit, Group.Sweet) && AtMostOne(Group.Fruit, Group.Sweet))
            meal = MealKind.MeatStew;
        else if (Count(Group.Egg) >= 2 && Only(Group.Egg, Group.Vegetable, Group.Dairy) && filled.All(s => GroupOf(s.Id) != Group.Dairy || IsCheese(s.Id)))
            meal = MealKind.ScrambledEggs;
        else if (Count(Group.Grain) >= 2 && Only(Group.Grain, Group.Fruit, Group.Vegetable, Group.Sweet) && AtMostOne(Group.Sweet))
            meal = MealKind.Porridge;
        else if (Count(Group.Vegetable) >= 2 && Only(Group.Vegetable))
            meal = MealKind.VegetableStew;
        if (meal is null)
            return new(null, 0, 0, honey && Count(Group.Fruit) >= 2 ? "In die Marmelade gehören nur Obst und Honig oder Zucker."
                : Only(Group.Fruit) ? "Zum Obst fehlt Honig oder Zucker für Marmelade." : Only(Group.Vegetable) ? "Für Suppe fehlt ein Eimer Wasser, für Eintopf ein zweites Feld Gemüse."
                : "Daraus wird keine Mahlzeit.");
        return new(meal, servings, CookSeconds(whole, servings), "", honey ? Mix(whole) : Mix(whole.Select(s => s.Id)));
    }

    private static bool IsCheese(ushort id) => id is ItemIds.Cheese || id == Content.Forage.ForageIds.BlueCheese;

    private static double CookSeconds(List<ItemStack> filled, int servings) => System.Math.Max(PotMinSeconds, filled.Sum(s => IngredientSeconds(s.Id) * servings) / 3);

    /// <summary>Suppe wie in Vintage Story: ein Eimer Wasser und Gemüse, dazu höchstens ein Feld Fleisch, Fisch oder Ei. Leer, wenn es passt.</summary>
    private static string SoupProblem(List<ItemStack> filled)
    {
        int Count(Group g) => filled.Count(s => GroupOf(s.Id) == g);
        if (filled.Count(s => s.Id == ItemIds.BucketWater) > 1) return "Nur ein Eimer Wasser.";
        if (filled.Any(s => s.Id != ItemIds.BucketWater && GroupOf(s.Id) is not (Group.Vegetable or Group.Meat or Group.Egg)))
            return "In die Suppe gehören nur Gemüse, Fleisch, Fisch und Ei.";
        if (Count(Group.Vegetable) == 0) return "Für die Suppe fehlt Gemüse.";
        return Count(Group.Meat) + Count(Group.Egg) > 1 ? "In die Suppe passt nur ein Feld Fleisch, Fisch oder Ei." : "";
    }

    /// <summary>Marmelade wie in Vintage Story: Honig und mindestens zwei Felder Obst, sonst nichts. Leer, wenn es passt.</summary>
    private static string JamProblem(List<ItemStack> filled)
    {
        if (filled.Count(s => IsSweet(s.Id)) > 1) return "Nur ein Feld Honig oder Zucker.";
        if (filled.Any(s => GroupOf(s.Id) is not (Group.Fruit or Group.Sweet))) return "In die Marmelade gehören nur Obst und Honig oder Zucker.";
        return filled.Count(s => GroupOf(s.Id) == Group.Fruit) < 2 ? "Marmelade braucht zwei Felder Obst." : "";
    }

    /// <summary>Kompott: ein Eimer Wasser, ein Feld Süßes und Obst, dazu nach Wunsch Kräuter. Leer, wenn es passt.</summary>
    private static string CompoteProblem(List<ItemStack> filled)
    {
        if (filled.Count(s => s.Id == ItemIds.BucketWater) > 1) return "Nur ein Eimer Wasser.";
        if (filled.Count(s => IsSweet(s.Id)) > 1) return "Nur ein Feld Honig oder Zucker.";
        return filled.Any(s => GroupOf(s.Id) == Group.Fruit) ? "" : "Für Kompott fehlt Obst.";
    }

    /// <summary>Kaffee im Topf (Paket Pantry): ein Pulver und ein Liter Wasser je Becher; gemischt zählt der mittlere Röstgrad.</summary>
    private static PotResult EvaluateCoffee(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id != ItemIds.BucketWater && !Content.PantryIds.IsGround(s.Id))) return new(null, 0, 0, "Zum Kaffee gehören nur Kaffeepulver und Wasser.");
        var buckets = filled.Where(s => s.Id == ItemIds.BucketWater).ToList();
        var powder = filled.Where(s => s.Id != ItemIds.BucketWater).ToList();
        int servings = powder.Sum(s => s.Count);
        if (buckets.Count == 0) return new(null, 0, 0, "Für den Kaffee fehlt ein Eimer Wasser.");
        if (buckets.Count > 1) return new(null, 0, 0, "Nur ein Eimer Wasser.");
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        if (Barrels.LitersIn(buckets[0]) < servings) return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {servings} l Wasser.");
        int sort = (int)System.Math.Round(powder.Sum(s => s.Count * (double)Content.PantryRules.SortOf(s.Id)) / servings);
        return new(MealKind.HerbTea, servings, TeaSeconds + TeaSecondsPerCup * servings, "", (int)TeaKind.CoffeeMild + sort);
    }

    /// <summary>Tee: Heilkräuter (je Becher zwei) und ein Eimer Wasser (ein Liter je Becher), sonst nichts im Topf.</summary>
    private static PotResult EvaluateTea(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => !IsTeaPart(s.Id))) return new(null, 0, 0, "Heilkräuter und Wasser gehören nur zusammen in den Tee.");
        var buckets = filled.Where(s => s.Id == ItemIds.BucketWater).ToList();
        var parts = filled.Where(s => s.Id != ItemIds.BucketWater).ToList();
        int herbs = parts.Sum(s => s.Count);
        if (buckets.Count == 0) return new(null, 0, 0, "Für den Tee fehlt ein Eimer Wasser.");
        if (buckets.Count > 1) return new(null, 0, 0, "Nur ein Eimer Wasser.");
        if (herbs % TeaHerbsPerCup != 0) return new(null, 0, 0, $"Je Becher {TeaHerbsPerCup} Heilkräuter.");
        int servings = herbs / TeaHerbsPerCup;
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        if (Barrels.LitersIn(buckets[0]) < servings) return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {servings} l Wasser.");
        return new(MealKind.HerbTea, servings, TeaSeconds + TeaSecondsPerCup * servings, "", (int)MeadowItems.TeaFrom(parts.Select(s => s.Id)));
    }

    /// <summary>Pech: Harz und Holzkohle zu gleichen Teilen, sonst nichts im Topf.</summary>
    private static PotResult EvaluatePitch(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => !StuffItems.IsPitchPart(s.Id))) return new(null, 0, 0, "Zum Pechleim gehören nur Harz und Holzkohle.");
        int resin = filled.Where(s => s.Id == ItemIds.Resin).Sum(s => s.Count), coal = filled.Where(s => s.Id == ItemIds.Charcoal).Sum(s => s.Count);
        if (resin == 0) return new(null, 0, 0, "Für Pechleim fehlt Harz.");
        if (coal == 0) return new(null, 0, 0, "Für Pechleim fehlt Holzkohle.");
        int liters = resin / StuffItems.ResinPerPitch;
        if (resin != liters * StuffItems.ResinPerPitch || coal != liters * StuffItems.CharcoalPerPitch)
            return new(null, 0, 0, $"Je {StuffItems.ResinPerPitch} Harz {StuffItems.CharcoalPerPitch} Holzkohle.");
        if (liters > maxServings) return new(null, 0, 0, $"Höchstens {maxServings * StuffItems.ResinPerPitch} Harz.");
        return new(null, liters, StuffItems.PitchSeconds + StuffItems.PitchSecondsPerLiter * liters, "") { Product = new ItemStack(ItemIds.Pitch, StuffItems.PitchPerLiter * liters) };
    }

    /// <summary>Hautleim (Bogenbau): Rohfell und ein Eimer Wasser, je Fell ein Liter, sonst nichts im Topf.</summary>
    private static PotResult EvaluateGlue(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => s.Id is not (ItemIds.Hide or ItemIds.BucketWater))) return new(null, 0, 0, "Zum Leim gehören nur Rohfell und Wasser.");
        var buckets = filled.Where(s => s.Id == ItemIds.BucketWater).ToList();
        int hides = filled.Where(s => s.Id == ItemIds.Hide).Sum(s => s.Count);
        if (buckets.Count == 0) return new(null, 0, 0, "Für den Leim fehlt ein Eimer Wasser.");
        if (buckets.Count > 1) return new(null, 0, 0, "Nur ein Eimer Wasser.");
        if (hides > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Felle.");
        if (Barrels.LitersIn(buckets[0]) < hides) return new(null, 0, 0, $"Für {hides} Felle braucht der Eimer {hides} l Wasser.");
        return new(null, hides, Bowyer.GlueSeconds + Bowyer.GlueSecondsPerHide * hides, "") { Product = new ItemStack(ItemIds.HideGlue, Bowyer.GluePerHide * hides) };
    }

    /// <summary>
    /// Pottasche wie in Vintage Story aus Sylvin und Wasser: Ein Sylvin gibt zwei Pottaschen (dort erst gemahlen, ein Pulver je Pottasche), je
    /// Pottasche ein Liter. Dauer vorläufig, Claude.
    /// </summary>
    public const int PotashPerSylvite = 2;
    public const double PotashSeconds = 20, PotashSecondsEach = 8;

    private static PotResult EvaluatePotash(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => !IsPotashSource(s.Id) && s.Id != ItemIds.BucketWater)) return new(null, 0, 0, "Zur Pottasche gehören nur Sylvin und Wasser.");
        var buckets = filled.Where(s => s.Id == ItemIds.BucketWater).ToList();
        int sylvite = filled.Where(s => IsPotashSource(s.Id)).Sum(s => s.Count), potash = sylvite * PotashPerSylvite;
        if (buckets.Count == 0) return new(null, 0, 0, "Für die Pottasche fehlt ein Eimer Wasser.");
        if (buckets.Count > 1) return new(null, 0, 0, "Nur ein Eimer Wasser.");
        if (potash > maxServings) return new(null, 0, 0, $"Höchstens {maxServings / PotashPerSylvite} Sylvin.");
        if (Barrels.LitersIn(buckets[0]) < potash) return new(null, 0, 0, $"Für {sylvite} Sylvin braucht der Eimer {potash} l Wasser.");
        return new(null, potash, PotashSeconds + PotashSecondsEach * potash, "") { Product = new ItemStack(ItemIds.Potash, potash) };
    }

    /// <summary>Fett auslassen wie in Vintage Story: nur Talg im Topf, je Stück ein ausgelassenes Fett. Dauer vorläufig, Claude.</summary>
    public const double RenderSeconds = 20, RenderSecondsEach = 8;

    private static PotResult EvaluateRendering(List<ItemStack> filled, int maxServings)
    {
        int fat = filled.Sum(s => s.Count);
        if (fat > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Talg auf einmal.");
        return new(null, fat, RenderSeconds + RenderSecondsEach * fat, "") { Product = new ItemStack(ItemIds.RenderedFat, fat) };
    }

    // ---------------- Kochtopf mit Mahlzeit ----------------

    /// <summary>
    /// Kochtopf mit Mahlzeit: in <see cref="ItemStack.Data"/> steht „verdorben ab“ (Spielminuten, auf 8 abgerundet) und die Portionen, in
    /// <see cref="ItemStack.Extra"/> die Zutaten. Beim Tee ebenso; ein Topf mit Tee aus einem alten Spielstand hat dort 0 und wird beim
    /// nächsten Verderb-Takt gestempelt (<see cref="Farming.IsStamped"/>).
    /// </summary>
    public static ItemStack PackPot(MealKind k, int servings, double spoilMinute, int mix = 0) =>
        new(PotMeal(k), 1, ((int)spoilMinute & ~7) | System.Math.Clamp(servings, 0, 7), mix);

    /// <summary>Portionen in Kochtopf oder Steintopf.</summary>
    public static int Servings(ItemStack pot) => HoldsServings(pot.Id) ? pot.Data & 7 : 0;

    /// <summary>
    /// Eine Portion in die Schüssel (beim Tee: in den Becher): der Topf mit einer Portion weniger (leer: Kochtopf oder Steintopf) und die Schüssel
    /// mit Mahlzeit. Die Frist des Topfes geht mit: Schüssel und Becher verderben, wann der Topf verdorben wäre.
    /// </summary>
    public static (ItemStack Pot, ItemStack Bowl) Serve(ItemStack pot)
    {
        var k = MealOf(pot.Id);
        return (WithServings(pot, Servings(pot) - 1), k == MealKind.HerbTea ? new ItemStack(MeadowItems.TeaCup(TeaIn(pot)), 1, pot.Data & ~7) : new ItemStack(BowlMeal(k), 1, pot.Data & ~7, pot.Extra));
    }

    /// <summary>Welcher Tee in diesem Topf ist; ein Topf aus alten Spielständen hält Heilkräutertee.</summary>
    public static TeaKind TeaIn(ItemStack pot) => pot.Id == ItemIds.HerbTeaPot && pot.Extra is > 0 and <= (int)TeaKind.CoffeeStrong ? (TeaKind)pot.Extra : TeaKind.Healing;

    /// <summary>Derselbe Topf mit so vielen Portionen; ohne eine einzige bleibt das leere Gefäß.</summary>
    private static ItemStack WithServings(ItemStack pot, int servings) =>
        servings <= 0 ? Clays.Like(pot, new ItemStack(IsCrockMeal(pot.Id) ? ItemIds.Crock : ItemIds.CookingPot, 1)) : pot with { Data = (pot.Data & ~7) | servings };

    // ---------------- Was eine Portion bringt ----------------

    /// <summary>Sättigung und Ernährung je Gruppe (Index <see cref="FoodGroup"/>) eines Stücks oder einer Portion.</summary>
    public readonly record struct Nourishment(float Satiety, float[] Groups);

    public static Nourishment NourishmentOf(ItemStack s)
    {
        if (Sandwiches.IsBreadFood(s.Id)) return Sandwiches.Nourishment(s);
        if (Pies.IsBake(s.Id)) return Pies.Nourishment(s);
        if (IceCream.Is(s.Id)) return IceCream.Nourishment(s);
        var groups = new float[ItemRegistry.FoodGroupCount];
        if (s.Id == ItemIds.HerbTeaPot) return new(0, groups); // Tee nährt nicht, er heilt
        var ingredients = IsMeal(s.Id) ? Ingredients(s.Extra) : [];
        float satiety = 0;
        if (ingredients.Count == 0)
        {
            var food = IsMeal(s.Id) ? Serving(MealOf(s.Id)) : ItemRegistry.Exists(s.Id) ? ItemRegistry.Get(s.Id).Food : null;
            if (food is null) return new(0, groups);
            groups[(int)food.Group] = food.Satiety;
            satiety = food.Satiety;
        }
        foreach (ushort id in ingredients)
        {
            var stock = Pantry[CodeOf(id) - 1];
            float value = stock.Dish == Group.Sweet && IsPotBucket(id) && MealOf(s.Id) != MealKind.Jam ? HoneySatiety / 2 : stock.Satiety; // obendrauf nur 0,2 l
            satiety += value;
            groups[(int)stock.Food] += value;
        }
        if (ingredients.Contains(MeadowItems.KitchenHerbs)) // gewürzt
        {
            satiety *= 1 + MeadowItems.SeasonBonus;
            for (int i = 0; i < groups.Length; i++) groups[i] *= 1 + MeadowItems.SeasonBonus;
        }
        if (HasBread(s))
        {
            satiety += Baking.SliceSatiety;
            groups[(int)FoodGroup.Grain] += Baking.SliceSatiety;
        }
        return EatenOf(s) is var eaten and > 0 ? Share(new(satiety, groups), Bites - eaten) : new(satiety, groups);
    }

    /// <summary>Koch-Plan, Schritt 3: liegt bei diesem Eintopf eine Scheibe Brot?</summary>
    private static bool HasBread(ItemStack s) => IsBowlMeal(s.Id) && (s.Extra & Sandwiches.BreadFlag) != 0;

    private static bool IsFish(ushort id) => id is ItemIds.RawFillet or ItemIds.CuredFish or ItemIds.RawCrab or ItemIds.RawMussel;

    /// <summary>Name mit den Zutaten, etwa „Fleischeintopf mit Möhre und Zwiebel“.</summary>
    public static string DishName(ItemStack meal)
    {
        var k = MealOf(meal.Id);
        if (k == MealKind.HerbTea) return MeadowItems.TeaName(TeaIn(meal));
        // Was das Gericht schon im Namen trägt (Fleisch im Fleischeintopf, Eier im Rührei), wird nicht noch einmal genannt
        var meats = Ingredients(meal.Extra).Where(id => GroupOf(id) == Group.Meat).ToList();
        bool fish = k == MealKind.MeatStew && meats.Count > 0 && meats.All(IsFish); // nur Fisch: Fischeintopf
        var names = Ingredients(meal.Extra).Select(id => Pantry[CodeOf(id) - 1])
            .Where(i => i.Dish != Group.Sweet && !(k == MealKind.MeatStew && i.Dish == Group.Meat && (fish || !IsFish(i.Id))) && !(k == MealKind.ScrambledEggs && i.Dish == Group.Egg))
            .Select(i => i.Name).Distinct().ToList();
        if (k is not (MealKind.Jam or MealKind.Compote))
            foreach (ushort sweet in Ingredients(meal.Extra).Where(id => IsSweet(id) && id != ItemIds.BucketHoney)) names.Add(Pantry[CodeOf(sweet) - 1].Name);
        if (k is not (MealKind.Jam or MealKind.Compote) && HasHoney(meal)) names.Add(HoneyIn(meal) is > 0 and var topping ? Honey.Name(topping) : "Honig");
        if (HasBread(meal)) names.Add("Brot");
        string dish = fish ? "Fischeintopf" : MealNames[(int)k], of = k is MealKind.Jam or MealKind.Compote ? "aus" : "mit"; // Marmelade aus Beeren
        string honey = k is MealKind.Jam or MealKind.Compote && HoneyIn(meal) is > 0 and var sort ? " mit " + Honey.Name(sort) : "";
        return honey.Length > 0 ? Named() + honey : Named();

        string Named() => names.Count switch
        {
            0 => dish,
            1 => $"{dish} {of} {names[0]}",
            _ => $"{dish} {of} {string.Join(", ", names.Take(names.Count - 1))} und {names[^1]}",
        };
    }

    /// <summary>Beschreibung von Schüssel, Kochtopf und Steintopf mit Mahlzeit: Name, Wirkung, was in der Schüssel noch übrig ist, und Frische.</summary>
    public static string DescribeMeal(ItemStack meal, string fresh)
    {
        if (meal.Id == ItemIds.HerbTeaPot)
            return $"{Content.Cookware.Of(meal)?.Name ?? "Kochtopf"} mit {MeadowItems.TeaName(TeaIn(meal))} ({Servings(meal)} Portionen{(fresh.Length > 0 ? ", " + fresh : "")}; mit dem leeren Tonbecher schöpfen)";
        var n = NourishmentOf(meal);
        string parts = string.Join(", ", ItemRegistry.FoodGroupNames.Select((name, i) => (name, value: n.Groups[i]))
            .Where(g => g.value > 0).Select(g => $"{g.name} {g.value:0}"));
        string tail = fresh.Length > 0 ? ", " + fresh : "";
        if (HoldsServings(meal.Id))
        {
            string vessel = IsPotMeal(meal.Id) ? Content.Cookware.Of(meal)?.Name ?? "Kochtopf" : IsSealed(meal.Id) ? "Versiegelter Steintopf" : "Steintopf";
            int left = Servings(meal);
            return $"{vessel} mit {DishName(meal)} ({left} {(left == 1 ? "Portion" : "Portionen")}, je +{n.Satiety:0} Sättigung: {parts}{tail})";
        }
        string rest = EatenOf(meal) is var eaten and > 0 ? $"noch {100 - eaten * 100 / Bites} %, " : "";
        return $"Schüssel mit {DishName(meal)} ({rest}+{n.Satiety:0} Sättigung: {parts}{tail})";
    }

    // ---------------- Einzelnes auf der Feuerstelle ----------------

    /// <summary>So viele Stück geben auf der Feuerstelle eines (Kalk 2 : 1 wie in Vintage Story, sonst 1 : 1).</summary>
    public static int InputPer(ushort id) => id == ItemIds.Lime ? 2 : 1;

    /// <summary>
    /// Was auf der Feuerstelle aus einem Stück wird, ab welcher Temperatur und wie lange (Vintage Story: Fleisch ab 150 °C, 30 s).
    /// Die Zeit gilt je fertigem Stück; ein Stapel gart der Reihe nach. Id 0 = lässt sich nicht garen.
    /// </summary>
    public static (ushort Output, double MeltPoint, double Seconds) Single(ushort id) => id switch
    {
        ItemIds.RawMeat => (ItemIds.CookedMeat, 150, 30),
        ItemIds.RawPoultry => (ItemIds.CookedPoultry, 150, 30),
        ItemIds.RawBushmeat => (ItemIds.CookedBushmeat, 150, 30),
        ItemIds.RawFillet => (ItemIds.FriedFillet, 150, 30),
        ItemIds.CattailRoot or Content.HandIds.PapyrusRoot => (ItemIds.CookedCattailRoot, 150, 30),
        // Vintage Story: an der Feuerstelle wird aus jedem Teig und jedem Brot gleich verkohltes Brot (200 °C, Teig 20 s, Brot 15 s)
        _ when Breads.IsDough(id) => (Breads.Charred[Breads.KindOf(id)], 200, 20),
        _ when Breads.IsPartBaked(id) || Breads.IsPerfect(id) => (Breads.Charred[Breads.KindOf(id)], 200, 15),
        // Abweichung von Vintage Story (vorläufig): Körner rösten und Eier einzeln garen gab es hier schon vorher
        ItemIds.Wheat => (ItemIds.RoastedGrain, 150, 30),
        ItemIds.Egg => (ItemIds.CookedEgg, 150, 15),
        // Vintage-Treue 7, Teil 4b: Branntkalk wie in Vintage Story aus 2 gemahlenem Kalk bei 825 °C (vorher aus dem Kalksteinblock)
        ItemIds.Lime => (ItemIds.Quicklime, 825, 20),
        ItemIds.DriedKelp => (Content.DyeingIds.Soda, 600, 10), // Paket Dyeing: Soda aus der Asche von Tang
        Content.GardenIds.RawMeal => (Content.GardenIds.Clinker, Content.GardenPack.ClinkerHeat, Content.GardenPack.ClinkerSeconds), // Paket Garden: Zement
        // Vintage-Treue 6, Teil 3: Feuerstein brennen (Vintage Story: ab 1000 °C in der Feuerstelle)
        ItemIds.Flint => (ItemIds.CalcinedFlint, 1000, 13),
        _ when Content.RoastFishes.Fry(new ItemStack(id, 1)) is { } fish => fish,
        _ => GrowBags.Steam(id) ?? WaterlifeItems.Fry(id) ?? Content.EpochPack.Fire(id) ?? (0, 0, 0), // Krebs, Muscheln, Froschschenkel
    };

    /// <summary>Dasselbe für einen Stapel: Bei einem ganzen Fisch zählt, wie groß er gefangen wurde (<see cref="Content.RoastFishes"/>).</summary>
    public static (ushort Output, double MeltPoint, double Seconds) Single(ItemStack input) => Content.RoastFishes.Fry(input) ?? Single(input.Id);

    /// <summary>
    /// So lange braucht ein Stück bei dieser Temperatur: Wie in Vintage Story geht es so vielmal schneller, wie das Feuer heißer ist als nötig
    /// (höchstens 30-fach); <paramref name="speed"/> ist, wie viel schneller ein Herd kocht als die Feuerstelle.
    /// </summary>
    public static double PieceSeconds(ushort id, double temperature, double speed = 1) => PieceSeconds(new ItemStack(id, 1), temperature, speed);

    public static double PieceSeconds(ItemStack input, double temperature, double speed = 1) =>
        Single(input) is { Output: not 0 } s ? s.Seconds / speed / System.Math.Clamp(System.Math.Floor(temperature / s.MeltPoint), 1, 30) : 0;
}
