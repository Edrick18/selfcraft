using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Kleine Schwärme in Teichen, Bächen und am flachen Ufer: Jungfische im stehenden Wasser, Elritzen im fließenden, 15 bis 40 je Teich oder
/// Bachabschnitt. Sie stehen in lockeren Trupps dicht unter der Fläche, in den Lücken zwischen dem Kraut, so sieht man sie auch vom Ufer aus. Steigt
/// jemand hinein, stieben sie auseinander; hält er still, kommen sie neugierig zurück. Wie die großen Schwärme (<see cref="Shoals"/>) kennt sie nur
/// das Spiel, zu angeln sind sie nicht. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed class Minnows(int seed)
{
    /// <summary>Höchstens so viele Teiche und Bachabschnitte zugleich, Fische in einem, und in allen zusammen.</summary>
    public const int MostPatches = 4, Fewest = 15, Largest = 40, MostFish = MostPatches * Largest;

    /// <summary>Ab so vielen Wasserblöcken lebt etwas darin; in einer Pfütze nicht. Tiefer als <see cref="Shallow"/> beginnt kein Abschnitt.</summary>
    public const int LeastWater = 30, Shallow = 3;

    /// <summary>So weit weg vom Betrachter werden sie noch gesucht, und weiter als <see cref="Gone"/> verschwinden sie.</summary>
    public const double Far = 20, Gone = 30;

    /// <summary>Ein Abschnitt reicht so weit um seine Mitte und so viele Blöcke unter die Fläche.</summary>
    private const int Reach = 9, Wide = 2 * Reach + 1, Layers = 3;

    /// <summary>Abstand, den ein Trupp zu einem Schwimmer hält: je schneller der ist, desto mehr. Hält einer schon eine Weile still, darf er näher heran.</summary>
    private const double Bold = 0.8, PerPace = 0.45, Shy = 2.6, Trusting = 0.6;

    /// <summary>Steigt jemand ins Wasser, erschrecken so lange (Sekunden) alle in diesem Umkreis.</summary>
    private const double SplashTime = 0.8, SplashReach = 3.6;

    /// <summary>So lange muss er stillhalten (Sekunden), und so langsam muss er dafür sein (Blöcke je Sekunde).</summary>
    private const double Patience = 3, Still = 0.7;

    private const double Calm = 0.4, Coming = 1.1, Fast = 3.2;

    private enum Cell : byte { None, Grown, Open }

    /// <summary>Ein Trupp; gezeichnet wird er wie ein großer Schwarm.</summary>
    private sealed class Troop(Shoal body, int at)
    {
        public readonly Shoal Body = body;
        public readonly List<int> Way = []; // Zellen bis zum Ziel, die nächste zuletzt
        public int At = at;
        public Vec3d Middle, Spot, Flow;
        public double Wait, Scare;
        public bool Placed;
    }

    /// <summary>Ein Teich oder Bachabschnitt mit dem Wasser darin, Fach für Fach. Oben ist Schicht 0.</summary>
    private sealed class Patch(int x, int y, int z)
    {
        public readonly int X = x - Reach, Y = y, Z = z - Reach;
        public readonly Cell[] Cells = new Cell[Wide * Wide * Layers];
        public readonly List<Troop> Troops = [];
        public readonly double Top = y + BlockRegistry.LiquidHeight(BlockIds.Water);
        public double Check;
        public int Water;
        public bool Leaving;

        public Vec3d Middle => new(X + Reach + 0.5, Y + 0.5, Z + Reach + 0.5);

        public static int Index(int dx, int layer, int dz) => (layer * Wide + dz) * Wide + dx;

        public Vec3d Center(int cell) => new(X + cell % Wide + 0.5, Y - cell / (Wide * Wide) + 0.5, Z + cell / Wide % Wide + 0.5);

        /// <summary>Das Fach an dieser Stelle, −1 außerhalb.</summary>
        public int IndexAt(Vec3d p)
        {
            int dx = (int)System.Math.Floor(p.X) - X, layer = Y - (int)System.Math.Floor(p.Y), dz = (int)System.Math.Floor(p.Z) - Z;
            return dx is < 0 or >= Wide || dz is < 0 or >= Wide || layer is < 0 or >= Layers ? -1 : Index(dx, layer, dz);
        }

        /// <summary>Die Mitte seines Wassers.</summary>
        public (int X, int Z) Heart()
        {
            int dx = 0, dz = 0;
            for (int i = 0; i < Cells.Length; i++)
                if (Cells[i] != Cell.None) (dx, dz) = (dx + i % Wide, dz + i / Wide % Wide);
            return (X + (dx + Water / 2) / Water, Z + (dz + Water / 2) / Water);
        }

        /// <summary>Höhe der Wasserfläche über dieser Stelle; ein Bach fällt in Stufen.</summary>
        public double Surface(Vec3d p)
        {
            int i = IndexAt(p), layer = i / (Wide * Wide);
            while (layer > 0 && Cells[i - Wide * Wide] != Cell.None) (i, layer) = (i - Wide * Wide, layer - 1);
            return Top - System.Math.Max(0, layer);
        }

        public Cell this[Vec3d p] => IndexAt(p) is >= 0 and var i ? Cells[i] : Cell.None;
    }

    private readonly Random _rng = new(seed);
    private readonly List<Patch> _patches = [];
    private readonly List<Shoal> _all = [];
    private readonly int[] _from = new int[Wide * Wide * Layers], _queue = new int[Wide * Wide * Layers];
    private double _search, _time, _pace, _still, _splash;
    private Vec3d? _last;
    private bool _swam;

    /// <summary>Alle Trupps; <see cref="Shoal.Shown"/> 0 heißt, dass einer noch auf eine Stelle wartet, an der ihn niemand auftauchen sieht.</summary>
    public IReadOnlyList<Shoal> All => _all;

    public int FishCount => _all.Sum(s => s.Fish.Length);

    private double R(double lo, double hi) => lo + _rng.NextDouble() * (hi - lo);

    /// <summary>
    /// Einen Augenblick weiter. <paramref name="eye"/>: Augen des Betrachters, <paramref name="look"/>: wohin er blickt, <paramref name="swims"/>: Er ist
    /// im Wasser. <paramref name="threats"/>: wovor sie sonst fliehen, etwa Boot, Raubfisch, andere Spieler.
    /// </summary>
    public void Step(IBlockAccess world, double dt, Vec3d eye, Vec3d look, bool swims, IReadOnlyList<ShoalThreat> threats)
    {
        if (dt <= 0) return;
        if (_last is { } last) _pace += (System.Math.Min((eye - last).Length / dt, 9) - _pace) * System.Math.Min(1, dt * 6);
        _last = eye;
        _still = swims && _swam && _pace < Still ? _still + dt : 0;
        _splash = swims && !_swam ? SplashTime : _splash - dt;
        _swam = swims;
        dt = System.Math.Min(dt, 0.1);
        _time += dt;
        if ((_search -= dt) <= 0)
        {
            _search = 0.35;
            if (_patches.Count < MostPatches) Search(world, eye);
        }
        for (int i = _patches.Count - 1; i >= 0; i--)
        {
            var p = _patches[i];
            if ((p.Check -= dt) <= 0)
            {
                p.Check = 2.5;
                var off = p.Middle - eye;
                if (off.X * off.X + off.Z * off.Z > Gone * Gone || !Survey(world, p, p.Troops[0].At)) p.Leaving = true;
            }
            foreach (var t in p.Troops)
            {
                if (!t.Placed) t.Placed = !p.Leaving && Place(p, t, eye, look);
                t.Body.Shown = (float)System.Math.Clamp(t.Body.Shown + (p.Leaving ? -dt : t.Placed ? dt : 0) * 1.1, 0, 1);
                if (t.Placed) Swim(world, p, t, dt, eye, swims, threats);
            }
            if (!p.Leaving || p.Troops.Any(t => t.Body.Shown > 0)) continue;
            foreach (var t in p.Troops) _all.Remove(t.Body);
            _patches.RemoveAt(i);
        }
    }

    public void Clear()
    {
        _patches.Clear();
        _all.Clear();
    }

    // ---------------- Wo sie leben ----------------

    private void Search(IBlockAccess world, Vec3d eye)
    {
        for (int k = 0; k < 5; k++)
        {
            double a = R(0, System.Math.Tau), far = R(0, 3 + k * (Far - 3) / 4); // was nah ist, kommt eher dran
            int x = (int)System.Math.Floor(eye.X + System.Math.Cos(a) * far), z = (int)System.Math.Floor(eye.Z + System.Math.Sin(a) * far), from = (int)System.Math.Floor(eye.Y);
            if (!world.IsLoaded(x, from, z) || Shoals.Column(world, x, z, from) is not (var y, <= Shallow)) continue;
            if (y == WorldConstants.SeaLevel && !Streams.Is(world.GetBlock(x, y, z))) continue; // nicht im Meer
            if (_patches.Any(o => o[new Vec3d(x + 0.5, y + 0.5, z + 0.5)] != Cell.None)) continue;
            var p = new Patch(x, y, z);
            if (!Survey(world, p, Patch.Index(Reach, 0, Reach))) continue;
            // In die Mitte des Wassers gerückt, dann gehört ein Teich ganz dazu; keine zwei ineinander, aber unter einem Wehr beginnt ein eigener
            var (cx, cz) = p.Heart();
            if (_patches.Any(o => o.Y == y && System.Math.Max(System.Math.Abs(o.X + Reach - cx), System.Math.Abs(o.Z + Reach - cz)) < Wide)) continue;
            p = new Patch(cx, y, cz) { Check = 2.5 };
            int start = Patch.Index(x - p.X, 0, z - p.Z);
            if (!Survey(world, p, start)) continue;
            Settle(p, start, Streams.Is(world.GetBlock(x, y, z)));
            _patches.Add(p);
            return;
        }
    }

    /// <summary>Das zusammenhängende Wasser des Abschnitts von diesem Fach aus neu aufnehmen. Falsch, wenn es zu wenig ist.</summary>
    private bool Survey(IBlockAccess world, Patch p, int start)
    {
        int head = 0, tail = 0;
        Array.Clear(p.Cells);
        if (!Take(start % Wide, start / (Wide * Wide), start / Wide % Wide)) return false;
        while (head < tail)
        {
            int cell = _queue[head++], dx = cell % Wide, layer = cell / (Wide * Wide), dz = cell / Wide % Wide;
            if (dx > 0) Take(dx - 1, layer, dz);
            if (dx < Wide - 1) Take(dx + 1, layer, dz);
            if (dz > 0) Take(dx, layer, dz - 1);
            if (dz < Wide - 1) Take(dx, layer, dz + 1);
            if (layer > 0) Take(dx, layer - 1, dz);
            if (layer < Layers - 1) Take(dx, layer + 1, dz);
        }
        p.Water = tail;
        return tail >= LeastWater;

        bool Take(int dx, int layer, int dz)
        {
            int cell = Patch.Index(dx, layer, dz), x = p.X + dx, y = p.Y - layer, z = p.Z + dz;
            if (p.Cells[cell] != Cell.None) return false;
            ushort id = world.GetBlock(x, y, z);
            if (!BlockRegistry.IsStillWater(id) || Content.Modes.ModeBlocks.IsHotWater(id) || layer == 0 && BlockRegistry.IsLiquid(world.GetBlock(x, y + 1, z))) return false;
            p.Cells[cell] = id == BlockIds.Water || Streams.Is(id) && !Waterlife.Is(id) ? Cell.Open : Cell.Grown;
            _queue[tail++] = cell;
            return true;
        }
    }

    private void Settle(Patch p, int start, bool brook)
    {
        int fish = System.Math.Clamp(p.Water / 2, Fewest, Largest), troops = System.Math.Clamp(fish / 5, 3, 8);
        for (int k = 0; k < troops; k++)
        {
            var body = new Shoal { Kind = brook ? ShoalKind.Minnow : ShoalKind.Fry, Fish = new ShoalFish[fish / troops + (k < fish % troops ? 1 : 0)], Top = p.Top };
            for (int i = 0; i < body.Fish.Length; i++)
            {
                ref var f = ref body.Fish[i];
                (f.Behind, f.Side, f.Up) = ((float)R(-0.55, 0.55), (float)R(-0.55, 0.55), (float)R(-0.16, 0.16));
                (f.Size, f.Phase, f.Yaw) = ((brook ? 0.18f : 0.15f) * (float)R(0.8, 1.2), (float)R(0, 6.28), (float)R(-3.1, 3.1));
            }
            p.Troops.Add(new Troop(body, start));
            _all.Add(body);
        }
    }

    /// <summary>Der Trupp taucht auf, wo ihn niemand kommen sieht: im Rücken des Betrachters oder so weit weg, dass man so kleine Fische nicht erkennt.</summary>
    private bool Place(Patch p, Troop t, Vec3d eye, Vec3d look)
    {
        for (int k = 0; k < 6; k++)
        {
            int cell = _rng.Next(p.Cells.Length);
            if (p.Cells[cell] != Cell.Open) continue;
            var at = Inside(p, cell);
            var off = at - eye;
            if (off.Length < 14 && (off.X * look.X + off.Z * look.Z > 0.05 * off.Length || off.Length < 1)) continue;
            (t.At, t.Middle, t.Spot, t.Wait) = (cell, at, at, R(0, 2));
            for (int i = 0; i < t.Body.Fish.Length; i++) t.Body.Fish[i].At = Seat(p, t, t.Body.Fish[i]);
            return true;
        }
        return false;
    }

    /// <summary>Eine Stelle in diesem Fach, unter der Fläche und nicht auf dem Grund.</summary>
    private Vec3d Inside(Patch p, int cell)
    {
        var c = p.Center(cell);
        return new Vec3d(c.X + R(-0.25, 0.25), System.Math.Min(c.Y + R(-0.1, 0.25), p.Surface(c) - 0.25), c.Z + R(-0.25, 0.25));
    }

    // ---------------- Bewegung ----------------

    private void Swim(IBlockAccess world, Patch p, Troop t, double dt, Vec3d eye, bool swims, IReadOnlyList<ShoalThreat> threats)
    {
        var body = t.Body;
        body.Top = p.Surface(t.Middle);
        t.Scare = System.Math.Max(0, t.Scare - dt);
        t.Wait -= dt;
        bool calm = _still > Patience;
        double room = _splash > 0 ? SplashReach : calm ? Trusting : System.Math.Min(Bold + _pace * PerPace, Shy);
        // Der Schwimmer reicht von den Augen bis zu den Füßen
        if (swims) Fright(p, t, new Vec3d(eye.X, System.Math.Clamp(t.Middle.Y, eye.Y - 1.6, eye.Y + 0.2), eye.Z), room);
        foreach (var threat in threats) Fright(p, t, threat.At, threat.Reach * 0.5);

        if (t.Way.Count == 0 && t.Wait <= 0)
        {
            t.Wait = swims && !calm ? R(0.6, 2) : R(1.5, 5);
            t.Flow = Waters.CurrentIn(world, t.Middle.ToBlockPos());
            Head(p, t, eye, swims ? room + 0.7 : null, null);
        }
        if (t.Way.Count > 0 && (t.Spot - t.Middle).Length < 0.3)
        {
            t.At = t.Way[^1];
            t.Way.RemoveAt(t.Way.Count - 1);
            t.Spot = Inside(p, t.At);
        }
        var way = t.Spot - t.Middle;
        double pace = t.Scare > 0 ? Fast : swims && t.Way.Count > 1 ? Coming : Calm, dist = way.Length;
        if (dist > 0.02) t.Middle += way * (System.Math.Min(pace * dt, dist) / dist);
        body.Head = t.Middle;

        bool burst = t.Scare > 0.75;
        for (int i = 0; i < body.Fish.Length; i++)
        {
            ref var f = ref body.Fish[i];
            if (!burst)
            {
                var pull = (Seat(p, t, f) - f.At) * (t.Scare > 0 ? 4 : 2.2);
                double most = t.Scare > 0 ? 3.4 : 1.6;
                if (pull.Length > most) pull *= most / pull.Length;
                f.Velocity += (pull - f.Velocity) * System.Math.Min(1, dt * 4);
            }
            else f.Velocity *= System.Math.Exp(-dt * 1.2);
            var next = f.At + f.Velocity * dt;
            next = next with { Y = System.Math.Min(next.Y, p.Surface(next) - 0.1 - f.Size * 0.3) };
            // Maul und Schwanz bleiben aus Ufer und Grund heraus
            var nose = f.Velocity.Length is > 0.05 and var v ? f.Velocity * (f.Size * 0.6 / v) : Vec3d.Zero;
            if (p[next + nose] != Cell.None && p[next with { Y = next.Y - f.Size * 0.3 }] != Cell.None) f.At = next;
            else
            {
                f.Velocity *= -0.25;
                if (p[f.At] == Cell.None) f.At = t.Middle;
            }
            // In der Strömung stehen sie mit dem Kopf gegen das Wasser
            var head = f.Velocity - t.Flow * 0.7;
            double level = System.Math.Sqrt(head.X * head.X + head.Z * head.Z);
            if (level > 0.04)
            {
                double turn = System.Math.IEEERemainder(System.Math.Atan2(-head.X, -head.Z) - f.Yaw, System.Math.Tau), step = dt * (t.Scare > 0 ? 16 : 5);
                f.Yaw += (float)System.Math.Clamp(turn, -step, step);
            }
            f.Pitch = (float)System.Math.Clamp(f.Velocity.Y * 0.7, -0.6, 0.6);
            f.Flash = (float)System.Math.Max(0, f.Flash - dt * 2.5);
            f.Roll = f.Flash * (f.Side > 0 ? 0.9f : -0.9f);
        }
    }

    /// <summary>Sein Platz im Trupp, mit etwas Eigenleben; wo Kraut steht oder kein Wasser ist, rückt er zur Mitte.</summary>
    private Vec3d Seat(Patch p, Troop t, in ShoalFish f)
    {
        double own = _time * 0.6 + f.Phase;
        var off = new Vec3d(f.Behind + 0.14 * System.Math.Sin(own), f.Up + 0.05 * System.Math.Sin(own * 1.7), f.Side + 0.14 * System.Math.Cos(own * 1.2));
        return p[t.Middle + off] == Cell.Open ? t.Middle + off : t.Middle + off * 0.35;
    }

    /// <summary>Kommt etwas dem Trupp zu nahe, stiebt er auseinander, jeder in seine Richtung, und sammelt sich ein Stück weiter wieder.</summary>
    private void Fright(Patch p, Troop t, Vec3d at, double reach)
    {
        if (t.Scare > 0.4 || (t.Middle - at).Length > reach) return;
        t.Scare = 1.3;
        for (int i = 0; i < t.Body.Fish.Length; i++)
        {
            ref var f = ref t.Body.Fish[i];
            var off = f.At - at;
            double a = System.Math.Atan2(off.Z, off.X) + R(-0.9, 0.9), fast = R(2.4, 4.2);
            f.Velocity = new Vec3d(System.Math.Cos(a) * fast, R(-0.4, 0.3), System.Math.Sin(a) * fast);
            f.Flash = (float)R(0.3, 1);
        }
        Head(p, t, at, null, at);
    }

    /// <summary>
    /// Ein neues Ziel und der Weg dorthin durch das Wasser: auf der Flucht (<paramref name="flee"/>) weg davon, bei einem Schwimmer ringsum in seine Nähe
    /// (<paramref name="ring"/>), jeder Trupp in eine andere Richtung, sonst ein paar Blöcke weiter, am liebsten in der obersten Schicht.
    /// </summary>
    private void Head(Patch p, Troop t, Vec3d eye, double? ring, Vec3d? flee)
    {
        int head = 0, tail = 0, best = -1, own = p.Troops.IndexOf(t);
        if (p.IndexAt(t.Middle) is not (>= 0 and var start) || p.Cells[start] == Cell.None) return;
        Array.Fill(_from, -1);
        _from[start] = start;
        _queue[tail++] = start;
        double least = double.MaxValue, bearing = flee is { } off ? System.Math.Atan2(t.Middle.Z - off.Z, t.Middle.X - off.X) : 0;
        while (head < tail)
        {
            int cell = _queue[head++], dx = cell % Wide, layer = cell / (Wide * Wide), dz = cell / Wide % Wide;
            if (p.Cells[cell] == Cell.Open && cell != start && Score(cell) is var score && score < least) (best, least) = (cell, score);
            if (dx > 0) Go(cell - 1, cell);
            if (dx < Wide - 1) Go(cell + 1, cell);
            if (dz > 0) Go(cell - Wide, cell);
            if (dz < Wide - 1) Go(cell + Wide, cell);
            if (layer > 0) Go(cell - Wide * Wide, cell);
            if (layer < Layers - 1) Go(cell + Wide * Wide, cell);
        }
        t.Way.Clear();
        for (int cell = best; cell >= 0 && cell != start; cell = _from[cell]) t.Way.Add(cell);
        t.Spot = t.Middle;

        void Go(int to, int from)
        {
            if (_from[to] >= 0 || p.Cells[to] == Cell.None) return;
            _from[to] = from;
            _queue[tail++] = to;
        }

        double Score(int cell)
        {
            var at = p.Center(cell);
            double luck = R(0, 0.9), layer = cell / (Wide * Wide);
            if (flee is { } from) return Beside(from, bearing, 3.4); // geradewegs von ihm fort, so bleiben sie ringsum verteilt
            foreach (var o in p.Troops)
                if (o != t && o.Placed && (o.Spot - at).Length < 1.3) luck += 2; // jeder Trupp hat seine Stelle
            if (ring is not { } near) return luck * 3 + System.Math.Abs((at - t.Middle).Length - 2.5) * 0.5 + layer * 0.9;
            return Beside(eye, own * 2.4, near + own % 4 * 0.6) + System.Math.Abs(at.Y - eye.Y) * 0.4;

            // wie gut diese Zelle in der Richtung und im Abstand von ihm liegt
            double Beside(Vec3d who, double toward, double wide)
            {
                double x = at.X - who.X, z = at.Z - who.Z;
                return luck + System.Math.Abs(System.Math.Sqrt(x * x + z * z) - wide) + System.Math.Abs(System.Math.IEEERemainder(System.Math.Atan2(z, x) - toward, System.Math.Tau)) * 1.1;
            }
        }
    }
}
