using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Koch-Plan, Schritt 3: belegte Brote vom Brotbrett. Auf das Brett kommt eine Scheibe, darauf bis zu drei Beläge oder das Rührei aus der
/// Schüssel; mit einer zweiten Scheibe wird ein Sandwich daraus, ohne sie ein belegtes Brot. Jeder Belag bringt seine eigene Gruppe mit.
/// Was belegt ist, steht in <see cref="ItemStack.Extra"/>. Werte vorläufig.
/// </summary>
public static class Sandwiches
{
    /// <summary>Felder des Brotbretts: unten die Scheibe, drei Beläge, oben der Deckel.</summary>
    public const int BaseSlot = 0, FirstTopping = 1, MaxToppings = 3, TopSlot = 4, Slots = 5;

    public const float MaxSatiety = 1080;

    /// <summary>So viele Kacheln für Beläge hat der Atlas, dahinter eine fürs Rührei; spätere Beläge bringen ihre eigene mit.</summary>
    public const int ToppingCount = 17;

    /// <summary>In <see cref="ItemStack.Extra"/> einer Schüssel mit Eintopf: eine Scheibe Brot ist dabei (über den vier Zutaten).</summary>
    public const int BreadFlag = 1 << 24;

    /// <summary>In <see cref="ItemStack.Extra"/> eines belegten Brots: Belag ist das Rührei, darunter stehen dessen Zutaten.</summary>
    private const int EggFlag = 1 << 30, EggMask = BreadFlag - 1;

    private const int CodeBits = 6, CodeMask = (1 << CodeBits) - 1;

    private readonly record struct Topping(ushort Id, string Name, float Satiety, FoodGroup Food);

    /// <summary>Was fertig gegessen werden kann, darf aufs Brot. Die Reihenfolge steckt in Spielständen: nur anhängen, höchstens 63.</summary>
    private static readonly Topping[] List =
    [
        new(ItemIds.CookedMeat, "Braten", 280, FoodGroup.Protein),
        new(ItemIds.CookedPoultry, "Geflügel", 200, FoodGroup.Protein),
        new(ItemIds.Cheese, "Käse", Dairy.CheeseSatiety, FoodGroup.Dairy),
        new(ItemIds.Quark, "Quark", Dairy.QuarkSatiety, FoodGroup.Dairy),
        new(ItemIds.CookedEgg, "Spiegelei", 160, FoodGroup.Protein),
        new(ItemIds.Tallow, "Schmalz", 200, FoodGroup.Protein),
        new(ItemIds.Carrot, "Möhre", 150, FoodGroup.Vegetable),
        new(ItemIds.Onion, "Zwiebel", 150, FoodGroup.Vegetable),
        new(ItemIds.Turnip, "Rübe", 150, FoodGroup.Vegetable),
        new(ItemIds.Cabbage, "Kohl", 300, FoodGroup.Vegetable),
        new(ItemIds.Parsnip, "Pastinake", 150, FoodGroup.Vegetable),
        new(ItemIds.PumpkinSlice, "Kürbis", 150, FoodGroup.Vegetable),
        new(ItemIds.Fennel, "Fenchel", 150, FoodGroup.Vegetable),
        new(ItemIds.Peanut, "Erdnüsse", 160, FoodGroup.Protein),
        new(ItemIds.Berries, "Beeren", 120, FoodGroup.Fruit),
        new(ItemIds.PineappleSlice, "Ananas", 120, FoodGroup.Fruit),
        new(ItemIds.FriedFillet, "Fisch", FishItems.FriedSatiety, FoodGroup.Protein),
        // Vorrat: ohne eigene Kachel im Bereich der Beläge (ToppingTile)
        new(ItemIds.CuredMeat, "Pökelfleisch", LarderItems.CuredMeatSatiety, FoodGroup.Protein),
        new(ItemIds.CuredFish, "Pökelfisch", LarderItems.CuredFishSatiety, FoodGroup.Protein),
        new(ItemIds.Sauerkraut, "Sauerkraut", LarderItems.SauerkrautSatiety, FoodGroup.Vegetable),
        new(ItemIds.PickledVegetables, "Eingelegtes", LarderItems.PickledSatiety, FoodGroup.Vegetable),
        new(ItemIds.Cranberries, "Moosbeeren", 90, FoodGroup.Fruit),
        new(Content.Forage.ForageIds.BlueCheese, "Blauschimmelkäse", 200, FoodGroup.Dairy),
        // zweite Reihe (FareItems): sehen aus wie ihre Verwandten
        new(ItemIds.CuredPoultry, "Pökelgeflügel", FareItems.CuredPoultrySatiety, FoodGroup.Protein),
        new(ItemIds.CookedBushmeat, "Raubtierbraten", FareItems.CookedBushmeatSatiety, FoodGroup.Protein),
        new(ItemIds.CuredBushmeat, "Raubtierpökelfleisch", FareItems.CuredBushmeatSatiety, FoodGroup.Protein),
        new(ItemIds.PickledSoybeans, "Eingelegte Sojabohnen", FareItems.PickledSoySatiety, FoodGroup.Protein),
        new(MeadowItems.Butter, "Butter", MeadowItems.ButterSatiety, FoodGroup.Dairy),
        new(MeadowItems.SaltButter, "Salzbutter", MeadowItems.ButterSatiety, FoodGroup.Dairy),
        new(MeadowItems.HerbButter, "Kräuterbutter", MeadowItems.HerbButterSatiety, FoodGroup.Dairy),
        new(MeadowItems.HerbMeat, "Kräuterbraten", MeadowItems.HerbMeatSatiety, FoodGroup.Protein),
        new(MeadowItems.HerbPoultry, "Kräuterhähnchen", MeadowItems.HerbPoultrySatiety, FoodGroup.Protein),
        new(MeadowItems.HerbFish, "Kräuterfisch", MeadowItems.HerbFishSatiety, FoodGroup.Protein),
    ];

