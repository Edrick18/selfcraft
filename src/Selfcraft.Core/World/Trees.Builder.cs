using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

public static partial class Trees
{
    /// <summary>
    /// Baut einen Baum in einem kleinen Raster um den Stammfuß. Jeder Faden hat eines und benutzt es immer wieder, die Welterzeugung baut Tausende.
    /// </summary>
    private sealed class TreeBuilder
    {
        private const int Side = 2 * MaxReach + 1, Layer = Side * Side;
        private const byte Free = 0, Wood = 1, Leaf = 2, Held = 3; // Laub zählt erst, wenn es am Holz hängt (Held)

        [ThreadStatic] private static TreeBuilder? _mine;

        private readonly byte[] _cells = new byte[Layer * (MaxHeight + MaxBelow + 1)];
        private readonly int[] _ground = new int[Layer]; // Boden je Säule, erst gefragt, wenn etwas darüber wächst
        private readonly bool[] _asked = new bool[Layer];
        private readonly List<int> _wood = [], _leaves = [], _held = [];
        private readonly (int X, int Z)[][] _line = [new (int, int)[MaxHeight], new (int, int)[MaxHeight]]; // Stammlinie je Gipfel
        private readonly int[] _top = new int[2];

        private Traits _t;
        private TreeGenome _g = null!;
        private Func<int, int, int, double> _coin = null!;
        private Func<int, int, int>? _groundAt;
        private TreeSite? _site; // nur bei gepflanzten Bäumen: was dort schon steht
        private bool _stuck; // der Stamm stößt an, hier wächst dieser Baum nicht
        private int _w, _highest, _thick, _tips;
        private double _middle;

        public static List<(int Dx, int Dy, int Dz, ushort Id)> Build(TreeKind kind, in Traits traits, Func<int, int, int, double> coin, Func<int, int, int>? ground,
            TreeSite? site = null)
        {
            var b = _mine ??= new TreeBuilder();
            (b._t, b._g, b._coin, b._groundAt, b._site) = (traits, traits.Genome, coin, ground, site);
            b.Clear();
            b.Grow();
            var tree = b._stuck ? [] : b.Collect(kind);
            (b._coin, b._groundAt, b._site) = (null!, null, null);
            return tree;
        }

        private void Clear()
        {
            Array.Clear(_cells);
            Array.Clear(_asked);
            _wood.Clear();
            _leaves.Clear();
            _held.Clear();
            _stuck = false;
            _w = _t.Width;
            _middle = (_w - 1) / 2.0;
            _highest = _t.Trunk - 1 + MaxAboveTop;
        }

        private void Grow()
        {
            Trunk();
            if (_stuck) return;
            Roots();
            switch (_g.Crown)
            {
                case CrownKind.Boughs: Boughs(); break;
                case CrownKind.Tiers: Tiers(); break;
                case CrownKind.Column: Column(); break;
                default: Cane(); break;
            }
            if (_g.Hanging > 0) Hang();
        }

        // ---------------- Raster ----------------

        private static int Cell(int x, int y, int z) => ((y + MaxBelow) * Side + z + MaxReach) * Side + x + MaxReach;

        private static bool Inside(int x, int z) => System.Math.Abs(x) <= MaxReach && System.Math.Abs(z) <= MaxReach;

        /// <summary>Um wie viel der Boden dieser Säule höher liegt als am Stammfuß.</summary>
        private int Ground(int x, int z)
        {
            if (_groundAt is null) return 0;
            if (!Inside(x, z)) return _groundAt(x, z);
            int i = (z + MaxReach) * Side + x + MaxReach;
            if (_asked[i]) return _ground[i];
            _asked[i] = true;
            return _ground[i] = _groundAt(x, z);
        }

        /// <summary>Ist hier Platz für einen Ast: nicht im Hang, und darunter kann man noch gehen?</summary>
        private bool Clears(int x, int y, int z) => y >= Headroom && (_groundAt is null
            || y >= Headroom + System.Math.Max(Ground(x, z), System.Math.Max(System.Math.Max(Ground(x + 1, z), Ground(x - 1, z)), System.Math.Max(Ground(x, z + 1), Ground(x, z - 1)))));

