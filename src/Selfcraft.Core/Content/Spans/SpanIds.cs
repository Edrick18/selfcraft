using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Spans (docs/BEREICHE.md: Blöcke 54000–54499, Gegenstände 27500–27599, Rezepte 55000–55199) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class SpanIds
{
    public const ushort First = 54000, End = 54500, FirstItem = 27500, EndItem = 27600;
    public const int FirstRecipe = 55000, Recipes = 200, FirstProbe = 11450;

    // ---------------- Blöcke ----------------

    /// <summary>Brückenpfosten aus Holz und aus Eisen.</summary>
    public const ushort Post = First, IronPost = First + 1, PostEnd = First + 2;

    /// <summary>Zugbrücke, je vier Richtungen: Scharnierbalken (zeigt, wohin die Klappe reicht), Kettenrolle, Winde (zeigt zur Welle).</summary>
    public const ushort Hinge = First + 10, Pulley = First + 20, Winch = First + 30;

    /// <summary>Seilbahn, je vier Richtungen: Seilstütze aus Holz und Stahl, Antrieb und Umlenkrolle; der Ausleger zeigt in die Richtung.</summary>
    public const ushort Support = First + 40, SteelSupport = First + 44, Drive = First + 50, Turn = First + 54, TurnEnd = First + 58;

    // ---------------- Gegenstände ----------------

    public const ushort Chain = FirstItem, SteelRope = FirstItem + 1, Trolley = FirstItem + 2, Gondola = FirstItem + 3, Basket = FirstItem + 4, Grapple = FirstItem + 5;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    /// <summary>Steht in der Hand ganz auf der Faust: alles, was lang oder hoch ist und sonst in ihr verschwände.</summary>
    public static bool StandsOnHand(ushort id) => Is(id) && !IsHinge(id) && !(id >= Pulley && id < Pulley + 4) || id is Gondola or Basket;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsPost(ushort id) => id is >= Post and < PostEnd;

    public static bool IsHinge(ushort id) => id is >= Hinge and < Hinge + 4;

    public static bool IsPulley(ushort id) => id is >= Pulley and < Pulley + 4;

    public static bool IsWinch(ushort id) => id is >= Winch and < Winch + 4;

    /// <summary>Stütze ohne Ende der Strecke.</summary>
    public static bool IsSupport(ushort id) => id is >= Support and < SteelSupport + 4;

    public static bool IsDrive(ushort id) => id is >= Drive and < Drive + 4;

    /// <summary>Antrieb oder Umlenkrolle: Hier endet die Strecke, hier hält das Fahrzeug.</summary>
    public static bool IsStation(ushort id) => id is >= Drive and < TurnEnd;

    /// <summary>Trägt der Block ein Tragseil?</summary>
    public static bool HoldsCable(ushort id) => IsSupport(id) || IsStation(id);

    /// <summary>Hat der Block einen Anschluss für eine Welle?</summary>
    public static bool HasShaft(ushort id) => IsWinch(id) || IsDrive(id);

    /// <summary>Kraftbedarf, während er arbeitet; vorläufig: eine Klappe wiegt so viel wie ein Aufzug, die Seilbahn mehr.</summary>
    public static int Demand(ushort id) => IsDrive(id) ? 6 : IsWinch(id) ? 4 : 0;

    /// <summary>Klingt er nach Eisen?</summary>
    public static bool IsMetal(ushort id) => id == IronPost || IsPulley(id) || id is >= SteelSupport and < SteelSupport + 4 || IsStation(id);

    /// <summary>Wohin er zeigt (<see cref="Facings.Dir"/>).</summary>
    public static int Facing(ushort id) => FacingBase(id) is var f and not 0 ? id - f : 0;

    /// <summary>Nach dieser Seite geht die Welle ab: bei der Winde nach hinten, weg vom Spieler, beim Antrieb gegenüber dem Ausleger.</summary>
    public static int ShaftFacing(ushort id) => IsDrive(id) ? Facing(id) + 2 & 3 : Facing(id);

    /// <summary>Grundkennung eines gerichteten Blocks, 0 für alles andere.</summary>
    public static ushort FacingBase(ushort id) => IsHinge(id) ? Hinge : IsPulley(id) ? Pulley : IsWinch(id) ? Winch
        : IsSupport(id) ? id < SteelSupport ? Support : SteelSupport : IsDrive(id) ? Drive : id is >= Turn and < TurnEnd ? Turn : (ushort)0;

    /// <summary>Der Gegenstand zu einem Block.</summary>
    public static ushort ItemOf(ushort id) => FacingBase(id) is var f and not 0 ? f : id;

    /// <summary>Womit man eine Brücke spannt: 0 Hanfseil, 1 Kette, 2 Stahlseil, sonst −1.</summary>
    public static int RopeMake(ushort item) => item switch { ItemIds.Rope => 0, Chain => 1, SteelRope => 2, _ => -1 };

    public static ushort RopeItem(int make) => make switch { 0 => ItemIds.Rope, 1 => Chain, _ => SteelRope };

    // ---------------- Bretter ----------------

    /// <summary>Holzart eines Bretterblocks (wie in <see cref="HomeIds.PlanksOf"/>), −1 für alles andere.</summary>
    public static int PlankWood(ushort id) => id == JoineryIds.AgedPlanks ? HomeIds.OldWood : id == BlockIds.Planks ? 0 : Trees.IsPlanks(id) ? id - BlockIds.BirchPlanks + 1 : -1;
}
