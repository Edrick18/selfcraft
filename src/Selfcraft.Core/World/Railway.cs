using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Ein Fahrzeug auf den Gleisen, wie <see cref="Railway"/> es rechnet.</summary>
public sealed class RailCar(int id, WagonDef def)
{
    public int Id { get; } = id;
    public WagonDef Def { get; } = def;

    /// <summary>Der Zug, zu dem es gehört (ein einzelnes Fahrzeug ist ein Zug für sich). Null: Es steht nicht auf dem Gleis.</summary>
    public Train? Train { get; internal set; }

    /// <summary>Stelle seiner Mitte auf dem Weg des Zugs, und ob seine Vorderseite nach hinten zeigt.</summary>
    public double At { get; internal set; }
    public bool Backward { get; internal set; }

    /// <summary>Wie voll es ist (0 bis 1); das Gewicht folgt daraus.</summary>
    public double Load { get; set; }
    public double Mass => Def.Mass + Load * Wagons.FullLoad;

    // Lok
    /// <summary>Fahrhebel: 1 vorwärts, −1 rückwärts (aus Sicht der Lok), 0 Halt mit angezogener Bremse.</summary>
    public int Lever { get; set; }

    /// <summary>Steht ein Fahrer darauf, und was er gerade will (1 vor, −1 zurück)?</summary>
    public bool Manned { get; set; }
    public int Wish { get; set; }

    /// <summary>Dampf (0 bis 1), und wie viel seiner Leistung die Maschine gerade abgibt (0 bis 1).</summary>
    public double Steam { get; set; }
    public double Work { get; internal set; }

    /// <summary>Gefahrene Strecke (immer vorwärts gezählt), wie oft der Zug umgekehrt ist, und an welchen Haltegleisen es dabei stand.</summary>
    internal double Odo { get; set; }
    internal int Turns { get; set; }
    internal Dictionary<BlockPos, (double Odo, int Turns)> Served { get; } = [];

    internal bool IsLoco => Def.Kind == WagonKind.Loco;
    public double Front => At + Def.Reach;
    public double Back => At - Def.Reach;

    /// <summary>Tempo nach vorn, aus Sicht des Fahrzeugs (Blöcke je Sekunde).</summary>
    public double Speed => Train is null ? 0 : Backward ? -Train.Speed : Train.Speed;

    /// <summary>Wo es steht, vorn ist die eigene Vorderseite. Nur auf dem Gleis.</summary>
    public TrackSpot Spot
    {
        get
        {
            var path = Train!.Path;
            var s = path.Spot(At);
            return Backward ? new TrackSpot(s.Pos, s.To, s.From, path.Cells[path.IndexAt(At)].Length - s.At) : s;
        }
    }

    /// <summary>Ort, Blickwinkel und Neigung aus den beiden Achsen. Nur auf dem Gleis.</summary>
    public (Vec3d At, double Yaw, double Pitch) Pose()
    {
        var path = Train!.Path;
        double axle = Backward ? -Def.Axle : Def.Axle;
        return Wagons.Pose(path.Place(At + axle).At, path.Place(At - axle).At);
    }
}

/// <summary>Was ein Zug gerade tut, wenn er allein fährt.</summary>
public enum TrainMood : byte { Free, Running, AtHalt, AtEnd, Waiting, AtEdge }

/// <summary>Fahrzeuge, die zusammenhängen: ein Weg, ein Tempo, feste Abstände.</summary>
public sealed class Train
{
    internal Train(TrackPath path) => Path = path;

    public TrackPath Path { get; internal set; }

    /// <summary>Von hinten nach vorn.</summary>
    public List<RailCar> Cars { get; } = [];

    /// <summary>Tempo entlang des Wegs (Blöcke je Sekunde).</summary>
    public double Speed { get; internal set; }

    public TrainMood Mood { get; internal set; }
    public RailCar? Loco => Cars.Find(c => c.IsLoco);
    public double Front => Cars[^1].Front;
    public double Back => Cars[0].Back;
    public double Mass => Cars.Sum(c => c.Mass);

    /// <summary>So stark schieben Spieler gerade daran, nach vorn auf dem Weg; gilt für einen Schritt.</summary>
    internal double Shove { get; set; }

