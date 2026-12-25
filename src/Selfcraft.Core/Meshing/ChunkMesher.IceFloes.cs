using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class ChunkMesher
{
    /// <summary>
    /// Verschiedene Takte, in denen Schollen wippen; der Shader liest sie aus dem Fach „Färbung“ (−1 bis −<see cref="FloePhases"/>, eins darunter
    /// steht still). An der Zahl unter null erkennt er auch, was er im Rumpf eines Boots weglassen muss.
    /// </summary>
    public const int FloePhases = 16;

    /// <summary>Die Platten auf dem Wasser eines Schollenblocks; frische wippen, zusammengefrorene stehen still.</summary>
    private static void AddFloes(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        int wx = pos.X * S + x, wy = pos.Y * S + y, wz = pos.Z * S + z, first = m.VertexCount;
        ulong h = Hashing.Hash(0xe15, wx, wy, wz);
        Models.Emit(m, Models.IceFloe(id, (int)(h % Models.FloeVariants), (wx & 1) + 2 * (wz & 1)), x, y, z, ModelLight(region, x, y, z));
        float phase = -1 - (IceFloes.IsKnit(id) ? FloePhases : (int)((h >> 16) % FloePhases));
        for (int i = first; i < m.VertexCount; i++) m.Tints[i] = phase;
    }
}
