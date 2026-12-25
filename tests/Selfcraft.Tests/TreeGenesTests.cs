using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Baumgene: Kein Baum gleicht dem anderen, jeder ist in sich ganz, größer heißt größer, und jeder lässt sich sauber fällen.</summary>
public static class TreeGenesTests
{
    private const int Dice = 40;
    private static readonly double[] Sizes = [0, 0.25, 0.5, 0.75, 1];
    private static readonly TreeKind[] Kinds = Enum.GetValues<TreeKind>();

    /// <summary>Arten, die sich nur wenig ändern sollen: kein dicker Stamm, keine Wurzeln.</summary>
    private static bool IsModest(TreeKind k) => k is TreeKind.MedCypress or TreeKind.GreenBamboo or TreeKind.BrownBamboo;

    private static bool IsBroadleaf(TreeKind k) =>
        k is TreeKind.Oak or TreeKind.Birch or TreeKind.Maple or TreeKind.CrimsonKing or TreeKind.Walnut or TreeKind.Acacia or TreeKind.Kapok or TreeKind.Purpleheart or TreeKind.Ebony;

    private static TreePlan Plan(TreeKind kind, double size, int i) => new(kind, size, Hashing.Hash(77, (int)kind, i, 1));

    private static List<(int Dx, int Dy, int Dz, ushort Id)> Shape(TreePlan plan, Func<int, int, int>? ground = null) =>
        Trees.Shape(plan, (x, y, z) => Hashing.Unit((long)plan.Dice, x, y + 40, z), ground);

    private static IEnumerable<(int X, int Y, int Z)> Around((int X, int Y, int Z) p)
    {
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if (x != 0 || y != 0 || z != 0) yield return (p.X + x, p.Y + y, p.Z + z);
    }

    /// <summary>Wie viele Schritte jede Stelle aus <paramref name="room"/> von <paramref name="from"/> entfernt ist.</summary>
    private static Dictionary<(int X, int Y, int Z), int> Steps(IEnumerable<(int X, int Y, int Z)> from, HashSet<(int X, int Y, int Z)> room)
    {
        var steps = from.ToDictionary(p => p, _ => 0);
        var queue = new Queue<(int X, int Y, int Z)>(steps.Keys);
        while (queue.TryDequeue(out var p))
            foreach (var n in Around(p))
                if (room.Contains(n) && steps.TryAdd(n, steps[p] + 1)) queue.Enqueue(n);
        return steps;
    }

    [Test]
    public static void EveryTreeIsWhole()
    {
        foreach (var kind in Kinds)
        foreach (double size in Sizes)
        for (int i = 0; i < Dice; i++)
        {
            var plan = Plan(kind, size, i);
            var shape = Shape(plan);
            int trunk = Trees.TrunkHeight(plan), w = Trees.TrunkWidth(plan);
            string what = $"{Trees.Name(kind)} {size}, Würfel {i}";
            var cells = shape.Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
            Assert.Equal(shape.Count, cells.Count, what + ": kein Block doppelt");
            Assert.True(shape.All(b => System.Math.Abs(b.Dx) <= Trees.MaxReach && System.Math.Abs(b.Dz) <= Trees.MaxReach && b.Dy >= 0 && b.Dy < trunk + Trees.MaxAboveTop
                                       && b.Dy < Trees.MaxHeight), what + ": im Rand der Welterzeugung");
            Assert.True(shape.Count < Trees.MaxBlocks, $"{what}: nicht größer als die Suche beim Fällen ({shape.Count})");
            Assert.True(shape.All(b => b.Id == Trees.LogOf(kind) || b.Id == Trees.Def(kind).Leaves || kind == TreeKind.Oak && b.Id == BlockIds.BranchyLeaves),
                what + ": nur eigenes Holz und Laub");
            var wood = shape.Where(b => Trees.IsLog(b.Id)).Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
            var leaves = cells.Except(wood).ToHashSet();
            Assert.True(leaves.Count >= 5, what + ": hat Laub");
            Assert.True(leaves.Max(l => l.Dy) >= wood.Max(l => l.Dy), what + ": oben ist Laub, kein kahler Stock");
            Assert.Equal(wood.Count, Steps([(0, 0, 0)], wood).Count, what + ": alles Holz hängt am Stamm");
            var hold = Steps(wood, leaves);
            Assert.True(leaves.All(l => hold.TryGetValue(l, out int far) && far <= 4), what + ": alles Laub hängt nah am Holz");

            // Der Fuß: senkrecht, wie breit er sein soll, ringsum höchstens zwei Blöcke hohe Wurzeln
            int straight = Trees.StraightTrunk(plan);
            Assert.True(straight >= 3 && Enumerable.Range(0, straight).All(y => wood.Contains((0, y, 0))), what + ": der Stamm steht senkrecht auf seinem Fuß");
            Assert.True(w is 1 or 2 && Enumerable.Range(0, 3).All(y => Enumerable.Range(0, w * w).All(c => wood.Contains((c % w, y, c / w)))), what + ": so breit wie angesagt");
            var roots = wood.Where(b => b.Dy == 0 && ((uint)b.Dx >= w || (uint)b.Dz >= w)).Select(b => (b.Dx, b.Dz)).ToHashSet();
            Assert.True(roots.SetEquals(Trees.RootColumns(plan)), what + ": Wurzeln, wo sie angesagt sind");
            Assert.True(roots.All(r => !wood.Contains((r.Dx, 2, r.Dz))), what + ": eine Wurzel sieht nie wie ein Stamm aus");
            Assert.True(roots.All(r => System.Math.Max(System.Math.Abs(r.Dx), System.Math.Abs(r.Dz)) <= 4), what + ": Wurzeln laufen am Stammfuß aus");
            if (size == 0) Assert.True(roots.Count == 0 && (w == 1 || kind == TreeKind.Redwood), what + ": ein junger Baum hat weder Wurzeln noch dicken Stamm");
            if (size == 1 && !IsModest(kind)) Assert.True(roots.Count >= 3, what + ": ein Riese hat Wurzeln");
        }
    }

