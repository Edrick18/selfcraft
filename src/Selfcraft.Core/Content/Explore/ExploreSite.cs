using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Explore;

/// <summary>Die Art eines Raums in einer verschütteten Anlage.</summary>
public enum SiteRoomKind : byte
{
    Entrance, Storage, Workshop, Quarters, Cistern, Collapsed, Machines, Vault, Niche,
    /// <summary>Bergwerk: Füllort mit Gleisen, Abbaukammer, Kaue, Bergschmiede, Erzlager, Pumpensumpf.</summary>
    Station, Stope, MinersRoom, Forge, OreStore, Sump,
    /// <summary>Katakomben: Gruftkapelle, Beinhaus, Grabkammer, Pfeilerhalle.</summary>
    Chapel, Ossuary, Tomb, Pillars,
    /// <summary>Keller: gefluteter Saal, Weinkeller, Vorratskeller, Lagerhalle, Bücherei, Küche.</summary>
    Flooded, WineCellar, Pantry, Warehouse, Library, Kitchen,
}

/// <summary>Was für eine Anlage es ist: die gemauerte mit Maschinenraum, ein altes Bergwerk, Katakomben oder ein halb gefluteter Keller.</summary>
public enum SiteStyle : byte { Complex, Mine, Catacombs, Cellar }

/// <summary>Ein Raum: Ecken in Weltkoordinaten (einschließlich), <see cref="Height"/> Blöcke hoch über <see cref="Floor"/>, der Höhe, auf der man steht.</summary>
public readonly record struct SiteRoom(SiteRoomKind Kind, int X0, int Z0, int X1, int Z1, int Height, int Floor);

/// <summary>
/// Eine unterirdische Anlage oder ein Gewölbe: ein Kasten aus Blöcken (die Höhlung mit ihrer Mauerschale), dazu der Schacht zur Oberfläche. Folgt nur aus
/// Startzahl und Gelände und wird nie gespeichert. <see cref="Floor"/> ist die Höhe, auf der man steht.
/// </summary>
public sealed class ExploreSite
{
    /// <summary>Stellen, die der Kasten nicht anfasst.</summary>
    public const ushort Keep = ushort.MaxValue;

    /// <summary>
    /// Wand aus gewachsenem Fels (Bergwerk): Was dort an Stein und Erz ansteht, bleibt; wo eine Höhle, Wasser oder Loses den Stollen öffnete, kommt das Gestein
    /// der Gegend hin (<see cref="Host"/>).
    /// </summary>
    public const ushort Rock = ushort.MaxValue - 1;

    public SiteStyle Style { get; init; }

    /// <summary>Das Gestein der Gegend an einer Stelle, für <see cref="Rock"/>.</summary>
    public Func<int, int, int, ushort>? Host { get; init; }

    public required int X { get; init; }
    public required int Z { get; init; }
    public required int Floor { get; init; }
    public required int X0 { get; init; }
    public required int Y0 { get; init; }
    public required int Z0 { get; init; }
    public required int SizeX { get; init; }
    public required int SizeY { get; init; }
    public required int SizeZ { get; init; }
    public required ushort[] Blocks { get; init; }
    public required IReadOnlyList<SiteRoom> Rooms { get; init; }

    /// <summary>Was über dem Kasten liegt: der Schacht und die Reste an der Oberfläche.</summary>
    public IReadOnlyList<(BlockPos Pos, ushort Block)> Shaft { get; init; } = [];

    /// <summary>Oberes Ende des Schachts (auf dem Boden), oder null: nur durch Graben oder mit dem Versetzer zu erreichen.</summary>
    public BlockPos? Entrance { get; init; }

    /// <summary>Der Versetzer im Maschinenraum (nur Anlagen).</summary>
    public BlockPos? Device { get; init; }

    /// <summary>Wohin eine Schatzkarte zeigt.</summary>
    public BlockPos Mark => Entrance ?? new BlockPos(X, Floor, Z);

    public bool Holds(int x, int y, int z) => x >= X0 && x < X0 + SizeX && y >= Y0 && y < Y0 + SizeY && z >= Z0 && z < Z0 + SizeZ;

    /// <summary>Der Block des Kastens an dieser Stelle (auch des Schachts), <see cref="Keep"/> außerhalb und <see cref="Rock"/> in gewachsenem Fels.</summary>
    public ushort At(int x, int y, int z)
    {
        _shaft ??= LastOf(Shaft); // der Schacht geht vor: er wird nach dem Kasten gesetzt
        if (_shaft.TryGetValue(new BlockPos(x, y, z), out var own)) return own;
        return Holds(x, y, z) ? Blocks[((y - Y0) * SizeZ + (z - Z0)) * SizeX + (x - X0)] : Keep;
    }

    private static Dictionary<BlockPos, ushort> LastOf(IReadOnlyList<(BlockPos Pos, ushort Block)> list)
    {
        var last = new Dictionary<BlockPos, ushort>(list.Count);
        foreach (var (p, block) in list) last[p] = block;
        return last;
    }

    private Dictionary<BlockPos, ushort>? _shaft;
    private Lazy<Dictionary<BlockPos, ushort[]>>? _walls;

