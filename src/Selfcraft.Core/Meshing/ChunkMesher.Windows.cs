using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Fenster je Epoche (Content/Handcraft/EpochWindows.cs): Leinen, Pergament und Horn leuchten von der anderen Seite durch, und was sie und Butzen an
// Tageslicht hereinlassen, ist gefärbt
public static partial class ChunkMesher
{
    /// <summary>So viel Licht der anderen Seite zeigt die Bespannung, und so wenig schattet ihre eigene Seite sie ab.</summary>
    private const float ShineThrough = 0.86f, ShineShade = 0.9f;

    /// <summary>Bespannung und Hornplatten ab der Ecke <paramref name="first"/>: Es gilt das hellere Licht beider Seiten.</summary>
    private static void ShineMembranes(MeshData m, int first, LightRegion region, int x, int y, int z)
    {
        var light = ModelLight(region, x, y, z);
        for (int i = first; i < m.VertexCount; i++)
        {
            if (!HandcraftPack.IsMembraneTile((int)m.Layers[i])) continue;
            var (sky, block) = light(m.Positions[i * 3] - x, m.Positions[i * 3 + 1] - y, m.Positions[i * 3 + 2] - z, -m.Normals[i * 3], -m.Normals[i * 3 + 1], -m.Normals[i * 3 + 2]);
            (sky, block) = (sky * ShineThrough, block * ShineThrough);
            if (sky <= m.SkyLight[i] && block <= m.BlockLight[i]) continue;
            m.SkyLight[i] = MathF.Max(m.SkyLight[i], sky);
            m.BlockLight[i] = MathF.Max(m.BlockLight[i], block);
            m.Shades[i] = MathF.Max(m.Shades[i], ShineShade);
        }
    }

    /// <summary>
    /// Wie <see cref="AddCoolShares"/> für das Himmelslicht: wie sehr es an dieser Ecke durch gefärbte Scheiben kam (<see cref="MeshData.Stain"/>).
    /// </summary>
    private static void AddStainShares(MeshData m, int first, LightRegion region, int x, int y, int z)
    {
        for (int v = first; v < m.VertexCount; v++)
        {
            if (m.SkyLight[v] <= 0) continue;
            float px = m.Positions[v * 3] + m.Normals[v * 3] * 0.5f - 0.5f, py = m.Positions[v * 3 + 1] + m.Normals[v * 3 + 1] * 0.5f - 0.5f, pz = m.Positions[v * 3 + 2] + m.Normals[v * 3 + 2] * 0.5f - 0.5f;
            int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py), z0 = (int)MathF.Floor(pz);
            float tx = px - x0, ty = py - y0, tz = pz - z0, part = 0, sum = 0;
            for (int c = 0; c < 8; c++)
            {
                int cx = c & 1, cy = (c >> 1) & 1, cz = c >> 2;
                float w = (cx == 1 ? tx : 1 - tx) * (cy == 1 ? ty : 1 - ty) * (cz == 1 ? tz : 1 - tz);
                if (w <= 1e-6f) continue;
                int i = I(x0 + cx, y0 + cy, z0 + cz);
                if (region.Sky[i] == 0 || region.OpacityAt(i) >= LightRegion.MaxLight) continue;
                w *= region.Sky[i];
                part += region.StainAt(i) * w;
                sum += w;
            }
            float share = sum < 1e-4f ? region.StainAt(I(x, y, z)) : part / sum;
            if (MathF.Abs(share) < 0.01f) continue;
            while (m.Stain.Count < v) m.Stain.Add(0);
            m.Stain.Add(share);
        }
    }
}
