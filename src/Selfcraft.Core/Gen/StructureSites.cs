using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Große Orte, die aus mehreren Bauwerken bestehen. Nur hinten anfügen: die Reihenfolge steckt in den Würfen.</summary>
public enum SiteKind : byte { Village, Graveyard, Bridge, Aqueduct }

/// <summary>Ein großer Ort: seine Teile sind gewöhnliche Bauwerke (<see cref="StructurePlan"/>), der Boden zuerst, damit die Häuser darauf gebaut werden.</summary>
public sealed class BuiltSite
{
    public SiteKind Kind { get; }
    public Epoch Epoch { get; }
    public IReadOnlyList<StructurePlan> Parts { get; }
    public int MinX { get; }
    public int MinZ { get; }
    public int MaxX { get; }
    public int MaxZ { get; }
    public int X => (MinX + MaxX) / 2;
    public int Z => (MinZ + MaxZ) / 2;

    internal BuiltSite(SiteKind kind, Epoch epoch, IReadOnlyList<StructurePlan> parts)
    {
        (Kind, Epoch, Parts) = (kind, epoch, parts);
        (MinX, MinZ, MaxX, MaxZ) = (parts.Min(p => p.MinX), parts.Min(p => p.MinZ), parts.Max(p => p.MaxX), parts.Max(p => p.MaxZ));
    }

    public bool Overlaps(int x0, int z0, int x1, int z1) => MaxX >= x0 && MinX <= x1 && MaxZ >= z0 && MinZ <= z1;
}

/// <summary>
/// Das grobe Raster der großen Orte (Dorfruine, Friedhof, Brücke, Aquädukt) über dem der einzelnen Bauwerke (<see cref="StructureGrid"/>): Die Welt ist in
/// Zellen von <see cref="CellSize"/> Blöcken geteilt, jede trägt höchstens einen Ort und behält ihn ganz in sich. Der Plan einer Zelle folgt allein aus der
/// Startzahl und dem Gelände und wird einmal gerechnet, wenn der erste Chunk nach ihm fragt: Es ist gleich, welcher das ist. Ein gewöhnliches Bauwerk, das in
/// einen Ort hineinragte, sucht sich eine andere Stelle seiner Zelle. Die Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public sealed class StructureSites
{
    public const int CellSize = 512;

    /// <summary>So weit bleiben große Orte vom Start weg (Blöcke), und so viel Rand lassen sie in ihrer Zelle.</summary>
    public const int SpawnClear = 240, Margin = 8;

    /// <summary>Anteil der Zellen, in denen nach einem Ort gesucht wird, und das Gewicht der Arten; passt eine nicht ins Gelände, kommt die nächste an die Reihe.</summary>
    public const double Share = 0.62;

    private static readonly double[] Weights = [0.34, 0.2, 0.24, 0.22];

    private readonly TerrainGenerator _gen;
    private readonly ConcurrentDictionary<(int, int), Lazy<BuiltSite?>> _cells = new();

    internal StructureSites(TerrainGenerator gen) => _gen = gen;

    /// <summary>Nur diese Arten (für Tests und Probeläufe); null: alle.</summary>
    internal IReadOnlyList<SiteKind>? Only { get; init; }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

    public BuiltSite? SiteOfCell(int cx, int cz) =>
        _cells.GetOrAdd((cx, cz), k => new Lazy<BuiltSite?>(() => Compute(k.Item1, k.Item2))).Value;

    /// <summary>Alle Orte, deren Umriss das Rechteck berührt.</summary>
    public IEnumerable<BuiltSite> SitesIn(int x0, int z0, int x1, int z1)
    {
        for (int cz = FloorDiv(z0, CellSize); cz <= FloorDiv(z1, CellSize); cz++)
        for (int cx = FloorDiv(x0, CellSize); cx <= FloorDiv(x1, CellSize); cx++)
            if (SiteOfCell(cx, cz) is { } s && s.Overlaps(x0, z0, x1, z1)) yield return s;
    }

    /// <summary>Hängt an, welche Teile großer Orte das Rechteck berühren, in Baureihenfolge.</summary>
    internal void PartsIn(int x0, int z0, int x1, int z1, List<StructurePlan> into)
    {
        for (int cz = FloorDiv(z0, CellSize); cz <= FloorDiv(z1, CellSize); cz++)
        for (int cx = FloorDiv(x0, CellSize); cx <= FloorDiv(x1, CellSize); cx++)
            if (SiteOfCell(cx, cz) is { } s && s.Overlaps(x0, z0, x1, z1))
                foreach (var p in s.Parts)
                    if (p.Overlaps(x0, z0, x1, z1)) into.Add(p);
    }

    /// <summary>Berührt das Rechteck einen Teil eines großen Orts?</summary>
    internal bool Taken(int x0, int z0, int x1, int z1)
    {
        foreach (var s in SitesIn(x0, z0, x1, z1))
            foreach (var p in s.Parts)
                if (p.Overlaps(x0, z0, x1, z1)) return true;
        return false;
    }

    private BuiltSite? Compute(int cx, int cz)
    {
        var search = new SiteSearch(_gen, cx, cz);
        if (search.Distance + CellSize < SpawnClear || search.Roll(1) >= Share) return null;
        var left = Weights.Select((w, i) => Only is null || Only.Contains((SiteKind)i) ? w : 0).ToArray();
        for (int turn = 0; turn < Weights.Length; turn++)
        {
            double pick = search.Roll(10 + turn) * left.Sum();
            if (left.Sum() <= 0) return null;
            int kind = 0;
            while (kind < left.Length - 1 && (left[kind] == 0 || (pick -= left[kind]) >= 0)) kind++;
            if (left[kind] == 0) return null;
            left[kind] = 0;
            var parts = (SiteKind)kind switch
            {
                SiteKind.Village => VillageStructures.Place(search),
                SiteKind.Graveyard => GraveyardStructures.Place(search),
                SiteKind.Bridge => BridgeStructures.Place(search),
                _ => AqueductStructures.Place(search),
            };
            if (parts is { Count: > 0 } && parts.All(p => search.Open(p.X, p.Z))) return new BuiltSite((SiteKind)kind, search.Epoch, parts);
        }
        return null;
    }
}

