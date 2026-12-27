using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Was für kleine Fische ein Schwarm sind: Ukelei im See, Sprotten im kühlen Meer, Füsiliere und Ährenfische im warmen; in den kleinen Schwärmen
/// (<see cref="Minnows"/>) Elritzen und Jungfische.
/// </summary>
public enum ShoalKind : byte { Bleak, Sprat, Fusilier, Silverside, Minnow, Fry }

/// <summary>Wovor ein Schwarm ausweicht: Taucher, Boot, Raubfisch. So nahe (<paramref name="Reach"/>, Blöcke) kommt ihm kein Fisch.</summary>
public readonly record struct ShoalThreat(Vec3d At, double Reach);

/// <summary>Ein Fisch im großen Schwarm.</summary>
public struct ShoalFish
{
    public Vec3d At, Velocity;
    public float Yaw, Pitch, Roll, Size, Phase, Flash;

    /// <summary>Sein Platz: hinter der Spitze (Blöcke), zur Seite und nach oben.</summary>
    internal float Behind, Side, Up;
}

/// <summary>Ein großer Schwarm. <see cref="Shown"/> 0 bis 1: So weit ist er schon aufgetaucht.</summary>
public sealed class Shoal
{
    /// <summary>Abstand der Punkte seiner Spur (Blöcke).</summary>
    internal const double TrailStep = 0.25;

    public required ShoalKind Kind { get; init; }
    public required ShoalFish[] Fish { get; init; }
    public float Shown { get; internal set; }

    /// <summary>Höhe der Wasserfläche über ihm, und wo seine Spitze gerade ist.</summary>
    public double Top { get; internal set; }
    public Vec3d Head { get; internal set; }

    internal double Yaw, Pitch, Speed, Timer, Scare, Wave = -1, WaveIn, Long, Due;
    internal Vec3d Goal;

    /// <summary>In welche Richtung er am Ufer abdreht: 1 oder −1.</summary>
    internal int Side = 1;
    internal bool Leaving;
    internal readonly List<(Vec3d At, float Yaw)> Trail = []; // von der Spitze nach hinten
}

