using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Muster der Hülle; die Zahlen stehen im Spielstand.</summary>
public enum EnvelopePattern : byte { Plain, Gores, Rings, Spiral, Checks, Zigzag, Halves, Diamonds }

/// <summary>
/// Ein Heißluftballon: Korb, Brenner, Hülle, Sandsäcke, Anker. Seine Lage ist die Mitte des Korbbodens. Nur der Server rechnet ihn (<see cref="Step"/>), das Spiel gleitet
/// der letzten Meldung nach. Wärme ist, was die Luft in der Hülle über der Außenluft liegt. Alle Zahlen vorläufig, von Claude.
/// </summary>
public sealed class Balloon(int id, Vec3d position, double yaw)
{
    public const int Seats = 4, MostBags = 8, Patterns = 8;

    /// <summary>Der Korb: halbe Breite und Höhe; so hoch hängt der Mund der Hülle, ihre Mitte und ihr Scheitel über dem Korbboden, so dick ist sie (Halbmesser).</summary>
    public const double Half = 0.75, Tall = 1.1, Mouth = 3.3, Middle = 9, Crown = 13.4, Radius = 4.4;

    /// <summary>Sekunden, bis der Brenner die liegende Hülle aufgerichtet hat, und bis eine kalte wieder zusammenfällt.</summary>
    public const double FillSeconds = 24, SagSeconds = 30;

    /// <summary>Der Brenner heizt, das Ventil kühlt (Grad je Sekunde); wärmer als <see cref="MostHeat"/> wird es nicht.</summary>
    public const double Heating = 9, Venting = 12, MostHeat = 100;

    /// <summary>In so vielen Sekunden verliert die Hülle zwei Drittel ihrer Wärme.</summary>
    public const double LinenKeeps = 90, SilkKeeps = 130;

    /// <summary>Diese Wärme hält den leeren Ballon am Meer in der Schwebe; dazu je Mitfahrer, je Sandsack und je Block Höhe.</summary>
    public const double BareHeat = 38, RiderHeat = 4, BagHeat = 3, HeightHeat = 0.07;

    public const double MostRise = 3.4, MostSink = 3.2;

    /// <summary>Höher steigt er nicht (die Luft wird zu dünn). So viel fasst der Brenner (Sekunden Brennen), und dieser Anteil der Brenndauer im Ofen bleibt unter dem Blasebalg.</summary>
    public const double Ceiling = 236, MostFuel = 240, FuelShare = 0.25;

    /// <summary>Länge des Ankerseils.</summary>
    public const double AnchorRope = 18;

    public int Id { get; } = id;
    public Vec3d Position { get; set; } = position;
    public Vec3d Velocity { get; set; }
    public double Yaw { get; set; } = yaw;

    public bool Burner { get; set; }
    public bool Anchor { get; set; }
    public byte Bags { get; set; }

    /// <summary>0 ohne Hülle, 1 Leinen, 2 Seide.</summary>
    public byte Cloth { get; set; }

    /// <summary>Grundfarbe und Zierfarbe (0 ungefärbt, sonst 1 + <see cref="Dye"/>) und das Muster.</summary>
    public byte Base { get; set; }
    public byte Trim { get; set; }
    public EnvelopePattern Pattern { get; set; }

    /// <summary>Wie weit die Hülle steht, 0 bis 1, und wie warm die Luft darin ist.</summary>
    public double Fill { get; set; }
    public double Heat { get; set; }
    public double Fuel { get; set; }

    public bool Burning { get; set; }
    public bool Vented { get; set; }

    /// <summary>Wo der Anker liegt, oder null.</summary>
    public Vec3d? Moored { get; set; }

    public int[] Riders { get; set; } = new int[Seats];

    public int Crew => Riders.Count(r => r != 0);

    /// <summary>Steht oder schwimmt der Korb? Aus dem letzten Schritt.</summary>
    public bool Grounded { get; set; } = true;
    public bool Afloat { get; set; }

    /// <summary>Kann er steigen: Brenner, Hülle, und sie steht?</summary>
    public bool Ready => Burner && Cloth != 0 && Fill >= 1;

    public double Keeps => Cloth == 2 ? SilkKeeps : LinenKeeps;

    /// <summary>Mit dieser Wärme schwebt er in dieser Höhe.</summary>
    public double FloatHeat => BareHeat + RiderHeat * Crew + BagHeat * Bags + HeightHeat * System.Math.Max(0, Position.Y - WorldConstants.SeaLevel);

