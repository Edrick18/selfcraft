using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Forage;

/// <summary>
/// Stinkköder (Vintage Story, fishingbait): im Kochtopf aus 1 l Wasser, einem Fenchel oder Süßholz und je Portion einem Grundstoff. Teig und
/// Fisch geben je Portion drei Köder, Fleisch und Geflügel vier, Raubtierfleisch drei. Kochzeit vorläufig (Claude).
/// </summary>
public static class StinkBait
{
    public const double Seconds = 20, SecondsPerServing = 8;

    public const int DoughYield = 3, MeatYield = 4, PoultryYield = 4, BushmeatYield = 3, FishYield = 3;

    /// <summary>Welcher Köder aus diesem Grundstoff wird und wie viele je Portion; null, wenn es keiner ist.</summary>
    public static (ushort Bait, int Yield)? Of(ushort baseId) => baseId switch
    {
        _ when Breads.IsDough(baseId) => (ForageIds.StinkDough, DoughYield),
        ItemIds.RawMeat or ItemIds.CookedMeat => (ForageIds.StinkMeat, MeatYield),
        ItemIds.RawPoultry or ItemIds.CookedPoultry => (ForageIds.StinkPoultry, PoultryYield),
        ItemIds.RawBushmeat or ItemIds.CookedBushmeat => (ForageIds.StinkBushmeat, BushmeatYield),
        ItemIds.RawFillet or ItemIds.FriedFillet => (ForageIds.StinkFish, FishYield),
        _ => null,
    };

    public static bool IsSpice(ushort id) => id is ItemIds.Fennel or ItemIds.Licorice;

    /// <summary>Ist es ein Stinkköder?</summary>
    public static bool Is(ushort id) => id >= ForageIds.StinkDough && id <= ForageIds.StinkFish;

    /// <summary>Wasser, Fenchel (oder Süßholz) und genau ein Grundstoff, sonst nichts: dann wird es ein Stinkköder, nicht Suppe oder Tee.</summary>
    public static bool Claims(IReadOnlyList<ItemStack> filled) =>
        filled.Count == 3 && filled.Any(s => s.Id == ItemIds.BucketWater) && filled.Any(s => IsSpice(s.Id)) && filled.Any(s => Of(s.Id) is not null);

    public static Cooking.PotResult Evaluate(IReadOnlyList<ItemStack> filled, int maxServings)
    {
        var bucket = filled.First(s => s.Id == ItemIds.BucketWater);
        var spice = filled.First(s => IsSpice(s.Id));
        var basis = filled.First(s => Of(s.Id) is not null);
        int servings = spice.Count;
        if (basis.Count != servings) return new(null, 0, 0, "Jedes Feld braucht gleich viele Stück.");
        if (servings > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Portionen.");
        if (Barrels.LitersIn(bucket) < servings) return new(null, 0, 0, $"Für {servings} Portionen braucht der Eimer {servings} l Wasser.");
        var (bait, yield) = Of(basis.Id)!.Value;
        return new(null, servings, Seconds + SecondsPerServing * servings, "") { Product = new ItemStack(bait, yield * servings) };
    }
}
