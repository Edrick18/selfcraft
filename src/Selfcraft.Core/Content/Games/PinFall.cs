namespace Selfcraft.Core.Content;

/// <summary>Lage eines Kegels: Schwerpunkt und Drehung, in Blöcken ab der Mitte des Kegelstands (Y ab der Lauffläche, Z vom Werfer weg, X nach rechts).</summary>
public readonly record struct PinPose(float X, float Y, float Z, float Qx, float Qy, float Qz, float Qw, bool Away);

/// <summary>
/// Der Stoß: eine Kugel, neun Kegel, Boden, Wände und der Fang, als kleine Starrkörperrechnung mit festen Schritten. Sie benutzt nur die vier
/// Grundrechenarten und Wurzeln, darum kommt bei Server und Spielern aus demselben Wurf dasselbe heraus: Übertragen wird nur der Wurf, gewertet wird, was
/// der Server sieht.
/// </summary>
public sealed class PinFall
{
    public const int Pins = 9, King = 4;
    public const double StepSeconds = 1.0 / 240;

    /// <summary>Halbmesser der Kugel; Höhe eines Kegels und seines Schwerpunkts.</summary>
    public const double BallRadius = 0.08, PinHeight = 0.42, PinMiddle = 0.175;

    /// <summary>Halbe Breite der Lauffläche, Mitte und Tiefe der Rinnen, Wände, Boden und Rückwand des Fangs.</summary>
    public const double HalfLane = 0.294, GutterAt = 0.378, PitFloor = -0.21875, Wall = 0.4625, BackWall = 1.36, DeckEnd = 0.5;

    /// <summary>Abstand zweier Reihen; die Kegel stehen in einer Raute, der König in der Mitte.</summary>
    public const double RowGap = 0.191;

    public static readonly (double X, double Z)[] Spots =
        [(0, -2 * RowGap), (-RowGap, -RowGap), (RowGap, -RowGap), (-2 * RowGap, 0), (0, 0), (2 * RowGap, 0), (-RowGap, RowGap), (RowGap, RowGap), (0, 2 * RowGap)];