    /// <summary>Schimmel, Putzreste und Kritzeleien an den Mauern (<see cref="RuinWalls"/>); außerhalb des Kastens ist Fels.</summary>
    private Dictionary<BlockPos, ushort[]> DressWalls()
    {
        var all = new Dictionary<BlockPos, ushort>();
        for (int y = 0, i = 0; y < SizeY; y++)
        for (int z = 0; z < SizeZ; z++)
        for (int x = 0; x < SizeX; x++, i++)
            if (Blocks[i] < Rock) all[new BlockPos(X0 + x, Y0 + y, Z0 + z)] = Blocks[i];
        var epoch = Style == SiteStyle.Catacombs ? Items.Epoch.Bronze : Items.Epoch.Iron; // in den Katakomben war nie Putz
        return RuinWalls.Of(Hashing.Hash(0x5e11, X, Floor, Z).GetHashCode(), epoch, Floor, all, (x, z) => (x - X, z - Z), _ => false);
    }

    /// <summary>Setzt die Blöcke des Kastens und des Schachts in einen Chunk. True, wenn etwas hineinragte.</summary>
    public bool Apply(Chunk chunk)
    {
        var o = chunk.Pos.Origin;
        const int s = WorldConstants.ChunkSize;
        bool placed = false;
        int x0 = System.Math.Max(X0, o.X), x1 = System.Math.Min(X0 + SizeX, o.X + s), y0 = System.Math.Max(Y0, o.Y), y1 = System.Math.Min(Y0 + SizeY, o.Y + s),
            z0 = System.Math.Max(Z0, o.Z), z1 = System.Math.Min(Z0 + SizeZ, o.Z + s);
        for (int y = y0; y < y1; y++)
        for (int z = z0; z < z1; z++)
        for (int x = x0; x < x1; x++)
        {
            ushort b = Blocks[((y - Y0) * SizeZ + (z - Z0)) * SizeX + (x - X0)];
            if (b == Keep) continue;
            if (b == Rock)
            {
                ushort grown = chunk.Get(x - o.X, y - o.Y, z - o.Z);
                if (BlockRegistry.IsOpaque(grown) && !Falling.IsLoose(grown)) continue;
                b = Host!(x, y, z);
            }
            chunk.Set(x - o.X, y - o.Y, z - o.Z, b);
            placed = true;
        }
        foreach (var (p, block) in Shaft)
        {
            int lx = p.X - o.X, ly = p.Y - o.Y, lz = p.Z - o.Z;
            if ((uint)lx >= s || (uint)ly >= s || (uint)lz >= s) continue;
            chunk.Set(lx, ly, lz, block);
            placed = true;
        }
        if (placed && Style != SiteStyle.Mine) RuinWalls.Apply(chunk, (_walls ??= new Lazy<Dictionary<BlockPos, ushort[]>>(DressWalls)).Value);
        return placed;
    }
}

/// <summary>Baut den Kasten einer Anlage: erst höhlen, dann die Mauerschale darum, dann einrichten.</summary>
public sealed class SiteBuilder
{
    private readonly bool[] _open;
    private readonly ushort[] _blocks;
    private readonly int _x0, _y0, _z0, _sx, _sy, _sz;

    public SiteBuilder(int x0, int y0, int z0, int sx, int sy, int sz)
    {
        (_x0, _y0, _z0, _sx, _sy, _sz) = (x0, y0, z0, sx, sy, sz);
        _open = new bool[sx * sy * sz];
        _blocks = new ushort[sx * sy * sz];
        Array.Fill(_blocks, ExploreSite.Keep);
    }

    private int Index(int x, int y, int z)
    {
        int lx = x - _x0, ly = y - _y0, lz = z - _z0;
        return (uint)lx < _sx && (uint)ly < _sy && (uint)lz < _sz ? (ly * _sz + lz) * _sx + lx : -1;
    }

    public void Carve(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (Index(x, y, z) is var i and >= 0) (_open[i], _blocks[i]) = (true, BlockIds.Air);
    }

    /// <summary>Jede Zelle neben einer Höhlung (auch über Eck) wird Mauer: <paramref name="choose"/> bekommt, ob darüber (Boden) oder darunter (Decke) offen ist.</summary>
    public void Shell(Func<int, int, int, bool, bool, ushort> choose)
    {
        for (int ly = 0; ly < _sy; ly++)
        for (int lz = 0; lz < _sz; lz++)
        for (int lx = 0; lx < _sx; lx++)
        {
            int x = lx + _x0, y = ly + _y0, z = lz + _z0, i = Index(x, y, z);
            if (_open[i] || !NextToOpen(x, y, z)) continue;
            bool floor = Index(x, y + 1, z) is var a and >= 0 && _open[a], roof = Index(x, y - 1, z) is var b and >= 0 && _open[b];
            _blocks[i] = choose(x, y, z, floor, roof);
        }
    }

    private bool NextToOpen(int x, int y, int z)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (Index(x + dx, y + dy, z + dz) is var n and >= 0 && _open[n]) return true;
        return false;
    }

    /// <summary>Einen Block an eine Stelle setzen (in der Höhlung oder an deren Rand).</summary>
    public void Set(int x, int y, int z, ushort block)
    {
        if (Index(x, y, z) is var i and >= 0) _blocks[i] = block;
    }

    /// <summary>Verschließt eine Säule der Höhlung wieder.</summary>
    public void Fill(int x, int y, int z, int high, ushort block)
    {
        for (int k = 0; k < high; k++)
            if (Index(x, y + k, z) is var i and >= 0) (_open[i], _blocks[i]) = (false, block);
    }

    public ushort Get(int x, int y, int z) => Index(x, y, z) is var i and >= 0 ? _blocks[i] : ExploreSite.Keep;

    public bool IsOpen(int x, int y, int z) => Index(x, y, z) is var i and >= 0 && _open[i];

    public ushort[] Blocks => _blocks;
}
