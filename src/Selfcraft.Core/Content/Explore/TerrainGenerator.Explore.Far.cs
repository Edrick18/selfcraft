using System.Collections.Concurrent;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Händlerlager und die Reste an den Schächten der Anlagen in der Ferne, solange dort noch niemand war.</summary>
public sealed partial class TerrainGenerator
{
    private readonly ConcurrentDictionary<ExploreSite, IReadOnlyList<(int X, int Z, BuiltCell[] Cells)>> _farShafts = new();

    /// <summary>So weit reicht das, was oben an einem Schacht steht, vom Eingang.</summary>
    private const int FarRemains = 16;

    private IEnumerable<(int X, int Z, BuiltCell[] Cells)> FarCampsAndShafts(int x0, int z0, int x1, int z1)
    {
        for (int cz = FloorDiv(z0, CampCell); cz <= FloorDiv(z1, CampCell); cz++)
        for (int cx = FloorDiv(x0, CampCell); cx <= FloorDiv(x1, CampCell); cx++)
            if (TradeCampOfCell(cx, cz) is { } camp && camp.Plan.Overlaps(x0, z0, x1, z1))
                foreach (var part in FarWork(camp.Plan)) yield return part;
        if (!Exploring || MeanTemperature is null) yield break; // wie beim Bauen
        for (int cz = FloorDiv(z0, SiteCell); cz <= FloorDiv(z1, SiteCell); cz++)
        for (int cx = FloorDiv(x0, SiteCell); cx <= FloorDiv(x1, SiteCell); cx++)
            foreach (var site in new[] { SiteOfCell(cx, cz), WorksOfCell(cx, cz) })
            {
                if (site?.Entrance is not { } way || way.X + FarRemains < x0 || way.X - FarRemains > x1 || way.Z + FarRemains < z0 || way.Z - FarRemains > z1) continue;
                foreach (var part in _farShafts.GetOrAdd(site, s => FarCellsOf(Above(s)))) yield return part;
            }
    }

    /// <summary>Was vom Schacht über dem Boden und an der Oberfläche zu sehen ist.</summary>
    private Dictionary<BlockPos, ushort> Above(ExploreSite site)
    {
        var blocks = new Dictionary<BlockPos, ushort>();
        foreach (var (p, id) in site.Shaft)
            if (p.Y >= site.Entrance!.Value.Y - 4) blocks[p] = id;
        return blocks;
    }
}