/// <summary>Womit ein großer Ort seinen Platz in der Zelle sucht: ortsgebundene Würfe, Gelände und die Grenzen der Zelle.</summary>
internal sealed class SiteSearch
{
    public readonly TerrainGenerator Gen;
    public readonly int X0, Z0;
    private readonly int _cx, _cz;
    private readonly long _salt;

    /// <summary>Abstand der Zellenmitte zum Start.</summary>
    public readonly double Distance;

    /// <summary>Aus welcher Zeit der Ort stammt: wie bei den Bauwerken nach dem Abstand zum Start, aber nie Steinzeit und nie Industrie.</summary>
    public readonly Epoch Epoch;

    public SiteSearch(TerrainGenerator gen, int cx, int cz)
    {
        (Gen, _cx, _cz, _salt) = (gen, cx, cz, gen.Seed ^ 0x3D0F5);
        (X0, Z0) = (cx * StructureSites.CellSize, cz * StructureSites.CellSize);
        double dx = X0 + StructureSites.CellSize / 2.0 - WorldConstants.WorldCenter, dz = Z0 + StructureSites.CellSize / 2.0 - WorldConstants.WorldCenter;
        Distance = System.Math.Sqrt(dx * dx + dz * dz);
        double pos = StructureGrid.EpochPosition(Distance, Roll(3)) + (Roll(2) - 0.5) * 1.2;
        Epoch = (Epoch)System.Math.Clamp((int)System.Math.Floor(pos), (int)Epoch.Copper, (int)Epoch.Mechanics);
    }

    public double Roll(int salt) => Hashing.Unit(_salt, _cx, salt, _cz);

    /// <summary>Weder zwischen Felsnadeln noch im großen Sumpf; Überhänge weichen den Bauwerken selbst aus. Nicht in einen Einsturztrichter.</summary>
    public bool Open(int x, int z) => !Gen.NeedlesAt(x, z) && Gen.MarshAt(x, z) <= 0.5 && !Gen.SinkholeNear(x, z, TerrainGenerator.SinkSites);

    /// <summary>Ganze Zahl von <paramref name="from"/> bis <paramref name="to"/>, beide eingeschlossen.</summary>
    public int Pick(int salt, int from, int to) => from + (int)(Roll(salt) * (to - from + 1));

    public long Seed(int salt) => Hashing.Hash(_salt, _cx, salt, _cz).GetHashCode();

    /// <summary>Liegt das Rechteck in der Zelle und in der Welt und weit genug vom Start?</summary>
    public bool Free(int x0, int z0, int x1, int z1)
    {
        const int m = StructureSites.Margin, size = StructureSites.CellSize;
        if (x0 < X0 + m || z0 < Z0 + m || x1 > X0 + size - 1 - m || z1 > Z0 + size - 1 - m || !Gen.InWorld(x0, z0) || !Gen.InWorld(x1, z1)) return false;
        double c = WorldConstants.WorldCenter;
        double dx = System.Math.Max(0, System.Math.Max(x0 - c, c - x1)), dz = System.Math.Max(0, System.Math.Max(z0 - c, c - z1));
        return dx * dx + dz * dz >= (double)StructureSites.SpawnClear * StructureSites.SpawnClear;
    }

    /// <summary>
    /// Höhe des Bodens, wenn ein Quadrat mit diesem Halbmesser trocken liegt und nicht steiler ist als <paramref name="slope"/>, sonst null (wie bei den
    /// gewöhnlichen Bauwerken: kein Bach, kein See, kein Sumpf).
    /// </summary>
    public int? Level(int x, int z, int radius, int slope, int steps = 2)
    {
        var heights = new List<int>((2 * steps + 1) * (2 * steps + 1));
        for (int j = -steps; j <= steps; j++)
        for (int i = -steps; i <= steps; i++)
        {
            if (!Open(x + i * radius / steps, z + j * radius / steps)) return null;
            var g = Gen.GroundWithoutLakes(x + i * radius / steps, z + j * radius / steps);
            if (g.Flooded) return null;
            heights.Add(g.Height);
        }
        heights.Sort();
        int mid = heights[heights.Count / 2];
        if (heights[0] <= WorldConstants.SeaLevel + 1 || heights[^1] - heights[0] > slope) return null;
        if (Gen.RiverAt(x, z).Edge < radius * 3 / 2 + 6 || Gen.IsSwamp(x, z, mid)) return null;
        return Gen.LakesNear(x, z, radius * 3 / 2).Count > 0 ? null : mid;
    }

    public StructurePlan Part(StructureDef def, int x, int z, int groundY, int rotation, int salt) => StructurePlan.At(Gen, def, x, z, groundY, rotation, Seed(salt));
}
