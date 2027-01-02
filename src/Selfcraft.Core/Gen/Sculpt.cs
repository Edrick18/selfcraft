using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bildhauer für Bauwerke, die feiner sind als ganze Blöcke (Schiffsrümpfe, Säulen, Giebel): Ein Körper entsteht aus Würfeln von einem Achtel Block und wird am Ende zu
/// gemeißelten Blöcken (<see cref="Flush"/>). Je Block gilt ein Baustoff, der häufigste darin. Koordinaten sind Achtel in Planungsrichtung: (0, 0, 0) ist die untere
/// Ecke des Blocks in der Mitte des Plans.
/// </summary>
internal sealed class Sculpt
{
    /// <summary>Würfel je Blockkante, und so viele Würfel des Meißels (<see cref="Chiseled.Size"/>) ist einer davon breit.</summary>
    public const int V = 8, Fine = Chiseled.Size / V;
    private const int Cells = V * V * V;

    private readonly Dictionary<(int X, int Y, int Z), byte[]> _blocks = [];

    /// <summary>Die Blöcke, in denen etwas steht.</summary>
    public IReadOnlyDictionary<(int X, int Y, int Z), byte[]> Blocks => _blocks;

    private static int At(int x, int y, int z) => ((y & 7) * V + (z & 7)) * V + (x & 7);

    /// <summary>Setzt einen Würfel; Stoff 0 nimmt ihn weg.</summary>
    public void Put(int x, int y, int z, byte stuff)
    {
        var key = (x >> 3, y >> 3, z >> 3);
        if (!_blocks.TryGetValue(key, out var cells))
        {
            if (stuff == 0) return;
            _blocks[key] = cells = new byte[Cells];
        }
        cells[At(x, y, z)] = stuff;
    }

    public byte Get(int x, int y, int z) => _blocks.TryGetValue((x >> 3, y >> 3, z >> 3), out var cells) ? cells[At(x, y, z)] : (byte)0;

    /// <summary>Nimmt einen ganzen Block heraus.</summary>
    public void Drop(int x, int y, int z) => _blocks.Remove((x, y, z));