    /// <summary>
    /// Im oberen Drittel der Krone ist der Stamm eingewachsen: An mindestens drei seiner vier Seiten ist Laub oder Holz. Sonst sieht ein Baum aus
    /// wie ein Pfahl, den man durch die Krone gestoßen hat. Geprüft wird alles Holz, das senkrecht weitergeht: der ganze Stamm und die Stufen der Äste.
    /// </summary>
    [Test]
    public static void CrownsHideTheirTrunkOnTop()
    {
        foreach (var kind in Kinds)
        {
            // Bambus: ein Rohr, das zwischen den Knoten kahl ist. Akazie: ein Schirm aus zwei Lagen auf kahlem Stamm, da gibt es kein Drittel
            if (kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo or TreeKind.Acacia) continue;
            foreach (double size in Sizes)
            for (int i = 0; i < Dice * 3; i++)
            {
                var shape = Shape(Plan(kind, size, i));
                var cells = shape.Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
                var wood = shape.Where(b => Trees.IsLog(b.Id)).Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
                var leaves = shape.Where(b => Trees.IsLeaves(b.Id)).ToList();
                int low = leaves.Min(b => b.Dy), high = leaves.Max(b => b.Dy);
                double third = high + 1 - (high + 1 - low) / 3.0;
                // die Birke soll fast ganz geschlossen sein, auch ihre Äste schauen nicht heraus
                bool all = kind == TreeKind.Birch;
                if (all) third = high + 1 - (high + 1 - low) * 0.7;
                foreach (var (x, y, z) in wood.Where(p => p.Dy >= third && (all || wood.Contains((p.Dx, p.Dy + 1, p.Dz)) || wood.Contains((p.Dx, p.Dy - 1, p.Dz)))))
                {
                    int closed = (cells.Contains((x + 1, y, z)) ? 1 : 0) + (cells.Contains((x - 1, y, z)) ? 1 : 0) + (cells.Contains((x, y, z + 1)) ? 1 : 0) + (cells.Contains((x, y, z - 1)) ? 1 : 0);
                    Assert.True(closed >= 3, $"{Trees.Name(kind)} {size}, Würfel {i}: der Stamm bei ({x}, {y}, {z}) ist nur an {closed} Seiten bedeckt (Krone {low} bis {high})");
                    Assert.True(cells.Contains((x, y + 1, z)), $"{Trees.Name(kind)} {size}, Würfel {i}: der Stamm endet bei ({x}, {y}, {z}) nicht kahl");
                }
            }
        }
    }

