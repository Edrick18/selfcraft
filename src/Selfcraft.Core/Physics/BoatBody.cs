using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Was der Fahrer will. <paramref name="Forward"/> und <paramref name="Turn"/> (rechts positiv) von −1 bis 1; <paramref name="Power"/> ist
/// der Anteil vom Reisetempo, den der Antrieb gerade hergibt (Wind, Dampf, Akku, kräftiges Rudern über 1). <paramref name="Pace"/>: wie rasch
/// die Ruderzüge aufeinander folgen. <paramref name="Drag"/>: zusätzlicher Widerstand als Vielfaches des Rumpfs (Netz). Aus den Tasten macht es
/// <see cref="BoatHelm"/>.
/// </summary>
public readonly record struct BoatInput(double Forward, double Turn, double Power = 1, double Pace = 1, double Drag = 0);

/// <summary>
/// Bewegung eines Boots: Es schwimmt auf der Wasserfläche, hat Masse (es gleitet aus), dreht träge und schiebt seitlich nur wenig. Der
/// Rumpf ist ein gedrehtes Rechteck, das an Ufer und Steinen anstößt. Beim Paddeln und Rudern kommt der Schub in Zügen. Dieselbe Rechnung
/// läuft beim Fahrer im Spiel und für leere Boote auf dem Server.
/// </summary>
public sealed partial class BoatBody(BoatDef def)
{
    public const double Gravity = 20;

    /// <summary>Dauer eines Ruderzugs in Sekunden und der Teil davon, in dem das Blatt im Wasser ist.</summary>
    public const double StrokeSeconds = 1.25, StrokePull = 0.5;

    /// <summary>So viel vom Schub kommt gleichmäßig, damit das Bild beim Rudern nicht ruckt; den Rest bringt der Zug.</summary>
    private const double StrokeEven = 0.4;

    /// <summary>Schub in der Mitte des Zugs, so bemessen, dass er über den ganzen Zug im Mittel 1 ergibt.</summary>
    private const double StrokePeak = (1 - StrokeEven) * System.Math.PI / (2 * StrokePull);

    public BoatDef Def { get; } = def;

    /// <summary>Mitte des Bodens.</summary>
    public Vec3d Position { get; set; }

    /// <summary>Drehung wie beim Spieler: 0 zeigt nach −Z, positiv nach links.</summary>
    public double Yaw { get; set; }

    /// <summary>Tempo nach vorn, zur Seite (rechts) und nach oben.</summary>
    public double Speed { get; set; }
    public double Slide { get; set; }
    public double Rise { get; set; }

    /// <summary>Drehgeschwindigkeit in Bogenmaß je Sekunde.</summary>
    public double Spin { get; set; }

    /// <summary>Stelle im Ruderzug, 0 bis 1; bis <see cref="StrokePull"/> ist das Blatt im Wasser. Steht, solange niemand rudert.</summary>
    public double Stroke { get; private set; }

    public bool Afloat { get; private set; }

    /// <summary>Welcher Teil des Rumpfs Wasser unter sich hat (0 bis 1). Halb gestrandet lässt er sich noch mit Mühe freifahren.</summary>
    public double Wet { get; private set; }

    /// <summary>Beim letzten Schritt angestoßen, und mit welchem Tempo (für Klang und Ruck).</summary>
    public double Bump { get; private set; }

    /// <summary>Hier darf der Rumpf nicht hinein. Eis, das einem Eisbrecher nachgibt, geht vor (<c>BoatBody.Ice.cs</c>).</summary>
    public Func<BlockPos, ushort, bool> Blocks { get; set; } = (_, id) => BlockRegistry.IsSolid(id);

    public Vec3d Forward => new(-System.Math.Sin(Yaw), 0, -System.Math.Cos(Yaw));
    public Vec3d Right => new(System.Math.Cos(Yaw), 0, -System.Math.Sin(Yaw));

    /// <summary>Von Hand bewegt? Dann kommt der Schub in Zügen.</summary>
    private bool ByHand => Def.Drive is BoatDrive.Paddle or BoatDrive.Oars;

