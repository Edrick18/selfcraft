using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Ein Quader in Weltkoordinaten (Blöcke).</summary>
public readonly record struct SpanBox(double X0, double Y0, double Z0, double X1, double Y1, double Z1)
{
    public bool Touches(double x0, double y0, double z0, double x1, double y1, double z1) => X1 > x0 && X0 < x1 && Y1 > y0 && Y0 < y1 && Z1 > z0 && Z0 < z1;

    /// <summary>Trifft der Strahl den Quader? Die Entfernung (0: er beginnt darin), sonst null.</summary>
    public double? Hit(Vec3d eye, Vec3d look, double reach)
    {
        double near = 0, far = reach;
        foreach (var (o, d, lo, hi) in (ReadOnlySpan<(double, double, double, double)>)[(eye.X, look.X, X0, X1), (eye.Y, look.Y, Y0, Y1), (eye.Z, look.Z, Z0, Z1)])
        {
            if (System.Math.Abs(d) < 1e-9)
            {
                if (o < lo || o > hi) return null;
                continue;
            }
            double a = (lo - o) / d, b = (hi - o) / d;
            if (a > b) (a, b) = (b, a);
            (near, far) = (System.Math.Max(near, a), System.Math.Min(far, b));
            if (near > far) return null;
        }
        return near;
    }
}

/// <summary>
/// Eine Hängebrücke zwischen zwei Pfostenpaaren: zwei Tragseile am Boden, zwei Geländerseile, dazwischen quer liegende Bretter. Sie ist kein Block, aber fest:
/// Man geht auf den Brettern, wo eines fehlt, ist ein Loch. Sie hängt in der Mitte durch; das Schwanken zeigt nur das Bild (<see cref="BridgeSway"/>).
///
/// <para>Gerechnet wird längs (die Achse, auf der die Paare auseinander stehen) und quer. Beide Paare stehen gleich breit und quer zur selben Achse; seitlich und in
/// der Höhe dürfen sie versetzt sein.</para>
/// </summary>
/// <param name="A">Pfosten mit der kleineren Längs- und Querkoordinate; der zweite des Paars steht <paramref name="Width"/> Blöcke weiter quer.</param>
/// <param name="Make">0 Hanfseil, 1 Kette, 2 Stahlseil.</param>
/// <param name="Planks">Je halben Block ein Brett: 0 fehlt, sonst Holzart + 1.</param>
public sealed record Footbridge(int Id, BlockPos A, BlockPos B, bool AlongX, byte Width, byte Make, byte[] Planks)
{
    /// <summary>Abstand der Pfosten eines Paars (Blöcke): ein oder zwei freie Felder dazwischen. Vorläufig wie alle Zahlen hier.</summary>
    public const int LeastWidth = 2, MostWidth = 3;

    public const int LeastLength = 3;

    /// <summary>Höchstlängen nach Ausführung.</summary>
    public static readonly int[] MostLength = [24, 32, 48];

    /// <summary>Durchhang in der Mitte als Anteil der Länge: Hanf gibt nach, Stahl bleibt straff.</summary>
    public static readonly double[] SagShare = [0.06, 0.05, 0.03];

    /// <summary>Steiler darf es von Ufer zu Ufer nicht sein, schräger seitlich auch nicht.</summary>
    public const double MostSlope = 0.35, MostSkew = 0.5;

    /// <summary>Länge eines Bretts (Blöcke), Dicke, Lage der Oberkante über dem Boden an den Ufern, Höhe der Geländerseile.</summary>
    public const double Board = 0.5, Thick = 0.1, Lift = 0.05, RailHeight = 0.95;

    /// <summary>So weit reichen die Bretter an die Tragseile heran, so dick ist das Geländer als Körper.</summary>
    public const double Edge = 0.16, RailHalf = 0.05;

    /// <summary>In so kurzen Stücken steigt der Boden an.</summary>
    private const double Slice = 0.25;

