using System.Collections.Concurrent;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Fernland: was nicht aus dem Gelände kommt. Bauwerke der Welt (Ruinen, Lager, Türme) und alles, was Spieler verändert haben.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Bauwerke der Welt als veränderte Zellen, je Chunk-Säule. Jedes wird nur einmal gebaut.</summary>
    private readonly ConcurrentDictionary<StructurePlan, IReadOnlyList<(int X, int Z, BuiltCell[] Cells)>> _farWorks = new();

    /// <summary>
    /// Trägt in eine Kachel ein, was nicht aus dem Gelände kommt, und gibt für diese Zellen den gewachsenen Boden zurück (0 in allen anderen); null ohne solche.
    /// </summary>
    private byte[]? FarChanges(FarTile tile, FarSpot[] spots, FarBuilt? built)
    {
        var key = tile.Key;
        int cell = key.Cell, x0 = key.MinX - cell, z0 = key.MinZ - cell, x1 = key.MinX + key.Span + cell - 1, z1 = key.MinZ + key.Span + cell - 1;
        var buckets = new FarBuckets(key.Level);
        var seen = built?.In(x0 >> 5, z0 >> 5, x1 >> 5, z1 >> 5) ?? [];
        foreach (var (cx, cz, cells) in seen) buckets.Add(cx, cz, cells);
        if (key.Level <= FarBuilt.WorksUntil && WorksIn(x0, z0, x1, z1) is { Count: > 0 } works)
        {
            var known = seen.Select(s => (s.X, s.Z)).ToHashSet(); // dort steht schon, was von dem Bauwerk übrig ist
            foreach (var work in works)
                foreach (var (cx, cz, cells) in work)
                    if (!known.Contains((cx, cz))) buckets.Add(cx, cz, cells);
        }
        if (key.Level <= FarBuilt.WorksUntil)
            foreach (var (cx, cz, cells) in FarCampsAndShafts(x0, z0, x1, z1))
                if (!seen.Any(s => s.X == cx && s.Z == cz)) buckets.Add(cx, cz, cells);
        if (buckets.Cells.Count == 0) return null;
        byte[]? was = null;
        foreach (var at in buckets.Cells.Keys)
        {
            int cx = at.X - key.X * FarLand.Cells + 1, cz = at.Z - key.Z * FarLand.Cells + 1;
            if ((uint)cx >= FarLand.Side || (uint)cz >= FarLand.Side || buckets.Shown(at) is not { } c) continue;
            int i = cz * FarLand.Side + cx;
            (was ??= new byte[FarLand.Side * FarLand.Side])[i] = System.Math.Max((byte)1, tile.Ground[i]);
            (tile.Ground[i], tile.Water[i], tile.Crown[i]) = (c.Ground, c.Water, c.Crown);
            (tile.Top[i], tile.Flank[i], tile.Leaves[i]) = (c.Top, c.Flank, c.Leaves);
            (tile.Under[i], tile.Wood[i], tile.Stem[i]) = (c.Under, c.Wood, c.Stem);
        }
        return was;
    }

    /// <summary>Was in dieser Chunk-Säule von Bauwerken der Welt zu sehen ist, solange dort niemand etwas verändert hat.</summary>
    public BuiltCell[] FarWorksIn(int cx, int cz)
    {
        var all = new List<BuiltCell>();
        foreach (var work in WorksIn(cx * S, cz * S, cx * S + S - 1, cz * S + S - 1))
            foreach (var (x, z, cells) in work)
                if ((x, z) == (cx, cz)) all.AddRange(cells);
        foreach (var (x, z, cells) in FarCampsAndShafts(cx * S, cz * S, cx * S + S - 1, cz * S + S - 1))
            if ((x, z) == (cx, cz)) all.AddRange(cells);
        return [.. all];
    }

    private IReadOnlyList<(int X, int Z, BuiltCell[] Cells)> FarWork(StructurePlan plan) => _farWorks.GetOrAdd(plan, FarWorkOf);

    /// <summary>Was über dem Höhenfeld steht und dieses Rechteck berührt: Bauwerke und Fels, der über seinen Boden hinausragt (<see cref="Overhang"/>).</summary>
    private List<IReadOnlyList<(int X, int Z, BuiltCell[] Cells)>> WorksIn(int x0, int z0, int x1, int z1)
    {
        var all = new List<IReadOnlyList<(int X, int Z, BuiltCell[] Cells)>>();
        foreach (var plan in _structures.PlansIn(x0, z0, x1, z1)) all.Add(FarWork(plan));
        foreach (var body in OverhangsIn(x0, z0, x1, z1)) all.Add(_farRocks.TryGet((body.X, body.Z), out var known) ? known : _farRocks.Keep((body.X, body.Z), FarCellsOf(OverhangBlocks(body))));
        return all;
    }

    private readonly RecentCells<(int, int), IReadOnlyList<(int X, int Z, BuiltCell[] Cells)>> _farRocks = new();

    private IReadOnlyList<(int, int, BuiltCell[])> FarWorkOf(StructurePlan plan) => FarCellsOf(plan.RunFully().Blocks);

    private IReadOnlyList<(int, int, BuiltCell[])> FarCellsOf(IReadOnlyDictionary<BlockPos, ushort> blocks)
    {
        var tops = new Dictionary<(int X, int Z), int>(); // je Säule das oberste, was man sieht
        foreach (var (p, id) in blocks)
        {
            int y = MapGround.SeenAs(id) is MapGround.Seen.Nothing or MapGround.Seen.Snow ? 0 : p.Y;
            if (y >= tops.GetValueOrDefault((p.X, p.Z), -1)) tops[(p.X, p.Z)] = y;
        }
        var found = new List<(int, int, BuiltCell[])>();
        foreach (var chunk in tops.GroupBy(t => (X: t.Key.X >> 5, Z: t.Key.Z >> 5)))
        {
            var natural = new FarColumns(this, chunk.Key.X * S - 1, chunk.Key.Z * S - 1, S + 2, trees: false); // auf dem Platz eines Bauwerks steht kein Baum
            var scan = new FarScan(chunk.Key.X, chunk.Key.Z);
            for (int i = 0; i < S * S; i++)
            {
                int k = ((i >> 5) + 1) * natural.Side + (i & 31) + 1;
                scan.Ground[i] = natural.Ground[k];
                scan.Top[i] = scan.Flank[i] = FarScan.Natural;
            }
            foreach (var (at, top) in chunk)
            {
                int i = (at.Z & 31) * S + (at.X & 31), h = scan.Ground[i].Height;
                scan.Descend(i, System.Math.Max(h, top), new Planned(blocks, at.X, at.Z, h));
            }
            if (Differ(scan, natural) is { Length: > 0 } cells) found.Add((chunk.Key.X, chunk.Key.Z, cells));
            natural.Return();
        }
        return found;
    }

    /// <summary>Eine Säule mit einem Bauwerk der Welt über dem gewachsenen Boden.</summary>
    private readonly struct Planned(IReadOnlyDictionary<BlockPos, ushort> blocks, int x, int z, int ground) : FarScan.IColumn
    {
        public ushort At(int y) => blocks.TryGetValue(new BlockPos(x, y, z), out ushort id) ? id : y <= ground ? FarScan.Natural : BlockIds.Air;
    }

    /// <summary>
    /// Die Zellen einer Chunk-Säule, die anders aussehen, als dieser Erzeuger das Land in der Ferne hinstellt. Darf im Hintergrund laufen.
    /// </summary>
    public BuiltCell[] FarDiffer(FarScan real)
    {
        var natural = new FarColumns(this, real.X * S - 1, real.Z * S - 1, S + 2);
        var cells = Differ(real, natural);
        natural.Return();
        return cells;
    }

    /// <summary>
    /// So viele Blöcke dürfen Boden und Krone abweichen, ohne dass die Zelle als verändert gilt. Bäume baut der Vergleich genau nach; nur wo zwei Kronen
    /// übereinander hängen, liegt die gerechnete Unterkante öfter ein paar Blöcke daneben.
    /// </summary>
    private const int FarSameGround = 1, FarSameCrown = 1, FarSameUnder = 5;

    private BuiltCell[] Differ(FarScan real, FarColumns natural)
    {
        const int n = FarBuilt.Side;
        real = real.Opened(natural.Ground, natural.Side); // Felsbögen, Brücken und Dächer hängen: Darunter sieht man hindurch
        var found = new List<BuiltCell>();
        for (int i = 0; i < n * n; i++)
        {
            int cx = i % n, cz = i / n;
            double roll = FarRoll(real.X * n + cx, 0, real.Z * n + cz);
            Gathered was = FarCell(natural.Grid, (cz * 2 + 1) * natural.Side + cx * 2 + 1, 2, roll), now = FarCell(real.Grid, cz * 2 * S + cx * 2, 2, HangsIn(real, cz * 2 * S + cx * 2) ? 0 : roll);
            bool sameCrown = now.Crown > 0 == was.Crown > 0 && System.Math.Abs(now.Crown - was.Crown) <= FarSameCrown && System.Math.Abs(now.Under - was.Under) <= FarSameUnder
                && Trees.IsLeaves(now.Leaves) == Trees.IsLeaves(was.Leaves) && now.Wood == was.Wood && now.Stem == was.Stem;
            if (sameCrown && now.Water > 0 && now.Water == was.Water) continue; // was unter Wasser steht, sieht aus der Ferne niemand
            ushort top = real.Top[now.Spot];
            if (top == FarScan.Natural && sameCrown && now.Ground == was.Ground && now.Water == was.Water) continue;
            var (oldTop, oldFlank, _) = FarSurface(natural.X0 + was.Spot % natural.Side, natural.Z0 + was.Spot / natural.Side, natural.Ground[was.Spot], natural.Drop(was.Spot));
            if (Meadow.IsFloor(top)) top = Soil.IsGrass(oldTop) ? oldTop : Soil.Grass(Meadow.FloorTier); // Laub und Nadeln malt in der Ferne die Streu, darunter ist es Gras
            bool same = top == FarScan.Natural || top == oldTop || oldTop == BlockIds.Stone && BlockRegistry.IsRock(top)
                || top == BlockIds.Firn && now.Ground <= was.Ground; // Firn hängt am Tag; was darunter liegt, weiß nur die Erzeugung
            if (same && sameCrown && now.Water == was.Water && System.Math.Abs(now.Ground - was.Ground) <= FarSameGround) continue;
            bool grown = top is FarScan.Natural or BlockIds.Firn && same;
            ushort flank = grown ? oldFlank : FlankOf(real, now.Spot);
            if (flank == FarScan.Natural) flank = oldFlank;
            if (now.Crown > 0 && FarTile.IsSolid(now.Leaves)) flank = SideIn(real, cz * 2 * S + cx * 2, now.Leaves);
            found.Add(new BuiltCell((byte)i, now.Ground, was.Ground, now.Water, now.Crown, grown ? oldTop : top, flank, now.Leaves, now.Under, now.Wood, now.Stem));
        }
        return [.. found];
    }

    /// <summary>Hängt in dieser Zelle etwas Festes? Dann zählt es schon mit der Hälfte der Säulen, wie Aufragendes auch.</summary>
    private static bool HangsIn(FarScan real, int at) =>
        real.Sides is { } sides && (sides[at] | sides[at + 1] | sides[at + S] | sides[at + S + 1]) != 0;

    /// <summary>Seite des Hängenden, das oben diesen Block trägt.</summary>
    private static ushort SideIn(FarScan real, int at, ushort top)
    {
        foreach (int k in (ReadOnlySpan<int>)[at, at + 1, at + S, at + S + 1])
            if (real.Sides is { } sides && sides[k] != 0 && real.Leaves[k] == top) return sides[k];
        return top;
    }

    /// <summary>
    /// Was man an der Kante dieser Säule von der Seite sieht. Wo unter dem obersten Block Luft ist (am Dachvorsprung, mitten im Haus), die Wand der nächsten
    /// Säule unter demselben Dach.
    /// </summary>
    private static ushort FlankOf(FarScan real, int spot)
    {
        if (real.Flank[spot] != 0) return real.Flank[spot];
        int x = spot & 31, z = spot >> 5, best = int.MaxValue;
        ushort flank = real.Top[spot];
        for (int dz = -2; dz <= 2; dz++)
        for (int dx = -2; dx <= 2; dx++)
        {
            if ((uint)(x + dx) >= S || (uint)(z + dz) >= S) continue;
            int k = (z + dz) * S + x + dx, away = dx * dx + dz * dz;
            if (away >= best || real.Flank[k] == 0 || System.Math.Abs(real.Ground[k].Height - real.Ground[spot].Height) > 2) continue;
            (best, flank) = (away, real.Flank[k]);
        }
        return flank;
    }
}
