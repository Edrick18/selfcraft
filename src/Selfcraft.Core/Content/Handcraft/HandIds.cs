using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Handcraft (docs/BEREICHE.md: Blöcke 62500–64999, Gegenstände 29300–29499, Rezepte 52500–53499, Behälterart 227–231) und die
/// Fragen an sie. Sie stecken in Spielständen: nie umnummerieren. Die Blöcke liegen über 32768 und zählen deshalb nicht auf der Karte und im Fernland.
/// </summary>
public static class HandIds
{
    public const ushort First = 62500, End = 65000, FirstItem = 29300, EndItem = 29500;
    public const int FirstRecipe = 52500, Recipes = 1000, FirstProbe = 10100;

    // ---------------- Blöcke (62500–62599 und 63476–63503 frei, dahinter Reserve ab 64960; 63280–63475 Fenster, siehe EpochWindows) ----------------

    /// <summary>Gemeißelte Fassungen (<see cref="MoreCuts"/>), höchstens <see cref="CutLimit"/>.</summary>
    public const ushort Cut = 62600;
    public const int CutLimit = 520;

    /// <summary>Weitere Ziegelverbände (<see cref="BrickPatterns"/>): Muster × 7 + Farbe.</summary>
    public const ushort Course = 63120;

    /// <summary>Handmühlen aus weiteren Gesteinen (<see cref="Querns"/>).</summary>
    public const ushort Quern = 63224;

    /// <summary>Holztür mit Fenster: Holz × 16, dahinter wie jede Tür (<see cref="Doors"/>).</summary>
    public const ushort PaneDoor = 63504;

    /// <summary>Falltür mit Fenster: Holz × 16, dahinter wie jede Falltür (<see cref="Gates"/>).</summary>
    public const ushort PaneHatch = 63712;

    /// <summary>Schrankteile: Holz × 80 + Teil × 20 + Türen × 4 + Richtung (<see cref="Cabinets"/>).</summary>
    public const ushort Cabinet = 63920;

    // ---------------- Gegenstände ----------------

    /// <summary>Stützbalken je Holz (<see cref="Beam"/>).</summary>
    public const ushort BeamItem = FirstItem;

    /// <summary>Schranktüren je Holz: aus Holz und mit Glas.</summary>
    public const ushort SolidDoor = FirstItem + 20, GlassDoor = FirstItem + 40;

    /// <summary>Wandbezug aus genähtem Leder (<see cref="Overlays"/>).</summary>
    public const ushort LeatherCover = FirstItem + 60;

    public const ushort PapyrusRoot = FirstItem + 61;

    /// <summary>Ganze gebratene Fische in vier Größen (<see cref="RoastFishes"/>).</summary>
    public const ushort RoastFish = FirstItem + 62;

    /// <summary>Scheiben für die Fenster (<see cref="EpochWindows"/>): aus Horn gepresst, als Butzen geblasen, als Isolierglas versiegelt.</summary>
    public const ushort HornPane = FirstItem + 150, BullseyePane = FirstItem + 151, InsulatedPane = FirstItem + 152;

    // ---------------- Hölzer ----------------

    /// <summary>Wie bei <see cref="HomeIds"/>: zwölf Hölzer, dahinter die alten Bretter aus Ruinen.</summary>
    public const int Woods = HomeIds.Woods;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsPaneDoor(ushort id) => id is >= PaneDoor and < PaneDoor + Woods * Doors.States;

    public static bool IsPaneHatch(ushort id) => id is >= PaneHatch and < PaneHatch + Woods * 16;

    public static bool IsBeamItem(ushort id) => id is >= BeamItem and < BeamItem + Woods;

    public static bool IsCabinetDoor(ushort id) => id is >= SolidDoor and < SolidDoor + Woods or >= GlassDoor and < GlassDoor + Woods;

    /// <summary>Holz von Fenstertür, Fensterfalltür, Schrankteil, Schranktür oder Stützbalken.</summary>
    public static int WoodOf(ushort id) => IsPaneDoor(id) ? (id - PaneDoor) / Doors.States : IsPaneHatch(id) ? (id - PaneHatch) / 16 : Cabinets.Is(id) ? Cabinets.WoodOf(id)
        : id >= GlassDoor ? id - GlassDoor : id >= SolidDoor ? id - SolidDoor : id - BeamItem;

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn der Block keine vier Richtungen hat.</summary>
    public static ushort FacingBase(ushort id) => Cabinets.Is(id) ? (ushort)(id - Cabinets.FacingOf(id)) : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block; 0, wenn es keiner von hier ist. Gemeißelte Blöcke haben keinen.</summary>
    public static ushort ItemOf(ushort id) =>
        BrickPatterns.Is(id) || Querns.IsNew(id) ? id : IsPaneDoor(id) || IsPaneHatch(id) ? (ushort)(id - (id - (IsPaneDoor(id) ? PaneDoor : PaneHatch)) % 16)
        : Cabinets.Is(id) ? Cabinets.Make(Cabinets.WoodOf(id), Cabinets.PartOf(id)) : EpochWindows.Is(id) ? EpochWindows.ItemOf(id) : (ushort)0;
}