    public void Step(IBlockAccess world, BoatInput input, double dt)
    {
        Bump = 0;
        if (dt < 1e-9) return;
        var at = Position.ToBlockPos();
        if (!world.IsLoaded(at.X, at.Y, at.Z)) { Speed = Slide = Rise = Spin = 0; return; }
        _through = false;
        _through = Collides(world, Position, Yaw); // liegt es schon an oder in etwas, das nur einen eigenen Körper hat, kommt es davon los

        Feel(world, input, dt);
        double? water = Hovers ? Ride(world) : Float(world); // Luftkissen: Content/Late/BoatBody.Hover.cs
        Afloat = water is { } w && Position.Y <= w - Def.Draft + 0.35;
        Lift(world, water, dt);

        double forward = System.Math.Clamp(input.Forward, -1, 1), turn = System.Math.Clamp(input.Turn, -1, 1);
        bool works = Wet > 0 && input.Power > 0 && (forward != 0 || turn != 0);
        double pull = 1;
        if (ByHand)
        {
            if (works) { Stroke = (Stroke + dt * input.Pace / StrokeSeconds) % 1; pull = StrokeEven + (Stroke < StrokePull ? StrokePeak * System.Math.Sin(Stroke / StrokePull * System.Math.PI) : 0); }
            else Stroke = Stroke > 0.02 && Stroke < 0.98 ? (Stroke + dt / StrokeSeconds) % 1 : 0; // den Zug zu Ende führen, dann ruhen die Riemen
        }

        if (Wet > 0)
        {
            // Widerstand wächst mit dem Tempo; der Schub ist so bemessen, dass er sich beim Reisetempo die Waage hält
            double top = Def.Speed, drag = 1 / Def.Coast, share = System.Math.Abs(Speed) / top;
            double resist = drag * (0.35 + 0.65 * share) * (1 + System.Math.Max(0, input.Drag) + (Hovers ? 0 : Floes) * IceFloes.DragOf(Def));
            double thrust = works ? forward * input.Power * top * drag * pull * (forward < 0 ? 0.45 : 1) : 0;
            Speed += (thrust - Speed * resist) * dt;
            BrakeInIce(dt);
            if (!works) Speed -= System.Math.Clamp(Speed, -Settle * dt, Settle * dt); // die letzte Fahrt verliert sich, sonst kröche es minutenlang
            Slide *= System.Math.Exp(-(Hovers ? DriftFade : 2.6) * dt);
            // Ein Ruder am Heck braucht Fahrt (aus dem Stand hilft man mit der Stange nach), mit Paddel und Riemen dreht man auch auf der Stelle
            double grip = ByHand ? 1 : System.Math.Clamp(System.Math.Abs(Speed) / (top * 0.35), PoleGrip, 1) * (Speed < -0.1 ? -1 : 1);
            double wish = works ? -turn * Def.Turn * grip * (ByHand ? 0.6 + 0.4 * pull : 1) * (1 - IceTurn * Breaking) : 0;
            Spin += (wish - Spin) * System.Math.Min(1, 3.2 * dt);
        }
        if (!Afloat)
        {
            // auf Grund rutscht es kaum
            double stop = System.Math.Exp(-Aground * (1 - Wet) * dt);
            Speed *= stop; Slide *= stop; Spin *= stop;
        }
        if (System.Math.Abs(Speed) < 0.004) Speed = 0;
        if (System.Math.Abs(Slide) < 0.004) Slide = 0;
        if (System.Math.Abs(Spin) < 0.002) Spin = 0;

        _awayFor -= dt;
        double before = Yaw;
        TurnBy(world, Spin * dt);
        if (Hovers) Drift(Yaw - before);
        MoveBy(world, dt);
        Carry(world, works, dt);
    }

    /// <summary>So weit neben dem Rumpf hält das Ufer ein Boot, das niemand bewegt, in der Strömung fest.</summary>
    private const double Berth = 0.6;

    /// <summary>
    /// Die Strömung trägt das Boot mit, am Ufer entlang, wo es anstößt. Fahrt und Gleiten bleiben davon unberührt: sie gelten gegenüber dem Wasser.
    /// Wer am Ufer liegt und nichts tut, bleibt liegen.
    /// </summary>
    private void Carry(IBlockAccess world, bool works, double dt)
    {
        if (!Afloat || Wet < 1 || Hovers) return;
        var flow = (Waters.CurrentAt(world, Position + Forward * (Def.HalfLength * 0.6)) + Waters.CurrentAt(world, Position - Forward * (Def.HalfLength * 0.6))) * 0.5;
        if (flow.Length < 0.02 || !works && Speed == 0 && Slide == 0 && Moored(world)) return;
        var along = Position with { X = Position.X + flow.X * dt };
        if (!Collides(world, along, Yaw)) Position = along;
        along = Position with { Z = Position.Z + flow.Z * dt };
        if (!Collides(world, along, Yaw)) Position = along;
    }

