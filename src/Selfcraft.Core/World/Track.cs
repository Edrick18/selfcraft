using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Wo ein Fahrzeug auf den Gleisen steht: im Block <paramref name="Pos"/>, unterwegs von Seite <paramref name="From"/> nach
/// <paramref name="To"/> (<see cref="Facings.Dir"/>; <see cref="Track.End"/>: das Gleisende in der Blockmitte), <paramref name="At"/> Blöcke
/// hinter dem Anfang. Vorn ist, wohin <paramref name="To"/> zeigt.
/// </summary>
public readonly record struct TrackSpot(BlockPos Pos, int From, int To, double At);

/// <summary>
/// Fahrweg der Lorenbahn (<see cref="Rails"/>): welche Seiten ein Gleis verbindet, wie es weitergeht und wo man darauf steht. Reine
/// Rechnung; Server, Bild und Tests nehmen dieselbe.
/// </summary>
public static class Track
{
    /// <summary>Statt einer Seite: das Gleisende am Prellbock.</summary>
    public const int End = -1;

    /// <summary>Oberkante der Schienen über dem Boden des Gleises (Blöcke).</summary>
    public const double RailTop = 3 / 16.0;

    /// <summary>So weit neben der Mitte liegen die Schienen (Blöcke).</summary>
    public const double Gauge = 5 / 16.0;

    /// <summary>Wohin führt das Gleis, wenn man über Seite <paramref name="from"/> kommt? Null: Dort ist kein Gleis.</summary>
    public static int? Exit(ushort id, int from)
    {
        if (Rails.IsRail(id))
        {
            int n = id - Rails.Rail;
            if (n < 2) return (from & 1) == n ? from ^ 2 : null;
            if (n < 6) return ((from ^ n - 2) & 1) == 0 ? from ^ 2 : null;
            int a = n - 6, b = a + 1 & 3;
            return from == a ? b : from == b ? a : null;
        }
        if (Rails.IsHalt(id)) return (from & 1) == id - Rails.Halt ? from ^ 2 : null;
        if (Rails.IsBuffer(id)) return from == id - Rails.Buffer ? End : null;
        if (!Rails.IsSwitch(id)) return null;
        var (tip, branch, set) = SwitchOf(id);
        if (from == tip) return set ? branch : tip ^ 2;
        return from == (tip ^ 2) || from == branch ? tip : null; // gegen die Spitze drückt das Rad die Zunge selbst herum
    }

    /// <summary>Weiche: Seite der Spitze, Seite des Abzweigs und ob sie auf Abzweig steht.</summary>
    public static (int Tip, int Branch, bool Set) SwitchOf(ushort id)
    {
        int n = id - Rails.Switch, tip = n & 3;
        return (tip, tip + ((n & 4) != 0 ? 3 : 1) & 3, (n & 8) != 0);
    }

    /// <summary>Liegt das Gleis an dieser Seite einen Block höher (oberes Ende einer Steigung)?</summary>
    public static bool HighAt(ushort id, int side) => Rails.IsRail(id) && id - Rails.Rail is >= 2 and < 6 and var n && n - 2 == side;

    /// <summary>Länge des Wegs durch den Block.</summary>
    public static double Length(ushort id, int from, int to) =>
        from == End || to == End ? 0.5
        : ((from ^ to) & 1) != 0 ? System.Math.PI / 4
        : HighAt(id, from) || HighAt(id, to) ? System.Math.Sqrt(2) : 1;

