using System.Collections.Concurrent;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Lager des Pakets Chemistry um (<see cref="X"/>, <see cref="Z"/>) mit halber Breite <see cref="Radius"/>: Borax als eine dünne Scheibe auf der
/// Höhe <see cref="Y"/>, Alaun (<see cref="Alum"/>) als flaches Polster gleich unter dem Boden.
/// </summary>
public readonly record struct ChemistryBed(int X, int Y, int Z, double Radius, bool Alum);

/// <summary>
/// Borax und Alaun (Vintage Story, <c>worldgen/deposits/mineralore</c>): Borax liegt zwischen der halben und der ganzen Meereshöhe, Alaun selten
/// dicht unter der Oberfläche heißer, trockener Gegenden, beides nur im Schichtgestein. Wie das Salz kommen die Lager ganz zuletzt, mit eigenen
/// Zufallszahlen, und ersetzen nur dieses Gestein; dazu liegen ein paar lose Brocken im Gras oder Sand darüber. Alles andere bleibt Block für Block,
/// wie es war. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Je Feld dieser Kantenlänge höchstens ein Lager; in so vielen Feldern gibt es eines (mal Erzmenge der Welt).</summary>
    private const int BoraxCell = 48, AlumCell = 80;
    private const double BoraxShare = 0.6, AlumShare = 0.7;

    /// <summary>Weiter als so viele Blöcke reicht kein Lager zur Seite.</summary>
    public const int ChemistryReach = 18;

    /// <summary>Lose Brocken liegen nur über Lagern, die höchstens so tief unter dem Boden stecken, und auf diesem Anteil der Säulen darüber.</summary>
    public const int ChemistryHintDepth = 30;
    private const double ChemistryHintShare = 0.035;

    /// <summary>Lager des Pakets Chemistry erzeugen? Nur Tests schalten sie aus, um zu vergleichen, was sie verändern.</summary>
    public bool ChemistryBeds { get; init; } = true;

    private readonly ConcurrentDictionary<(int, int, bool), ChemistryBed?> _chemistryCells = new();

    /// <summary>Lager, deren Mitte höchstens <paramref name="radius"/> Blöcke (je Achse) entfernt ist.</summary>
    public IEnumerable<ChemistryBed> ChemistryBedsNear(int x, int z, int radius)
    {
        foreach (bool alum in (bool[])[false, true])
        {
            int size = alum ? AlumCell : BoraxCell;
            for (int cz = FloorDiv(z - radius, size); cz <= FloorDiv(z + radius, size); cz++)
            for (int cx = FloorDiv(x - radius, size); cx <= FloorDiv(x + radius, size); cx++)
                if (_chemistryCells.GetOrAdd((cx, cz, alum), ChemistryBedIn) is { } bed && System.Math.Abs(bed.X - x) <= radius && System.Math.Abs(bed.Z - z) <= radius)
                    yield return bed;
        }
    }

    private ChemistryBed? ChemistryBedIn((int X, int Z, bool Alum) cell)
    {
        double Roll(int k) => Hashing.Unit(Seed + (cell.Alum ? 9311 : 9307), cell.X, k, cell.Z);
        int size = cell.Alum ? AlumCell : BoraxCell;
        if (Roll(0) >= (cell.Alum ? AlumShare : BoraxShare) * Options.OreRate) return null;
        int x = cell.X * size + (int)(Roll(1) * size), z = cell.Z * size + (int)(Roll(2) * size);
        var ground = GroundAt(x, z);
        if (ground.Flooded) return null;
        if (cell.Alum)
            return MeanTemperature is not null && ZoneAt(x, z) is ClimateZone.Savanna or ClimateZone.Desert
                ? new ChemistryBed(x, ground.Height, z, 5 + Roll(3) * 9, true)
                : null;
        int y = (int)(WorldConstants.SeaLevel * (0.5 + Roll(4) * 0.5));
        return new ChemistryBed(x, System.Math.Max(8, System.Math.Min(y, ground.Height - 4)), z, 6 + Roll(3) * 4, false);
    }

    /// <summary>Lage im Umriss: 0 in der Mitte, 1 am (ausgefransten) Rand, mehr außerhalb.</summary>
    private double ChemistryEdge(in ChemistryBed b, int x, int z)
    {
        double dx = x - b.X, dz = z - b.Z, r = (dx * dx + dz * dz) / (b.Radius * b.Radius);
        return r >= 1.5 ? r : r + _form.At(x, z, 9, 244) * 0.4;
    }

    /// <summary>Nur im Schichtgestein, wie die Vorlage (Schiefer steht für deren Schieferton).</summary>
    public static bool HoldsChemistry(ushort rock) =>
        rock is BlockIds.Limestone or BlockIds.Sandstone or BlockIds.Slate || rock is Rocks.Chalk or Rocks.Claystone or Rocks.Conglomerate;

    private void PlaceChemistry(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!ChemistryBeds || y0 > ground.Highest + 1) return;
        IReadOnlyList<StructurePlan>? plans = null;
        foreach (var bed in ChemistryBedsNear(x0 + S / 2, z0 + S / 2, S / 2 + ChemistryReach))
        {
            ushort ore = bed.Alum ? ChemistryBlocks.AlumOre : ChemistryBlocks.BoraxOre;
            ushort loose = bed.Alum ? ChemistryBlocks.LooseAlum : ChemistryBlocks.LooseBorax;
            for (int lz = System.Math.Max(0, bed.Z - ChemistryReach - z0); lz <= System.Math.Min(S - 1, bed.Z + ChemistryReach - z0); lz++)
            for (int lx = System.Math.Max(0, bed.X - ChemistryReach - x0); lx <= System.Math.Min(S - 1, bed.X + ChemistryReach - x0); lx++)
            {
                int x = x0 + lx, z = z0 + lz;
                double r = ChemistryEdge(bed, x, z);
                if (r >= 1) continue;
                var g = ground[lx, lz];
                int from, to;
                if (bed.Alum)
                {
                    // gleich unter der Erde: ein bis drei Blöcke, in der Mitte dicker
                    to = g.Height - SurfaceOf(x, z, g, ground.Drop(lx, lz)).Deep - 1;
                    from = to - (int)(2 * (1 - r) + 0.5);
                }
                else from = to = bed.Y + (int)System.Math.Round(_form.At(x, z, 23, 245) * 2);
                for (int y = System.Math.Max(y0, from); y <= System.Math.Min(y0 + S - 1, to); y++)
                    if (HoldsChemistry(chunk.Get(lx, y - y0, lz))) chunk.Set(lx, y - y0, lz, ore);

                // loser Brocken darüber: nur in Luft und an Stelle von hohem Gras, und nur, wo dort wirklich Schichtgestein liegt
                int top = g.Height + 1 - y0;
                if ((uint)top >= S || g.Flooded || g.Height - to > ChemistryHintDepth || Hashing.Unit(Seed + 9313, x, bed.Alum ? 1 : 0, z) >= ChemistryHintShare) continue;
                ushort here = chunk.Get(lx, top, lz);
                if (here is not (BlockIds.Air or BlockIds.TallGrass) || !MayLie(chunk, ground, x, top, z, here) || !HoldsChemistry(HostRock(x, to, z))) continue;
                plans ??= _structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1);
                if (!Built(plans, x, z)) chunk.Set(lx, top, lz, loose);
            }
        }
    }
}
