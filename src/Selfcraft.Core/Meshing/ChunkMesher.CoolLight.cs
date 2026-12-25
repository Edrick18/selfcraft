using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Kühles Licht: Leuchtpilze und Glühwürmchen färben die Wände blaugrün statt fackelwarm. Elektrisches Licht: warm, aber ohne Flackern
public static partial class ChunkMesher
{
    /// <summary>
    /// Gibt den Ecken ab <paramref name="first"/>, die zum Block (x, y, z) gehören, ihren Anteil kühlen Lichts (<see cref="MeshData.Cool"/>).
    /// Läuft nur, wo Licht solcher Leuchter den Chunk erreicht. Der Anteil einer Ecke hängt allein an ihrer Stelle und den Feldern vor
    /// ihr, die der Ausschnitt mit genauem Licht enthält; deshalb rechnen zwei Chunks an ihrer Grenze dasselbe.
    /// </summary>
    private static void AddCoolShares(MeshData m, int first, LightRegion region, int x, int y, int z) =>
        AddShares(m, m.Cool, region.Cool, BlockIds.IsCaveGlow(region.Blocks[I(x, y, z)]), first, region, x, y, z);

    /// <summary>
    /// Ebenso der Anteil elektrischen Lichts (<see cref="MeshData.Steady"/>). Die leuchtenden Teile von Strom-Blöcken sind auch dann
    /// ruhig, wenn sie selbst kein Licht abgeben (Ladelampen des Akkus).
    /// </summary>
    private static void AddSteadyShares(MeshData m, int first, LightRegion region, int x, int y, int z) =>
        AddShares(m, m.Steady, region.Steady, Electrics.Is(region.Blocks[I(x, y, z)]), first, region, x, y, z);

    private static void AddShares(MeshData m, List<float> shares, byte[]? tone, bool glower, int first, LightRegion region, int x, int y, int z)
    {
        for (int i = first; i < m.VertexCount; i++)
        {
            float block = m.BlockLight[i];
            if (block <= 0) continue;
            // Volles Blocklicht haben die Teile, die selbst leuchten: Hüte und Tropfen kühl, Glut und Flammen warm
            float share = block >= 1 ? glower ? 1 : 0 : tone is null ? 0 : ShareAt(region, tone, m, i, I(x, y, z));
            if (share <= 0) continue;
            while (shares.Count < i) shares.Add(0);
            shares.Add(share);
        }
    }

    /// <summary>
    /// Anteil dieses Lichts (<paramref name="tone"/>) an der Ecke <paramref name="v"/>: Mittel der acht nächsten Felder einen halben Block vor ihr nach Abstand,
    /// gewichtet mit ihrem Blocklicht. An den Ecken voller Blöcke sind das genau die vier Felder, aus denen auch ihr Licht kommt.
    /// Sind sie alle dicht oder dunkel, gilt das Feld des Blocks selbst (<paramref name="own"/>).
    /// </summary>
    private static float ShareAt(LightRegion region, byte[] tone, MeshData m, int v, int own)
    {
        // Mitten der Felder liegen bei ganzen Zahlen
        float px = m.Positions[v * 3] + m.Normals[v * 3] * 0.5f - 0.5f;
        float py = m.Positions[v * 3 + 1] + m.Normals[v * 3 + 1] * 0.5f - 0.5f;
        float pz = m.Positions[v * 3 + 2] + m.Normals[v * 3 + 2] * 0.5f - 0.5f;
        int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py), z0 = (int)MathF.Floor(pz);
        float tx = px - x0, ty = py - y0, tz = pz - z0, part = 0, sum = 0;
        for (int c = 0; c < 8; c++)
        {
            int cx = c & 1, cy = (c >> 1) & 1, cz = c >> 2;
            float w = (cx == 1 ? tx : 1 - tx) * (cy == 1 ? ty : 1 - ty) * (cz == 1 ? tz : 1 - tz);
            if (w <= 1e-6f) continue;
            int i = I(x0 + cx, y0 + cy, z0 + cz);
            if (region.Block[i] == 0 || region.OpacityAt(i) >= LightRegion.MaxLight) continue;
            w *= region.Block[i];
            part += tone[i] * w;
            sum += w;
        }
        return (sum < 1e-4f ? tone[own] : part / sum) / 255f;
    }
}