        /// <summary>Darf der Stamm hier durch (auch durch das Laub eines Nachbarn)?</summary>
        private bool TrunkFits(int x, int y, int z) => _site is null || _site.Room(x, y, z) != TreeRoom.None;

        /// <summary>Darf hier ein Ast, eine Wurzel oder ein Blatt hin?</summary>
        private bool IsOpen(int x, int y, int z) => _site is null || _site.Room(x, y, z) == TreeRoom.Any;

        private bool LimbFits(int x, int y, int z) => _site is null || _cells[Cell(x, y, z)] == Wood || IsOpen(x, y, z);

        private void SetWood(int x, int y, int z)
        {
            int i = Cell(x, y, z);
            if (_cells[i] == Wood) return;
            _cells[i] = Wood;
            _wood.Add(i);
        }

        private void SetLeaf(int x, int y, int z)
        {
            int i = Cell(x, y, z);
            if (_cells[i] != Free) return;
            _cells[i] = Leaf;
            _leaves.Add(i);
        }

        private bool LeafFits(int x, int y, int z) => Inside(x, z) && y >= 1 && y <= _highest && y >= Ground(x, z) && IsOpen(x, y, z);

        /// <summary>Ein Blatt mit dieser Wahrscheinlichkeit.</summary>
        private void MaybeLeaf(int x, int y, int z, double chance)
        {
            if (chance > 0 && LeafFits(x, y, z) && _cells[Cell(x, y, z)] == Free && 1 - _coin(x, y, z) < chance) SetLeaf(x, y, z);
        }

        // ---------------- Stamm ----------------

        private void Trunk()
        {
            int trunk = _t.Trunk, straight = _t.Straight;
            _thick = _w == 1 ? 0 : System.Math.Max(straight, (int)System.Math.Round(trunk * _g.Taper));
            for (int y = 0; y < _thick; y++)
            for (int z = 0; z < _w; z++)
            for (int x = 0; x < _w; x++) GrowTrunk(x, y, z);

            int fork = _g.Fork > 0 && trunk >= straight + 4 ? System.Math.Max(straight, (int)System.Math.Round(trunk * _g.Fork)) : 0;
            _tips = fork > 0 && !_t.Mean ? 2 : 1;
            int lean = _t.Lean;
            double to = _t.Roll(Gene.LeanTo) * System.Math.Tau;
            for (int tip = 0; tip < _tips; tip++)
            {
                // der zweite Gipfel wächst zur anderen Seite und bleibt etwas niedriger
                double angle = to + tip * (System.Math.PI + (_t.Roll(Gene.LeanTo, 1) - 0.5) * 1.4);
                _top[tip] = trunk - 1 - tip * (1 + (int)(_t.Roll(Gene.LeanAt, 1) * trunk * 0.16));
                // Nadelbäume knicken erst im Laub, darunter steht ihr Stamm wie eine Säule
                int from = _g.Crown == CrownKind.Tiers ? (int)System.Math.Round(_g.From * trunk) + 1 : fork;
                Lead(_line[tip], angle, lean, System.Math.Max(from, straight), _top[tip]);
                for (int y = 0; y <= _top[tip]; y++)
                {
                    GrowTrunk(_line[tip][y].X, y, _line[tip][y].Z);
                    if (y > 0) GrowTrunk(_line[tip][y - 1].X, y, _line[tip][y - 1].Z); // am Knick überlappen die Stücke, sonst sähe er gebrochen aus
                }
                _stuck |= !TrunkFits(_line[tip][_top[tip]].X, _top[tip] + 1, _line[tip][_top[tip]].Z); // obenauf gehört noch Laub
            }
        }

        private void GrowTrunk(int x, int y, int z)
        {
            if (TrunkFits(x, y, z)) SetWood(x, y, z);
            else _stuck = true;
        }

