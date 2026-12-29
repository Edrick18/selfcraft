using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Eine Eissorte: woraus sie außer Milch besteht.</summary>
/// <param name="Fruit">Das Obst darin; 0: nur Honig.</param>
/// <param name="FruitCount">So viel Obst je Schüssel.</param>
/// <param name="Combs">So viele Honigwaben je Schüssel.</param>
public sealed record IceSort(string Key, string Name, ushort Fruit, int FruitCount, int Combs);

/// <summary>
/// Speiseeis: Milch, Honig und Obst werden in der Schüssel zur weichen Masse gerührt. Durchfrieren kann sie nur in der Gefriertruhe
/// (<see cref="Stainless"/>), draußen schmilzt das Eis wieder. Bei Hitze erfrischt es. Beide Gegenstände zählen in <see cref="ItemStack.Extra"/>, wie weit
/// es ist: die Masse, wie viel schon gefroren ist, das Eis, wie viel schon geschmolzen ist (jeweils bis <see cref="Whole"/>). Zahlen vorläufig (Claude).
/// </summary>
public static class IceCream
{
    public static readonly IceSort[] Sorts =
    [
        new("berry", "Beeren", ItemIds.Berries, 2, 1),
        new("grape", "Trauben", ItemIds.Grapes, 2, 1),
        new("pineapple", "Ananas", ItemIds.PineappleSlice, 2, 1),
        new("honey", "Honig", 0, 0, 2),
    ];

    /// <summary>Zahl der Sorten; sie steht fest, weil die Kennungen daran hängen.</summary>
    public const int SortCount = 4;

    public static IEnumerable<ushort> Mixes => Enumerable.Range(ItemIds.IceMix0, SortCount).Select(i => (ushort)i);
    public static IEnumerable<ushort> Ices => Enumerable.Range(ItemIds.IceCream0, SortCount).Select(i => (ushort)i);

    public static bool IsMix(ushort id) => id >= ItemIds.IceMix0 && id < ItemIds.IceMix0 + SortCount;
    public static bool IsIce(ushort id) => id >= ItemIds.IceCream0 && id < ItemIds.IceCream0 + SortCount;
    public static bool Is(ushort id) => IsMix(id) || IsIce(id);

    public static int SortOf(ushort id) => IsIce(id) ? id - ItemIds.IceCream0 : id - ItemIds.IceMix0;

    /// <summary>Milch je Schüssel, in Litern; der Eimer bleibt mit dem Rest liegen.</summary>
    public const int MilkLiters = 1;

    // ---------------- Frieren und Schmelzen ----------------

    public const int Whole = 10000;

    /// <summary>Gefriert ab dieser Temperatur in der Truhe; bei der vollen Kälte der Truhe dauert es so viele Spielstunden, sonst länger.</summary>
    public const double FreezesBelow = -6, FreezeHours = 4;

    /// <summary>Über dem Gefrierpunkt schmilzt es, bei <see cref="Heat.Ambient"/> in so vielen Spielstunden, in der Sommerhitze schneller.</summary>
    public const double MeltHours = 3;

    /// <summary>Was bei dieser Temperatur nach so vielen Spielminuten daraus geworden ist; frieren kann es nur in der Gefriertruhe.</summary>
    public static ItemStack After(ItemStack s, double temperature, bool freezer, double minutes)
    {
        if (s.IsEmpty || !Is(s.Id) || minutes <= 0) return s;
        double hours = minutes / 60;
        double frozen = temperature > 0 ? -temperature / Heat.Ambient * hours / MeltHours
            : freezer && temperature <= FreezesBelow ? temperature / Stainless.FreezerTemperature * hours / FreezeHours : 0;
        if (frozen == 0) return s;
        bool ice = IsIce(s.Id);
        int step = (int)System.Math.Clamp(System.Math.Round(frozen * Whole), -Whole, Whole);
        int at = s.Extra + (ice ? -step : step);
        if (at <= 0) return s.Extra == 0 ? s : s with { Extra = 0 };
        if (at < Whole) return s with { Extra = at };
        return Clays.Like(s, new ItemStack((ushort)((ice ? ItemIds.IceMix0 : ItemIds.IceCream0) + SortOf(s.Id)), s.Count)); // geschmolzene Masse ist so frisch wie neu gerührte
    }

    /// <summary>Anteil in Hundertsteln, wie ihn der Name zeigt.</summary>
    public static int Percent(ItemStack s) => s.Extra * 100 / Whole;

    /// <summary>Sieht man in der Hand, dass sich etwas getan hat (andere Sorte Gegenstand oder ein neues Zwanzigstel)?</summary>
    public static bool Shows(ItemStack before, ItemStack after) => before.Id != after.Id || Percent(before) / 5 != Percent(after) / 5;

    // ---------------- Essen ----------------

    /// <summary>Sättigung aus der Milch und je Honigwabe; das Obst zählt wie roh gegessen.</summary>
    public const float MilkSatiety = Dairy.MilkSatiety, CombSatiety = 40;

    /// <summary>
    /// Ab dieser gefühlten Temperatur erfrischt ein Eis, so viele Spielsekunden lang; solange zehrt man mit diesem Anteil. Wer nicht schwitzt, dem kühlt
    /// es nur den Bauch: um so viel sinkt die Körpertemperatur, wenn es ohnehin kalt ist.
    /// </summary>
    public const double HotFrom = 25, RefreshSeconds = 300, RefreshedHunger = 0.6, ChillyBelow = 5, Chill = 0.4;

