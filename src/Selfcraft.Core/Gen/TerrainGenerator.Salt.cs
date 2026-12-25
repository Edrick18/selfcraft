using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Salzlager: flache Linse aus Steinsalz um (<see cref="X"/>, <see cref="Y"/>, <see cref="Z"/>) mit halber Breite <see cref="RadiusH"/> und
/// halber Dicke <see cref="RadiusV"/>. <see cref="Open"/>: Es liegt als weiße Fläche offen am Boden, ein eingetrockneter Salzsee.
/// </summary>
public readonly record struct SaltBed(int X, int Y, int Z, double RadiusH, double RadiusV, bool Open);

/// <summary>
/// Vorrat (Bronzezeit): Steinsalz. Wie die Quarzgänge kommen die Lager ganz zuletzt, mit eigenen Zufallszahlen, und ersetzen nur gewöhnliches
/// Gestein; nur die offenen Lager in Savanne und Wüste ersetzen den Boden, was dort wuchs, geht ein. Alles andere bleibt Block für Block, wie es
/// war. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Je Feld dieser Kantenlänge höchstens ein Lager; in so vielen Feldern gibt es eines (mal Erzmenge der Welt), in trockenem Land öfter.</summary>
    private const int SaltCell = 192;
    private const double SaltShare = 0.5, DrySaltShare = 0.85;

    /// <summary>Anteil der Lager in trockenem Land, die offen liegen, wenn sich in ihrem Feld eine ebene Stelle findet.</summary>
    private const double OpenShare = 0.75;

    /// <summary>So viele Blöcke unter der Oberfläche liegt die Mitte eines verschütteten Lagers.</summary>
    public const int SaltShallow = 8, SaltDeep = 20;

    /// <summary>Weiter als so viele Blöcke reicht kein Lager zur Seite.</summary>
    public const int SaltReach = 22;

    /// <summary>Offene Lager: höchstens so viele Blöcke Höhenunterschied darin, und so dick ist die Salzschicht in der Mitte.</summary>
    private const int OpenSlope = 3, OpenDepth = 3;

    /// <summary>So viele Blöcke bleibt die Mitte eines offenen Lagers von einer waagerechten Chunk-Grenze weg (<see cref="PlaceOpenSalt"/>).</summary>
    private const int OpenMargin = 6;

    /// <summary>Salzlager erzeugen? Nur Tests schalten sie aus, um zu vergleichen, was sie verändern.</summary>
    public bool SaltBeds { get; init; } = true;

    /// <summary>Das Lager je Feld, einmal gerechnet: Wo es liegt, hängt an Höhe, Gestein und Klima der Stelle.</summary>
    private readonly ConcurrentDictionary<(int, int), SaltBed?> _saltCells = new();

    /// <summary>Salzlager, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<SaltBed> SaltBedsNear(int x, int z, int radius)
    {
        for (int cz = FloorDiv(z - radius, SaltCell); cz <= FloorDiv(z + radius, SaltCell); cz++)
        for (int cx = FloorDiv(x - radius, SaltCell); cx <= FloorDiv(x + radius, SaltCell); cx++)
            if (_saltCells.GetOrAdd((cx, cz), SaltBedIn) is { } bed && System.Math.Abs(bed.X - x) <= radius && System.Math.Abs(bed.Z - z) <= radius)
                yield return bed;
    }

    private SaltBed? SaltBedIn((int X, int Z) cell)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9201, cell.X, k, cell.Z);
        (int X, int Z) Spot(int n) => (cell.X * SaltCell + (int)(Roll(10 + n * 2) * SaltCell), cell.Z * SaltCell + (int)(Roll(11 + n * 2) * SaltCell));
        bool Dry((int X, int Z) at) => MeanTemperature is not null && ZoneAt(at.X, at.Z) is ClimateZone.Savanna or ClimateZone.Desert;

        var first = Spot(0);
        bool dry = Dry(first);
        if (Roll(0) >= (dry ? DrySaltShare : SaltShare) * Options.OreRate) return null;
        double wide = 10 + Roll(1) * 7, thick = 1.6 + Roll(2) * 1.4;
        if (dry && Roll(3) < OpenShare)
        {
            // die ebenste von mehreren Stellen: Ein Salzsee trocknet nicht am Hang
            (int Slope, SaltBed Bed)? best = null;
            for (int n = 0; n < 8; n++)
            {
                var at = Spot(n);
                int height = SurfaceHeight(at.X, at.Z);
                if ((height & S - 1) is < OpenMargin or >= S - OpenMargin) continue;
                if (Slope(at.X, at.Z, wide) is { } slope && slope <= OpenSlope && (best is null || slope < best.Value.Slope) && Dry(at))
                    best = (slope, new SaltBed(at.X, height, at.Z, wide, thick, true));
            }
            if (best is { } flat) return flat.Bed;
        }
        for (int n = 0; n < 3; n++)
        {
            var at = Spot(n);
            var ground = GroundAt(at.X, at.Z);
            if (ground.Flooded || ProvinceAt(at.X, at.Z, ground.Height) != Province.Sediment) continue; // unter Land, zwischen den Schichten
            int depth = SaltShallow + (int)(Roll(4) * (SaltDeep - SaltShallow + 1));
            return new SaltBed(at.X, System.Math.Max(8, ground.Height - depth), at.Z, wide, thick, false);
        }
        return null;
    }

    /// <summary>Höhenunterschied im Umkreis; null, wenn dort irgendwo Wasser steht.</summary>
    private int? Slope(int x, int z, double radius)
    {
        int low = int.MaxValue, high = int.MinValue;
        for (int k = 0; k <= 16; k++)
        {
            double a = k * System.Math.PI / 4, r = k == 0 ? 0 : k <= 8 ? radius * 0.5 : radius * 1.1;
            var g = GroundAt(x + (int)(System.Math.Cos(a) * r), z + (int)(System.Math.Sin(a) * r));
            if (g.Flooded) return null;
            low = System.Math.Min(low, g.Height);
            high = System.Math.Max(high, g.Height);
        }
        return high - low;
    }

    /// <summary>
    /// Lage im Umriss des Lagers: 0 in der Mitte, 1 am Rand (ausgefranst), mehr außerhalb.
    /// </summary>
    private double SaltEdge(in SaltBed b, int x, int z)
    {
        double dx = x - b.X, dz = z - b.Z, r = (dx * dx + dz * dz) / (b.RadiusH * b.RadiusH);
        return r >= 1.5 ? r : r + _form.At(x, z, 11, 241) * 0.45 + _form.At(x, z, 4, 242) * 0.12;
    }

    /// <summary>
    /// Gehört diese Stelle zum Lager? <paramref name="surface"/> ist der oberste feste Block der Säule (nur für offene Lager). Welcher Block
    /// dort liegt, prüft der Aufrufer.
    /// </summary>
    public bool InSaltBed(in SaltBed b, int x, int y, int z, int surface)
    {
        if (System.Math.Abs(y - b.Y) > 12) return false;
        double r = SaltEdge(b, x, z);
        if (r >= 1) return false;
        if (b.Open) return y <= surface && y > surface - 1 - (int)((OpenDepth - 1) * (1 - r) + 0.5);
        return System.Math.Abs(y - b.Y - _form.At(x, z, 27, 243) * 2) <= b.RadiusV * System.Math.Sqrt(1 - r);
    }

    private void PlaceSalt(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!SaltBeds || y0 > ground.Highest) return;
        foreach (var bed in SaltBedsNear(x0 + S / 2, z0 + S / 2, S / 2 + SaltReach))
        {
            if (bed.Y + 13 < y0 || bed.Y - 13 >= y0 + S) continue;
            for (int lz = System.Math.Max(0, bed.Z - SaltReach - z0); lz <= System.Math.Min(S - 1, bed.Z + SaltReach - z0); lz++)
            for (int lx = System.Math.Max(0, bed.X - SaltReach - x0); lx <= System.Math.Min(S - 1, bed.X + SaltReach - x0); lx++)
            {
                if (bed.Open) PlaceOpenSalt(chunk, bed, lx, lz, x0, y0, z0, ground[lx, lz]);
                else
                    for (int y = System.Math.Max(y0, bed.Y - 6); y <= System.Math.Min(y0 + S - 1, bed.Y + 6); y++)
                        if (BlockRegistry.IsRock(chunk.Get(lx, y - y0, lz)) && InSaltBed(bed, x0 + lx, y, z0 + lz, 0)) chunk.Set(lx, y - y0, lz, Larder.RockSalt);
            }
        }
    }

    /// <summary>
    /// Eine Säule des offenen Lagers. Der oberste Block wird nur zu Salz, wo nichts Festes darauf steht (Baum, Kaktus, Findling); Gras und Kraut
    /// darauf verschwinden. Liegt er ganz oben im Chunk, bleibt er, wie er ist: Was darüber steht, gehört zum nächsten (<see cref="SaltBedIn"/> meidet
    /// solche Höhen).
    /// </summary>
    private void PlaceOpenSalt(Chunk chunk, in SaltBed bed, int lx, int lz, int x0, int y0, int z0, Ground ground)
    {
        int h = ground.Height;
        if (ground.Flooded || h < y0 || h - OpenDepth >= y0 + S || !InSaltBed(bed, x0 + lx, h, z0 + lz, h)) return;
        int top = h - y0;
        if (top < S - 2 && Bare(chunk, lx, top + 1, lz) && Holds(chunk.Get(lx, top, lz)))
        {
            chunk.Set(lx, top, lz, Larder.RockSalt);
            for (int ly = top + 1; ly <= top + 2; ly++)
                if (BlockRegistry.Get(chunk.Get(lx, ly, lz)).Render == RenderKind.Plant) chunk.Set(lx, ly, lz, BlockIds.Air);
        }
        for (int y = h - 1; y > h - OpenDepth - 1; y--)
            if (y >= y0 && y < y0 + S && InSaltBed(bed, x0 + lx, y, z0 + lz, h) && Holds(chunk.Get(lx, y - y0, lz))) chunk.Set(lx, y - y0, lz, Larder.RockSalt);

        // Fels oder Erde, Sand, Kies
        static bool Holds(ushort id) => BlockRegistry.IsRock(id) || BlockRegistry.Get(id) is { Render: RenderKind.Opaque, Material: BlockMaterial.Soil };

        static bool Bare(Chunk chunk, int x, int y, int z)
        {
            ushort above = chunk.Get(x, y, z);
            return above == BlockIds.Air || BlockRegistry.IsLoose(above) || BlockRegistry.Get(above).Render == RenderKind.Plant;
        }
    }
}
