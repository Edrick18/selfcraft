using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class ChunkMesher
{
    /// <summary>
    /// Licht für Dächer. Die Oberseite liegt einen halben Block von der dunklen Stube entfernt; sie nimmt ihr Licht darum einen Block höher,
    /// sonst zögen sich dunkle Streifen über das Dach. Alles andere wie bei jedem Modell.
    /// </summary>
    private static Models.LightAt RoofLight(LightRegion region, int x, int y, int z)
    {
        var light = ModelLight(region, x, y, z);
        return (lx, ly, lz, nx, ny, nz) => ny > 0.1f ? light(lx, ly + 0.5f, lz, 0, 1, 0) : light(lx, ly, lz, nx, ny, nz);
    }
}