    private bool Moored(IBlockAccess world)
    {
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            if (Collides(world, Position + new Vec3d(dx * Berth, 0, dz * Berth), Yaw)) return true;
        return false;
    }

    /// <summary>Anteil der vollen Drehung, den ein Boot mit Ruder am Heck ohne Fahrt noch schafft.</summary>
    private const double PoleGrip = 0.2;

    /// <summary>So viel Tempo verliert ein treibendes Boot je Sekunde, gleich wie langsam es ist.</summary>
    private const double Settle = 0.12;

    /// <summary>So stark bremst Grund unter dem ganzen Rumpf (je Sekunde); so tief unter dem Boden kommen Riemen und Ruder noch ans Wasser.</summary>
    private const double Aground = 6, Reach = 0.4;

    /// <summary>Wasserfläche unter dem Rumpf: das Mittel der Stellen, die Wasser haben; null, wenn weniger als zwei Stellen schwimmen.</summary>
    private double? Float(IBlockAccess world)
    {
        var water = WaterAt(world, Position, Yaw, out double wet);
        Wet = wet;
        return water;
    }

    /// <summary>Wasserfläche unter dem Rumpf, läge er dort; null, wenn er nicht schwimmt.</summary>
    public double? WaterAt(IBlockAccess world, Vec3d at, double yaw) => WaterAt(world, at, yaw, out _);

    private double? WaterAt(IBlockAccess world, Vec3d at, double yaw, out double share)
    {
        double sum = 0;
        int n = 0, wet = 0;
        foreach (var (x, z) in FloatPoints)
        {
            var p = Boats.ToWorld(at, yaw, new Vec3d(x * Def.HalfWidth * 0.7, Def.Draft, z * Def.HalfLength * 0.8));
            if ((IceSurface(world, p) ?? Waters.SurfaceAt(world, p.X, p.Y, p.Z)) is not { } s) continue;
            sum += s;
            n++;
            if (s > at.Y - Reach) wet++;
        }
        share = (double)wet / FloatPoints.Length;
        return n >= 2 ? sum / n : null;
    }

    private static readonly (double X, double Z)[] FloatPoints = [(0, 0), (-1, -1), (1, -1), (-1, 1), (1, 1), (0, -1), (0, 1)];

    private void Lift(IBlockAccess world, double? water, double dt)
    {
        if (Afloat && water is { } top)
        {
            double off = top - Def.Draft - Position.Y;
            Rise += (off * 30 - Rise * 7) * dt; // Auftrieb als weiche Feder
            Rise = System.Math.Clamp(Rise, -3, 3);
        }
        else Rise = System.Math.Max(Rise - Gravity * dt, -30);
        var next = Position with { Y = Position.Y + Rise * dt };
        if (Collides(world, next, Yaw))
        {
            // auf Grund: bis knapp auf den Boden absetzen
            if (Rise < 0)
            {
                double lo = 0, hi = -Rise * dt;
                for (int i = 0; i < 8; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (Collides(world, Position with { Y = Position.Y - mid }, Yaw)) hi = mid; else lo = mid;
                }
                Position = Position with { Y = Position.Y - lo };
            }
            Rise = 0;
            return;
        }
        Position = next;
    }

