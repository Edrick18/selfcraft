using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten: Fachwerk im Flächenbau.</summary>
public static partial class ChunkMesher
{
    /// <summary>
    /// Fachwerk ist ein voller Block, dessen sichtbare Seiten aus Balken und Gefach gebaut sind (<see cref="Models.TimberSide"/>). Licht und Eckschatten kommen von der ebenen
    /// Seite, die ein gewöhnlicher Würfel hier hätte, weich über die Fläche verteilt: So passt die Wand zu ihren Nachbarn.
    /// </summary>
    private static void AddTimber(MeshData m, LightRegion region, int x, int y, int z, BlockDef def, ChunkPos pos)
    {
        var near = Near(region.Blocks, x, y, z);
        var parts = new List<ModelBox>(16);
        for (int f = 0; f < 6; f++)
        {
            var face = Faces[f];
            if (BlockRegistry.Hides(near(face.Nx, face.Ny, face.Nz))) continue;
            var flat = new MeshData();
            AddFace(flat, region, x, y, z, f, def, liquidTop: false, pos: pos);
            // Wert der ebenen Seite an einem Punkt (Blöcke ab der Ecke des Blocks), zwischen ihren vier Ecken
            float At(List<float> values, float lx, float ly, float lz)
            {
                float sum = 0;
                for (int c = 0; c < 4; c++)
                {
                    float w = 1;
                    if (face.Nx == 0) w *= Share(flat.Positions[c * 3] - x, lx);
                    if (face.Ny == 0) w *= Share(flat.Positions[c * 3 + 1] - y, ly);
                    if (face.Nz == 0) w *= Share(flat.Positions[c * 3 + 2] - z, lz);
                    sum += w * values[c];
                }
                return sum;
            }

            parts.Clear();
            Models.TimberSide(parts, def.Id, face.Nx, face.Ny, face.Nz, near, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
            int first = m.VertexCount;
            Models.Emit(m, parts, x, y, z, (lx, ly, lz, _, _, _) => (At(flat.SkyLight, lx, ly, lz), At(flat.BlockLight, lx, ly, lz)));
            for (int i = first; i < m.VertexCount; i++)
                m.Shades[i] *= At(flat.Shades, m.Positions[i * 3] - x, m.Positions[i * 3 + 1] - y, m.Positions[i * 3 + 2] - z) / face.Shade;
        }
    }

    /// <summary>Anteil einer Ecke (0 oder 1) an einem Punkt zwischen 0 und 1.</summary>
    private static float Share(float corner, float at)
    {
        at = System.Math.Clamp(at, 0, 1);
        return corner > 0.5f ? at : 1 - at;
    }
}
