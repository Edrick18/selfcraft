using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Kraftweg wie in Vintage Story (Vintage-Treue 5). Jeder Teil nimmt Kraft nur an bestimmten Seiten an (Anschlüsse): die Achse an
/// ihren beiden Enden, das Winkelgetriebe an zwei Seiten im rechten Winkel, Rad und Rotor entlang ihrer Achse, die Handmühle oben und
/// unten. Zwei Teile sind verbunden, wenn beide an der gemeinsamen Seite einen Anschluss haben. Server (Kraft) und Spiel (Drehen)
/// rechnen mit denselben Regeln. Richtungen: 0 = +X (Osten), 1 = −X (Westen), 2 = oben, 3 = unten, 4 = +Z (Süden), 5 = −Z (Norden).
/// </summary>
public static partial class PowerNet
{
    public static readonly (int X, int Y, int Z)[] Dirs = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    public static int Opposite(int dir) => dir ^ 1;

    /// <summary>Achse einer Richtung: 0 = X, 1 = Y, 2 = Z.</summary>
    public static int AxisOf(int dir) => dir >> 1;

    public static string DirName(int dir) => dir switch { 0 => "Osten", 1 => "Westen", 2 => "oben", 3 => "unten", 4 => "Süden", _ => "Norden" };

    public static BlockPos Step(BlockPos p, int dir) => p.Offset(Dirs[dir].X, Dirs[dir].Y, Dirs[dir].Z);

    // ---------------- Achse ----------------

    public static bool IsAxle(ushort id) => id is BlockIds.Axle or BlockIds.AxleY or BlockIds.AxleZ;

    /// <summary>Achsrichtung der Achse: 0 = X, 1 = senkrecht, 2 = Z.</summary>
    public static int AxleAxis(ushort id) => id switch { BlockIds.AxleY => 1, BlockIds.AxleZ => 2, _ => 0 };

    public static ushort Axle(int axis) => axis switch { 1 => BlockIds.AxleY, 2 => BlockIds.AxleZ, _ => BlockIds.Axle };

    // ---------------- Winkelgetriebe ----------------

    /// <summary>Je Paar von Richtungen im rechten Winkel eine Kennung (12), die erste ist der Gegenstand.</summary>
    public const int GearCount = 12;

    private static readonly (int A, int B)[] GearPairs = BuildPairs();

    private static (int, int)[] BuildPairs()
    {
        var list = new List<(int, int)>();
        for (int a = 0; a < 6; a++)
        for (int b = a + 1; b < 6; b++)
            if (AxisOf(a) != AxisOf(b)) list.Add((a, b));
        return list.ToArray();
    }

    public static bool IsGear(ushort id) => id >= BlockIds.AngledGear && id < BlockIds.AngledGear + GearCount;

    /// <summary>Die beiden Seiten, an denen das Winkelgetriebe Kraft annimmt und weitergibt.</summary>
    public static (int A, int B) GearDirs(ushort id) => GearPairs[id - BlockIds.AngledGear];

    /// <summary>Winkelgetriebe für zwei Richtungen im rechten Winkel (Reihenfolge egal).</summary>
    public static ushort Gear(int a, int b)
    {
        if (a > b) (a, b) = (b, a);
        int i = Array.IndexOf(GearPairs, (a, b));
        return i < 0 ? BlockIds.AngledGear : (ushort)(BlockIds.AngledGear + i);
    }

    // ---------------- Anschlüsse ----------------