    /// <summary>Seit wann er steht und warum (Sekunden der Bahn), und wann zuletzt be- oder entladen wurde.</summary>
    internal double Since { get; set; }
    internal double Handled { get; set; } = double.NegativeInfinity;

    /// <summary>Seit wann er sich nicht mehr bewegt.</summary>
    internal double Rested { get; set; } = double.NegativeInfinity;

    /// <summary>Andersherum betrachten: Was vorn war, ist hinten.</summary>
    internal void Flip()
    {
        Path.Flip();
        Cars.Reverse();
        foreach (var c in Cars) (c.At, c.Backward) = (-c.At, !c.Backward);
        (Speed, Shove) = (-Speed, -Shove);
    }
}

/// <summary>Was auf der Bahn geschah und man hört oder sieht. <paramref name="Hard"/>: wie hart der Stoß war (Tempo).</summary>
public readonly record struct RailEvent(RailEventKind Kind, RailCar Car, double Hard = 0);

public enum RailEventKind : byte
{
    Bump,    // angestoßen, an Fahrzeug oder Gleisende
    Depart,  // eine Lok fährt aus dem Halt an
    Derail,  // unter dem Fahrzeug ist kein Gleis mehr
    Couple,
    Uncouple,
}

/// <summary>Was beim Kuppeln herauskam.</summary>
public enum CoupleResult : byte { Nothing, Coupled, Uncoupled, TooLong, TwoLocos }

/// <summary>
/// Die Lorenbahn als Rechnung: alle Züge einer Welt auf ihren Gleisen, Rollen, Anstoßen, Kuppeln und die Fahrt der Lok. Sie kennt weder Spieler noch
/// Kessel; der Server sagt ihr, wie viel Dampf da ist, wer schiebt und wann etwas geladen wurde.
/// </summary>
public sealed partial class Railway(IBlockAccess world)
{
    /// <summary>So nah am Ziel gilt es als erreicht (Blöcke), und darunter steht ein Zug (Blöcke je Sekunde).</summary>
    private const double Near = 0.004, Still = 0.02;

    /// <summary>Ab diesem Tempo ist ein Anstoßen zu hören.</summary>
    private const double BumpFrom = 0.35;

    private readonly List<Train> _trains = [];
    private readonly Dictionary<BlockPos, List<RailCar>> _over = [];

    public IReadOnlyList<Train> Trains => _trains;

    /// <summary>Zeit der Bahn (Sekunden).</summary>
    public double Now { get; private set; }

    /// <summary>Was seit dem letzten Leeren geschah.</summary>
    public List<RailEvent> Events { get; } = [];

    /// <summary>Ein Zug hat die Zunge einer Weiche umgelegt: Dort liegt jetzt diese Kennung.</summary>
    public Action<BlockPos, ushort>? SwitchThrown { get; set; }

    // ---------------- Aufsetzen und abheben ----------------

    /// <summary>
    /// Setzt ein Fahrzeug auf das Gleis bei <paramref name="spot"/>, die Vorderseite nach vorn. Reicht das Gleis nicht für seine Länge, rückt es ein
    /// Stück. <c>false</c>: Das Gleis ist zu kurz, oder dort steht schon etwas.
    /// </summary>
    public bool Place(RailCar car, TrackSpot spot)
    {
        ushort id = world.GetBlock(spot.Pos.X, spot.Pos.Y, spot.Pos.Z);
        if (Track.Exit(id, spot.From) is null && spot.From != Track.End) return false;
        var path = new TrackPath(id, spot);
        double reach = car.Def.Reach, at = 0;
        while (path.End < reach && path.Grow(world) == TrackStop.None) { }
        while (path.Start > -reach && path.GrowBack(world) == TrackStop.None) { }
        if (path.End < reach)
        {
            at = path.End - reach;
            while (path.Start > at - reach && path.GrowBack(world) == TrackStop.None) { }
        }
        else if (path.Start > -reach)
        {
            at = path.Start + reach;
            while (path.End < at + reach && path.Grow(world) == TrackStop.None) { }
        }
        if (path.End < at + reach - 1e-6 || path.Start > at - reach + 1e-6) return false;
        var train = new Train(path) { Since = Now };
        train.Cars.Add(car);
        (car.Train, car.At, car.Backward) = (train, at, false);
        path.Trim(train.Back, train.Front);
        if (Taken(train)) { car.Train = null; return false; }
        _trains.Add(train);
        Register(train);
        return true;
    }

