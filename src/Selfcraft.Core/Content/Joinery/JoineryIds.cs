using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Blockkennungen des Pakets Joinery (19400–19599, docs/BEREICHE.md). Konstanten, damit Tabellen beim Start darauf zugreifen können; nie umnummerieren.</summary>
public static class JoineryIds
{
    private const int Base = BlockIds.ContentFrom + (int)ContentId.Joinery * ContentPacks.BlocksPerPack;

    /// <summary>Geschälte Stämme der zehn Hölzer ohne gerbende Rinde: ganz und angefangen, je drei Achsen (<see cref="LaidLogs"/>, 19400–19459).</summary>
    public const ushort PeeledFrom = Base;

    // ---------------- Alte und verbrannte Bretter (19460–19465) ----------------

    /// <summary>Alte Bretter (Vintage Story „aged“, „veryaged“): nur in den Ruinen zu finden.</summary>
    public const ushort AgedPlanks = Base + 60, VeryAgedPlanks = Base + 61;

    /// <summary>Verbrannte Bretter (Vintage Story „burnedplanks“): beim Baustoffhändler.</summary>
    public const ushort ScorchedNarrowPlanks = Base + 62, CharredNarrowPlanks = Base + 63, BlackenedPlanks = Base + 64, CharredPlanks = Base + 65;

    public static bool IsOldPlanks(ushort id) => id is >= AgedPlanks and <= CharredPlanks;

    // ---------------- Kerzenbund (19470–19477) ----------------

    /// <summary>Zwei bis neun Kerzen beisammen (<see cref="Lamps.BunchCount"/>); eine allein ist die gewöhnliche Kerze.</summary>
    public const ushort Bunch2 = Base + 70, Bunch9 = Bunch2 + 7;

    // ---------------- Spinnennetz (19478) ----------------

    public const ushort Cobweb = Base + 78;

    // ---------------- Hohe Vitrine (19480–19483) ----------------

    /// <summary>Hohe Vitrine, vier Richtungen.</summary>
    public const ushort TallCase = Base + 80;

    public static bool IsTallCase(ushort id) => id is >= TallCase and < TallCase + 4;

    // ---------------- Gittertür (19484–19499) und Gitterfalltür (19500–19515) ----------------

    /// <summary>Gittertür aus Eisen, Zustände wie jede Tür (<see cref="Doors"/>).</summary>
    public const ushort BarDoor = Base + 84;

    /// <summary>Gitterfalltür aus Eisen, Zustände wie jede Falltür (<see cref="Gates"/>).</summary>
    public const ushort BarHatch = Base + 100;

    public static bool IsBarDoor(ushort id) => id is >= BarDoor and < BarDoor + Doors.States;
    public static bool IsBarHatch(ushort id) => id is >= BarHatch and < BarHatch + Gates.HatchStates;

    /// <summary>Gitter lassen Blick, Schall und Luft durch, ob offen oder zu.</summary>
    public static bool IsBars(ushort id) => IsBarDoor(id) || IsBarHatch(id);

    // ---------------- Farne (19516–19518) ----------------

    /// <summary>Die weiteren Farne aus Vintage Story; den Adlerfarn gibt es seit dem Unterwuchs (<see cref="BlockIds.Fern"/>).</summary>
    public const ushort CinnamonFern = Base + 116, DeerFern = Base + 117, HartsTongue = Base + 118;

    public static bool IsNewFern(ushort id) => id is >= CinnamonFern and <= HartsTongue;

    public static bool IsFern(ushort id) => id == BlockIds.Fern || IsNewFern(id);

    // ---------------- Stocklage (19520–19523) und angespitzte Pfähle (19524–19527) ----------------

    /// <summary>Stocklage, vier Richtungen (die Stöcke liegen längs der Blickrichtung).</summary>
    public const ushort StickLayer = Base + 120;

    /// <summary>Angespitzte Pfähle, vier Richtungen (die Spitzen zeigen vom Setzenden weg).</summary>
    public const ushort Stakes = Base + 124;

    public static bool IsStickLayer(ushort id) => id is >= StickLayer and < StickLayer + 4;
    public static bool IsStakes(ushort id) => id is >= Stakes and < Stakes + 4;

    /// <summary>Blöcke des Pakets mit vier Richtungen: hohe Vitrine, Stocklage und Pfähle.</summary>
    public static bool IsFaced(ushort id) => IsTallCase(id) || IsStickLayer(id) || IsStakes(id);

    public static ushort FacedBase(ushort id) => IsStickLayer(id) ? StickLayer : IsStakes(id) ? Stakes : TallCase;
}
