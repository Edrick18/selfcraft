using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Brocken im Gras lügen nicht, und jedes Nest hat welche. <see cref="OreHint"/> legt sie nach dem Plan der Lager; ob das Erz darunter wirklich
/// steht und ob die Säule frei bleibt, weiß erst der fertige Chunk. Darum kommt am Ende dieser Schritt.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Nimmt Brocken weg, deren Erz eine Höhle, tiefe Erde oder ein anderes Lager gekostet hat. Liegt danach auf einem Nest keiner mehr (oft steht
    /// ein Stamm oder ein Findling auf seiner Mitte), kommt einer auf die nächste freie Säule über seinem Erz. Das entscheidet der Chunk, in dem
    /// die Mitte des Nestes liegt, allein mit seinen eigenen Säulen; so ist die Reihenfolge der Chunks gleichgültig.
    /// </summary>
    private void SettleHints(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, ref RockColumns? rocks)
    {
        var o = chunk.Pos.Origin;
        if (ground.Highest + 1 < o.Y || ground.Lowest + 1 >= o.Y + S) return;
        CavesBelow? below = null;
        foreach (var d in deposits)
        {
            if (d.Hint == BlockIds.Air || d.Y + d.RadiusV < ground.Lowest - HintDepth) continue;
            for (int z = System.Math.Max(o.Z, d.Z - d.HalfZ); z <= System.Math.Min(o.Z + S - 1, d.Z + d.HalfZ); z++)
            for (int x = System.Math.Max(o.X, d.X - d.HalfX); x <= System.Math.Min(o.X + S - 1, d.X + d.HalfX); x++)
            {
                int ly = ground.Height(x - o.X, z - o.Z) + 1 - o.Y;
                if ((uint)ly < S && chunk.Get(x - o.X, ly, z - o.Z) == d.Hint && !OreUnder(chunk, ground, deposits, d.Hint, x, z, ref rocks, ref below))
                    chunk.Set(x - o.X, ly, z - o.Z, BlockIds.Air);
            }
        }
        foreach (var d in deposits)
            if (d.Nest && d.Hint != BlockIds.Air && FloorDiv(d.X, S) == chunk.Pos.X && FloorDiv(d.Z, S) == chunk.Pos.Z
                && Hashing.Unit(Seed + d.Salt, d.X, 29, d.Z) < Options.Loose(d.Hint)) MarkNest(chunk, ground, deposits, d, ref rocks, ref below);
    }

    /// <summary>Über diesem Faktor der Welteinstellung reicht der Platz über dem Erz nicht mehr: „oft“ (2) und „sehr oft“ (gut 4) streuen auch daneben.</summary>
    private const double ScatterFrom = 1;

    /// <summary>So weit neben dem Erz liegen die Stücke dann auch, und mit welchem Anteil je Faktor darüber (höchstens <see cref="ScatterMost"/>).</summary>
    private const int ScatterReach = 2;

    private const double ScatterPerStep = 0.2, ScatterMost = 0.6;

    /// <summary>
    /// Der Zuschlag aus <see cref="Richness"/>: Über den Lagern kommen Brocken dazu. Dieser Schritt läuft zuallerletzt und legt nur in Luft und an die
    /// Stelle von hohem Gras; alles andere in der Welt bleibt, wie es war. Bei „oft“ und „sehr oft“ streuen die Stücke auch bis <see cref="ScatterReach"/> Blöcke
    /// neben das Lager (nur innerhalb des Chunks, sonst hinge das Ergebnis an der Reihenfolge).
    /// </summary>
    private void EnrichHints(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, ref RockColumns? rocks)
    {
        var o = chunk.Pos.Origin;
        if (ground.Highest + 1 < o.Y || ground.Lowest + 1 >= o.Y + S) return;
        CavesBelow? below = null;
        IReadOnlyList<StructurePlan>? plans = null;
        foreach (var d in deposits)
        {
            double rich = d.Hint == BlockIds.Air ? 1 : Richness(d.Hint);
            if (rich <= 1 || d.Y + d.RadiusV < ground.Lowest - HintDepth) continue;
            double scatter = System.Math.Min(ScatterMost, (Options.Loose(d.Hint) - ScatterFrom) * ScatterPerStep);
            int reach = scatter > 0 ? ScatterReach : 0;
            for (int z = System.Math.Max(o.Z, d.Z - d.HalfZ - reach); z <= System.Math.Min(o.Z + S - 1, d.Z + d.HalfZ + reach); z++)
            for (int x = System.Math.Max(o.X, d.X - d.HalfX - reach); x <= System.Math.Min(o.X + S - 1, d.X + d.HalfX + reach); x++)
            {
                int lx = x - o.X, lz = z - o.Z, ly = ground.Height(lx, lz) + 1 - o.Y;
                if ((uint)ly >= S) continue;
                ushort here = chunk.Get(lx, ly, lz);
                if (here is not (BlockIds.Air or BlockIds.TallGrass)) continue;
                bool over = HintsAt(d, x, z, ground.Height(lx, lz), rich);
                if (!over && (scatter <= 0 || Hashing.Unit(Seed + d.Salt, x, 31, z) >= scatter)) continue;
                if (!MayLie(chunk, ground, x, ly, z, here)) continue;
                plans ??= _structures.PlansIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
                if (Built(plans, x, z)) continue;
                if (over ? OreUnder(chunk, ground, deposits, d.Hint, x, z, ref rocks, ref below) : OreBeside(chunk, ground, deposits, d, x, z, ref rocks, ref below))
                    chunk.Set(lx, ly, lz, d.Hint);
            }
        }
    }

    /// <summary>Steht höchstens <see cref="ScatterReach"/> Säulen daneben (im selben Chunk) Erz dieses Lagers dicht unter dem Boden?</summary>
    private bool OreBeside(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, in Deposit d, int x, int z, ref RockColumns? rocks, ref CavesBelow? below)
    {
        var o = chunk.Pos.Origin;
        for (int nz = System.Math.Max(o.Z, z - ScatterReach); nz <= System.Math.Min(o.Z + S - 1, z + ScatterReach); nz++)
        for (int nx = System.Math.Max(o.X, x - ScatterReach); nx <= System.Math.Min(o.X + S - 1, x + ScatterReach); nx++)
            if (d.Overlaps(nx, nz, nx, nz) && OreUnder(chunk, ground, deposits, d.Hint, nx, nz, ref rocks, ref below)) return true;
        return false;
    }

    /// <summary>Steht oder liegt über dieser Säule ein Bauwerk?</summary>
    private static bool Built(IReadOnlyList<StructurePlan> plans, int x, int z)
    {
        foreach (var plan in plans)
            if (plan.Overlaps(x, z, x, z)) return true;
        return false;
    }

    /// <summary>Sorgt dafür, dass auf diesem Nest ein Brocken liegt, so nah an seiner Mitte wie möglich und nicht unter einem Bauwerk.</summary>
    private void MarkNest(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, in Deposit d, ref RockColumns? rocks, ref CavesBelow? below)
    {
        var o = chunk.Pos.Origin;
        int top = ground.Height(d.X - o.X, d.Z - o.Z) + 1 - o.Y;
        if ((uint)top >= S) return;
        var plans = _structures.PlansIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
        var free = new List<(int Way, int X, int Z)>();
        for (int z = System.Math.Max(o.Z, d.Z - d.HalfZ); z <= System.Math.Min(o.Z + S - 1, d.Z + d.HalfZ); z++)
        for (int x = System.Math.Max(o.X, d.X - d.HalfX); x <= System.Math.Min(o.X + S - 1, d.X + d.HalfX); x++)
        {
            int ly = ground.Height(x - o.X, z - o.Z) + 1 - o.Y;
            if ((uint)ly >= S || Built(plans, x, z)) continue;
            ushort here = chunk.Get(x - o.X, ly, z - o.Z);
            if (here == d.Hint) return;
            if (MayLie(chunk, ground, x, ly, z, here, IsLate(d.Kind))) free.Add(((x - d.X) * (x - d.X) + (z - d.Z) * (z - d.Z), x, z));
        }
        free.Sort();
        foreach (var (_, x, z) in free)
        {
            if (!OreUnder(chunk, ground, deposits, d.Hint, x, z, ref rocks, ref below)) continue;
            chunk.Set(x - o.X, ground.Height(x - o.X, z - o.Z) + 1 - o.Y, z - o.Z, d.Hint);
            return;
        }
    }

    /// <summary>
    /// Ist diese Säule frei für einen Brocken: Gras, Sand oder Boden der Klimazone, und darüber höchstens niedriges Kraut? Die Brocken von Blei und Pyrit
    /// (<paramref name="late"/>) kommen erst ins fertige Gras; sie nehmen auch Heidekraut und alles andere, was nur einen Block hoch ist.
    /// </summary>
    private bool MayLie(Chunk chunk, in GroundPatch ground, int x, int ly, int z, ushort here, bool late = false)
    {
        int lx = x - chunk.Pos.Origin.X, lz = z - chunk.Pos.Origin.Z;
        if (here != BlockIds.Air && !(late && (here == BlockIds.SnowLayer || BlockRegistry.Get(here) is { Replaceable: true, NeedsSupport: true, Material: BlockMaterial.Plant }))
            && (BlockRegistry.Get(here).Render != RenderKind.Plant || ly == S - 1 || chunk.Get(lx, ly + 1, lz) != BlockIds.Air)) return false;
        // ganz unten im Chunk gehört der Boden zum Chunk darunter
        return ly > 0 ? KeepsHints(chunk.Get(lx, ly - 1, lz)) : !IsCaveMouth(x, z) && KeepsHints(SurfaceOf(x, z, ground[lx, lz], ground.Drop(lx, lz)).Top);
    }

    /// <summary>Die Höhlen des Chunks darunter, erst gerechnet, wenn ein Brocken danach fragt.</summary>
    private sealed record CavesBelow(CaveFields? Fields);

    /// <summary>
    /// Steht unter dieser Säule höchstens <see cref="HintDepth"/> Blöcke tief Erz, das zu diesem Brocken gehört? Im eigenen Chunk zählt, was dort
    /// wirklich steht. Darunter wird gerechnet: kein Boden, keine Höhle (auch nicht gleich darüber, ihr Grund ist oft Kies) und kein anderes Lager.
    /// </summary>
    private bool OreUnder(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, ushort hint, int x, int z, ref RockColumns? rocks, ref CavesBelow? below)
    {
        var o = chunk.Pos.Origin;
        int lx = x - o.X, lz = z - o.Z;
        var g = ground[lx, lz];
        foreach (var d in deposits)
        {
            if (d.Hint != hint || d.Y + d.RadiusV < g.Height - HintDepth || !d.Overlaps(x, z, x, z)) continue;
            var slice = SliceOf(d, x, z);
            for (int depth = 1; depth <= HintDepth; depth++)
            {
                int y = g.Height - depth;
                if (y >= o.Y + S) continue; // die Nachbarsäule steht auf einer Kante: Ihr Boden liegt schon im Chunk darüber
                if (!slice.Holds(y) || IsLate(d.Kind) && depth <= FlintDepth && FlintVeinAt(x, z, depth)) continue; // den Feuerstein verdrängt nur, was vor ihm kam
                ushort ore = OreAt(d, x, y, z);
                if (y >= o.Y ? chunk.Get(lx, y - o.Y, lz) == ore : StandsBelow(x, y, z, ore, ground, ref rocks, ref below)) return true;
            }
        }
        return false;

        bool StandsBelow(int x, int y, int z, ushort ore, in GroundPatch ground, ref RockColumns? rocks, ref CavesBelow? below)
        {
            var g = ground[lx, lz];
            if (g.Height - y <= SurfaceOf(x, z, g, ground.Drop(lx, lz)).Deep) return false;
            below ??= new CavesBelow(CavesIn(new ChunkPos(chunk.Pos.X, chunk.Pos.Y - 1, chunk.Pos.Z), ground));
            if (below.Fields is { } caves && y <= CaveTopAt(x, z, g.Water))
                for (int k = y - caves.Bottom; k <= y + 1 - caves.Bottom; k++)
                    if (caves.Kind[CaveFields.At(lx, k, lz)] is Hollow.Air or Hollow.Water or Hollow.Rim) return false;
            rocks ??= new RockColumns(this, o.X, o.Z, o.X + S - 1, o.Z + S - 1);
            rocks.Enter(x, z, g.Height);
            return RockAt(x, y, z, rocks, deposits) == ore;
        }
    }
}