        /// <summary>
        /// Die Stammlinie eines Gipfels: senkrecht bis <paramref name="from"/>, danach in <paramref name="steps"/> Schritten zur Seite. Ein Schritt
        /// geht immer über eine Seite; am Hang hört das Neigen auf.
        /// </summary>
        private void Lead((int X, int Z)[] line, double angle, int steps, int from, int top)
        {
            double ux = System.Math.Cos(angle), uz = System.Math.Sin(angle);
            int x = _w == 2 && !_t.Mean && ux > 0 ? 1 : 0, z = _w == 2 && !_t.Mean && uz > 0 ? 1 : 0;
            double gap = System.Math.Max(1, (top - from) / (steps + 0.5));
            double offX = 0, offZ = 0;
            for (int y = 0, done = 0; y <= top; y++)
            {
                if (y >= from && y < top && done < steps && y >= from + (done + (_tips > 1 ? 0 : _t.Roll(Gene.LeanAt) * 0.5)) * gap)
                {
                    done++;
                    offX += ux;
                    offZ += uz;
                    int nx = x, nz = z;
                    if (System.Math.Abs(offX) >= System.Math.Abs(offZ)) { nx += System.Math.Sign(offX); offX -= System.Math.Sign(offX); }
                    else { nz += System.Math.Sign(offZ); offZ -= System.Math.Sign(offZ); }
                    if (Clears(nx, y, nz) && TrunkFits(nx, y, nz)) (x, z) = (nx, nz);
                }
                line[y] = (x, z);
            }
        }

        /// <summary>
        /// Wurzeln auf dem Boden, am Stamm am höchsten. Nie drei Blöcke übereinander: Das ist das Zeichen eines Stamms (<see cref="IsFoot"/>).
        /// Am Hang laufen sie eine Stufe mit, an einer höheren enden sie. Ein dicker Stamm reicht auf jeder Säule bis zum Boden.
        /// </summary>
        private void Roots()
        {
            if (_w > 1)
                for (int z = 0; z < _w; z++)
                for (int x = 0; x < _w; x++)
                    for (int y = System.Math.Max(-MaxBelow, Ground(x, z)); y < 0 && Ground(x, z) >= -MaxBelow; y++) SetWood(x, y, z);
            int i = 0;
            foreach (var arm in _t.RootArms())
            {
                int height = _t.Genome.RootLength.Max > 2 && _t.Roll(Gene.RootTo, 100 + i++) < 0.75 ? 2 : 1, under = 0;
                foreach (var (x, z) in arm)
                {
                    int g = Ground(x, z);
                    if (System.Math.Abs(g - under) > 1 || g < -MaxBelow) break;
                    if (_site is not null && !(_site.Rootable(x, z) && LimbFits(x, g, z) && LimbFits(x, g + height - 1, z))) break;
                    for (int y = g; y < g + height; y++) SetWood(x, y, z);
                    (under, height) = (g, 1);
                }
            }
        }

        // ---------------- Äste mit Laubwolken ----------------

