using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Ein Ende eines Tragseils: die Stütze oder Station, wohin ihr Ausleger zeigt, und ob die Strecke dort endet (1 Antrieb, 2 Umlenkrolle, sonst 0).</summary>
public readonly record struct CableEnd(BlockPos Pos, byte Facing, byte Station)
{
    /// <summary>Das Seil liegt am Ende des Auslegers, zwei Blöcke neben der Mitte der Stütze.</summary>
    public const double Arm = 2, Up = 0.75;

    public Vec3d At
    {
        get
        {
            var (dx, dz) = Facings.Dir(Facing);
            return new(Pos.X + 0.5 + dx * Arm, Pos.Y + Up, Pos.Z + 0.5 + dz * Arm);
        }
    }

    public static CableEnd? Of(BlockPos pos, ushort id) => !SpanIds.HoldsCable(id) ? null
        : new CableEnd(pos, (byte)SpanIds.Facing(id), (byte)(SpanIds.IsDrive(id) ? 1 : SpanIds.IsStation(id) ? 2 : 0));

    internal void Write(BinaryWriter w) { w.Write(Pos.X); w.Write(Pos.Y); w.Write(Pos.Z); w.Write((byte)(Facing | Station << 2)); }

    internal static CableEnd Read(BinaryReader r)
    {
        var p = new BlockPos(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        byte b = r.ReadByte();
        return new(p, (byte)(b & 3), (byte)(b >> 2 & 3));
    }
}

/// <summary>Ein Tragseil zwischen zwei Stützen. Am Hanfseil gleitet man nur mit der Laufrolle, auf dem Stahlseil fahren auch Gondel und Lastkorb.</summary>
/// <param name="Make">0 Hanfseil, 2 Stahlseil (<see cref="SpanIds.RopeMake"/>).</param>
public sealed record Cable(int Id, CableEnd A, CableEnd B, byte Make)
{
    /// <summary>Kürzer und weiter geht es nicht, steiler auch nicht (Höhe je Weg); vorläufig.</summary>
    public const double Least = 4, MostHemp = 28, MostSteel = 64, MostSlope = 1;

    public static double Most(int make) => make == 0 ? MostHemp : MostSteel;

    public bool IsSteel => Make == 2;

    /// <summary>Seile für diese Länge.</summary>
    public static int Cost(double length) => System.Math.Max(1, (int)System.Math.Ceiling(length / 4));

    public double Length => (B.At - A.At).Length;

    private double Sag => Length * (IsSteel ? 0.02 : 0.035);

    /// <summary>Punkt auf dem Seil, 0 bei A bis 1 bei B.</summary>
    public Vec3d Point(double t)
    {
        var p = A.At + (B.At - A.At) * t;
        return p with { Y = p.Y - Sag * 4 * t * (1 - t) };
    }

    /// <summary>Nächste Stelle des Seils (0 bis 1) und wie weit sie weg ist.</summary>
    public (double T, double Off) Nearest(Vec3d p)
    {
        var d = B.At - A.At;
        double t = System.Math.Clamp(Dot(p - A.At, d) / System.Math.Max(1e-9, Dot(d, d)), 0, 1);
        for (int i = 0; i < 3; i++) // der Durchhang ist klein, drei Schritte genügen
        {
            var at = Point(t);
            var way = (Point(System.Math.Min(1, t + 0.01)) - Point(System.Math.Max(0, t - 0.01))) * 50;
            t = System.Math.Clamp(t + Dot(p - at, way) / System.Math.Max(1e-9, Dot(way, way)), 0, 1);
        }
        return (t, (Point(t) - p).Length);
    }

    /// <summary>Trifft der Blick das Seil (mit etwas Spielraum, es ist dünn)? Die Entfernung, sonst null.</summary>
    public double? Hit(Vec3d eye, Vec3d look, double reach)
    {
        double? best = null;
        int steps = System.Math.Max(8, (int)(Length * 2));
        for (int i = 0; i <= steps; i++)
        {
            var p = Point(i / (double)steps);
            double along = Dot(p - eye, look);
            if (along < 0 || along > reach || (p - (eye + look * along)).Length > 0.3 || along >= best) continue;
            best = along;
        }
        return best;
    }

    internal static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
}

/// <summary>Was an der Strecke hängt.</summary>
public enum CarKind : byte { Gondola, Basket }

/// <summary>Die Strecke von einer Station über alle Stützen zur anderen: Länge und Ort an jeder Stelle.</summary>
public sealed class CableLine
{
    private readonly List<(Cable Cable, bool Back, double From)> _parts = [];

    public double Length { get; private set; }
    public required CableEnd Start { get; init; }
    public CableEnd End { get; private set; }

    /// <summary>Ganz aus Stahlseil und mit wenigstens einem Antrieb?</summary>
    public bool Carries => _parts.Count > 0 && _parts.TrueForAll(p => p.Cable.IsSteel) && (Start.Station == 1 || End.Station == 1);

    public IEnumerable<Cable> Cables => _parts.Select(p => p.Cable);

    internal void Add(Cable cable, bool back)
    {
        _parts.Add((cable, back, Length));
        Length += cable.Length;
        End = back ? cable.A : cable.B;
    }

    private (Cable Cable, double T, bool Back) Spot(double d)
    {
        int i = _parts.Count - 1;
        while (i > 0 && _parts[i].From > d) i--;
        var (cable, back, from) = _parts[i];
        double t = System.Math.Clamp((d - from) / cable.Length, 0, 1);
        return (cable, back ? 1 - t : t, back);
    }

    /// <summary>Ort auf dem Seil nach <paramref name="d"/> Blöcken. An den Stützen gleitet das Fahrzeug über einen Schuh: Der Knick ist rund.</summary>
    public Vec3d At(double d)
    {
        var (cable, t, _) = Spot(d);
        return cable.Point(t);
    }

    /// <summary>Richtung der Fahrt an dieser Stelle.</summary>
    public Vec3d Way(double d) => (At(System.Math.Min(Length, d + 0.35)) - At(System.Math.Max(0, d - 0.35))).Normalized();

    /// <summary>Stelle der Strecke, die diesem Ende am nächsten ist: 0 oder die ganze Länge, sonst null.</summary>
    public double? StationAt(BlockPos pos) => pos == Start.Pos ? 0 : pos == End.Pos ? Length : null;
}

/// <summary>Gondel oder Lastkorb auf einer Strecke. Server und Spiel schreiben die Fahrt mit demselben Tempo fort.</summary>
public sealed class CableCar(int id, CarKind kind, BlockPos home)
{
    public const int Seats = 2, Slots = 8;

    /// <summary>Höchsttempo mit voller Kraft und von Hand (Blöcke je Sekunde), Beschleunigung; vorläufig.</summary>
    public const double ShaftSpeed = 5, HandSpeed = 0.8, Push = 1.6;

    /// <summary>So tief unter dem Seil liegt der Boden von Gondel und Korb.</summary>
    public const double GondolaDrop = 2.4, BasketDrop = 2.6;

    /// <summary>Halbe Breite und halbe Länge; damit passt das Fahrzeug durch eine Gasse von einem Block.</summary>
    public const double HalfWidth = 0.47, HalfLength = 0.8;

    /// <summary>So weit vor dem Ende des Seils hält es, neben der Umlenkscheibe statt in ihr.</summary>
    public const double Stop = 1;

    /// <summary>Wo es an der Station zu Hause hält und wo an der anderen.</summary>
    public static (double Home, double Far) Stops(CableLine line) => (Stop, line.Length - Stop);

    public int Id { get; } = id;
    public CarKind Kind { get; } = kind;

    /// <summary>Die Station, von der aus die Strecke zählt.</summary>
    public BlockPos Home { get; } = home;

    /// <summary>Stelle auf der Strecke (Blöcke), Tempo (Blöcke je Sekunde) und wohin es soll: −1 zur ersten Station, 1 zur zweiten, 0 es steht.</summary>
    public double D { get; set; } = Stop;
    public double Speed { get; set; }
    public int Goal { get; set; }

    /// <summary>Wer auf den Plätzen sitzt (Spieler, 0 frei).</summary>
    public int[] Riders { get; set; } = new int[Seats];

    public ItemStack[] Cargo { get; set; } = new ItemStack[Slots];

    public double Drop => Kind == CarKind.Gondola ? GondolaDrop : BasketDrop;

    public bool Empty => Kind == CarKind.Gondola ? Array.TrueForAll(Riders, r => r == 0) : Array.TrueForAll(Cargo, c => c.IsEmpty);

    /// <summary>Mitte des Bodens.</summary>
    public Vec3d Floor(CableLine line) => line.At(D) is var p ? p with { Y = p.Y - Drop } : p;

    /// <summary>Drehung um die Hochachse: Die Länge liegt längs des Seils.</summary>
    public static double Yaw(CableLine line, double d)
    {
        var way = line.Way(d);
        return System.Math.Atan2(-way.X, -way.Z);
    }

    /// <summary>Hängt es an einer der beiden Stationen?</summary>
    public int? Docked(CableLine line) => Speed != 0 ? null : D <= Stop + 0.01 ? -1 : D >= line.Length - Stop - 0.01 ? 1 : null;

    /// <summary>Füße dessen, der auf diesem Platz sitzt: zwei Bänke, man sieht einander an.</summary>
    public Vec3d Seat(CableLine line, double d, int seat)
    {
        var p = line.At(d);
        double yaw = Yaw(line, d), sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw);
        // jeder ein wenig nach rechts gerückt, so stehen die Füße nebeneinander
        double by = seat == 0 ? 0.5 : -0.5, aside = seat == 0 ? 0.1 : -0.1;
        return new(p.X + sin * by + cos * aside, p.Y - Drop + 0.095, p.Z + cos * by - sin * aside);
    }

    /// <summary>Der Platz zum Be- und Entladen eines stehenden Korbs: der Block unter dem Seil und je einer davor und dahinter, so lang ist er.</summary>
    public IEnumerable<BlockPos> LoadCells(CableLine line)
    {
        var p = line.At(D);
        var cell = new Vec3d(p.X, p.Y - Drop + 0.2, p.Z).ToBlockPos();
        var way = line.Way(D);
        var (dx, dz) = System.Math.Abs(way.X) >= System.Math.Abs(way.Z) ? (1, 0) : (0, 1);
        return [cell, cell.Offset(dx, 0, dz), cell.Offset(-dx, 0, -dz)];
    }

    /// <summary>Trifft der Blick das Fahrzeug? Die Entfernung, sonst null.</summary>
    public double? Hit(CableLine line, double d, Vec3d eye, Vec3d look, double reach)
    {
        var floor = line.At(d) with { Y = line.At(d).Y - Drop };
        double yaw = Yaw(line, d), s = System.Math.Sin(yaw), c = System.Math.Cos(yaw);
        Vec3d Turn(Vec3d v) => new(v.X * c - v.Z * s, v.Y, v.X * s + v.Z * c);
        return new SpanBox(-HalfWidth, 0, -HalfLength, HalfWidth, Kind == CarKind.Gondola ? 2.0 : 0.85, HalfLength).Hit(Turn(eye - floor), Turn(look), reach);
    }

    /// <summary>Ein Stück weiter mit dem Tempo, das es hat; an den Stationen ist Schluss.</summary>
    public void Glide(CableLine line, double dt) => D = System.Math.Clamp(D + Speed * dt, Stop, line.Length - Stop);
}
