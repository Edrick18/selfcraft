using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Koch-Plan, Schritt 4: Pasteten (nach Vintage Story: Teigboden, vier Schichten Füllung, Deckel wahlweise) und Rührkuchen (eigene
/// Ergänzung: 2 Mehl, 1 Ei, 1 Milch, 2 Obst). Beides entsteht auf dem Brotbrett, backt im Lehmbackofen und wird auf dem Brett mit dem
/// Messer in vier Stücke geschnitten. Jede Zutat bringt ihre Gruppe mit. Werte vorläufig.
/// </summary>
public static class Pies
{
    /// <summary>Felder des Brotbretts: unten Teig oder Mehl, darüber die Schichten beziehungsweise Ei und Obst.</summary>
    public const int BaseSlot = 0, FirstLayer = 1, Layers = 4, PerLayer = 2;

    public const int CakeEggSlot = 1, CakeFruitSlot = 3;

    public const int BaseDough = 2, CakeFlour = 2, Pieces = 4;

    /// <summary>Was ein Teig im Boden oder Deckel zählt.</summary>
    public const float DoughSatiety = 200;

    /// <summary>
    /// <see cref="ItemStack.Extra"/>: vier Füllungen zu je 6 Bit (beim Kuchen zwei Obstsorten), darüber der Deckel, darüber der
    /// Backfortschritt einer rohen Pastete in <see cref="BakeSteps"/> Stufen.
    /// </summary>
    public const int LidFlag = 1 << 24;

    /// <summary>Wahlweise eine Portion Zucker im Rührkuchen (Paket Pantry): ihr Feld auf dem Brett und ihr Merkmal in <see cref="ItemStack.Extra"/>.</summary>
    public const int CakeSugarSlot = 2, SugarFlag = 1 << 12;

    private const int CodeBits = 6, CodeMask = (1 << CodeBits) - 1, StepShift = 25, ContentMask = (1 << StepShift) - 1;
    public const int BakeSteps = 63;

    private enum Kind : byte { Meat, Vegetable, Fruit, Egg, Dairy, Fish, Butter }

    private readonly record struct Filling(ushort Id, string Name, Kind Kind, float Satiety, FoodGroup Food);

    /// <summary>Was in eine Pastete darf; jede Füllung bringt so viel wie dieselbe Zutat im Kochtopf. Die Reihenfolge steckt in Spielständen: nur anhängen, höchstens 63.</summary>
    private static readonly Filling[] List =
    [
        new(ItemIds.RawMeat, "Fleisch", Kind.Meat, 420, FoodGroup.Protein),
        new(ItemIds.CookedMeat, "Braten", Kind.Meat, 420, FoodGroup.Protein),
        new(ItemIds.RawPoultry, "Geflügel", Kind.Meat, 375, FoodGroup.Protein),
        new(ItemIds.CookedPoultry, "Brathähnchen", Kind.Meat, 375, FoodGroup.Protein),
        new(ItemIds.Egg, "Ei", Kind.Egg, 200, FoodGroup.Protein),
        new(ItemIds.CookedEgg, "Spiegelei", Kind.Egg, 200, FoodGroup.Protein),
        new(ItemIds.Cheese, "Käse", Kind.Dairy, Dairy.CheesePotSatiety, FoodGroup.Dairy),
        new(ItemIds.Quark, "Quark", Kind.Dairy, Dairy.QuarkSatiety, FoodGroup.Dairy),
        new(ItemIds.Carrot, "Möhre", Kind.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Onion, "Zwiebel", Kind.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Turnip, "Rübe", Kind.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.Cabbage, "Kohl", Kind.Vegetable, 450, FoodGroup.Vegetable),
        new(ItemIds.Parsnip, "Pastinake", Kind.Vegetable, 150, FoodGroup.Vegetable),
        new(ItemIds.PumpkinSlice, "Kürbis", Kind.Vegetable, 180, FoodGroup.Vegetable),
        new(ItemIds.Fennel, "Fenchel", Kind.Vegetable, 60, FoodGroup.Vegetable),
        new(ItemIds.Cassava, "Maniok", Kind.Vegetable, 120, FoodGroup.Vegetable),
        // wie im Kochtopf: Sojabohnen und Erdnüsse zählen für das Gericht als Gemüse, für die Ernährung als Eiweiß
        new(ItemIds.Soybean, "Sojabohnen", Kind.Vegetable, 240, FoodGroup.Protein),
        new(ItemIds.Peanut, "Erdnüsse", Kind.Vegetable, 210, FoodGroup.Protein),
        new(ItemIds.Berries, "Beeren", Kind.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.PineappleSlice, "Ananas", Kind.Fruit, 120, FoodGroup.Fruit),
        new(ItemIds.RawFillet, "Fisch", Kind.Fish, FishItems.PotSatiety, FoodGroup.Protein),
        new(ItemIds.FriedFillet, "Bratfisch", Kind.Fish, FishItems.PotSatiety, FoodGroup.Protein),
        new(ItemIds.Cranberries, "Moosbeeren", Kind.Fruit, 90, FoodGroup.Fruit),
        // Obstbäume (Content/Orchard). Genau diese 12, dahinter steht der Blauschimmel: Kommt eine Sorte dazu, bekommt sie ganz unten eine eigene Zeile
        .. Selfcraft.Core.Content.Orchard.OrchardItems.InPot.Take(12).Select(f => new Filling(f.Id, f.Name, f.Vegetable ? Kind.Vegetable : Kind.Fruit, f.Satiety,
            f.Vegetable ? FoodGroup.Vegetable : FoodGroup.Fruit)),
        new(global::Selfcraft.Core.Content.Forage.ForageIds.BlueCheese, "Blauschimmelkäse", Kind.Dairy, 300, FoodGroup.Dairy),
        new(global::Selfcraft.Core.Content.Orchard.OrchardItems.SaguaroFruit, "Saguarofrüchte", Kind.Fruit, global::Selfcraft.Core.Content.Orchard.OrchardItems.SaguaroInDish, FoodGroup.Fruit),
        new(MeadowItems.Butter, "Butter", Kind.Butter, MeadowItems.ButterSatiety, FoodGroup.Dairy),
        new(global::Selfcraft.Core.Content.DyeingIds.MulberryFruit, "Maulbeeren", Kind.Fruit, 60, FoodGroup.Fruit), // Paket Dyeing
    ];

    private static int CodeOf(ushort id)
    {
        id = BerryItems.InFood(id); // jede Beere
        if (MeadowItems.IsButter(id)) id = MeadowItems.Butter;
        for (int i = 0; i < List.Length; i++)
            if (List[i].Id == id) return i + 1;
        return 0;
    }

    public static bool IsFilling(ushort id) => CodeOf(id) > 0;

    /// <summary>Was eine Füllung je Stück bringt; null = gehört nicht in die Pastete.</summary>
    public static FoodInfo? Value(ushort id) => CodeOf(id) is var code and > 0 ? new FoodInfo(List[code - 1].Satiety, List[code - 1].Food) : null;

    public static bool IsCakeFruit(ushort id) => CodeOf(id) is var code and > 0 && List[code - 1].Kind == Kind.Fruit;

    public static bool IsRaw(ushort id) => id is ItemIds.RawPie or ItemIds.RawCake;
    public static bool IsWhole(ushort id) => id is ItemIds.Pie or ItemIds.Cake;
    public static bool IsSlice(ushort id) => id is ItemIds.PieSlice or ItemIds.CakeSlice;

    /// <summary>Roh, ganz gebacken oder als Stück.</summary>
    public static bool IsBake(ushort id) => IsRaw(id) || IsWhole(id) || IsSlice(id);

    public static bool IsCake(ushort id) => id is ItemIds.RawCake or ItemIds.Cake or ItemIds.CakeSlice;

    public static ushort Baked(ushort raw) => raw == ItemIds.RawCake ? ItemIds.Cake : ItemIds.Pie;
    public static ushort SliceOf(ushort whole) => whole == ItemIds.Cake ? ItemIds.CakeSlice : ItemIds.PieSlice;
    private static ushort WholeOf(ushort slice) => slice == ItemIds.CakeSlice ? ItemIds.Cake : ItemIds.Pie;

    /// <summary>Füllung und Deckel ohne den Backfortschritt.</summary>
    public static int Content(ItemStack s) => s.Extra & ContentMask;

    public static int Step(ItemStack s) => s.Extra >> StepShift;

    public static ItemStack WithStep(ItemStack s, int step) => s with { Extra = Content(s) | (step << StepShift) };

    public static bool HasLid(ItemStack s) => !IsCake(s.Id) && (s.Extra & LidFlag) != 0;

    public static int PieExtra(IEnumerable<ushort> layers, bool lid)
    {
        int extra = 0, at = 0;
        foreach (ushort id in layers.Take(Layers)) extra |= CodeOf(id) << (at++ * CodeBits);
        return extra | (lid ? LidFlag : 0);
    }

    public static int CakeExtra(ushort fruit, ushort other) => CodeOf(fruit) | (CodeOf(other) << CodeBits);

    public static bool IsSweetened(ItemStack s) => IsCake(s.Id) && (s.Extra & SugarFlag) != 0;

    private static List<Filling> Parts(ItemStack s)
    {
        var parts = new List<Filling>(Layers);
        for (int i = 0; i < (IsCake(s.Id) ? 2 : Layers); i++)
            if ((s.Extra >> (i * CodeBits) & CodeMask) is var code and > 0 && code <= List.Length)
                parts.Add(List[code - 1]);
        return parts;
    }

    /// <summary>Die Füllungen in Lagen von unten nach oben (beim Kuchen die zwei Obstsorten).</summary>
    public static IReadOnlyList<ushort> Fillings(ItemStack s) => Parts(s).Select(f => f.Id).ToList();

    /// <summary>Was ein Stück (ein Viertel) bringt; für die ganze Pastete dasselbe je Stück.</summary>
    public static Cooking.Nourishment Nourishment(ItemStack food)
    {
        var groups = new float[ItemRegistry.FoodGroupCount];
        float satiety = 0;
        void Add(float value, FoodGroup group)
        {
            satiety += value / Pieces;
            groups[(int)group] += value / Pieces;
        }
        if (IsCake(food.Id))
        {
            foreach (var (id, count) in new[] { (ItemIds.Flour, CakeFlour), (ItemIds.Egg, 1), (ItemIds.BucketMilk, 1) })
            {
                var v = Cooking.Value(id)!;
                Add(v.Satiety * count, v.Group);
            }
            foreach (var f in Parts(food)) Add(f.Satiety, f.Food);
            if (IsSweetened(food)) Add(Selfcraft.Core.Content.PantryRules.SugarSatiety, FoodGroup.Fruit);
        }
        else
        {
            Add(DoughSatiety * (BaseDough + (HasLid(food) ? 1 : 0)), FoodGroup.Grain);
            foreach (var f in Parts(food)) Add(f.Satiety * PerLayer, f.Food);
        }
        return new(satiety, groups);
    }

    /// <summary>„Fleischpastete mit Möhre“, „Obstkuchen mit Beeren“, „Käsekuchen“, „Rührkuchen mit Ananas“, roh und als Stück ebenso.</summary>
    public static string Name(ItemStack food)
    {
        var parts = Parts(food);
        // Butter verfeinert nur: Welches Gebäck es ist, sagt der Rest
        bool All(Kind k) => parts.Any(p => p.Kind == k) && parts.All(p => p.Kind == k || p.Kind == Kind.Butter);
        string dish;
        IEnumerable<Filling> named = parts;
        if (IsCake(food.Id)) dish = IsSweetened(food) ? "Zuckerkuchen" : "Rührkuchen";
        else if (parts.Count > 0 && parts.All(p => p.Kind == Kind.Butter)) (dish, named) = ("Butterkuchen", []);
        else if (All(Kind.Fruit)) dish = "Obstkuchen";
        else if (All(Kind.Dairy)) (dish, named) = ("Käsekuchen", []);
        else if (All(Kind.Meat)) (dish, named) = ("Fleischpastete", []);
        else if (All(Kind.Vegetable)) dish = "Gemüsepastete";
        else if (All(Kind.Egg)) (dish, named) = ("Eierpastete", []);
        else if (parts.Any(p => p.Kind == Kind.Meat)) (dish, named) = ("Fleischpastete", parts.Where(p => p.Kind != Kind.Meat));
        else if (parts.Any(p => p.Kind == Kind.Fish)) (dish, named) = ("Fischpastete", parts.Where(p => p.Kind != Kind.Fish));
        else dish = "Pastete";

        var names = named.Select(p => p.Name).Distinct().ToList();
        string tail = names.Count switch
        {
            0 => "",
            1 => $" mit {names[0]}",
            _ => $" mit {string.Join(", ", names.Take(names.Count - 1))} und {names[^1]}",
        };
        string head = IsSlice(food.Id) ? "Stück " : !IsRaw(food.Id) ? "" : dish.EndsWith("kuchen") ? "Roher " : "Rohe ";
        return head + dish + tail;
    }

    /// <summary>Beschreibung im Inventar: Name, Wirkung je Stück und Frische.</summary>
    public static string Describe(ItemStack food, string fresh)
    {
        var n = Nourishment(food);
        string parts = string.Join(", ", ItemRegistry.FoodGroupNames.Select((name, i) => (name, value: n.Groups[i]))
            .Where(g => g.value > 0).Select(g => $"{g.name} {g.value:0}"));
        string tail = fresh.Length > 0 ? ", " + fresh : "";
        string effect = $"+{n.Satiety:0} Sättigung: {parts}{tail}";
        if (IsSlice(food.Id)) return $"{Name(food)} ({effect})";
        return $"{Name(food)} ({Pieces} Stücke, je {effect})";
    }

    // ---------------- Auf dem Brett ----------------

    /// <summary>Liegt unten etwas, das zu Pastete oder Kuchen gehört (und nicht zum belegten Brot)?</summary>
    public static bool OwnsBoard(ItemStack bottom) =>
        !bottom.IsEmpty && (Breads.IsDough(bottom.Id) || Breads.IsFlour(bottom.Id) || bottom.Id == ItemIds.RawCake || IsSlice(bottom.Id));

    /// <summary>Zahl der fertigen Füllschichten auf dem Teigboden.</summary>
    public static int LayerCount(IReadOnlyList<ItemStack> slots)
    {
        int n = 0;
        for (int i = FirstLayer; i < FirstLayer + Layers; i++)
            if (!slots[i].IsEmpty && slots[i].Count >= PerLayer && IsFilling(slots[i].Id)) n++;
        return n;
    }

    /// <summary>Verfällt wie die älteste Zutat; 0 = noch keine hat einen Zeitpunkt.</summary>
    public static int OldestDate(IEnumerable<ItemStack> used)
    {
        var dated = used.Where(s => !s.IsEmpty && s.Data > 0).Select(s => s.Data).ToList();
        return dated.Count > 0 ? dated.Min() : 0;
    }

    /// <summary>
    /// Was beim Nehmen (oder Abbauen) vom Brett herunterkommt: eine volle Pastete als rohe Pastete, ein fertiger Kuchenteig, die
    /// angeschnittenen Stücke (unangeschnitten die ganze Pastete) und sonst die Zutaten einzeln zurück.
    /// </summary>
    public static (ItemStack Food, List<ItemStack> Leftovers) Compose(IReadOnlyList<ItemStack> slots)
    {
        var bottom = slots[BaseSlot];
        var all = slots.Where(s => !s.IsEmpty).ToList();
        if (Breads.IsDough(bottom.Id) && bottom.Count >= BaseDough && LayerCount(slots) == Layers)
        {
            var layers = Enumerable.Range(FirstLayer, Layers).Select(i => slots[i].Id);
            int extra = PieExtra(layers, lid: bottom.Count > BaseDough);
            return (new ItemStack(ItemIds.RawPie, 1, OldestDate(all), extra), []);
        }
        if (bottom.Id == ItemIds.RawCake) return (bottom, all.Skip(1).ToList());
        if (IsSlice(bottom.Id))
        {
            var food = bottom.Count >= Pieces ? new ItemStack(WholeOf(bottom.Id), 1, bottom.Data, bottom.Extra) : bottom;
            return (food, all.Skip(1).ToList());
        }
        return (default, all);
    }
}