    private static int CodeOf(ushort id)
    {
        id = BerryItems.InFood(id); // jede Beere
        for (int i = 0; i < List.Length; i++)
            if (List[i].Id == id) return i + 1;
        return 0;
    }

    public static bool IsTopping(ushort id) => CodeOf(id) > 0;

    /// <summary>Kachel, mit der ein Belag auf dem Brett liegt, -1 = nichts zu sehen.</summary>
    public static int ToppingTile(ushort id) =>
        IsScrambled(id) ? BlockRegistry.TileTopping0 + ToppingCount
        : id == ItemIds.Cranberries ? ToppingTile(ItemIds.Berries) // sieht auf dem Brot aus wie jede Beere
        : id == ItemIds.CookedBushmeat ? ToppingTile(ItemIds.CookedMeat)
        : id is ItemIds.CuredPoultry or ItemIds.CuredBushmeat ? ToppingTile(ItemIds.CuredMeat)
        : id == ItemIds.PickledSoybeans ? ToppingTile(ItemIds.PickledVegetables)
        : id == Content.Forage.ForageIds.BlueCheese ? Content.ContentPacks.Of(Content.ContentId.Forage).FirstTile + Content.Forage.ForageArt.BluePaste
        : MeadowItems.PlainOf(id) is var plain and not 0 ? ToppingTile(plain) // Kräuterbraten sieht aus wie Braten
        : MeadowItems.IsButter(id) ? ItemRegistry.Get(id).Tile
        : CodeOf(id) is not (var code and > 0) ? -1 : code <= ToppingCount ? BlockRegistry.TileTopping0 + code - 1 : Larder.ToppingTile(id);

    /// <summary>Was ein Belag aufs Brot bringt; null = kein Belag.</summary>
    public static FoodInfo? Value(ushort id) => CodeOf(id) is var code and > 0 ? new FoodInfo(List[code - 1].Satiety, List[code - 1].Food) : null;

    public static bool IsScrambled(ushort id) => id == Cooking.BowlMeal(MealKind.ScrambledEggs);

    public static bool IsStewBowl(ushort id) => id == Cooking.BowlMeal(MealKind.MeatStew) || id == Cooking.BowlMeal(MealKind.VegetableStew) || id == ItemIds.BowlSoup;

    /// <summary>Belegtes Brot oder Sandwich.</summary>
    public static bool IsBreadFood(ushort id) => id is ItemIds.Sandwich or ItemIds.OpenBread;

    /// <summary>
    /// Was beim Nehmen (oder Abbauen) vom Brett herunterkommt: das fertige Brot (leer, wenn keine Scheibe unten liegt) und was nicht
    /// dazugehört, etwa Verdorbenes. Die Schüssel zum Rührei ist schon zurück beim Spieler und kommt nicht noch einmal.
    /// </summary>
    public static (ItemStack Food, List<ItemStack> Leftovers) Compose(IReadOnlyList<ItemStack> slots)
    {
        var rest = new List<ItemStack>();
        var used = new List<ItemStack>();
        bool based = slots[BaseSlot].Id == ItemIds.BreadSlice && !slots[BaseSlot].IsEmpty;
        int mix = 0, at = 0;
        ItemStack? egg = null;
        bool lid = false;
        for (int i = 0; i < Slots; i++)
        {
            var s = slots[i];
            if (s.IsEmpty || s.Id == ItemIds.Bowl) continue;
            if (based && i == BaseSlot) used.Add(s);
            else if (based && i == TopSlot && s.Id == ItemIds.BreadSlice) { used.Add(s); lid = true; }
            else if (based && i is >= FirstTopping and < TopSlot && IsScrambled(s.Id)) { used.Add(s); egg = s; }
            else if (based && i is >= FirstTopping and < TopSlot && IsTopping(s.Id)) { used.Add(s); mix |= CodeOf(s.Id) << (at++ * CodeBits); }
            else rest.Add(s);
        }
        if (!based) return (default, rest);
        if (mix == 0 && egg is null)
        {
            // nichts drauf: die Scheiben gehen zurück, wie sie sind
            rest.AddRange(used.Skip(1));
            return (used[0], rest);
        }
        var dated = used.Select(s => s.Data).Where(d => d > 0).ToList();
        int extra = egg is { } e ? EggFlag | (e.Extra & EggMask) : mix;
        return (new ItemStack(lid ? ItemIds.Sandwich : ItemIds.OpenBread, 1, dated.Count > 0 ? dated.Min() : 0, extra), rest);
    }