    /// <summary>Ein Quader, beide Ecken eingeschlossen.</summary>
    public void Box(int x0, int y0, int z0, int x1, int y1, int z1, byte stuff)
    {
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++) Put(x, y, z, stuff);
    }

    /// <summary>
    /// Eine Säule um die Blockkante (cx, cz) von y0 bis y1; der Halbmesser darf sich mit der Höhe ändern, und <paramref name="keep"/> entscheidet je Würfel (Bruch).
    /// </summary>
    public void Column(int cx, int cz, int y0, int y1, Func<int, double> radius, byte stuff, Func<int, int, int, bool>? keep = null)
    {
        for (int y = y0; y <= y1; y++)
        {
            double r = radius(y);
            int reach = (int)r + 1;
            for (int z = -reach; z < reach; z++)
            for (int x = -reach; x < reach; x++)
                if ((x + 0.5) * (x + 0.5) + (z + 0.5) * (z + 0.5) <= r * r && keep?.Invoke(cx + x, y, cz + z) != false) Put(cx + x, y, cz + z, stuff);
        }
    }

    /// <summary>Ein Rundholz oder Säulenschaft von a nach b.</summary>
    public void Rod((double X, double Y, double Z) a, (double X, double Y, double Z) b, double r, byte stuff)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, length = dx * dx + dy * dy + dz * dz;
        for (int y = (int)System.Math.Floor(System.Math.Min(a.Y, b.Y) - r); y <= System.Math.Max(a.Y, b.Y) + r; y++)
        for (int z = (int)System.Math.Floor(System.Math.Min(a.Z, b.Z) - r); z <= System.Math.Max(a.Z, b.Z) + r; z++)
        for (int x = (int)System.Math.Floor(System.Math.Min(a.X, b.X) - r); x <= System.Math.Max(a.X, b.X) + r; x++)
        {
            double px = x + 0.5 - a.X, py = y + 0.5 - a.Y, pz = z + 0.5 - a.Z;
            double t = length < 1e-9 ? 0 : (px * dx + py * dy + pz * dz) / length;
            if (t is < 0 or > 1) continue;
            (px, py, pz) = (px - dx * t, py - dy * t, pz - dz * t);
            if (px * px + py * py + pz * pz <= r * r) Put(x, y, z, stuff);
        }
    }

    /// <summary>Anteil der obersten Schicht eines Blocks, der steht: Trägt er etwas darüber?</summary>
    public static double TopShare(byte[] cells)
    {
        int n = 0;
        for (int i = (V - 1) * V * V; i < Cells; i++)
            if (cells[i] != 0) n++;
        return n / (double)(V * V);
    }

    /// <summary>
    /// Nimmt alles weg, was nirgends hängt: Würfel für Würfel über ihre Seiten von denen aus, die <paramref name="rooted"/> im Boden nennt. Blöcke außerhalb von
    /// <paramref name="inside"/> und Splitter zählen nicht.
    /// </summary>
    public void DropLoose(Func<int, int, int, bool> inside, Func<int, int, int, bool> rooted)
    {
        foreach (var key in _blocks.Where(b => !inside(b.Key.X, b.Key.Y, b.Key.Z) || b.Value.Count(s => s != 0) < 3).Select(b => b.Key).ToList()) _blocks.Remove(key);
        var held = _blocks.Keys.ToDictionary(k => k, _ => new bool[Cells]);
        var open = new Stack<(int X, int Y, int Z)>();
        void Reach(int x, int y, int z)
        {
            var key = (x >> 3, y >> 3, z >> 3);
            if (!_blocks.TryGetValue(key, out var cells) || cells[At(x, y, z)] == 0) return;
            ref bool seen = ref held[key][At(x, y, z)];
            if (seen) return;
            seen = true;
            open.Push((x, y, z));
        }
        foreach (var (x, y, z) in _blocks.Keys.ToList())
            for (int i = 0; i < Cells; i++)
            {
                int vx = x * V + i % V, vy = y * V + i / (V * V), vz = z * V + i / V % V;
                if (rooted(vx, vy, vz)) Reach(vx, vy, vz);
            }
        while (open.TryPop(out var p))
        {
            Reach(p.X + 1, p.Y, p.Z); Reach(p.X - 1, p.Y, p.Z);
            Reach(p.X, p.Y + 1, p.Z); Reach(p.X, p.Y - 1, p.Z);
            Reach(p.X, p.Y, p.Z + 1); Reach(p.X, p.Y, p.Z - 1);
        }
        foreach (var (key, kept) in held)
        {
            var cells = _blocks[key];
            for (int i = 0; i < Cells; i++) if (!kept[i]) cells[i] = 0;
            if (!kept.AsSpan().Contains(true)) _blocks.Remove(key);
        }
    }

    /// <summary>
    /// Gibt alles ans Bauwerk. <paramref name="block"/> nennt je Blockstelle und Stoff den vollen Block (0: hier nichts), <paramref name="wet"/>, ob Quellwasser
    /// darin steht. Gleiche Formen teilen sich ein Feld.
    /// </summary>
    public void Flush(StructureContext c, Func<int, int, int, byte, ushort> block, Func<int, int, int, bool>? wet = null)
    {
        var known = new Dictionary<ulong, List<byte[]>>();
        Span<int> count = stackalloc int[256];
        foreach (var ((x, y, z), cells) in _blocks)
        {
            count.Clear();
            int all = 0, most = 0;
            foreach (byte s in cells)
                if (s != 0)
                {
                    all++;
                    if (++count[s] > count[most] || most == 0) most = s;
                }
            if (all < 3) continue; // Splitter
            ushort full = block(x, y, z, (byte)most);
            if (full == 0) continue;
            if (all == Cells) { c.Set(x, y, z, full); continue; }
            ushort cut = CutOf(full);
            if (cut == 0) { c.Set(x, y, z, full); continue; }
            c.Shape(x, y, z, cut, Shared(known, Fined(cells)), wet?.Invoke(x, y, z) ?? false);
        }
    }

    private static byte[] Shared(Dictionary<ulong, List<byte[]>> known, byte[] bits)
    {
        ulong hash = 14695981039346656037;
        foreach (byte b in bits) hash = (hash ^ b) * 1099511628211;
        if (!known.TryGetValue(hash, out var same)) known[hash] = same = [];
        foreach (var k in same)
            if (k.AsSpan().SequenceEqual(bits)) return k;
        same.Add(bits);
        return bits;
    }

    private static byte[] Fined(byte[] cells)
    {
        var bits = new byte[Chiseled.Bytes];
        for (int y = 0; y < Chiseled.Size; y++)
        for (int z = 0; z < Chiseled.Size; z++)
        for (int x = 0; x < Chiseled.Size; x++)
            if (cells[At(x / Fine, y / Fine, z / Fine)] != 0) Raise(bits, x, y, z);
        return bits;
    }

    private static void Raise(byte[] bits, int x, int y, int z)
    {
        int i = Chiseled.Index(x, y, z);
        bits[i >> 3] |= (byte)(1 << (i & 7));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, ushort> Cuts = new();

    private static ushort CutOf(ushort full) => Cuts.GetOrAdd(full, Chiseled.Of);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], byte[]>[] Turns = [new(), new(), new()];

    /// <summary>Dieselbe Form, mit dem Bauwerk um <paramref name="rotation"/> Viertel im Uhrzeigersinn gedreht (<see cref="StructureContext.World"/>).</summary>
    public static byte[] Turned(byte[] bits, int rotation) => (rotation & 3) == 0 ? bits : Turns[(rotation & 3) - 1].GetValue(bits, b => Turn(b, rotation & 3));

    private static byte[] Turn(byte[] bits, int rotation)
    {
        const int last = Chiseled.Size - 1;
        var turned = new byte[Chiseled.Bytes];
        for (int y = 0; y <= last; y++)
        for (int z = 0; z <= last; z++)
        for (int x = 0; x <= last; x++)
        {
            if (!Chiseled.Get(bits, x, y, z)) continue;
            var (wx, wz) = rotation switch { 1 => (last - z, x), 2 => (last - x, last - z), _ => (z, last - x) };
            Raise(turned, wx, y, wz);
        }
        return turned;
    }
}
