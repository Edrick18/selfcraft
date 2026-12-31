using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.World;

/// <summary>
/// Antrieb mit Vorrat: Kessel des Dampfboots und Akkus der Elektroboote. Der Vorrat zählt beim Kessel in Sekunden Volllast, beim Akku in
/// Wattsekunden. Ist er leer, stakt man das Boot langsam von Hand (<see cref="PolePower"/>). Alle Zahlen vorläufig.
/// </summary>
public static class BoatEngine
{
    // ---------------- Kessel ----------------

    /// <summary>So viele Sekunden Volllast fasst die Feuerung.</summary>
    public const double FireboxSeconds = 900;

    /// <summary>Von kalt bis zum vollen Dampfdruck, ohne Feuer wieder auf null, und so lange glimmt die Glut, wenn der Brennstoff aus ist (Sekunden).</summary>
    public const double RaiseSeconds = 25, SinkSeconds = 60, EmberSeconds = 60;

    /// <summary>Im Stand brennt so viel von dem, was volle Fahrt braucht.</summary>
    public const double IdleBurn = 0.15;

    // ---------------- Akku ----------------

    /// <summary>So viele Sekunden fährt ein Akkuboot mit voller Ladung im Reisetempo.</summary>
    public const double CruiseSeconds = 600;

    /// <summary>Ein Tragflügelboot braucht mit dem Rumpf im Wasser so viel mehr als auf den Flügeln.</summary>
    public const double HullDraw = 1.75;

    /// <summary>Bei diesem Anteil des Reisetempos hebt sich das Tragflügelboot, und hier trägt es sich ganz.</summary>
    public const double FoilFrom = 0.42, FoilFull = 0.8;

    // ---------------- Von Hand ----------------

    /// <summary>So schnell stakt man ein Boot mit leerem Antrieb (Blöcke je Sekunde).</summary>
    public const double PolePace = 2.4;

    /// <summary>Feuertür des Kessels im Rahmen des Boots: dort klingt und glüht es.</summary>
    public static readonly Math.Vec3d FireDoor = new(0, 0.7, 1.16);

    public static bool Has(BoatDef def) => def.Drive is BoatDrive.Steam or BoatDrive.Battery;

    /// <summary>So viele Akkus sind in diesem Boot verbaut.</summary>
    public static int Batteries(BoatDef def) => def.Steps.Where(s => s.Item == BlockIds.Battery).Sum(s => s.Count);

    private static readonly double[] Rooms = [.. Boats.All.Select(d => d.Drive switch
    {
        BoatDrive.Steam => FireboxSeconds,
        BoatDrive.Battery => Batteries(d) * Electrics.BatteryCapacity,
        _ => 0.0,
    })];

    /// <summary>Voller Vorrat: Sekunden Volllast oder Wattsekunden, 0 ohne Antrieb.</summary>
    public static double Room(BoatDef def) => Rooms[(int)def.Kind];

    /// <summary>Brenndauer eines Stücks in der Feuerung, 0: Das gehört dort nicht hinein. Bretter und Stöcke nicht, die braucht man zum Bauen.</summary>
    public static double FuelOf(ushort item) =>
        FireRules.IsCoal(item) || DeadWoodItems.IsFirewood(item) || item == DeadWood.DryLog || item == ItemIds.PeatPiece || Trees.IsLog(item) || LaidLogs.IsPeeled(item) ? FireRules.FuelSeconds(item) : 0;

    public static bool IsIgniter(ushort item) => item is ItemIds.FireDrill or BlockIds.Torch;

    /// <summary>Tut dieser Gegenstand am Antrieb etwas (Brennstoff, Feuer), so wie das Boot jetzt ist?</summary>
    public static bool Takes(BoatDef def, BoatFlags flags, ushort item) =>
        def.Drive == BoatDrive.Steam && (FuelOf(item) > 0 || IsIgniter(item) && (flags & BoatFlags.Lit) == 0);

