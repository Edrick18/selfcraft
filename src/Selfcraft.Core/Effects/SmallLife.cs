using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>Was klein ringsum lebt und nur im Spiel gezeichnet wird.</summary>
public enum SmallKind : byte { Fry, Strider, Dragonfly, Bubble }

/// <summary>Ein kleines Tier oder eine Luftblase. <see cref="Shown"/> 0 bis 1: So weit ist es schon aufgetaucht oder noch da.</summary>
public sealed class SmallThing
{
    public SmallKind Kind;
    public Vec3d At, Velocity;
    public float Yaw, Pitch, Size = 1, Phase, Shown;
    /// <summary>Farbton, 0 bis <see cref="SmallLife.Looks"/>.</summary>
    public byte Look;
    internal Vec3d Offset;
    internal double Wait;
}

/// <summary>
/// Kleines Leben am Wasser rings um den Betrachter: Schwärme aus Jungfischen, Wasserläufer und Libellen über ruhigem Süßwasser, Luftblasen vom
/// Grund. Nichts davon kennt der Server; es kostet ihn nichts, hinterlässt nichts und ist bei jedem Spieler ein anderes. Alle Zahlen vorläufig
/// (Claude).
/// </summary>
public sealed class SmallLife(int seed)
{
    /// <summary>So viele Farbtöne gibt es bei Jungfischen und Libellen.</summary>
    public const int Looks = 3;

    /// <summary>Höchstens so viele Gruppen je Art zugleich, und so viele Blasen.</summary>
    public const int MostSchools = 5, MostStriders = 4, MostDragonflies = 3, MostBubbles = 48;

    /// <summary>Ring um den Betrachter, in dem sie auftauchen; weiter als <see cref="Gone"/> verschwinden sie.</summary>
    public const double Near = 5, Far = 19, Gone = 26;

    /// <summary>Wärme, ab der Wasserläufer und Libellen unterwegs sind (°C).</summary>
    public const double StriderWarmth = 8, DragonflyWarmth = 14;

    /// <summary>Eine Gruppe mit gemeinsamem Ziel; <see cref="Top"/> ist die Höhe der Wasserfläche.</summary>
    private sealed class Group(SmallKind kind, Vec3d at, double top)
    {
        public readonly SmallKind Kind = kind;
        public Vec3d At = at, Goal = at;
        public double Top = top, Timer, Scare;
        public bool Leaving;
        public readonly List<SmallThing> Things = [];
    }

    private readonly Random _rng = new(seed);
    private readonly List<Group> _groups = [];
    private readonly List<SmallThing> _bubbles = [];
    private readonly List<(Vec3d At, double Left, double Next)> _vents = [];
    private double _look, _breath, _time;

    /// <summary>Eine Blase ist an der Fläche zerplatzt.</summary>
    public event Action<Vec3d>? Popped;

    public IEnumerable<SmallThing> Things => _groups.SelectMany(g => g.Things).Concat(_bubbles);

    public int Count(SmallKind kind) => kind == SmallKind.Bubble ? _bubbles.Count : _groups.Where(g => g.Kind == kind).Sum(g => g.Things.Count);

    private double R(double lo, double hi) => lo + _rng.NextDouble() * (hi - lo);

    /// <summary>
    /// Einen Augenblick weiter. <paramref name="eye"/>: Augen des Betrachters, <paramref name="pace"/> sein Tempo, <paramref name="under"/>: Sie sind
    /// unter Wasser. <paramref name="day"/> 0 bis 1, <paramref name="warmth"/> Lufttemperatur, <paramref name="rain"/> 0 bis 1.
    /// </summary>
    public void Step(IBlockAccess world, double dt, Vec3d eye, double pace, bool under, double day, double warmth, double rain)
    {
        dt = System.Math.Min(dt, 0.1);
        _time += dt;
        if ((_look -= dt) <= 0)
        {
            _look = 0.35;
            Search(world, eye, under, day, warmth, rain);
        }
        for (int i = _groups.Count - 1; i >= 0; i--)
        {
            var g = _groups[i];
            double dx = g.At.X - eye.X, dz = g.At.Z - eye.Z;
            if (dx * dx + dz * dz > Gone * Gone || !world.IsLoaded((int)g.At.X, (int)g.At.Y, (int)g.At.Z)) g.Leaving = true;
            if (g.Kind == SmallKind.Dragonfly && (day < 0.45 || rain > 0.15 || warmth < DragonflyWarmth - 2)) g.Leaving = true;
            foreach (var t in g.Things) t.Shown = (float)System.Math.Clamp(t.Shown + (g.Leaving ? -dt : dt) * 1.2, 0, 1);
            if (g.Leaving && g.Things.All(t => t.Shown <= 0))
            {
                _groups.RemoveAt(i);
                continue;
            }
            switch (g.Kind)
            {
                case SmallKind.Fry: Swim(world, g, dt, eye, pace); break;
                case SmallKind.Strider: Skate(world, g, dt, eye); break;
                default: Fly(world, g, dt, eye); break;
            }
        }
        StepBubbles(world, dt, eye, under);
    }

