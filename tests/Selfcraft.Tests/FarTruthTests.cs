using Selfcraft.Core.Gen;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fernland zeigt das Land, das auch die Erzeugung baut: Säule für Säule gegen fertige Chunks gezählt, und über die Stufen hinweg gleich hell und gleich bewaldet.</summary>
public static class FarTruthTests
{
    private const int Wide = 256; // Kantenlänge einer Gegend

    /// <summary>Was in einer Säule der fertigen Welt steht: Boden (unter Wasser der Grund), Wasser, oberster Bodenblock, Krone darüber.</summary>
    private readonly record struct Real(int Ground, int Water, ushort Top, int Crown, ushort Leaves);

    /// <summary>Hier stehen viele Bäume auf Felskanten, ihre Kronen ragen weit über den Wandfuß (Welt 907, 14 Grad).</summary>
    internal static readonly (long Seed, int X, int Z, double Mean) Cliffs = (907, -9984, -4864, 14);

    /// <summary>Verschneiter Gipfel: Unter dem Firn liegt gleich Fels, am Hang daneben Erde und Gras.</summary>
    private static readonly (long Seed, int X, int Z, double Mean) Peak = (20261438, -1324, -2126, 8);

    // Wald und Feld, Laubwald mit Wiesen, heißes Land mit Akazien, kühles Hochland mit Felswänden, Küste, Wald an Felskanten
    private static readonly (long Seed, int X, int Z, double Mean)[] Places = [(4711, 1000, 1000, 9), (99, -7000, 2000, 9), (7, -2000, 800, 28), (12, 500, -9000, 7), (12, -4000, 4000, 16), Cliffs];

    [Test]
    public static void FineTilesMatchTheRealLand()
    {
        const int threads = 4;
        foreach (var (seed, dx, dz, mean) in Places)
        {
            var (gen, far) = Generators(seed, mean);
            int x0 = WorldConstants.WorldCenter + dx & -Wide, z0 = WorldConstants.WorldCenter + dz & -Wide;
            string where = $"Welt {seed} bei {dx}, {dz}";
            var real = new Real[Wide * Wide];
            Parallel.For(0, Wide * Wide / 1024, new ParallelOptions { MaxDegreeOfParallelism = threads }, k => Read(gen, x0, z0, k % (Wide / 32), k / (Wide / 32), real));
            var crowned = real.Where(r => r.Crown > 0).ToList();
            double ground = real.Average(r => r.Ground), wet = real.Count(r => r.Water > 0) / (double)real.Length, wood = crowned.Count / (double)real.Length;
            for (byte level = 0; level <= 1; level++)
            {
                int cell = FarLand.CellSize(level), cells = 0, hit = 0, water = 0, wrongLevel = 0, rocks = 0, rightRock = 0;
                double height = 0, off = 0, crowns = 0, tallest = 0, tall1 = 0;
                var tops = new Dictionary<ushort, double>();
                var every = new Dictionary<ushort, double>();
                var leaves = new Dictionary<ushort, double>();
                foreach (var (tile, i, x, z) in Cells(far, level, x0, z0))
                {
                    var mine = from k in Enumerable.Range(0, cell * cell) select real[(z + k / cell) * Wide + x + k % cell];
                    cells++;
                    Count(every, tile.Top[i]);
                    height += tile.Ground[i];
                    off += System.Math.Abs(tile.Ground[i] - mine.Average(r => r.Ground));
                    if (mine.Any(r => r.Top == tile.Top[i])) hit++;
                    if (Rocks(tile.Top[i])) { rocks++; if (mine.Any(r => r.Top == tile.Top[i])) rightRock++; }
                    if (tile.Water[i] > 0)
                    {
                        water++;
                        if (!mine.Any(r => r.Water == tile.Water[i])) wrongLevel++;
                    }
                    if (tile.Crown[i] == 0) { Count(tops, tile.Top[i]); continue; }
                    crowns += tile.Crown[i];
                    Count(leaves, tile.Leaves[i]);
                    // Eine Krone reicht so hoch, wie noch ein Drittel ihrer Säulen Laub trägt
                    if (mine.Where(r => r.Crown > 0).Select(r => r.Crown).OrderDescending().ToList() is { Count: > 0 } tall) (tallest, tall1) = (tallest + tall[tall.Count / 3], tall1 + 1);
                }
                Near(ground, height / cells, 0.25, $"{where}, Stufe {level}: Bodenhöhe im Mittel");
                Assert.True(off / cells < 0.35, $"{where}, Stufe {level}: Bodenhöhe je Zelle, Abweichung {off / cells:0.00}");
                Near(wet, water / (double)cells, 0.01, $"{where}, Stufe {level}: Anteil Wasser");
                Assert.True(wrongLevel <= 0.03 * water, $"{where}, Stufe {level}: Der Wasserspiegel stimmt, daneben {wrongLevel} von {water} (an Stufen im Bach liegt er um einen Block daneben)");
                Assert.True(hit >= 0.97 * cells, $"{where}, Stufe {level}: Den obersten Block gibt es in der Zelle wirklich, {hit} von {cells}");
                Assert.True(rightRock >= 0.9 * rocks, $"{where}, Stufe {level}: An Felsen das wirkliche Gestein, {rightRock} von {rocks}");
                Same(real.Select(r => r.Top), every, 0.04, $"{where}, Stufe {level}: Böden, auch unter Kronen");
                // Die groben Zellen schließen im Wald kleine Lücken; offen bleiben eher die Felskanten, an denen kein Baum steht. Mit den Absätzen an den Hängen (0.45) sind es mehr als vorher
                // (5,8 statt 4,0 % an der waldigsten Stelle), obwohl der Boden im Ganzen so genau stimmt wie zuvor.
                Same(real.Where(r => r.Crown == 0).Select(r => r.Top), tops, 0.06, $"{where}, Stufe {level}: Böden");
                if (wood < 0.02)
                {
                    Near(wood, leaves.Values.Sum() / cells, 0.01, $"{where}, Stufe {level}: kaum Wald");
                    continue;
                }
                Near(wood, leaves.Values.Sum() / cells, 0.1 * wood, $"{where}, Stufe {level}: Anteil unter Kronen");
                Near(tallest / tall1, crowns / leaves.Values.Sum(), 0.05 * tallest / tall1, $"{where}, Stufe {level}: Höhe der Kronen");
                Same(crowned.Select(r => r.Leaves), leaves, 0.06, $"{where}, Stufe {level}: Laub");
            }
        }
    }