    /// <summary>
    /// Der nächste Block, wenn man diesen über Seite <paramref name="side"/> verlässt, und wie es dort weitergeht. Null: Das Gleis hört auf.
    /// </summary>
    public static (BlockPos Pos, int From, int To)? Next(IBlockAccess world, BlockPos pos, ushort id, int side)
    {
        if (side == End) return null;
        var (dx, dz) = Facings.Dir(side);
        var n = pos.Offset(dx, HighAt(id, side) ? 1 : 0, dz);
        int from = side ^ 2;
        ushort same = world.GetBlock(n.X, n.Y, n.Z);
        if (Exit(same, from) is { } on && !HighAt(same, from)) return (n, from, on);
        var low = n.Offset(0, -1, 0);
        ushort under = world.GetBlock(low.X, low.Y, low.Z);
        return HighAt(under, from) && Exit(under, from) is { } down ? (low, from, down) : null;
    }

    /// <summary>Derselbe Ort, andersherum betrachtet.</summary>
    public static TrackSpot Turned(ushort id, TrackSpot s) => new(s.Pos, s.To, s.From, Length(id, s.From, s.To) - s.At);

    /// <summary>
    /// Fährt <paramref name="way"/> Blöcke weiter, mit Minus rückwärts; vorn bleibt vorn. <c>Left</c>: So viel vom Weg blieb übrig, weil das
    /// Gleis aufhört (mit demselben Vorzeichen), sonst 0.
    /// </summary>
    public static (TrackSpot Spot, double Left) Move(IBlockAccess world, TrackSpot s, double way)
    {
        if (way < 0)
        {
            var (back, rest) = Move(world, Turned(world.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z), s), -way);
            return (Turned(world.GetBlock(back.Pos.X, back.Pos.Y, back.Pos.Z), back), -rest);
        }
        while (true)
        {
            ushort id = world.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z);
            double length = Length(id, s.From, s.To);
            if (s.At + way <= length) return (s with { At = s.At + way }, 0);
            way -= length - s.At;
            if (Next(world, s.Pos, id, s.To) is not { } n) return (s with { At = length }, way);
            s = new TrackSpot(n.Pos, n.From, n.To, 0);
        }
    }

    /// <summary>Ort in der Welt (Boden des Gleises, ohne <see cref="RailTop"/>) und Fahrtrichtung (Länge 1).</summary>
    public static (Vec3d At, Vec3d Ahead) Place(ushort id, TrackSpot s)
    {
        double t = s.At / Length(id, s.From, s.To);
        Vec3d start = Edge(s.From), goal = Edge(s.To);
        var origin = new Vec3d(s.Pos.X, s.Pos.Y, s.Pos.Z);
        if (s.From != End && s.To != End && ((s.From ^ s.To) & 1) != 0)
        {
            var center = start + goal - new Vec3d(0.5, 0, 0.5);
            Vec3d a = start - center, b = goal - center;
            double turn = t * System.Math.PI / 2, cos = System.Math.Cos(turn), sin = System.Math.Sin(turn);
            return (origin + center + a * cos + b * sin, (b * cos - a * sin).Normalized());
        }
        start = start with { Y = HighAt(id, s.From) ? 1 : 0 };
        goal = goal with { Y = HighAt(id, s.To) ? 1 : 0 };
        return (origin + start + (goal - start) * t, (goal - start).Normalized());
    }

    /// <summary>Mitte einer Seite, beim Gleisende die Blockmitte.</summary>
    private static Vec3d Edge(int side)
    {
        if (side == End) return new Vec3d(0.5, 0, 0.5);
        var (dx, dz) = Facings.Dir(side);
        return new Vec3d(0.5 + dx * 0.5, 0, 0.5 + dz * 0.5);
    }

    /// <summary>Die Mitte des Gleises an dieser Stelle, nach vorn so gut es geht in Richtung <paramref name="facing"/>. Null: kein Gleis.</summary>
    public static TrackSpot? Middle(IBlockAccess world, BlockPos pos, int facing)
    {
        ushort id = world.GetBlock(pos.X, pos.Y, pos.Z);
        foreach (int from in (int[])[facing ^ 2, facing + 1 & 3, facing + 3 & 3, facing & 3])
            if (Exit(id, from) is { } to) return new TrackSpot(pos, from, to, Length(id, from, to) / 2);
        return null;
    }
}
