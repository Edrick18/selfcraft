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
}

/// <summary>
/// Kochen wie in Vintage Story (Vintage-Treue 1): Einzelnes gart auf der Feuerstelle, sobald es heiß genug ist; Mahlzeiten entstehen im
/// Kochtopf, der im Feld „Garen“ der Feuerstelle steht. Jedes belegte Feld des Topfes ist eine Zutat, die Stückzahl je Feld ist die Zahl der
/// Portionen (in allen Feldern gleich, höchstens 6); Milch, Wasser und Honig kommen im Eimer dazu (<see cref="LitersFor"/>). Gegessen wird
/// aus der Schüssel, und nur so viel, bis man satt ist (<see cref="Cooking.EatFrom"/>); aufheben lässt es sich im Steintopf (Cooking.Crocks.cs).
/// Jede Zutat bringt ihren Wert aus der Vorratsliste in ihre eigene Nährstoffgruppe, die Sättigung ist die Summe; die Mahlzeit merkt sich
/// ihre Zutaten in <see cref="ItemStack.Extra"/>. Werte vorläufig.
/// </summary>
public static partial class Cooking
{
    public const int PotSlots = 4, MaxServings = 6;

    /// <summary>Mindesttemperatur und Mindestzeit (Sekunden) für den Kochtopf.</summary>
    public const double PotMinTemperature = 100, PotMinSeconds = 40;

    /// <summary>Ab so vielen verschiedenen Gruppen in einer Speise gibt es mehr Ernährung.</summary>
    public const int BalancedGroups = 3;
    public const float BalancedBonus = 1.1f;

    public static readonly string[] MealNames = ["Fleischeintopf", "Gemüseeintopf", "Brei", "Rührei", "Heilkräutertee", "Suppe", "Marmelade"];