    /// <summary>Auch Birken wachsen mit ihrer Größe, bleiben aber schlank: eine Säule dick, viel schmaler als die Eiche und dabei höher.</summary>
    [Test]
    public static void BigBirchesStaySlender()
    {
        double birch = 0, oak = 0, birchHeight = 0, oakHeight = 0;
        for (int i = 0; i < Dice; i++)
        {
            var (b, o) = (Plan(TreeKind.Birch, 1, i), Plan(TreeKind.Oak, 1, i));
            Assert.True(Sizes.All(s => Trees.TrunkWidth(b with { Size = s }) == 1), "eine Birke steht immer auf einer Säule");
            Assert.Equal(2, Trees.TrunkWidth(o), "eine Rieseneiche auf 2 × 2");
            birch += Trees.Footprint(b) / Dice;
            oak += Trees.Footprint(o) / Dice;
            birchHeight += (double)Trees.TrunkHeight(b) / Dice;
            oakHeight += (double)Trees.TrunkHeight(o) / Dice;
            Assert.True(Trees.Footprint(b) < Trees.Footprint(o), $"Würfel {i}: die Birke braucht weniger Platz");
        }
        Assert.True(birch < oak * 0.65 && birchHeight > oakHeight, $"große Birke {birch:0.0} breit und {birchHeight:0.0} hoch, große Eiche {oak:0.0} und {oakHeight:0.0}");
    }

    [Test]
    public static void SizeMakesThemGrow()
    {
        foreach (var kind in Kinds)
        {
            var mean = new List<(double Height, double Blocks)>();
            foreach (double size in Sizes)
            {
                var shapes = Enumerable.Range(0, Dice).Select(i => Shape(Plan(kind, size, i))).ToList();
                mean.Add((shapes.Average(s => s.Max(b => b.Dy) + 1), shapes.Average(s => s.Count)));
            }
            for (int k = 1; k < mean.Count; k++)
                Assert.True(mean[k].Height > mean[k - 1].Height && mean[k].Blocks > mean[k - 1].Blocks, $"{Trees.Name(kind)}: größer wird größer ({string.Join(" ", mean)})");
            double ratio = mean[4].Height / mean[2].Height;
            Assert.True(ratio >= 1.4, $"{Trees.Name(kind)}: ein Riese überragt den gewöhnlichen deutlich ({ratio:0.00}-mal)");
            Assert.True(IsModest(kind) || mean[4].Blocks > mean[2].Blocks * 2.5, $"{Trees.Name(kind)}: und trägt viel mehr Krone ({mean[2].Blocks:0} zu {mean[4].Blocks:0} Blöcke)");
            for (int i = 0; i < Dice; i++)
            {
                var h = Sizes.Select(s => Trees.TrunkHeight(Plan(kind, s, i))).ToList();
                Assert.True(h[0] < h[2] && h[2] < h[4] && h.SequenceEqual(h.Order()), $"{Trees.Name(kind)} {i}: derselbe Baum wächst mit seiner Größe ({string.Join(" ", h)})");
            }
        }
        foreach (var kind in Kinds.Where(k => IsBroadleaf(k) && k is not (TreeKind.Birch or TreeKind.Ebony or TreeKind.Acacia)).Append(TreeKind.Redwood))
            Assert.True(Enumerable.Range(0, Dice).All(i => Trees.TrunkWidth(Plan(kind, 1, i)) == 2), $"{Trees.Name(kind)}: Riesen stehen auf 2 × 2 Säulen");
    }

    [Test]
    public static void NoTwoTreesAreAlike()
    {
        foreach (var kind in Kinds)
        foreach (double size in Sizes)
        {
            // derselbe Rand für alle: verschieden macht sie nur der Würfel
            var seen = Enumerable.Range(0, Dice).Select(i => string.Join(";", Trees.Shape(Plan(kind, size, i), (_, _, _) => 0.7).Order())).ToHashSet();
            int least = IsBroadleaf(kind) ? 30 : IsModest(kind) ? 4 : 25;
            Assert.True(seen.Count >= least, $"{Trees.Name(kind)} {size}: {seen.Count} verschiedene Formen aus {Dice} Würfen");
            Assert.True(Trees.Shape(Plan(kind, size, 3), (_, _, _) => 0.7).SequenceEqual(Trees.Shape(Plan(kind, size, 3), (_, _, _) => 0.7)), $"{Trees.Name(kind)}: gleicher Plan, gleicher Baum");
        }
    }

