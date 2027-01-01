using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kochtöpfe aus Metall. Leer ist jeder ein eigener Gegenstand. Steht eine Mahlzeit darin, bleibt es derselbe Gegenstand wie beim Topf aus Ton, und
/// <see cref="ItemStack.Hue"/> sagt, woraus er ist: die Zahlen hinter den Tonfarben (<see cref="ClayHue"/>). Darum gibt <see cref="Clays.Like(ItemStack, ItemStack)"/>
/// den Topf beim Füllen und Leeren weiter wie eine Farbe. Alle Werte vorläufig (Entwurf von Claude).
/// </summary>
public static class Cookware
{
    /// <summary>Ein Topf: so viel schneller wird er heiß und gar, und so viel länger hält sich, was darin steht.</summary>
    public sealed record Pot(ushort Id, ClayHue Mark, string Name, double Speed, double Keeps);

    public static readonly Pot[] All =
    [
        new(VariantIds.CopperPot, ClayHue.CopperPot, "Kupfertopf", 1.25, 1), // Kupfer leitet die Hitze am besten
        new(VariantIds.IronPot, ClayHue.IronPot, "Gusseisentopf", 1.1, 1.5), // schwerer Deckel, hält warm
        new(VariantIds.PressurePot, ClayHue.PressurePot, "Schnellkochtopf", 2, 1.25), // unter Druck gart es heißer
    ];

    /// <summary>Jeder leere Kochtopf, auch der aus Ton.</summary>
    public static bool IsPot(ushort id) => id == ItemIds.CookingPot || VariantIds.IsPot(id);

    /// <summary>Der Topf zu diesem Stapel, leer oder gefüllt; null beim Topf aus Ton und allem anderen.</summary>
    public static Pot? Of(ItemStack s) =>
        VariantIds.IsPot(s.Id) ? All[s.Id - VariantIds.CopperPot]
        : s.Hue >= Clays.Hues && HoldsMeal(s.Id) ? Of((ClayHue)s.Hue) : null;

    public static Pot? Of(ClayHue mark) => (int)mark - Clays.Hues is >= 0 and var i && i < All.Length ? All[i] : null;

    public static bool IsMark(ClayHue hue) => (int)hue >= Clays.Hues;

    /// <summary>Was im Topf steht und dabei seinen Topf behält.</summary>
    private static bool HoldsMeal(ushort id) => Cooking.IsPotMeal(id) || id == ItemIds.HerbTeaPot;

    /// <summary>Derselbe Stapel in diesem Topf; was in keinen Topf gehört, bleibt.</summary>
    public static ItemStack In(ItemStack s, ClayHue mark) =>
        Of(mark) is not { } pot ? s : s.Id == ItemIds.CookingPot ? s with { Id = pot.Id, Hue = 0 } : HoldsMeal(s.Id) ? s with { Hue = (byte)mark } : s;

    public static double Speed(ItemStack s) => Of(s)?.Speed ?? 1;

    public static double Keeps(ItemStack s) => Of(s)?.Keeps ?? 1;
}
