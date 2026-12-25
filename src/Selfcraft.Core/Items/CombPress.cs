using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Honigwaben mit der Hand über einem stehenden Eimer auspressen: Waben in der Hand, auf den Eimer sehen, rechte Taste halten. Gibt genauso viel wie die
/// Obstpresse, dauert nur länger; so kommt man schon vor der Presse an Honig und Wachs. Zahlen vorläufig.
/// </summary>
public static class CombPress
{
    public const double Seconds = 6;
    public const int Strokes = 6;
    public const double Pause = Seconds / Strokes;

    /// <summary>So viele Waben gehen auf einmal hinein und geben einen Liter Honig.</summary>
    public const int Combs = Drinks.CombsPerLiter;

    /// <summary>Lassen sich diese Waben über dem stehenden Eimer auspressen? Er muss leer sein oder Honig enthalten, und ein Liter muss noch hineinpassen.</summary>
    public static bool Can(ItemStack held, ItemStack inside, bool ice) => held.Id == ItemIds.Honeycomb && held.Count >= Combs && !ice
        && (inside.IsEmpty || inside.Id == ItemIds.HoneyLiquid && inside.Count < Barrels.BucketLiters);

    /// <summary>Dasselbe für das Spiel: <paramref name="shown"/> ist, was der Server von dem Eimer zeigt.</summary>
    public static bool Can(ItemStack held, ushort block, IReadOnlyList<ItemStack>? shown) => block == BlockIds.StandingBucket
        && Can(held, shown is { Count: > 0 } ? shown[0] : ItemStack.Empty, shown is { Count: > IceVessels.BucketSlots });

    /// <summary>Was danach im Eimer ist, und das Wachs dazu. Verschiedene Sorten mischen sich wie überall.</summary>
    public static (ItemStack Honey, ItemStack Wax) Make(ItemStack combs, ItemStack inside) =>
        (Honey.With(new ItemStack(ItemIds.HoneyLiquid, (inside.IsEmpty ? 0 : inside.Count) + 1), Honey.Poured(inside, combs)), new ItemStack(ItemIds.Beeswax, Combs));

    public static IEnumerable<ProcessRecipe> Processes()
    {
        string how = $"Einen Holzeimer mit Umschalt und Rechtsklick auf den Boden stellen, mindestens {Combs} Waben in die Hand nehmen, auf den Eimer sehen und die rechte Maustaste halten. ";
        yield return new ProcessRecipe(ContainerKind.GroundStorage, ItemIds.Honeycomb, ItemIds.BucketHoney, Combs, 1, ItemIds.Bucket, how + $"{Combs} Waben geben einen Liter.",
            Place: "Über dem Eimer", Deed: "auspressen");
        yield return new ProcessRecipe(ContainerKind.GroundStorage, ItemIds.Honeycomb, ItemIds.Beeswax, 1, 1, ItemIds.Bucket, how + "Von jeder Wabe bleibt ein Stück Wachs in der Hand.",
            Place: "Über dem Eimer", Deed: "auspressen");
    }
}
