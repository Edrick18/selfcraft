using Selfcraft.Core.World;
using ModeBlocks = Selfcraft.Core.Content.Modes.ModeBlocks;

namespace Selfcraft.Core.Meshing;

// Lava (Paket Modes): so hoch wie ihre Stufe, immer voll hell, und Flächen zu anderer Lava oder dichtem Stein entfallen
public static partial class ChunkMesher
{
    private static void AddLava(MeshData m, ushort[] blocks, int x, int y, int z, ushort id, BlockDef def)
    {
        float h = ModeBlocks.LavaHeight(id) / 16f;
        ushort above = blocks[I(x, y + 1, z)];
        if (ModeBlocks.IsLava(above)) h = 1; // darüber fällt Lava: eine durchgehende Säule

        bool Hidden(int nx, int ny, int nz, float height)
        {
            ushort n = blocks[I(nx, ny, nz)];
            return BlockRegistry.IsOpaque(n) || ModeBlocks.IsLava(n) && (ModeBlocks.LavaHeight(n) / 16f >= height || ModeBlocks.IsLava(blocks[I(nx, ny + 1, nz)]));
        }

        ReadOnlySpan<float> uvTop = [0, 0, 0, 1, 1, 1, 1, 0];
        if (h < 1 || !ModeBlocks.IsLava(above) && !BlockRegistry.IsOpaque(above))
            AddQuad(m, [x, y + h, z, x, y + h, z + 1, x + 1, y + h, z + 1, x + 1, y + h, z], uvTop, 0, 1, 0, def.TileTop, false, 1f, 1f, 1f, false);
        ushort below = blocks[I(x, y - 1, z)];
        if (!BlockRegistry.IsOpaque(below) && !ModeBlocks.IsLava(below))
            AddQuad(m, [x, y, z + 1, x, y, z, x + 1, y, z, x + 1, y, z + 1], uvTop, 0, -1, 0, def.TileBottom, false, 0.9f, 1f, 1f, false);
        ReadOnlySpan<float> uv = [0, 1, 0, 1 - h, 1, 1 - h, 1, 1];
        if (!Hidden(x, y, z - 1, h)) AddQuad(m, [x, y, z, x, y + h, z, x + 1, y + h, z, x + 1, y, z], uv, 0, 0, -1, def.TileSide, false, 0.95f, 1f, 1f, false);
        if (!Hidden(x, y, z + 1, h)) AddQuad(m, [x + 1, y, z + 1, x + 1, y + h, z + 1, x, y + h, z + 1, x, y, z + 1], uv, 0, 0, 1, def.TileSide, false, 0.95f, 1f, 1f, false);
        if (!Hidden(x - 1, y, z, h)) AddQuad(m, [x, y, z + 1, x, y + h, z + 1, x, y + h, z, x, y, z], uv, -1, 0, 0, def.TileSide, false, 0.9f, 1f, 1f, false);
        if (!Hidden(x + 1, y, z, h)) AddQuad(m, [x + 1, y, z, x + 1, y + h, z, x + 1, y + h, z + 1, x + 1, y, z + 1], uv, 1, 0, 0, def.TileSide, false, 0.9f, 1f, 1f, false);
    }
}
