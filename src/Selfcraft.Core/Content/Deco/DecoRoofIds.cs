using System.Collections.Generic;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bauen und Deko: die farbigen Dachziegel (Vintage Story: <c>shingle-*</c>, ohne Rot, das schon <see cref="ItemIds.RoofTile"/> ist) und die rohen
/// aus rotem Ton und Feuerton. Gefärbt wird wie bei den Ziegeln: im Bienenkorbofen je nach Ton und offenen Klappen, in der Brenngrube wird
/// roter wie blauer Ton rot.
/// </summary>
public static class DecoRoofIds
{
    public const int ItemBase = 24080;

    public const ushort RawRed = ItemBase, RawFire = ItemBase + 1;

    public const ushort TileBlack = ItemBase + 2, TileBrown = ItemBase + 3, TileCream = ItemBase + 4, TileFire = ItemBase + 5, TileGray = ItemBase + 6,
        TileOrange = ItemBase + 7, TileTan = ItemBase + 8;

    public static readonly ushort[] Raw = [RawRed, RawFire];

    /// <summary>In der Reihenfolge der Dacharten <see cref="RoofKind.TileBlack"/> bis <see cref="RoofKind.TileTan"/>.</summary>
    public static readonly ushort[] Colored = [TileBlack, TileBrown, TileCream, TileFire, TileGray, TileOrange, TileTan];

    public static readonly ushort[] All = [.. Raw, .. Colored];

    public static bool IsItem(ushort id) => id >= RawRed && id <= TileTan;

    /// <summary>Alle gebrannten und rohen Dachziegel, auch die beiden des Spiels.</summary>
    public static bool IsRoofTile(ushort id) => id is ItemIds.RawRoofTile or ItemIds.RoofTile || IsItem(id);

    /// <summary>Ein Liter Wasser im Fass lässt so viele Dachstücke in <see cref="AgeHours"/> Stunden verwittern.</summary>
    public const int AgedPerLiter = 4;

    public const double AgeHours = 48;

    /// <summary>Strohdach verwittert im Wasserfass (für <see cref="Barrels.All"/>). In Vintage Story steht altes Stroh nur in Ruinen.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, Roofs.Slope(RoofKind.Thatch), AgedPerLiter, 0, Roofs.Slope(RoofKind.AgedThatch), AgedPerLiter, Hours: AgeHours),
        new(ItemIds.WaterLiquid, Roofs.Ridge(RoofKind.Thatch), AgedPerLiter, 0, Roofs.Ridge(RoofKind.AgedThatch), AgedPerLiter, Hours: AgeHours),
    ];

    /// <summary>Was in der Brenngrube aus einem rohen Dachziegel wird, sonst 0.</summary>
    public static ushort Fired(ushort raw) => raw switch { RawRed => ItemIds.RoofTile, RawFire => TileFire, _ => 0 };

    /// <summary>Was der Bienenkorbofen bei so vielen offenen Klappen (0 bis 3) aus einem rohen Dachziegel macht, sonst 0.</summary>
    public static ushort BeehiveFired(ushort raw, int open) => raw switch
    {
        ItemIds.RawRoofTile => open switch { 0 => TileCream, 1 => TileGray, _ => TileBlack }, // Klinker gibt es bei Dachziegeln nicht
        RawRed => open switch { 0 => TileTan, 1 => TileOrange, 2 => ItemIds.RoofTile, _ => TileBrown },
        RawFire => TileFire,
        _ => 0,
    };

    /// <summary>Aus rotem Ton geformt wird aus dem rohen Dachziegel der rote (dieselbe Vorlage).</summary>
    public static ItemStack ByClay(ItemStack made, WorkKind kind) => made.Id == ItemIds.RawRoofTile && kind == WorkKind.RedClay ? made with { Id = RawRed } : made;
}
