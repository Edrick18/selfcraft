using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Schöpfrad: das Wasser in der Holzrinne
public static partial class ChunkMesher
{
    /// <summary>
    /// Wasserfläche in einer Holzrinne, dazu, was durch das Loch in die Rinne darunter fällt oder von oben hereinkommt. Die Fläche trägt die
    /// Laufrichtung (<see cref="Draft.FlumeFlow"/>) wie fließendes Wasser und zieht deshalb sichtbar mit, ohne Schaum am Rand.
    /// </summary>
    private static void AddFlumeWater(MeshData m, LightRegion region, int x, int y, int z, ushort id, int mask)
    {
        int tile = BlockRegistry.Get(BlockIds.Water).TileTop;
        var (dx, dz) = Facings.Dir(Draft.FlumeFlow(id));
        float code = 2.5f + MathF.Atan2(dz, dx) / (2 * MathF.PI);
        var (sky, block) = OwnLight(region, x, y, z);
        const float lo = 0.5f - Models.FlumeHalf / 16, hi = 0.5f + Models.FlumeHalf / 16, at = Models.FlumeWaterAt / 16;
        int first = m.VertexCount;
        Top(lo, lo, hi, hi);
        if (Models.FlumeOpen(mask, 0)) Top(hi, lo, 1, hi);
        if (Models.FlumeOpen(mask, 1)) Top(0, lo, lo, hi);
        if (Models.FlumeOpen(mask, 4)) Top(lo, hi, hi, 1);
        if (Models.FlumeOpen(mask, 5)) Top(lo, 0, hi, lo);
        for (int i = first; i < m.VertexCount; i++) m.Tints[i] = code;
        first = m.VertexCount;
        if (Models.FlumeOpen(mask, 3)) Fall(0.39f, 0, 0.13f); // durch das Loch im Boden
        if (Models.FlumeOpen(mask, 2)) Fall(0.39f, at, 1.02f); // von der Rinne darüber
        for (int i = first; i < m.VertexCount; i++) m.Tints[i] = FlowFalling;

        void Top(float x0, float z0, float x1, float z1) =>
            AddQuad(m, [x + x0, y + at, z + z0, x + x0, y + at, z + z1, x + x1, y + at, z + z1, x + x1, y + at, z + z0],
                [x0, z0, x0, z1, x1, z1, x1, z0], 0, 1, 0, tile, false, 1, sky, block, false);

        void Fall(float a, float y0, float y1)
        {
            float b = 1 - a;
            ReadOnlySpan<(float X0, float Z0, float X1, float Z1, float Nx, float Nz)> sides = [(b, b, a, b, 0, 1), (a, a, b, a, 0, -1), (b, a, b, b, 1, 0), (a, b, a, a, -1, 0)];
            foreach (var s in sides)
                AddQuad(m, [x + s.X0, y + y0, z + s.Z0, x + s.X0, y + y1, z + s.Z0, x + s.X1, y + y1, z + s.Z1, x + s.X1, y + y0, z + s.Z1],
                    [0, 1 - y0, 0, 1 - y1, b - a, 1 - y1, b - a, 1 - y0], s.Nx, 0, s.Nz, tile, false, 0.8f, sky, block, false);
        }
    }

    /// <summary>
    /// Wasser auf dem Schüttbrett eines Schöpfrads und sein Fall in die Rinne, um die Mitte der Nabe (Blöcke); <paramref name="facing"/>:
    /// Blickrichtung des Ausgusses.
    /// </summary>
    public static MeshData ScoopTray(int facing, float sky, float block)
    {
        var m = new MeshData();
        int tile = BlockRegistry.Get(BlockIds.Water).TileTop, dir = PowerNet.FacingDir(facing);
        var (dx, dz) = Facings.Dir(facing);
        float code = 2.5f + MathF.Atan2(dz, dx) / (2 * MathF.PI);
        const float at = Models.ScoopTrayAt, lip = Models.ScoopLipAt + 0.1f, narrow = Models.ScoopLipWide, wide = Models.ScoopTrayWide, end = 8 + Models.FlumeWaterAt;
        Quad((0, 1, 0), (-wide, at, 1.1f), (-wide, at, 8), (wide, at, 8), (wide, at, 1.1f), code);
        Quad((0, 1, 0), (-narrow, at, 8), (-narrow, at, lip), (narrow, at, lip), (narrow, at, 8), code);
        Quad((0, 0, 1), (narrow, end, lip), (narrow, at, lip), (-narrow, at, lip), (-narrow, end, lip), FlowFalling);
        return m;

        void Quad((float, float, float) n, (float X, float Y, float Z) a, (float X, float Y, float Z) b, (float X, float Y, float Z) c, (float X, float Y, float Z) d, float tint)
        {
            int first = m.VertexCount;
            Span<float> corners = stackalloc float[12], uvs = stackalloc float[8];
            int i = 0;
            foreach (var p in (ReadOnlySpan<(float X, float Y, float Z)>)[a, b, c, d])
            {
                var (x, y, z) = Models.Turn(dir, p);
                (corners[i * 3], corners[i * 3 + 1], corners[i * 3 + 2]) = (x / 16, y / 16, z / 16);
                (uvs[i * 2], uvs[i * 2 + 1]) = (p.X / 16, tint == FlowFalling ? -p.Y / 16 : p.Z / 16);
                i++;
            }
            var (nx, ny, nz) = Models.Turn(dir, n);
            AddQuad(m, corners, uvs, nx, ny, nz, tile, false, ny > 0.5f ? 1 : 0.8f, sky, block, false);
            for (int v = first; v < m.VertexCount; v++) m.Tints[v] = tint;
        }
    }
}
