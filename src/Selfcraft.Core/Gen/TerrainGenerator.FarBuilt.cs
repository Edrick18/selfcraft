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

    /// <summary>Trägt in eine Kachel ein, was nicht aus dem Gelände kommt, und gibt zurück, in welchen Zellen; null ohne solche.</summary>
    private bool[]? FarChanges(FarTile tile, (int X, int Z, int H)[] spots, FarBuilt? built)
    {
        var key = tile.Key;
        int cell = key.Cell, x0 = key.MinX - cell, z0 = key.MinZ - cell, x1 = key.MinX + key.Span + cell - 1, z1 = key.MinZ + key.Span + cell - 1;
        var buckets = new FarBuckets(key.Level);
        var seen = built?.In(x0 >> 5, z0 >> 5, x1 >> 5, z1 >> 5) ?? [];
        foreach (var (cx, cz, cells) in seen) buckets.Add(cx, cz, cells);
        if (key.Level <= FarBuilt.WorksUntil && _structures.PlansIn(x0, z0, x1, z1) is { Count: > 0 } plans)
        {
            var known = seen.Select(s => (s.X, s.Z)).ToHashSet(); // dort steht schon, was von dem Bauwerk übrig ist
            foreach (var plan in plans)
                foreach (var (cx, cz, cells) in FarWork(plan))
                    if (!known.Contains((cx, cz))) buckets.Add(cx, cz, cells);
        }
        if (buckets.Cells.Count == 0) return null;
        bool[]? changed = null;
        foreach (var at in buckets.Cells.Keys)
        {
            int cx = at.X - key.X * FarLand.Cells + 1, cz = at.Z - key.Z * FarLand.Cells + 1;
            if ((uint)cx >= FarLand.Side || (uint)cz >= FarLand.Side || buckets.Shown(at) is not { } c) continue;
            int i = cz * FarLand.Side + cx;
            (tile.Ground[i], tile.Water[i], tile.Crown[i]) = (c.Ground, c.Water, c.Crown);
            (tile.Top[i], tile.Flank[i], tile.Leaves[i]) = (c.Top, c.Flank, c.Leaves);
            spots[i] = spots[i] with { H = c.Ground };
            (changed ??= new bool[FarLand.Side * FarLand.Side])[i] = true;
        }
        return changed;
    }

    /// <summary>Was in dieser Chunk-Säule von Bauwerken der Welt zu sehen ist, solange dort niemand etwas verändert hat.</summary>
    public BuiltCell[] FarWorksIn(int cx, int cz)
    {
        var all = new List<BuiltCell>();
        foreach (var plan in _structures.PlansIn(cx * S, cz * S, cx * S + S - 1, cz * S + S - 1))
            foreach (var (x, z, cells) in FarWork(plan))
                if ((x, z) == (cx, cz)) all.AddRange(cells);
        return [.. all];
    }

    private IReadOnlyList<(int X, int Z, BuiltCell[] Cells)> FarWork(StructurePlan plan) => _farWorks.GetOrAdd(plan, FarWorkOf);

    private IReadOnlyList<(int, int, BuiltCell[])> FarWorkOf(StructurePlan plan)
    {
        var blocks = plan.RunFully().Blocks;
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
                (scan.Ground[i], scan.Crown[i], scan.Leaves[i]) = (natural.Ground[k], natural.Crown[k], natural.Leaves[k]);
                scan.Top[i] = scan.Flank[i] = FarScan.Natural;
            }
            foreach (var (at, top) in chunk)
            {
                int i = (at.Z & 31) * S + (at.X & 31), h = scan.Ground[i].Height;
                scan.Descend(i, System.Math.Max(h, top), new Planned(blocks, at.X, at.Z, h));
            }
            if (Differ(scan, natural, natural) is { Length: > 0 } cells) found.Add((chunk.Key.X, chunk.Key.Z, cells));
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
        var natural = new FarColumns(this, real.X * S - 1, real.Z * S - 1, S + 2, hanging: true);
        var shown = new FarColumns(this, real.X * S - 1, real.Z * S - 1, S + 2);
        var cells = Differ(real, natural, shown);
        natural.Return();
        shown.Return();
        return cells;
    }

    /// <summary>So viele Blöcke dürfen Boden und Krone abweichen, ohne dass die Zelle als verändert gilt.</summary>
    private const int FarSameGround = 1, FarSameCrown = 5;

    /// <summary>
    /// Verglichen wird mit allen Bäumen, wie sie dastehen (<paramref name="natural"/>), sonst gälte jeder Baum an einer Felskante als gepflanzt. Was in die
    /// veränderten Zellen kommt, lässt überhängende Kronen weg wie die Kacheln ringsum (<paramref name="shown"/>).
    /// </summary>
    private BuiltCell[] Differ(FarScan real, FarColumns natural, FarColumns shown)
    {
        const int n = FarBuilt.Side;
        var found = new List<BuiltCell>();
        Gathered[] before = new Gathered[n * n], after = new Gathered[n * n];
        for (int i = 0; i < n * n; i++)
        {
            int cx = i % n, cz = i / n;
            double roll = FarRoll(real.X * n + cx, 0, real.Z * n + cz);
            before[i] = FarCell(natural.Ground, natural.Crown, natural.Leaves, natural.Side, (cz * 2 + 1) * natural.Side + cx * 2 + 1, 2, roll);
            after[i] = FarCell(real.Ground, real.Crown, real.Leaves, S, cz * 2 * S + cx * 2, 2, roll);
        }
        var (crowns, leaves) = NotHanging(real, natural, shown);
        for (int i = 0; i < n * n; i++)
        {
            var (was, now) = (before[i], after[i]);
            bool sameCrown = now.Crown > 0 == was.Crown > 0
                ? System.Math.Abs(now.Crown - was.Crown) <= FarSameCrown && Trees.IsLeaves(now.Leaves) == Trees.IsLeaves(was.Leaves)
                : AtCrownEdge(before, after, i);
            if (sameCrown && now.Water > 0 && now.Water == was.Water) continue; // was unter Wasser steht, sieht aus der Ferne niemand
            ushort top = real.Top[now.Spot];
            if (top == FarScan.Natural && sameCrown && now.Ground == was.Ground && now.Water == was.Water) continue;
            var (oldTop, oldFlank) = FarSurface(natural.X0 + was.Spot % natural.Side, natural.Z0 + was.Spot / natural.Side, natural.Ground[was.Spot], natural.Drop(was.Spot));
            bool same = top == FarScan.Natural || top == oldTop || oldTop == BlockIds.Stone && BlockRegistry.IsRock(top)
                || top == BlockIds.Firn && now.Ground <= was.Ground; // Firn hängt am Tag; was darunter liegt, weiß nur die Erzeugung
            if (same && sameCrown && now.Water == was.Water && System.Math.Abs(now.Ground - was.Ground) <= FarSameGround) continue;
            bool grown = top is FarScan.Natural or BlockIds.Firn && same;
            ushort flank = grown ? oldFlank : FlankOf(real, now.Spot);
            if (flank == FarScan.Natural) flank = oldFlank;
            var crown = crowns == real.Crown ? now : FarCell(real.Ground, crowns, leaves, S, i / n * 2 * S + i % n * 2, 2, FarRoll(real.X * n + i % n, 0, real.Z * n + i / n));
            found.Add(new BuiltCell((byte)i, now.Ground, was.Ground, now.Water, crown.Crown, grown ? oldTop : top, flank, crown.Leaves));
        }
        return [.. found];
    }

    /// <summary>
    /// Die wirklichen Kronen ohne die, die von Natur aus über eine Felskante ragen (<see cref="FarHanging"/>). Die wirklichen Umrisse sind stellenweise breiter
    /// als die gerechneten, darum zählt auch der Baum, der bis zu zwei Säulen daneben gleich hoch steht. Von einem, den ein Spieler dort gepflanzt hat, ist der
    /// Fuß nicht bekannt, er bleibt.
    /// </summary>
    private static (byte[] Crowns, ushort[] Leaves) NotHanging(FarScan real, FarColumns natural, FarColumns shown)
    {
        var (crowns, leaves) = (real.Crown, real.Leaves);
        for (int i = 0; i < S * S; i++)
        {
            if (real.Crown[i] == 0) continue;
            int x = (i & 31) + 1, z = (i >> 5) + 1, k = z * natural.Side + x, best = int.MaxValue, foot = 0;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                if ((uint)(x + dx) >= natural.Side || (uint)(z + dz) >= natural.Side) continue;
                int at = k + dz * natural.Side + dx, away = dx * dx + dz * dz;
                if (away >= best || natural.Crown[at] == 0 || System.Math.Abs(real.Crown[i] - natural.Crown[at]) > FarSameCrown) continue;
                (best, foot) = (away, natural.Foot[at]);
            }
            if (foot - real.Ground[i].Height < FarHanging) continue;
            if (crowns == real.Crown) (crowns, leaves) = ([.. real.Crown], [.. real.Leaves]);
            (crowns[i], leaves[i]) = (shown.Crown[k], shown.Leaves[k]);
        }
        return (crowns, leaves);
    }

    /// <summary>
    /// Hat eine Zelle nur deshalb eine Krone oder keine, weil der Rand einer Krone eine Zelle weiter liegt? Das Fernland kennt die Umrisse der Bäume nur
    /// ungefähr, im dichten Wald gälte sonst jede fünfte Zelle als verändert. Ein gefällter Baum hinterlässt ringsum keine Krone und zählt.
    /// </summary>
    private static bool AtCrownEdge(Gathered[] before, Gathered[] after, int i)
    {
        const int n = FarBuilt.Side;
        bool had = before[i].Crown > 0, near = false, stays = false;
        for (int z = System.Math.Max(0, i / n - 1); z <= System.Math.Min(n - 1, i / n + 1); z++)
        for (int x = System.Math.Max(0, i % n - 1); x <= System.Math.Min(n - 1, i % n + 1); x++)
        {
            near |= before[z * n + x].Crown > 0 != had;
            stays |= after[z * n + x].Crown > 0 == had;
        }
        return near && stays;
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
