using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Woraus ein Rohr der Rohrpost ist. Steckt in Kennungen: nur hinten anfügen.</summary>
public enum TubeStuff : byte { Brass, Glass, Plastic }

/// <summary>Was an der Lagerleitung mit Flüssigkeiten zu tun hat. Steckt in Kennungen: nur hinten anfügen.</summary>
public enum TapKind : byte { Link, Intake, Outlet }

/// <summary>
/// Kennungen des Pakets Pipeline (docs/BEREICHE.md: Blöcke 61508–61999, Gegenstände 25100–25199, Rezepte 56700–56899, Probe 12350–12399) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren, neue Stücke nur in freie Stellen.
/// </summary>
public static class PipeIds
{
    public const ushort First = 61508, End = 62000, FirstItem = 25100, EndItem = 25200;
    public const int FirstRecipe = 56700, Recipes = 200, FirstProbe = 12350;

    // ---------------- Anschlüsse an der Lagerleitung: je Art sechs Seiten ----------------

    public const int TapKinds = 3;
    public const ushort Taps = First, TapsEnd = Taps + TapKinds * 6;
    public const ushort Link = Taps, Intake = Taps + 6, Outlet = Taps + 12;

    public static bool IsTap(ushort id) => id is >= Taps and < TapsEnd;

    public static TapKind TapOf(ushort id) => (TapKind)((id - Taps) / 6);

    // ---------------- Rohrpost ----------------

    /// <summary>Jedes Rohr hat zwei Enden: 15 Paare aus den sechs Seiten (<see cref="PowerNet.Dirs"/>), je Werkstoff in derselben Reihenfolge.</summary>
    public const int TubeWays = 15, TubeStuffs = 3;

    public const ushort Tubes = 61530, TubesEnd = Tubes + TubeWays * TubeStuffs, Switch = TubesEnd, PlasticSwitch = Switch + 1, SwitchEnd = Switch + 2;

    /// <summary>Je vier Richtungen; die Rückseite zeigt nach <see cref="PowerNet.FacingDir"/>. Das elektrische Gebläse hat dahinter vier weitere für „an“.</summary>
    public const ushort Sender = 61580, Receiver = Sender + 4, Blower = Receiver + 4, ElectricBlower = Blower + 4, MachinesEnd = ElectricBlower + 8;

    public static readonly (int A, int B)[] Ways = [.. from a in Enumerable.Range(0, 6) from b in Enumerable.Range(a + 1, 5 - a) select (a, b)];

    public static bool IsTube(ushort id) => id is >= Tubes and < TubesEnd;

    public static bool IsSwitch(ushort id) => id is >= Switch and < SwitchEnd;

    /// <summary>Hier fliegt eine Büchse hindurch.</summary>
    public static bool Carries(ushort id) => id is >= Tubes and < SwitchEnd;

    public static bool IsSender(ushort id) => id is >= Sender and < Sender + 4;

    public static bool IsReceiver(ushort id) => id is >= Receiver and < Receiver + 4;

    public static bool IsStation(ushort id) => id is >= Sender and < Blower;

    public static bool IsBlower(ushort id) => id is >= Blower and < MachinesEnd;

    public static bool IsMachine(ushort id) => id is >= Sender and < MachinesEnd;

    /// <summary>Alles, was zu einem Rohrpostnetz gehört.</summary>
    public static bool IsPost(ushort id) => Carries(id) || IsMachine(id);

    public static TubeStuff StuffOf(ushort id) => IsSwitch(id) ? id == Switch ? TubeStuff.Brass : TubeStuff.Plastic : (TubeStuff)((id - Tubes) / TubeWays);

    public static (int A, int B) WayOf(ushort tube) => Ways[(tube - Tubes) % TubeWays];

    public static ushort Tube(TubeStuff stuff, int a, int b) => (ushort)(Tubes + (int)stuff * TubeWays + Array.IndexOf(Ways, a < b ? (a, b) : (b, a)));

    public static ushort TubeItem(TubeStuff stuff) => (ushort)(Tubes + (int)stuff * TubeWays);

    public static int FacingOf(ushort machine) => (machine - Sender) & 3;

    public static ushort Turned(ushort machine, int facing) => (ushort)(machine - FacingOf(machine) + (facing & 3));

    /// <summary>Wohin die Vorderseite zeigt (Klappe, Gitter): dort passt kein Rohr daran.</summary>
    public static int FrontOf(ushort machine) => PowerNet.FacingDir(FacingOf(machine)) ^ 1;

    // ---------------- Strom und Welle ----------------

    public static bool IsPowered(ushort id) => id is >= ElectricBlower and < MachinesEnd;

    public static bool IsOn(ushort id) => id is >= ElectricBlower + 4 and < MachinesEnd;

    public static ushort With(ushort electricBlower, bool on) => (ushort)(ElectricBlower + (electricBlower - ElectricBlower) % 4 + (on ? 4 : 0));

    public static bool HasShaft(ushort id) => id is >= Blower and < ElectricBlower;

    public static int Ports(ushort blower) => 1 << PowerNet.FacingDir(FacingOf(blower));

    // ---------------- Gegenstände ----------------

    /// <summary>Gefüllte Glasflasche (die leere ist <see cref="KilnIds.Bottle"/>), nach ihrem Inhalt wie beim Krug: haltbar, Milch, Saft, Gegorenes.</summary>
    public const ushort BottleFull = FirstItem, BottleMilk = FirstItem + 1, BottleJuice = FirstItem + 2, BottleWine = FirstItem + 3;

    /// <summary>Kunststoff für die späten Rohre.</summary>
    public const ushort Granulate = FirstItem + 4;

    // ---------------- Fragen, die an vielen Stellen gestellt werden ----------------

    public static bool Is(ushort id) => IsTap(id) || IsPost(id);

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Der Gegenstand zu einem Block: die erste Kennung seiner Gruppe.</summary>
    public static ushort ItemOf(ushort id) => id switch
    {
        _ when IsTap(id) => (ushort)(id - (id - Taps) % 6),
        _ when IsTube(id) => TubeItem(StuffOf(id)),
        >= Sender and < ElectricBlower => (ushort)(id - ((id - Sender) & 3)),
        >= ElectricBlower and < MachinesEnd => ElectricBlower,
        _ => id,
    };

    /// <summary>Erste Kennung einer Richtung, oder 0 (für <see cref="Facings.Base"/>); „an“ zählt für sich.</summary>
    public static ushort FacingBase(ushort id) => IsMachine(id) ? (ushort)(id - FacingOf(id)) : (ushort)0;

    /// <summary>Hahn an der Leitung, Sendestation, Empfangsstation: die Werte von <see cref="ContainerKind"/>, die dem Paket gehören.</summary>
    public const ContainerKind TapBox = (ContainerKind)82, SenderBox = (ContainerKind)83, ReceiverBox = (ContainerKind)84, CapsuleBox = (ContainerKind)85;

    public const int SenderSlots = 6, ReceiverSlots = 10;

    public static ContainerKind KindOf(ushort id) => IsTap(id) && TapOf(id) != TapKind.Link ? TapBox : IsSender(id) ? SenderBox : IsReceiver(id) ? ReceiverBox : ContainerKind.None;
}
