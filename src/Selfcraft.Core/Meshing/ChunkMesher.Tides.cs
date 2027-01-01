using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Ebbe und Flut (Tides): Die Ecken der Meeresfläche tragen, wie stark sie hier wirken; gesenkt werden sie erst vom Shader. So bleibt jedes Netz, wie es ist
public static partial class ChunkMesher
{
    /// <summary>Gehört dieses Wasser zum Meer, das sinkt und steigt? Nur die obersten Blöcke, und nur, wo darüber keines mehr steht.</summary>
    private static bool IsTidal(ushort[] blocks, int x, int y, int z, ushort id, int worldY)
    {
        if (worldY is < Tides.Lowest or > WorldConstants.SeaLevel || !Waters.Ebbs(id)) return false;
        for (int k = 1; worldY + k <= WorldConstants.SeaLevel + 1 && BlockRegistry.IsLiquid(blocks[I(x, y + k, z)]); k++)
            if (worldY + k > WorldConstants.SeaLevel) return false;
        return true;
    }

    /// <summary>Schreibt den Ecken ab <paramref name="first"/> ins Fach „Färbung“, wie das Meer hier geht.</summary>
    private static void MarkTide(MeshData m, int first, in TideCorners corners, bool film = false)
    {
        for (int i = first; i < m.VertexCount; i++)
        {
            var (share, mean) = corners.At(m.Positions[i * 3], m.Positions[i * 3 + 2]);
            m.Tints[i] = Tides.CodeOf(share, mean, film);
        }
    }

    /// <summary>
    /// Die Fläche unter einer Decke (Überhang, Steg, Höhle am Meer): Sonst fehlt sie dort, weil sie an der Decke anliegt, und bei Ebbe sähe man durch das
    /// Wasser hindurch. Ihr Licht kommt aus dem Wasser selbst, in der Decke ist keines.
    /// </summary>
    private static void AddHiddenTop(MeshData m, LightRegion region, int x, int y, int z, ChunkPos pos, in TideCorners corners)
    {
        int first = m.VertexCount;
        AddFace(m, region, x, y, z, 0, BlockRegistry.Get(BlockIds.Water), liquidTop: true, pos: pos);
        var (sky, block) = ModelLight(region, x, y, z)(0.5f, 0, 0.5f, 0, 1, 0);
        for (int i = first; i < m.VertexCount; i++) (m.SkyLight[i], m.BlockLight[i]) = (sky, block);
        MarkTide(m, first, corners);
    }

    /// <summary>So hoch liegt der nasse Glanz über dem Grund, den die Ebbe freilegt.</summary>
    private const float FilmLift = 0.012f;

    /// <summary>Nasser Grund: eine dünne Haut dicht über dem Boden, die der Shader nur zeigt, wenn das Wasser darunter gesunken ist.</summary>
    private static void AddFilm(MeshData m, LightRegion region, int x, int y, int z, ChunkPos pos, in TideCorners corners)
    {
        int first = m.VertexCount;
        AddFace(m, region, x, y, z, 0, BlockRegistry.Get(BlockIds.Water), liquidTop: false, pos: pos, tops: (FilmLift, FilmLift, FilmLift, FilmLift));
        MarkTide(m, first, corners, film: true);
    }
}
