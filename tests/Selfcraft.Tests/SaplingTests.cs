using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Setzlinge: Sie werden Bäume wie im Wald und lassen stehen, was der Spieler daneben gebaut hat.</summary>
public static class SaplingTests
{
    private const int Dice = 200;
    private static readonly BlockPos Foot = new(16, 100, 16);

    private static ushort At(IBlockAccess w, BlockPos p) => w.GetBlock(p.X, p.Y, p.Z);

    private static ulong Roll(int i) => Hashing.Hash(41, i, 0, 0);

    /// <summary>Eine Wiese rings um den Setzling; <paramref name="height"/> hebt oder senkt den Boden einer Säule.</summary>
    private static ChunkMap Meadow(BlockPos foot, Func<int, int, int>? height = null)
    {
        var w = new ChunkMap();
        var c = foot.Chunk;
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        for (int y = -1; y <= 1; y++)
            w.PutChunk(new Chunk(new ChunkPos(c.X + x, c.Y + y, c.Z + z)));
        for (int x = -12; x <= 12; x++)
        for (int z = -12; z <= 12; z++)
        {
            int top = (height?.Invoke(x, z) ?? 0) - 1;
            for (int y = -6; y < top; y++) w.SetBlock(foot.Offset(x, y, z), Soil.Dirt(2));
            w.SetBlock(foot.Offset(x, top, z), Soil.Grass(2));
        }
        w.SetBlock(foot, BlockIds.Sapling);
        return w;
    }

    private static HashSet<BlockPos> Grow(ChunkMap w, List<(BlockPos Pos, ushort Id)> tree)
    {
        foreach (var (p, id) in tree) w.SetBlock(p, id);
        return tree.Select(b => b.Pos).ToHashSet();
    }