    /// <summary>
    /// Der Heilkräutertee (Kupferzeit, siehe <see cref="HealingHerbs"/>): je Becher <see cref="TeaHerbsPerCup"/> Heilkräuter (Schafgarbe, Lavendel
    /// oder Süßholz, beliebig gemischt) und ein Liter Wasser aus dem Eimer in den vier Feldern unter dem Topf; er zieht ab <see cref="PotMinTemperature"/> °C
    /// in <see cref="TeaSeconds"/> plus <see cref="TeaSecondsPerCup"/> Sekunden je Becher (vorläufig). Der Kochtopf mit Tee (Portionen wie beim Eintopf in
    /// <see cref="ItemStack.Data"/>) verdirbt nach <see cref="ShelfLifeDays"/> (drei Tage wie Saft im Becher; verdorben bleibt der Topf);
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
        _ => (ushort)(ItemIds.PotMeal0 + (int)k),
    };

    public static ushort BowlMeal(MealKind k) => k switch
    {
        MealKind.HerbTea => ItemIds.HerbTea,
        MealKind.Soup => ItemIds.BowlSoup,
        MealKind.Jam => ItemIds.BowlJam,
        _ => (ushort)(ItemIds.BowlMeal0 + (int)k),
    };

    public static bool IsPotMeal(ushort id) => id is >= ItemIds.PotMeal0 and < ItemIds.PotMeal0 + 4 or ItemIds.HerbTeaPot or ItemIds.PotSoup or ItemIds.PotJam;
    public static bool IsBowlMeal(ushort id) => id is >= ItemIds.BowlMeal0 and < ItemIds.BowlMeal0 + 4 or ItemIds.BowlSoup or ItemIds.BowlJam;

    /// <summary>Mahlzeit im Kochtopf, im Steintopf oder in der Schüssel.</summary>
    public static bool IsMeal(ushort id) => IsPotMeal(id) || IsBowlMeal(id) || IsCrockMeal(id);

    public static MealKind MealOf(ushort id) => id switch
    {
        ItemIds.HerbTeaPot => MealKind.HerbTea,
        ItemIds.PotSoup or ItemIds.BowlSoup => MealKind.Soup,
        ItemIds.PotJam or ItemIds.BowlJam => MealKind.Jam,
        _ when IsCrockMeal(id) => (MealKind)(id - (IsSealed(id) ? ItemIds.SealedCrock0 : ItemIds.CrockMeal0)),
        _ => (MealKind)(IsPotMeal(id) ? id - ItemIds.PotMeal0 : id - ItemIds.BowlMeal0),
    };

    /// <summary>Womit man aus diesem Kochtopf oder Steintopf schöpft: Mahlzeiten in die Schüssel, Tee in den Tonbecher.</summary>
    public static ushort ServingVessel(ushort pot) => pot == ItemIds.HerbTeaPot ? ItemIds.Cup : ItemIds.Bowl;

    /// <summary>Gefäße, die man in das Feld „Garen“ der Feuerstelle stellt; ihr Inhalt liegt dann in den vier Feldern darunter.</summary>
    public static bool IsFireVessel(ushort id) => id is ItemIds.Crucible or ItemIds.CrucibleMolten or ItemIds.CookingPot || IsPotMeal(id);

    /// <summary>Sättigung und Gruppe einer Mahlzeit ohne Zutatenliste (aus Spielständen davor).</summary>
    public static FoodInfo Serving(MealKind k) => k switch
    {
        MealKind.MeatStew => new FoodInfo(650, FoodGroup.Protein),
        MealKind.VegetableStew => new FoodInfo(350, FoodGroup.Vegetable),
        MealKind.Porridge => new FoodInfo(450, FoodGroup.Grain),
        MealKind.HerbTea => new FoodInfo(0, FoodGroup.Vegetable), // Tee nährt nicht; wird nie gegessen
        MealKind.Soup => new FoodInfo(300, FoodGroup.Vegetable),
        MealKind.Jam => new FoodInfo(300, FoodGroup.Fruit),
        _ => new FoodInfo(400, FoodGroup.Protein),
    };

    /// <summary>
    /// So viele Tage bleibt eine Mahlzeit frisch (Vintage Story: Eintöpfe und Suppe 6, Brei und Rührei 4, Marmelade 45); der Tee drei wie Saft im
    /// Becher (vorläufig, von Claude gesetzt).
    /// </summary>
    public static double ShelfLifeDays(MealKind k) => k switch
    {
        MealKind.HerbTea => 3,
        MealKind.MeatStew or MealKind.VegetableStew or MealKind.Soup => 6,
        MealKind.Jam => 45,
        _ => 4,
    };

    internal static IEnumerable<ItemDef> MealDefs()
    {
        string[] keys = ["meat_stew", "vegetable_stew", "porridge", "scrambled_eggs"];
        // Kennungen in Reihenfolge: erst die vier Töpfe, dann die vier Schüsseln
        for (int i = 0; i < 4; i++)
            yield return new ItemDef(PotMeal((MealKind)i), "pot_" + keys[i], "Kochtopf mit " + MealNames[i], BlockRegistry.TilePotMeal, Stack: 1);
        for (int i = 0; i < 4; i++)
            yield return new ItemDef(BowlMeal((MealKind)i), "bowl_" + keys[i], "Schüssel mit " + MealNames[i], BlockRegistry.TileBowlMeal, Serving((MealKind)i), Stack: 1);
    }

    // ---------------- Zutaten ----------------

    private enum Group : byte { None, Meat, Vegetable, Grain, Egg, Fruit, Dairy, Sweet }

    /// <summary>
    /// Eine Zutat: <paramref name="Dish"/> bestimmt, welches Gericht entsteht; <paramref name="Satiety"/> und <paramref name="Food"/>, was
    /// sie darin bringt (nie weniger als allein gegessen oder gebraten).
    /// </summary>
    private readonly record struct Stock(ushort Id, string Name, Group Dish, float Satiety, FoodGroup Food);

    /// <summary>Vorratsliste. Die Reihenfolge steckt in Spielständen (<see cref="Mix"/>): nur anhängen, nie umstellen, höchstens 63.</summary>
    private static readonly Stock[] Pantry =
    [
        new(ItemIds.RawMeat, "Fleisch", Group.Meat, 300, FoodGroup.Protein),
        new(ItemIds.RawPoultry, "Geflügel", Group.Meat, 250, FoodGroup.Protein),
        new(ItemIds.Carrot, "Möhre", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Onion, "Zwiebel", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Turnip, "Rübe", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Cabbage, "Kohl", Group.Vegetable, 300, FoodGroup.Vegetable),
        new(ItemIds.Parsnip, "Pastinake", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Cassava, "Maniok", Group.Vegetable, 150, FoodGroup.Vegetable), // Vintage-Treue 8, Teil 3
        new(ItemIds.PumpkinSlice, "Kürbis", Group.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Fennel, "Fenchel", Group.Vegetable, 150, FoodGroup.Vegetable),
        // Vintage-Treue 7: Sojabohnen und Erdnüsse zählen für das Gericht als Gemüse, für die Ernährung als Eiweiß (wie in Vintage Story)
        new(ItemIds.Soybean, "Sojabohnen", Group.Vegetable, 150, FoodGroup.Protein),
        new(ItemIds.Peanut, "Erdnüsse", Group.Vegetable, 160, FoodGroup.Protein),
        new(ItemIds.Wheat, "Dinkel", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Rye, "Roggen", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Amaranth, "Amaranth", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Sunflower, "Sonnenblumenkerne", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Rice, "Reis", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Flour, "Mehl", Group.Grain, 200, FoodGroup.Grain),
        new(ItemIds.Egg, "Ei", Group.Egg, 170, FoodGroup.Protein),
        new(ItemIds.Berries, "Beeren", Group.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.PineappleSlice, "Ananas", Group.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.BucketMilk, "Milch", Group.Dairy, Dairy.MilkSatiety, FoodGroup.Dairy),
        new(ItemIds.Quark, "Quark", Group.Dairy, Dairy.QuarkSatiety, FoodGroup.Dairy),
        new(ItemIds.Cheese, "Käse", Group.Dairy, Dairy.CheeseSatiety, FoodGroup.Dairy),
        new(ItemIds.RawFillet, "Fisch", Group.Meat, FishItems.FriedSatiety, FoodGroup.Protein),
        new(ItemIds.CuredMeat, "Pökelfleisch", Group.Meat, 300, FoodGroup.Protein), // Vorrat: Eintopf im Winter
        new(ItemIds.CuredFish, "Pökelfisch", Group.Meat, FishItems.FriedSatiety, FoodGroup.Protein),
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
    ];

    /// <summary>Was der Honig je Portion Marmelade bringt (vorläufig).</summary>
    public const float HoneySatiety = 100;

    private static int CodeOf(ushort id)
    {
        for (int i = 0; i < Pantry.Length; i++)
            if (Pantry[i].Id == id) return i + 1;
        return 0;
    }

    private static Group GroupOf(ushort id) => CodeOf(id) is var code and > 0 ? Pantry[code - 1].Dish : Group.None;

    /// <summary>Was eine Zutat je Portion im Gericht bringt; null = gehört nicht in den Topf.</summary>
    public static FoodInfo? Value(ushort id) => CodeOf(id) is var code and > 0 ? new FoodInfo(Pantry[code - 1].Satiety, Pantry[code - 1].Food) : null;

    /// <summary>Darf in den Kochtopf (Zutaten der Mahlzeiten, dazu Heilkräuter und der Wassereimer für Tee und Suppe, Rohfell für Leim).</summary>
    public static bool IsIngredient(ushort id) => CodeOf(id) > 0 || IsTeaPart(id) || id == ItemIds.Hide; // Rohfell: Hautleim

    /// <summary>Gehört zum Tee: ein Heilkraut oder ein Eimer Wasser.</summary>
    public static bool IsTeaPart(ushort id) => HealingHerbs.IsHerb(id) || id == ItemIds.BucketWater;

    /// <summary>Ein Eimer, aus dem der Topf seinen Teil nimmt (<see cref="LitersFor"/>): Milch, Wasser für Suppe und Tee, Honig für Marmelade; er stapelt sich nie.</summary>
    public static bool IsPotBucket(ushort id) => id is ItemIds.BucketMilk or ItemIds.BucketWater or ItemIds.BucketHoney;

    /// <summary>So viele Liter nimmt der Topf für diese Portionen aus dem Eimer: je Portion einen, vom Honig einen für zwei (aufgerundet).</summary>
    public static int LitersFor(ushort bucket, int servings) => bucket == ItemIds.BucketHoney ? (servings + 1) / 2 : servings;

    /// <summary>Reicht der Inhalt dieses Eimers für so viele Portionen? Meerwasser taugt für nichts im Topf.</summary>
    public static bool BucketServes(ItemStack bucket, int servings) =>
        IsPotBucket(bucket.Id) && !Larder.IsSeaWater(bucket) && Barrels.LitersIn(bucket) >= LitersFor(bucket.Id, servings);

    /// <summary>Wie viele Portionen ein gemerktes Rezept (Zutaten aus dem Topf, mit Stückzahlen) ergibt: die Stückzahl der festen Zutaten, beim Tee die Kräuter je Becher.</summary>
    public static int RecipeServings(IEnumerable<ItemStack> recipe)
    {
        var stacks = recipe.Where(s => !s.IsEmpty && !IsPotBucket(s.Id)).ToList();
        if (stacks.Any(s => HealingHerbs.IsHerb(s.Id))) return stacks.Where(s => HealingHerbs.IsHerb(s.Id)).Sum(s => s.Count) / TeaHerbsPerCup;
        return stacks.FirstOrDefault().Count;
    }

    private const int MixBits = 6, MixMask = (1 << MixBits) - 1;

    /// <summary>Die Zutaten einer Portion als Zahl für <see cref="ItemStack.Extra"/>; die Reihenfolge der Felder spielt keine Rolle.</summary>
    public static int Mix(IEnumerable<ushort> ingredients) => Mix(ingredients.Select(CodeOf));

    /// <summary>Dasselbe aus dem Topf selbst: Die Honigsorte geht mit in die Marmelade.</summary>
    private static int Mix(List<ItemStack> filled) => Mix(filled.Select(s => Honey.SortOf(s) is > 0 and var sort ? SortsAt + sort : CodeOf(s.Id)));

    /// <summary>Die Namen der Vorratsliste in ihrer Reihenfolge; die Nummer in Spielständen ist der Platz + 1.</summary>
    public static IReadOnlyList<string> PantryNames => [.. Pantry.Select(p => p.Name)];

    /// <summary>Wo in der Vorratsliste die Honigsorten anfangen; zwischen ihnen und dem „Honig“ darf anderes stehen.</summary>
    private static readonly int SortsAt = System.Array.FindIndex(Pantry, p => p.Name == Honey.Name(1));

    /// <summary>Welcher Honig in dieser Marmelade ist (<see cref="Honey"/>).</summary>
    public static int HoneyIn(ItemStack jam)
    {
        for (int i = 0; i < PotSlots; i++)
            if ((jam.Extra >> i * MixBits & MixMask) - SortsAt is > 0 and < Honey.Kinds and var sort) return sort;
        return Honey.Meadow;
    }

    private static int Mix(IEnumerable<int> codes)
    {
        int mix = 0, at = 0;
        foreach (int code in codes.Where(c => c > 0).Order().Take(PotSlots))
            mix |= code << (at++ * MixBits);
        return mix;
    }

    /// <summary>Die Zutaten aus <see cref="Mix"/> zurück.</summary>
    public static IReadOnlyList<ushort> Ingredients(int mix)
    {
        var list = new List<ushort>(PotSlots);
        for (int i = 0; i < PotSlots; i++)
            if ((mix >> (i * MixBits) & MixMask) is var code and > 0 && code <= Pantry.Length)
                list.Add(Pantry[code - 1].Id);
        return list;
    }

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
        /// <summary>Kein Essen, sondern ein Werkstoff (Hautleim): Er kommt neben den Topf, und der Topf bleibt stehen.</summary>
        public ItemStack Product { get; init; }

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
        if (filled.Any(s => s.Id == ItemIds.Hide)) return EvaluateGlue(filled, maxServings);
        if (filled.Any(s => HealingHerbs.IsHerb(s.Id))) return EvaluateTea(filled, maxServings);
        bool water = filled.Any(s => s.Id == ItemIds.BucketWater), honey = filled.Any(s => s.Id == ItemIds.BucketHoney);
        // Was im Eimer steckt, zählt nicht mit den Stückzahlen, sondern in Litern
        var solid = filled.Where(s => !IsPotBucket(s.Id)).ToList();
        if (solid.Count == 0)
            return new(null, 0, 0, water ? "Zum Wasser fehlt Gemüse für Suppe oder Heilkräuter für Tee." : honey ? "Zum Honig fehlt Obst." : "Milch allein wird keine Mahlzeit.");
        int servings = solid[0].Count;
        if (solid.Any(s => s.Count != servings)) return new(null, 0, 0, "Jedes Feld braucht gleich viele Stück.");
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        foreach (var s in filled)
            if (IsPotBucket(s.Id) && !BucketServes(s, servings))
                return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {LitersFor(s.Id, servings)} l {Barrels.LiquidName(Barrels.LiquidIn(s.Id))}.");
        if (water || honey)
        {
            string problem = water ? SoupProblem(filled) : JamProblem(filled);
            if (problem.Length > 0) return new(null, 0, 0, problem);
            return new(water ? MealKind.Soup : MealKind.Jam, servings, CookSeconds(filled, servings), "", Mix(filled));
        }
        int Count(Group g) => filled.Count(s => GroupOf(s.Id) == g);
        bool AtMostOne(params Group[] gs) => gs.All(g => Count(g) <= 1);
        bool Only(params Group[] gs) => filled.All(s => gs.Contains(GroupOf(s.Id)));

        MealKind? meal = null;
        if (Count(Group.Meat) >= 2 && Only(Group.Meat, Group.Vegetable, Group.Egg, Group.Grain, Group.Dairy) && AtMostOne(Group.Egg, Group.Grain, Group.Dairy))
            meal = MealKind.MeatStew;
        else if (Count(Group.Egg) >= 2 && Only(Group.Egg, Group.Vegetable, Group.Meat, Group.Dairy) && AtMostOne(Group.Meat, Group.Dairy))
            meal = MealKind.ScrambledEggs;
        else if (Count(Group.Grain) >= 2 && Only(Group.Grain, Group.Fruit, Group.Vegetable, Group.Dairy) && AtMostOne(Group.Fruit, Group.Vegetable, Group.Dairy))
            meal = MealKind.Porridge;
        else if (Count(Group.Vegetable) >= 2 && Only(Group.Vegetable, Group.Egg, Group.Grain, Group.Dairy) && AtMostOne(Group.Egg, Group.Grain, Group.Dairy))
            meal = MealKind.VegetableStew;
        if (meal is null)
            return new(null, 0, 0, Only(Group.Fruit) ? "Zum Obst fehlt ein Eimer Honig für Marmelade." : Only(Group.Vegetable) ? "Für Suppe fehlt ein Eimer Wasser, für Eintopf ein zweites Feld Gemüse."
                : "Daraus wird keine Mahlzeit.");
        return new(meal, servings, CookSeconds(filled, servings), "", Mix(filled.Select(s => s.Id)));
    }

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
        if (filled.Count(s => s.Id == ItemIds.BucketHoney) > 1) return "Nur ein Eimer Honig.";
        if (filled.Any(s => GroupOf(s.Id) is not (Group.Fruit or Group.Sweet))) return "In die Marmelade gehören nur Obst und Honig.";
        return filled.Count(s => GroupOf(s.Id) == Group.Fruit) < 2 ? "Marmelade braucht zwei Felder Obst." : "";
    }

    /// <summary>Tee: Heilkräuter (je Becher zwei) und ein Eimer Wasser (ein Liter je Becher), sonst nichts im Topf.</summary>
    private static PotResult EvaluateTea(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => !IsTeaPart(s.Id))) return new(null, 0, 0, "Heilkräuter und Wasser gehören nur zusammen in den Tee.");
        var buckets = filled.Where(s => s.Id == ItemIds.BucketWater).ToList();
        int herbs = filled.Where(s => HealingHerbs.IsHerb(s.Id)).Sum(s => s.Count);
        if (buckets.Count == 0) return new(null, 0, 0, "Für den Tee fehlt ein Eimer Wasser.");
        if (buckets.Count > 1) return new(null, 0, 0, "Nur ein Eimer Wasser.");
        if (herbs % TeaHerbsPerCup != 0) return new(null, 0, 0, $"Je Becher {TeaHerbsPerCup} Heilkräuter.");
        int servings = herbs / TeaHerbsPerCup;
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        if (Barrels.LitersIn(buckets[0]) < servings) return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {servings} l Wasser.");
        return new(MealKind.HerbTea, servings, TeaSeconds + TeaSecondsPerCup * servings, "");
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
        return (WithServings(pot, Servings(pot) - 1), new ItemStack(BowlMeal(k), 1, pot.Data & ~7, k == MealKind.HerbTea ? 0 : pot.Extra));
    }

    /// <summary>Derselbe Topf mit so vielen Portionen; ohne eine einzige bleibt das leere Gefäß.</summary>
    private static ItemStack WithServings(ItemStack pot, int servings) =>
        servings <= 0 ? new ItemStack(IsCrockMeal(pot.Id) ? ItemIds.Crock : ItemIds.CookingPot, 1) : pot with { Data = (pot.Data & ~7) | servings };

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
            satiety += stock.Satiety;
            groups[(int)stock.Food] += stock.Satiety;
        }
        if (HasBread(s))
        {
            satiety += Baking.SliceSatiety;
            groups[(int)FoodGroup.Grain] += Baking.SliceSatiety;
        }
        if (groups.Count(g => g > 0) >= BalancedGroups)
            for (int i = 0; i < groups.Length; i++) groups[i] *= BalancedBonus;
        return EatenOf(s) is var eaten and > 0 ? Share(new(satiety, groups), Bites - eaten) : new(satiety, groups);
    }

    /// <summary>Koch-Plan, Schritt 3: liegt bei diesem Eintopf eine Scheibe Brot?</summary>
    private static bool HasBread(ItemStack s) => IsBowlMeal(s.Id) && (s.Extra & Sandwiches.BreadFlag) != 0;

    private static bool IsFish(ushort id) => id is ItemIds.RawFillet or ItemIds.CuredFish or ItemIds.RawCrab or ItemIds.RawMussel;

    /// <summary>Name mit den Zutaten, etwa „Fleischeintopf mit Möhre und Zwiebel“.</summary>
    public static string DishName(ItemStack meal)
    {
        var k = MealOf(meal.Id);
        // Was das Gericht schon im Namen trägt (Fleisch im Fleischeintopf, Eier im Rührei), wird nicht noch einmal genannt
        var meats = Ingredients(meal.Extra).Where(id => GroupOf(id) == Group.Meat).ToList();
        bool fish = k == MealKind.MeatStew && meats.Count > 0 && meats.All(IsFish); // nur Fisch: Fischeintopf
        var names = Ingredients(meal.Extra).Select(id => Pantry[CodeOf(id) - 1])
            .Where(i => i.Dish != Group.Sweet && !(k == MealKind.MeatStew && i.Dish == Group.Meat && (fish || !IsFish(i.Id))) && !(k == MealKind.ScrambledEggs && i.Dish == Group.Egg))
            .Select(i => i.Name).Distinct().ToList();
        if (HasBread(meal)) names.Add("Brot");
        string dish = fish ? "Fischeintopf" : MealNames[(int)k], of = k == MealKind.Jam ? "aus" : "mit"; // Marmelade aus Beeren
        string honey = k == MealKind.Jam && HoneyIn(meal) is > 0 and var sort ? " mit " + Honey.Name(sort) : "";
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
            return $"Kochtopf mit {MealNames[(int)MealKind.HerbTea]} ({Servings(meal)} Portionen{(fresh.Length > 0 ? ", " + fresh : "")}; mit dem leeren Tonbecher schöpfen)";
        var n = NourishmentOf(meal);
        string parts = string.Join(", ", ItemRegistry.FoodGroupNames.Select((name, i) => (name, value: n.Groups[i]))
            .Where(g => g.value > 0).Select(g => $"{g.name} {g.value:0}"));
        string tail = fresh.Length > 0 ? ", " + fresh : "";
        if (HoldsServings(meal.Id))
        {
            string vessel = IsPotMeal(meal.Id) ? "Kochtopf" : IsSealed(meal.Id) ? "Versiegelter Steintopf" : "Steintopf";
            int left = Servings(meal);
            return $"{vessel} mit {DishName(meal)} ({left} {(left == 1 ? "Portion" : "Portionen")}, je +{n.Satiety:0} Sättigung: {parts}{tail})";
        }
        string rest = EatenOf(meal) is var eaten and > 0 ? $"noch {100 - eaten * 100 / Bites} %, " : "";
        return $"Schüssel mit {DishName(meal)} ({rest}+{n.Satiety:0} Sättigung: {parts}{tail})";
    }

    // ---------------- Einzelnes auf der Feuerstelle ----------------

    /// <summary>
    /// Was auf der Feuerstelle aus einem Stück wird, ab welcher Temperatur und wie lange (Vintage Story: Fleisch ab 150 °C, 30 s).
    /// Der ganze Stapel gart zusammen. Id 0 = lässt sich nicht garen.
    /// </summary>
    /// <summary>So viele Stück geben auf der Feuerstelle eines (Kalk 2 : 1 wie in Vintage Story, Pyrit ebenso, sonst 1 : 1).</summary>
    public static int InputPer(ushort id) => id is ItemIds.Lime or ItemIds.Pyrite ? 2 : 1;

    public static (ushort Output, double MeltPoint, double Seconds) Single(ushort id) => id switch
    {
        ItemIds.RawMeat => (ItemIds.CookedMeat, 150, 30),
        ItemIds.RawPoultry => (ItemIds.CookedPoultry, 150, 30),
        ItemIds.RawFillet => (ItemIds.FriedFillet, 150, 20),
        ItemIds.Dough => (ItemIds.Bread, 160, 40),
        // Abweichung von Vintage Story (vorläufig): Körner rösten und Eier einzeln garen gab es hier schon vorher
        ItemIds.Wheat => (ItemIds.RoastedGrain, 150, 30),
        ItemIds.Egg => (ItemIds.CookedEgg, 150, 15),
        // Vintage-Treue 7, Teil 4b: Branntkalk wie in Vintage Story aus 2 gemahlenem Kalk bei 825 °C (vorher aus dem Kalksteinblock)
        ItemIds.Lime => (ItemIds.Quicklime, 825, 40),
        // Vintage-Treue 6, Teil 3: Feuerstein brennen (Vintage Story: ab 1000 °C in der Feuerstelle)
        ItemIds.Flint => (ItemIds.CalcinedFlint, 1000, 40),
        ItemIds.WoodAsh => (ItemIds.Potash, 600, 20),
        ItemIds.Pyrite => (ItemIds.Sulfur, 550, 30), // Rösten: Der Schwefel geht heraus, ein Holzfeuer reicht (vorläufig, Claude)
        _ => WaterlifeItems.Fry(id) ?? (0, 0, 0), // Krebs, Muscheln, Froschschenkel
    };
}