    /// <summary>Hunger beim Erfrischtsein und Text dazu.</summary>
    public static bool Refreshes(double felt) => felt >= HotFrom;

    private static float FruitSatiety(IceSort s) => s.Fruit == 0 ? 0 : s.FruitCount * ItemRegistry.Get(s.Fruit).Food!.Satiety;

    /// <summary>Was die Schüssel bringt: die Milch als Milch, das Obst als Obst; der Honig macht nur satt.</summary>
    public static Cooking.Nourishment Nourishment(ItemStack ice)
    {
        var sort = Sorts[SortOf(ice.Id)];
        var groups = new float[ItemRegistry.FoodGroupCount];
        groups[(int)FoodGroup.Dairy] = MilkSatiety;
        groups[(int)FoodGroup.Fruit] = FruitSatiety(sort);
        return new(MilkSatiety + groups[(int)FoodGroup.Fruit] + sort.Combs * CombSatiety, groups);
    }

    // ---------------- Gegenstände, Rezepte, Texte ----------------

    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < SortCount; i++)
            yield return new((ushort)(ItemIds.IceMix0 + i), $"ice_mix_{Sorts[i].Key}", $"Eismasse mit {Sorts[i].Name}", Modern.IconTile((ushort)(ItemIds.IceMix0 + i)),
                new FoodInfo(MilkSatiety, FoodGroup.Dairy));
        for (int i = 0; i < SortCount; i++)
            yield return new((ushort)(ItemIds.IceCream0 + i), $"ice_cream_{Sorts[i].Key}", $"{IceName(i)}", Modern.IconTile((ushort)(ItemIds.IceCream0 + i)),
                new FoodInfo(MilkSatiety, FoodGroup.Dairy));
    }

    private static string IceName(int sort) => Sorts[sort].Name switch { "Beeren" => "Beereneis", "Trauben" => "Traubeneis", "Ananas" => "Ananaseis", var n => $"{n}eis" };

    internal static IEnumerable<Recipe> Recipes(int first)
    {
        for (int i = 0; i < SortCount; i++)
        {
            var s = Sorts[i];
            (ushort Item, int Count)[] parts = s.Fruit == 0
                ? [(ItemIds.Honeycomb, s.Combs), (ItemIds.BucketMilk, 1), (ItemIds.Bowl, 1)]
                : [(s.Fruit, s.FruitCount), (ItemIds.Honeycomb, s.Combs), (ItemIds.BucketMilk, 1), (ItemIds.Bowl, 1)];
            yield return new(first + i, new ItemStack((ushort)(ItemIds.IceMix0 + i), 1), [.. parts.Select(p => p.Item)])
                { Shape = s.Fruit == 0 ? "##/_#" : "##/##", Amounts = [.. parts.Select(p => p.Count)] };
        }
    }

    /// <summary>
    /// Was vom Eimer liegen bleibt, wenn ein Rezept einen vollen als Zutat nimmt: Eismasse und Teig verbrauchen nur <see cref="MilkLiters"/>, also einen
    /// Liter Milch oder Wasser. Leer für alles andere.
    /// </summary>
    public static ItemStack Remainder(ItemStack used) =>
        used.Id == Content.Explore.ExploreIds.GliderPlan ? used // der Bauplan bleibt liegen (Content/Explore)
        : !used.IsEmpty && Barrels.LiquidIn(used.Id) != 0 ? Barrels.Left(used, Barrels.LitersIn(used) - MilkLiters) : ItemStack.Empty;

    internal static IEnumerable<ProcessRecipe> Processes()
    {
        for (int i = 0; i < SortCount; i++)
            yield return new ProcessRecipe(ContainerKind.Freezer, (ushort)(ItemIds.IceMix0 + i), (ushort)(ItemIds.IceCream0 + i),
                Note: $"Friert in {FreezeHours:0} Spielstunden durch, wenn die Truhe {Stainless.Degrees(Stainless.FreezerTemperature)} hat. Draußen schmilzt das Eis wieder.");
    }

    /// <summary>Name mit Zustand: „Beereneis (gefroren, +330 Sättigung: …)“.</summary>
    public static string Describe(ItemStack s, string fresh)
    {
        var n = Nourishment(s);
        string parts = string.Join(", ", ItemRegistry.FoodGroupNames.Select((name, i) => (name, value: n.Groups[i])).Where(g => g.value > 0).Select(g => $"{g.name} {g.value:0}"));
        int percent = Percent(s);
        string state = IsIce(s.Id) ? percent == 0 ? "gefroren" : $"zu {percent} % geschmolzen" : percent == 0 ? "weich" : $"zu {percent} % gefroren";
        return $"{ItemRegistry.Get(s.Id).Name} ({state}, +{n.Satiety:0} Sättigung: {parts}{(fresh.Length > 0 ? ", " + fresh : "")})";
    }

    internal static string Help(ushort id) => IsMix(id)
        ? $"{MilkLiters} l Milch, Honig{(Sorts[SortOf(id)].Fruit == 0 ? "" : " und Obst")}, in der Schüssel verrührt. In der Gefriertruhe wird daraus Speiseeis"
        : IsIce(id) ? $"Eismasse, in der Gefriertruhe durchgefroren. Schmilzt draußen; ab {HotFrom:0} °C erfrischt es, dann wird man eine Weile langsamer hungrig"
        : "";
}
