using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Steel (docs/BEREICHE.md: Blöcke 51300–51499, Gegenstände 29750–29799, Rezepte 54400–54499, Behälterarten 237–239) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class SteelIds
{
    public const ushort First = 51300, End = 51500, FirstItem = 29750, EndItem = 29800;
    public const int FirstRecipe = 54400, Recipes = 100, FirstProbe = 11000;

    // ---------------- Blöcke ----------------

    /// <summary>Supraleiterkabel: sechs Seiten wie jedes Kabel (<see cref="Cables"/>).</summary>
    public const ushort Cable = First, CableEnd = Cable + 6;

    /// <summary>Puddelofen: Feuerung, Herd und Fuchs, je vier Richtungen, dahinter dieselben brennend.</summary>
    public const ushort Firebox = First + 10, Hearth = Firebox + 8, Flue = Hearth + 8, FurnaceEnd = Flue + 8;

    /// <summary>Lagerbock der Birne: untere Hälfte, obere Hälfte, je vier Richtungen.</summary>
    public const ushort Stand = First + 40, StandTop = Stand + 4, StandEnd = Stand + 8;

    /// <summary>Birne: untere und obere Hälfte, dahinter dieselben, während sie bläst (dann leuchtet sie).</summary>
    public const ushort Vessel = First + 50, VesselTop = Vessel + 4, VesselBlazing = Vessel + 8, VesselEnd = Vessel + 16;

    /// <summary>Kokille, dahinter dieselbe mit glühendem Stahl.</summary>
    public const ushort Mold = First + 70, MoldHot = Mold + 4, MoldEnd = Mold + 8;

    // ---------------- Gegenstände ----------------

    /// <summary>Rührhaken; Gießpfanne leer und voll (<see cref="Ladle"/>).</summary>
    public const ushort Rabble = FirstItem, EmptyLadle = FirstItem + 1, FullLadle = FirstItem + 2;

    // ---------------- Behälter ----------------

    public const ContainerKind PuddlingKind = (ContainerKind)237, ConverterKind = (ContainerKind)238, MoldKind = (ContainerKind)239;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsCable(ushort id) => id is >= Cable and < CableEnd;

    /// <summary>Einer der drei Teile des Puddelofens.</summary>
    public static bool IsFurnace(ushort id) => id is >= Firebox and < FurnaceEnd;

    public static bool IsFirebox(ushort id) => id is >= Firebox and < Hearth;
    public static bool IsHearth(ushort id) => id is >= Hearth and < Flue;
    public static bool IsFlue(ushort id) => id is >= Flue and < FurnaceEnd;

    public static bool IsStand(ushort id) => id is >= Stand and < StandEnd;
    public static bool IsVessel(ushort id) => id is >= Vessel and < VesselEnd;
    public static bool IsMold(ushort id) => id is >= Mold and < MoldEnd;

    /// <summary>Obere Hälfte von Lagerbock oder Birne.</summary>
    public static bool IsTop(ushort id) => id is >= StandTop and < StandEnd || IsVessel(id) && (id - Vessel & 4) != 0;

    /// <summary>Brennt der Teil des Puddelofens, bläst die Birne, ist die Kokille voll Glut?</summary>
    public static bool IsHot(ushort id) => IsFurnace(id) && (id - Firebox & 4) != 0 || id is >= VesselBlazing and < VesselEnd or >= MoldHot and < MoldEnd;

    /// <summary>Der Block, in dem der Inhalt liegt: der Herd, die untere Hälfte der Birne, die Kokille.</summary>
    public static bool IsMain(ushort id) => IsHearth(id) || IsVessel(id) && !IsTop(id) || IsMold(id);

    public static bool IsKind(ContainerKind kind) => kind is PuddlingKind or ConverterKind or MoldKind;

    public static ContainerKind KindOf(ushort id) => IsFurnace(id) ? PuddlingKind : IsStand(id) || IsVessel(id) ? ConverterKind : IsMold(id) ? MoldKind : ContainerKind.None;

    /// <summary>Setzt sich selbst: Lagerbock und Birne brauchen zwei Blöcke übereinander.</summary>
    public static bool PlacesItself(ushort id) => IsStand(id) || IsVessel(id);

    /// <summary>Grundkennung eines gerichteten Blocks, 0 für alles andere.</summary>
    public static ushort FacingBase(ushort id) =>
        IsFurnace(id) ? (ushort)(id - (id - Firebox & 3)) : IsStand(id) ? (ushort)(id - (id - Stand & 3)) : IsVessel(id) ? (ushort)(id - (id - Vessel & 3))
        : IsMold(id) ? (ushort)(id - (id - Mold & 3)) : (ushort)0;

    /// <summary>Wohin die Vorderseite zeigt: zu dem, der den Block gesetzt hat. Dorthin öffnet sich der Herd, dorthin gießt die Birne.</summary>
    public static (int X, int Z) Front(int facing) => Facings.Dir(facing + 2 & 3);

    /// <summary>Der Gegenstand zu einem Block.</summary>
    public static ushort ItemOf(ushort id) => IsCable(id) ? Cable : IsFurnace(id) ? (ushort)(id - (id - Firebox & 7)) : IsStand(id) ? Stand : IsVessel(id) ? Vessel : IsMold(id) ? Mold : id;

    /// <summary>Derselbe Block brennend, blasend, glühend oder kalt.</summary>
    public static ushort Lit(ushort id, bool on) =>
        IsFurnace(id) ? (ushort)(id - (id - Firebox & 4) + (on ? 4 : 0)) : IsVessel(id) ? (ushort)(id - (id - Vessel & 8) + (on ? 8 : 0))
        : IsMold(id) ? (ushort)(id - (id - Mold & 4) + (on ? 4 : 0)) : id;
}