    /// <summary>Der angesagte Platzbedarf ist der mittlere Halbmesser der Krone, auf etwa einen Block genau.</summary>
    [Test]
    public static void FootprintIsTheCrown()
    {
        foreach (var kind in Kinds)
        foreach (double size in Sizes)
        {
            double said = 0, real = 0;
            for (int i = 0; i < Dice; i++)
            {
                var plan = Plan(kind, size, i);
                double c = (Trees.TrunkWidth(plan) - 1) / 2.0;
                var leaves = Shape(plan).Where(b => Trees.IsLeaves(b.Id)).Select(b => (X: b.Dx - c, Z: b.Dz - c)).ToList();
                said += Trees.Footprint(plan) / Dice;
                for (int a = 0; a < 8; a++)
                {
                    var (ux, uz) = (System.Math.Cos(a * System.Math.PI / 4), System.Math.Sin(a * System.Math.PI / 4));
                    real += leaves.Where(l => System.Math.Abs(l.X * uz - l.Z * ux) < 1.2).Select(l => l.X * ux + l.Z * uz + 0.5).DefaultIfEmpty(0).Max() / 8 / Dice;
                }
            }
            Assert.True(System.Math.Abs(said - real) <= 1, $"{Trees.Name(kind)} {size}: Platzbedarf {said:0.0}, Krone {real:0.0}");
        }
    }

    /// <summary>Am Hang liegen Wurzeln auf dem Boden, Äste halten Abstand, und in Fels und Wasser wächst nichts.</summary>
    [Test]
    public static void RootsAndBranchesFollowTheGround()
    {
        int climbed = 0, sank = 0;
        foreach (var kind in Kinds)
        for (int i = 0; i < Dice; i++)
        {
            double fx = (Hashing.Unit(5, i, 0, 0) - 0.5) * 1.6, fz = (Hashing.Unit(5, i, 1, 0) - 0.5) * 1.6;
            int Ground(int x, int z) => x >= 3 && i % 5 == 0 ? Trees.NoGround : (int)System.Math.Round(x * fx + z * fz);
            var plan = Plan(kind, i % 2 == 0 ? 1 : 0.6, i);
            int w = Trees.TrunkWidth(plan);
            var shape = Shape(plan, Ground);
            string what = $"{Trees.Name(kind)} {i}, Hang {fx:0.0}/{fz:0.0}";
            var wood = shape.Where(b => Trees.IsLog(b.Id)).Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
            Assert.Equal(wood.Count, Steps([(0, 0, 0)], wood).Count, what + ": alles Holz hängt am Stamm");
            Assert.True(shape.All(b => b.Dy >= -Trees.MaxBelow), what + ": nicht tiefer als der Rand");
            Assert.True(shape.Where(b => Trees.IsLeaves(b.Id)).All(b => b.Dy >= Ground(b.Dx, b.Dz)), what + ": kein Laub im Hang");
            foreach (var column in wood.Where(b => (uint)b.Dx >= w || (uint)b.Dz >= w).GroupBy(b => (b.Dx, b.Dz)))
            {
                int g = Ground(column.Key.Dx, column.Key.Dz);
                var ys = column.Select(b => b.Dy).ToHashSet();
                if (!ys.Contains(g))
                {
                    Assert.True(ys.Min() >= g + 3, $"{what}: der Ast bei {column.Key} lässt Platz zum Gehen (Boden {g}, Ast {ys.Min()})");
                    continue;
                }
                // eine Wurzel: vom Boden an, höchstens zwei hoch, darüber frei
                Assert.True(g != Trees.NoGround && ys.Min() == g && !ys.Contains(g + 2), $"{what}: die Wurzel bei {column.Key} liegt auf dem Boden");
                if (g > 0) climbed++;
                if (g < 0) sank++;
            }
            if (w == 2)
                foreach (var (x, z) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
                    Assert.True(Ground(x, z) < -Trees.MaxBelow || Ground(x, z) >= 0 || wood.Contains((x, Ground(x, z), z)), $"{what}: der dicke Stamm steht überall auf");
        }
        Assert.True(climbed > 40 && sank > 40, $"Wurzeln laufen den Hang hinauf ({climbed}) und hinunter ({sank})");
    }

    // ---------------- Fällen ----------------

    private static readonly BlockPos Root = new(16, 100, 16);

    private static ushort At(IBlockAccess w, BlockPos p) => w.GetBlock(p.X, p.Y, p.Z);

    private static ChunkMap Meadow()
    {
        var w = new ChunkMap();
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = 2; y <= 5; y++)
            w.PutChunk(new Chunk(new ChunkPos(x, y, z)));
        for (int x = -40; x < 72; x++)
        for (int z = -40; z < 72; z++)
            w.SetBlock(new BlockPos(x, Root.Y - 1, z), Soil.Grass(2));
        return w;
    }

