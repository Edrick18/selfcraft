using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Dyeing (docs/BEREICHE.md: Blöcke 55500–55999, Gegenstände 25900–26099, Rezepte 55900–56099, Behälterarten 122–127) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class DyeingIds
{
    public const ushort First = 55500, End = 56000, FirstItem = 25900, EndItem = 26100;
    public const int FirstRecipe = 55900, RecipeCount = 200, FirstProbe = 12150;

    // ---------------- Pflanzen ----------------

    /// <summary>Maulbeerbaum: Laub und Holz in der Ordnung von <see cref="Orchard.FruitTrees"/>.</summary>
    public const ushort Mulberry = First, MulberryEnd = First + 12;

    /// <summary>Färbepflanzen auf dem Acker und wild: Krapp, Waid, Wau, je fünf Stufen.</summary>
    public const int Stages = 5;
    public const ushort Madder0 = First + 20, Woad0 = First + 30, Weld0 = First + 40;

    // ---------------- Geräte ----------------

    /// <summary>Färbekessel (Richtung), Waidküpe, Wäscheleine (Achse, Nachbar davor und dahinter), Raupengestell, Seidenhaspel und Seifenform (Richtung).</summary>
    public const ushort Kettle = First + 60, KettleEnd = Kettle + 4, Vat = First + 70, Line = First + 80, LineEnd = Line + 8, Tray = First + 100, TrayEnd = Tray + 4,
        Reel = First + 110, ReelEnd = Reel + 4, Mould = First + 120, MouldEnd = Mould + 4;

    // ---------------- Seide im Haus ----------------

    /// <summary>Vorhänge (Farbe × 8 wie <see cref="HomeIds.Curtain"/>) und Kissen aus Seide, ungefärbt und in allen Tönen.</summary>
    public const int Hues = 1 + Shades.Count;
    public const ushort Curtain = First + 200, CurtainEnd = Curtain + Hues * 8, Cushion = First + 340, CushionEnd = Cushion + Hues;

    // ---------------- Gegenstände ----------------

    public const ushort MadderSeeds = FirstItem, Madder = FirstItem + 1, WoadSeeds = FirstItem + 2, WoadLeaves = FirstItem + 3, WeldSeeds = FirstItem + 4, Weld = FirstItem + 5,
        WalnutHusk = FirstItem + 6, OnionSkin = FirstItem + 7, WoadBall = FirstItem + 9;

    public const ushort MulberryLeaves = FirstItem + 10, SilkEggs = FirstItem + 11, Cocoon = FirstItem + 12, RawSilk = FirstItem + 13, SilkThread = FirstItem + 14, SilkCloth = FirstItem + 15,
        MulberryFruit = FirstItem + 16, MulberryCutting = FirstItem + 17;

    public const ushort Lye = FirstItem + 18, BucketLye = FirstItem + 19, Soda = FirstItem + 20, SoapMass = FirstItem + 21, BucketSoap = FirstItem + 22;

    /// <summary>Frische und reife Seife: ohne Duft, mit Lavendel, mit Schafgarbe, mit Harz und Nadeln.</summary>
    public const int Scents = 4;
    public const ushort FreshSoap = FirstItem + 24, Soap = FirstItem + 28;

    /// <summary>Leinen in den Tönen hinter Rosa (<see cref="Shades.Extra"/>); Rosa gab es schon (<see cref="GlazeIds.PinkLinen"/>).</summary>
    public const ushort ShadeLinen = FirstItem + 32;
    public const int ShadeLinens = Shades.Count - Dyes.Count - 1;

    public const ushort Parachute = FirstItem + 36, LastItem = Parachute;

    // ---------------- Behälter ----------------

    public const ContainerKind KettleKind = (ContainerKind)122, VatKind = (ContainerKind)123, LineKind = (ContainerKind)124, TrayKind = (ContainerKind)125, ReelKind = (ContainerKind)126,
        MouldKind = (ContainerKind)127;

    public static bool IsKind(ContainerKind kind) => kind is >= KettleKind and <= MouldKind;

    /// <summary>Felder je Behälterart; was sie bedeuten, steht bei den Regeln (<see cref="DyeKettle"/>, <see cref="Silkworms"/>, <see cref="SoapWorks"/>).</summary>
    public static int Slots(ContainerKind kind) => kind switch { KettleKind => 2, VatKind => 1, LineKind => 4, TrayKind => 3, ReelKind => 1, _ => 1 };

    public static ContainerKind? KindOf(ushort id) => IsKettle(id) ? KettleKind : id == Vat ? VatKind : IsLine(id) ? LineKind : IsTray(id) ? TrayKind : IsReel(id) ? ReelKind : IsMould(id) ? MouldKind : null;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsMulberry(ushort id) => id is >= Mulberry and < MulberryEnd;
    public static bool IsCrop(ushort id) => id is >= Madder0 and < Weld0 + Stages && (id - Madder0) % 10 < Stages;
    public static bool IsKettle(ushort id) => id is >= Kettle and < KettleEnd;
    public static bool IsLine(ushort id) => id is >= Line and < LineEnd;
    public static bool IsTray(ushort id) => id is >= Tray and < TrayEnd;
    public static bool IsReel(ushort id) => id is >= Reel and < ReelEnd;
    public static bool IsMould(ushort id) => id is >= Mould and < MouldEnd;

    /// <summary>Ein Gerät: Kessel, Küpe, Leine, Gestell, Haspel, Form.</summary>
    public static bool IsWork(ushort id) => id is >= Kettle and < MouldEnd && KindOf(id) is not null;

    public static bool IsCurtain(ushort id) => id is >= Curtain and < CurtainEnd;
    public static bool IsCushion(ushort id) => id is >= Cushion and < CushionEnd;

    public static bool IsSoap(ushort id) => id is >= FreshSoap and < FreshSoap + Scents or >= Soap and < Soap + Scents;
    public static bool IsRipeSoap(ushort id) => id is >= Soap and < Soap + Scents;

    /// <summary>Rohseide, Faden und Stoff tragen ihre Farbe in <see cref="ItemStack.Hue"/> wie die Wolle.</summary>
    public static bool IsSilk(ushort id) => id is RawSilk or SilkThread or SilkCloth;

    // ---------------- Richtung und Nachbarn ----------------

    /// <summary>Sucht sich beim Setzen selbst Richtung und Platz (GameServer.Dyeing.cs): die Leine nach Nachbarn und Blick, die Haspel zum Kessel.</summary>
    public static bool PlacesItself(ushort id) => IsLine(id) || IsReel(id);

    /// <summary>Unter welchem Gegenstand ein Block oder eine Flüssigkeit im Lexikon steht; 0: unter sich selbst oder nicht von hier.</summary>
    public static ushort PageOf(ushort id) => IsWork(id) ? ItemOf(id) : (ushort)(id switch
    {
        >= Madder0 and < Madder0 + Stages => Madder, >= Woad0 and < Woad0 + Stages => WoadLeaves, >= Weld0 and < Weld0 + Stages => Weld,
        Lye => BucketLye, SoapMass => BucketSoap, _ => 0,
    });

    public static ushort FacingBase(ushort id) => IsKettle(id) ? Kettle : IsTray(id) ? Tray : IsReel(id) ? Reel : IsMould(id) ? Mould : (ushort)0;

    public static int Facing(ushort id) => FacingBase(id) is var b and not 0 ? id - b : 0;

    /// <summary>Was man in der Hand hält, wenn man den Block abbaut.</summary>
    public static ushort ItemOf(ushort id) => FacingBase(id) is var b and not 0 ? b : IsLine(id) ? Line : IsCurtain(id) ? (ushort)(id - (id - Curtain) % 8) : id;

    /// <summary>0: gespannt längs X, 1: längs Z.</summary>
    public static int LineAxis(ushort id) => id - Line & 1;
    public static bool LineBefore(ushort id) => (id - Line & 2) != 0;
    public static bool LineAfter(ushort id) => (id - Line & 4) != 0;
    public static ushort LineOf(int axis, bool before, bool after) => (ushort)(Line + (axis & 1) + (before ? 2 : 0) + (after ? 4 : 0));

    // ---------------- Leinen ----------------

    /// <summary>Das Leinen in dieser Farbe, auch in den Tönen.</summary>
    public static ushort LinenOf(Dye d) => (int)d < Dyes.Count ? ItemIds.LinenOf(d) : d == Shades.Pink ? GlazeIds.PinkLinen : (ushort)(ShadeLinen + (int)d - Dyes.Count - 1);

    /// <summary>Die Farbe eines Leinens, in jeder Kennung; null: kein gefärbtes Leinen.</summary>
    public static Dye? LinenHue(ushort id) => DyeItems.KindOf(id) == DyeItemKind.Linen ? DyeItems.DyeIn(id) : ShadeIn(id);

    /// <summary>Ton eines Leinens hinter den zehn Grundfarben. Rosa zählt hier nicht: Bis Fassung 0.45 nähte es ungefärbte Kleider, nun trägt es seinen Ton wie die anderen.</summary>
    public static Dye? ShadeIn(ushort id) => id == GlazeIds.PinkLinen ? Shades.Pink : id is >= ShadeLinen and < ShadeLinen + ShadeLinens ? (Dye)(id - ShadeLinen + Dyes.Count + 1) : null;

    public static bool IsShadeLinen(ushort id) => id is >= ShadeLinen and < ShadeLinen + ShadeLinens;
}