        private void Boughs()
        {
            int count = _t.Boughs, top = _top[0];
            double turn = _t.Roll(Gene.Turn) * System.Math.Tau;
            double low = System.Math.Max(Headroom, System.Math.Max(_g.From * (top + 1), 0));
            for (int i = 0; i < count; i++)
            {
                var (height, length, ball) = _t.Bough(i, count);
                int tip = i % _tips;
                // goldener Winkel: Jeder Ast wächst in die größte Lücke, die die unter ihm lassen; an zwei Gipfeln jeder zu seiner Seite
                double angle = turn + i * 2.39996 + (_t.Roll(Gene.BoughTurn, i) - 0.5) * 0.7;
                if (_tips == 2) angle = _t.Roll(Gene.LeanTo) * System.Math.Tau + tip * System.Math.PI + (_t.Roll(Gene.BoughTurn, i) - 0.5) * 3.6;
                double ux = System.Math.Cos(angle), uz = System.Math.Sin(angle);
                double rise = _g.Rise * length * (0.6 + 0.8 * _t.Roll(Gene.BoughRise, i));
                int from = (int)System.Math.Round(low + (System.Math.Max(low, _top[tip] - 1) - low) * height);
                // Schirme sind nicht ganz eben: Manche Äste enden eine Stufe tiefer
                int level = _top[tip] - (_g.Level && !_t.Mean && _t.Roll(Gene.BoughAt, i) < 0.4 ? 1 : 0);
                if (_g.Level) from = System.Math.Max(Headroom, level - System.Math.Max(1, (int)System.Math.Round(rise)));
                from = System.Math.Min(from, _top[tip]);

                var (x, z) = Root(tip, from, ux, uz);
                // die Laubwolke soll rund enden, nicht am Rand des Rasters abgeschnitten
                double most = MaxReach + 0.4 - ball * 1.08;
                if (ux != 0) length = System.Math.Min(length, (most - System.Math.Sign(ux) * x) / System.Math.Abs(ux));
                if (uz != 0) length = System.Math.Min(length, (most - System.Math.Sign(uz) * z) / System.Math.Abs(uz));
                length = System.Math.Max(1, length);
                int up = _g.Level ? level - from : (int)System.Math.Round(rise);
                var end = Line(x, from, z, (int)System.Math.Round(ux * length), up, (int)System.Math.Round(uz * length));
                Cloud(end.X, end.Y, end.Z, ball, i);

                // Lange Äste gabeln sich: ein Zweig mit eigener kleiner Wolke, abwechselnd nach links und rechts
                if (length < 3.6 || end.Steps < 3) continue;
                double side = angle + ((i & 1) == 0 ? 1 : -1) * (0.7 + 0.6 * _t.Roll(Gene.TwigTurn, i));
                double reach = 1.6 + 1.4 * _t.Roll(Gene.Twig, i), small = ball * 0.74;
                int bx = x + (int)System.Math.Round(ux * length * 0.5), bz = z + (int)System.Math.Round(uz * length * 0.5);
                int tx = bx + (int)System.Math.Round(System.Math.Cos(side) * reach), tz = bz + (int)System.Math.Round(System.Math.Sin(side) * reach);
                if (System.Math.Max(System.Math.Abs(tx), System.Math.Abs(tz)) + small > MaxReach + 0.4) continue;
                if (WoodNear(bx, from + up / 2, bz) is not { } fork) continue;
                var twig = Line(fork.X, fork.Y, fork.Z, tx - fork.X, _g.Level ? level - fork.Y : 1, tz - fork.Z);
                Cloud(twig.X, twig.Y, twig.Z, small, 40 + i);
            }
            for (int tip = 0; tip < _tips; tip++)
            {
                var (x, z) = _line[tip][_top[tip]];
                Cloud(x, _top[tip], z, _t.Cap * (tip == 0 ? 1 : 0.9), 80 + tip);
            }
            // Wenige Äste: eine zweite kleine Wolke am Stamm, sonst säße nur eine Kugel auf einem Stiel
            if (count > 2 || _g.Level) return;
            for (int k = 0; k < 2; k++)
            {
                int y = (int)System.Math.Round(top - (k + 1) * _t.Cap * 0.9);
                if (y < Headroom || y < _g.From * top) break;
                var (x, z) = _line[0][y];
                double angle = turn + 2 + k * 2.4;
                Cloud(x + (int)System.Math.Round(System.Math.Cos(angle)), y - 1, z + (int)System.Math.Round(System.Math.Sin(angle)), _t.Cap * 0.72, 90 + k);
            }
        }

        /// <summary>Die Stelle am Stamm, aus der in dieser Höhe ein Ast in diese Richtung wächst.</summary>
        private (int X, int Z) Root(int tip, int y, double ux, double uz) => y < _thick ? (ux > 0 ? 1 : 0, uz > 0 ? 1 : 0) : _line[tip][y];