    private static HashSet<BlockPos> Plant(ChunkMap w, BlockPos root, TreePlan plan)
    {
        var shape = Shape(plan);
        foreach (var b in shape)
        {
            var p = root.Offset(b.Dx, b.Dy, b.Dz);
            if (!Trees.IsLog(At(w, p))) w.SetBlock(p, b.Id);
        }
        return shape.Select(b => root.Offset(b.Dx, b.Dy, b.Dz)).ToHashSet();
    }

    private static void Clear(ChunkMap w, IEnumerable<BlockPos> blocks)
    {
        foreach (var p in blocks) w.SetBlock(p, BlockIds.Air);
    }

    [Test]
    public static void EveryTreeFallsWhole()
    {
        var w = Meadow();
        double slowest = 0;
        foreach (var kind in Kinds)
        foreach (double size in Sizes)
        for (int i = 0; i < Dice; i++)
        {
            var plan = Plan(kind, size, i);
            string what = $"{Trees.Name(kind)} {size}, Würfel {i}";
            var tree = Plant(w, Root, plan);
            int width = Trees.TrunkWidth(plan);
            var fell = Trees.Find(w, Root.Offset(i % width, 0, i / 2 % width));
            if (i == 0) // die Suche selbst, nicht was der Rechner nebenbei tut: der schnellste von fünf Läufen
                slowest = System.Math.Max(slowest, Enumerable.Range(0, 5).Min(_ =>
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Trees.Find(w, Root);
                    return watch.Elapsed.TotalMilliseconds;
                }));
            Assert.True(fell.Count == tree.Count && fell.ToHashSet().SetEquals(tree), $"{what}: am Boden geschnitten fällt der ganze Baum ({fell.Count} von {tree.Count})");

            // Höher geschnitten: Der Stumpf bleibt mit seinen Wurzeln stehen, darüber bleibt nichts
            int cut = 2 + i % 3, straight = Trees.StraightTrunk(plan);
            if (cut < straight)
            {
                fell = Trees.Find(w, Root.Offset(0, cut, 0));
                var left = tree.Except(fell).ToList();
                Assert.True(left.All(p => p.Y < Root.Y + cut), $"{what}: ab dem Schnitt bei {cut} steht nichts mehr");
                var wood = tree.Where(p => p.Y < Root.Y + cut && Trees.IsLog(At(w, p))).ToHashSet();
                Assert.True(wood.SetEquals(left.Where(p => Trees.IsLog(At(w, p)))), $"{what}: der Stumpf mit seinen Wurzeln bleibt");
            }
            // Eine Wurzel getroffen: der Baum steht
            if (Trees.RootColumns(plan).Select(r => Root.Offset(r.Dx, 0, r.Dz)).FirstOrDefault() is var root && root.Y == Root.Y)
                Assert.True(Trees.Find(w, root).Count <= 8, $"{what}: wer eine Wurzel abschlägt, fällt nicht den Baum");
            Clear(w, tree);
        }
        Console.WriteLine($"längste Suche {slowest:0.0} ms");
        Assert.True(slowest < 60, $"die Suche ruckelt nicht ({slowest:0.0} ms)");
    }

    [Test]
    public static void NeighborsStay()
    {
        var w = Meadow();
        double wood0 = 0, wood1 = 0, leaves0 = 0, leaves1 = 0;
        foreach (var kind in Kinds)
        foreach (double size in Sizes)
        for (int i = 0; i < Dice; i++)
        {
            var (plan, beside) = (Plan(kind, size, i), Plan(kind, size, i + 100));
            string what = $"{Trees.Name(kind)} {size}, Würfel {i}";
            // so nah, dass die Kronen ineinander greifen
            double far = System.Math.Max(3, (Trees.Footprint(plan) + Trees.Footprint(beside)) * 0.7), turn = Hashing.Unit(9, i, 2, 0) * System.Math.Tau;
            var root2 = Root.Offset((int)System.Math.Round(System.Math.Cos(turn) * far), 0, (int)System.Math.Round(System.Math.Sin(turn) * far));
            var mine = Plant(w, Root, plan);
            var other = Plant(w, root2, beside);
            var fell = Trees.Find(w, Root).ToHashSet();
            int width = Trees.TrunkWidth(beside), straight = Trees.StraightTrunk(beside);
            var otherWood = other.Except(mine).Where(p => Trees.IsLog(At(w, p))).ToList();
            Assert.True(otherWood.Where(p => (uint)(p.X - root2.X) < width && (uint)(p.Z - root2.Z) < width && p.Y < Root.Y + straight).All(p => !fell.Contains(p)), what + ": der Stamm des Nachbarn bleibt");
            int lost = otherWood.Count(fell.Contains);
            Assert.True(lost <= 2 + otherWood.Count / 5, $"{what}: der Nachbar behält sein Holz ({lost} von {otherWood.Count} fielen)");
            var otherLeaves = other.Except(mine).Where(p => Trees.IsLeaves(At(w, p))).ToList();
            int bare = otherLeaves.Count(fell.Contains);
            Assert.True(bare <= 2 + otherLeaves.Count / 4, $"{what}: und seine Krone ({bare} von {otherLeaves.Count} fielen)");
            (wood0, wood1, leaves0, leaves1) = (wood0 + lost, wood1 + otherWood.Count, leaves0 + bare, leaves1 + otherLeaves.Count);
            Clear(w, fell);
            // Was noch steht, hängt am Nachbarn: kein eigenes Holz, und jedes Blatt über Blätter an seinem Holz
            var stand = mine.Concat(other).Where(p => At(w, p) != BlockIds.Air).ToHashSet();
            var wood = stand.Where(p => Trees.IsLog(At(w, p))).Select(p => (p.X, p.Y, p.Z)).ToHashSet();
            Assert.Equal(wood.Count, Steps([(root2.X, root2.Y, root2.Z)], wood).Count, what + ": alles Holz, das bleibt, hängt am Nachbarn");
            var room = stand.Select(p => (p.X, p.Y, p.Z)).ToHashSet();
            Assert.Equal(room.Count, Steps(wood, room).Count, what + ": kein Laub schwebt");
            Clear(w, stand);
        }
        Assert.True(wood0 < wood1 * 0.01 && leaves0 < leaves1 * 0.03, $"im Mittel verliert der Nachbar fast nichts ({wood0} von {wood1} Holz, {leaves0} von {leaves1} Laub)");
    }

    [Test]
    public static void AThickTrunkIsOneTree()
    {
        var w = Meadow();
        var plan = Enumerable.Range(0, 200).Select(i => Plan(TreeKind.Kapok, 1, i)).First(p => Trees.RootColumns(p).Count() > 8);
        var far = Root.Offset(9, 0, 4);
        var tree = Plant(w, far, plan);
        var feet = Trees.FeetNear(w, Root, 14);
        Assert.True(feet.Count == 1 && (uint)(feet[0].X - far.X) < 2 && (uint)(feet[0].Z - far.Z) < 2, $"ein Fuß, nicht vier, und keine Wurzel ({string.Join(" ", feet)})");
        Assert.True(Trees.Find(w, feet[0]).ToHashSet().SetEquals(tree), "und an ihm fällt der ganze Baum");
        // Zwei dünne Stämme dicht nebeneinander bleiben zwei Bäume
        Clear(w, tree);
        var one = Plant(w, Root, Plan(TreeKind.Birch, 0.5, 1));
        var two = Plant(w, Root.Offset(1, 0, 0), Plan(TreeKind.Birch, 0.5, 2));
        Assert.Equal(2, Trees.FeetNear(w, Root.Offset(-4, 0, 0), 6).Count, "zwei Birken, zwei Füße");
        Assert.True(!Trees.Find(w, Root).Contains(Root.Offset(1, 0, 0)), "die eine fällt ohne die andere");
    }
}