    private readonly record struct V(double X, double Y, double Z)
    {
        public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V operator *(V a, double k) => new(a.X * k, a.Y * k, a.Z * k);
        public double Dot(V b) => X * b.X + Y * b.Y + Z * b.Z;
        public V Cross(V b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
        public double Length => System.Math.Sqrt(X * X + Y * Y + Z * Z);
    }

    private sealed class Body
    {
        public V P, Speed, Spin, Axis = new(0, 1, 0);
        public double Qx, Qy, Qz, Qw = 1, Still, InvMass, InvAcross, InvAlong;
        public bool Away, Asleep;

        public V Turn(V r) => r * InvAcross + Axis * (Axis.Dot(r) * (InvAlong - InvAcross));
        public V At(V arm) => Speed + Spin.Cross(arm);

        /// <summary>Richtung im Raum zu einer Richtung im Körper.</summary>
        public V Out(V v)
        {
            var u = new V(Qx, Qy, Qz);
            var t = u.Cross(v) * 2;
            return v + t * Qw + u.Cross(t);
        }
    }

    private struct Contact
    {
        public Body A;
        public Body? B;
        public V ArmA, ArmB, N, T1, T2;
        public double KN, K1, K2, Want, Sum, Sum1, Sum2, Rub;
    }

    private readonly Body[] _pins = new Body[Pins];
    private readonly Body _ball = new();
    private Contact[] _contacts = new Contact[128];
    private int _count;
    private bool _rolling, _gutter;
    private double _quiet, _afterDeck;

    /// <summary>Umriss eines Kegels als Kette von Kugeln: Höhe über dem Schwerpunkt, Halbmesser.</summary>
    private static readonly (double Y, double R)[] Shape = [(-0.145, 0.03), (-0.09, 0.043), (-0.035, 0.05), (0.03, 0.042), (0.09, 0.028), (0.15, 0.022), (0.212, 0.032)];

    private const double Foot = 0.026, Gravity = 9.81;

    /// <summary>Sechs Stellen am Rand des Fußes; fest hingeschrieben, damit kein Sinus gebraucht wird.</summary>
    private static readonly V[] FootRing = [new(Foot, -PinMiddle, 0), new(Foot / 2, -PinMiddle, Foot * 0.8660254), new(-Foot / 2, -PinMiddle, Foot * 0.8660254), new(-Foot, -PinMiddle, 0),
        new(-Foot / 2, -PinMiddle, -Foot * 0.8660254), new(Foot / 2, -PinMiddle, -Foot * 0.8660254)];

    public PinFall(IReadOnlyList<PinPose> poses)
    {
        for (int i = 0; i < Pins; i++)
        {
            var b = _pins[i] = new Body { InvMass = 1 / 1.75, InvAcross = 1 / 0.0266, InvAlong = 1 / 0.0016, Asleep = true };
            var p = i < poses.Count ? poses[i] : Upright(i);
            (b.P, b.Qx, b.Qy, b.Qz, b.Qw, b.Away) = (new V(p.X, p.Y, p.Z), p.Qx, p.Qy, p.Qz, p.Qw, p.Away);
            Normalize(b);
        }
        (_ball.InvMass, _ball.InvAcross, _ball.InvAlong) = (1 / 2.85, 1 / (0.4 * 2.85 * BallRadius * BallRadius), 1 / (0.4 * 2.85 * BallRadius * BallRadius));
        _ball.Asleep = _ball.Away = true;
    }

    public static PinPose Upright(int i) => new((float)Spots[i].X, (float)PinMiddle, (float)Spots[i].Z, 0, 0, 0, 1, false);

    public static PinPose[] AllUpright() => [.. Enumerable.Range(0, Pins).Select(Upright)];

    /// <summary>Steht der Kegel noch? Ein verschobener gilt als stehend, solange er aufrecht auf dem Stand ist.</summary>
    public static bool Stands(PinPose p)
    {
        double up = 1 - 2.0 * (p.Qx * p.Qx + p.Qz * p.Qz);
        return !p.Away && up > 0.94 && p.Y > PinMiddle - 0.03 && p.Z is > -0.5f and < 0.5f;
    }

    /// <summary>Wirft die Kugel: seitlich neben der Mitte, so weit vor dem Stand, mit dieser Geschwindigkeit (Blöcke je Sekunde).</summary>
    public void Throw(double x, double distance, double sideways, double forward)
    {
        _ball.P = new V(x, BallRadius, -distance);
        _ball.Speed = new V(sideways, 0, forward);
        _ball.Spin = new V(forward / BallRadius, 0, -sideways / BallRadius); // sie rollt von Anfang an
        (_ball.Qx, _ball.Qy, _ball.Qz, _ball.Qw) = (0, 0, 0, 1);
        _ball.Away = _ball.Asleep = false;
        (_rolling, _gutter, InGutter, Done, Seconds, _quiet, _afterDeck) = (true, false, false, false, 0, 0, 0);
    }

    public double Seconds { get; private set; }

    /// <summary>Ist alles zur Ruhe gekommen?</summary>
    public bool Done { get; private set; }

    /// <summary>Lief sie in die Rinne?</summary>
    public bool InGutter { get; private set; }

    /// <summary>Stärkster Aufprall seit dem letzten Abfragen, für den Klang.</summary>
    public double Knock { get; private set; }

    public double TakeKnock()
    {
        double k = Knock;
        Knock = 0;
        return k;
    }

    public (double X, double Y, double Z, double Qx, double Qy, double Qz, double Qw) Ball => (_ball.P.X, _ball.P.Y, _ball.P.Z, _ball.Qx, _ball.Qy, _ball.Qz, _ball.Qw);

    public double BallSpeed => _ball.Asleep ? 0 : _ball.Speed.Length;

    public PinPose Pose(int i) => _pins[i] is var b ? new((float)b.P.X, (float)b.P.Y, (float)b.P.Z, (float)b.Qx, (float)b.Qy, (float)b.Qz, (float)b.Qw, b.Away) : default;

    public PinPose[] Poses() => [.. Enumerable.Range(0, Pins).Select(Pose)];

    /// <summary>Rechnet um so viele Schritte weiter.</summary>
    public void Run(int steps)
    {
        for (int i = 0; i < steps && !Done; i++) Step();
    }

    /// <summary>Rechnet bis zum Ende.</summary>
    public void Finish()
    {
        while (!Done) Step();
    }

    private static double Floor(double x, double z) => z > DeckEnd || z < -DeckEnd && (x > HalfLane || x < -HalfLane) ? PitFloor : 0;

    private void Step()
    {
        const double h = StepSeconds;
        Seconds += h;
        if (_rolling) Roll(h);
        _count = 0;
        for (int i = 0; i < Pins; i++)
        {
            var b = _pins[i];
            if (b.Away || b.Asleep) continue;
            b.Speed = b.Speed + new V(0, -Gravity * h, 0);
            Around(b);
            for (int k = 0; k < Pins; k++)
                if (k != i && !_pins[k].Away && (k > i || _pins[k].Asleep)) Meet(b, _pins[k]);
        }
        if (!_ball.Away && !_gutter && _ball.P.Z > -1.3)
        {
            if (!_ball.Asleep && !_rolling) _ball.Speed = _ball.Speed + new V(0, -Gravity * h, 0);
            foreach (var pin in _pins)
                if (!pin.Away && (!pin.Asleep || !_ball.Asleep)) Strike(pin);
            if (!_rolling && !_ball.Asleep) BallAround();
        }
        Solve();
        bool still = true;
        foreach (var b in _pins)
            if (!b.Away && !b.Asleep)
            {
                Move(b, h);
                still &= Rest(b, h);
            }
        if (!_ball.Away && !_ball.Asleep && !_rolling)
        {
            Move(_ball, h);
            if (_ball.P.Z > DeckEnd) Brake(_ball, 1 - 2.2 * h); // auf der Matte des Fangs
            still &= Rest(_ball, h);
        }
        if (_rolling) still = false;
        else _afterDeck += h;
        _quiet = still ? _quiet + h : 0;
        Done = _quiet > 0.2 || _afterDeck > 9 || Seconds > 25;
    }

    /// <summary>Auf der Bahn rollt die Kugel einfach geradeaus; neben der Lauffläche läuft sie in der Rinne unter dem Stand hindurch in den Fang.</summary>
    private void Roll(double h)
    {
        var b = _ball;
        double slow = (_gutter ? 0.5 : 0.16) * h, pace = b.Speed.Length;
        if (pace > 1) b.Speed = b.Speed * (1 - slow / pace);
        if (!_gutter && b.P.Z < -DeckEnd && (b.P.X > HalfLane || b.P.X < -HalfLane))
        {
            _gutter = InGutter = true;
            b.Speed = new V(0, 0, b.Speed.Z * 0.92);
            Knock = System.Math.Max(Knock, 1.5);
        }
        if (_gutter)
        {
            double to = b.P.X > 0 ? GutterAt : -GutterAt;
            b.P = new V(b.P.X + (to - b.P.X) * 14 * h, System.Math.Max(PitFloor + BallRadius, b.P.Y - 1.4 * h), b.P.Z);
        }
        b.Spin = new V(b.Speed.Z / BallRadius, 0, -b.Speed.X / BallRadius);
        b.P = b.P + b.Speed * h;
        Rotate(b, h);
        if (_gutter ? b.P.Z > DeckEnd + 0.06 : b.P.Z > -1.0) (_rolling, _gutter) = (false, false);
    }

    private static void Brake(Body b, double keep)
    {
        b.Speed = new V(b.Speed.X * keep, b.Speed.Y, b.Speed.Z * keep);
        b.Spin = b.Spin * keep;
    }

    private static void Move(Body b, double h)
    {
        b.Spin = b.Spin * (1 - 0.7 * h);
        double turn = b.Spin.Length;
        if (turn > 60) b.Spin = b.Spin * (60 / turn);
        b.P = b.P + b.Speed * h;
        Rotate(b, h);
    }

    private static void Rotate(Body b, double h)
    {
        double k = h / 2, x = b.Spin.X * k, y = b.Spin.Y * k, z = b.Spin.Z * k;
        (b.Qx, b.Qy, b.Qz, b.Qw) = (b.Qx + x * b.Qw + y * b.Qz - z * b.Qy, b.Qy + y * b.Qw + z * b.Qx - x * b.Qz, b.Qz + z * b.Qw + x * b.Qy - y * b.Qx, b.Qw - x * b.Qx - y * b.Qy - z * b.Qz);
        Normalize(b);
    }

    private static void Normalize(Body b)
    {
        double n = System.Math.Sqrt(b.Qx * b.Qx + b.Qy * b.Qy + b.Qz * b.Qz + b.Qw * b.Qw);
        if (!(n > 1e-6)) (b.Qx, b.Qy, b.Qz, b.Qw, n) = (0, 0, 0, 1, 1);
        (b.Qx, b.Qy, b.Qz, b.Qw) = (b.Qx / n, b.Qy / n, b.Qz / n, b.Qw / n);
        b.Axis = b.Out(new V(0, 1, 0));
    }

    /// <summary>Was lange genug fast stillsteht, schläft ein, bis es wieder angestoßen wird.</summary>
    private static bool Rest(Body b, double h)
    {
        bool slow = b.Speed.Length < 0.05 && b.Spin.Length < 0.5;
        b.Still = slow ? b.Still + h : 0;
        if (b.Still < 0.25) return false;
        (b.Asleep, b.Speed, b.Spin) = (true, default, default);
        return true;
    }

    // ---------------- Berührungen ----------------

    private void Touch(Body a, Body? b, V at, V n, double deep, double bounce, double rub)
    {
        if (_count == _contacts.Length) return;
        if (b is { Asleep: true } && a.At(at - a.P).Length > 0.06) (b.Asleep, b.Still) = (false, 0);
        if (a.Asleep && b is not null && b.At(at - b.P).Length > 0.06) (a.Asleep, a.Still) = (false, 0);
        ref var c = ref _contacts[_count++];
        c = new Contact { A = a, B = b, ArmA = at - a.P, ArmB = b is null ? default : at - b.P, N = n, Rub = rub };
        // zwei Richtungen quer zur Berührung
        var side = n.Y is > 0.7 or < -0.7 ? new V(1, 0, 0) : new V(0, 1, 0);
        var t = n.Cross(side);
        c.T1 = t * (1 / t.Length);
        c.T2 = n.Cross(c.T1);
        (c.KN, c.K1, c.K2) = (1 / Heft(c, n), 1 / Heft(c, c.T1), 1 / Heft(c, c.T2));
        double into = Meeting(c).Dot(n);
        c.Want = System.Math.Min(0.6, System.Math.Max(0, deep - 0.0008) * 0.12 / StepSeconds);
        if (into < -0.35) c.Want = System.Math.Max(c.Want, -bounce * into);
        if (b is not null && -into > Knock) Knock = -into;
    }

    private static double Heft(in Contact c, V n)
    {
        double k = c.A.Asleep ? 0 : c.A.InvMass + c.A.Turn(c.ArmA.Cross(n)).Cross(c.ArmA).Dot(n);
        if (c.B is { Asleep: false } b) k += b.InvMass + b.Turn(c.ArmB.Cross(n)).Cross(c.ArmB).Dot(n);
        return k > 1e-9 ? k : 1;
    }

    /// <summary>Wie schnell sich die Körper an der Berührung voneinander lösen; die Normale zeigt zu A.</summary>
    private static V Meeting(in Contact c) => c.A.At(c.ArmA) - (c.B is { } b ? b.At(c.ArmB) : default);

    private static void Push(in Contact c, V j)
    {
        if (!c.A.Asleep)
        {
            c.A.Speed = c.A.Speed + j * c.A.InvMass;
            c.A.Spin = c.A.Spin + c.A.Turn(c.ArmA.Cross(j));
        }
        if (c.B is not { Asleep: false } b) return;
        b.Speed = b.Speed - j * b.InvMass;
        b.Spin = b.Spin - b.Turn(c.ArmB.Cross(j));
    }

    private void Solve()
    {
        for (int round = 0; round < 10; round++)
            for (int i = 0; i < _count; i++)
            {
                ref var c = ref _contacts[i];
                double j = (c.Want - Meeting(c).Dot(c.N)) * c.KN, sum = System.Math.Max(0, c.Sum + j);
                (j, c.Sum) = (sum - c.Sum, sum);
                Push(c, c.N * j);
                double most = c.Rub * c.Sum;
                var v = Meeting(c);
                double j1 = System.Math.Clamp(c.Sum1 - v.Dot(c.T1) * c.K1, -most, most), j2 = System.Math.Clamp(c.Sum2 - v.Dot(c.T2) * c.K2, -most, most);
                Push(c, c.T1 * (j1 - c.Sum1) + c.T2 * (j2 - c.Sum2));
                (c.Sum1, c.Sum2) = (j1, j2);
            }
    }

    /// <summary>Ein Kegel gegen Boden und Wände.</summary>
    private void Around(Body b)
    {
        if (b.Axis.Y > 0.8) foreach (var foot in FootRing) Ground(b, b.P + b.Out(foot));
        else Ground(b, Lowest(b, -PinMiddle, Foot));
        if (b.Axis.Y < 0.985)
        {
            Ground(b, Lowest(b, -0.035, 0.05));
            Ground(b, b.P + b.Axis * 0.212 + new V(0, -0.032, 0));
        }
        foreach (var (y, r) in ((double, double)[])[(-0.145, 0.03), (-0.035, 0.05), (0.212, 0.032)])
        {
            var p = b.P + b.Axis * y;
            if (p.X + r > Wall) Touch(b, null, new V(Wall, p.Y, p.Z), new V(-1, 0, 0), p.X + r - Wall, 0.3, 0.3);
            if (p.X - r < -Wall) Touch(b, null, new V(-Wall, p.Y, p.Z), new V(1, 0, 0), -Wall - p.X + r, 0.3, 0.3);
            if (p.Z + r > BackWall) Touch(b, null, new V(p.X, p.Y, BackWall), new V(0, 0, -1), p.Z + r - BackWall, 0.1, 0.5);
            if (p.Z > DeckEnd && p.Y + r > 0.68) Touch(b, null, new V(p.X, 0.68, p.Z), new V(0, -1, 0), p.Y + r - 0.68, 0.1, 0.3);
        }
    }

    /// <summary>Die tiefste Stelle eines Rings um die Achse.</summary>
    private static V Lowest(Body b, double y, double r)
    {
        var down = new V(0, -1, 0) + b.Axis * b.Axis.Y;
        double n = down.Length;
        return b.P + b.Axis * y + (n > 1e-6 ? down * (r / n) : new V(r, 0, 0));
    }

    private void Ground(Body b, V p)
    {
        double floor = Floor(p.X, p.Z), deep = floor - p.Y;
        if (deep <= 0) return;
        if (deep < 0.07 || floor < 0) { Touch(b, null, p, new V(0, 1, 0), deep, 0.28, 0.38); return; }
        if (p.Y < PitFloor) Touch(b, null, p, new V(0, 1, 0), PitFloor - p.Y, 0.1, 0.38); // unter die Kante gerutscht: auch dort ist Boden
        if (p.Z > 0) Touch(b, null, p, new V(0, 0, 1), DeckEnd - p.Z, 0.1, 0.3); // seitlich gegen die Kante des Stands
        else Touch(b, null, p, new V(0, 0, -1), p.Z + DeckEnd, 0.1, 0.3);
    }

    private void Meet(Body a, Body b)
    {
        var d = a.P - b.P;
        if (d.Dot(d) > 0.5 * 0.5) return;
        double most = 0;
        V at = default, n = default;
        foreach (var (ya, ra) in Shape)
            foreach (var (yb, rb) in Shape)
            {
                var q = b.P + b.Axis * yb;
                var gap = a.P + a.Axis * ya - q;
                double far = gap.Length, deep = ra + rb - far;
                if (deep <= most || far < 1e-6) continue;
                most = deep;
                n = gap * (1 / far);
                at = q + n * (rb - deep / 2);
            }
        if (most > 0) Touch(a, b, at, n, most, 0.45, 0.2);
    }

    private void Strike(Body pin)
    {
        var d = pin.P - _ball.P;
        if (d.Dot(d) > 0.36 * 0.36) return;
        double most = 0;
        V at = default, n = default;
        foreach (var (y, r) in Shape)
        {
            var gap = pin.P + pin.Axis * y - _ball.P;
            double far = gap.Length, deep = r + BallRadius - far;
            if (deep <= most || far < 1e-6) continue;
            most = deep;
            n = gap * (1 / far);
            at = _ball.P + n * (BallRadius - deep / 2);
        }
        if (most > 0) Touch(pin, _ball, at, n, most, 0.5, 0.15);
    }

    private void BallAround()
    {
        var b = _ball;
        double floor = Floor(b.P.X, b.P.Z), deep = floor - b.P.Y + BallRadius;
        if (deep > 0 && (deep < 0.12 || floor < 0)) Touch(b, null, b.P + new V(0, -BallRadius, 0), new V(0, 1, 0), deep, 0.15, 0.3);
        else if (deep >= 0.12 && b.P.Z <= DeckEnd)
        {
            if (b.P.Y - BallRadius < PitFloor) Touch(b, null, b.P + new V(0, -BallRadius, 0), new V(0, 1, 0), PitFloor - b.P.Y + BallRadius, 0.1, 0.3);
            Touch(b, null, b.P, new V(0, 0, 1), DeckEnd - b.P.Z, 0.1, 0.1);
        }
        if (b.P.X + BallRadius > Wall) Touch(b, null, b.P + new V(BallRadius, 0, 0), new V(-1, 0, 0), b.P.X + BallRadius - Wall, 0.3, 0.1);
        if (b.P.X - BallRadius < -Wall) Touch(b, null, b.P - new V(BallRadius, 0, 0), new V(1, 0, 0), -Wall - b.P.X + BallRadius, 0.3, 0.1);
        if (b.P.Z + BallRadius > BackWall) Touch(b, null, b.P + new V(0, 0, BallRadius), new V(0, 0, -1), b.P.Z + BallRadius - BackWall, 0.08, 0.2);
    }
}