    private void TurnBy(IBlockAccess world, double angle)
    {
        if (angle == 0) return;
        if (!Collides(world, Position, Yaw + angle)) { Yaw += angle; return; }
        // mit Bug oder Heck am Ufer: ein Stück abrücken, sonst bleibt es hängen
        foreach (double away in (double[])[0.04, 0.09])
            for (int k = 0; k < 8; k++)
            {
                double a = k * System.Math.PI / 4;
                var p = Position + new Vec3d(System.Math.Cos(a) * away, 0, System.Math.Sin(a) * away);
                if (Collides(world, p, Yaw + angle)) continue;
                Position = p;
                Yaw += angle;
                return;
            }
        // eingeklemmt: vom Hindernis zurückfedern, dann geht die Drehung ein paar Bilder später
        var (x, z) = Contact(world, Position, Yaw + angle);
        if (System.Math.Abs(z) > 0.25) Speed = z < 0 ? System.Math.Min(Speed, -Rebound) : System.Math.Max(Speed, Rebound);
        if (System.Math.Abs(x) > 0.25) Slide = x > 0 ? System.Math.Min(Slide, -Rebound) : System.Math.Max(Slide, Rebound);
        Spin *= 0.6;
    }

    /// <summary>So rasch weicht der Rumpf zurück, wenn er beim Drehen klemmt.</summary>
    private const double Rebound = 0.7;

    /// <summary>Wo der Rumpf dort anstieße, im Mittel: rechts und hinten positiv, −1 bis 1.</summary>
    private (double X, double Z) Contact(IBlockAccess world, Vec3d pos, double yaw)
    {
        double sx = 0, sz = 0;
        int n = 0;
        foreach (var (x, z, p) in Points(pos, yaw))
        {
            if (!Hits(world, p, pos.Y)) continue;
            sx += x / Def.HalfWidth;
            sz += z / Def.HalfLength;
            n++;
        }
        return n == 0 ? default : (sx / n, sz / n);
    }

    /// <summary>Am Ufer: so schnell dreht der Anstoß den Bug höchstens weg, und so viel Fahrt kostet das Schrammen je Sekunde.</summary>
    private const double Deflect = 1.1, Scrape = 0.9;

    private void MoveBy(IBlockAccess world, double dt)
    {
        double dx = (Forward.X * Speed + Right.X * Slide) * dt, dz = (Forward.Z * Speed + Right.Z * Slide) * dt;
        double way = System.Math.Sqrt(dx * dx + dz * dz);
        if (way < 1e-9) return;
        int steps = (int)System.Math.Ceiling(way / 0.2);
        for (int i = 0; i < steps; i++)
        {
            double sx = dx / steps, sz = dz / steps;
            var next = Position + new Vec3d(sx, 0, sz);
            if (!Collides(world, next, Yaw)) { Position = next; continue; }
            if (ClimbTo(world, next)) continue;
            double hit = System.Math.Sqrt(Speed * Speed + Slide * Slide);
            TurnAway(world, hit);
            // an der Kante entlang gleiten: eine der beiden Richtungen geht meist noch, was quer dazu ging, ist weg
            bool alongX = !Collides(world, Position + new Vec3d(sx, 0, 0), Yaw), alongZ = !Collides(world, Position + new Vec3d(0, 0, sz), Yaw);
            double vx, vz, lost;
            if (alongX && System.Math.Abs(sx) >= 1e-6 && (!alongZ || System.Math.Abs(sx) >= System.Math.Abs(sz))) (vx, vz, lost) = (dx / dt, 0, dz / dt);
            else if (alongZ && System.Math.Abs(sz) >= 1e-6) (vx, vz, lost) = (0, dz / dt, dx / dt);
            else
            {
                Bump = System.Math.Max(Bump, hit);
                Speed *= -0.15;
                Slide *= 0.2;
                return;
            }
            Bump = System.Math.Max(Bump, System.Math.Abs(lost));
            Position += new Vec3d(vx * dt / steps, 0, vz * dt / steps);
            double left = System.Math.Exp(-Scrape * dt / steps);
            Speed = (vx * Forward.X + vz * Forward.Z) * left;
            Slide = (vx * Right.X + vz * Right.Z) * left;
            (dx, dz) = (vx * dt, vz * dt);
        }
    }

    /// <summary>
    /// Stößt der Rumpf an, dreht es den Bug dorthin, wo es weitergeht: So legt sich das Boot ans Ufer, statt zu bohren, und bleibt auch in einer
    /// Kerbe nicht hängen. Senkrecht vor einer Wand geht es nach beiden Seiten gleich gut, dann bleibt es stehen.
    /// </summary>
    private void TurnAway(IBlockAccess world, double hit)
    {
        if (_awayFor <= 0)
        {
            double left = Room(world, 1), right = Room(world, -1);
            double lever = Contact(world, Position + Forward * 0.1, Yaw) is var (x, z) ? -x * z : 0; // gleich viel Platz: vom Berührpunkt weg
            _away = left > right ? 1 : right > left ? -1 : System.Math.Abs(lever) > 0.1 ? System.Math.Sign(lever) : 0;
            _awayFor = AwaySeconds;
        }
        if (_away == 0) return;
        double spin = System.Math.Min(Deflect, 0.45 + hit * 0.25);
        if (Spin * _away < spin) Spin = _away * spin;
    }

