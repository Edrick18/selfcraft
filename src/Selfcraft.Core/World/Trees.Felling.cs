using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Bäume fällen (Vorgabe des Nutzers vom 22.12.2026): Ab dem Block, an dem man den Stamm abbaut, fällt der Baum ganz, mit allen Ästen und
/// allem Laub. Nachbarbäume behalten ihr Holz und ihre Krone, auch wenn sich die Kronen berühren.
/// </summary>
public static partial class Trees
{
    /// <summary>Höchstens so viele Stämme werden durchsucht (Schutz gegen einen Wald am Stück); so groß ist auch kein Baum.</summary>
    public const int MaxBlocks = 4000;

    /// <summary>Weiter weg vom Schnitt liegt kein Fuß eines Baums, dessen Äste diesen berühren: halbe Krone, Ast des Nachbarn, Rand.</summary>
    private const int LogReach = 3 * MaxReach + 1;

    /// <summary>
    /// So viele Stämme steht jeder Baum mindestens senkrecht auf seinem Fuß. Wurzeln sind nie so hoch (<see cref="TreeBuilder"/>), ein Ast auf
    /// einem Hang liegt flach: Daran erkennt man einen Fuß.
    /// </summary>
    internal const int FootHeight = 3;

    /// <summary>
    /// Was fällt, wenn der Stamm <paramref name="start"/> abgebaut wird: erst die Stämme, dann das Laub vom Holz nach außen.
    /// <list type="bullet">
    /// <item>Stamm getroffen: alles Holz des Baums ab dieser Höhe, und was darunter nur daran hing. Der Stumpf mit seinen Wurzeln bleibt.</item>
    /// <item>Ast, Gipfel oder Wurzel getroffen: nur dieses Stück, soweit es danach nicht mehr am Baum hängt.</item>
    /// <item>Baum ohne Fuß (schon einmal angeschlagen, hängt in der Luft): alles.</item>
    /// </list>
    /// Laub gehört zum nächsten Holz seiner Art. Leer, wenn der Start kein gewachsener Stamm ist.
    /// </summary>
    public static List<BlockPos> Find(IBlockAccess world, BlockPos start)
    {
        ushort log = G(world, start);
        return IsLog(log) ? FellingArea.Find(world, start, log) : [];
    }

    /// <summary>Steht hier ein Baum auf dem Boden? Ein Stamm auf festem Grund, der nach oben weitergeht (Wurzel und Ast auf dem Hang tun das nicht).</summary>
    private static bool IsFoot(IBlockAccess world, BlockPos p, ushort log)
    {
        for (int up = 1; up < FootHeight; up++)
            if (G(world, p.Offset(0, up, 0)) != log) return false;
        return OnGround(world, p);
    }

    private static bool OnGround(IBlockAccess world, BlockPos p)
    {
        ushort below = G(world, p.Offset(0, -1, 0));
        return BlockRegistry.IsSolid(below) && !IsLeaves(below) && !IsAnyLog(below);
    }

    /// <summary>
    /// Stehen diese beiden Füße unter demselben dicken Stamm? Er füllt 2 × 2 Säulen; am Hang reichen sie verschieden tief. Zwei dünne Stämme
    /// dicht nebeneinander bleiben zwei Bäume.
    /// </summary>
    private static bool SameTrunk(IBlockAccess world, BlockPos a, BlockPos b, ushort log)
    {
        if (System.Math.Abs(a.X - b.X) > 1 || System.Math.Abs(a.Z - b.Z) > 1 || System.Math.Abs(a.Y - b.Y) > MaxBelow + 1) return false;
        int y0 = System.Math.Max(a.Y, b.Y), x1 = System.Math.Min(a.X, b.X), z1 = System.Math.Min(a.Z, b.Z);
        for (int z0 = System.Math.Max(a.Z, b.Z) - 1; z0 <= z1; z0++)
        for (int x0 = System.Math.Max(a.X, b.X) - 1; x0 <= x1; x0++)
        for (int y = y0; y <= y0 + MaxBelow; y++)
            if (G(world, new BlockPos(x0, y, z0)) == log && G(world, new BlockPos(x0 + 1, y, z0)) == log && G(world, new BlockPos(x0, y, z0 + 1)) == log
                && G(world, new BlockPos(x0 + 1, y, z0 + 1)) == log) return true;
        return false;
    }

