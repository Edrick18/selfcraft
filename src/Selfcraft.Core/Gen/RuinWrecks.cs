using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Trümmer (<see cref="Wrecks"/>) in den Bauplänen: rechnet die Richtungen des Plans in die der Welt um und wählt nach dem Ort, wie kaputt ein Stück ist. Was
/// arbeitet oder Metall gibt, kommt in kein Bauwerk (WreckTests zählt nach).
/// </summary>
internal static class RuinWrecks
{
    /// <summary>Ein Stück mit Rückseite oder Anschluss nach <paramref name="planFacing"/> (0 Norden, 1 Osten, 2 Süden, 3 Westen im Plan).</summary>
    public static ushort Faced(StructureContext c, WreckKind kind, int planFacing, int look = 0) => Wrecks.Make(kind, c.WorldFacing(planFacing), look);

    /// <summary>Ein Stück längs der Plan-Achse (0 = x, 1 = z): Schienen, Band, Wasserrad.</summary>
    public static ushort Along(StructureContext c, WreckKind kind, int planAxis, int look = 0) => Wrecks.Make(kind, LateRuin.WorldAxis(c, planAxis), look);

    /// <summary>Welle oder Rohr längs einer waagerechten Plan-Achse (0 = x, 1 = z).</summary>
    public static ushort Rod(StructureContext c, WreckKind kind, int planAxis, int look = 0) => Wrecks.Make(kind, LateRuin.WorldAxis(c, planAxis) * 2, look);

    /// <summary>Ein abgebrochenes Wellenende: Es hängt noch an dem, was in Plan-Richtung <paramref name="planHeld"/> steht, das andere Ende liegt am Boden.</summary>
    public static ushort Stump(StructureContext c, int planHeld)
    {
        int f = c.WorldFacing(planHeld);
        return Wrecks.Make(WreckKind.Axle, f is 1 or 3 ? 0 : 2, f is 0 or 3 ? 2 : 3);
    }

    /// <summary>Welle oder Rohr senkrecht.</summary>
    public static ushort Upright(WreckKind kind, int look = 0) => Wrecks.Make(kind, 1, look);

    /// <summary>Winkelgetriebe von der Plan-Richtung nach oben oder unten.</summary>
    public static ushort Gear(StructureContext c, int planFacing, bool up) => Faced(c, WreckKind.Gear, planFacing, up ? 0 : 1);

    /// <summary>Eine von <paramref name="looks"/> Fassungen, nach dem Ort gewählt.</summary>
    public static int Look(StructureContext c, int x, int y, int z, int looks) => (int)(c.Roll(x, y, z, 120) * looks);

    /// <summary>Ein morsches Fass für diese Stelle: gut die Hälfte steht noch, die anderen sind umgefallen, jedes in seine Richtung.</summary>
    public static ushort Barrel(StructureContext c, int x, int y, int z) =>
        Faced(c, WreckKind.Barrel, (int)(c.Roll(x, y, z, 121) * 4), c.Roll(x, y, z, 122) < 0.55 ? 0 : 1);
}
