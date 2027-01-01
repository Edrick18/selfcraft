using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Epochs (docs/BEREICHE.md: Blöcke 61000–61499, Gegenstände 28400–28799, Rezepte 50000–50999) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class EpochIds
{
    public const ushort First = 61000, End = 61500, FirstItem = 28400, EndItem = 28800;
    public const int FirstRecipe = 50000, Recipes = 1000, FirstProbe = 9800;

    // ---------------- Blöcke ----------------

    /// <summary>Förderband aus Gummi: Band, Rolle und die beiden Schrägen, je vier Richtungen (<see cref="BeltKind.Rubber"/>).</summary>
    public const ushort RubberBelt = First, RubberRoller = First + 4, RubberUp = First + 8, RubberDown = First + 12;

    /// <summary>Induktionsherd: vier Richtungen, dahinter dieselben eingeschaltet (<see cref="Stoves"/>).</summary>
    public const ushort Induction = First + 20, InductionOn = Induction + 4;

    // ---------------- Werkstoffe ----------------

    public const ushort RawRubber = FirstItem, RubberMix = FirstItem + 1, Rubber = FirstItem + 2;

    /// <summary>Schleifkorn aus Korund, Diamantstaub, Flussmittel aus Flussspat.</summary>
    public const ushort Grit = FirstItem + 3, DiamondDust = FirstItem + 4, Flux = FirstItem + 5;

    /// <summary>Was Winkelschleifer und Kernbohrer verbrauchen.</summary>
    public const ushort GrindingDisc = FirstItem + 6, DiamondDisc = FirstItem + 7, DiamondCrown = FirstItem + 8;

    /// <summary>Tiegelstahl: der Graphittiegel roh, gebrannt, beschickt und mit fertigem Manganstahl, dann das Blech.</summary>
    public const ushort RawCrucible = FirstItem + 9, Crucible = FirstItem + 10, FilledCrucible = FirstItem + 11, CastCrucible = FirstItem + 12, ManganesePlate = FirstItem + 13;

    public const ushort RawCeramic = FirstItem + 14, Ceramic = FirstItem + 15, WelderGlass = FirstItem + 16;

    /// <summary>Schutzgewebe und Funktionsstoff aus Kunstfaser.</summary>
    public const ushort Aramid = FirstItem + 17, Membrane = FirstItem + 18;

    public const ushort BatteryPack = FirstItem + 19;

    public const int Materials = 20;

    // ---------------- Elektrowerkzeuge ----------------

    public const ushort Spade = FirstItem + 30, Brushcutter = FirstItem + 31, HedgeTrimmer = FirstItem + 32, Grinder = FirstItem + 33, Driver = FirstItem + 34, CoreDrill = FirstItem + 35;

    public const int Tools = 6;

    // ---------------- Rüstung ----------------

    /// <summary>Teile der drei Rüstungen (<c>ArmorParts</c>): je Rüstung acht Felder, dahinter die drei Visiere.</summary>
    public const ushort Armor = FirstItem + 50;

    public const int ArmorCount = 3 * 8 + 3;

    // ---------------- Kleidung ----------------

    /// <summary>Moderne Kleider (<see cref="Wardrobe"/>).</summary>
    public const ushort Clothes = FirstItem + 200;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < VariantIds.First;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsStove(ushort id) => id is >= Induction and < Induction + 8;

    public static bool IsLane(ushort id) => id is >= RubberBelt and < RubberDown + 4;

    /// <summary>Elektrowerkzeuge mit Akku.</summary>
    public static bool IsPowered(ushort id) => id is >= Spade and < Spade + Tools;

    /// <summary>Grundkennung eines gerichteten Blocks, 0 für alles andere.</summary>
    public static ushort FacingBase(ushort id) =>
        IsLane(id) ? (ushort)(id - (id - RubberBelt) % 4) : IsStove(id) ? (ushort)(id - (id - Induction) % 4) : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block: Schrägen geben das Band, ein heißer Herd den kalten.</summary>
    public static ushort ItemOf(ushort id) => id switch
    {
        >= RubberRoller and < RubberRoller + 4 => RubberRoller,
        >= RubberBelt and < RubberDown + 4 => RubberBelt,
        >= Induction and < Induction + 8 => Induction,
        _ => id,
    };
}