    public static string MakeName(int make) => make switch { 0 => "Hanfseil", 1 => "Eisenkette", _ => "Stahlseil" };

    public int MainA => AlongX ? A.X : A.Z;
    public int MainB => AlongX ? B.X : B.Z;
    public int SideA => AlongX ? A.Z : A.X;
    public int SideB => AlongX ? B.Z : B.X;

    public int Length => MainB - MainA;
    public double From => MainA + 0.5;
    public double To => MainB + 0.5;
    public int Boards => Length * 2;
    public double Sag => SagShare[Make] * Length;

    /// <summary>Seile für diese Entfernung: vier Stränge, ein Stück reicht gut fünf Blöcke.</summary>
    public static int RopeCost(double length) => System.Math.Max(2, (int)System.Math.Ceiling(length * 0.75));

    public double Span => new Vec3d(B.X - A.X, B.Y - A.Y, B.Z - A.Z).Length;

    /// <summary>Anteil des Wegs; über den Pfosten selbst bleibt die Brücke noch eben auf dem Ufer liegen.</summary>
    private double Share(double u) => System.Math.Clamp((u - From - 0.5) / (Length - 1), 0, 1);

    /// <summary>Oberkante der Bretter bei der Längskoordinate <paramref name="u"/>.</summary>
    public double Height(double u)
    {
        double s = Share(u);
        return A.Y + Lift + (B.Y - A.Y) * s - Sag * 4 * s * (1 - s);
    }

    /// <summary>Wo das linke Tragseil läuft (quer); das rechte liegt <see cref="Width"/> weiter.</summary>
    public double Side(double u) => SideA + 0.5 + (SideB - SideA) * Share(u);

    /// <summary>Anfang und Ende eines Bretts längs.</summary>
    public (double From, double To) BoardAt(int k) => (From + k * Board, From + (k + 1) * Board);

    public Vec3d World(double along, double y, double across) => AlongX ? new(along, y, across) : new(across, y, along);

    public double Along(Vec3d p) => AlongX ? p.X : p.Z;
    public double Across(Vec3d p) => AlongX ? p.Z : p.X;

    /// <summary>Die vier Pfosten.</summary>
    public BlockPos[] Posts() => [A, Beside(A), B, Beside(B)];

    private BlockPos Beside(BlockPos p) => AlongX ? p.Offset(0, 0, Width) : p.Offset(Width, 0, 0);

    private SpanBox Box(double u0, double u1, double y0, double y1, double v0, double v1) => AlongX ? new(u0, y0, v0, u1, y1, v1) : new(v0, y0, u0, v1, y1, u1);

    /// <summary>Die Körper eines Bretts: zwei kurze Stücke, jedes auf seiner Höhe.</summary>
    public IEnumerable<SpanBox> BoardBoxes(int k)
    {
        var (from, _) = BoardAt(k);
        for (int i = 0; i < 2; i++)
        {
            double u = from + i * Slice, top = Height(u + Slice / 2), side = Side(u + Slice / 2);
            yield return Box(u, u + Slice, top - Thick, top, side + Edge, side + Width - Edge);
        }
    }

    /// <summary>Die Körper der beiden Geländer neben dem Brett <paramref name="k"/>.</summary>
    public IEnumerable<SpanBox> RailBoxes(int k)
    {
        var (from, _) = BoardAt(k);
        for (int i = 0; i < 2; i++)
        {
            double u = from + i * Slice, top = Height(u + Slice / 2), side = Side(u + Slice / 2);
            for (int k2 = 0; k2 < 2; k2++) yield return Box(u, u + Slice, top - Thick, top + RailHeight, side + k2 * Width - RailHalf, side + k2 * Width + RailHalf);
        }
    }