    private static Dictionary<BlockPos, ushort> Snapshot(ChunkMap w, BlockPos foot)
    {
        var all = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -12; z <= 12; z++)
        for (int y = -8; y <= 26; y++)
            if (At(w, foot.Offset(x, y, z)) is var id and not BlockIds.Air) all[foot.Offset(x, y, z)] = id;
        return all;
    }

    private static IEnumerable<BlockPos> Around(BlockPos p)
    {
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if (x != 0 || y != 0 || z != 0) yield return p.Offset(x, y, z);
    }

    private static Dictionary<BlockPos, int> Steps(IEnumerable<BlockPos> from, HashSet<BlockPos> room)
    {
        var steps = from.ToDictionary(p => p, _ => 0);
        var queue = new Queue<BlockPos>(steps.Keys);
        while (queue.TryDequeue(out var p))
            foreach (var n in Around(p))
                if (room.Contains(n) && steps.TryAdd(n, steps[p] + 1)) queue.Enqueue(n);
        return steps;
    }

    private static void IsWhole(ChunkMap w, HashSet<BlockPos> tree, BlockPos foot, string what, int leafy = 5)
    {
        var wood = tree.Where(p => Trees.IsLog(At(w, p))).ToHashSet();
        var leaves = tree.Except(wood).ToHashSet();
        Assert.True(Enumerable.Range(0, 4).All(y => wood.Contains(foot.Offset(0, y, 0))), what + ": ein Stamm auf der Stelle des Setzlings");
        Assert.Equal(wood.Count, Steps([foot], wood).Count, what + ": alles Holz hängt am Stamm");
        var hold = Steps(wood, leaves);
        Assert.True(leaves.Count >= leafy && leaves.All(l => hold.TryGetValue(l, out int far) && far <= 4), what + ": alles Laub hängt nah am Holz");
        Assert.True(!Enumerable.Range(0, 3).All(y => wood.Contains(foot.Offset(1, y, 0)) || wood.Contains(foot.Offset(-1, y, 0))
                                                     || wood.Contains(foot.Offset(0, y, 1)) || wood.Contains(foot.Offset(0, y, -1))), what + ": kein dicker Stamm");
    }

    [Test]
    public static void ASaplingBecomesAnOrdinaryOak()
    {
        var shapes = new HashSet<string>();
        int rooted = 0, low = int.MaxValue, high = 0;
        for (int i = 0; i < Dice; i++)
        {
            var w = Meadow(Foot);
            var tree = Trees.Planted(w, Foot, Roll(i));
            Assert.True(tree is not null, $"Würfel {i}: auf freier Wiese wächst er immer");
            Assert.Equal(tree!.Count, tree.Select(b => b.Pos).Distinct().Count(), $"Würfel {i}: kein Block doppelt");
            Assert.True(tree.All(b => b.Id is BlockIds.Log or BlockIds.Leaves or BlockIds.BranchyLeaves), $"Würfel {i}: eine Eiche");
            var cells = Grow(w, tree);
            IsWhole(w, cells, Foot, $"Würfel {i}");
            int top = cells.Max(p => p.Y) - Foot.Y + 1;
            (low, high) = (System.Math.Min(low, top), System.Math.Max(high, top));
            if (tree.Any(b => b.Id == BlockIds.Log && b.Pos.Y == Foot.Y && b.Pos != Foot)) rooted++;
            Assert.True(Trees.Find(w, Foot).ToHashSet().SetEquals(cells), $"Würfel {i}: ein Schnitt am Boden fällt den ganzen Baum");
            shapes.Add(string.Join(' ', tree.OrderBy(b => b.Pos.X).ThenBy(b => b.Pos.Y).ThenBy(b => b.Pos.Z)));
        }
        Console.WriteLine($"gepflanzte Eichen {low} bis {high} hoch, {rooted} von {Dice} mit Wurzel");
        Assert.Equal(Dice, shapes.Count, "keine zwei gleich");
        Assert.True(low >= 5 && high <= 16, $"gewöhnliche Bäume, keine Riesen ({low} bis {high})");
        // Die beiden Grenzen der Größe stehen nie auf 2 × 2 Säulen, welcher Würfel auch kommt
        Assert.True(Enumerable.Range(0, 2000).All(i => Trees.TrunkWidth(new TreePlan(TreeKind.Oak, Trees.PlantedMax, Roll(i))) == 1), "auch der größte gepflanzte Baum hat einen einfachen Stamm");
    }

    /// <summary>
    /// Aus jedem Setzling wird ein ganzer Baum seiner Art, auf freier Wiese und zwischen vier Mauern, und sein Laub gibt im Mittel mehr als einen Samen:
    /// Wer jeden Baum nachpflanzt, hat nie weniger.
    /// </summary>
    [Test]
    public static void EveryKindGrowsAndPaysForItself()
    {
        foreach (var kind in System.Enum.GetValues<TreeKind>())
        {
            var def = Trees.Def(kind);
            int low = int.MaxValue, high = 0;
            double seeds = 0;
            const int n = 60;
            for (int i = 0; i < n; i++)
            {
                var w = Meadow(Foot);
                var tree = Trees.Planted(w, Foot, Roll(i), kind: kind);
                Assert.True(tree is not null, $"{kind} {i}: auf freier Wiese wächst er immer");
                Assert.True(tree!.All(b => b.Id == def.Log || b.Id == def.Leaves || kind == TreeKind.Oak && b.Id == BlockIds.BranchyLeaves), $"{kind} {i}: ganz aus seinem Holz und Laub");
                var cells = Grow(w, tree!);
                IsWhole(w, cells, Foot, $"{kind} {i}", kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo ? 3 : 5); // Bambus hat nur ein paar Büschel
                Assert.True(Trees.Find(w, Foot).ToHashSet().SetEquals(cells), $"{kind} {i}: ein Schnitt am Boden fällt den ganzen Baum");
                int top = cells.Max(p => p.Y) - Foot.Y + 1;
                (low, high) = (System.Math.Min(low, top), System.Math.Max(high, top));
                seeds += tree!.Sum(b => b.Id == def.Leaves ? kind == TreeKind.Oak ? 0.02 : TreeSeeds.PerLeaf(kind) : b.Id == BlockIds.BranchyLeaves ? 0.05 : 0) / n;
            }
            Console.WriteLine($"        {Trees.Name(kind)}: {low} bis {high} hoch, im Mittel {seeds:0.0} Samen je gepflanztem Baum");
            Assert.True(seeds is > 1.1 and < 7, $"{kind}: im Mittel {seeds:0.00} Samen je Baum");
            Assert.True(low >= 4 && high <= 24, $"{kind}: gewöhnliche Bäume, keine Riesen ({low} bis {high})");

            // im Hof: Mauern ringsum in zwei Blöcken Abstand
            for (int i = 0; i < 10; i++)
            {
                var w = Meadow(Foot);
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                for (int y = 0; y < 5; y++)
                    if (System.Math.Abs(x) == 2 || System.Math.Abs(z) == 2) w.SetBlock(Foot.Offset(x, y, z), BlockIds.Cob);
                var before = Snapshot(w, Foot);
                var tree = Trees.Planted(w, Foot, Roll(500 + i), kind: kind);
                Assert.True(tree is not null, $"{kind} im Hof {i}: wächst");
                Assert.True(tree!.All(b => before.GetValueOrDefault(b.Pos) is BlockIds.Air or BlockIds.Sapling), $"{kind} im Hof {i}: die Mauern stehen noch");
            }
        }
    }

    /// <summary>
    /// Ein Garten, jedes Mal anders: Mauern in ein bis drei Blöcken Abstand, manchmal ein Dach so niedrig wie früher gerade noch erlaubt, ein
    /// Beet mit Weizen, Truhe, Wasserbecken, ein gesetzter Stamm und eine Kiefer. Nichts davon ändert sich, und der Baum ist trotzdem ganz.
    /// </summary>
    [Test]
    public static void WhatIsBuiltStays()
    {
        int roofed = 0, rooted = 0;
        for (int i = 0; i < Dice; i++)
        {
            int D(int k, int n) => (int)(Hashing.Unit(43, i, k, 0) * n);
            double slope = i % 4 == 0 ? 0.3 : 0;
            var w = Meadow(Foot, (x, z) => (int)System.Math.Round(x * slope));
            void Put(int x, int y, int z, ushort id) => w.SetBlock(Foot.Offset(x, y, z), id);
            int wall = 1 + D(0, 3), tall = 3 + D(1, 5), bed = -1 - D(2, 3);
            for (int z = -6; z <= 6; z++)
            for (int y = 0; y < tall; y++) Put(wall, y, z, BlockIds.Cob);
            if (D(3, 2) == 0)
                for (int x = -6; x <= 6; x++)
                for (int y = 0; y < tall; y++) Put(x, y, -2, BlockIds.Planks);
            bool roof = D(4, 3) == 0;
            if (roof)
                for (int x = -7; x <= 7; x++)
                for (int z = -7; z <= 7; z++) Put(x, 6, z, BlockIds.Planks);
            if (slope == 0)
            {
                for (int z = 1; z <= 4; z++) { Put(bed, -1, z, Soil.Farmland(2)); Put(bed, 0, z, Farming.Wheat.RipeStage); }
                Put(0, 0, 2, BlockIds.Chest);
                Put(-1, 0, 0, BlockIds.TallGrass);
                Put(-4, -1, 0, BlockIds.Water);
                Put(-3, 0, -1, BlockIds.LogPlaced);
                Put(-3, 1, -1, BlockIds.Torch);
            }
            if (!roof)
                for (int y = 0; y < 9; y++) Put(-5, y, 3, BlockIds.PineLog);
            var before = Snapshot(w, Foot);
            string what = $"Garten {i} (Mauer in {wall}, {tall} hoch{(roof ? ", Dach" : "")})";
            var tree = Trees.Planted(w, Foot, Roll(i));
            Assert.True(tree is not null, what + ": er wächst auch hier");
            foreach (var (p, id) in tree!)
            {
                ushort was = before.GetValueOrDefault(p);
                Assert.True(was is BlockIds.Air or BlockIds.Sapling or BlockIds.TallGrass, $"{what}: bei {p} stand {BlockRegistry.Get(was).Name}");
                if (id != BlockIds.Log || p == Foot || before.GetValueOrDefault(p.Offset(0, -1, 0)) is not (var under and not (BlockIds.Air or BlockIds.Sapling))) continue;
                Assert.True(Soil.CanTill(under) && p.Y <= Foot.Y + 3, $"{what}: Holz bei {p} liegt auf {BlockRegistry.Get(under).Name}");
                rooted++;
            }
            var cells = Grow(w, tree);
            IsWhole(w, cells, Foot, what);
            if (roof)
            {
                roofed++;
                Assert.True(cells.All(p => p.Y < Foot.Y + 6), what + ": bleibt unter dem Dach");
            }
            var fell = Trees.Find(w, Foot).ToHashSet();
            Assert.True(fell.SetEquals(cells), $"{what}: ein Schnitt fällt ihn ganz, und nur ihn ({fell.Count} von {cells.Count})");
            foreach (var p in fell) w.SetBlock(p, BlockIds.Air);
            var after = Snapshot(w, Foot);
            Assert.True(before.All(b => cells.Contains(b.Key) || after.GetValueOrDefault(b.Key) == b.Value) && after.Count == before.Count(b => !cells.Contains(b.Key)), what + ": alles andere steht wie vorher");
        }
        Console.WriteLine($"{roofed} Gärten mit Dach, {rooted} Wurzelblöcke");
        Assert.True(roofed > 40, "genug Dächer dabei");
    }

    /// <summary>Wurzeln sind bei gewöhnlichen Bäumen selten, deshalb viele Würfel: Beet, Steinweg und Mauer bleiben, im Gras dürfen sie liegen.</summary>
    [Test]
    public static void RootsLieOnGrownGroundOnly()
    {
        var w = Meadow(Foot);
        for (int a = 1; a <= 4; a++)
        for (int b = -4; b <= 4; b++)
        {
            w.SetBlock(Foot.Offset(a, -1, b), Soil.Farmland(2));
            if (b is >= -1 and <= 1) w.SetBlock(Foot.Offset(b, -1, a), BlockIds.Stone);
            if (b is >= -1 and <= 1) w.SetBlock(Foot.Offset(b, 0, -a), BlockIds.Cob);
        }
        int roots = 0;
        for (int i = 0; i < 4000; i++)
            foreach (var (p, id) in Trees.Planted(w, Foot, Roll(i))!)
            {
                if (id != BlockIds.Log || p.Y > Foot.Y + 1 || p.X == Foot.X && p.Z == Foot.Z) continue;
                roots++;
                Assert.True(p.X < Foot.X && Soil.IsGrass(w.GetBlock(p.X, Foot.Y - 1, p.Z)) && At(w, p) == BlockIds.Air, $"Würfel {i}: die Wurzel bei {p} liegt im Gras");
            }
        Assert.True(roots > 10, $"genug Wurzeln geprüft ({roots})");
        Console.WriteLine($"{roots} Wurzelblöcke, alle im Gras");
    }

    [Test]
    public static void WithoutRoomNothingGrows()
    {
        for (int i = 0; i < 40; i++)
        {
            var w = Meadow(Foot);
            w.SetBlock(Foot.Offset(0, 3, 0), BlockIds.Planks);
            Assert.True(Trees.Planted(w, Foot, Roll(i)) is null, "unter einer Decke in Kopfhöhe wächst nichts");
            w.SetBlock(Foot.Offset(0, 3, 0), BlockIds.Air);
            var player = Foot.Offset(0, 1, 0);
            Assert.True(Trees.Planted(w, Foot, Roll(i), p => p == player) is null, "in einen Spieler hinein auch nicht");
            // das Laub eines Nachbarn hält den Stamm nicht auf, bleibt aber sonst, wie es ist
            for (int x = -3; x <= 3; x++)
            for (int z = -3; z <= 3; z++) w.SetBlock(Foot.Offset(x, 4, z), BlockIds.BirchLeaves);
            var tree = Trees.Planted(w, Foot, Roll(i));
            Assert.True(tree is not null && tree.Where(b => b.Pos.Y == Foot.Y + 4 && System.Math.Abs(b.Pos.X - Foot.X) <= 3 && System.Math.Abs(b.Pos.Z - Foot.Z) <= 3).All(b => b.Id == BlockIds.Log),
                "durch fremdes Laub schiebt sich nur der Stamm");
        }
    }

    [Test]
    public static void AtAChunkBorderItIsAllOrNothing()
    {
        for (int i = 0; i < 40; i++)
        {
            var foot = new BlockPos(i % 2 == 0 ? 31 : 32, 94, i % 4 < 2 ? 32 : 31); // auch nach oben geht es in den nächsten Chunk
            var w = Meadow(foot);
            var tree = Trees.Planted(w, foot, Roll(i));
            var middle = Trees.Planted(Meadow(Foot), Foot, Roll(i));
            Assert.True(tree!.Select(b => (b.Pos.X - foot.X, b.Pos.Y - foot.Y, b.Pos.Z - foot.Z, b.Id)).SequenceEqual(middle!.Select(b => (b.Pos.X - Foot.X, b.Pos.Y - Foot.Y, b.Pos.Z - Foot.Z, b.Id))),
                "an der Chunkgrenze derselbe Baum wie mitten im Chunk");
            Assert.True(tree!.Select(b => b.Pos.Chunk).Distinct().Count() >= 4, "er reicht über die Grenze");
            foreach (var chunk in tree!.Select(b => b.Pos.Chunk).Distinct().ToList())
            {
                var part = new ChunkMap();
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                for (int y = -1; y <= 1; y++)
                    if (new ChunkPos(foot.Chunk.X + x, foot.Chunk.Y + y, foot.Chunk.Z + z) is var c && c != chunk) part.PutChunk(w.GetChunk(c)!);
                Assert.True(Trees.Planted(part, foot, Roll(i)) is null, $"fehlt {chunk}, wartet er");
            }
        }
    }

    /// <summary>Im Spiel: zwei Setzlinge, daneben Mauer, Dach, Beet und volle Truhe; danach fällt einer mit einem Schlag.</summary>
    [Test]
    public static void SaplingsGrowNextToAHut()
    {
        using var rig = new Rig();
        BlockPos left = rig.At(3), right = rig.At(3, 0, 12);
        var area = new HashSet<ChunkPos>();
        for (int x = -8; x <= 16; x += 4)
        for (int z = -10; z <= 24; z += 2)
        for (int y = -4; y <= 20; y += 8) area.Add(rig.At(x, y, z).Chunk);
        Assert.Eventually(() => area.All(rig.Client.World.HasChunk), rig.Pump, "alles geladen");
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 14; x++)
        for (int z = -10; z <= 22; z++)
        {
            b[rig.At(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 20; y++)
                if (rig.Block(rig.At(x, y, z)) != BlockIds.Air) b[rig.At(x, y, z)] = BlockIds.Air; // Kronen des Waldes darunter
        }
        for (int z = -3; z <= 3; z++)
        {
            for (int y = 0; y < 4; y++) b[rig.At(5, y, z)] = BlockIds.Cob;
            for (int x = 4; x <= 8; x++) b[rig.At(x, 4, z)] = BlockIds.Planks;
            b[rig.At(1, -1, z)] = Soil.Farmland(2);
            b[rig.At(1, 0, z)] = Farming.Wheat.RipeStage;
        }
        var chest = rig.At(3, 0, 1);
        b[chest] = BlockIds.Chest;
        b[left] = b[right] = BlockIds.Sapling;
        rig.Build([.. b.Select(p => (p.Key, p.Value))]);
        rig.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 7));
        rig.Stand();

        List<BlockPos> Tree(BlockPos foot) => Trees.Find(rig.Client.World, foot);
        rig.Server.SetBlockTimerForTest(left, 0);
        rig.Server.SetBlockTimerForTest(right, 0);
        Assert.Eventually(() => rig.Block(left) == BlockIds.Log && rig.Block(right) == BlockIds.Log, rig.Pump, "beide sind Bäume", timeoutMs: 8000);
        rig.Settled(BlockIds.Log); // bis alle Blöcke angekommen sind
        var (one, two) = (Tree(left), Tree(right));
        Assert.True(one.Count > 15 && two.Count > 15, $"Bäume mit Krone ({one.Count} und {two.Count} Blöcke)");
        Assert.True(!one.Select(p => (p.X - left.X, p.Y - left.Y, p.Z - left.Z)).ToHashSet().SetEquals(two.Select(p => (p.X - right.X, p.Y - right.Y, p.Z - right.Z))), "zwei verschiedene Bäume");
        bool Untouched() => b.Where(p => p.Value is not (BlockIds.Sapling or BlockIds.Air)).All(p => rig.Block(p.Key) == p.Value);
        Assert.True(Untouched(), "Mauer, Dach, Beet und Truhe stehen wie vorher");
        Assert.Equal(7, rig.Server.ContainerSlotsForTest(chest)[0].Count, "in der Truhe liegt noch alles");

        rig.Hold(ItemIds.FlintAxe, 1);
        rig.Client.RequestBreak(left);
        Assert.Eventually(() => one.All(p => rig.Block(p) == BlockIds.Air), rig.Pump, "mit einem Schnitt ganz gefällt", timeoutMs: 8000);
        Assert.True(Untouched() && two.All(p => rig.Block(p) != BlockIds.Air), "der andere Baum und die Hütte stehen noch");
    }
}
