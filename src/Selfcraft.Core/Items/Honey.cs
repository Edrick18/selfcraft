using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Honigsorten (Entscheidung des Nutzers): Überwiegt in Reichweite eines Volks eine Pflanze, schmeckt sein Honig danach. Die Sorte steht als Zahl in
/// <see cref="ItemStack.Extra"/> von Wabe, Rähmchen, Eimer und Flüssigkeit, es bleibt also ein Gegenstand und jedes Rezept nimmt jede Sorte. Zusammengegossen
/// oder von gemischter Wiese ist es Wiesenhonig (0). Die Zahl steht in Spielständen: nur anhängen. Wirkungen vorläufig (Claude).
/// </summary>
public static class Honey
{
    public const int Meadow = 0, Heath = 1, Lavender = 2, Blossom = 3, Cornflower = 4, Kinds = 5;

    private static readonly string[] Names = ["Wiesenhonig", "Heidehonig", "Lavendelhonig", "Obstblütenhonig", "Kornblumenhonig"];

    /// <summary>Was eine Wabe roh gegessen sättigt.</summary>
    public const float CombSatiety = 300;

    /// <summary>
    /// Was eine Wabe oder eine Portion Marmelade zusätzlich tut: Wiesenhonig sättigt etwas mehr, Heidehonig wärmt, Lavendelhonig heilt ein wenig, von
    /// Obstblütenhonig zehrt man eine Weile, Kornblumenhonig macht nüchtern.
    /// </summary>
    public const float MeadowSatiety = 20, HeathWarmth = 0.5f, LavenderHeal = 1, LavenderSeconds = 30, BlossomSeconds = 60, CornflowerSobers = 0.25f;

    public static string Name(int sort) => Names[System.Math.Clamp(sort, 0, Kinds - 1)];

    public static string Effect(int sort) => sort switch
    {
        Heath => $"wärmt um {HeathWarmth:0.#} °C",
        Lavender => $"heilt {LavenderHeal:0.#} über {LavenderSeconds:0} s",
        Blossom => $"{BlossomSeconds:0} s lang langsamer hungrig",
        Cornflower => "macht nüchterner",
        _ => $"+{MeadowSatiety:0} Sättigung dazu",
    };

    /// <summary>Trägt dieses Ding eine Sorte? (Rähmchen tragen sie auch, siehe <see cref="Frame.Sort"/>.)</summary>
    public static bool Is(ushort id) => id is ItemIds.Honeycomb or ItemIds.HoneyLiquid or ItemIds.BucketHoney;

    /// <summary>Die Sorte, die in <see cref="ItemStack.Extra"/> steht; Unbekanntes und alles andere zählt als Wiesenhonig.</summary>
    public static int SortOf(ItemStack s) => s.Extra is > 0 and < Kinds && (Is(s.Id) || Frames.Is(s.Id)) ? s.Extra : Meadow;

    /// <summary>Dasselbe mit dieser Sorte; was kein Honig ist, bleibt, wie es ist.</summary>
    public static ItemStack With(ItemStack s, int sort) => Is(s.Id) ? s with { Extra = sort } : s;

    public static int Mixed(int a, int b) => a == b ? a : Meadow;

    /// <summary>Zu <paramref name="had"/> kommt etwas von <paramref name="more"/>: welche Sorte danach darin ist.</summary>
    public static int Poured(ItemStack had, ItemStack more) => had.IsEmpty || had.Id == ItemIds.Bucket ? SortOf(more) : Mixed(SortOf(had), SortOf(more));

    // ---------------- Woher ----------------

    /// <summary>Welche Sorte diese Pflanze gibt; 0 für jede andere Blume, −1, wenn die Bienen hier nichts holen. Beeren und Reben zählen nur für die Sorte, nicht als Blumen.</summary>
    public static int SortFrom(ushort plant) => plant switch
    {
        BlockIds.Heather => Heath,
        HealingHerbs.LavenderBlock => Lavender,
        DyeItems.Cornflower => Cornflower,
        BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.GrapeVine or BlockIds.GrapeVineRipe or BlockIds.PricklyPear => Blossom,
        _ when BerryBushes.Is(plant) => Blossom,
        _ => Bees.IsFlower(plant) ? Meadow : -1,
    };

    /// <summary>Die Sorte, die ein Volk hier sammelt: Eine Pflanze muss mehr als die Hälfte ausmachen, sonst ist es Wiesenhonig.</summary>
    public static int At(Func<int, int, int, ushort> block, BlockPos home)
    {
        Span<int> count = stackalloc int[Kinds];
        int all = 0;
        for (int dy = -Bees.RangeV; dy <= Bees.RangeV; dy++)
        for (int dz = -Bees.RangeH; dz <= Bees.RangeH; dz++)
        for (int dx = -Bees.RangeH; dx <= Bees.RangeH; dx++)
            if (SortFrom(block(home.X + dx, home.Y + dy, home.Z + dz)) is >= 0 and var sort) (count[sort], all) = (count[sort] + 1, all + 1);
        for (int sort = 1; sort < Kinds; sort++)
            if (count[sort] >= Bees.MinFlowers && count[sort] * 2 > all) return sort;
        return Meadow;
    }

    // ---------------- Anzeige ----------------

    /// <summary>„Honigwabe (Heidehonig, +70 Sättigung, Obst, wärmt um 0,5 °C)“, „Eimer mit Heidehonig“; null für alles andere.</summary>
    public static string? Describe(ItemStack s)
    {
        int sort = SortOf(s);
        return s.Id switch
        {
            ItemIds.Honeycomb => $"{ItemRegistry.Get(s.Id).Name} ({Name(sort)}, +{CombSatiety:0} Sättigung, {ItemRegistry.FoodGroupNames[(int)FoodGroup.Fruit]}, {Effect(sort)})",
            ItemIds.BucketHoney when sort > 0 => $"Eimer mit {Name(sort)}",
            ItemIds.HoneyLiquid when sort > 0 => $"{Name(sort)} (Liter)",
            _ => null,
        };
    }

    /// <summary>Name der Flüssigkeit in Fass, Tank oder Eimer: Honig einer Sorte mit ihrem Namen.</summary>
    public static string LiquidName(ItemStack s) =>
        SortOf(s) is > 0 and var sort ? Name(sort) : Barrels.LiquidName(Barrels.LiquidIn(s.Id) is not 0 and var inside ? inside : s.Id);
}