    // ---------------- Auftauchen ----------------

    /// <summary>Oberster Wasserblock der Säule in der Nähe dieser Höhe, darüber Luft; null ohne offenes Wasser.</summary>
    private static int? Surface(IBlockAccess world, int x, int y, int z)
    {
        for (int k = 0; k <= 26; k++)
        {
            int at = y + 8 - k;
            if (!BlockRegistry.IsLiquid(world.GetBlock(x, at, z))) continue;
            ushort above = world.GetBlock(x, at + 1, z);
            return !BlockRegistry.IsLiquid(above) && !BlockRegistry.IsSolid(above) ? at : null;
        }
        return null;
    }

    private static bool Wet(IBlockAccess world, Vec3d p) => BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y), (int)System.Math.Floor(p.Z)));

    private static double TopOf(IBlockAccess world, int x, int y, int z) => y + BlockRegistry.LiquidHeight(world.GetBlock(x, y, z));

    private void Search(IBlockAccess world, Vec3d eye, bool under, double day, double warmth, double rain)
    {
        for (int k = 0; k < 3; k++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, far = R(Near, Far);
            int x = (int)System.Math.Floor(eye.X + System.Math.Cos(a) * far), z = (int)System.Math.Floor(eye.Z + System.Math.Sin(a) * far), from = (int)System.Math.Floor(eye.Y);
            if (!world.IsLoaded(x, from, z)) continue;
            if (under)
            {
                // vom Kopf unter Wasser aus liegt die Fläche weit oben
                while (from < eye.Y + 40 && BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(eye.X), from + 1, (int)System.Math.Floor(eye.Z)))) from++;
            }
            if (Surface(world, x, from, z) is not { } y) continue;
            int depth = 1;
            while (depth < 24 && BlockRegistry.IsLiquid(world.GetBlock(x, y - depth, z))) depth++;
            ushort water = world.GetBlock(x, y, z);
            if (!BlockRegistry.IsStillWater(water) || Content.Modes.ModeBlocks.IsHotWater(water)) continue;
            double top = TopOf(world, x, y, z);
            if (depth >= 2 && Groups(SmallKind.Fry) < MostSchools) AddSchool(world, x, y, z, depth, top);
            bool calm = !Streams.Is(water) && y != WorldConstants.SeaLevel;
            if (calm && warmth > StriderWarmth && day > 0.25 && rain < 0.3 && Groups(SmallKind.Strider) < MostStriders) AddStriders(x, y, z, top);
            if (calm && warmth > DragonflyWarmth && day > 0.6 && rain < 0.1 && _rng.NextDouble() < 0.25 && Groups(SmallKind.Dragonfly) < MostDragonflies) AddDragonfly(x, z, top);
            if (under && _vents.Count < 3 && _rng.NextDouble() < 0.3) _vents.Add((new Vec3d(x + R(0.2, 0.8), y - depth + 1.05, z + R(0.2, 0.8)), R(0.8, 3), 0));
        }
    }

    private int Groups(SmallKind kind) => _groups.Count(g => g.Kind == kind && !g.Leaving);

    private void AddSchool(IBlockAccess world, int x, int y, int z, int depth, double top)
    {
        var at = new Vec3d(x + 0.5, top - R(0.5, System.Math.Min(depth - 0.4, 5)), z + 0.5);
        if (!Wet(world, at)) return;
        var g = new Group(SmallKind.Fry, at, top);
        byte look = (byte)_rng.Next(Looks);
        int count = 9 + _rng.Next(12);
        for (int i = 0; i < count; i++)
        {
            var offset = new Vec3d(R(-1, 1), R(-0.4, 0.4), R(-1, 1)) * R(0.25, 0.85);
            g.Things.Add(new SmallThing { Kind = SmallKind.Fry, At = Wet(world, at + offset) ? at + offset : at, Offset = offset, Size = (float)R(0.07, 0.13), Phase = (float)R(0, 6), Look = look });
        }
        _groups.Add(g);
    }

    private void AddStriders(int x, int y, int z, double top)
    {
        var g = new Group(SmallKind.Strider, new Vec3d(x + 0.5, top, z + 0.5), top);
        for (int i = 3 + _rng.Next(4); i > 0; i--)
            g.Things.Add(new SmallThing { Kind = SmallKind.Strider, At = g.At + new Vec3d(R(-0.4, 0.4), 0, R(-0.4, 0.4)), Yaw = (float)R(0, 6.28), Size = (float)R(0.8, 1.15), Wait = R(0, 2) });
        _groups.Add(g);
    }

    private void AddDragonfly(int x, int z, double top)
    {
        var at = new Vec3d(x + 0.5, top + R(0.5, 1.3), z + 0.5);
        var g = new Group(SmallKind.Dragonfly, at, top);
        g.Things.Add(new SmallThing { Kind = SmallKind.Dragonfly, At = at, Yaw = (float)R(0, 6.28), Phase = (float)R(0, 6), Look = (byte)_rng.Next(Looks), Wait = R(0.5, 2) });
        _groups.Add(g);
    }

    // ---------------- Bewegung ----------------

    /// <summary>
    /// Der Schwarm zieht zu Zielen in der Nähe und hält sich in der Strömung; jeder Fisch folgt seinem Platz darin mit etwas Eigenleben. Kommt der
    /// Betrachter schnell näher, stiebt er davon.
    /// </summary>
    private void Swim(IBlockAccess world, Group g, double dt, Vec3d eye, double pace)
    {
        var flow = Waters.CurrentIn(world, g.At.ToBlockPos());
        g.Timer -= dt;
        g.Scare = System.Math.Max(0, g.Scare - dt);
        var away = g.At - eye;
        double near = away.Length;
        if (near < 1.3 + System.Math.Min(1.8, pace * 0.45) && g.Scare <= 0.5)
        {
            g.Scare = 1.4;
            var flee = new Vec3d(away.X, away.Y * 0.4, away.Z).Normalized();
            g.Goal = Reach(world, g, g.At, flee, R(3, 5));
            g.Timer = 1.5;
        }
        else if (g.Timer <= 0)
        {
            g.Timer = R(2, 6);
            double a = _rng.NextDouble() * System.Math.Tau;
            g.Goal = Reach(world, g, g.At, new Vec3d(System.Math.Cos(a), R(-0.35, 0.35), System.Math.Sin(a)).Normalized(), R(0.5, 4));
        }
        var way = g.Goal - g.At;
        double fast = g.Scare > 0 ? 2.6 : 0.45, dist = way.Length;
        if (dist > 0.05) g.At += way * (System.Math.Min(fast * dt, dist) / dist);

        double loose = g.Scare > 0 ? 1.5 : 1;
        for (int i = 0; i < g.Things.Count; i++)
        {
            var t = g.Things[i];
            double own = _time * 0.55 + t.Phase;
            var place = g.At + new Vec3d(t.Offset.X + 0.16 * System.Math.Sin(own), t.Offset.Y + 0.07 * System.Math.Sin(own * 1.7), t.Offset.Z + 0.16 * System.Math.Cos(own * 1.2)) * loose;
            var pull = (place - t.At) * (g.Scare > 0 ? 7 : 2.6);
            t.Velocity += (pull - t.Velocity) * System.Math.Min(1, dt * 4);
            var next = t.At + t.Velocity * dt;
            next = next with { Y = System.Math.Min(next.Y, g.Top - 0.12) };
            if (Wet(world, next)) t.At = next;
            else
            {
                t.Velocity = Vec3d.Zero;
                t.Offset *= 0.9; // sein Platz liegt im Ufer: näher zur Mitte
                if (!Wet(world, t.At)) t.At = g.At;
            }
            // In der Strömung stehen sie mit dem Kopf gegen das Wasser
            var head = t.Velocity - flow * 0.7;
            double level = System.Math.Sqrt(head.X * head.X + head.Z * head.Z);
            if (level > 0.03) t.Yaw = Turn(t.Yaw, System.Math.Atan2(-head.X, -head.Z), dt * (g.Scare > 0 ? 14 : 5));
            t.Pitch = (float)System.Math.Clamp(t.Velocity.Y * 0.8, -0.6, 0.6);
        }
    }

    /// <summary>Der fernste Punkt in dieser Richtung, bis zu dem überall Wasser ist.</summary>
    private static Vec3d Reach(IBlockAccess world, Group g, Vec3d from, Vec3d way, double most)
    {
        var good = from;
        for (double far = 0.4; far <= most; far += 0.4)
        {
            var p = from + way * far;
            p = p with { Y = System.Math.Min(p.Y, g.Top - 0.4) };
            if (!Wet(world, p) || !Wet(world, p with { Y = p.Y - 0.35 })) break;
            good = p;
        }
        return good;
    }

    private static float Turn(float yaw, double goal, double most) =>
        (float)(yaw + System.Math.Clamp(System.Math.IEEERemainder(goal - yaw, System.Math.Tau), -most, most));

    /// <summary>Wasserläufer: ruhen auf der Fläche, dann ein Ruck, der ausgleitet; von jedem, der nahe kommt, rucken sie fort.</summary>
    private void Skate(IBlockAccess world, Group g, double dt, Vec3d eye)
    {
        foreach (var t in g.Things)
        {
            t.Wait -= dt;
            double dx = t.At.X - eye.X, dz = t.At.Z - eye.Z, near = System.Math.Sqrt(dx * dx + dz * dz);
            bool scared = near < 1.8 && System.Math.Abs(t.At.Y - eye.Y) < 3;
            if (t.Wait <= 0 || scared && t.Velocity.Length < 0.3)
            {
                t.Wait = scared ? 0.3 : R(0.4, 2.6);
                double back = System.Math.Atan2(-(g.At.X - t.At.X), -(g.At.Z - t.At.Z)), a = scared ? System.Math.Atan2(-dx, -dz) + R(-0.5, 0.5)
                    : (g.At - t.At).Length > 1.6 ? back + R(-0.7, 0.7) : t.Yaw + R(-1.3, 1.3);
                t.Yaw = (float)a;
                double push = scared ? 2.6 : R(0.7, 1.7);
                t.Velocity = new Vec3d(-System.Math.Sin(a) * push, 0, -System.Math.Cos(a) * push);
            }
            t.Velocity *= System.Math.Exp(-dt * 4.2);
            var next = t.At + t.Velocity * dt;
            int x = (int)System.Math.Floor(next.X), y = (int)System.Math.Ceiling(g.Top) - 1, z = (int)System.Math.Floor(next.Z);
            ushort water = world.GetBlock(x, y, z);
            if (BlockRegistry.IsStillWater(water) && !Streams.Is(water) && !BlockRegistry.IsLiquid(world.GetBlock(x, y + 1, z))) t.At = next with { Y = TopOf(world, x, y, z) };
            else t.Velocity = Vec3d.Zero;
            // friert das Wasser zu oder verschwindet es, sind sie fort
            if (!BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(t.At.X), y, (int)System.Math.Floor(t.At.Z)))) g.Leaving = true;
        }
    }

    /// <summary>So nahe an den Augen vorbei führt keine Libelle ihren Flug (Blöcke).</summary>
    public const double DragonflyRoom = 0.7;

    /// <summary>
    /// Libelle: steht in der Luft, dann ein schneller, gerader Flug zur nächsten Stelle über dem Wasser oder am Ufer. Kommt man ihr zu nahe, fliegt
    /// sie sofort weiter.
    /// </summary>
    private void Fly(IBlockAccess world, Group g, double dt, Vec3d eye)
    {
        foreach (var t in g.Things)
        {
            t.Wait -= dt;
            if ((t.At - eye).Length < DragonflyRoom && (g.Goal - eye).Length < DragonflyRoom * 1.5) t.Wait = 0;
            if (t.Wait <= 0)
            {
                t.Wait = R(0.8, 3.2);
                for (int k = 0; k < 4; k++)
                {
                    var goal = new Vec3d(g.At.X + R(-4, 4), g.Top + R(0.35, 1.7), g.At.Z + R(-4, 4));
                    if (!Clear(world, t.At, goal) || (goal - eye).Length < DragonflyRoom * 1.5 || Passes(t.At, goal, eye) < DragonflyRoom) continue;
                    g.Goal = goal;
                    t.Yaw = (float)System.Math.Atan2(-(goal.X - t.At.X), -(goal.Z - t.At.Z));
                    break;
                }
            }
            var way = g.Goal - t.At;
            t.Velocity += (way * 3.2 - t.Velocity) * System.Math.Min(1, dt * 9);
            if (t.Velocity.Length > 5) t.Velocity *= 5 / t.Velocity.Length;
            t.At += t.Velocity * dt;
            t.Pitch = (float)System.Math.Clamp(-t.Velocity.Length * 0.06, -0.3, 0);
        }
    }

    /// <summary>Wie nahe die Strecke an <paramref name="eye"/> vorbeiführt; wer sich davon entfernt, darf immer.</summary>
    private static double Passes(Vec3d from, Vec3d to, Vec3d eye)
    {
        Vec3d way = to - from, side = eye - from;
        double along = (way.X * side.X + way.Y * side.Y + way.Z * side.Z) / System.Math.Max(way.Length * way.Length, 1e-6);
        return along <= 0 ? double.MaxValue : (from + way * System.Math.Min(along, 1) - eye).Length;
    }

    private static bool Clear(IBlockAccess world, Vec3d from, Vec3d to)
    {
        var way = to - from;
        int steps = (int)(way.Length / 0.4) + 1;
        for (int i = 0; i <= steps; i++)
            if ((from + way * (i / (double)steps)).ToBlockPos() is var p && world.GetBlock(p.X, p.Y, p.Z) != BlockIds.Air) return false;
        return true;
    }

    // ---------------- Luftblasen ----------------

    private void StepBubbles(IBlockAccess world, double dt, Vec3d eye, bool under)
    {
        for (int i = _vents.Count - 1; i >= 0; i--)
        {
            var (at, left, next) = _vents[i];
            if ((next -= dt) <= 0)
            {
                next = R(0.12, 0.4);
                AddBubble(at, R(0.018, 0.045));
            }
            if ((left -= dt) <= 0 || !Wet(world, at)) _vents.RemoveAt(i);
            else _vents[i] = (at, left, next);
        }
        // der eigene Atem
        _breath = under ? _breath - dt : 1.5;
        if (_breath <= 0)
        {
            _breath = R(2.8, 4.2);
            for (int i = 0; i < 5; i++) AddBubble(eye + new Vec3d(R(-0.16, 0.16), R(-0.34, -0.16), R(-0.16, 0.16)), R(0.02, 0.05));
        }
        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.Wait += dt;
            double sway = _time * 5 + b.Phase;
            b.Velocity = new Vec3d(System.Math.Sin(sway) * 0.12, System.Math.Min(0.35 + b.Size * 9, b.Velocity.Y + dt * 2), System.Math.Cos(sway * 0.8) * 0.12);
            var before = b.At;
            b.At += b.Velocity * dt;
            b.Shown = (float)System.Math.Min(1, b.Shown + dt * 6);
            if (Waters.SurfaceAt(world, b.At.X, b.At.Y, b.At.Z, 0, 0) is { } top && b.At.Y < top - 0.02 && b.Wait < 25) continue;
            _bubbles.RemoveAt(i);
            if (Waters.SurfaceAt(world, before.X, before.Y - 0.1, before.Z, 1, 1) is { } level && System.Math.Abs(level - before.Y) < 0.2) Popped?.Invoke(before with { Y = level });
        }
    }

    private void AddBubble(Vec3d at, double size)
    {
        if (_bubbles.Count < MostBubbles) _bubbles.Add(new SmallThing { Kind = SmallKind.Bubble, At = at, Size = (float)size, Phase = (float)R(0, 6) });
    }
}
