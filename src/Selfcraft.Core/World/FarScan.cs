using Selfcraft.Core.Gen;
using Selfcraft.Core.Maps;

namespace Selfcraft.Core.World;

/// <summary>
/// Oberfläche Säule für Säule, Zeile für Zeile mit <paramref name="side"/> Säulen: gewachsen oder aus Chunks gelesen. Daraus werden die Zellen des Fernlands.
/// </summary>
internal readonly ref struct FarGrid(ReadOnlySpan<Ground> ground, ReadOnlySpan<byte> crown, ReadOnlySpan<byte> low, ReadOnlySpan<ushort> leaves, ReadOnlySpan<ushort> wood, int side)
{
    /// <summary>In <see cref="Wood"/>: Der Stamm füllt 2 × 2 Säulen, diese ist die mit dem kleinsten x und z.</summary>
    public const ushort Thick = 0x8000;

    public readonly ReadOnlySpan<Ground> Ground = ground;

    /// <summary>Höhe des obersten und des untersten Blocks der Krone, 0 ohne.</summary>
    public readonly ReadOnlySpan<byte> Crown = crown, Low = low;

    /// <summary>Oberster Block der Krone, und der Block des Stamms, der in dieser Säule steht (0 ohne).</summary>
    public readonly ReadOnlySpan<ushort> Leaves = leaves, Wood = wood;

    public readonly int Side = side;
}

/// <summary>
/// Die Oberfläche einer Chunk-Säule, wie sie wirklich dasteht, Säule für Säule: Boden, Wasser, Krone und Stamm darüber und was man an einer Stufe von der Seite sieht.
/// Schneeschichten, Halme und lose Steine zählen nicht. Der Server liest sie im Takt, verglichen wird sie im Hintergrund
/// (<see cref="TerrainGenerator.FarDiffer"/>).
/// </summary>
public sealed class FarScan(int x, int z)
{
    private const int S = WorldConstants.ChunkSize, N = S * S;

    /// <summary>Als Block: hier liegt, was die Erzeugung hingestellt hat.</summary>
    internal const ushort Natural = ushort.MaxValue;

    public int X { get; } = x;
    public int Z { get; } = z;

    internal readonly Ground[] Ground = new Ground[N];
    internal readonly byte[] Crown = new byte[N], Low = new byte[N]; // Höhe des obersten und des untersten Blocks der Krone, 0 ohne
    internal readonly ushort[] Top = new ushort[N], Leaves = new ushort[N];
    internal readonly ushort[] Wood = new ushort[N]; // Stamm, der hier steht (FarGrid.Wood)
    private readonly bool[] _trunk = new bool[N];
    private readonly ushort[] _log = new ushort[N]; // Holz gleich über dem Boden

    internal FarGrid Grid => new(Ground, Crown, Low, Leaves, Wood, S);

    /// <summary>Was unter dem obersten Block sitzt; 0, wo darunter Luft ist (ein Dachvorsprung, eine Brücke).</summary>
    internal readonly ushort[] Flank = new ushort[N];

    /// <summary>Liest acht Chunks, von unten nach oben.</summary>
    public static FarScan Read(int x, int z, ReadOnlySpan<Chunk?> layers)
    {
        var scan = new FarScan(x, z);
        Span<MapColumn> columns = stackalloc MapColumn[N];
        MapGround.Read(layers, columns);
        for (int i = 0; i < N; i++) scan.Descend(i, columns[i].Top, new InChunks(layers, i));
        CrownRun.AroundTrunks(scan.Low, scan._trunk, S);
        for (int i = 0; i < N; i++) if (scan._trunk[i]) scan.Wood[i] = scan.StemAt(i);
        return scan;
    }

    /// <summary>
    /// Der Stamm mit seiner kleinsten Ecke in dieser Säule, 0, wenn sie zu einem dicken gehört, der weiter westlich oder nördlich beginnt. Am Rand sieht man
    /// das an der zweiten Säule desselben Stamms, die ohne Nachbarn weiter innen steht.
    /// </summary>
    private ushort StemAt(int i)
    {
        int x = i & 31, z = i >> 5;
        bool Same(int dx, int dz) => (uint)(x + dx) < S && (uint)(z + dz) < S && _trunk[i + dz * S + dx] && Wood(dx, dz) == Wood(0, 0);
        ushort Wood(int dx, int dz) => _log[i + dz * S + dx];
        if (Same(-1, 0) || Same(0, -1)) return 0;
        bool east = Same(1, 0), south = Same(0, 1);
        if (x == 0 && south && !east || z == 0 && east && !south) return 0;
        return (ushort)(_log[i] | (east || south ? FarGrid.Thick : 0));
    }

    internal interface IColumn
    {
        ushort At(int y);
    }

    private readonly ref struct InChunks(ReadOnlySpan<Chunk?> layers, int i) : IColumn
    {
        private readonly ReadOnlySpan<Chunk?> _layers = layers;
        public ushort At(int y) => _layers[y >> 5]?.Get(i & 31, y & 31, i >> 5) ?? BlockIds.Air;
    }

    /// <summary>Geht eine Säule von <paramref name="from"/> abwärts durch, bis fester Boden kommt.</summary>
    internal void Descend<T>(int i, int from, T column) where T : IColumn, allows ref struct
    {
        int water = 0, y = from, logs = 0;
        ushort log = 0;
        var run = new CrownRun();
        (Crown[i], Leaves[i]) = (0, 0);
        for (; y > 0; y--)
        {
            ushort id = Nature.PlainLeaves(WildStuffs.PlainLog(DeadWood.FarLog(column.At(y)))); // Harz und Zweige sieht man aus der Ferne nicht
            var seen = id == Natural ? MapGround.Seen.Solid : MapGround.SeenAs(id);
            // Eis ist gefrorenes Wasser, wenn darunter Wasser steht oder der Grund; aus Eis Gebautes hat Luft unter sich oder mehr Eis
            if (BlockIds.IsIce(id) && column.At(y - 1) is var below && !BlockIds.IsIce(below) && (below == Natural || MapGround.SeenAs(below) is MapGround.Seen.Liquid or MapGround.Seen.Solid))
                seen = MapGround.Seen.Liquid;
            if (seen == MapGround.Seen.Solid) break;
            if (seen == MapGround.Seen.Liquid && water == 0) water = y;
            bool tree = seen == MapGround.Seen.Tree && water == 0, wood = tree && Trees.IsLog(id);
            if (tree && Crown[i] == 0) (Crown[i], Leaves[i]) = ((byte)y, id);
            if (Crown[i] > 0) run.Next(y, tree && !wood, wood);
            (logs, log) = (!wood ? 0 : id == log ? logs + 1 : 1, wood ? id : (ushort)0);
        }
        Ground[i] = new Ground((short)y, (short)(water > 0 ? water : -1));
        Top[i] = Flank[i] = column.At(y);
        if (Crown[i] <= y + 1) Crown[i] = 0;
        _trunk[i] = Crown[i] > 0 && logs >= Trees.FootHeight; // Wurzeln liegen nie so hoch übereinander
        _log[i] = log;
        Low[i] = Crown[i] > 0 ? (byte)run.Low(_trunk[i], Crown[i]) : (byte)0;
        for (int d = 1; d <= 4 && y - d >= 0; d++)
        {
            ushort id = column.At(y - d);
            if (id == Top[i]) continue;
            Flank[i] = id == Natural || MapGround.SeenAs(id) == MapGround.Seen.Solid ? id : (ushort)0;
            break;
        }
    }
}
