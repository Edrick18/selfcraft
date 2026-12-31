using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Freie Stellplätze an Bord (Vintage Story: „wearableSlots“ von boat-sailed.json und boat-raft.json). Auf dem Segelboot vier je Seite, vom Heck zum Bug gezählt,
/// erst links (0–3), dann rechts (4–7): Sitzbank, Truhe, Kiste, Standkorb oder Anbindepfosten. Dazu sieben Schilde an jeder Bordwand. Auf dem Floß zwei Körbe.
/// Stellen in Blöcken im Rahmen des Boots (rechts, hoch, nach hinten).
/// </summary>
public static class BoatFittings
{
    /// <summary>Stellplätze je Seite des Segelboots, und Schilde je Seite.</summary>
    public const int Rows = 4, ShieldsPerSide = 7;

    public const int Shields = 2 * ShieldsPerSide;

    /// <summary>So groß stehen Truhe, Kiste und Korb an Bord, gemessen am Block.</summary>
    public const float LoadScale = 0.54f;

    /// <summary>Mitte der Reihen vom Heck zum Bug; zwischen der dritten und der vierten steht der Mast in seiner Bank.</summary>
    private static readonly double[] RowZ = [13.4 / 16, 4.6 / 16, -4.4 / 16, -21.2 / 16], RowX = [8.1 / 16, 8.1 / 16, 8.1 / 16, 4.0 / 16];

    private const double SailFloor = 0.35, RaftFloor = 0.27;

    /// <summary>Welcher Sitz des Boots zu welchem Stellplatz gehört (<see cref="BoatDef.Place"/>; 4 ist der Ausguck).</summary>
    private static readonly int[] SeatOfSlot = [5, 1, 6, 3, 7, 2, 8, 9];

    /// <summary>Womit das Segelboot vom Stapel läuft: vier Bänke, zwei mittschiffs und zwei am Bug.</summary>
    public static readonly int[] FirstSeats = [1, 3, 5, 7];

    /// <summary>So viele Bretter stecken in einer Bank.</summary>
    public const int SeatBoards = 5;

    public static int Slots(BoatKind kind) => kind switch { BoatKind.SailBoat => 2 * Rows, BoatKind.Raft => 2, _ => 0 };

    public static int ShieldPlaces(BoatKind kind) => kind == BoatKind.SailBoat ? Shields : 0;

    /// <summary>Mitte des Stellplatzes am Boden.</summary>
    public static Vec3d SlotAt(BoatKind kind, int slot)
    {
        if (kind == BoatKind.Raft) return new Vec3d(0, RaftFloor, slot == 0 ? -0.62 : 1.06);
        int row = slot % Rows;
        return new Vec3d(slot < Rows ? -RowX[row] : RowX[row], SailFloor, RowZ[row]);
    }

    /// <summary>Füße dessen, der auf der Bank dieses Stellplatzes sitzt.</summary>
    public static Vec3d SeatFeet(int slot) => SlotAt(BoatKind.SailBoat, slot);

    /// <summary>Der Sitz über diesem Stellplatz, −1: keiner. Auf dem Floß nimmt ein Korb vorn dem Mitfahrer den Platz.</summary>
    public static int SeatOf(BoatKind kind, int slot) => kind == BoatKind.SailBoat ? SeatOfSlot[slot] : slot == 0 ? 1 : -1;

    public static int SlotOfSeat(BoatKind kind, int seat) => kind switch
    {
        BoatKind.SailBoat => Array.IndexOf(SeatOfSlot, seat),
        BoatKind.Raft when seat == 1 => 0,
        _ => -1,
    };

    /// <summary>Kann man auf diesem Sitz sitzen, bei diesem Ausbau? Am Steuer immer, im Ausguck entscheiden die Webleinen.</summary>
    public static bool SeatStands(BoatKind kind, int seat, Func<int, ushort> itemAt) => SlotOfSeat(kind, seat) switch
    {
        < 0 => true,
        var slot when kind == BoatKind.Raft => itemAt(slot) == 0,
        var slot => itemAt(slot) == AnimalIds.BoatSeat,
    };

    // ---------------- Was wohin darf ----------------

    /// <summary>Truhe, Kiste oder Standkorb: hat an Bord seine eigenen Felder.</summary>
    public static bool IsLoad(ushort id) => id != 0 && (id == BlockIds.ReedBasket || WoodVariants.Oak(id) == BlockIds.Chest || Stowage.IsCrate(id));

