using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Ein Torflager: flache Scheibe unter der Oberfläche um (<see cref="X"/>, <see cref="Z"/>), <see cref="Y"/> ist der Boden dort, <see cref="Thick"/> die Dicke in der Mitte.</summary>
public readonly record struct PeatBed(int X, int Y, int Z, double Radius, double Thick);

/// <summary>
/// Torf in Senken, am Sumpf und in feuchten, kühlen bis milden Gegenden. Vorbild Vintage Story (<c>worldgen/deposits/soil/peat.json</c>): Scheiben, die der
/// Oberfläche folgen, Halbmesser 13 ± 6, gut drei Blöcke dick, 0,05 je Chunk, Regen ab der Hälfte, 1 bis 18 °C, nur auf fast ebenem Boden. Vorläufig von Claude: Im
/// Sumpf gibt es dreimal so viele, im großen Sumpf liegt fast in jedem Feld ein großes, und aus mehreren Stellen eines Felds gewinnt die tiefste Senke, denn dort steht im echten Leben das Wasser, unter dem Pflanzen
/// zu Torf werden. Der Torf kommt ganz zuletzt, mit eigenen Zufallszahlen, und ersetzt nur Gras und Erde: Alles andere bleibt Block für Block, wie es war.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Je Feld dieser Kantenlänge höchstens ein Lager; in so vielen Feldern gibt es eines, im Sumpf öfter.</summary>
    private const int PeatCell = 64;
    private const double PeatShare = 0.2, SwampPeatShare = 0.6, MarshPeatShare = 0.95;

    /// <summary>Regen (0–1) und Jahresmittel, bei denen Torf entsteht.</summary>
    public const double PeatMinRain = 0.5, PeatMinTemperature = 1, PeatMaxTemperature = 18;

    /// <summary>Weiter als so viele Blöcke reicht kein Lager zur Seite.</summary>
    public const int PeatReach = 24;

    /// <summary>So viele Blöcke höher oder tiefer als seine Mitte darf der Boden im Lager liegen, und so dick wird es höchstens: Darunter bleibt immer Erde.</summary>
    private const int PeatRise = 4, PeatDeepest = 3;

    /// <summary>In Fernlandkacheln mit Zellen ab dieser Breite steht kein Torf: Eine Zelle wäre größer als das Lager.</summary>
    private const int PeatFarCell = 32;

    /// <summary>Torf erzeugen? Nur Tests schalten ihn aus, um zu vergleichen, was er verändert.</summary>
    public bool PeatBeds { get; init; } = true;

    /// <summary>Das Lager je Feld, einmal gerechnet: Wo es liegt, hängt an Höhe und Klima der Stelle.</summary>
    private readonly ConcurrentDictionary<(int, int), PeatBed?> _peatCells = new();

    /// <summary>Torflager, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<PeatBed> PeatBedsNear(int x, int z, int radius)
    {
        for (int cz = FloorDiv(z - radius, PeatCell); cz <= FloorDiv(z + radius, PeatCell); cz++)
        for (int cx = FloorDiv(x - radius, PeatCell); cx <= FloorDiv(x + radius, PeatCell); cx++)
            if (_peatCells.GetOrAdd((cx, cz), PeatBedIn) is { } bed && System.Math.Abs(bed.X - x) <= radius && System.Math.Abs(bed.Z - z) <= radius)
                yield return bed;
    }

    private PeatBed? PeatBedIn((int X, int Z) cell)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9301, cell.X, k, cell.Z);
        double chance = Roll(0);
        if (MeanTemperature is null || chance >= MarshPeatShare) return null;
        (double Low, PeatBed Bed)? best = null;
        for (int n = 0; n < 4; n++)
        {
            int x = cell.X * PeatCell + (int)(Roll(10 + n * 2) * PeatCell), z = cell.Z * PeatCell + (int)(Roll(11 + n * 2) * PeatCell);
            bool marsh = MarshAt(x, z) > 0.5;
            if (!marsh && chance >= SwampPeatShare) continue;
            // Das Klima zuerst: Es ist schneller gerechnet als der Boden
            if (MeanTemperature(x, z) is < PeatMinTemperature or > PeatMaxTemperature || BaseMoisture(x, z) < -0.7) continue;
            var g = GroundAt(x, z);
            bool swamp = !g.Flooded && IsSwamp(x, z, g.Height);
            if (!swamp && chance >= PeatShare || !HoldsPeat(x, z, g, DropAt(x, z, g.Height))) continue;
            if (PeatHollow(x, z, g.Height) is { } low && (best is null || low > best.Value.Low))
                best = (low, new PeatBed(x, g.Height, z, marsh ? 14 + Roll(1) * 5 : 7 + Roll(1) * 12, 2.3 + Roll(2) * 2));
        }
        return best?.Bed;
    }

    /// <summary>Wie viel höher das Land ringsum im Mittel liegt (Blöcke); null, wo es zu bergig für ein Lager ist.</summary>
    private double? PeatHollow(int x, int z, int height)
    {
        double sum = 0;
        int level = 0;
        for (int k = 0; k < 8; k++)
        {
            double a = k * System.Math.PI / 4, r = k % 2 == 0 ? 8 : 16;
            int rise = SurfaceHeight(x + (int)(System.Math.Cos(a) * r), z + (int)(System.Math.Sin(a) * r)) - height;
            if (System.Math.Abs(rise) <= PeatRise) level++;
            sum += System.Math.Clamp(rise, -8, 8);
        }
        return level >= 5 ? sum / 8 : null;
    }

    /// <summary>
    /// Kann in dieser Säule Torf liegen? Auf fast ebenem Boden über Wasser, unter Gras (nicht unter den seltenen reichen Flecken), wo es feucht und mild genug ist, unterhalb
    /// von Firn und Schneeflecken; nicht an Stelle von Ton.
    /// </summary>
    private bool HoldsPeat(int x, int z, in Ground g, int drop)
    {
        int h = g.Height;
        if (g.Flooded || drop > 1 || h < Sea || MeanTemperature is null || Rain(x, z, h) / 255 < PeatMinRain) return false;
        if (Zone(x, z).Mean is var mean && (mean < PeatMinTemperature || mean > PeatMaxTemperature || h > Sea + SnowLine(mean) - SnowFray - SnowPatches - 4)) return false;
        var (kind, top, _, _) = SurfaceOf(x, z, g, drop);
        if (kind is not (SurfaceKind.Land or SurfaceKind.Swamp) || !Soil.IsGrass(top) || Soil.Tier(top) > 3) return false;
        if (h <= Sea + 1 && ClayAt(x, z)) return false;
        return !IsRedClay(x, z, g, kind, top);
    }

    /// <summary>Wie viele Blöcke Torf in dieser Säule liegen, vom Boden an nach unten; 0 außerhalb. Zum Rand hin läuft das Lager aus.</summary>
    private int PeatIn(in PeatBed bed, int x, int z, in Ground g, int drop)
    {
        if (System.Math.Abs(g.Height - bed.Y) > PeatRise) return 0;
        double dx = x - bed.X, dz = z - bed.Z, r = (dx * dx + dz * dz) / (bed.Radius * bed.Radius);
        if (r >= 1.5) return 0;
        r += _form.At(x, z, 9, 251) * 0.4 + _form.At(x, z, 3.5, 252) * 0.15;
        if (r >= 1 || !HoldsPeat(x, z, g, drop)) return 0;
        return System.Math.Clamp((int)System.Math.Round(bed.Thick * System.Math.Min(1, 1.6 * (1 - r) + 0.25)), 1, PeatDeepest);
    }

    /// <summary>Oberster Block eines Lagers: schütter bewachsen, stellenweise kahl.</summary>
    private ushort PeatTop(int x, int z) => _form.At(x, z, 7, 253) + _form.At(x, z, 2.7, 254) * 0.4 > 0.42 ? BlockIds.Peat : BlockIds.SparsePeat;

    /// <summary>Wie viele Blöcke dick der Torf in dieser Säule liegt (0: keiner), ohne den Chunk zu erzeugen.</summary>
    public int PeatThickness(int x, int z)
    {
        var g = GroundAt(x, z);
        return PeatAt(x, z, g, DropAt(x, z, g.Height));
    }

    /// <summary>Dasselbe für das Fernland, wo Boden und Gefälle schon gerechnet sind.</summary>
    private int PeatAt(int x, int z, in Ground g, int drop)
    {
        if (!PeatBeds || drop > 1 || g.Flooded || MeanTemperature is null) return 0;
        int thick = 0;
        foreach (var bed in PeatBedsNear(x, z, PeatReach)) thick = System.Math.Max(thick, PeatIn(bed, x, z, g, drop));
        return thick;
    }

    private void PlacePeat(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!PeatBeds || MeanTemperature is null || y0 > ground.Highest || y0 + S <= Sea - PeatDeepest) return;
        foreach (var bed in PeatBedsNear(x0 + S / 2, z0 + S / 2, S / 2 + PeatReach))
        {
            if (bed.Y + PeatRise < y0 || bed.Y - PeatRise - PeatDeepest >= y0 + S) continue;
            for (int lz = System.Math.Max(0, bed.Z - PeatReach - z0); lz <= System.Math.Min(S - 1, bed.Z + PeatReach - z0); lz++)
            for (int lx = System.Math.Max(0, bed.X - PeatReach - x0); lx <= System.Math.Min(S - 1, bed.X + PeatReach - x0); lx++)
            {
                var g = ground[lx, lz];
                int thick = PeatIn(bed, x0 + lx, z0 + lz, g, ground.Drop(lx, lz));
                for (int depth = 0; depth < thick; depth++)
                {
                    int ly = g.Height - depth - y0;
                    if ((uint)ly >= S) continue;
                    // Nur Gras und Erde: Was Höhlen, Bäume, Geröll oder andere Lager hier gelassen haben, bleibt
                    ushort was = chunk.Get(lx, ly, lz);
                    if (depth == 0 ? Soil.IsGrass(was) : Soil.IsDirt(was)) chunk.Set(lx, ly, lz, depth == 0 ? PeatTop(x0 + lx, z0 + lz) : BlockIds.Peat);
                }
            }
        }
    }
}
