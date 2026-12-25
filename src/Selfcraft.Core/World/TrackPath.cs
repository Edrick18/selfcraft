using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Ein Gleis auf dem Weg eines Zugs: in welchem Block, welches, und von welcher Seite nach welcher es befahren wird.</summary>
public readonly record struct RailCell(BlockPos Pos, ushort Id, int From, int To)
{
    public double Length => Track.Length(Id, From, To);
    public RailCell Turned => this with { From = To, To = From };

    /// <summary>Läuft der Weg auch durch das Gleis <paramref name="now"/>, das jetzt dort liegt? Wie eine Weiche gerade steht, ist gleich.</summary>
    public bool Holds(ushort now)
    {
        if (now == Id) return true;
        if (Track.HighAt(now, From) != Track.HighAt(Id, From) || Track.HighAt(now, To) != Track.HighAt(Id, To)) return false;
        if (Rails.IsSwitch(now))
        {
            var (tip, branch, _) = Track.SwitchOf(now);
            int other = From == tip ? To : To == tip ? From : Track.End;
            return other == (tip ^ 2) || other == branch;
        }
        return From == Track.End ? Track.Exit(now, To) == Track.End : Track.Exit(now, From) == To;
    }
}

/// <summary>Warum ein Weg nicht weiterging.</summary>
public enum TrackStop : byte { None, End, Unloaded }

/// <summary>
/// Der Fahrweg unter einem Zug als eine Linie: Gleise der Reihe nach, von hinten nach vorn, dazu die Strecke bis zu jedem. Ein Zug steht an Stellen
/// dieser Linie, also behalten seine Fahrzeuge ihre Abstände durch jeden Bogen, und eine Weiche, die hinter der Spitze umgestellt wird, trennt ihn nicht.
/// Vorn wächst die Linie nach Bedarf, was hinter dem Zug liegt, fällt weg.
/// </summary>
public sealed class TrackPath
{
    private readonly List<RailCell> _cells = [];
    private readonly List<double> _starts = [];

    /// <summary>Weg aus einem einzigen Gleis; die Stelle 0 ist der Ort <paramref name="spot"/>.</summary>
    public TrackPath(ushort id, TrackSpot spot)
    {
        _cells.Add(new RailCell(spot.Pos, id, spot.From, spot.To));
        _starts.Add(-spot.At);
    }

    public TrackPath(IEnumerable<RailCell> cells, double start)
    {
        foreach (var c in cells)
        {
            _cells.Add(c);
            _starts.Add(start);
            start += c.Length;
        }
        if (_cells.Count == 0) throw new ArgumentException("Ein Weg braucht mindestens ein Gleis.");
    }

    public IReadOnlyList<RailCell> Cells => _cells;
    public double Start => _starts[0];
    public double End => _starts[^1] + _cells[^1].Length;

    /// <summary>Strecke am Anfang des <paramref name="i"/>-ten Gleises.</summary>
    public double StartOf(int i) => _starts[i];

    /// <summary>In welchem Gleis die Stelle <paramref name="s"/> liegt; davor und dahinter das erste und letzte.</summary>
    public int IndexAt(double s)
    {
        int i = _starts.Count - 1;
        while (i > 0 && _starts[i] > s) i--;
        return i;
    }

    public TrackSpot Spot(double s)
    {
        int i = IndexAt(s);
        var c = _cells[i];
        return new TrackSpot(c.Pos, c.From, c.To, System.Math.Clamp(s - _starts[i], 0, c.Length));
    }

    /// <summary>Ort und Fahrtrichtung an der Stelle <paramref name="s"/> (<see cref="Track.Place"/>).</summary>
    public (Vec3d At, Vec3d Ahead) Place(double s) => Track.Place(_cells[IndexAt(s)].Id, Spot(s));