    /// <summary>Trifft der Blick die Brücke? Entfernung und das Brett dort (auch ein fehlendes), sonst null.</summary>
    public (double At, int Board)? Hit(Vec3d eye, Vec3d look, double reach)
    {
        double along = Along(eye);
        if (along < From - reach || along > To + reach) return null;
        (double At, int Board)? best = null;
        int first = System.Math.Max(0, (int)((along - reach - From) / Board)), last = System.Math.Min(Boards - 1, (int)((along + reach - From) / Board));
        for (int k = first; k <= last; k++)
            foreach (var box in BoardBoxes(k).Concat(RailBoxes(k)))
                if (box.Hit(eye, look, best?.At ?? reach) is { } at && (best is null || at < best.Value.At)) best = (at, k);
        return best;
    }

    /// <summary>Steht oder geht ein Körper an dieser Stelle auf der Brücke? Dann seine Längskoordinate.</summary>
    public double? Carries(Vec3d feet, double above = 0.6)
    {
        double u = Along(feet);
        if (u <= From || u >= To) return null;
        double v = Across(feet) - Side(u), y = feet.Y - Height(u);
        return v > -0.1 && v < Width + 0.1 && y > -0.3 && y < above ? u : null;
    }

    /// <summary>Liegt der Brückenboden oder der Platz eines fehlenden Bretts in diesem Block?</summary>
    public bool In(BlockPos p)
    {
        int u = AlongX ? p.X : p.Z;
        if (u + 1 <= From || u >= To) return false;
        for (int k = System.Math.Max(0, (int)((u - From) / Board) - 1); k < Boards && From + k * Board < u + 1; k++)
            foreach (var box in BoardBoxes(k))
                if (box.Touches(p.X, p.Y, p.Z, p.X + 1, p.Y + 1 - Lift - 1e-6, p.Z + 1)) return true; // an den Ufern liegt sie auf dem Block auf
        return false;
    }

    /// <summary>
    /// Die Brücke zwischen den Pfostenpaaren, zu denen die beiden angeklickten gehören, oder der Grund, warum es keine gibt. <paramref name="post"/>: Steht dort ein Pfosten?
    /// </summary>
    public static (Footbridge? Bridge, string? No) Between(int id, BlockPos a, BlockPos b, int make, Func<BlockPos, bool> post)
    {
        int dx = System.Math.Abs(a.X - b.X), dz = System.Math.Abs(a.Z - b.Z);
        bool alongX = dx >= dz;
        int length = alongX ? dx : dz;
        if (length < LeastLength) return (null, $"Das ist zu kurz: Von Pfosten zu Pfosten müssen es wenigstens {LeastLength} Blöcke sein.");
        if (length > MostLength[make]) return (null, $"Das ist zu weit: {MakeName(make)} reicht höchstens {MostLength[make]} Blöcke.");
        if ((alongX ? a.X > b.X : a.Z > b.Z)) (a, b) = (b, a);
        if (System.Math.Abs(a.Y - b.Y) > length * MostSlope) return (null, "Das ist zu steil: Die Ufer müssen näher an einer Höhe liegen.");
        // der zweite Pfosten jedes Paars steht quer daneben, bei beiden gleich weit
        for (int width = LeastWidth; width <= MostWidth; width++)
            foreach (int sa in (int[])[0, -width])
                foreach (int sb in (int[])[0, -width])
                {
                    BlockPos la = Aside(a, sa), lb = Aside(b, sb);
                    if (!post(la) || !post(Aside(la, width)) || !post(lb) || !post(Aside(lb, width))) continue;
                    if (System.Math.Abs(alongX ? la.Z - lb.Z : la.X - lb.X) > length * MostSkew) continue;
                    return (new Footbridge(id, la, lb, alongX, (byte)width, (byte)make, new byte[length * 2]), null);
                }
        return (null, "Auf jeder Seite müssen zwei Brückenpfosten auf gleicher Höhe nebeneinander stehen, mit ein oder zwei freien Feldern dazwischen.");

        BlockPos Aside(BlockPos p, int by) => alongX ? p.Offset(0, 0, by) : p.Offset(by, 0, 0);
    }