    /// <summary>Platz der Füße: die vier Ecken des Korbs.</summary>
    public static Vec3d Seat(int seat)
    {
        const double off = 0.36;
        return new Vec3d(seat is 0 or 3 ? -off : off, 0.12, seat is 0 or 2 ? -off : off);
    }

    public Vec3d SeatAt(int seat) => Position + Turned(Seat(seat), Yaw);

    public static Vec3d Turned(Vec3d v, double yaw)
    {
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw);
        return new(v.X * cos + v.Z * sin, v.Y, -v.X * sin + v.Z * cos);
    }

    /// <summary>Entfernung, in der ein Blick den Korb trifft, oder null.</summary>
    public double? Hit(Vec3d eye, Vec3d look, double reach)
    {
        Vec3d o = Turned(eye - Position, -Yaw), d = Turned(look, -Yaw);
        double near = 0, far = reach;
        bool Slab(double at, double way, double lo, double hi)
        {
            if (System.Math.Abs(way) < 1e-9) return at >= lo && at <= hi;
            double a = (lo - at) / way, b = (hi - at) / way;
            near = System.Math.Max(near, System.Math.Min(a, b));
            far = System.Math.Min(far, System.Math.Max(a, b));
            return near <= far;
        }
        return Slab(o.X, d.X, -Half, Half) && Slab(o.Y, d.Y, 0, Tall + (Burner ? 1.6 : 0)) && Slab(o.Z, d.Z, -Half, Half) ? near : null;
    }

    // ---------------- Bewegung ----------------

    /// <summary>Ein Schritt. <paramref name="wind"/>: der Wind in dieser Höhe (<see cref="HighWind"/>). Wo nichts geladen ist, bleibt er stehen.</summary>
    public void Step(IBlockAccess world, Wind wind, double dt)
    {
        if (!Loaded(world, Position))
        {
            Velocity = Vec3d.Zero;
            return;
        }
        Warm(dt);
        Afloat = Waterline(world) is not null;
        Grounded = Blocked(world, Position with { Y = Position.Y - 0.06 });
        double lift = Ready ? Heat - FloatHeat : -40;
        bool held = Grounded && lift < 0;
        double rise = System.Math.Clamp(lift / 8, -MostSink, MostRise);
        if (Position.Y > Ceiling - 6) rise = System.Math.Min(rise, (Ceiling - Position.Y) * 0.4);
        double vy = Velocity.Y + (rise - Velocity.Y) * System.Math.Min(1, dt / 1.6);
        if (Waterline(world) is { } top && lift < 6) vy = (top - Draught - Position.Y) * 2; // der Korb schwimmt
        else if (!Ready && !Grounded) vy = System.Math.Max(Velocity.Y - 9 * dt, -MostSink);

        var (wx, wz) = wind.Toward;
        double speed = HighWind.Speed(wind);
        // Am Boden hält der Korb, außer er ist schon fast leicht: dann schleift er ein wenig mit
        double give = held ? lift > -4 ? 0.12 : 0 : Afloat && lift < 6 ? 0.18 : Ready ? 1 : 0;
        double follow = System.Math.Min(1, dt / (held ? 0.25 : Afloat ? 1.2 : 2.6));
        double vx = Velocity.X + (wx * speed * give - Velocity.X) * follow, vz = Velocity.Z + (wz * speed * give - Velocity.Z) * follow;

        if (Moored is { } anchor)
        {
            // Das Seil hält: Was über seine Länge hinaus zöge, geht nicht weiter
            var away = Position - anchor;
            double length = away.Length;
            if (length > AnchorRope - 0.5 && length > 1e-6)
            {
                var n = away * (1 / length);
                double outward = vx * n.X + vy * n.Y + vz * n.Z, pull = System.Math.Max(0, outward) + System.Math.Max(0, length - AnchorRope) * 1.5;
                (vx, vy, vz) = (vx - n.X * pull, vy - n.Y * pull, vz - n.Z * pull);
            }
        }

        var was = Position;
        bool foliage = false;
        if (vy != 0 && !Move(world, new Vec3d(0, vy * dt, 0), ref foliage)) vy = vy < 0 && !Grounded ? SlideOff(world, vy, dt, ref foliage) : 0;
        bool bumpX = vx != 0 && !Move(world, new Vec3d(vx * dt, 0, 0), ref foliage), bumpZ = vz != 0 && !Move(world, new Vec3d(0, 0, vz * dt), ref foliage);
        if (bumpX) vx = 0;
        if (bumpZ) vz = 0;
        // Am Hang: Der Korb stößt an und rutscht hinauf, solange die Hülle ihn fast trägt; sonst bleibt er liegen
        if ((bumpX || bumpZ) && lift > -14 && Ready) vy = System.Math.Max(vy, 0.9);
        if (foliage) (vx, vy, vz) = (vx * (1 - 1.8 * dt), vy * (1 - 1.2 * dt), vz * (1 - 1.8 * dt)); // die Hülle streift durchs Laub
        Velocity = new Vec3d(vx, vy, vz);
        if ((Position - was).Length < 1e-7 && Velocity.Length < 0.02) Velocity = Vec3d.Zero;
    }

    /// <summary>Füllen, heizen, abkühlen.</summary>
    private void Warm(double dt)
    {
        bool fire = Burning && Burner && Fuel > 0;
        if (fire) Fuel = System.Math.Max(0, Fuel - dt);
        if (Cloth == 0)
        {
            (Fill, Heat) = (0, 0);
            return;
        }
        if (fire) Fill = System.Math.Min(1, Fill + dt / FillSeconds);
        else if (Grounded && Heat < 8 || Fill < 1) Fill = System.Math.Max(0, Fill - dt / SagSeconds);
        Heat -= Heat * dt / Keeps;
        if (fire && Fill > 0.55) Heat += Heating * (Fill - 0.55) / 0.45 * dt;
        if (Vented) Heat -= Venting * dt;
        Heat = System.Math.Clamp(Heat, 0, MostHeat * Fill);
    }

    /// <summary>So tief taucht der schwimmende Korb ein.</summary>
    private const double Draught = 0.3;

    /// <summary>Die Wasserfläche am Korb, wenn er darin liegt.</summary>
    private double? Waterline(IBlockAccess world)
    {
        int x = (int)System.Math.Floor(Position.X), z = (int)System.Math.Floor(Position.Z);
        for (int y = (int)System.Math.Floor(Position.Y + 1.2); y >= (int)System.Math.Floor(Position.Y - 0.1); y--)
            if (Waters.Fill(world, x, y, z) is > 0 and var full && y + full > Position.Y - 0.05) return y + full;
        return null;
    }

    private static bool Loaded(IBlockAccess world, Vec3d p)
    {
        int y = System.Math.Clamp((int)System.Math.Floor(p.Y), 0, WorldConstants.WorldHeight - 1);
        foreach (var (dx, dz) in ((double, double)[])[(0, 0), (Radius, 0), (-Radius, 0), (0, Radius), (0, -Radius)])
            if (!world.IsLoaded((int)System.Math.Floor(p.X + dx), y, (int)System.Math.Floor(p.Z + dz))) return false;
        return true;
    }

    /// <summary>So schnell sinkt er höchstens, wenn die Hülle an einem Hang oder Stamm aufliegt, und so schnell drückt es ihn davon weg.</summary>
    private const double SagSink = 0.8, PushOff = 0.9;

    /// <summary>
    /// Die Hülle liegt auf, der Korb hängt noch in der Luft: Der Stoff gibt nach. Der Ballon rutscht vom Hindernis weg und sinkt langsam weiter, bis der Korb steht.
    /// Ohne das bliebe er über dem Hang hängen, und niemand käme hinaus. Liefert die Sinkgeschwindigkeit.
    /// </summary>
    private double SlideOff(IBlockAccess world, double vy, double dt, ref bool foliage)
    {
        double ax = 0, az = 0;
        var low = Position with { Y = Position.Y - 0.25 };
        foreach (var (x, y, z) in Skin)
        {
            ushort id = world.GetBlock((int)System.Math.Floor(low.X + x), (int)System.Math.Floor(low.Y + y), (int)System.Math.Floor(low.Z + z));
            if (id != BlockIds.Air && !Trees.IsLeaves(id) && BlockRegistry.IsSolid(id)) (ax, az) = (ax - x, az - z);
        }
        double length = System.Math.Sqrt(ax * ax + az * az);
        if (length > 0.01) Move(world, new Vec3d(ax / length * PushOff * dt, 0, az / length * PushOff * dt), ref foliage, yields: true);
        double sink = System.Math.Max(vy, -SagSink);
        return Move(world, new Vec3d(0, sink * dt, 0), ref foliage, yields: true) ? sink : 0;
    }

    /// <summary>In Stücken von höchstens einem Viertelblock; falsch: Etwas Festes hielt ihn auf. <paramref name="yields"/>: nur den Korb, die Hülle gibt nach.</summary>
    private bool Move(IBlockAccess world, Vec3d way, ref bool foliage, bool yields = false)
    {
        int parts = (int)System.Math.Ceiling(way.Length / 0.25);
        for (int i = 0; i < parts; i++)
        {
            var next = Position + way * (1.0 / parts);
            if (!Loaded(world, next)) return false;
            if (Blocked(world, next) && !Blocked(world, Position)) return false;
            if (Fill >= 1)
            {
                int ahead = Brushes(world, next);
                if (!yields && ahead == 2 && Brushes(world, Position) != 2) return false;
                foliage |= ahead != 0;
            }
            Position = next;
        }
        return true;
    }

    /// <summary>Steckt der Korb dort in etwas Festem? Auf Laub setzt er auf wie auf Boden.</summary>
    public static bool Blocked(IBlockAccess world, Vec3d p)
    {
        const double h = Half - 0.05;
        double x0 = p.X - h, x1 = p.X + h, y0 = p.Y + 0.01, y1 = p.Y + Tall, z0 = p.Z - h, z1 = p.Z + h;
        for (int x = (int)System.Math.Floor(x0); x <= (int)System.Math.Floor(x1); x++)
        for (int y = (int)System.Math.Floor(y0); y <= (int)System.Math.Floor(y1); y++)
        for (int z = (int)System.Math.Floor(z0); z <= (int)System.Math.Floor(z1); z++)
            if (Chiseled.SolidIn(world, x, y, z, x0, y0, z0, x1, y1, z1)) return true;
        return false;
    }

    private static readonly (double X, double Y, double Z)[] Skin = MakeSkin();

    /// <summary>Punkte auf der Hülle, an denen sie etwas berührt.</summary>
    private static (double, double, double)[] MakeSkin()
    {
        var list = new List<(double, double, double)> { (0, Crown, 0) };
        foreach (var (y, r) in ((double, double)[])[(4.6, 1.9), (6.6, 3.5), (Middle, Radius), (11.3, 3.5)])
            for (int k = 0; k < 8; k++) list.Add((System.Math.Sin(k * System.Math.PI / 4) * r, y, System.Math.Cos(k * System.Math.PI / 4) * r));
        return [.. list];
    }

    /// <summary>Woran die Hülle dort streift: 0 an nichts, 1 an Laub, 2 an Festem.</summary>
    private static int Brushes(IBlockAccess world, Vec3d p)
    {
        int worst = 0;
        foreach (var (x, y, z) in Skin)
        {
            ushort id = world.GetBlock((int)System.Math.Floor(p.X + x), (int)System.Math.Floor(p.Y + y), (int)System.Math.Floor(p.Z + z));
            if (id == BlockIds.Air) continue;
            if (Trees.IsLeaves(id)) worst = System.Math.Max(worst, 1);
            else if (BlockRegistry.IsSolid(id)) return 2;
        }
        return worst;
    }
}

/// <summary>
/// Der Wind in der Höhe. Unten weht, was überall weht (<see cref="Winds"/>); mit der Höhe über dem Meer dreht er gleichmäßig nach rechts, auf <see cref="Circle"/> Blöcken
/// einmal herum, und wird stärker. So findet ein Ballon zu jeder Zeit eine Höhe, die ihn dorthin trägt, wohin er will.
/// </summary>
public static class HighWind
{
    public const double Circle = 130;

    /// <summary>Tempo eines Ballons bei Windstärke 1 (Blöcke je Sekunde), und der schwächste und stärkste Höhenwind.</summary>
    public const double Carry = 6.5, Least = 0.25, Most = 2.3;

    public static Wind At(Wind ground, double y)
    {
        double up = System.Math.Max(0, y - WorldConstants.SeaLevel);
        double yaw = System.Math.IEEERemainder(ground.Yaw - up / Circle * 2 * System.Math.PI, 2 * System.Math.PI);
        double floor = Least + 0.35 * System.Math.Min(1, up / 60); // oben steht die Luft nie ganz still
        return new Wind(yaw, System.Math.Clamp(ground.Strength * (0.6 + up / 75), floor, Most));
    }

    public static double Speed(Wind wind) => wind.Strength * Carry;
}
