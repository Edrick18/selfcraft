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
        var spots = ArrayPool<(int X, int Z, int H)>.Shared.Rent(FarLand.Side * FarLand.Side); // die Säule, die für jede Zelle steht, und ihr Boden
        if (key.Level <= FarExact) FarExactly(tile, spots);
        else FarRoughly(tile, spots);
        var changed = FarChanges(tile, spots, built);
        FarFlanks(tile, spots, changed);
        for (int i = 0; i < FarLand.Side * FarLand.Side; i++)
        {
            var (x, z, h) = spots[i];
            double mean = MeanTemperature?.Invoke(x, z) ?? 10;
            tile.Temperature[i] = (byte)System.Math.Clamp(1 + System.Math.Round((mean - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) * 254), 1, 255);
            tile.Rain[i] = (byte)System.Math.Clamp(System.Math.Round(Rain(x, z, h)), 0, 255);
            tile.Frost[i] = tile.Water[i] > 0 ? FarIce(x, z, h, tile.Water[i], tile.Temperature[i])
                : changed?[i] == true && !Selfcraft.Core.Time.Weather.HoldsSnow(tile.Top[i]) ? (ushort)0 : FarSnow(x, z, h, tile.Temperature[i]);
        }
        ArrayPool<(int, int, int)>.Shared.Return(spots);
        return tile;
    }

    // ---------------- Feine Stufen ----------------

    /// <summary>
    /// Liegt der Boden so viele Blöcke tiefer als der Fuß eines Baums, zählt dessen Krone dort nicht: Eine Kachel weiß nicht, wo eine Krone unten aufhört, und
    /// ein Baum an der Felskante machte die ganze Wand unter sich zu Laub. Das trifft weniger als eine von hundert Säulen unter Kronen.
    /// </summary>
    private const int FarHanging = 4;

    /// <summary>
    /// Alle Säulen eines Rechtecks mit einer Säule Rand: Boden und was die Bäume darüber decken, mit <c>hanging</c> auch dort, wo Kronen über eine Felskante
    /// ragen (<see cref="FarHanging"/>).
    /// </summary>
    private sealed class FarColumns
    {
        public readonly int X0, Z0, Side;
        public readonly Ground[] Ground;
        public readonly byte[] Crown;   // Höhe des obersten Blocks eines Baums, 0 ohne
        public readonly ushort[] Leaves;
        public readonly byte[] Foot;    // Boden, auf dem dieser Baum steht; nur mit hanging

        public FarColumns(TerrainGenerator gen, int x0, int z0, int side, bool trees = true, bool hanging = false)
        {
            (X0, Z0, Side) = (x0, z0, side);
            int n = side * side;
            Ground = ArrayPool<Ground>.Shared.Rent(n);
            Crown = ArrayPool<byte>.Shared.Rent(n);
            Leaves = ArrayPool<ushort>.Shared.Rent(n);
            Foot = hanging ? new byte[n] : [];
            Array.Clear(Crown, 0, n);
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
            foreach (var (tx, tz, plan) in gen.TreesIn(x0 - reach, z0 - reach, x1 + reach, z1 + reach))
            {
                int h = gen.GroundAt(tx, tz).Height;
                foreach (var c in TreeOutline.Of(plan).Columns)
                {
                    int x = tx + c.Dx - x0, z = tz + c.Dz - z0;
                    if ((uint)x >= side || (uint)z >= side) continue;
                    int i = z * side + x, top = h + c.Top;
                    if (top <= Crown[i] || top <= Ground[i].Height + 1) continue; // im Hang steckt sie im Boden
                    if (!hanging && h - Ground[i].Height >= FarHanging) continue;
                    (Crown[i], Leaves[i]) = ((byte)System.Math.Min(top, 255), c.Block);
                    if (hanging) Foot[i] = (byte)h;
                }
            }
        }

        public void Return()
        {
            ArrayPool<Ground>.Shared.Return(Ground);
            ArrayPool<byte>.Shared.Return(Crown);
            ArrayPool<ushort>.Shared.Return(Leaves);
        }

        /// <summary>Größter Höhenunterschied einer Säule zu tieferen Nachbarn (wie <see cref="DropAt"/>).</summary>
        public int Drop(int i) => Ground[i].Height - System.Math.Min(System.Math.Min(Ground[i - 1].Height, Ground[i + 1].Height), System.Math.Min(Ground[i - Side].Height, Ground[i + Side].Height));
    }

    private void FarExactly(FarTile tile, (int X, int Z, int H)[] spots)
    {
        var key = tile.Key;
        int cell = key.Cell;
        var columns = new FarColumns(this, key.MinX - cell - 1, key.MinZ - cell - 1, FarLand.Side * cell + 2);
        for (int cz = 0; cz < FarLand.Side; cz++)
        for (int cx = 0; cx < FarLand.Side; cx++)
        {
            int at = (cz * cell + 1) * columns.Side + cx * cell + 1, i = cz * FarLand.Side + cx;
            var g = FarCell(columns.Ground, columns.Crown, columns.Leaves, columns.Side, at, cell, FarRoll(key.X * FarLand.Cells + cx - 1, key.Level, key.Z * FarLand.Cells + cz - 1));
            (tile.Ground[i], tile.Water[i], tile.Crown[i], tile.Leaves[i]) = (g.Ground, g.Water, g.Crown, g.Leaves);
            int x = columns.X0 + g.Spot % columns.Side, z = columns.Z0 + g.Spot / columns.Side;
            spots[i] = (x, z, columns.Ground[g.Spot].Height);
            (tile.Top[i], tile.Flank[i]) = FarSurface(x, z, columns.Ground[g.Spot], columns.Drop(g.Spot));
        }
        columns.Return();
    }

    /// <summary>Wurf einer Weltzelle, wo es auf eine Säule ankommt; für jede Kachel, die sie zeigt, derselbe.</summary>
    private static double FarRoll(int cellX, int level, int cellZ) => Hashing.Unit(8203, cellX, level, cellZ);

    /// <summary>Eine Zelle aus ihren Säulen: Werte wie in <see cref="FarTile"/> und die Säule, deren Boden für sie steht.</summary>
    private readonly record struct Gathered(int Spot, byte Ground, byte Water, byte Crown, ushort Leaves);

    /// <summary>
    /// Fasst die Säulen einer Zelle zusammen: Wasser und Krone gelten, wo die meisten Säulen sie haben, die Höhen sind Mittelwerte. Im Wald schließt das kleine
    /// Lücken; damit die Waldfläche im Ganzen stimmt, braucht eine Krone in Zellen aus 16 Säulen darum etwas mehr als die Hälfte. Wo es auf eine Säule ankommt,
    /// entscheidet <paramref name="roll"/>. Gibt die Säule zurück, deren Boden für die Zelle steht.
    /// </summary>
    private static Gathered FarCell(ReadOnlySpan<Ground> grounds, ReadOnlySpan<byte> crowns, ReadOnlySpan<ushort> leaves, int side, int at, int cell, double roll)
    {
        int n = cell * cell, wet = 0, crowned = 0;
        for (int dz = 0; dz < cell; dz++)
        for (int dx = 0; dx < cell; dx++)
        {
            int k = at + dz * side + dx;
            if (grounds[k].Flooded) wet++;
            if (crowns[k] > 0) crowned++;
        }
        var (most, tie) = cell == 2 ? (2, 0.4) : (9, 0.7); // geeicht an 240 Gegenden in allen Klimazonen
        bool water = wet * 2 > n || wet * 2 == n && roll < 0.5, crown = crowned > most || crowned == most && roll < tie;
        int ground = 0, tops = 0, spot = -1, under = -1;
        for (int dz = 0; dz < cell; dz++)
        for (int dx = 0; dx < cell; dx++)
        {
            int k = at + dz * side + dx;
            var g = grounds[k];
            if (g.Flooded == water)
            {
                ground += g.Height;
                if (spot < 0) spot = k;
            }
            if (!crown || crowns[k] == 0) continue;
            tops += crowns[k];
            if (under < 0) under = k;
        }
        int dry = water ? wet : n - wet, height = (ground * 2 + dry) / (dry * 2);
        byte tall = crown ? (byte)System.Math.Max(1, (tops * 2 + crowned) / (crowned * 2) - height) : (byte)0;
        return new Gathered(spot, (byte)height, water ? (byte)grounds[spot].Water : (byte)0, tall, crown ? leaves[under] : (ushort)0);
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
        double height = DryHeight(x, z, out int water);
        if (level < FarNoLakes) Lakes(x, z, ref height, ref water, ponds: false);
        return MakeGround(height, water);
    }

    private void FarRoughly(FarTile tile, (int X, int Z, int H)[] spots)
    {
        var key = tile.Key;
        int cell = key.Cell;
        for (int cz = 0; cz < FarLand.Side; cz++)
        for (int cx = 0; cx < FarLand.Side; cx++)
        {
            int i = cz * FarLand.Side + cx, x = key.MinX + (cx - 1) * cell + cell / 2, z = key.MinZ + (cz - 1) * cell + cell / 2;
            var g = FarGroundAt(x, z, key.Level);
            spots[i] = (x, z, g.Height);
            int lowest = System.Math.Min(
                System.Math.Min(FarGroundAt(x - 1, z, key.Level).Height, FarGroundAt(x + 1, z, key.Level).Height),
                System.Math.Min(FarGroundAt(x, z - 1, key.Level).Height, FarGroundAt(x, z + 1, key.Level).Height)), drop = g.Height - lowest;
            tile.Ground[i] = (byte)g.Height;
            tile.Water[i] = g.Flooded ? (byte)g.Water : (byte)0;
            (tile.Top[i], tile.Flank[i]) = FarSurface(x, z, g, drop);
            var (share, height, kind) = CanopyAt(x, z, g, bare: tile.Top[i] == BlockIds.Stone);
            if (share <= Hashing.Unit(8201, x, key.Level, z)) continue; // die Startzahl bleibt draußen: Was hier gewürfelt wird, sieht das Spiel
            tile.Crown[i] = (byte)System.Math.Clamp(System.Math.Round(height), 1, 255);
            tile.Leaves[i] = Trees.Def(kind).Leaves;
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
    /// Anteil des Bodens unter Kronen um eine Stelle, ihre mittlere Höhe und die Baumart, nach denselben Regeln, nach denen Bäume keimen und wachsen
    /// (<see cref="Sprouts"/>, <see cref="SizeAt"/>), aber ohne einen einzelnen zu setzen.
    /// </summary>
    private (double Share, double Height, TreeKind Kind) CanopyAt(int x, int z, in Ground g, bool bare)
    {
        if (bare || g.Height < Sea + 3 || g.Flooded) return default;
        double wood = Woodland(x, z), warmth = Wooded(x, z, wood);
        if (warmth <= 0) return default;
        double share = ClimateTrees(x, z, g.Height, out double line);
        if (IsSteppe(x, z)) share = System.Math.Min(share, WarmthFor(SteppeTrees));
        warmth *= share;
        if (warmth * warmth < 1e-4) return default;
        double deep = SmoothStep(0, WoodsCore, wood), big = warmth * (0.6 + 0.4 * deep), young = warmth * (1 - 0.25 * deep), tall = SmoothStep(-0.1, WoodsCore, wood);
        double room = (0.35 + 0.65 * System.Math.Clamp(RiverAt(x, z).Edge, 0, ShoreTrees) / ShoreTrees) * (0.3 + 0.7 * SmoothStep(0, TreeLineTrees, line - g.Height)) * (0.7 + 0.3 * share);
        var kind = TreeKindAt(x, z, g.Height);
        var (bigArea, bigHeight) = TreeOutline.Typical(kind, (0.3 + 0.44 * tall) * room);
        var (youngArea, youngHeight) = TreeOutline.Typical(kind, (0.32 / 3 + 0.14 * tall) * room);
        double bigs = TreeSites * big * big * bigArea, youngs = YoungSites * young * young * youngArea, crowns = bigs + youngs;
        if (crowns <= 0) return default;
        double covered = CanopyShare(crowns);
        // Große Bäume wachsen zuerst und stehen über den kleinen: Die Höhe liegt über dem Mittel aller Anwärter
        return (covered, (bigs * bigHeight + youngs * youngHeight) / crowns * (1.05 + 0.09 * covered), kind);
    }

    // ---------------- Boden ----------------

    /// <summary>
    /// Oberster Block einer Säule und der darunter, wie die Erzeugung sie setzt (<see cref="GenerateTerrain"/>), aber ohne Firn. Wo Fels offen liegt, steht
    /// <see cref="BlockIds.Stone"/>, bis <see cref="FarFlanks"/> das Gestein einträgt.
    /// </summary>
    private (ushort Top, ushort Flank) FarSurface(int x, int z, in Ground g, int drop)
    {
        var (kind, top, under, _) = SurfaceOf(x, z, g, drop, firn: false);
        if (IsRedClay(x, z, g, kind, top)) return (BlockIds.RedClay, BlockIds.RedClay);
        if (kind != SurfaceKind.River && g.Height >= Sea - 6 && g.Height <= Sea + 1 && ClayAt(x, z)) return (g.Height < Sea ? BlockIds.Clay : top, BlockIds.Clay);
        return (top, under);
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
    /// die oben darauf liegt.
    /// </summary>
    private void FarFlanks(FarTile tile, (int X, int Z, int H)[] spots, bool[]? changed)
    {
        const int side = FarLand.Side;
        int cell = tile.Key.Cell;
        RockColumns? rocks = null;
        (int, int) near = default;
        for (int cz = 0; cz < side; cz++)
        for (int cx = 0; cx < side; cx++)
        {
            int i = cz * side + cx, lowest = tile.Ground[i];
            if (changed?[i] == true) continue; // dort steht schon, was wirklich da ist
            if (cx > 0) lowest = System.Math.Min(lowest, tile.Ground[i - 1]);
            if (cx < side - 1) lowest = System.Math.Min(lowest, tile.Ground[i + 1]);
            if (cz > 0) lowest = System.Math.Min(lowest, tile.Ground[i - side]);
            if (cz < side - 1) lowest = System.Math.Min(lowest, tile.Ground[i + side]);
            bool wall = tile.Ground[i] - lowest >= cell && tile.Water[i] == 0, bare = tile.Top[i] == BlockIds.Stone;
            if (!wall && !bare && tile.Flank[i] != BlockIds.Stone) continue;
            var (x, z, h) = spots[i];
            if (rocks is null || near != (x >> 5, z >> 5))
            {
                near = (x >> 5, z >> 5);
                rocks = cell < S ? new RockColumns(this, near.Item1 * S, near.Item2 * S, near.Item1 * S + S - 1, near.Item2 * S + S - 1) : new RockColumns(this, x, z, x, z, bodies: false);
            }
            rocks.Enter(x, z, h);
            tile.Flank[i] = rocks.At(h - 1, out _);
            if (bare) tile.Top[i] = rocks.At(h, out _);
        }
    }
}