    /// <summary>Einen gespeicherten Zug wieder aufstellen, ohne die Welt zu lesen. Die Fahrzeuge kennen ihre Stelle schon, von hinten nach vorn.</summary>
    public Train Restore(TrackPath path, IEnumerable<(RailCar Car, double At, bool Backward)> cars, double speed)
    {
        var train = new Train(path) { Speed = speed, Since = Now };
        foreach (var (car, at, backward) in cars)
        {
            (car.Train, car.At, car.Backward) = (train, at, backward);
            train.Cars.Add(car);
        }
        _trains.Add(train);
        Register(train);
        return train;
    }

    /// <summary>Ein Fahrzeug vom Gleis nehmen; was vor und hinter ihm hing, sind danach eigene Züge.</summary>
    public void Remove(RailCar car)
    {
        if (car.Train is not { } t) return;
        int i = t.Cars.IndexOf(car);
        Split(t, i + 1);
        Split(t, i);
        t = car.Train;
        Unregister(t);
        _trains.Remove(t);
        car.Train = null;
    }

    /// <summary>Das Fahrzeug, dessen Mitte in diesem Gleis steht; sind es zwei, das nähere zur Mitte.</summary>
    public RailCar? CarAt(BlockPos rail)
    {
        if (!_over.TryGetValue(rail, out var cars)) return null;
        RailCar? best = null;
        double least = double.MaxValue;
        foreach (var c in cars)
        {
            var path = c.Train!.Path;
            int i = path.IndexAt(c.At);
            if (path.Cells[i].Pos != rail) continue;
            double off = System.Math.Abs(c.At - path.StartOf(i) - path.Cells[i].Length / 2);
            if (off < least) (best, least) = (c, off);
        }
        return best;
    }

    /// <summary>Steht irgendein Fahrzeug auch nur teilweise auf diesem Gleis?</summary>
    public bool Occupied(BlockPos rail) => _over.ContainsKey(rail);

    /// <summary>Etwas kam hinein oder heraus: Der Zug wartet am Haltegleis noch.</summary>
    public void Touch(RailCar car)
    {
        if (car.Train is { } t) t.Handled = Now;
    }

    /// <summary>
    /// Ein Spieler schiebt das Fahrzeug in diese Richtung (waagerecht); gilt für den nächsten Schritt. Eine Lok mit angezogener Bremse rührt sich nicht.
    /// </summary>
    public void Push(RailCar car, Vec3d way)
    {
        if (car.Train is not { } t) return;
        var ahead = t.Path.Place(car.At).Ahead;
        double along = ahead.X * way.X + ahead.Z * way.Z, flat = System.Math.Sqrt((ahead.X * ahead.X + ahead.Z * ahead.Z) * (way.X * way.X + way.Z * way.Z));
        if (flat < 1e-6) return;
        along /= flat;
        if (System.Math.Abs(along) > 0.3) t.Shove += along * Wagons.PushForce;
    }

    // ---------------- Wer steht wo ----------------

    private void Register(Train t)
    {
        foreach (var c in t.Cars)
        {
            for (int i = t.Path.IndexAt(c.Back + 1e-6), last = t.Path.IndexAt(c.Front - 1e-6); i <= last; i++)
            {
                if (!_over.TryGetValue(t.Path.Cells[i].Pos, out var list)) _over[t.Path.Cells[i].Pos] = list = [];
                if (!list.Contains(c)) list.Add(c);
            }
        }
    }

    private void Unregister(Train t)
    {
        foreach (var c in t.Cars)
            for (int i = t.Path.IndexAt(c.Back + 1e-6), last = t.Path.IndexAt(c.Front - 1e-6); i <= last; i++)
            {
                var pos = t.Path.Cells[i].Pos;
                if (!_over.TryGetValue(pos, out var list)) continue;
                list.Remove(c);
                if (list.Count == 0) _over.Remove(pos);
            }
    }