    /// <summary>Seiten (Bitmaske über die Richtungen), an denen der Block Kraft annimmt oder abgibt.</summary>
    public static int Ports(ushort id)
    {
        if (IsAxle(id)) return 3 << (AxleAxis(id) * 2);
        if (IsSpur(id)) return 1 << SpurDir(id); // Stirnrad: die Welle an einer Seite, daneben greift nur ein anderes Stirnrad (Meshes)
        if (IsGear(id))
        {
            var (a, b) = GearDirs(id);
            return (1 << a) | (1 << b);
        }
        if (id == BlockIds.LargeGear) return 0b111111; // Welle oben und unten, Rand ringsum
        if (id == BlockIds.Distributor) return 0b111111; // Teil 3: alle sechs Seiten, gleich schnell
        if (IsBrake(id)) return 3 << (BrakeAxis(id) * 2);
        if (Content.ToolItems.IsWheel(id)) return 3 << (Content.ToolItems.WheelAxis(id) * 2); // Paket Tools: die Welle geht durch
        if (IsTransmission(id)) return TransmissionLinked(id) ? 3 << (TransmissionAxis(id) * 2) : 0; // getrennt: zwei Netze
        if (Rotors.Is(id)) return Rotors.State(id).Axis == 0 ? 0b000011 : 0b110000;
        if (Content.Querns.Is(id)) return 0b001100; // Vintage Story: Handmühle nur von oben oder unten
        if (Draft.IsGin(id)) return 0b001100; // Göpel: die Welle geht senkrecht durch, ringsum läuft das Tier
        if (Content.Thrown.ScrewLift.Is(id)) return 0b001100; // Archimedische Schraube: die Welle geht senkrecht durch
        if (MachinePorts(id) is { } machine) return machine; // Alles bewegt sich, Teil 3: Rückseite, oben oder längs
        return Mechanics.IsMechanical(id) ? 0b111111 : 0; // übrige Maschinen (Hammerwerk bis Teil 4) an allen Seiten
    }

    public static bool HasPort(ushort id, int dir) => ((Ports(id) >> dir) & 1) != 0;

    /// <summary>Sind die beiden Blöcke über die Seite <paramref name="dir"/> von <paramref name="from"/> aus verbunden?</summary>
    public static bool Links(ushort from, int dir, ushort to) => HasPort(from, dir) && HasPort(to, Opposite(dir));

    /// <summary>Alle Teile, die mit <paramref name="start"/> verbunden sind (Breitensuche), höchstens <paramref name="max"/>.</summary>
    public static List<BlockPos> Network(IBlockAccess w, BlockPos start, HashSet<BlockPos> seen, int max = 4096)
    {
        var list = new List<BlockPos> { start };
        seen.Add(start);
        for (int i = 0; i < list.Count && list.Count < max; i++)
        {
            var p = list[i];
            ushort id = w.GetBlock(p.X, p.Y, p.Z);
            for (int d = 0; d < 6; d++)
            {
                if (!HasPort(id, d) && !IsSpur(id)) continue;
                var n = Step(p, d);
                if (seen.Contains(n) || !WorldConstants.IsInsideHeight(n.Y) || !w.IsLoaded(n.X, n.Y, n.Z)) continue;
                if (!Joined(id, d, w.GetBlock(n.X, n.Y, n.Z))) continue;
                seen.Add(n);
                list.Add(n);
            }
        }
        return list;
    }

    /// <summary>Wie viele der Anschlüsse des Blocks wirklich mit einem Nachbarn verbunden sind.</summary>
    public static int LinkedPorts(IBlockAccess w, BlockPos p, ushort id)
    {
        int n = 0;
        for (int d = 0; d < 6; d++)
        {
            var q = Step(p, d);
            if (Joined(id, d, w.GetBlock(q.X, q.Y, q.Z))) n++;
        }
        return n;
    }

    // ---------------- Ausrichten beim Setzen ----------------