    /// <summary>
    /// Füße gewachsener Bäume höchstens <paramref name="reach"/> Blöcke neben <paramref name="from"/>, die nächsten zuerst, je Baum einer (bei
    /// dicken Stämmen der tiefste). Der eigene Stamm (und sein Stumpf) zählt nicht mit, gesetzte Stämme nie.
    /// </summary>
    public static List<BlockPos> FeetNear(IBlockAccess world, BlockPos from, int reach)
    {
        var feet = new List<(int Distance, BlockPos Pos)>();
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) <= 1) continue;
            for (int dy = -reach; dy <= reach; dy++)
            {
                var p = from.Offset(dx, dy, dz);
                if (IsLog(G(world, p)) && IsFoot(world, p, G(world, p))) feet.Add((dx * dx + dz * dz, p));
            }
        }
        var trees = new List<BlockPos>();
        foreach (var (_, p) in feet.OrderBy(f => f.Distance))
        {
            int same = trees.FindIndex(t => G(world, t) == G(world, p) && SameTrunk(world, t, p, G(world, p)));
            if (same < 0) trees.Add(p);
            else if (p.Y < trees[same].Y) trees[same] = p;
        }
        return trees;
    }

    /// <summary>Gehört dieses Laub zu dieser Holzart? Ahorn und Crimson-King-Ahorn teilen sich das Holz, verzweigtes Laub hat nur die Eiche.</summary>
    private static bool IsLeafOf(ushort id, ushort log)
    {
        if (!IsLeaves(id)) return false;
        if (id == BlockIds.BranchyLeaves) return log == BlockIds.Log;
        foreach (var d in All)
            if (d.Leaves == id && d.Log == log) return true;
        return false;
    }

    /// <summary>
    /// Die Umgebung eines Schnitts als Raster, in dem gesucht wird. Jeder Faden hat eines (Server und Client suchen beide) und benutzt es
    /// immer wieder; gelesen wird aus der Welt nur, wohin die Suche kommt.
    /// </summary>
    private sealed class FellingArea
    {
        /// <summary>So weit vom fallenden Holz hängt sein Laub höchstens, und so weit das Holz, dem dieses Laub sonst gehören könnte.</summary>
        private const int LeafMargin = LeafHold + 1, WoodMargin = LeafMargin + LeafHold;

        // eine Zelle Rand ringsum, dort endet jede Suche
        private const int Reach = 2 * MaxReach + 1 + WoodMargin + 1, Side = 2 * Reach + 1, Layer = Side * Side;
        private static readonly int Up = MaxHeight + WoodMargin + 1;

        private const byte Unknown = 0, Other = 1, Log = 2, Leaf = 3; // was in einer Zelle steht
        private const byte Mine = 1, Rest = 2, Foreign = 3;           // wem es gehört

        [ThreadStatic] private static FellingArea? _mine;

        private static readonly int[] Around = Enumerable.Range(0, 27).Where(i => i != 13).Select(i => (i / 9 - 1) * Layer + (i / 3 % 3 - 1) * Side + i % 3 - 1).ToArray();

        private readonly byte[] _kind = new byte[Layer * (2 * Up + 1)], _label = new byte[Layer * (2 * Up + 1)];
        private readonly short[] _tree = new short[Layer * (2 * Up + 1)]; // Nummer des Baums, zu dem ein Holz gehört
        private IBlockAccess _world = null!;
        private BlockPos _start;
        private ushort _log;

        public static List<BlockPos> Find(IBlockAccess world, BlockPos start, ushort log)
        {
            var area = _mine ??= new FellingArea();
            (area._world, area._start, area._log) = (world, start, log);
            Array.Clear(area._kind);
            Array.Clear(area._label);
            Array.Clear(area._tree);
            var found = area.Fell();
            area._world = null!;
            return found;
        }

        private static int Cell(int dx, int dy, int dz) => ((dy + Up) * Side + dz + Reach) * Side + dx + Reach;

        private BlockPos At(int i) => new(_start.X + i % Side - Reach, _start.Y + i / Layer - Up, _start.Z + i / Side % Side - Reach);

        private byte Kind(int i)
        {
            byte kind = _kind[i];
            if (kind != Unknown) return kind;
            int x = i % Side, z = i / Side % Side, y = i / Layer;
            if (x is 0 or Side - 1 || z is 0 or Side - 1 || y == 0 || y == 2 * Up) return _kind[i] = Other;
            ushort id = WildStuffs.PlainLog(_world.GetBlock(_start.X + x - Reach, _start.Y + y - Up, _start.Z + z - Reach));
            return _kind[i] = id == 0 ? Other : id == _log ? Log : IsLeafOf(id, _log) ? Leaf : Other;
        }

        private List<BlockPos> Fell()
        {
            var fall = FallingLogs(out var stays, out bool trunk);
            var result = new List<BlockPos>(fall.Count * 8);
            foreach (int i in fall) result.Add(At(i));
            var (pieces, leaves) = FallingLeaves(fall, stays, trunk ? _start.Y : int.MaxValue);
            foreach (int i in pieces) result.Add(At(i));
            foreach (int i in leaves) result.Add(At(i));
            return result;
        }

        /// <summary>
        /// Das Holz, das fällt. Berühren sich die Äste zweier Bäume, gehört jeder Ast zu dem Stamm, der ihm am Holz entlang am nächsten ist.
        /// <paramref name="stays"/>: Holz desselben Baums, das stehen bleibt. <paramref name="trunk"/>: am Stamm getroffen, nicht an einem Ast.
        /// </summary>
        private List<int> FallingLogs(out List<int> stays, out bool trunk)
        {
            int start = Cell(0, 0, 0);
            var wood = new List<int> { start };
            const short connected = -1;
            _tree[start] = connected;
            for (int i = 0; i < wood.Count && wood.Count < MaxBlocks; i++)
                foreach (int step in Around)
                {
                    int n = wood[i] + step;
                    if (_tree[n] != 0 || Kind(n) != Log) continue;
                    _tree[n] = connected;
                    wood.Add(n);
                }
            stays = [];
            trunk = true;
            var feet = wood.Where(i => IsFoot(_world, At(i), _log)).ToList();
            if (feet.Count == 0) // hängt schon in der Luft
            {
                foreach (int i in wood) _label[i] = Mine;
                return wood;
            }

            // Zu welchem Baum gehört jedes Holz? Die senkrechten Stämme zuerst, dann ihre geneigten Stücke, von ihnen aus nach außen. Die Säulen
            // eines dicken Stamms sind ein Baum
            short trees = 0;
            var order = new List<int>(wood.Count);
            var parent = new Dictionary<int, int>(wood.Count);
            var upright = new HashSet<int>();
            for (int f = 0; f < feet.Count; f++)
            {
                short tree = 0;
                for (int g = 0; g < f && tree == 0; g++)
                    if (SameTrunk(_world, At(feet[f]), At(feet[g]), _log)) tree = _tree[feet[g]];
                if (tree == 0) tree = ++trees;
                for (int p = feet[f]; Kind(p) == Log && _tree[p] == connected; p += Layer)
                {
                    _tree[p] = tree;
                    upright.Add(p);
                    order.Add(p);
                }
            }
            // Wo eine Säule endet, geht der Stamm daneben weiter, wenn dort auch darüber Holz steht (am Gipfelpaar nach zwei Seiten)
            for (int i = 0; i < order.Count; i++)
            {
                if (Kind(order[i] + Layer) == Log) continue;
                foreach (int side in (ReadOnlySpan<int>)[1, -1, Side, -Side])
                {
                    int from = order[i], p = from + side;
                    if (Kind(p + Layer) != Log) continue;
                    for (; _tree[p] == connected; from = p, p += Layer)
                    {
                        _tree[p] = _tree[from];
                        parent[p] = from;
                        order.Add(p);
                    }
                }
            }
            for (int i = 0; i < order.Count; i++)
                foreach (int step in Around)
                {
                    int n = order[i] + step;
                    if (_tree[n] != connected) continue;
                    _tree[n] = _tree[order[i]];
                    parent[n] = order[i];
                    order.Add(n);
                }

            short mine = _tree[start];
            int cut = start / Layer;
            trunk = upright.Contains(start) || CarriesMost();

            // Was vom Boden aus noch zu erreichen ist, bleibt: am Stamm geschnitten nur unterhalb, am Ast ohne den getroffenen Block
            bool atTrunk = trunk;
            bool Holds(int i) => _tree[i] == mine && _label[i] == 0 && (atTrunk ? i / Layer < cut : i != start);
            foreach (int f in feet) Stay(f, stays);
            for (int i = 0; i < stays.Count; i++)
                foreach (int step in Around) Stay(stays[i] + step, stays);
            var fall = new List<int>();
            foreach (int i in wood)
                if (_tree[i] == mine && _label[i] == 0)
                {
                    _label[i] = Mine;
                    fall.Add(i);
                }
            return fall;

            void Stay(int i, List<int> stays)
            {
                if (!Holds(i)) return;
                _label[i] = Rest;
                stays.Add(i);
            }

            // Ein geneigter Stamm verlässt seine Säule: Er ist, woran über dem Schnitt mehr als zwei Drittel des Holzes hängen. Am Knick stehen
            // zwei Stücke nebeneinander, dann trägt vielleicht erst der Block darüber
            bool CarriesMost()
            {
                var carried = new Dictionary<int, int>();
                int above = order.Count(p => _tree[p] == mine && p / Layer >= cut);
                for (int i = order.Count - 1; i >= 0; i--)
                {
                    int p = order[i];
                    if (_tree[p] != mine) continue;
                    int own = carried.GetValueOrDefault(p) + 1;
                    if ((p == start || p == start + Layer) && own * 3 > above * 2 && own > 2) return true;
                    if (p == start) return false;
                    if (parent.TryGetValue(p, out int from)) carried[from] = carried.GetValueOrDefault(from) + own;
                }
                return false;
            }
        }

        /// <summary>
        /// Was mit dem Holz fällt: Stücke, die nur im Laub hingen, und das Laub, das nächste zuerst. Alles Holz ringsum breitet sich zugleich
        /// durch das Laub seiner Art aus; wer zuerst da ist, dem gehört es, bei Gleichstand dem, was stehen bleibt. So hängt danach jedes
        /// Blatt noch an einer Kette bis zu seinem Holz. Über der Schnitthöhe <paramref name="cut"/> hält der eigene Stumpf nichts mehr.
        /// </summary>
        private (List<int> Pieces, List<int> Leaves) FallingLeaves(List<int> fall, List<int> stays, int cut)
        {
            int x0 = Side, x1 = 0, y0 = 2 * Up, y1 = 0, z0 = Side, z1 = 0;
            foreach (int i in fall)
            {
                int x = i % Side, z = i / Side % Side, y = i / Layer;
                (x0, x1, y0, y1, z0, z1) = (System.Math.Min(x0, x), System.Math.Max(x1, x), System.Math.Min(y0, y), System.Math.Max(y1, y), System.Math.Min(z0, z), System.Math.Max(z1, z));
            }
            bool Within(int i, int margin)
            {
                int x = i % Side, z = i / Side % Side, y = i / Layer;
                return x >= x0 - margin && x <= x1 + margin && y >= y0 - margin && y <= y1 + margin && z >= z0 - margin && z <= z1 + margin;
            }

            var queue = new List<int>();
            var leaves = new List<int>();
            for (int y = System.Math.Max(1, y0 - WoodMargin); y <= System.Math.Min(2 * Up - 1, y1 + WoodMargin); y++)
            for (int z = System.Math.Max(1, z0 - WoodMargin); z <= System.Math.Min(Side - 2, z1 + WoodMargin); z++)
            for (int x = System.Math.Max(1, x0 - WoodMargin); x <= System.Math.Min(Side - 2, x1 + WoodMargin); x++)
            {
                int i = (y * Side + z) * Side + x;
                byte kind = Kind(i);
                if (kind == Leaf) leaves.Add(i);
                else if (kind == Log && _label[i] == 0 && !HangsInLeaves(i))
                {
                    _label[i] = Foreign;
                    queue.Add(i);
                }
            }
            queue.AddRange(stays);
            queue.AddRange(fall);

            var pieces = new List<int>();
            var mine = new List<int>();
            for (int i = 0; i < queue.Count; i++)
            {
                byte label = _label[queue[i]];
                foreach (int step in Around)
                {
                    int n = queue[i] + step;
                    if (_label[n] != 0 || Kind(n) is not (Leaf or Log) || !Within(n, label == Mine ? LeafMargin : WoodMargin)) continue;
                    byte to = label == Rest && _start.Y + n / Layer - Up >= cut ? Mine : label;
                    _label[n] = to;
                    queue.Add(n);
                    if (to == Mine) (Kind(n) == Log ? pieces : mine).Add(n);
                }
            }

            // Kronen sind am Rand löchrig: Ein Blatt, das nichts berührt, fällt mit, wenn es gleich neben diesem Laub hängt
            foreach (int i in leaves)
            {
                if (_label[i] != 0 || !NearFalling(i)) continue;
                var piece = LoosePiece(i);
                foreach (int p in piece) _label[p] = Mine;
                mine.AddRange(piece);
            }
            return (pieces, mine);
        }

        private bool NearFalling(int i)
        {
            int x = i % Side, z = i / Side % Side, y = i / Layer;
            for (int py = System.Math.Max(0, y - 2); py <= System.Math.Min(2 * Up, y + 2); py++)
            for (int pz = System.Math.Max(0, z - 2); pz <= System.Math.Min(Side - 1, z + 2); pz++)
            for (int px = System.Math.Max(0, x - 2); px <= System.Math.Min(Side - 1, x + 2); px++)
                if (_label[(py * Side + pz) * Side + px] == Mine) return true;
            return false;
        }

        /// <summary>
        /// Ein Stück Ast, das keinen Boden mehr hat und nur noch zwischen Blättern hängt (sein Stamm ging durch ein Bauwerk verloren oder ein anderer
        /// Baum steht dazwischen): Es zählt wie Laub und fällt mit dem Baum, an dem es hängt. Holz, das auch gesetzt so heißt (Bambus), bleibt.
        /// </summary>
        private bool HangsInLeaves(int start)
        {
            if (_tree[start] != 0 || DefOf(_log)!.Placed == 0) return _tree[start] == Hanging;
            const int most = 40;
            var piece = new List<int> { start };
            _tree[start] = Hanging;
            bool held = false;
            for (int i = 0; i < piece.Count && !held; i++)
            {
                held = piece.Count > most || OnGround(_world, At(piece[i]));
                foreach (int step in Around)
                {
                    int n = piece[i] + step;
                    if (IsBorder(n)) held = true;
                    if (_tree[n] == Hanging || Kind(n) != Log) continue;
                    if (_tree[n] != 0) held = true; // hängt an Holz, das wir schon kennen
                    else { _tree[n] = Hanging; piece.Add(n); }
                }
            }
            if (held)
                foreach (int p in piece) _tree[p] = Held;
            return !held;
        }

        private const short Hanging = short.MaxValue, Held = short.MaxValue - 1;

        private static bool IsBorder(int i) => i % Side is 0 or Side - 1 || i / Side % Side is 0 or Side - 1 || i / Layer == 0 || i / Layer == 2 * Up;

        /// <summary>Laub, das zusammenhängt, aber an keinem Holz (und deshalb schon immer in der Luft schwebte); leer, wenn doch Holz daran hängt.</summary>
        private List<int> LoosePiece(int start)
        {
            const int most = 40; // mehr ist keine Fluse am Rand, sondern eine andere Krone
            var piece = new List<int> { start };
            var seen = new HashSet<int> { start };
            for (int i = 0; i < piece.Count; i++)
                foreach (int step in Around)
                {
                    int n = piece[i] + step;
                    if (Kind(n) == Log || IsBorder(n) || piece.Count > most) return [];
                    if (Kind(n) == Leaf && seen.Add(n)) piece.Add(n);
                }
            return piece;
        }
    }
}
