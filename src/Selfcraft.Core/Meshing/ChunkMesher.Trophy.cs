using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class ChunkMesher
{
    /// <summary>Paket Bauen und Deko: Halme und Schnüre des Heuballens, nur vor Seiten, die man sieht; vier Spielarten nach dem Ort.</summary>
    private static void AddHayDressing(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        ReadOnlySpan<(int X, int Y, int Z)> sides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        int wx = pos.X * S + x, wy = pos.Y * S + y, wz = pos.Z * S + z;
        int variant = (int)((uint)(wx * 73856093 ^ wy * 19349663 ^ wz * 83492791) >> 7) % Models.HayVariants;
        for (int f = 0; f < sides.Length; f++)
            if (!BlockRegistry.IsOpaque(region.Blocks[I(x + sides[f].X, y + sides[f].Y, z + sides[f].Z)]))
                Models.Emit(m, Models.HayDressing(id, f, variant), x, y, z, ModelLight(region, x, y, z));
    }
}
