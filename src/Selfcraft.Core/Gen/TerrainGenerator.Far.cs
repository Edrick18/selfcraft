using System.Buffers;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Fernland: die Oberfläche in groben Zellen, ohne einen Chunk zu erzeugen. In den feinen Stufen zählt jede Säule und jeder Baum, wie die Erzeugung sie setzt;
/// in den groben steht eine Stichprobe je Zelle für das Land und eine geeichte Waldformel für die Kronen. Dargestellt wird der aufgetaute Boden: Schnee, Firn
/// und Eis hängen am Tag und kommen erst beim Zeichnen dazu (<see cref="FarSeasons"/>).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Nur für Fernland: Höhleneingänge zählen nicht. Sie zu suchen kostet mehr als alles andere zusammen, und aus der Ferne ist keiner zu erkennen. Chunks
    /// dürfen aus so einem Erzeuger nicht kommen.
    /// </summary>
    public bool Distant { get; init; }

    /// <summary>Bis zu dieser Stufe zählt jede Säule und jeder Baum.</summary>
    private const int FarExact = 1;

    /// <summary>
    /// Eine Kachel Fernland. Hängt nur von Startzahl, Klima, Lage und dem ab, was Spieler verändert haben (<paramref name="built"/>). Darf im Hintergrund laufen.
    /// </summary>
    public FarTile FarTileAt(FarKey key, FarBuilt? built = null)
    {
        var tile = new FarTile(key);
        var spots = ArrayPool<FarSpot>.Shared.Rent(FarLand.Side * FarLand.Side);
        if (key.Level <= FarExact) FarExactly(tile, spots);
        else FarRoughly(tile, spots);
        var changed = FarChanges(tile, spots, built);
        FarFlanks(tile, spots, changed);
        for (int i = 0; i < FarLand.Side * FarLand.Side; i++)
        {
            var (x, z, h) = (spots[i].X, spots[i].Z, changed?[i] > 0 ? tile.Ground[i] : spots[i].H);
            if (key.Level <= FarTile.LitterUntil && tile.Water[i] == 0)
                tile.Litter[i] = (byte)System.Math.Round(ForestFloor(key.MinX + (i % FarLand.Side - 1) * key.Cell + key.Cell / 2, key.MinZ + (i / FarLand.Side - 1) * key.Cell + key.Cell / 2) * 31);
            double mean = MeanTemperature?.Invoke(x, z) ?? 10;
            tile.Temperature[i] = (byte)System.Math.Clamp(1 + System.Math.Round((mean - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) * 254), 1, 255);
            tile.Rain[i] = (byte)System.Math.Clamp(System.Math.Round(Rain(x, z, h)), 0, 255);
            if (tile.Water[i] == Sea) tile.Tide[i] = FarTide(key, key.MinX + (i % FarLand.Side - 1) * key.Cell + key.Cell / 2, key.MinZ + (i / FarLand.Side - 1) * key.Cell + key.Cell / 2);
            bool rock = changed?[i] > 0 && tile.Crown[i] > 0 && FarTile.IsSolid(tile.Leaves[i]); // schneit es ein, dann oben
            tile.Frost[i] = tile.Water[i] > 0 ? FarIce(x, z, h, tile.Water[i], tile.Temperature[i])
                : changed?[i] > 0 && !Selfcraft.Core.Time.Weather.HoldsSnow(rock ? tile.Leaves[i] : tile.Top[i]) ? (ushort)0 : FarSnow(x, z, rock ? h + tile.Crown[i] : h, tile.Temperature[i]);
            if (!InWorld(x, z)) (tile.Ground[i], tile.Water[i], tile.Tide[i], tile.Crown[i], tile.Frost[i], tile.Litter[i]) = (0, 0, 0, 0, 0, 0); // hinter dem Weltrand
        }
        ArrayPool<FarSpot>.Shared.Return(spots);
        return tile;
    }

    /// <summary>
    /// Die Säule, die für eine Zelle steht, und ihr gewachsener Boden, dazu die Säule mit der höchsten Stufe zu einer Nachbarin: Dort steht die Wand, wenn die
    /// Zelle eine hat. In groben Stufen ist es dieselbe.
    /// </summary>
    private readonly record struct FarSpot(int X, int Z, int H, int EdgeX, int EdgeZ);

    // ---------------- Feine Stufen ----------------

    /// <summary>
    /// Alle Säulen eines Rechtecks mit einer Säule Rand: Boden, was die Bäume darüber decken und wo ihre Stämme stehen. Jeder Baum ist der, den auch die
    /// Erzeugung dort baut: So ändert sich an seinem Umriss nichts, wenn beim Näherkommen der echte Chunk an die Stelle der Kachel tritt.
    /// </summary>
    private sealed class FarColumns
    {
        public readonly int X0, Z0, Side;
        public readonly Ground[] Ground;
        private readonly byte[] _crown, _low;
        private readonly ushort[] _leaves, _wood;

        public FarGrid Grid => new(Ground, _crown, _low, _leaves, _wood, Side);

        public FarColumns(TerrainGenerator gen, int x0, int z0, int side, bool trees = true)
        {
            (X0, Z0, Side) = (x0, z0, side);
            int n = side * side;
            Ground = ArrayPool<Ground>.Shared.Rent(n);
            (_crown, _low) = (ArrayPool<byte>.Shared.Rent(n), ArrayPool<byte>.Shared.Rent(n));
            (_leaves, _wood) = (ArrayPool<ushort>.Shared.Rent(n), ArrayPool<ushort>.Shared.Rent(n));
            Array.Clear(_crown, 0, n);
            Array.Clear(_wood, 0, n);
            int x1 = x0 + side - 1, z1 = z0 + side - 1;
            for (int cz = z0 >> 5; cz <= z1 >> 5; cz++)
            for (int cx = x0 >> 5; cx <= x1 >> 5; cx++)
            {
                var tile = gen.GroundTile(cx, cz);
                int from = System.Math.Max(x0, cx * S), to = System.Math.Min(x1, cx * S + S - 1);
                for (int z = System.Math.Max(z0, cz * S); z <= System.Math.Min(z1, cz * S + S - 1); z++)
                    Array.Copy(tile, (z & 31) * S + (from & 31), Ground, (z - z0) * side + from - x0, to - from + 1);
            }
            if (!trees) return;
            const int reach = Trees.MaxReach;
            foreach (var dead in gen.DeadTreesIn(x0 - DeadReach, z0 - DeadReach, x1 + DeadReach, z1 + DeadReach)) Stand(dead);
            foreach (var (tx, tz, plan) in gen.TreesIn(x0 - reach, z0 - reach, x1 + reach, z1 + reach))
            {
                int h = gen.GroundAt(tx, tz).Height;
                if ((uint)(tx - x0) < side && (uint)(tz - z0) < side)
                    _wood[(tz - z0) * side + tx - x0] = (ushort)(Trees.LogOf(plan.Kind) | (Trees.TrunkWidth(plan) > 1 ? FarGrid.Thick : 0));
                Cover(tx, tz, h, gen.GrownOutline(tx, tz, h, plan));
            }
        }

        /// <summary>Ein abgestorbener Baum: sein Stamm und seine Äste, ohne Laub.</summary>
        private void Stand(DeadTree dead)
        {
            if (dead.Outline is not { Columns.Count: > 0 } outline) return;
            if ((uint)(dead.X - X0) < Side && (uint)(dead.Z - Z0) < Side) _wood[(dead.Z - Z0) * Side + dead.X - X0] = dead.FarLog;
            Cover(dead.X, dead.Z, dead.Ground, outline);
        }

        private void Cover(int tx, int tz, int h, TreeOutline tree)
        {
            var (x0, z0, side) = (X0, Z0, Side);
            foreach (var c in tree.Columns)
            {
                int x = tx + c.Dx - x0, z = tz + c.Dz - z0;
                if ((uint)x >= side || (uint)z >= side) continue;
                int i = z * side + x, top = System.Math.Min(h + c.Top, 255), low = System.Math.Max(System.Math.Min(h + c.Low, 255), Ground[i].Height + 1);
                if (top <= Ground[i].Height + 1) continue; // im Hang steckt sie im Boden
                if (_crown[i] == 0) (_crown[i], _low[i], _leaves[i]) = ((byte)top, (byte)low, c.Block);
                else if (top <= _crown[i]) _low[i] = (byte)Joined(_low[i], top, low);
                else (_crown[i], _low[i], _leaves[i]) = ((byte)top, (byte)Joined(low, _crown[i], _low[i]), c.Block);
            }
        }

        /// <summary>
        /// Unterkante zweier Kronen in einer Säule. Die niedrigere zählt mit, wenn zwischen beiden weniger Luft ist, als sie selbst dick ist
        /// (<see cref="CrownRun"/>).
        /// </summary>
        private static int Joined(int low, int lowerTop, int lowerLow) => low - lowerTop - 1 < lowerTop - lowerLow + 1 ? System.Math.Min(low, lowerLow) : low;

        public void Return()
        {
            ArrayPool<Ground>.Shared.Return(Ground);
            foreach (var bytes in (ReadOnlySpan<byte[]>)[_crown, _low]) ArrayPool<byte>.Shared.Return(bytes);
            foreach (var ids in (ReadOnlySpan<ushort[]>)[_leaves, _wood]) ArrayPool<ushort>.Shared.Return(ids);
        }

        /// <summary>Größter Höhenunterschied einer Säule zu tieferen Nachbarn (wie <see cref="DropAt"/>).</summary>
        public int Drop(int i) => Ground[i].Height - System.Math.Min(System.Math.Min(Ground[i - 1].Height, Ground[i + 1].Height), System.Math.Min(Ground[i - Side].Height, Ground[i + Side].Height));
    }

    /// <summary>Der Baum an dieser Stelle, wie die Erzeugung ihn hinstellt (<see cref="GrownTree"/>), als Umriss.</summary>
    private TreeOutline GrownOutline(int tx, int tz, int h, TreePlan plan) =>
        _outlines.TryGet((tx, tz), out var known) ? known : _outlines.Keep((tx, tz), TreeOutline.Of(GrownTree(tx, tz, h, plan), Trees.TrunkWidth(plan)));

    private readonly RecentCells<(int, int), TreeOutline> _outlines = new(8192);

    private void FarExactly(FarTile tile, FarSpot[] spots)
    {
        var key = tile.Key;
        int cell = key.Cell;
        var columns = new FarColumns(this, key.MinX - cell - 1, key.MinZ - cell - 1, FarLand.Side * cell + 2);
        for (int cz = 0; cz < FarLand.Side; cz++)
        for (int cx = 0; cx < FarLand.Side; cx++)
        {
            int at = (cz * cell + 1) * columns.Side + cx * cell + 1, i = cz * FarLand.Side + cx;
            var g = FarCell(columns.Grid, at, cell, FarRoll(key.X * FarLand.Cells + cx - 1, key.Level, key.Z * FarLand.Cells + cz - 1));
            (tile.Ground[i], tile.Water[i], tile.Crown[i], tile.Leaves[i]) = (g.Ground, g.Water, g.Crown, g.Leaves);
            (tile.Under[i], tile.Wood[i], tile.Stem[i]) = (g.Under, g.Wood, g.Stem);
            int x = columns.X0 + g.Spot % columns.Side, z = columns.Z0 + g.Spot / columns.Side;
            (tile.Top[i], tile.Flank[i], _) = FarSurface(x, z, columns.Ground[g.Spot], columns.Drop(g.Spot), cell);
            var (edge, step) = (g.Spot, columns.Drop(g.Spot));
            for (int k = 0; k < cell * cell; k++)
                if (at + k / cell * columns.Side + k % cell is var c && columns.Drop(c) is var drop && drop > step) (edge, step) = (c, drop);
            spots[i] = new FarSpot(x, z, columns.Ground[g.Spot].Height, columns.X0 + edge % columns.Side, columns.Z0 + edge / columns.Side);
        }
        columns.Return();
    }

    /// <summary>Wurf einer Weltzelle, wo es auf eine Säule ankommt; für jede Kachel, die sie zeigt, derselbe.</summary>
    private static double FarRoll(int cellX, int level, int cellZ) => Hashing.Unit(8203, cellX, level, cellZ);

    /// <summary>Eine Zelle aus ihren Säulen: Werte wie in <see cref="FarTile"/> und die Säule, deren Boden für sie steht.</summary>
    private readonly record struct Gathered(int Spot, byte Ground, byte Water, byte Crown, ushort Leaves, byte Under, ushort Wood, byte Stem);

    /// <summary>
    /// Fasst die Säulen einer Zelle zusammen: Wasser und Krone gelten, wo die meisten Säulen sie haben, der Boden ist ihr Mittel. Im Wald schließt das kleine
    /// Lücken; damit die Waldfläche im Ganzen stimmt, braucht eine Krone in Zellen aus 16 Säulen darum etwas mehr als die Hälfte. Wo es auf eine Säule ankommt,
    /// entscheidet <paramref name="roll"/>. Eine Krone reicht so weit hinauf und hinunter, wie mindestens ein Drittel ihrer Säulen Laub trägt: So kommt die
    /// Zelle den wirklichen Bäumen am nächsten, von der Seite gesehen und im Raum (gegen Mittel, höchsten und tiefsten Block verglichen). Hängen Kronen weit
    /// übereinander (ein Baum oben auf der Felskante, einer unten), zählt die mit den meisten Säulen. Von mehreren Stämmen zählt der höchste. An Mauern und
    /// Felskanten gibt es das Mittel nirgends: Dort steht der Boden so hoch wie in der Säule, die ihm am nächsten kommt, sonst bekäme jeder Turm eine halbhohe Stufe. Gibt die
    /// Säule zurück, deren Boden für die Zelle steht.
    /// </summary>
    private static Gathered FarCell(in FarGrid grid, int at, int cell, double roll)
    {
        var grounds = grid.Ground;
        var crowns = grid.Crown;
        int side = grid.Side, n = cell * cell, wet = 0, crowned = 0;
        for (int dz = 0; dz < cell; dz++)
        for (int dx = 0; dx < cell; dx++)
        {
            int k = at + dz * side + dx;
            if (grounds[k].Flooded) wet++;
            if (crowns[k] > 0) crowned++;
        }
        var (most, tie) = cell == 2 ? (2, 0.4) : (9, 0.7); // geeicht an 240 Gegenden in allen Klimazonen
        bool water = wet * 2 > n || wet * 2 == n && roll < 0.5, crown = crowned > most || crowned == most && roll < tie;
        int ground = 0, spot = -1, stem = -1, leafy = 0, lowest = 255, highest = 0;
        Span<byte> top = stackalloc byte[n], low = stackalloc byte[n];
        for (int dz = 0; dz < cell; dz++)
        for (int dx = 0; dx < cell; dx++)
        {
            int k = at + dz * side + dx;
            var g = grounds[k];
            if (g.Flooded == water)
            {
                ground += g.Height;
                (lowest, highest) = (System.Math.Min(lowest, g.Height), System.Math.Max(highest, g.Height));
                if (spot < 0) spot = k;
            }
            if (grid.Wood[k] != 0 && !water && (stem < 0 || crowns[k] > crowns[stem])) stem = k;
            if (!crown || crowns[k] == 0) continue;
            (top[leafy], low[leafy++]) = (crowns[k], grid.Low[k]);
        }
        int dry = water ? wet : n - wet, height = (ground * 2 + dry) / (dry * 2);
        if (highest - lowest > FarStep * cell) (height, spot) = Nearest(grid, at, cell, water, ground / (double)dry, height);
        int tall = 0, under = 0;
        ushort leaves = 0;
        if (crown)
        {
            top[..leafy].Sort();
            low[..leafy].Sort();
            var (from, to) = Thickest(top[..leafy], low[..leafy]);
            int share = (to - from) / 3;
            (tall, under) = (top[to - 1 - share] - height, low[from + share] - height - 1);
            if (tall <= 0) crown = false; // sie steckt in der Wand
            else
                for (int i = 0; i < n && leaves == 0; i++)
                    if (at + i / cell * side + i % cell is var k && crowns[k] >= low[from] && crowns[k] <= top[to - 1]) leaves = grid.Leaves[k];
        }
        if (!crown) (tall, under) = (0, stem >= 0 ? grid.Low[stem] - height - 1 : 0);
        under = System.Math.Clamp(under, 0, crown ? tall - 1 : 255);
        var (wood, where) = ((ushort)0, (byte)0);
        if (stem >= 0 && under > 0)
            (wood, where) = ((ushort)(grid.Wood[stem] & ~FarGrid.Thick), FarTile.StemOf((stem - at) % side, (stem - at) / side, (grid.Wood[stem] & FarGrid.Thick) != 0));
        return new Gathered(spot, (byte)height, water ? (byte)grounds[spot].Water : (byte)0, (byte)tall, leaves, wood == 0 && !crown ? (byte)0 : (byte)under, wood, where);
    }

    /// <summary>Ab so vielen Blöcken Höhenunterschied je Block Zellbreite ist es eine Kante und kein Hang.</summary>
    private const int FarStep = 2;

    /// <summary>So viel Luft muss mindestens zwischen zwei Kronen sein, damit sie nicht als eine gelten.</summary>
    private const int FarApart = 3;

    /// <summary>
    /// Höhe der Säule einer Zelle, die dem Mittel (<paramref name="mean"/>) am nächsten kommt, und die erste Säule dieser Höhe; von zwei gleich nahen die höhere. Die mittlere der
    /// Reihe nach läge an Wänden aus Quadern öfter daneben: Dort stehen in einer Zelle drei, vier Höhen nebeneinander. Liegen sie um das Mittel dicht genug beieinander, ist es
    /// eine Treppe wie am Hang, und es bleibt beim Mittel (<paramref name="rounded"/>).
    /// </summary>
    private static (int Height, int Spot) Nearest(in FarGrid grid, int at, int cell, bool water, double mean, int rounded)
    {
        int height = 0, spot = at, below = int.MinValue, above = int.MaxValue;
        double best = double.MaxValue;
        for (int dz = 0; dz < cell; dz++)
        for (int dx = 0; dx < cell; dx++)
        {
            int k = at + dz * grid.Side + dx, h = grid.Ground[k].Height;
            if (grid.Ground[k].Flooded != water) continue;
            if (h <= mean) below = System.Math.Max(below, h);
            if (h >= mean) above = System.Math.Min(above, h);
            double off = System.Math.Abs(h - mean);
            if (off < best || off == best && h > height) (best, height, spot) = (off, h, k);
        }
        return (above - below <= FarStep * cell ? rounded : height, spot);
    }

    /// <summary>
    /// Welche Säulen einer Zelle zu derselben Krone gehören: von allen, die durch Luft über- und untereinander getrennt sind, die größte Gruppe, von gleich
    /// großen die obere. Ober- und Unterkanten sind je für sich sortiert; wo die nächste Unterkante über allen Oberkanten davor liegt, beginnt eine neue.
    /// </summary>
    private static (int From, int To) Thickest(ReadOnlySpan<byte> top, ReadOnlySpan<byte> low)
    {
        var best = (From: 0, To: 0);
        for (int from = 0, i = 1; i <= top.Length; i++)
        {
            if (i < top.Length && low[i] - top[i - 1] <= FarApart) continue;
            if (i - from >= best.To - best.From) best = (from, i);
            from = i;
        }
        return best;
    }

    // ---------------- Grobe Stufen ----------------

    /// <summary>
    /// Ab der ersten Stufe fehlen Teiche, ab der zweiten auch Seen: Sie sind dann kleiner als eine Zelle, und sie zu suchen kostete mehr als der Rest der
    /// Kachel.
    /// </summary>
    private const int FarNoPonds = 4, FarNoLakes = 5;

    /// <summary>Boden einer Säule, wie eine grobe Stufe ihn zeigt.</summary>
    private Ground FarGroundAt(int x, int z, int level)
    {
        if (level < FarNoPonds) return GroundAt(x, z);
        double height = DryNatural(x, z, out int water, banks: false); // Absätze und Merkmale am Hang sind hier kleiner als eine Zelle
        if (SinkholeAt(x, z) is { } hole) height = Sunk(x, z, hole, height, ref water);
        if (level < FarNoLakes) Lakes(x, z, ref height, ref water, ponds: false);
        return MakeGround(height, water);
    }

    private void FarRoughly(FarTile tile, FarSpot[] spots)
    {
        var key = tile.Key;
        int cell = key.Cell;
        for (int cz = 0; cz < FarLand.Side; cz++)
        for (int cx = 0; cx < FarLand.Side; cx++)
        {
            int i = cz * FarLand.Side + cx, x = key.MinX + (cx - 1) * cell + cell / 2, z = key.MinZ + (cz - 1) * cell + cell / 2;
            var g = FarGroundAt(x, z, key.Level);
            int lowest = System.Math.Min(
                System.Math.Min(FarGroundAt(x - 1, z, key.Level).Height, FarGroundAt(x + 1, z, key.Level).Height),
                System.Math.Min(FarGroundAt(x, z - 1, key.Level).Height, FarGroundAt(x, z + 1, key.Level).Height)), drop = g.Height - lowest;
            tile.Ground[i] = (byte)g.Height;
            tile.Water[i] = g.Flooded ? (byte)g.Water : (byte)0;
            (tile.Top[i], tile.Flank[i], _) = FarSurface(x, z, g, drop, key.Cell);
            spots[i] = new FarSpot(x, z, g.Height, x, z);
            var (share, height, under, kind) = CanopyAt(x, z, g, bare: tile.Top[i] == BlockIds.Stone);
            if (share <= Hashing.Unit(8201, x, key.Level, z)) continue; // die Startzahl bleibt draußen: Was hier gewürfelt wird, sieht das Spiel
            tile.Crown[i] = (byte)System.Math.Clamp(System.Math.Round(height), 1, 255);
            tile.Leaves[i] = Trees.Def(kind).Leaves;
            if (key.Level <= FarTile.UnderUntil) tile.Under[i] = (byte)System.Math.Clamp(System.Math.Round(under), 0, tile.Crown[i] - 1);
        }
    }

    /// <summary>
    /// Welcher Anteil des Bodens unter Kronen liegt, wenn die Kronen aller Anwärter zusammen so oft über den Boden reichten, wie in der ersten Zahl steht: Im
    /// dichten Wald nehmen sie einander den Platz, und Sonnenlücken bleiben offen. Gezählt an einer Million Säulen aus 240 Gegenden; für jede Baumart gilt
    /// fast dieselbe Kurve.
    /// </summary>
    private static readonly (double Crowns, double Share)[] CanopyCurve =
        [(0, 0), (0.15, 0.14), (0.3, 0.243), (0.55, 0.364), (0.85, 0.451), (1.25, 0.535), (1.75, 0.603), (2.5, 0.674), (3.5, 0.75), (5, 0.8), (7, 0.829), (10, 0.848), (15, 0.874)];

    private static double CanopyShare(double crowns)
    {
        for (int i = 1; i < CanopyCurve.Length; i++)
        {
            var (a, b) = (CanopyCurve[i - 1], CanopyCurve[i]);
            if (crowns < b.Crowns) return a.Share + (b.Share - a.Share) * (crowns - a.Crowns) / (b.Crowns - a.Crowns);
        }
        return CanopyCurve[^1].Share;
    }

    /// <summary>
    /// Anteil des Bodens unter Kronen um eine Stelle, ihre mittlere Höhe, die Luft darunter und die Baumart, nach denselben Regeln, nach denen Bäume keimen und wachsen
    /// (<see cref="Sprouts"/>, <see cref="SizeAt"/>), aber ohne einen einzelnen zu setzen.
    /// </summary>
    private (double Share, double Height, double Under, TreeKind Kind) CanopyAt(int x, int z, in Ground g, bool bare)
    {
        if (bare) return default;
        double wood = Woodland(x, z), warmth = g.Height < Sea + 3 || g.Flooded ? SwampTrees(x, z, g) : Wooded(x, z, wood);
        if (warmth <= 0) return default;
        double share = TreeShare(x, z, g.Height, out double line);
        warmth *= share;
        if (warmth * warmth < 1e-4) return default;
        double deep = SmoothStep(0, WoodsCore, wood), big = warmth * (0.6 + 0.4 * deep), young = warmth * (1 - 0.25 * deep), tall = SmoothStep(-0.1, WoodsCore, wood);
        double room = (0.35 + 0.65 * System.Math.Clamp(RiverAt(x, z).Edge, 0, ShoreTrees) / ShoreTrees) * (0.3 + 0.7 * SmoothStep(0, TreeLineTrees, line - g.Height)) * (0.7 + 0.3 * share);
        var kind = TreeKindAt(x, z, g.Height);
        var (bigArea, bigHeight, bigUnder) = TreeOutline.Typical(kind, (0.3 + 0.44 * tall) * room);
        var (youngArea, youngHeight, youngUnder) = TreeOutline.Typical(kind, (0.32 / 3 + 0.14 * tall) * room);
        double bigs = TreeSites * big * big * bigArea, youngs = YoungSites * young * young * youngArea, crowns = bigs + youngs;
        if (crowns <= 0) return default;
        double covered = CanopyShare(crowns);
        // Große Bäume wachsen zuerst und stehen über den kleinen: Die Höhe liegt über dem Mittel aller Anwärter
        return (covered, (bigs * bigHeight + youngs * youngHeight) / crowns * (1.13 + 0.09 * covered), (bigs * bigUnder + youngs * youngUnder) / crowns, kind);
    }

    // ---------------- Boden ----------------

    /// <summary>
    /// Oberster Block einer Säule und der darunter, wie die Erzeugung sie setzt (<see cref="GenerateTerrain"/>), aber ohne Firn, und wie viele Blöcke unter dem
    /// obersten das Gestein beginnt. Wo Fels offen liegt, steht <see cref="BlockIds.Stone"/>, bis <see cref="FarFlanks"/> das Gestein einträgt.
    /// <paramref name="cell"/> ist die Breite der Zelle, für die die Säule steht: In breiten geht ein Torflager unter.
    /// </summary>
    private (ushort Top, ushort Flank, int Deep) FarSurface(int x, int z, in Ground g, int drop, int cell = 1)
    {
        var (kind, top, under, deep) = SurfaceOf(x, z, g, drop, firn: false, marks: cell < 16); // Rutsch und Geröllfeld sind kaum breiter als so eine Zelle, und sie zu suchen ist teuer
        if (g.Flooded && top == BlockIds.Gravel && Muddy(x, z, g.Height, g.Water)) top = under = MoreEarth.MuddyGravel;
        (top, under) = (LocalGround(top, x, z), LocalGround(under, x, z));
        if (IsRedClay(x, z, g, kind, top)) return (BlockIds.RedClay, BlockIds.RedClay, deep);
        if (kind != SurfaceKind.River && g.Height >= Sea - 6 && g.Height <= Sea + 1 && ClayAt(x, z)) return (g.Height < Sea ? BlockIds.Clay : top, BlockIds.Clay, deep);
        if (cell < PeatFarCell && Soil.IsGrass(top) && PeatAt(x, z, g, drop) is > 0 and var peat) return (PeatTop(x, z), peat > 1 ? BlockIds.Peat : under, deep);
        return (top, under, deep);
    }

    /// <summary>Wird Land dieser Höhe hier weiß, und wann (<see cref="FarSeasons.Snow"/>)? Wo die Erzeugung weder Firn noch Schneeflecken setzt, nie.</summary>
    private ushort FarSnow(int x, int z, int h, byte temperature)
    {
        if (MeanTemperature is null || h < Sea) return 0;
        double line = SnowLine(Zone(x, z).Mean);
        if (h <= Sea + line - SnowFray - SnowPatches) return 0;
        double patch = Patch(x, z, 171.6);
        line += Fray(x, z) * SnowFray;
        return h <= Sea + line - patch * SnowPatches ? (ushort)0 : FarSeasons.Snow(line - SnowLine(FarSeasons.MeanOf(temperature)), patch);
    }

    /// <summary>Friert Wasser hier, und wann (<see cref="FarSeasons.Ice"/>)? Rechnet wie <see cref="IceSpots"/>.</summary>
    private ushort FarIce(int x, int z, int h, int water, byte temperature)
    {
        if (MeanTemperature is null) return 0;
        double mean = Zone(x, z).Mean, coldest = DeepWinter.Ice(mean, water);
        if (coldest >= IceFrom + 1) return 0;
        double cold = System.Math.Min(IceFrom + 1, FreezesBelow(x, z, h, water, coldest));
        return cold <= coldest ? (ushort)0 : FarSeasons.Ice(cold + FarSeasons.MeanOf(temperature) - mean, IceAt(x, z) == BlockIds.SnowyIce);
    }

    /// <summary>
    /// Trägt das wirkliche Gestein ein: wo Fels offen liegt und an Stufen, die steiler sind als ein Block je Block. Dort sieht man die Wand und nicht die Erde,
    /// die oben darauf liegt, an hohen Wänden Schicht für Schicht.
    /// </summary>
    /// <param name="was">Gewachsener Boden der Zellen, die Spieler oder ein Bauwerk verändert haben, sonst 0; null ohne solche.</param>
    private void FarFlanks(FarTile tile, FarSpot[] spots, byte[]? was)
    {
        const int side = FarLand.Side;
        int cell = tile.Key.Cell, layered = tile.Key.Level <= FarTile.LayersUntil ? System.Math.Max(FarWall, cell) : int.MaxValue;
        var near = new Dictionary<(int, int), RockColumns>(); // je Chunk-Säule einmal
        RockColumns At(int x, int z, int h)
        {
            RockColumns? rocks;
            if (cell >= S) rocks = new RockColumns(this, x, z, x, z, bodies: false);
            else if (!near.TryGetValue((x >> 5, z >> 5), out rocks)) near[(x >> 5, z >> 5)] = rocks = new RockColumns(this, x & -S, z & -S, x | S - 1, z | S - 1);
            rocks.Enter(x, z, h);
            return rocks;
        }
        for (int cz = 0; cz < side; cz++)
        for (int cx = 0; cx < side; cx++)
        {
            int i = cz * side + cx, lowest = tile.Ground[i], down = 0; // down: zum tiefsten Nachbarn
            foreach (var (n, inside) in (ReadOnlySpan<(int, bool)>)[(-1, cx > 0), (1, cx < side - 1), (-side, cz > 0), (side, cz < side - 1)])
                if (inside && tile.Ground[i + n] < lowest) (lowest, down) = (tile.Ground[i + n], n);
            bool grown = was is null || was[i] == 0, high = tile.Ground[i] - lowest >= layered && tile.Water[i] == 0;
            bool wall = tile.Ground[i] - lowest >= cell && tile.Water[i] == 0, bare = tile.Top[i] == BlockIds.Stone;
            if (!high && (!grown || !wall && !bare && tile.Flank[i] != BlockIds.Stone)) continue; // in veränderten steht schon, was wirklich da ist
            var spot = spots[i];
            if (high) FarLayers(tile, i, spot, grown ? 255 : was![i], lowest, down is 1 or -1 ? down : 0, down / side, At);
            if (!grown) continue;
            var rocks = At(spot.X, spot.Z, spot.H);
            var ground = GroundAt(spot.X, spot.Z);
            var beds = ground.Height == spot.H ? StoneBedsAt(spot.X, spot.Z, ground, DropAt(spot.X, spot.Z, spot.H)) : null;
            tile.Flank[i] = Bedded(beds, rocks.At(spot.H - 1, out _), spot.H - 1);
            if (bare) tile.Top[i] = Bedded(beds, rocks.At(spot.H, out _), spot.H);
        }
    }

    /// <summary>Ab so vielen Blöcken Höhe (und mindestens einer Zellbreite) zeigt eine Wand ihre Schichten.</summary>
    private const int FarWall = 4;

    /// <summary>
    /// Die Schichten der Wand einer Zelle bis zum tiefsten Nachbarn, der in dieser Richtung liegt: Über dem gewachsenen Boden steht, was dort gebaut ist,
    /// darunter Erde und Gestein der Erzeugung, auch wo jemand gegraben hat. Für jede Höhe zählt die Säule, die dort frei steht, in einem Schnitt quer durch
    /// die Kante: An der Felswand ist es der nackte Fels, am steilen Hang das Gras jeder kleinen Stufe. Adern, Lager und Höhlen fehlen.
    /// </summary>
    private void FarLayers(FarTile tile, int i, in FarSpot spot, int was, int lowest, int dx, int dz, Func<int, int, int, RockColumns> rocksAt)
    {
        int cell = tile.Key.Cell, top = tile.Ground[i];
        Span<ushort> wall = stackalloc ushort[WorldConstants.WorldHeight];
        Expose(spot.EdgeX, spot.EdgeZ, GroundAt(spot.EdgeX, spot.EdgeZ), lowest, top, wall, rocksAt); // gilt, wo der Schnitt keine Stufe hat
        int x = dx == 0 ? spot.EdgeX : tile.Key.MinX + (i % FarLand.Side - 1) * cell + (dx > 0 ? 0 : cell - 1);
        int z = dz == 0 ? spot.EdgeZ : tile.Key.MinZ + (i / FarLand.Side - 1) * cell + (dz > 0 ? 0 : cell - 1);
        Span<bool> own = stackalloc bool[WorldConstants.WorldHeight]; // Höhen, die in der Zelle selbst frei stehen
        var g = GroundAt(x, z);
        for (int k = 0; k < cell + cell / 2; k++, x += dx, z += dz) // bis zur Mitte der Nachbarin
        {
            var next = GroundAt(x + dx, z + dz);
            if (next.Height < g.Height) Show(x, z, g, next.Height, k < cell, wall, own);
            g = next;
        }
        // Eine Wand aus Quadern steht in jeder Reihe anders: Welche Höhen der Schnitt nur nebenan oder gar nicht traf, zeigen die übrigen Säulen der Zelle
        int minX = tile.Key.MinX + (i % FarLand.Side - 1) * cell, minZ = tile.Key.MinZ + (i / FarLand.Side - 1) * cell;
        for (int c = 0; c < cell * cell && own[(lowest + 1)..(top + 1)].Contains(false); c++)
        {
            (x, z) = (minX + c % cell, minZ + c / cell);
            g = GroundAt(x, z);
            if (g.Height > lowest) Show(x, z, g, g.Height - DropAt(x, z, g.Height), true, wall, own);
        }

        ushort[]? free = null; // was jede Säule der Zelle von lowest + 1 bis top frei zeigt, 0 = nichts; erst gelesen, wenn eine dünne Schicht danach fragt

        // Ein Band von einem Block wäre in Zellen von vier zu dünn; steht dasselbe in der Zelle auch einen Block tiefer oder höher frei, ist es zwei hoch
        for (int y = System.Math.Min(top, was); cell == 4 && y > lowest + 1; y--)
        {
            if (wall[y - 1] == wall[y] || y < top && wall[y + 1] == wall[y]) continue;
            if (Shown(y - 1, y - 1, wall[y]) > 0) wall[y - 1] = wall[y];
            else if (y + 3 <= top && wall[y + 1] == wall[y + 2] && wall[y + 1] == wall[y + 3] && Shown(y + 1, y + 1, wall[y]) > 0) wall[y + 1] = wall[y];
        }

        Span<FarLayer> up = stackalloc FarLayer[top - lowest]; // von unten nach oben
        int n = 0, thinnest = cell / 2; // dünnere Schichten gehen in der darüber auf, in der feinsten Stufe zählt jede
        for (int y = lowest + 1; y <= top; y++)
        {
            ushort id = y > was ? tile.Flank[i] : wall[y];
            if (n == 0 || up[n - 1].Block != id) up[n++] = new FarLayer(id, (byte)y);
        }
        Span<FarLayer> down = stackalloc FarLayer[n];
        int m = 0;
        for (int k = n - 1, upper = top; k >= 0; k--)
        {
            var layer = up[k];
            bool thin = upper - layer.Low + 1 < thinnest;
            if (thin && m > 0 && k > 0 && down[m - 1].Block != layer.Block && Shown(layer.Low, upper, up[k - 1].Block) > Shown(layer.Low, upper, down[m - 1].Block)) { upper = layer.Low - 1; continue; }
            upper = layer.Low - 1;
            if (m > 0 && (thin || down[m - 1].Block == layer.Block)) down[m - 1] = down[m - 1] with { Low = layer.Low };
            else if (!thin || k == 0) down[m++] = layer; // eine dünne ganz oben geht in der nächsten auf
        }
        tile.SetLayers(i, down[..m]);

        // Wie oft dieser Block zwischen den beiden Höhen in der Zelle frei steht: Eine zu dünne Schicht geht in der auf, die es dort öfter tut, im Zweifel in der darüber
        int Shown(int low, int high, ushort block)
        {
            int tall = top - lowest, count = 0;
            if (free is null)
            {
                free = new ushort[cell * cell * tall];
                Span<ushort> here = stackalloc ushort[top + 1];
                for (int c = 0; c < cell * cell; c++)
                {
                    var (cx, cz) = (minX + c % cell, minZ + c / cell);
                    var ground = GroundAt(cx, cz);
                    int from = System.Math.Max(lowest, ground.Height - DropAt(cx, cz, ground.Height)), to = System.Math.Min(top, (int)ground.Height);
                    if (from >= to) continue;
                    Expose(cx, cz, ground, from, to, here, rocksAt);
                    here[(from + 1)..(to + 1)].CopyTo(free.AsSpan(c * tall + from - lowest));
                }
            }
            for (int c = 0; c < cell * cell; c++)
            for (int y = low; y <= high; y++)
                if (free[c * tall + y - lowest - 1] == block) count++;
            return count;
        }

        void Show(int x, int z, in Ground g, int beside, bool mine, Span<ushort> wall, Span<bool> own)
        {
            int from = System.Math.Max(beside, lowest), to = System.Math.Min((int)g.Height, top);
            // was eine Säule der Zelle schon zeigt, bleibt
            while (from < to && own[from + 1]) from++;
            while (from < to && own[to]) to--;
            if (from >= to) return;
            Expose(x, z, g, from, to, wall, rocksAt);
            if (mine) own[(from + 1)..(to + 1)].Fill(true);
        }
    }

    /// <summary>Trägt ein, was an dieser Säule von über <paramref name="from"/> bis <paramref name="to"/> frei steht, im Sommer und ohne Bewuchs.</summary>
    private void Expose(int x, int z, in Ground g, int from, int to, Span<ushort> wall, Func<int, int, int, RockColumns> rocksAt)
    {
        if (from >= to) return;
        int drop = DropAt(x, z, g.Height);
        var (top, under, deep) = FarSurface(x, z, g, drop);
        // Wo die Erzeugung Firn gesetzt hat, liegt gleich darunter Fels, auch wenn er taut
        if (SurfaceOf(x, z, g, drop) is { Top: BlockIds.Firn } firn) deep = System.Math.Min(deep, firn.Deep);
        RockColumns? rocks = null;
        var beds = StoneBedsAt(x, z, g, drop);
        for (int y = from + 1; y <= to; y++)
        {
            int depth = System.Math.Max(0, g.Height - y);
            ushort id = depth == 0 ? top : depth <= deep ? under : BlockIds.Stone;
            wall[y] = id == BlockIds.Stone ? Bedded(beds, (rocks ??= rocksAt(x, z, g.Height)).At(g.Height - depth, out _), g.Height - depth) : id;
        }
    }
}
