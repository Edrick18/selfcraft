using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Auswege aus kleinen Gruben. Wo die Höhen einen Kessel mit Wänden ab zwei Blöcken bilden, oder wo ein Baumstamm auf einem schmalen Sims
/// den Weg verstellt, käme man zu Fuß nicht mehr hinaus; dort wird ein Block angehoben (oder an Wasser das Ufer um einen gesenkt), bis es
/// geht. Aus Startzahl und Lage allein, für jede Chunk-Säule einmal gerechnet.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>So weit um eine Chunk-Säule wird mitgerechnet: Gruben bis zu dieser Weite sehen alle Chunks, die sie berühren, gleich.</summary>
    private const int PitReach = 16;

    /// <summary>So viele Blöcke werden höchstens nacheinander versetzt.</summary>
    private const int MostSteps = 40;

    /// <summary>
    /// Boden und Bäume einer Chunk-Säule, wie die Erzeugung sie setzt, und der Boden vor dem Versetzen (<see cref="Raw"/>, ohne Stufen
    /// dasselbe Feld). <see cref="Trees"/>: je Zeile ein Bit je Säule mit Stamm.
    /// </summary>
    private sealed record LandTile(Ground[] Ground, Ground[] Raw, uint[] Trees);

    private readonly RecentCells<(int, int), LandTile> _land = new();
    private readonly RecentCells<(int, int), uint[]> _trunks = new();

    private LandTile LandAt(int cx, int cz) => _land.TryGet((cx, cz), out var tile) ? tile : _land.Keep((cx, cz), WithWaysOut(cx, cz));

    /// <summary>
    /// Boden einer Säule samt den Stufen in Gruben, wie er in der fertigen Welt steht. <see cref="GroundAt"/> kennt sie nicht: es
    /// beantwortet auch einzelne Fragen weit abseits, ohne das Land ringsum zu rechnen, und liegt an den Stufen daneben, meist um einen Block.
    /// </summary>
    public Ground FinishedGroundAt(int x, int z) => LandAt(x >> 5, z >> 5).Ground[(z & 31) * S + (x & 31)];

    /// <summary>Eine Chunk-Säule mit Stufen in allen Gruben, aus denen man sonst nicht hinauskäme (meist gibt es keine).</summary>
    private LandTile WithWaysOut(int cx, int cz)
    {
        var raw = GroundTile(cx, cz);
        var trees = TrunksAt(cx, cz);
        if (IsGentle(raw)) return new LandTile(raw, raw, trees); // Stämme allein schließen nichts ein, dafür stehen sie zu weit auseinander (TrunkGap)
        var land = new PitWindow(this, cx, cz);
        Ground[]? changed = null;
        uint[]? thinned = null;
        for (int i = 0; i < MostSteps && land.FindTrapped(); i++)
        {
            var steps = land.Steps();
            if (steps.Count == 0) break;
            foreach (var (x, z, by) in steps)
            {
                int lx = x - PitReach, lz = z - PitReach;
                bool own = (uint)lx < S && (uint)lz < S;
                if (by == 0)
                {
                    land.Fell(x, z);
                    if (own) (thinned ??= (uint[])trees.Clone())[lz] &= ~(1u << lx);
                    continue;
                }
                land.Shift(x, z, by);
                if (!own) continue;
                changed ??= (Ground[])raw.Clone();
                ref var g = ref changed[lz * S + lx];
                g = g with { Height = (short)(g.Height + by) };
            }
        }
        return new LandTile(changed ?? raw, raw, thinned ?? trees);
    }

    /// <summary>Nirgends eine Stufe ab zwei Blöcken: dann hält hier auch nichts auf.</summary>
    private static bool IsGentle(Ground[] tile)
    {
        for (int i = 0; i < tile.Length; i++)
        {
            int top = TopOf(tile[i]);
            if ((i & 31) != 31 && System.Math.Abs(top - TopOf(tile[i + 1])) > 1 || i + S < tile.Length && System.Math.Abs(top - TopOf(tile[i + S])) > 1) return false;
        }
        return true;
    }

    /// <summary>Worauf man in dieser Säule steht oder schwimmt.</summary>
    private static int TopOf(in Ground g) => System.Math.Max(g.Height, g.Water);

    /// <summary>
    /// Das Gelände um eine Chunk-Säule und welche Stellen darin gefangen sind: zu Fuß geht es einen Block hinauf, beliebig weit hinunter
    /// und nicht durch Stämme. Was den Rand des Fensters erreicht, gilt als frei.
    /// </summary>
    private sealed class PitWindow
    {
        private const int Side = S + 2 * PitReach;
        private readonly TerrainGenerator _gen;
        private readonly int _x0, _z0;
        private readonly short[] _top = new short[Side * Side];
        private readonly bool[] _wet = new bool[Side * Side], _free = new bool[Side * Side], _covered = new bool[Side * Side];
        private readonly short[] _trunk = new short[Side * Side]; // Säule des Baums, der hier steht, plus eins (dicke Stämme decken vier Säulen)
        private readonly Stack<int> _open = new();

        public PitWindow(TerrainGenerator gen, int cx, int cz)
        {
            _gen = gen;
            _x0 = cx * S - PitReach;
            _z0 = cz * S - PitReach;
            var rooted = new List<(int At, TreePlan Plan)>();
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var tile = gen.GroundTile(cx + dx, cz + dz);
                var trunks = gen.TrunksAt(cx + dx, cz + dz);
                for (int z = System.Math.Max(0, PitReach + dz * S); z < System.Math.Min(Side, PitReach + dz * S + S); z++)
                for (int x = System.Math.Max(0, PitReach + dx * S); x < System.Math.Min(Side, PitReach + dx * S + S); x++)
                {
                    int lx = x - PitReach - dx * S, lz = z - PitReach - dz * S, i = z * Side + x;
                    var g = tile[lz * S + lx];
                    _top[i] = (short)TopOf(g);
                    _wet[i] = g.Flooded;
                    if ((trunks[lz] >> lx & 1) == 0) continue;
                    // dicke Stämme stehen auch auf den Säulen daneben
                    var plan = gen.TreePlanAt(_x0 + x, _z0 + z, g.Height);
                    int w = Trees.TrunkWidth(plan);
                    for (int tz = z; tz < System.Math.Min(Side, z + w); tz++)
                    for (int tx = x; tx < System.Math.Min(Side, x + w); tx++) _trunk[tz * Side + tx] = (short)(i + 1);
                    rooted.Add((i, plan));
                }
            }
            // Wurzeln versperren ihre Säulen wie der Stamm. Wo sich zwei Bäume eine teilen, bekommt sie in jedem Fenster derselbe
            foreach (var (at, plan) in rooted.OrderBy(t => t.At))
            foreach (var (rx, rz) in Trees.RootColumns(plan))
            {
                int x = at % Side + rx, z = at / Side + rz;
                if ((uint)x < Side && (uint)z < Side && _trunk[z * Side + x] == 0) _trunk[z * Side + x] = (short)(at + 1);
            }
            foreach (var (x, z, top) in gen.StandingOn(_x0, _z0, _x0 + Side - 1, _z0 + Side - 1)) // totes Holz und die Füße der Felsbögen
            {
                int i = (z - _z0) * Side + x - _x0;
                _covered[i] = true;
                _top[i] = System.Math.Max(_top[i], (short)top);
            }
            foreach (var form in gen.DetailsIn(_x0, _z0, _x0 + Side - 1, _z0 + Side - 1))
            {
                if (form.Kind != DetailKind.Boulder) continue;
                foreach (var b in form.Blocks)
                {
                    int x = b.X - _x0, z = b.Z - _z0;
                    if ((uint)x >= Side || (uint)z >= Side || !BlockRegistry.IsSolid(b.Id)) continue;
                    int i = z * Side + x;
                    _covered[i] = true;
                    _top[i] = System.Math.Max(_top[i], (short)b.Y);
                }
            }
        }

        /// <summary>Sucht alles, was den Rand erreicht. Bleibt etwas übrig?</summary>
        public bool FindTrapped()
        {
            Array.Clear(_free);
            for (int i = 0; i < Side; i++)
            {
                Free(i);
                Free((Side - 1) * Side + i);
                Free(i * Side);
                Free(i * Side + Side - 1);
            }
            while (_open.TryPop(out int at))
                foreach (int next in (ReadOnlySpan<int>)[-1, 1, -Side, Side])
                    if (Inside(at, next) && _top[at] <= _top[at + next] + 1) Free(at + next);
            for (int i = 0; i < _free.Length; i++)
                if (!_free[i] && _trunk[i] == 0) return true;
            return false;

            void Free(int i)
            {
                if (_free[i] || _trunk[i] != 0) return;
                _free[i] = true;
                _open.Push(i);
            }
        }

        private static bool Inside(int at, int step) => step switch
        {
            -1 => at % Side > 0,
            1 => at % Side < Side - 1,
            < 0 => at >= Side,
            _ => at < Side * (Side - 1),
        };

        public void Shift(int x, int z, int by) => _top[z * Side + x] += (short)by;

        public void Fell(int x, int z)
        {
            int tree = z * Side + x + 1;
            for (int i = 0; i < _trunk.Length; i++)
                if (_trunk[i] == tree) _trunk[i] = 0;
        }

        /// <summary>
        /// Für jede Grube der nächste Schritt: an ihrer niedrigsten Stelle innen ein Block mehr, an Wasser außen einer weniger. Umschließen
        /// Stämme sie ganz, fehlt dort einer davon (Schritt 0).
        /// </summary>
        public List<(int X, int Z, int By)> Steps()
        {
            var steps = new List<(int, int, int)>();
            var seen = new bool[Side * Side];
            for (int start = 0; start < seen.Length; start++)
            {
                if (seen[start] || _free[start] || _trunk[start] != 0) continue;
                (int Rise, double Roll, int At, int By) best = (int.MaxValue, 0, -1, 0);
                (double Roll, int At) tree = (2, -1);
                seen[start] = true;
                _open.Push(start);
                while (_open.TryPop(out int at))
                    foreach (int next in (ReadOnlySpan<int>)[-1, 1, -Side, Side])
                    {
                        if (!Inside(at, next)) continue;
                        int to = at + next;
                        if (_trunk[to] != 0)
                        {
                            int origin = _trunk[to] - 1;
                            double fall = Hashing.Unit(_gen.Seed + 978, _x0 + origin % Side, 0, _z0 + origin / Side);
                            if (fall < tree.Roll) tree = (fall, origin);
                            continue;
                        }
                        if (!_free[to])
                        {
                            if (seen[to]) continue;
                            seen[to] = true;
                            _open.Push(to);
                            continue;
                        }
                        int move = _wet[at] ? to : at;
                        if (_wet[move] || _covered[move]) continue;
                        int rise = _top[to] - _top[at];
                        double roll = Hashing.Unit(_gen.Seed + 977, _x0 + move % Side, next, _z0 + move / Side);
                        if ((rise, roll).CompareTo((best.Rise, best.Roll)) < 0 && _gen.MayShift(_x0 + move % Side, _z0 + move / Side)) best = (rise, roll, move, _wet[at] ? -1 : 1);
                    }
                if (best.At >= 0) steps.Add((best.At % Side, best.At / Side, best.By));
                else if (tree.At >= 0) steps.Add((tree.At % Side, tree.At / Side, 0));
            }
            return steps;
        }
    }

    /// <summary>Darf der Boden dieser Säule um eine Stufe versetzt werden? Nicht am Startpunkt, an Eingängen und unter Bauwerken.</summary>
    private bool MayShift(int x, int z) => !NearStart(x, z, StartClear) && !IsCaveMouth(x, z) && _structures.PlansIn(x - 2, z - 2, x + 2, z + 2).Count == 0;
}