/// <summary>
/// Große Schwärme kleiner Fische in Seen und Meeren, 60 bis 200 Fische in jedem. Wie das übrige kleine Leben (<see cref="SmallLife"/>) kennt sie nur
/// das Spiel, nicht der Server. Die Spitze zieht von Ziel zu Ziel und hinterlässt eine Spur; jeder Fisch schwimmt an seinem Platz neben dieser Spur,
/// so dreht der ganze Schwarm der Reihe nach. Um alles, was ihn schreckt, teilt er sich und schließt sich dahinter wieder; bei einer Wendung läuft ein
/// Blitzen durch die Leiber. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed class Shoals(int seed)
{
    /// <summary>Höchstens so viele Schwärme zugleich, und so viele Fische in allen zusammen.</summary>
    public const int Most = 5, MostFish = 600;

    /// <summary>Fische in einem Schwarm.</summary>
    public const int Least = 60, Largest = 200;

    /// <summary>
    /// Ring um den Betrachter, in dem sie auftauchen; weiter als <see cref="Gone"/> verschwinden sie. Einem Taucher näher als <see cref="ClearSight"/> nur
    /// hinter seinem Rücken: Bis dorthin sieht er im trüben Wasser deutlich.
    /// </summary>
    public const double Near = 13, Far = 30, Gone = 42, Behind = 8, ClearSight = 18, DiveFar = 24;

    /// <summary>So tief muss das Wasser sein, im See und im Meer.</summary>
    public const int LakeDepth = 3, SeaDepth = 4;

    /// <summary>
    /// Tempo der Spitze beim Umherziehen, auf dem Weg zu einem fernen Taucher und auf der Flucht (Blöcke je Sekunde), und wie schnell sie dabei wendet
    /// (Rad je Sekunde).
    /// </summary>
    private const double Calm = 0.85, Coming = 2.4, Fast = 3.4, CalmTurn = 0.8, FastTurn = 3.2;

    /// <summary>
    /// Schwärme sind neugierig: Um einen Taucher ziehen sie in diesem Abstand herum, auf Zehn einmal ein Stück weiter hinaus. Wer weiter weg ist als
    /// <see cref="CircleFar"/> und ein Stück, kommt zügig herbei.
    /// </summary>
    private const double CircleNear = 4.5, CircleFar = 9, Stray = 0.1, StrayFar = 14;

    /// <summary>So viel früher, als er jemandem zu nahe käme, weicht ein Fisch schon zur Seite.</summary>
    private const double Early = 1.9;

    /// <summary>Weiter weg als so genügt jede zweite Rechnung.</summary>
    private const double Dim = 20;

    private readonly Random _rng = new(seed);
    private readonly List<Shoal> _all = [];
    private readonly List<ShoalThreat> _near = [];
    private double _look, _time;
    private int _wetTurn;

    public IReadOnlyList<Shoal> All => _all;

    public int FishCount => _all.Sum(s => s.Fish.Length);

    private double R(double lo, double hi) => lo + _rng.NextDouble() * (hi - lo);

    /// <summary>
    /// Einen Augenblick weiter. <paramref name="eye"/>: Augen des Betrachters, <paramref name="under"/>: Sie sind unter Wasser. <paramref name="mean"/>:
    /// Jahresmittel einer Säule in °C. <paramref name="threats"/>: wovor die Schwärme ausweichen, der Betrachter selbst gehört dazu, wenn er schwimmt.
    /// <paramref name="look"/>: wohin er blickt.
    /// </summary>
    public void Step(IBlockAccess world, double dt, Vec3d eye, bool under, Func<int, int, double> mean, IReadOnlyList<ShoalThreat> threats, Vec3d look = default)
    {
        dt = System.Math.Min(dt, 0.1);
        _time += dt;
        if ((_look -= dt) <= 0)
        {
            _look = 0.3;
            Search(world, eye, under, mean, look);
        }
        _wetTurn++;
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            var s = _all[i];
            double dx = s.Head.X - eye.X, dz = s.Head.Z - eye.Z;
            if (dx * dx + dz * dz > Gone * Gone || !world.IsLoaded((int)s.Head.X, (int)s.Head.Y, (int)s.Head.Z)) s.Leaving = true;
            s.Shown = (float)System.Math.Clamp(s.Shown + (s.Leaving ? -dt : dt) * 0.7, 0, 1);
            if (s.Leaving && s.Shown <= 0)
            {
                _all.RemoveAt(i);
                continue;
            }
            s.Due += dt;
            if (dx * dx + dz * dz > Dim * Dim && (_wetTurn + i) % 2 == 0) continue;
            double step = s.Due;
            s.Due = 0;
            // Räuber gibt es viele, die meisten weit weg von diesem Schwarm: Nur die nahen fragt jeder Fisch ab
            _near.Clear();
            foreach (var t in threats)
                if ((t.At - s.Head).Length < s.Long + t.Reach + 4) _near.Add(t);
            Lead(world, s, step, eye, under, _near);
            Follow(world, s, step, _near);
        }
    }

    /// <summary>Für den Probelauf und Tests: genau hier ein Schwarm dieser Größe.</summary>
    public Shoal? AddForTest(IBlockAccess world, ShoalKind kind, Vec3d at, int count) => Add(world, kind, at, count);

    public void Clear() => _all.Clear();

    // ---------------- Auftauchen ----------------

    private static bool Wet(IBlockAccess world, Vec3d p) => BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y), (int)System.Math.Floor(p.Z)));

    /// <summary>
    /// Der oberste Wasserblock dieser Säule nahe <paramref name="from"/> und die Tiefe darunter; null ohne offenes Wasser. Es steht still oder ist ein
    /// Fluss, kein Wasser, das jemand laufen lässt.
    /// </summary>
    internal static (int Y, int Depth)? Column(IBlockAccess world, int x, int z, int from)
    {
        for (int y = from + 8; y >= from - 18; y--)
        {
            ushort id = world.GetBlock(x, y, z);
            if (!BlockRegistry.IsLiquid(id)) continue;
            if (Content.Modes.ModeBlocks.IsHotWater(id) || !BlockRegistry.IsStillWater(id) && !Streams.Is(id) || BlockRegistry.IsLiquid(world.GetBlock(x, y + 1, z))) return null;
            int depth = 1;
            while (depth < 40 && BlockRegistry.IsLiquid(world.GetBlock(x, y - depth, z))) depth++;
            return (y, depth);
        }
        return null;
    }

    private void Search(IBlockAccess world, Vec3d eye, bool under, Func<int, int, double> mean, Vec3d look)
    {
        if (_all.Count(s => !s.Leaving) >= Most || FishCount >= MostFish - Least) return;
        int from = (int)System.Math.Floor(eye.Y);
        if (under)
            for (int i = 0; i < 48 && BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(eye.X), from + 1, (int)System.Math.Floor(eye.Z))); i++) from++;
        for (int k = 0; k < 4; k++)
        {
            double a = _rng.NextDouble() * System.Math.Tau, far = under ? R(Behind, DiveFar) : R(Near, Far);
            if (under && far < ClearSight && System.Math.Cos(a) * look.X + System.Math.Sin(a) * look.Z > -0.1 * far / Behind + 0.05) continue;
            int x = (int)System.Math.Floor(eye.X + System.Math.Cos(a) * far), z = (int)System.Math.Floor(eye.Z + System.Math.Sin(a) * far);
            if (!world.IsLoaded(x, from, z) || Column(world, x, z, from) is not ({ } y, >= LakeDepth and var depth)) continue;
            // weithin offenes Wasser: in einem Tümpel oder einem engen Bach ist kein Platz für so viele, in einem breiten Fluss für einen kleinen Schwarm
            bool stream = Streams.Is(world.GetBlock(x, y, z)), sea = !stream && y == WorldConstants.SeaLevel;
            if (sea && depth < SeaDepth) continue;
            int open = 0, room = sea ? 8 : stream ? 5 : 6;
            for (int i = 0; i < 8; i++)
            {
                double b = i * System.Math.Tau / 8;
                if (Column(world, x + (int)(System.Math.Cos(b) * room), z + (int)(System.Math.Sin(b) * room), y) is (var ty, >= LakeDepth) && ty == y) open++;
            }
            if (open < (sea ? 6 : stream ? 4 : 5)) continue;
            bool warm = sea && mean(x, z) > (Gen.TerrainGenerator.CoolSeaBelow + Gen.TerrainGenerator.WarmSeaAbove) / 2;
            if (!sea && mean(x, z) < 1) continue;
            var kind = !sea ? ShoalKind.Bleak : !warm ? ShoalKind.Sprat : _rng.Next(2) == 0 ? ShoalKind.Fusilier : ShoalKind.Silverside;
            double top = y + BlockRegistry.LiquidHeight(world.GetBlock(x, y, z));
            // Wer taucht, soll sie in seiner Höhe sehen; von oben sieht man nur, was flach zieht
            double below = under ? System.Math.Clamp(top - eye.Y + R(-2.5, 3), 1.2, System.Math.Max(1.2, depth - 1.2)) : R(1.2, System.Math.Clamp(depth - 1.2, 1.2, 4));
            int count = sea ? _rng.Next(80, Largest + 1) : _rng.Next(Least, stream ? 81 : 121);
            Add(world, kind, new Vec3d(x + 0.5, top - below, z + 0.5), System.Math.Min(count, MostFish - FishCount));
            return;
        }
    }

    private Shoal? Add(IBlockAccess world, ShoalKind kind, Vec3d at, int count)
    {
        if (count < 1 || Waters.SurfaceAt(world, at.X, at.Y, at.Z, 0, 48) is not { } top) return null;
        // Länge und Dicke wachsen mit der Zahl; ein kleiner Fisch hat etwa eine Körperlänge Platz um sich
        double wide = 0.42 * System.Math.Cbrt(count / 20.0), length = 3.6 * wide * 2;
        var s = new Shoal { Kind = kind, Fish = new ShoalFish[count], Top = top, Head = at, Goal = at, Yaw = R(-3.1, 3.1), Speed = Calm, Long = length, WaveIn = R(2, 6), Side = _rng.Next(2) * 2 - 1 };
        var back = new Vec3d(System.Math.Sin(s.Yaw), 0, System.Math.Cos(s.Yaw));
        for (double d = 0; d <= length + 1; d += Shoal.TrailStep) s.Trail.Add((at + back * d, (float)s.Yaw));
        float body = (float)(kind switch { ShoalKind.Bleak => 0.2, ShoalKind.Sprat => 0.19, ShoalKind.Fusilier => 0.24, _ => 0.17 });
        for (int i = 0; i < count; i++)
        {
            // gleichmäßig in einer langen Spindel, vorn und hinten schmal
            double u = R(0.02, 0.98), thick = System.Math.Sqrt(System.Math.Sin(u * System.Math.PI)), a = R(0, System.Math.Tau), r = System.Math.Sqrt(_rng.NextDouble()) * thick * wide;
            ref var f = ref s.Fish[i];
            (f.Behind, f.Side, f.Up) = ((float)(u * length), (float)(System.Math.Cos(a) * r * 1.35), (float)(System.Math.Sin(a) * r * 0.8));
            (f.Size, f.Phase, f.Yaw) = (body * (float)R(0.85, 1.15), (float)R(0, 6.28), (float)s.Yaw);
            f.At = Place(s, f, 0);
            if (!Wet(world, f.At)) f.At = at;
        }
        _all.Add(s);
        return s;
    }

    // ---------------- Bewegung ----------------

    /// <summary>Die Spitze: Ziele in der Nähe des Betrachters, damit er etwas davon hat, sanfte Wendungen, und weg von allem, was zu nahe kommt.</summary>
    private void Lead(IBlockAccess world, Shoal s, double dt, Vec3d eye, bool under, List<ShoalThreat> threats)
    {
        s.Timer -= dt;
        s.Scare = System.Math.Max(0, s.Scare - dt);
        var middle = s.Trail[System.Math.Min(s.Trail.Count - 1, (int)(s.Long * 0.35 / Shoal.TrailStep))].At;
        foreach (var t in threats)
        {
            var off = s.Head - t.At;
            if (System.Math.Min(off.Length, (middle - t.At).Length) > t.Reach + 0.6 || s.Scare > 0.7) continue;
            s.Scare = 1.6;
            if (s.Wave < 0) s.Wave = 0;
            s.Goal = Reach(world, s, new Vec3d(off.X, off.Y * 0.3, off.Z).Normalized(), R(6, 9));
            s.Timer = 1.6;
        }
        if (s.Timer <= 0 || (s.Goal - s.Head).Length < 0.8)
        {
            s.Timer = R(5, 11);
            double best = 0;
            for (int k = 0; k < 6 && best < (under ? 3 : 6); k++)
            {
                double a = R(0, System.Math.Tau), ring = R(4, 16);
                if (under)
                {
                    // ein Stück weiter um ihn herum, immer in derselben Richtung, bis dort kein Wasser mehr ist
                    if (k == 2) s.Side = -s.Side;
                    a = System.Math.Atan2(s.Head.Z - eye.Z, s.Head.X - eye.X) + s.Side * R(0.5, 1.1);
                    ring = _rng.NextDouble() < Stray ? R(CircleFar, StrayFar) : R(CircleNear, CircleFar);
                }
                var goal = new Vec3d(eye.X + System.Math.Cos(a) * ring, under ? eye.Y + R(-2, 1.8) : s.Top - R(1, 3), eye.Z + System.Math.Sin(a) * ring);
                if (k >= 4) goal = s.Head + new Vec3d(R(-9, 9), R(-1, 1), R(-9, 9)); // dorthin geht es nicht: irgendwohin
                var way = goal - s.Head;
                double far = System.Math.Min(way.Length, 14);
                if (far < 1) continue;
                var end = Reach(world, s, way.Normalized(), far);
                if ((end - s.Head).Length is var free && free <= best) continue;
                (best, s.Goal) = (free, end);
            }
        }
        // Blitzen: bei jeder Flucht, sonst ab und zu
        if (s.Wave >= 0 && (s.Wave += dt * (s.Scare > 0 ? 7 : 3.4)) > s.Long + 1) s.Wave = -1;
        if ((s.WaveIn -= dt) <= 0) (s.WaveIn, s.Wave) = (R(3, 9), s.Wave < 0 ? 0 : s.Wave);

        var to = s.Goal - s.Head;
        double want = System.Math.Atan2(-to.X, -to.Z), turn = (s.Scare > 0 ? FastTurn : CalmTurn) * dt, level = System.Math.Sqrt(to.X * to.X + to.Z * to.Z);
        double away = under ? (s.Head - eye).Length : 0, steep = away > CircleFar + 3 ? 1 : 0.5; // von weit oben taucht er steil herab
        s.Yaw += System.Math.Clamp(System.Math.IEEERemainder(want - s.Yaw, System.Math.Tau), -turn, turn);
        s.Pitch += (System.Math.Clamp(System.Math.Atan2(to.Y, System.Math.Max(level, 0.5)), -steep, steep) - s.Pitch) * System.Math.Min(1, dt * 1.5);
        s.Speed += ((s.Scare > 0 ? Fast : away > CircleFar + 3 ? Coming : Calm) - s.Speed) * System.Math.Min(1, dt * (s.Scare > 0 ? 6 : 1));
        var ahead = new Vec3d(-System.Math.Sin(s.Yaw) * System.Math.Cos(s.Pitch), System.Math.Sin(s.Pitch), -System.Math.Cos(s.Yaw) * System.Math.Cos(s.Pitch));
        var next = s.Head + ahead * (s.Speed * dt);
        next = next with { Y = System.Math.Min(next.Y, s.Top - 0.7) };
        if (Wet(world, next) && Wet(world, next + ahead * 0.7))
        {
            s.Head = next;
            if ((next - s.Trail[0].At).Length >= Shoal.TrailStep)
            {
                s.Trail.Insert(0, (next, (float)s.Yaw));
                s.Trail.RemoveAt(s.Trail.Count - 1);
            }
        }
        else
        {
            s.Yaw += 1.8 * dt * s.Side; // am Ufer entlang drehen, bis der Weg frei ist
            s.Timer = System.Math.Min(s.Timer, 0.4);
        }
    }

    /// <summary>Der fernste Punkt in dieser Richtung, bis zu dem auch für die Breite des Schwarms überall Wasser ist.</summary>
    private static Vec3d Reach(IBlockAccess world, Shoal s, Vec3d way, double most)
    {
        var good = s.Head;
        for (double far = 0.7; far <= most; far += 0.7)
        {
            var p = s.Head + way * far;
            p = p with { Y = System.Math.Min(p.Y, s.Top - 0.8) };
            if (!Wet(world, p) || !Wet(world, p with { Y = p.Y - 0.9 }) || !Wet(world, p + new Vec3d(way.Z, 0, -way.X) * 0.9) || !Wet(world, p - new Vec3d(way.Z, 0, -way.X) * 0.9)) break;
            good = p;
        }
        return good;
    }

    /// <summary>Wo dieser Fisch hingehört: neben der Spur, so weit hinter der Spitze, wie es sein Platz ist, mit etwas Eigenleben.</summary>
    private static Vec3d Place(Shoal s, in ShoalFish f, double time) => Place(s, f, time, out _);

    private static Vec3d Place(Shoal s, in ShoalFish f, double time, out float yaw)
    {
        double along = f.Behind / Shoal.TrailStep;
        int i = System.Math.Min((int)along, s.Trail.Count - 2);
        (var a, yaw) = s.Trail[i];
        var at = a + (s.Trail[i + 1].At - a) * System.Math.Min(1, along - i);
        double own = time * 0.7 + f.Phase, side = f.Side + 0.11 * System.Math.Sin(own), up = f.Up + 0.07 * System.Math.Sin(own * 1.6);
        return new Vec3d(at.X + System.Math.Cos(yaw) * side, at.Y + up, at.Z - System.Math.Sin(yaw) * side);
    }

    private void Follow(IBlockAccess world, Shoal s, double dt, List<ShoalThreat> threats)
    {
        bool scared = s.Scare > 0;
        double pull = scared ? 5.5 : 2.4, most = scared ? 6 : 3.4, soft = System.Math.Min(1, dt * (scared ? 9 : 5));
        for (int i = 0; i < s.Fish.Length; i++)
        {
            ref var f = ref s.Fish[i];
            var place = Place(s, f, _time, out float way);
            // Um das, was ihn schreckt, bleibt eine Lücke: Wer links schwimmt, weicht nach links aus, so teilt sich der Schwarm davor und schließt sich dahinter
            foreach (var t in threats)
            {
                var off = place - t.At;
                if (off.Length >= t.Reach * Early) continue;
                var ahead = new Vec3d(-System.Math.Sin(way), 0, -System.Math.Cos(way));
                double along = off.X * ahead.X + off.Z * ahead.Z;
                var side = off - ahead * along;
                double beside = side.Length, clear = 1 - along * along / (t.Reach * t.Reach * Early * Early);
                if (clear <= 0 || beside >= t.Reach * System.Math.Sqrt(clear)) continue;
                // auf der Seite, auf der er schon ist: Sonst schösse mancher mitten hindurch auf die andere
                var here = f.At - t.At;
                side = side * 0.3 + here - ahead * (here.X * ahead.X + here.Z * ahead.Z);
                beside = side.Length;
                if (beside < 0.05) (side, beside) = (new Vec3d(-ahead.Z, 0, ahead.X) * (f.Side < 0 ? -1 : 1), 1);
                place = t.At + ahead * along + side * (t.Reach * System.Math.Sqrt(clear) / beside);
            }
            place = place with { Y = System.Math.Min(place.Y, s.Top - 0.22) };
            var go = (place - f.At) * pull;
            double fast = go.Length;
            if (fast > most) go *= most / fast;
            f.Velocity += (go - f.Velocity) * soft;
            var next = f.At + f.Velocity * dt;
            // Jeden dritten Fisch je Bild: So kommt keiner in den Grund, und es kostet fast nichts
            if ((i + _wetTurn) % 3 == 0 && !Wet(world, next + f.Velocity * (dt * 3)))
            {
                f.Velocity = Vec3d.Zero;
                (f.Side, f.Up) = (f.Side * 0.8f, f.Up * 0.8f + 0.02f);
                if (!Wet(world, f.At)) f.At = s.Head;
            }
            else f.At = next;

            double level = System.Math.Sqrt(f.Velocity.X * f.Velocity.X + f.Velocity.Z * f.Velocity.Z);
            if (level > 0.12)
            {
                double turn = System.Math.IEEERemainder(System.Math.Atan2(-f.Velocity.X, -f.Velocity.Z) - f.Yaw, System.Math.Tau), step = dt * (scared ? 12 : 5);
                f.Yaw += (float)System.Math.Clamp(turn, -step, step);
            }
            f.Pitch = (float)System.Math.Clamp(f.Velocity.Y * 0.5, -0.6, 0.6);
            // Die Welle des Blitzens: Wo sie gerade ist, legen sich die Fische auf die Seite und spiegeln die Sonne
            double wave = s.Wave < 0 ? 9 : f.Behind - s.Wave;
            f.Flash = (float)System.Math.Exp(-wave * wave * 1.7);
            f.Roll = f.Flash * ((f.Side > 0) ? 1.05f : -1.05f);
        }
    }
}