    [Test]
    public static void CrownsHangAndTrunksStandWhereTheyDoInTheWorld()
    {
        foreach (var (seed, dx, dz, mean) in Places)
        {
            var (gen, far) = Generators(seed, mean);
            int x0 = WorldConstants.WorldCenter + dx & -Wide, z0 = WorldConstants.WorldCenter + dz & -Wide;
            var real = new Tree[Wide * Wide];
            Parallel.For(0, Wide * Wide / 1024, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
            {
                int cx = k % (Wide / 32), cz = k / (Wide / 32);
                Chunk[] stack = [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos((x0 >> 5) + cx, y, (z0 >> 5) + cz)))];
                for (int i = 0; i < 1024; i++) real[(cz * 32 + (i >> 5)) * Wide + cx * 32 + (i & 31)] = TreeIn(stack, i);
            });
            if (real.Count(r => r.Top > 0) < 0.02 * real.Length) continue;
            // Wo ein Stamm mit seiner kleinsten Ecke steht: Säulen eines dicken gehören zusammen
            bool Trunk(int x, int z, ushort log) => x >= 0 && z >= 0 && real[z * Wide + x].Trunk == log;
            var trunks = (from z in Enumerable.Range(0, Wide) from x in Enumerable.Range(0, Wide) let log = real[z * Wide + x].Trunk where log != 0 && !Trunk(x - 1, z, log) && !Trunk(x, z - 1, log)
                          select (X: x, Z: z)).ToDictionary(t => t, t => real[t.Z * Wide + t.X].Trunk);
            for (byte level = 0; level <= 1; level++)
            {
                int cell = FarLand.CellSize(level), crowns = 0, same = 0, stems = 0, right = 0, thick = 0, rightThick = 0, missing = 0;
                double under = 0, realUnder = 0, solid = 0, air = 0; // Luft in der Füllung, bis zum Boden und bis zur Unterkante
                foreach (var (tile, i, x, z) in Cells(far, level, x0, z0))
                {
                    var mine = (from k in Enumerable.Range(0, cell * cell) select real[(z + k / cell) * Wide + x + k % cell]).ToList();
                    int ground = tile.Ground[i], from = ground + tile.Under[i] + 1, to = ground + tile.Crown[i];
                    Assert.True(tile.Crown[i] == 0 || tile.Under[i] < tile.Crown[i], "Unter der Oberkante bleibt immer Laub");
                    Assert.True(tile.Wood[i] == 0 || tile.Under[i] > 0, "Ein Stamm steht nur, wo Luft unter der Krone ist");
                    Assert.True(tile.Wood[i] != 0 || tile.Crown[i] > 0 || tile.Under[i] == 0 && tile.Stem[i] == 0, "Ohne Baum steht dort nichts");
                    if (tile.Wood[i] != 0)
                    {
                        stems++;
                        int sx = x + (tile.Stem[i] & 7), sz = z + (tile.Stem[i] >> 3 & 7);
                        bool here = trunks.GetValueOrDefault((sx, sz)) == tile.Wood[i];
                        if (here) right++;
                        if (here && sx < Wide - 1)
                        {
                            thick++;
                            if ((tile.Stem[i] & FarTile.ThickStem) != 0 == Trunk(sx + 1, sz, tile.Wood[i])) rightThick++;
                        }
                    }
                    else if (tile.Under[i] > 0 && Enumerable.Range(0, cell * cell).Any(k => trunks.ContainsKey((x + k % cell, z + k / cell)))) missing++;
                    var lows = mine.Where(r => r.Top > 0 && r.Trunk == 0).Select(r => r.Low).Order().ToList();
                    if (tile.Crown[i] == 0 || lows.Count == 0) continue;
                    crowns++;
                    int low = lows[lows.Count / 3];
                    if (System.Math.Abs(low - from) <= 1) same++;
                    (under, realUnder) = (under + tile.Under[i], realUnder + low - ground - 1);
                    for (int y = ground + 1; y <= to; y++)
                    {
                        double part = mine.Count(r => (r.Blocks[y >> 6] >> y & 1) != 0) / (double)mine.Count;
                        solid += 1 - part;
                        if (y >= from) air += 1 - part;
                    }
                }
                string text = $"Welt {seed} bei {dx}, {dz}, Stufe {level}";
                Assert.True(crowns > 100 && stems > 100, $"{text}: genug Bäume verglichen, {crowns} Zellen und {stems} Stämme");
                Near(realUnder / crowns, under / crowns, 0.05 * realUnder / crowns, $"{text}: Luft unter den Kronen");
                Assert.True(same >= 0.9 * crowns, $"{text}: Die Unterkante stimmt auf einen Block, {same} von {crowns} Zellen");
                Assert.True(air <= 0.45 * solid, $"{text}: In der Krone steckt wenig Luft, {air / crowns:0.0} Blöcke je Zelle und bis zum Boden gefüllt {solid / crowns:0.0}");
                Assert.True(right >= 0.97 * stems, $"{text}: Wo ein Stamm steht, steht wirklich dieser, {right} von {stems}");
                Assert.True(rightThick >= 0.99 * thick, $"{text}: und so dick, {rightThick} von {thick}");
                Assert.True(missing <= 0.02 * stems, $"{text}: kein Stamm fehlt unter einer Krone, {missing} neben {stems}");
            }
        }
    }

    /// <summary>
    /// Ein Baum in einer Säule der fertigen Welt: oberster Block, unterster der Krone (die Höhe, ab der eine Füllung bis oben am wenigsten Luft füllt und Laub
    /// auslässt), Holz des Stamms, der hier am Boden steht, und welche Höhen er belegt.
    /// </summary>
    private readonly record struct Tree(int Top, int Low, ushort Trunk, ulong[] Blocks);

    private static Tree TreeIn(Chunk[] stack, int i)
    {
        ushort At(int y) => stack[y >> 5].Get(i & 31, y & 31, i >> 5) is var id && WildStuffs.IsResinLog(id) ? WildStuffs.PlainLog(id) : id; // Harz sieht man aus der Ferne nicht
        int y = WorldConstants.ChunkColumnHeight * 32 - 1, top = 0;
        var blocks = new ulong[4];
        var leaves = new List<int>();
        for (; y > 0 && !(Wet(At(y)) || BlockRegistry.IsSolid(At(y)) && !Trees.IsLeaves(At(y)) && !Trees.IsLog(At(y))); y--)
        {
            if (!Trees.IsLeaves(At(y)) && !Trees.IsLog(At(y))) continue;
            top = System.Math.Max(top, y);
            blocks[y >> 6] |= 1UL << y;
            if (Trees.IsLeaves(At(y))) leaves.Add(y);
        }
        if (top <= y + 1) return new Tree(0, 0, 0, blocks);
        ushort log = At(y + 1);
        if (!Trees.IsLog(log) || At(y + 2) != log || At(y + 3) != log) log = 0;
        int Wrong(int low) => leaves.Count(l => l < low) + Enumerable.Range(low, top - low + 1).Count(k => At(k) == BlockIds.Air);
        int low = leaves.Count > 0 ? leaves.OrderBy(Wrong).ThenByDescending(l => l).First() : Enumerable.Range(0, top).Select(k => top - k).TakeWhile(k => Trees.IsLog(At(k))).Last();
        return new Tree(top, low, log, blocks);
    }

    [Test]
    public static void EveryLevelIsAsBrightAndAsWoodedAsTheNext()
    {
        const int span = 2048; // eine Kachel der Stufe 4
        foreach (var (seed, dx, dz, mean) in Places[..3])
        {
            var (_, far) = Generators(seed, mean);
            int x0 = WorldConstants.WorldCenter + dx & -span, z0 = WorldConstants.WorldCenter + dz & -span;
            string where = $"Welt {seed} bei {dx}, {dz}";
            (double Light, double Wood, double Tall, double Water, double Ground)? finer = null;
            for (byte level = 1; level <= 4; level++)
            {
                int tiles = span / FarLand.SpanOf(level);
                var sums = new double[6];
                Parallel.For(0, tiles * tiles, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
                {
                    var tile = far.FarTileAt(new FarKey(level, x0 / FarLand.SpanOf(level) + k % tiles, z0 / FarLand.SpanOf(level) + k / tiles));
                    var own = new double[6];
                    for (int cz = 0; cz < FarLand.Cells; cz++)
                    for (int cx = 0; cx < FarLand.Cells; cx++)
                    {
                        int i = FarTile.At(cx, cz);
                        own[0]++;
                        own[1] += Light(tile.Crown[i] > 0 ? tile.Leaves[i] : tile.Water[i] > 0 ? BlockIds.Water : tile.Top[i]);
                        if (tile.Crown[i] > 0) (own[2], own[3]) = (own[2] + 1, own[3] + tile.Crown[i]);
                        if (tile.Water[i] > 0) own[4]++;
                        own[5] += tile.Ground[i];
                    }
                    lock (sums) for (int i = 0; i < sums.Length; i++) sums[i] += own[i];
                });
                var now = (Light: sums[1] / sums[0], Wood: sums[2] / sums[0], Tall: sums[3] / sums[2], Water: sums[4] / sums[0], Ground: sums[5] / sums[0]);
                string text = $"{where}, Stufe {level}";
                if (finer is { } f)
                {
                    Near(f.Light, now.Light, 0.03 * f.Light, $"{text}: Helligkeit wie eine Stufe feiner");
                    Near(f.Wood, now.Wood, 0.08 * f.Wood + 0.005, $"{text}: Waldfläche wie eine Stufe feiner");
                    Near(f.Tall, now.Tall, 0.08 * f.Tall, $"{text}: Kronenhöhe wie eine Stufe feiner");
                    Near(f.Water, now.Water, 0.012, $"{text}: Wasserfläche wie eine Stufe feiner");
                    Near(f.Ground, now.Ground, 0.4, $"{text}: Bodenhöhe wie eine Stufe feiner");
                }
                finer = now;
            }
        }
    }

    [Test]
    public static void TreesOnCliffsDoNotTurnTheRockBelowGreen()
    {
        var (gen, far) = Generators(Cliffs.Seed, Cliffs.Mean);
        int x0 = WorldConstants.WorldCenter + Cliffs.X & -Wide, z0 = WorldConstants.WorldCenter + Cliffs.Z & -Wide;
        var air = new int[Wide * Wide];
        Parallel.For(0, Wide * Wide / 1024, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            int cx = k % (Wide / 32), cz = k / (Wide / 32);
            Chunk[] stack = [.. Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Select(y => gen.Generate(new ChunkPos((x0 >> 5) + cx, y, (z0 >> 5) + cz)))];
            for (int i = 0; i < 1024; i++) air[(cz * 32 + (i >> 5)) * Wide + cx * 32 + (i & 31)] = UnderLeaves(stack, i).Air;
        });
        int hanging = 0, green = 0;
        foreach (var (tile, i, x, z) in Cells(far, 0, x0, z0))
        {
            if (Enumerable.Range(0, 4).Count(k => air[(z + k / 2) * Wide + x + k % 2] >= 20) < 3) continue;
            hanging++;
            if (tile.Crown[i] - tile.Under[i] > 20) green++;
        }
        Assert.True(hanging >= 30, $"Kronen ragen über hohe Felswände ({hanging} Zellen)");
        Assert.True(green <= 0.1 * hanging, $"Dort ist die Wand Fels und kein Laub, {green} von {hanging} Zellen sind vom Fuß bis oben grün");
    }

    /// <summary>So viele Blöcke Luft liegen zwischen dem untersten Laub einer Säule und dem Boden darunter (0 ohne Baum), und wie hoch der Boden liegt.</summary>
    internal static (int Air, int Ground) UnderLeaves(Chunk[] stack, int i)
    {
        int y = WorldConstants.ChunkColumnHeight * 32 - 1, low = 0;
        for (; y > 0; y--)
        {
            ushort id = stack[y >> 5].Get(i & 31, y & 31, i >> 5);
            if (Trees.IsLeaves(id) || Trees.IsLog(id)) low = y;
            else if (Wet(id) || BlockRegistry.IsSolid(id)) break;
        }
        return (low == 0 ? 0 : low - y - 1, y);
    }

    [Test]
    public static void WallsShowTheRealBedsAndTheGroundItsRealLitter()
    {
        foreach (var (seed, dx, dz, mean) in new[] { Cliffs, Places[3], Peak })
        {
            var (gen, far) = Generators(seed, mean);
            int x0 = WorldConstants.WorldCenter + dx & -Wide, z0 = WorldConstants.WorldCenter + dz & -Wide;
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort Block(int x, int y, int z)
            {
                var at = new BlockPos(x, y, z).Chunk;
                if (!chunks.TryGetValue(at, out var chunk)) chunks[at] = chunk = gen.Generate(at);
                return chunk.Get(x & 31, y & 31, z & 31);
            }
            bool Solid(int x, int y, int z) => Block(x, y, z) is var id && BlockRegistry.IsSolid(id) && !Trees.IsLeaves(id) && !Trees.IsLog(id) && id != BlockIds.SnowLayer;
            for (byte level = 0; level <= FarTile.LayersUntil; level++)
            {
                string where = $"Welt {seed} bei {dx}, {dz}, Stufe {level}";
                int cell = FarLand.CellSize(level), thinnest = cell / 2, walls = 0, heights = 0, right = 0, plain = 0, thin = 0, layers = 0;
                double litter = 0, open = 0;
                foreach (var (tile, i, x, z) in Cells(far, level, x0, z0))
                {
                    if (tile.Water[i] == 0)
                    {
                        open++;
                        litter += System.Math.Abs(tile.Litter[i] / 31.0 - gen.ForestFloor(x0 + x + cell / 2, z0 + z + cell / 2));
                    }
                    int lowest = new[] { i - 1, i + 1, i - FarLand.Side, i + FarLand.Side }.Min(k => tile.Ground[k]), drop = tile.Ground[i] - lowest;
                    var beds = tile.LayersAt(i).ToArray();
                    Assert.True(beds.Length > 0 == (tile.Water[i] == 0 && drop >= System.Math.Max(4, cell)), $"{where}: Schichten gibt es genau an hohen Wänden, hier {beds.Length} bei {drop} Blöcken");
                    if (beds.Length == 0) continue;
                    layers += beds.Length;
                    Assert.True(beds[^1].Low == lowest + 1 && beds[0].Low <= tile.Ground[i], $"{where}: Sie reichen vom Boden bis zum tiefsten Nachbarn");
                    for (int k = 1; k < beds.Length; k++) Assert.True(beds[k].Low < beds[k - 1].Low && beds[k].Block != beds[k - 1].Block, $"{where}: von oben nach unten, jede anders als die vorige");
                    for (int k = 0, top = tile.Ground[i]; k < beds.Length; top = beds[k++].Low - 1) if (top - beds[k].Low + 1 < thinnest && beds.Length > 1) thin++;
                    walls++;
                    // Höhe für Höhe gegen die Blöcke der Zelle, neben denen wirklich Luft ist. Firn zählt nicht, er hängt am Tag
                    for (int y = tile.Ground[i], k = 0; y > lowest; y--)
                    {
                        while (k < beds.Length - 1 && y < beds[k].Low) k++;
                        var real = new HashSet<ushort>();
                        for (int c = 0; c < cell * cell; c++)
                        {
                            int bx = x0 + x + c % cell, bz = z0 + z + c / cell;
                            if (Solid(bx, y, bz) && !(Solid(bx + 1, y, bz) && Solid(bx - 1, y, bz) && Solid(bx, y, bz + 1) && Solid(bx, y, bz - 1))) real.Add(Grassy(gen, Block(bx, y, bz), bx, bz));
                        }
                        if (real.Count == 0 || real.Contains(BlockIds.Firn)) continue;
                        heights++;
                        if (real.Contains(beds[k].Block)) right++;
                        if (real.Contains(tile.Flank[i])) plain++;
                    }
                }
                Console.WriteLine($"    {where}: {walls} Wände, {right / (double)heights:P1} der Höhen richtig");
                Assert.True(walls > 50, $"{where}: hier gibt es Wände, {walls}");
                // In der gröbsten dieser Stufen fehlen Schichten unter vier Blöcken, und manche Wand besteht nur aus solchen
                Assert.True(right >= new[] { 0.95, 0.85, 0.73 }[level] * heights, $"{where}: Die Wand zeigt, was dort wirklich frei steht, auf {right} von {heights} Höhen (mit einem Block je Wand {plain})");
                Assert.True(thin <= 0.02 * layers, $"{where}: keine zu dünnen Schichten, {thin} von {layers}");
                Assert.True(litter / open < 0.05, $"{where}: Laubstreu wie in der Welt, {litter / open:0.000} daneben");
            }
        }
    }

    [Test]
    public static void NeighboursAgreeOnTheirSharedEdge()
    {
        var (_, far) = Generators(4711, 9);
        for (byte level = 0; level <= 4; level++)
        {
            var key = new FarKey(level, WorldConstants.WorldCenter / FarLand.SpanOf(level), WorldConstants.WorldCenter / FarLand.SpanOf(level));
            FarTile a = far.FarTileAt(key), b = far.FarTileAt(key with { X = key.X + 1 });
            for (int cz = 0; cz < FarLand.Cells; cz++)
            foreach (var (mine, other) in new[] { (FarTile.At(FarLand.Cells, cz), FarTile.At(0, cz)), (FarTile.At(FarLand.Cells - 1, cz), FarTile.At(-1, cz)) })
                Assert.True(a.Ground[mine] == b.Ground[other] && a.Water[mine] == b.Water[other] && a.Crown[mine] == b.Crown[other] && a.Top[mine] == b.Top[other] && a.Leaves[mine] == b.Leaves[other]
                    && a.Under[mine] == b.Under[other] && a.Wood[mine] == b.Wood[other] && a.Stem[mine] == b.Stem[other] && a.Litter[mine] == b.Litter[other],
                    $"Stufe {level}, Zeile {cz}: Der Rand gehört beiden Kacheln und sieht in beiden gleich aus");
        }
    }

    private static (TerrainGenerator Real, TerrainGenerator Far) Generators(long seed, double mean) =>
        // ohne Bauwerke: die prüft FarBuiltTests, hier geht es um das gewachsene Land
        (new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, StructureDefs = [] }, new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, StructureDefs = [], Distant = true });

    private static void Read(TerrainGenerator gen, int x0, int z0, int cx, int cz, Real[] into)
    {
        var stack = new Chunk?[WorldConstants.ChunkColumnHeight];
        for (int y = 0; y < stack.Length; y++) stack[y] = gen.Generate(new ChunkPos((x0 >> 5) + cx, y, (z0 >> 5) + cz));
        var columns = new MapColumn[1024];
        MapGround.Read(stack, columns);
        for (int i = 0; i < columns.Length; i++)
        {
            ushort At(int y) => stack[y >> 5]!.Get(i & 31, y & 31, i >> 5);
            var c = columns[i];
            ushort seen = At(c.Top);
            bool tree = Trees.IsLeaves(seen) || Trees.IsLog(seen);
            int y = tree ? c.Ground : c.Top, water = 0;
            if (Wet(At(y))) water = y;
            while (y > 0 && (Wet(At(y)) || !BlockRegistry.IsSolid(At(y)))) y--;
            into[(cz * 32 + (i >> 5)) * Wide + cx * 32 + (i & 31)] = new Real(y, water, Grassy(gen, At(y), (x0 >> 5) * 32 + cx * 32 + (i & 31), (z0 >> 5) * 32 + cz * 32 + (i >> 5)), tree && c.Top > y + 1 ? c.Top - y : 0, seen);
        }
    }

    /// <summary>Waldboden ist in der Ferne das Gras darunter: Laub und Nadeln malt dort die Streu.</summary>
    private static ushort Grassy(TerrainGenerator gen, ushort id, int x, int z) => Meadow.IsFloor(id) ? gen.TopAt(x, z) : id;

    private static bool Wet(ushort id) => BlockRegistry.IsLiquid(id) || BlockIds.IsIce(id);

    private static bool Rocks(ushort id) => BlockRegistry.IsRock(id);

    private static IEnumerable<(FarTile Tile, int I, int X, int Z)> Cells(TerrainGenerator far, byte level, int x0, int z0)
    {
        int span = FarLand.SpanOf(level), cell = FarLand.CellSize(level);
        for (int kz = z0 / span; kz * span < z0 + Wide; kz++)
        for (int kx = x0 / span; kx * span < x0 + Wide; kx++)
        {
            var tile = far.FarTileAt(new FarKey(level, kx, kz));
            for (int cz = 0; cz < FarLand.Cells; cz++)
            for (int cx = 0; cx < FarLand.Cells; cx++) yield return (tile, FarTile.At(cx, cz), kx * span + cx * cell - x0, kz * span + cz * cell - z0);
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, double> Lights = new();

    private static double Light(ushort block) => Lights.GetOrAdd(block, static id =>
    {
        var (r, g, b) = TextureAtlas.AverageColor(BlockRegistry.Get(id).TileTop);
        return 0.3 * r + 0.59 * g + 0.11 * b;
    });

    private static void Count(Dictionary<ushort, double> into, ushort id) => into[id] = into.GetValueOrDefault(id) + 1;

    private static void Near(double want, double got, double play, string what) => Assert.True(System.Math.Abs(want - got) <= play, $"{what}: {got:0.000} statt {want:0.000}");

    /// <summary>Beide Verteilungen sind bis auf diesen Anteil gleich.</summary>
    private static void Same(IEnumerable<ushort> real, Dictionary<ushort, double> far, double play, string what)
    {
        var want = new Dictionary<ushort, double>();
        foreach (ushort id in real) Count(want, id);
        double a = want.Values.Sum(), b = far.Values.Sum();
        double differs = want.Keys.Union(far.Keys).Sum(id => System.Math.Abs(want.GetValueOrDefault(id) / a - far.GetValueOrDefault(id) / b)) / 2;
        Assert.True(differs <= play, $"{what}: {100 * differs:0.0} % sind anders verteilt");
    }
}