    /// <summary>Einmal entschieden, dreht es so lange in dieselbe Richtung weg (Sekunden), sonst zappelte der Bug zwischen zwei Blöcken.</summary>
    private const double AwaySeconds = 0.8;
    private int _away;
    private double _awayFor;

    /// <summary>Wie weit es geradeaus ginge, zeigte der Bug etwas weiter nach links (+1) oder rechts (−1).</summary>
    private double Room(IBlockAccess world, int side)
    {
        const double turn = 0.7, back = 0.35, step = 0.25, most = 2.5;
        double yaw = Yaw + side * turn, free = 0;
        double fx = -System.Math.Sin(yaw), fz = -System.Math.Cos(yaw);
        var from = Position - Forward * back - Right * (side * back); // ein Stück zurück und zur selben Seite, weg vom Hindernis
        while (free < most && !Collides(world, from + new Vec3d(fx * free, 0, fz * free), yaw)) free += step;
        return free;
    }

    /// <summary>Stößt der Rumpf an dieser Stelle an? Geprüft wird ein Netz von Punkten im gedrehten Rechteck, enger als ein Block.</summary>
    public bool Collides(IBlockAccess world, Vec3d pos, double yaw)
    {
        foreach (var (_, _, p) in Points(pos, yaw))
            if (Hits(world, p, pos.Y)) return true;
        return false;
    }

    /// <summary>Das Netz: Stelle im Boot (rechts, nach hinten) und in der Welt.</summary>
    private IEnumerable<(double X, double Z, (double X, double Z) World)> Points(Vec3d pos, double yaw)
    {
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw);
        int nx = (int)System.Math.Ceiling(Def.HalfWidth * 2 / 0.45), nz = (int)System.Math.Ceiling(Def.HalfLength * 2 / 0.45);
        for (int i = 0; i <= nx; i++)
        for (int k = 0; k <= nz; k++)
        {
            double u = 2.0 * i / nx - 1, v = 2.0 * k / nz - 1;
            // Bug und Heck laufen etwas zu: die Ecken zählen nicht
            double narrow = 1 - 0.45 * System.Math.Max(0, System.Math.Abs(v) - 0.6) / 0.4;
            double x = u * Def.HalfWidth * narrow, z = v * Def.HalfLength;
            yield return (x, z, (pos.X + cos * x + sin * z, pos.Z - sin * x + cos * z));
        }
    }

    /// <summary>Halber Abstand der Punkte des Netzes, und ob das Boot gerade aus einem Ding ohne festen Block herausfährt (<see cref="Bulk"/>).</summary>
    private const double NetHalf = 0.2;
    private bool _through;

    private bool Hits(IBlockAccess world, (double X, double Z) at, double bottom)
    {
        int bx = (int)System.Math.Floor(at.X), bz = (int)System.Math.Floor(at.Z);
        int y0 = (int)System.Math.Floor(bottom + 0.02), y1 = (int)System.Math.Floor(bottom + Def.Height - 0.02);
        for (int y = y0; y <= y1; y++)
        {
            if (y < 0) return true;
            ushort id = world.GetBlock(bx, y, bz);
            if (id == BlockIds.Air) continue;
            if (new BlockPos(bx, y, bz) is var pos && Blocks(pos, id) && !Yields(world, pos, id)) return true;
            // Achsen, Rohre, Lampen am Steg: so breit, wie sie sind, das Netz ist aber weiter als eine Achse
            if (!_through && !BlockRegistry.IsSolid(id) && Bulk.Has(id)
                && Bulk.SolidIn(world, id, bx, y, bz, at.X - NetHalf, bottom + 0.02, at.Z - NetHalf, at.X + NetHalf, bottom + Def.Height - 0.02, at.Z + NetHalf)) return true;
        }
        return false;
    }
}