    public static bool Is(ushort id) => id is AnimalIds.BoatSeat or AnimalIds.TiePost || IsLoad(id);

    public static bool Fits(BoatKind kind, int slot, ushort id) => slot >= 0 && slot < Slots(kind)
        && (kind == BoatKind.Raft ? id == BlockIds.ReedBasket : Is(id) && (id != AnimalIds.TiePost || Behind(slot) >= 0));

    /// <summary>Der Stellplatz dahinter, zum Heck hin; dort steht das angebundene Tier. −1: hinten ist Schluss.</summary>
    public static int Behind(int slot) => slot % Rows == 0 ? -1 : slot - 1;

    // ---------------- Tiere ----------------

    /// <summary>
    /// So viele Stellplätze hinter dem Pfosten braucht das Tier: Kleinvieh einen, Rinder und Reittiere zwei; 0: es kommt nicht mit an Bord.
    /// </summary>
    public static int RowsFor(EntityKind kind, byte variant) => kind switch
    {
        EntityKind.Cattle => Livestock.IsAdult(variant) ? 2 : 1,
        EntityKind.Wapiti => Livestock.IsYoung(variant) ? 1 : 2,
        EntityKind.Goat or EntityKind.Sheep or EntityKind.Pig or EntityKind.Chicken => 1,
        _ => 0,
    };

    /// <summary>Die Stellplätze, die ein Tier an diesem Pfosten belegt.</summary>
    public static IEnumerable<int> Covered(int post, int rows)
    {
        for (int k = 1; k <= rows; k++) yield return post - k;
    }

    /// <summary>Wo das Tier steht: hinter dem Pfosten, große etwas weiter zur Mitte.</summary>
    public static Vec3d BeastAt(int post, int rows)
    {
        double z = 0;
        foreach (int s in Covered(post, rows)) z += RowZ[s % Rows];
        double x = rows > 1 ? 5.8 / 16 : 7.6 / 16;
        return new Vec3d(post < Rows ? -x : x, SailFloor, z / rows - (rows > 1 ? 0.02 : 0.1));
    }

    // ---------------- Schilde ----------------

    /// <summary>Mitte des Schilds an der Bordwand und seine Richtung: Es zeigt nach außen (Winkel um die Hochachse, 0 ist nach hinten).</summary>
    public static (Vec3d At, double Turn) ShieldAt(int place)
    {
        int side = place < ShieldsPerSide ? -1 : 1, k = place % ShieldsPerSide;
        double z = 26.5 - k * 8.6;
        var (x, slope) = Meshing.Models.SailBoatSide((float)z);
        return (new Vec3d(side * (x + 1.15) / 16, 10.6 / 16, z / 16), side * (System.Math.PI / 2 - System.Math.Atan(slope)));
    }

    // ---------------- Zielen ----------------

    /// <summary>Kennung eines Schilds in den Nachrichten: dahinter die Nummer des Platzes.</summary>
    public const int ShieldCode = 100;

    /// <summary>
    /// Der Stellplatz oder Schild auf dem Blickstrahl (im Rahmen des Boots), sonst −1. <paramref name="tall"/>: So hoch ist, was dort steht (Blöcke).
    /// </summary>
    public static int Aim(BoatKind kind, Vec3d eye, Vec3d look, double reach, Func<int, double> tall)
    {
        int found = -1;
        double best = reach;
        for (int i = 0; i < Slots(kind); i++)
        {
            var at = SlotAt(kind, i);
            if (Client.GameClient.RayBox(eye, look, at + new Vec3d(-0.27, 0, -0.29), at + new Vec3d(0.27, tall(i), 0.29)) is { } d && d < best) (best, found) = (d, i);
        }
        for (int i = 0; i < ShieldPlaces(kind); i++)
        {
            var (at, _) = ShieldAt(i);
            double inward = at.X < 0 ? 0.08 : -0.08;
            var lo = new Vec3d(System.Math.Min(at.X, at.X + inward) - 0.05, at.Y - 0.3, at.Z - 0.26);
            var hi = new Vec3d(System.Math.Max(at.X, at.X + inward) + 0.05, at.Y + 0.27, at.Z + 0.26);
            if (Client.GameClient.RayBox(eye, look, lo, hi) is { } d && d < best && eye.X * at.X > 0 && System.Math.Abs(eye.X) > System.Math.Abs(at.X)) (best, found) = (d, ShieldCode + i);
        }
        return found;
    }
}
