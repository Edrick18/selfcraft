using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Kennungen des Pakets Travel (43): Heißluftballon, Schlittschuhe, Ski. Gegenstände 25200–25299, Rezepte 56900–57099, Proben 12400–12449. Blöcke 60422–60699 sind nur reserviert.</summary>
public static class TravelIds
{
    public const ushort FirstItem = 25200, EndItem = 25300;
    public const int FirstRecipe = 56900, Recipes = 200, FirstProbe = 12400;

    // ---------------- Ballon ----------------

    public const ushort Basket = FirstItem, Burner = FirstItem + 1, LinenEnvelope = FirstItem + 2, SilkEnvelope = FirstItem + 3, Sandbag = FirstItem + 4, Anchor = FirstItem + 5;

    // ---------------- an den Füßen ----------------

    public const ushort BoneSkates = FirstItem + 10, IronSkates = FirstItem + 11, WoodSkis = FirstItem + 12, WoodSkisSkins = FirstItem + 13, SteelSkis = FirstItem + 14, SteelSkisSkins = FirstItem + 15,
        Poles = FirstItem + 16, Skins = FirstItem + 17, LastItem = Skins;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsEnvelope(ushort id) => id is LinenEnvelope or SilkEnvelope;

    public static bool IsBalloonPart(ushort id) => id is >= Basket and <= Anchor;

    public static bool IsSkates(ushort id) => id is BoneSkates or IronSkates;

    public static bool IsSkis(ushort id) => id is >= WoodSkis and <= SteelSkisSkins;

    /// <summary>Wird an den Füßen getragen und gleitet.</summary>
    public static bool IsGear(ushort id) => id is >= BoneSkates and <= SteelSkisSkins;

    /// <summary>Sind Steigfelle aufgezogen?</summary>
    public static bool HasSkins(ushort id) => id is WoodSkisSkins or SteelSkisSkins;

    /// <summary>Dieselben Ski mit Fellen oder ohne.</summary>
    public static ushort Swapped(ushort id) => id switch { WoodSkis => WoodSkisSkins, WoodSkisSkins => WoodSkis, SteelSkis => SteelSkisSkins, SteelSkisSkins => SteelSkis, _ => id };

    public static bool IsSteel(ushort id) => id is IronSkates or SteelSkis or SteelSkisSkins;

    /// <summary>Das Feld an den Füßen, in dem Schlittschuhe und Ski liegen.</summary>
    public const int FeetSlot = 6;
}