    // ---------------- Verbrauch ----------------

    /// <summary>
    /// Schub, den der Antrieb gerade leistet, als Anteil vom vollen: aus dem Tempo vor und nach <paramref name="dt"/>, mit demselben Widerstand wie in
    /// <see cref="BoatBody"/>. Beim Ausrollen 0.
    /// </summary>
    public static double Push(BoatDef def, double before, double after, double dt) =>
        ((after - before) / dt * def.Coast + after * (0.35 + 0.65 * after / def.Speed)) / def.Speed;

    /// <summary>Wie weit sich das Tragflügelboot bei diesem Tempo aus dem Wasser gehoben hat (0 bis 1); alle anderen heben nicht ab.</summary>
    public static double Flying(BoatDef def, double speed)
    {
        if (def.Kind != BoatKind.Foil) return 0;
        double t = System.Math.Clamp((System.Math.Abs(speed) / def.Speed - FoilFrom) / (FoilFull - FoilFrom), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>So viel vom vollen Verbrauch braucht das Gebläse eines Luftkissenboots, solange jemand am Steuer sitzt, auch im Stand.</summary>
    public const double FanDraw = 0.3;

    /// <summary>Leistung des Gebläses (Watt); 0 bei allen anderen Booten.</summary>
    public static double FanWatts(BoatDef def) => def.Hovers ? Room(def) / CruiseSeconds * FanDraw : 0;

    /// <summary>Leistung aus den Akkus bei diesem Schub und Tempo (Watt).</summary>
    public static double Watts(BoatDef def, double push, double speed)
    {
        double full = Room(def) / CruiseSeconds;
        if (def.Hovers) return push * full * (1 - FanDraw); // dazu kommt das Gebläse (FanWatts)
        return push * full * (def.Kind == BoatKind.Foil ? HullDraw + (1 - HullDraw) * Flying(def, speed) : 1);
    }

    /// <summary>Brennstoff je Sekunde: im Stand wenig, mit vollem Schub 1.</summary>
    public static double Burn(double push) => IdleBurn + (1 - IdleBurn) * push;

    /// <summary>So weit kommt es mit vollem Vorrat im Reisetempo (Blöcke).</summary>
    public static double Range(BoatDef def) => def.Speed * (def.Drive == BoatDrive.Steam ? FireboxSeconds : CruiseSeconds);

    // ---------------- Tempo ----------------

    /// <summary>Anteil des Reisetempos, bei dem dieser Schub gerade noch reicht.</summary>
    public static double PaceShare(double power) => power <= 0 ? 0 : (System.Math.Sqrt(0.1225 + 2.6 * power) - 0.35) / 1.3;

    /// <summary>Schub der Stange als Anteil vom vollen Antrieb: schwere wie leichte Boote kommen damit etwa gleich langsam voran.</summary>
    public static double PolePower(BoatDef def, bool hard = false)
    {
        double share = PolePace / def.Speed;
        return share * (0.35 + 0.65 * share) * (hard ? BoatHelm.HardPush : 1);
    }

    /// <summary>
    /// So schnell kann das Boot mit diesem Antrieb höchstens sein (Blöcke je Sekunde), mit der Reserve des Servers: Die Stange geht immer.
    /// </summary>
    public static double TopSpeed(BoatDef def, double power) =>
        BoatHelm.TopSpeed(def) * BoatHelm.Slack * PaceShare(System.Math.Min(1, System.Math.Max(power, PolePower(def, hard: true)))) + 0.3;

    /// <summary>
    /// Geht der Antrieb aus, rollt das Boot noch: So schnell darf es nach <paramref name="dt"/> noch sein, wenn eben <paramref name="top"/> galt.
    /// Es verliert dabei nur halb so viel, wie es im Wasser wirklich verliert.
    /// </summary>
    public static double Coasting(BoatDef def, double top, double dt) => top - 0.5 * top * (0.35 + 0.65 * top / def.Speed) / def.Coast * dt;
}