    public bool Equals(Footbridge? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => Id;
}

/// <summary>
/// Wie eine Hängebrücke im Bild nachgibt: Sie senkt sich unter jedem, der darauf ist, und schwingt quer, solange jemand geht. Die Körper bleiben, wo sie sind;
/// Kamera, Figuren und Tiere bekommen denselben Versatz wie die Bretter unter ihnen.
/// </summary>
public sealed class BridgeSway
{
    /// <summary>Senkung in der Mitte je Mensch und Ausschlag quer (Blöcke), nach Ausführung; vorläufig.</summary>
    private static readonly double[] Give = [0.2, 0.13, 0.06], Swing = [0.1, 0.06, 0.025];

    private const double MostDip = 0.45, MostSwing = 0.16, Follow = 7, Calm = 0.55;

    private readonly Dictionary<int, (double At, double Weight)> _loads = new();
    private double _swing, _phase, _bounce;

    /// <summary>Bewegt sich noch etwas?</summary>
    public bool Moves => _loads.Count > 0 || _swing > 1e-3;

    /// <summary>Ein Bild weiter. <paramref name="on"/>: wer darauf ist (Kennung, Längskoordinate, Gewicht in Menschen, Tempo).</summary>
    public void Update(Footbridge bridge, IReadOnlyList<(int Who, double At, double Weight, double Speed)> on, double dt)
    {
        double t = 1 - System.Math.Exp(-Follow * dt), push = 0;
        foreach (int gone in _loads.Keys.Where(k => !on.Any(o => o.Who == k)).ToList())
        {
            var was = _loads[gone];
            if (was.Weight < 0.01) _loads.Remove(gone);
            else _loads[gone] = was with { Weight = was.Weight * (1 - t) };
        }
        foreach (var (who, at, weight, speed) in on)
        {
            var was = _loads.TryGetValue(who, out var known) ? known : (At: at, Weight: 0);
            _loads[who] = (at, was.Weight + (weight - was.Weight) * t);
            double middle = System.Math.Sin(System.Math.PI * System.Math.Clamp((at - bridge.From) / bridge.Length, 0, 1));
            push += weight * System.Math.Min(1.5, speed / 4) * middle;
        }
        double want = System.Math.Min(MostSwing, Swing[bridge.Make] * push);
        _swing += (want - _swing) * (1 - System.Math.Exp(-(want > _swing ? 1.6 : Calm) * dt));
        double pace = System.Math.PI * 2 * System.Math.Clamp(3.2 / System.Math.Sqrt(bridge.Length), 0.45, 1.3); // längere schwingen langsamer
        _phase = (_phase + pace * dt) % (System.Math.PI * 2);
        _bounce = (_bounce + pace * 2.1 * dt) % (System.Math.PI * 2);
    }

    /// <summary>Um so viel ist die Brücke bei dieser Längskoordinate nach unten und quer verschoben.</summary>
    public (double Down, double Across) Offset(Footbridge bridge, double u)
    {
        double s = System.Math.Clamp((u - bridge.From - 0.5) / (bridge.Length - 1), 0, 1), down = 0;
        if (s is 0 or 1) return (0, 0);
        foreach (var (at, weight) in _loads.Values)
        {
            // ein gespanntes Seil mit einer Last: zwei Geraden, am tiefsten unter der Last, in der Mitte tiefer als am Ufer
            double l = System.Math.Clamp((at - bridge.From - 0.5) / (bridge.Length - 1), 0.02, 0.98);
            double share = s < l ? s / l : (1 - s) / (1 - l);
            down += Give[bridge.Make] * weight * 4 * l * (1 - l) * (share * share * (3 - 2 * share)) * System.Math.Min(1, bridge.Length / 10.0);
        }
        double arch = System.Math.Sin(System.Math.PI * s);
        return (System.Math.Min(MostDip, down) + _swing * 0.35 * arch * System.Math.Sin(_bounce), _swing * arch * System.Math.Sin(_phase));
    }
}