    /// <summary>Die Mischung des Rühreis auf diesem Brot (<see cref="Cooking.Ingredients"/>), 0 ohne Rührei.</summary>
    public static int EggMix(ItemStack food) => food.Id is ItemIds.Sandwich or ItemIds.OpenBread && (food.Extra & EggFlag) != 0 ? food.Extra & EggMask : 0;

    /// <summary>Die Beläge eines belegten Brots; beim Rührei seine Zutaten.</summary>
    private static IEnumerable<(float Satiety, FoodGroup Food)> Parts(int extra)
    {
        if ((extra & EggFlag) != 0)
        {
            var ingredients = Cooking.Ingredients(extra & EggMask);
            if (ingredients.Count == 0)
            {
                var plain = Cooking.Serving(MealKind.ScrambledEggs); // Rührei aus alten Ständen ohne Zutatenliste
                yield return (plain.Satiety, plain.Group);
            }
            float spice = ingredients.Any(MeadowItems.Seasons) ? 1 + MeadowItems.SeasonBonus : 1;
            foreach (ushort id in ingredients)
                if (Cooking.Value(id) is { } v) yield return (v.Satiety * spice, v.Group); // Kräuter bringen selbst nichts
            yield break;
        }
        for (int i = 0; i < MaxToppings; i++)
            if ((extra >> (i * CodeBits) & CodeMask) is var code and > 0 && code <= List.Length)
                yield return (List[code - 1].Satiety, List[code - 1].Food);
    }

    public static Cooking.Nourishment Nourishment(ItemStack food)
    {
        var groups = new float[ItemRegistry.FoodGroupCount];
        float satiety = Baking.SliceSatiety * (food.Id == ItemIds.Sandwich ? 2 : 1);
        groups[(int)FoodGroup.Grain] = satiety;
        foreach (var (value, group) in Parts(food.Extra))
        {
            satiety += value;
            groups[(int)group] += value;
        }
        return new(System.Math.Min(satiety, MaxSatiety), groups);
    }

    /// <summary>Name nach dem, was drauf ist: „Käsebrot“, „Fleisch-Käse-Sandwich mit Möhre“, „Rührei-Sandwich“.</summary>
    public static string Name(ItemStack food)
    {
        bool sandwich = food.Id == ItemIds.Sandwich;
        if ((food.Extra & EggFlag) != 0)
        {
            var egg = new ItemStack(Cooking.BowlMeal(MealKind.ScrambledEggs), 1, 0, food.Extra & EggMask);
            string tail = Cooking.DishName(egg)[Cooking.MealNames[(int)MealKind.ScrambledEggs].Length..]; // „ mit Käse und Möhre“
            return (sandwich ? "Rührei-Sandwich" : "Rührei-Brot") + tail;
        }
        var ids = new List<ushort>();
        for (int i = 0; i < MaxToppings; i++)
            if ((food.Extra >> (i * CodeBits) & CodeMask) is var code and > 0 && code <= List.Length)
                ids.Add(List[code - 1].Id);
        string head = sandwich ? "Sandwich" : "Brot";
        if (sandwich && ids.Contains(ItemIds.Cheese) && (ids.Contains(ItemIds.CookedMeat) || ids.Contains(ItemIds.CookedPoultry)))
        {
            head = "Fleisch-Käse-Sandwich";
            ids.Remove(ItemIds.Cheese);
            if (!ids.Remove(ItemIds.CookedMeat)) ids.Remove(ItemIds.CookedPoultry);
        }
        else if (!sandwich && ids.Count == 1)
        {
            if (ids[0] == ItemIds.Cheese) return "Käsebrot";
            if (ids[0] == ItemIds.Quark) return "Quarkbrot";
            if (ids[0] is MeadowItems.Butter or MeadowItems.SaltButter) return "Butterbrot";
            if (ids[0] == MeadowItems.HerbButter) return "Kräuterbutterbrot";
            if (ids[0] == ItemIds.Tallow) return "Schmalzbrot";
            if (ids[0] == ItemIds.FriedFillet) return "Fischbrot";
        }
        var names = ids.Select(id => List[CodeOf(id) - 1].Name).Distinct().ToList();
        return names.Count switch
        {
            0 => head,
            1 => $"{head} mit {names[0]}",
            _ => $"{head} mit {string.Join(", ", names.Take(names.Count - 1))} und {names[^1]}",
        };
    }

    /// <summary>Beschreibung im Inventar: Name, Wirkung und Frische.</summary>
    public static string Describe(ItemStack food, string fresh)
    {
        var n = Nourishment(food);
        string parts = string.Join(", ", ItemRegistry.FoodGroupNames.Select((name, i) => (name, value: n.Groups[i]))
            .Where(g => g.value > 0).Select(g => $"{g.name} {g.value:0}"));
        string tail = fresh.Length > 0 ? ", " + fresh : "";
        return $"{Name(food)} (+{n.Satiety:0} Sättigung: {parts}{tail})";
    }
}