    /// <summary>Vorn ein Gleis weiter.</summary>
    public TrackStop Grow(IBlockAccess world)
    {
        var c = _cells[^1];
        if (Ahead(world, c, out var next) is var stop && stop != TrackStop.None) return stop;
        _starts.Add(End);
        _cells.Add(next);
        return TrackStop.None;
    }

    /// <summary>Hinten ein Gleis weiter.</summary>
    public TrackStop GrowBack(IBlockAccess world)
    {
        if (Ahead(world, _cells[0].Turned, out var next) is var stop && stop != TrackStop.None) return stop;
        double start = _starts[0] - next.Length;
        _cells.Insert(0, next.Turned);
        _starts.Insert(0, start);
        return TrackStop.None;
    }

    private static TrackStop Ahead(IBlockAccess world, RailCell c, out RailCell next)
    {
        next = default;
        if (c.To == Track.End) return TrackStop.End;
        var (dx, dz) = Facings.Dir(c.To);
        var n = c.Pos.Offset(dx, Track.HighAt(c.Id, c.To) ? 1 : 0, dz);
        if (!world.IsLoaded(n.X, n.Y, n.Z) || !world.IsLoaded(n.X, n.Y - 1, n.Z)) return TrackStop.Unloaded;
        if (Track.Next(world, c.Pos, c.Id, c.To) is not { } on) return TrackStop.End;
        next = new RailCell(on.Pos, world.GetBlock(on.Pos.X, on.Pos.Y, on.Pos.Z), on.From, on.To);
        return Closed(world, next) ? TrackStop.End : TrackStop.None;
    }

    /// <summary>Auf einer Steigung ragt ein Fahrzeug in den Block darüber: Ist der zugebaut, geht es dort nicht weiter.</summary>
    private static bool Closed(IBlockAccess world, RailCell c) =>
        (Track.HighAt(c.Id, c.From) || Track.HighAt(c.Id, c.To)) && BlockRegistry.IsSolid(world.GetBlock(c.Pos.X, c.Pos.Y + 1, c.Pos.Z));

    /// <summary>Nur behalten, was zwischen den beiden Stellen liegt.</summary>
    public void Trim(double from, double to)
    {
        int last = _cells.Count - 1;
        while (last > 0 && _starts[last] >= to) last--;
        _cells.RemoveRange(last + 1, _cells.Count - last - 1);
        _starts.RemoveRange(last + 1, _starts.Count - last - 1);
        int first = 0;
        while (first < _cells.Count - 1 && _starts[first + 1] <= from) first++;
        _cells.RemoveRange(0, first);
        _starts.RemoveRange(0, first);
    }

    /// <summary>Derselbe Weg andersherum: Die Stelle s liegt danach bei −s.</summary>
    public void Flip()
    {
        double end = End;
        _cells.Reverse();
        for (int i = 0; i < _cells.Count; i++) _cells[i] = _cells[i].Turned;
        double at = -end;
        for (int i = 0; i < _cells.Count; i++)
        {
            _starts[i] = at;
            at += _cells[i].Length;
        }
    }

    /// <summary>Ein eigener Weg mit denselben Gleisen und Stellen.</summary>
    public TrackPath Copy() => new(_cells, Start);

    /// <summary>Hinter dem Gleis <paramref name="mine"/> weiter mit dem, was in <paramref name="other"/> hinter dem Gleis <paramref name="theirs"/> kommt.</summary>
    public void Join(int mine, TrackPath other, int theirs)
    {
        _cells.RemoveRange(mine + 1, _cells.Count - mine - 1);
        _starts.RemoveRange(mine + 1, _starts.Count - mine - 1);
        for (int j = theirs + 1; j < other._cells.Count; j++)
        {
            _starts.Add(End);
            _cells.Add(other._cells[j]);
        }
    }

    /// <summary>Das Gleis an einer Stelle austauschen (eine Weiche, die der Zug umgelegt hat).</summary>
    internal void Renew(int i, ushort id) => _cells[i] = _cells[i] with { Id = id };
}
