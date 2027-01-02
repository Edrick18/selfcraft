namespace Selfcraft.Core.Content.Animals;

/// <summary>Womit ein Drahtzaun bespannt ist.</summary>
public enum WireKind : byte
{
    /// <summary>Glatte Spanndrähte: Hühner, Hasen und Füchse schlüpfen hindurch, Pfeile und Kugeln fliegen hindurch.</summary>
    Plain,

    /// <summary>Maschendraht: hält alles auf, auch Geschosse.</summary>
    Mesh,

    /// <summary>Stacheldraht: kratzt, und Raubtiere zögern davor.</summary>
    Barbed,

    /// <summary>Litze des Weidezauns: ohne Strom nur eine Schnur.</summary>
    Strand,
}

/// <summary>
/// Nummern der Draht- und Weidezäune im Paket Animals: Blöcke 62200–62499, Gegenstände 29200–29299, Rezepte 52200–52499, Probelauf 12000–12049.
/// Hier steht nur, was eine Kennung bedeutet; was die Zäune tun, steht in <see cref="PastureRules"/> und GameServer.Pasture.cs.
/// </summary>
public static class PastureIds
{
    // ---------------- Gegenstände ----------------

    /// <summary>Zaundraht, Maschendraht und Stacheldraht auf der Rolle, Weidelitze, Zaunisolator und Warnschild.</summary>
    public const ushort Wire = 29200, MeshRoll = 29201, BarbedWire = 29202, Tape = 29203, Knob = 29204, Sign = 29205;

    // ---------------- Blöcke ----------------

    public const ushort First = 62200, End = 62500;

    /// <summary>Zäune: je Bespannung (<see cref="WireKind"/>) einer mit Holzpfosten und einer mit Stahlpfosten.</summary>
    public const ushort Fences = First, FencesEnd = Fences + 8;

    /// <summary>Der Weidezaun (Holz, Stahl) mit dem Warnschild an der Litze.</summary>
    public const ushort Signed = FencesEnd, SignedEnd = Signed + 2;

    /// <summary>Die Tore dazu, in derselben Reihenfolge, je <see cref="World.Gates.FenceGateStates"/> Zustände; das der Litze ist der Torgriff.</summary>
    public const ushort Gates = 62240, GatesEnd = Gates + 8 * World.Gates.FenceGateStates;

    /// <summary>Weidezaungerät am Netz und eines mit Solarzelle: aus (4 Richtungen), tickt (4).</summary>
    public const ushort Energizer = GatesEnd, SolarEnergizer = Energizer + 8, DevicesEnd = SolarEnergizer + 8;

    public const int FirstRecipe = 52200;

    public static bool IsItem(ushort id) => id is >= Wire and <= Sign;

    public static bool IsFence(ushort id) => id is >= Fences and < SignedEnd;

    public static bool IsGate(ushort id) => id is >= Gates and < GatesEnd;

    public static bool IsSigned(ushort id) => id is >= Signed and < SignedEnd;

    public static bool IsDevice(ushort id) => id is >= Energizer and < DevicesEnd;

    public static bool IsSolar(ushort id) => id is >= SolarEnergizer and < DevicesEnd;

    /// <summary>Drahtzaun, Weidezaun oder ein Tor davon.</summary>
    public static bool IsWired(ushort id) => IsFence(id) || IsGate(id);

    public static ushort Fence(WireKind wire, bool steel) => (ushort)(Fences + 2 * (int)wire + (steel ? 1 : 0));

    public static ushort Gate(WireKind wire, bool steel) => (ushort)(Gates + (2 * (int)wire + (steel ? 1 : 0)) * World.Gates.FenceGateStates);

    /// <summary>Bespannung und Pfosten eines Zauns oder Tors, auch mit Schild.</summary>
    public static WireKind WireOf(ushort id) => IsSigned(id) ? WireKind.Strand : (WireKind)(Slot(id) / 2);

    public static bool IsSteel(ushort id) => IsSigned(id) ? id != Signed : (Slot(id) & 1) != 0;

    private static int Slot(ushort id) => IsGate(id) ? (id - Gates) / World.Gates.FenceGateStates : id - Fences;

    /// <summary>Führt dieser Block Litze, offen oder zu?</summary>
    public static bool HasStrand(ushort id) => IsWired(id) && WireOf(id) == WireKind.Strand;

    /// <summary>Ein Tor als Gegenstand.</summary>
    public static ushort GateItem(ushort id) => (ushort)(id - (id - Gates) % World.Gates.FenceGateStates);

    /// <summary>Derselbe Weidezaun mit oder ohne Warnschild.</summary>
    public static ushort WithSign(ushort id, bool sign) => sign ? (ushort)(Signed + (IsSteel(id) ? 1 : 0)) : Fence(WireKind.Strand, IsSteel(id));

    /// <summary>Alle Zäune und Tore als Gegenstände, in der Reihenfolge der Kennungen.</summary>
    public static IEnumerable<ushort> FenceItems => Enumerable.Range(Fences, FencesEnd - Fences).Select(i => (ushort)i);

    public static IEnumerable<ushort> GateItems => Enumerable.Range(0, 8).Select(i => (ushort)(Gates + i * World.Gates.FenceGateStates));
}