        /// <summary>Ein Ast als Linie aus Holz. Vor Fels und Boden hört er auf; zurück kommt sein Ende.</summary>
        private (int X, int Y, int Z, int Steps) Line(int x, int y, int z, int dx, int dy, int dz)
        {
            int steps = System.Math.Max(System.Math.Abs(dx), System.Math.Max(System.Math.Abs(dy), System.Math.Abs(dz)));
            var end = (X: x, Y: y, Z: z, Steps: 0);
            for (int s = 1; s <= steps; s++)
            {
                double part = (double)s / steps;
                // erst hinaus, dann hinauf: so biegen sich Äste
                int nx = x + (int)System.Math.Round(dx * part), nz = z + (int)System.Math.Round(dz * part), ny = y + (int)System.Math.Round(dy * (dy > 0 ? part * (0.6 + 0.4 * part) : part));
                if (!Inside(nx, nz) || ny > _highest || !Clears(nx, ny, nz) || !LimbFits(nx, ny, nz) || ny > end.Y && !LimbFits(end.X, ny, end.Z)) break;
                if (ny > end.Y) SetWood(end.X, ny, end.Z); // an jeder Stufe überlappen die Stücke wie am Stamm, sonst sähe der Ast zerhackt aus
                SetWood(nx, ny, nz);
                end = (nx, ny, nz, s);
            }
            return end;
        }