    /// <summary>Überschneidet sich der (noch nicht aufgestellte) Zug mit einem anderen?</summary>
    private bool Taken(Train t)
    {
        foreach (var cell in t.Path.Cells)
        {
            if (!_over.TryGetValue(cell.Pos, out var cars)) continue;
            foreach (var o in cars)
            {
                if (Coordinate(t, cell, o) is not { } on) return true;
                if (on.Mid - o.Def.Reach < t.Front - 0.02 && on.Mid + o.Def.Reach > t.Back + 0.02) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Wo die Mitte des Fahrzeugs <paramref name="o"/> auf dem Weg von <paramref name="t"/> liegt, wenn beide durch das Gleis <paramref name="cell"/> gehen,
    /// und ob es dort in dieselbe Richtung zeigt. Null: Es steht quer dazu (auf dem anderen Ast einer Weiche).
    /// </summary>
    private static (double Mid, bool Same)? Coordinate(Train t, RailCell cell, RailCar o)
    {
        int mine = IndexOf(t.Path, cell), theirs = -1;
        var path = o.Train!.Path;
        for (int i = path.IndexAt(o.Back + 1e-6), last = path.IndexAt(o.Front - 1e-6); i <= last && theirs < 0; i++)
            if (path.Cells[i].Pos == cell.Pos) theirs = i;
        if (theirs < 0) return null;
        var oc = path.Cells[theirs];
        double into = o.At - path.StartOf(theirs);
        if (oc.From == cell.From && oc.To == cell.To) return (t.Path.StartOf(mine) + into, true);
        if (oc.From == cell.To && oc.To == cell.From) return (t.Path.StartOf(mine) + oc.Length - into, false);
        return null;
    }

    private static int IndexOf(TrackPath path, RailCell cell)
    {
        for (int i = path.Cells.Count - 1; i >= 0; i--)
            if (path.Cells[i] == cell) return i;
        return 0;
    }

    /// <summary>Was vor einem Zug im Weg ist: in welchem Abstand, welches Fahrzeug (null: Gleisende oder Rand der geladenen Welt) und ob es auf derselben Linie steht.</summary>
    private readonly record struct Hit(double Room, RailCar? Car, bool InLine, bool Same, TrackStop Stop);

    /// <summary>Freie Strecke vor dem Zug, höchstens <paramref name="reach"/>; der Weg wächst dabei mit.</summary>
    private Hit Look(Train t, double reach)
    {
        double front = t.Front, middle = t.Cars[^1].At;
        for (int i = t.Path.IndexAt(front - 1e-6); ; i++)
        {
            if (i >= t.Path.Cells.Count)
            {
                if (t.Path.End - front >= reach) return new Hit(reach, null, false, false, TrackStop.None);
                if (t.Path.Grow(world) is var stop && stop != TrackStop.None) return new Hit(t.Path.End - front, null, false, false, stop);
            }
            var cell = t.Path.Cells[i];
            double start = t.Path.StartOf(i);
            if (start - front >= reach) return new Hit(reach, null, false, false, TrackStop.None);
            if (!_over.TryGetValue(cell.Pos, out var cars)) continue;
            Hit? near = null;
            foreach (var o in cars)
            {
                Hit hit;
                if (o.Train == t)
                {
                    // der eigene Schwanz im Kreis: Fährt er in dieselbe Richtung davon, bleibt der Abstand gleich
                    if (start <= o.Front || t.Path.Cells.Take(i).Any(c => (c.Pos, c.From, c.To) == (cell.Pos, cell.From, cell.To))) continue;
                    hit = new Hit(start - front, o, false, false, TrackStop.None);
                }
                else if (Coordinate(t, cell, o) is { } on)
                {
                    if (on.Mid < middle) continue;
                    hit = new Hit(on.Mid - o.Def.Reach - front, o, true, on.Same, TrackStop.None);
                }
                else if (start >= front - 1e-6) hit = new Hit(start - front, o, false, false, TrackStop.None);
                else continue; // schon auf der Weiche: vorbei kommt man, wohin man will
                if (hit.Room < reach && (near is null || hit.Room < near.Value.Room)) near = hit;
            }
            if (near is { } n) return n;
        }
    }

    // ---------------- Kuppeln ----------------

    /// <summary>
    /// Kupplung vorn (<paramref name="end"/> 1) oder hinten (−1) am Fahrzeug: Hängt dort etwas, löst sie sich; steht dort etwas nah genug, hängt es
    /// danach daran.
    /// </summary>
    public CoupleResult Couple(RailCar car, int end)
    {
        if (car.Train is not { } t) return CoupleResult.Nothing;
        if (Coupled(car, end))
        {
            int i = t.Cars.IndexOf(car);
            Split(t, (car.Backward ? -end : end) > 0 ? i + 1 : i);
            Events.Add(new RailEvent(RailEventKind.Uncouple, car));
            return CoupleResult.Uncoupled;
        }
        if ((car.Backward ? -end : end) < 0) t.Flip();
        var hit = Look(t, Wagons.CoupleGap);
        if (hit.Car is not { } o || !hit.InLine || o.Train == t) return CoupleResult.Nothing;
        var other = o.Train!;
        if (t.Loco is not null && other.Loco is not null) return CoupleResult.TwoLocos;
        if (t.Cars.Concat(other.Cars).Count(c => !c.IsLoco) > Wagons.MaxCarts) return CoupleResult.TooLong;
        Unregister(t);
        Unregister(other);
        if (!hit.Same) other.Flip();
        // Beide Wege treffen sich im Gleis, in dem das andere Fahrzeug beginnt
        int theirs = other.Path.IndexAt(other.Back + 1e-6), mine = -1;
        for (int i = t.Path.Cells.Count - 1; i >= 0 && mine < 0; i--)
            if (t.Path.Cells[i] is var c && (c.Pos, c.From, c.To) == (other.Path.Cells[theirs].Pos, other.Path.Cells[theirs].From, other.Path.Cells[theirs].To)) mine = i;
        if (mine < 0)
        {
            Register(t);
            Register(other);
            return CoupleResult.Nothing;
        }
        double shift = t.Path.StartOf(mine) - other.Path.StartOf(theirs), gap = other.Back + shift - t.Front;
        double speed = (t.Speed * t.Mass + other.Speed * other.Mass) / (t.Mass + other.Mass);
        t.Path.Join(mine, other.Path, theirs);
        foreach (var c in t.Cars) c.At += gap;
        foreach (var c in other.Cars)
        {
            c.At += shift;
            c.Train = t;
            t.Cars.Add(c);
        }
        (t.Speed, t.Since) = (speed, Now);
        _trains.Remove(other);
        while (t.Path.Start > t.Back && t.Path.GrowBack(world) == TrackStop.None) { }
        t.Path.Trim(t.Back, t.Front);
        Register(t);
        Events.Add(new RailEvent(RailEventKind.Couple, car));
        return CoupleResult.Coupled;
    }

    /// <summary>Hängt vorn (1) oder hinten (−1) am Fahrzeug ein anderes?</summary>
    public static bool Coupled(RailCar car, int end)
    {
        if (car.Train is not { } t) return false;
        int i = t.Cars.IndexOf(car) + (car.Backward ? -end : end);
        return i >= 0 && i < t.Cars.Count;
    }

    /// <summary>Die Fahrzeuge ab <paramref name="at"/> (von hinten gezählt) zu einem eigenen Zug machen.</summary>
    private void Split(Train t, int at)
    {
        if (at <= 0 || at >= t.Cars.Count) return;
        Unregister(t);
        var ahead = new Train(t.Path.Copy()) { Speed = t.Speed, Since = Now, Handled = t.Handled };
        foreach (var c in t.Cars.Skip(at))
        {
            c.Train = ahead;
            ahead.Cars.Add(c);
        }
        t.Cars.RemoveRange(at, t.Cars.Count - at);
        t.Since = Now;
        t.Path.Trim(t.Back, t.Front);
        ahead.Path.Trim(ahead.Back, ahead.Front);
        _trains.Add(ahead);
        Register(t);
        Register(ahead);
    }
}
