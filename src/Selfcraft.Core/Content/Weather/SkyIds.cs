using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen der Gruppe „Himmel“ im Paket Weather: Sandsturm, Ebbe und Flut, Sterne. Blöcke 17130 bis 17199, Gegenstände 22100 bis 22199, Rezepte 12100 bis 12199.
/// </summary>
public static class SkyIds
{
    public const ushort FirstBlock = BlockIds.ContentFrom + (int)ContentId.Weather * ContentPacks.BlocksPerPack + 130;
    public const ushort FirstItem = ItemIds.SecondRowFrom + (int)ContentId.Weather * ContentPacks.ItemsPerPack + 100;
    public const int FirstRecipe = 12100;

    /// <summary>Angewehter Sand: eine dünne Lage, an Wänden zwei.</summary>
    public const ushort Drift = FirstBlock, DeepDrift = FirstBlock + 1;

    /// <summary>Was die Ebbe freilegt: Häufchen des Wattwurms, Herzmuscheln, Spülsaum. Sie stehen im Wasser wie die Miesmuscheln.</summary>
    public const ushort LugCast = FirstBlock + 2, Cockles = FirstBlock + 3, Wrack = FirstBlock + 4;

    /// <summary>Fernrohr auf Stativ und fertige Sternkarte, je vier Richtungen.</summary>
    public const ushort Telescope = FirstBlock + 5, StarMap = FirstBlock + 9, End = FirstBlock + 13;

    public const ushort Broom = FirstItem, SandGoggles = FirstItem + 2, Lugworm = FirstItem + 3, BlankChart = FirstItem + 4;

    public static bool IsDrift(ushort id) => id is Drift or DeepDrift;
    public static bool IsFlotsam(ushort id) => id is >= LugCast and <= Wrack;
    public static bool IsTelescope(ushort id) => id is >= Telescope and < Telescope + 4;
    public static bool IsStarMap(ushort id) => id is >= StarMap and < StarMap + 4;
    public static bool IsBlock(ushort id) => id is >= FirstBlock and < End;

    /// <summary>Grundkennung eines gerichteten Blocks, 0 für alles andere.</summary>
    public static ushort FacingBase(ushort id) => IsTelescope(id) ? Telescope : IsStarMap(id) ? StarMap : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block der Gruppe.</summary>
    public static ushort ItemOf(ushort id) => FacingBase(id) is var first and not 0 ? first : id == DeepDrift ? Drift : id;
}