    /// <summary>Hauptrichtung des Blicks: steil nach oben oder unten senkrecht, sonst die Himmelsrichtung.</summary>
    public static int LookDir(double yaw, double pitch)
    {
        if (pitch > 0.8) return 2;
        if (pitch < -0.8) return 3;
        return Doors.FacingFromYaw(yaw) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };
    }

    /// <summary>Achse in Blickrichtung (Vintage Story: Achse liegt in der Richtung, in die man sie setzt).</summary>
    public static ushort AxleFor(double yaw, double pitch) => Axle(AxisOf(LookDir(yaw, pitch)));

    /// <summary>
    /// Winkelgetriebe richtet sich nach den Nachbarn: Seiten, an denen schon ein Teil mit passendem Anschluss sitzt, zuerst die in
    /// Blickrichtung. Fehlen solche, gilt die Blickrichtung und als zweite Seite unten (bzw. bei senkrechtem Blick die Himmelsrichtung).
    /// </summary>
    public static ushort GearFor(IBlockAccess w, BlockPos pos, double yaw, double pitch)
    {
        int look = LookDir(yaw, pitch);
        int horizontal = Doors.FacingFromYaw(yaw) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };
        return BestGear(w, pos, [look, Opposite(look), horizontal, Opposite(horizontal), 2, 3, 0, 1, 4, 5], look, AxisOf(look) == 1 ? horizontal : 3);
    }

    /// <summary>Das Winkelgetriebe an dieser Stelle neu ausrichten, wenn ein Nachbar dazugekommen ist; null, wenn es so bleibt.</summary>
    public static ushort? Resnap(IBlockAccess w, BlockPos pos, ushort id)
    {
        if (IsSpur(id)) return ResnapSpur(w, pos, id);
        if (!IsGear(id) || LinkedPorts(w, pos, id) == 2) return null;
        var (a, b) = GearDirs(id);
        bool aLinked = HasPort(Neighbor(w, pos, a), Opposite(a));
        int first = aLinked || !HasPort(Neighbor(w, pos, b), Opposite(b)) ? a : b;
        ushort best = BestGear(w, pos, [first, first == a ? b : a, 0, 1, 2, 3, 4, 5], a, b);
        return LinkedPorts(w, pos, best) > LinkedPorts(w, pos, id) ? best : null;
    }

    private static ushort Neighbor(IBlockAccess w, BlockPos p, int d)
    {
        var q = Step(p, d);
        return w.GetBlock(q.X, q.Y, q.Z);
    }

    private static ushort BestGear(IBlockAccess w, BlockPos pos, int[] order, int fallbackA, int fallbackB)
    {
        var found = new List<int>();
        foreach (int d in order)
            if (!found.Contains(d) && HasPort(Neighbor(w, pos, d), Opposite(d))) found.Add(d);
        foreach (int a in found)
        foreach (int b in found)
            if (AxisOf(a) != AxisOf(b)) return Gear(a, b);
        if (found.Count > 0)
        {
            int a = found[0];
            int b = AxisOf(fallbackA) != AxisOf(a) ? fallbackA : AxisOf(fallbackB) != AxisOf(a) ? fallbackB : (a + 2) % 6;
            return Gear(a, b);
        }
        return Gear(fallbackA, AxisOf(fallbackB) != AxisOf(fallbackA) ? fallbackB : (fallbackA + 2) % 6);
    }

    // ---------------- Drehen ----------------

    /// <summary>Handmühle von Hand: so oft meldet das Spiel, dass die Maustaste noch gehalten wird (Sekunden).</summary>
    public const double HandPingSeconds = 0.25;

    /// <summary>Läuferstein von Hand gedreht (Bogenmaß je Sekunde).</summary>
    public const float HandSpin = 3f;

    /// <summary>Dampfmaschine dreht so schnell (Bogenmaß je Sekunde).</summary>
    public const float SteamSpin = 2.4f;

    /// <summary>
    /// Wie schnell sich jeder Teil eines Netzes dreht: die schnellste Quelle bestimmt den Gang, hinter dem Rand eines großen Zahnrads
    /// dreht es 5,5-mal so schnell (<see cref="Factors"/>); langsamer, wenn Maschinen und Widerstand mehr brauchen, als erzeugt wird
    /// (Vintage Story: zu wenig Drehmoment bremst den ganzen Strang), still mit angezogener Bremse. Was schneller dreht als die Quelle,
    /// braucht entsprechend mehr Kraft, wie bei der Kraft der Maschinen auf dem Server. Das Spiel kennt nicht, welche Maschine gerade
    /// arbeitet, und rechnet mit allen; eine brennende Dampfmaschine gilt als voll.
    /// </summary>
    public static Dictionary<BlockPos, float> Speeds(IBlockAccess w, IReadOnlyList<BlockPos> net) => Speeds(w, net, out _);

    /// <summary>Dazu, welcher Anteil der gebrauchten Kraft da ist (0 bis 1).</summary>
    public static Dictionary<BlockPos, float> Speeds(IBlockAccess w, IReadOnlyList<BlockPos> net, out double share)
    {
        var factors = Factors(w, net);
        float gear = 0, source = 0;
        int supply = 0;
        double demand = 0;
        bool braked = false;
        foreach (var p in net)
            if (Mechanics.IsSource(w.GetBlock(p.X, p.Y, p.Z))) source = System.Math.Max(source, factors[p]);
        foreach (var p in net)
        {
            ushort id = w.GetBlock(p.X, p.Y, p.Z);
            if (Rotors.Is(id))
            {
                int power = Rotors.Power(w, p, id);
                supply += power;
                gear = System.Math.Max(gear, Rotors.SpinSpeed(Rotors.State(id), power) / factors[p]);
            }
            else if (Facings.Base(id) == BlockIds.SteamEngineLit)
            {
                supply += Mechanics.SteamEnginePower;
                gear = System.Math.Max(gear, SteamSpin / factors[p]);
            }
            else if (Draft.IsGinFoot(id))
            {
                if (Draft.GinForce(id) is not (> 0 and var pull)) continue; // das Tier steht
                supply += pull;
                gear = System.Math.Max(gear, Draft.GinSpin / factors[p]);
            }
            else if (Electrics.PartOf(id) == ElectricPart.Motor)
            {
                if (!Electrics.IsOn(id)) continue;
                supply += Electrics.MotorMaxForce;
                gear = System.Math.Max(gear, SteamSpin / factors[p]);
            }
            else
            {
                braked |= BrakeEngaged(id);
                demand += Mechanics.Demand(id) * (source > 0 ? factors[p] / source : 1) + Resistance(id);
            }
        }
        share = supply <= 0 || braked ? 0 : demand <= supply ? 1 : supply / demand;
        float speed = (float)(gear * share);
        return net.ToDictionary(p => p, p => speed * factors[p]);
    }

    /// <summary>Dreht sich der Block (oder ein Teil davon) sichtbar mit?</summary>
    public static bool Spins(ushort id) => IsPress(id) || Content.PreserveIds.IsSeamer(id) || FieldMachines.HasShaft(id) || Content.SpanIds.HasShaft(id) || Meadow.IsElevatorWinch(id) || Metalwork.IsLargeBellows(id) || Electrics.HasShaft(id) || Draft.IsGin(id) || Rotors.Is(id) || Content.ToolItems.IsWheel(id) || Content.Thrown.ScrewLift.Is(id) || IsAxle(id) || IsSpur(id) || IsGear(id) || Content.Querns.Is(id) || id == BlockIds.LargeGear || id == BlockIds.Distributor
        || IsBrake(id) || IsTransmission(id) || BackDriven(id) || Draft.HasWorksShaft(id) || Rolling.HasShaft(id) || MachineTools.HasShaft(id) || Hives.IsExtractor(id) || Content.Wool.WoolIds.HasShaft(id) || Content.KilnIds.HasShaft(id) || Content.PipeIds.HasShaft(id) || Content.StudioIds.HasShaft(id) || Content.GameIds.HasShaft(id) || Facings.Base(id) is BlockIds.Pump or BlockIds.Grabber or BlockIds.TripHammer or BlockIds.Conveyor or BlockIds.ConveyorUp or BlockIds.ConveyorDown or BlockIds.BeltRoller || Content.EpochIds.IsLane(id); // Teil 3: Wellenstummel, Teil 4: Nockenwelle, Teil 5: Rollen (das Band dreht nur seine Leisten)
}
