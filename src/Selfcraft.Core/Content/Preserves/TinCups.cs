using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>
/// Blechbecher (<see cref="PreserveIds.TinCup"/>): Leer ist er ein eigener Gegenstand. Gefüllt bleibt es dasselbe Getränk wie im Tonbecher, und
/// <see cref="ItemStack.Hue"/> trägt <see cref="Mark"/>, wie bei den Töpfen aus Metall (<see cref="Cookware"/>). Ausgetrunken kommt der Blechbecher zurück.
/// </summary>
public static class TinCups
{
    /// <summary>Die Zahl im Farbfeld, hinter den Tonfarben und Töpfen (<see cref="World.ClayHue.TinCup"/>). Steckt in Spielständen.</summary>
    public const byte Mark = (byte)World.ClayHue.TinCup;

    /// <summary>Ein leerer Becher, gleich woraus.</summary>
    public static bool IsEmptyCup(ushort id) => id is ItemIds.Cup or PreserveIds.TinCup;

    private static bool HoldsDrink(ushort id) => Drinks.ByCup(id) is not null || Healing.Of(id)?.Leftover == ItemIds.Cup;

    /// <summary>Ein Getränk, Tee oder Trank im Blechbecher?</summary>
    public static bool IsFull(ItemStack s) => s.Hue == Mark && HoldsDrink(s.Id);

    /// <summary>Wird aus <paramref name="from"/> ein Becher gefüllt oder geleert, bleibt das Blech; alles andere kommt unverändert zurück.</summary>
    public static ItemStack Like(ItemStack from, ItemStack result) =>
        from.Id != PreserveIds.TinCup && !IsFull(from) ? result
        : result.Id == ItemIds.Cup ? result with { Id = PreserveIds.TinCup, Hue = 0 }
        : HoldsDrink(result.Id) ? result with { Hue = Mark } : result;
}
