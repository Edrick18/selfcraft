using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Konstruktionsblöcke im Chunk-Netz (<see cref="Constructs"/>): Der offene Rahmen zeigt nur die Balken seiner Form. Das Kabel darin sieht
/// man im offenen Rahmen und dort, wo eine Verkleidung gemeißelt ist; eine glatte Wand zeigt nur die Tülle, wo es herauskommt.
/// </summary>
public static partial class ChunkMesher
{
    /// <summary>Die Würfel, die von einem Block mit Form zu sehen sind.</summary>
    private static byte[] ShownShape(ushort id, IReadOnlyDictionary<int, byte[]>? shapes, int x, int y, int z)
    {
        var bits = shapes?.GetValueOrDefault(Chunk.Index(x, y, z));
        return id == BlockIds.Construct ? Constructs.FrameShape(bits) : bits ?? FullShape;
    }

    private static byte InlayAt(IChunkSource source, ChunkPos pos, int x, int y, int z)
    {
        const int m = WorldConstants.ChunkMask, sh = WorldConstants.ChunkShift;
        return source.GetChunk(new ChunkPos(pos.X + (x >> sh), pos.Y + (y >> sh), pos.Z + (z >> sh)))?.InlayAt(x & m, y & m, z & m) ?? 0;
    }

    /// <summary>Wie <see cref="Near"/>, aber mit den Augen des Stromnetzes: Wo ein Kabel im Konstruktionsblock liegt, kommt dessen Kennung (<see cref="Electrics.At"/>).</summary>
    private static Func<int, int, int, ushort> NearPower(IChunkSource source, ChunkPos pos, ushort[] blocks, int x, int y, int z) => (dx, dy, dz) =>
    {
        ushort id = blocks[I(x + dx, y + dy, z + dz)];
        return id != BlockIds.Air && !Electrics.Is(id) && Constructs.CableOf(InlayAt(source, pos, x + dx, y + dy, z + dz)) is { } cable ? Constructs.InWall(cable) : id;
    };

    /// <summary>Die Kabel in den Konstruktionsblöcken dieses Chunks.</summary>
    private static void AddInWall(MeshData m, LightRegion region, ushort[] blocks, IChunkSource source, ChunkPos pos)
    {
        if (source.GetChunk(pos) is not { Inlays: { } inlays } chunk) return;
        foreach (var (index, inlay) in inlays)
        {
            if (Constructs.CableOf(inlay) is not { } cable) continue;
            int x = index % S, z = index / S % S, y = index / (S * S);
            ushort id = blocks[I(x, y, z)];
            var (links, outlets) = Models.InWallLinks(NearPower(source, pos, blocks, x, y, z));
            bool open = id == BlockIds.Construct;
            // hinter einer glatten Wand sieht man es nicht; in einer gemeißelten nur, wenn die Form irgendwo bis an den Rand offen ist
            bool inside = open || Chiseled.Is(id) && chunk.ShapeAt(x, y, z) is { } bits && Chiseled.WetFaces(bits) != 0;
            int first = m.VertexCount;
            Models.Emit(m, Models.InWall(cable.Index, links, open ? 0 : outlets, open, inside), x, y, z, ModelLight(region, x, y, z));
            if (region.Cool is not null) AddCoolShares(m, first, region, x, y, z);
            if (region.Steady is not null) AddSteadyShares(m, first, region, x, y, z);
        }
    }
}