        /// <summary>Holz an oder gleich neben dieser Stelle.</summary>
        private (int X, int Y, int Z)? WoodNear(int x, int y, int z)
        {
            foreach (int dy in (ReadOnlySpan<int>)[0, 1, -1, 2, -2])
            foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)])
                if (Inside(x + dx, z + dz) && y + dy >= Headroom && y + dy <= _highest && _cells[Cell(x + dx, y + dy, z + dz)] == Wood) return (x + dx, y + dy, z + dz);
            return null;
        }

        /// <summary>
        /// Eine Laubwolke auf dieser Holzspitze: eine Kugel, oben gewölbt, unten flacher, und zwei kleinere daneben, damit der Umriss nicht rund ist.
        /// </summary>
        private void Cloud(int tx, int ty, int tz, double radius, int index)
        {
            double tall = _g.Tall;
            bool flat = _g.Flat; // zwei gleiche Lagen über den Ästen
            double cx = tx, cy = ty + (flat ? 1.5 : 0.45), cz = tz;
            Span<(double X, double Y, double Z, double R)> balls = stackalloc (double, double, double, double)[3];
            balls[0] = (cx, cy, cz, radius * 0.95);
            int count = 1;
            if (radius >= 1.4)
                for (int k = 0; k < 2; k++)
                {
                    double angle = _t.Roll(Gene.LumpTurn, index, k) * System.Math.Tau, off = radius * (0.45 + 0.25 * _t.Roll(Gene.Lump, index, k));
                    balls[count++] = (cx + System.Math.Cos(angle) * off, flat ? cy : cy + (k == 0 ? 0.35 : -0.2) * radius * tall, cz + System.Math.Sin(angle) * off, radius * 0.64);
                }
            int reach = (int)System.Math.Ceiling(radius * 1.3 + 0.5), height = (int)System.Math.Ceiling(radius * System.Math.Max(tall, 0.5) * 1.3 + 0.5);
            for (int y = ty - height; y <= ty + height + 1; y++)
            for (int z = tz - reach; z <= tz + reach; z++)
            for (int x = tx - reach; x <= tx + reach; x++)
            {
                double inside = 0; // zum Rand hin immer lückenhafter
                foreach (var (bx, by, bz, r) in balls[..count])
                {
                    double dx = x - bx, dy = y - by, dz = z - bz;
                    if (flat) dy = System.Math.Max(0, System.Math.Abs(dy) - 0.5); // beide Lagen so weit wie die Kugel in der Mitte
                    dy /= dy < 0 ? tall * 0.72 : tall;
                    double d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 < (r + 0.7) * (r + 0.7)) inside = System.Math.Max(inside, (r + 0.7 - System.Math.Sqrt(d2)) / 1.2);
                }
                if (inside > 0) MaybeLeaf(x, y, z, System.Math.Min(1, inside) * (1 - _g.Gaps));
            }
        }

        // ---------------- Etagen ----------------

        private void Tiers()
        {
            int top = _top[0], low = System.Math.Max(2, (int)System.Math.Round(_g.From * (top + 1)));
            double most = _t.Ball;
            var (tx, tz) = _line[0][top];
            for (int up = 1; up <= 2; up++) MaybeLeaf(tx, top + up, tz, 1);
            Tier(top, 1, 0, -1);
            double y = top - 1.6 - _t.Roll(Gene.Tier);
            for (int i = 0; y >= low - 0.5; i++)
            {
                double down = (top + 2 - y) / (top + 2 - low);
                double radius = System.Math.Max(1.35, most * System.Math.Pow(down, _g.Slope) * (0.84 + 0.32 * _t.Roll(Gene.Tier, i + 1)));
                double step = radius > 2.4 ? 2.6 + _t.Roll(Gene.Tier, i + 1, 1) : 2;
                bool last = y - step < low - 0.5;
                if (last) radius = System.Math.Max(radius, most * 0.96);
                // hier und da ist eine Etage kümmerlich, das bricht den Kegel
                else if (down > 0.2 && _t.Roll(Gene.Tier, i + 1, 2) < 0.1 + _g.Gaps * 0.5) radius *= 0.6;
                Tier((int)System.Math.Round(y), radius, i + 1, i);
                y -= step;
            }
        }

        /// <summary>
        /// Eine Etage: ein Stern aus Zweigen mit Nadeln, darüber eine schmalere Lage, außen hängen die Zweigenden einen Block tiefer. Ab drei Blöcken
        /// Halbmesser tragen Äste aus Holz.
        /// </summary>
        private void Tier(int y, double radius, int index, int arms)
        {
            var (sx, sz) = _line[0][System.Math.Min(y, _top[0])];
            double cx = y < _thick ? _middle : sx, cz = y < _thick ? _middle : sz;
            if (y < _thick) radius += 0.4; // vom Rand des dicken Stamms aus
            int count = radius < 2 ? 4 : 5 + (int)(_t.Roll(Gene.TierArms, index) * 3);
            double turn = _t.Roll(Gene.TierTurn, index) * System.Math.Tau, star = radius < 1.6 ? 0 : 0.17;
            if (arms >= 0 && radius >= 3)
                for (int k = 0; k < count; k++)
                {
                    double angle = turn + k * System.Math.Tau / count, length = radius - 2.2; // unter der oberen Lage bleiben
                    var (x, z) = Root(0, y, System.Math.Cos(angle), System.Math.Sin(angle));
                    Line(x, y, z, (int)System.Math.Round(cx + System.Math.Cos(angle) * length) - x, 0, (int)System.Math.Round(cz + System.Math.Sin(angle) * length) - z);
                }
            int reach = (int)System.Math.Ceiling(radius + 1);
            for (int z = -reach; z <= reach + _w - 1; z++)
            for (int x = -reach; x <= reach + _w - 1; x++)
            {
                double dx = (int)cx + x - cx, dz = (int)cz + z - cz, d = System.Math.Sqrt(dx * dx + dz * dz);
                if (d > radius + 0.8) continue;
                double edge = star == 0 ? radius : radius * (1 - star + star * System.Math.Cos(count * (System.Math.Atan2(dz, dx) - turn)));
                double gaps = 1 - _g.Gaps * System.Math.Min(1.2, 0.3 + d / radius);
                int px = (int)cx + x, pz = (int)cz + z;
                bool droops = radius >= 2.6 && d > edge - 1.2;
                MaybeLeaf(px, droops ? y - 1 : y, pz, System.Math.Min(1, edge - d + 0.8) * gaps);
                // oben, wo die Etagen klein sind, deckt auch die zweite Lage den Stamm
                MaybeLeaf(px, y + 1, pz, System.Math.Min(1, edge - d - (radius < 2.4 ? -0.3 : 0.3)) * gaps);
            }
        }

        // ---------------- Säule und Rohr ----------------

        private void Column()
        {
            for (int tip = 0; tip < _tips; tip++)
            {
                int top = _top[tip], low = System.Math.Max(1, (int)System.Math.Round(_g.From * (_t.Trunk)));
                if (tip == 1) low = System.Math.Max(low, (int)(_t.Trunk * _g.Fork) - 1);
                double most = _t.Ball * (tip == 0 ? 1 : 0.85), sway = _t.Roll(Gene.Sway, tip) * System.Math.Tau;
                int over = System.Math.Max(1, (int)System.Math.Round(_t.Cap));
                // Äste im Laub: Bei dicken Säulen hängt sonst das äußere Laub zu weit vom Stamm
                if (most > 2.1)
                    for (int i = 0, y = System.Math.Max(Headroom, low + 1); y < top; i++, y += 2)
                    {
                        double angle = sway + i * 2.39996, length = most * Bulge(y, low, top + over) - 0.7;
                        double ux = System.Math.Cos(angle), uz = System.Math.Sin(angle);
                        var (x, z) = Root(tip, y, ux, uz);
                        if (length >= 1) Line(x, y, z, (int)System.Math.Round(ux * length), 1, (int)System.Math.Round(uz * length));
                    }
                for (int y = low; y <= top + over; y++)
                {
                    var (sx, sz) = _line[tip][System.Math.Min(y, top)];
                    double cx = y < _thick ? _middle : sx, cz = y < _thick ? _middle : sz;
                    double radius = y == top + over ? 0.4 : most * Bulge(y, low, top + over) * (0.88 + 0.24 * _t.Roll(Gene.Layer, y, tip)) + (y < _thick ? 0.4 : 0);
                    double lean = most > 1.5 ? 0.16 * radius : 0; // die dicke Säule beult sich mal hierhin, mal dorthin
                    double ox = cx + lean * System.Math.Cos(sway + y * 0.8), oz = cz + lean * System.Math.Sin(sway + y * 0.8);
                    int reach = (int)System.Math.Ceiling(radius + 1);
                    for (int z = sz - reach; z <= sz + reach + _w - 1; z++)
                    for (int x = sx - reach; x <= sx + reach + _w - 1; x++)
                    {
                        double dx = x - ox, dz = z - oz;
                        MaybeLeaf(x, y, z, System.Math.Min(1, radius + 0.5 - System.Math.Sqrt(dx * dx + dz * dz)) * (1 - _g.Gaps));
                    }
                }
            }
        }

        /// <summary>Umriss einer Säule: unten schmaler, im unteren Drittel am dicksten, oben spitz.</summary>
        private static double Bulge(int y, int low, int high)
        {
            double u = (double)(y - low) / System.Math.Max(1, high - low);
            return u < 0.3 ? 0.72 + 0.28 * u / 0.3 : System.Math.Pow(1 - (u - 0.3) / 0.7, 0.55);
        }

        private void Cane()
        {
            int top = _top[0], low = (int)System.Math.Round(_g.From * (top + 1));
            for (int y = low; y <= top + 1; y++)
            {
                var (cx, cz) = _line[0][System.Math.Min(y, top)];
                if (y > top) { MaybeLeaf(cx, y, cz, 1); continue; }
                if (y < top - 1 && _t.Roll(Gene.Layer, y) < 0.25) continue; // zwischen den Knoten bleibt das Rohr kahl
                double radius = _t.Ball * (y == top ? 0.9 : 1);
                for (int z = -2; z <= 2; z++)
                for (int x = -2; x <= 2; x++)
                    MaybeLeaf(cx + x, y, cz + z, System.Math.Min(1, radius + 0.5 - System.Math.Sqrt(x * x + z * z)) * (1 - _g.Gaps));
            }
        }

        /// <summary>Unter manchen Blättern am unteren Rand hängen noch ein oder zwei.</summary>
        private void Hang()
        {
            for (int i = 0, n = _leaves.Count; i < n; i++)
            {
                var (x, y, z) = At(_leaves[i]);
                if (_t.Roll(Gene.Hang, _leaves[i]) >= _g.Hanging) continue;
                int length = 1 + (int)(_t.Roll(Gene.Hang, _leaves[i], 1) * 2);
                for (int k = 1; k <= length && LeafFits(x, y - k, z) && y - k >= 2 && _cells[Cell(x, y - k, z)] == Free; k++) SetLeaf(x, y - k, z);
            }
        }

        // ---------------- Ernte ----------------

        private static (int X, int Y, int Z) At(int cell) => (cell % Side - MaxReach, cell / Layer - MaxBelow, cell / Side % Side - MaxReach);

        /// <summary>Behält das Laub, das nah genug am Holz hängt, und gibt alles als Liste zurück: erst das Laub, dann das Holz.</summary>
        private List<(int Dx, int Dy, int Dz, ushort Id)> Collect(TreeKind kind)
        {
            Hold(_wood, 0, _wood.Count);
            for (int step = 1, from = 0; step < LeafHold && from < _held.Count; step++)
            {
                int to = _held.Count;
                Hold(_held, from, to);
                from = to;
            }
            Close();
            var def = Def(kind);
            var tree = new List<(int, int, int, ushort)>(_held.Count + _wood.Count);
            foreach (int i in _held)
            {
                var (x, y, z) = At(i);
                tree.Add((x, y, z, kind == TreeKind.Oak && Twiggy(x, y, z, i) ? BlockIds.BranchyLeaves : def.Leaves));
            }
            foreach (int i in _wood)
            {
                var (x, y, z) = At(i);
                tree.Add((x, y, z, def.Log));
            }
            return tree;
        }

        /// <summary>
        /// Schließt den oberen Teil der Krone um den Stamm: Jedes Stück Holz, das senkrecht weitergeht, bekommt dort an allen vier Seiten und
        /// obenauf Laub. Ist fast die ganze Krone geschlossen, schauen auch die Äste nicht heraus.
        /// </summary>
        private void Close()
        {
            if (_g.Closed <= 0 || _held.Count == 0) return;
            int low = int.MaxValue, high = 0;
            foreach (int i in _held)
            {
                int y = i / Layer - MaxBelow;
                (low, high) = (System.Math.Min(low, y), System.Math.Max(high, y));
            }
            double from = high + 1 - _g.Closed * (high + 1 - low);
            foreach (int i in _wood)
            {
                var (x, y, z) = At(i);
                if (y < from || _g.Closed < 0.5 && _cells[i + Layer] != Wood && _cells[i - Layer] != Wood) continue;
                foreach (var (dx, dy, dz) in (ReadOnlySpan<(int, int, int)>)[(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0)])
                {
                    if (!LeafFits(x + dx, y + dy, z + dz)) continue;
                    int n = Cell(x + dx, y + dy, z + dz);
                    if (_cells[n] is Wood or Held) continue;
                    _cells[n] = Held;
                    _held.Add(n);
                }
            }
        }

        /// <summary>Eiche: Laub an einer Seite des Holzes und darüber ist verzweigt (gibt Stöcke).</summary>
        private bool Twiggy(int x, int y, int z, int cell) =>
            x < MaxReach && _cells[cell + 1] == Wood || x > -MaxReach && _cells[cell - 1] == Wood || z < MaxReach && _cells[cell + Side] == Wood
            || z > -MaxReach && _cells[cell - Side] == Wood || y > -MaxBelow && _cells[cell - Layer] == Wood;

        /// <summary>Das Laub neben diesen Zellen hängt fest.</summary>
        private void Hold(List<int> cells, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                var (x, y, z) = At(cells[i]);
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (y + dy < 0 || y + dy > _highest) continue;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!Inside(x + dx, z + dz)) continue;
                        int n = Cell(x + dx, y + dy, z + dz);
                        if (_cells[n] != Leaf) continue;
                        _cells[n] = Held;
                        _held.Add(n);
                    }
                }
            }
        }
    }
}
