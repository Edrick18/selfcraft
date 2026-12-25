using Selfcraft.Core.Gen;
using Selfcraft.Core.Maps;

namespace Selfcraft.Core.World;

/// <summary>
/// Die Oberfläche einer Chunk-Säule, wie sie wirklich dasteht, Säule für Säule: Boden, Wasser, Krone darüber und was man an einer Stufe von der Seite sieht.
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
    internal readonly byte[] Crown = new byte[N]; // Höhe des obersten Blocks der Krone, 0 ohne
    internal readonly ushort[] Top = new ushort[N], Leaves = new ushort[N];

    /// <summary>Was unter dem obersten Block sitzt; 0, wo darunter Luft ist (ein Dachvorsprung, eine Brücke).</summary>
    internal readonly ushort[] Flank = new ushort[N];

    /// <summary>Liest acht Chunks, von unten nach oben.</summary>
    public static FarScan Read(int x, int z, ReadOnlySpan<Chunk?> layers)
    {
        var scan = new FarScan(x, z);
        Span<MapColumn> columns = stackalloc MapColumn[N];
        MapGround.Read(layers, columns);
        for (int i = 0; i < N; i++) scan.Descend(i, columns[i].Top, new InChunks(layers, i));
        return scan;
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
        int water = 0, y = from;
        (Crown[i], Leaves[i]) = (0, 0);
        for (; y > 0; y--)
        {
            ushort id = column.At(y);
            var seen = id == Natural ? MapGround.Seen.Solid : MapGround.SeenAs(id);
            // Eis ist gefrorenes Wasser, wenn darunter Wasser steht oder der Grund; aus Eis Gebautes hat Luft unter sich oder mehr Eis
            if (BlockIds.IsIce(id) && column.At(y - 1) is var below && !BlockIds.IsIce(below) && (below == Natural || MapGround.SeenAs(below) is MapGround.Seen.Liquid or MapGround.Seen.Solid))
                seen = MapGround.Seen.Liquid;
            if (seen == MapGround.Seen.Solid) break;
            if (seen == MapGround.Seen.Liquid && water == 0) water = y;
            if (seen == MapGround.Seen.Tree && Crown[i] == 0 && water == 0) (Crown[i], Leaves[i]) = ((byte)y, id);
        }
        Ground[i] = new Ground((short)y, (short)(water > 0 ? water : -1));
        Top[i] = Flank[i] = column.At(y);
        if (Crown[i] <= y + 1) Crown[i] = 0;
        for (int d = 1; d <= 4 && y - d >= 0; d++)
        {
            ushort id = column.At(y - d);
            if (id == Top[i]) continue;
            Flank[i] = id == Natural || MapGround.SeenAs(id) == MapGround.Seen.Solid ? id : (ushort)0;
            break;
        }
    }
}
