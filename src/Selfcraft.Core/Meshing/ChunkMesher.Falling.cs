using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Fallender Sand und Kies
public static partial class ChunkMesher
{
    /// <summary>
    /// Ein einzelner fallender Block: dieselben Kacheln, gedreht und gespiegelt wie an der Stelle <paramref name="at"/>, wo er lag. Die Mitte
    /// seiner Unterseite liegt im Nullpunkt; sein Licht setzt das Spiel je Stück.
    /// </summary>
    public static MeshData Loose(ushort id, BlockPos at)
    {
        var def = BlockRegistry.Get(id);
        var m = new MeshData();
        for (int f = 0; f < Faces.Length; f++)
        {
            var face = Faces[f];
            var (plain, laid) = LaidLogs.Lies(id) ? LaidLogs.Face(id, f) : (f == 0 ? def.TileTop : f == 1 ? def.TileBottom : def.TileSide, 0);
            var (tile, turn, mirror) = Varied(plain, f, at.Chunk,
                at.X & WorldConstants.ChunkMask, at.Y & WorldConstants.ChunkMask, at.Z & WorldConstants.ChunkMask);
            turn += laid;
            int b = m.VertexCount;
            for (int c = 0; c < 4; c++)
            {
                int cx = face.Corners[c * 3], cy = face.Corners[c * 3 + 1], cz = face.Corners[c * 3 + 2];
                var (u, v) = FaceUv(f, cx, cy, cz, turn, mirror);
                AddVertex(m, cx - 0.5f, cy, cz - 0.5f, face.Nx, face.Ny, face.Nz, u, v, tile, def.SeasonTinted, face.Shade, 1, 0);
            }
            m.Indices.AddRange([b, b + 2, b + 1, b, b + 3, b + 2]);
        }
        return m;
    }
}
