using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bäume fällen: ab dem getroffenen Block ganz, das Laub gleich danach, Nachbarbäume bleiben.</summary>
public static class FellingTests
{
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

    private static List<BlockPos> Plant(ChunkMap w, BlockPos root, TreeKind kind, int seed, int? trunk = null)
    {
        double Coin(int x, int y, int z) => ((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (seed * 7919)) * 2654435761u >> 8) % 1000 / 1000.0;
        var shape = Trees.Shape(kind, trunk ?? Trees.TrunkHeight(kind, (ulong)seed), Coin).ToList();
        // Holz hat Vorrang vor dem Laub eines Nachbarn
        foreach (var b in shape)
            if (!Trees.IsLog(At(w, root.Offset(b.Dx, b.Dy, b.Dz)))) w.SetBlock(root.Offset(b.Dx, b.Dy, b.Dz), b.Id);
        return shape.Select(b => root.Offset(b.Dx, b.Dy, b.Dz)).ToList();
    }

    private static IEnumerable<BlockPos> Around(BlockPos p)
    {
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if (x != 0 || y != 0 || z != 0) yield return p.Offset(x, y, z);
    }

    /// <summary>Alles, was von <paramref name="from"/> aus über Holz und Laub erreichbar ist.</summary>
    private static HashSet<BlockPos> Attached(IBlockAccess w, IEnumerable<BlockPos> from)
    {
        var seen = from.ToHashSet();
        var queue = new Queue<BlockPos>(seen);
        while (queue.Count > 0)
            foreach (var n in Around(queue.Dequeue()))
                if ((Trees.IsLeaves(At(w, n)) || Trees.IsLog(At(w, n))) && seen.Add(n)) queue.Enqueue(n);
        return seen;
    }

    /// <summary>Hängt dieses Laub (oder Holz) über anderes Laub an einem Stamm? Hört beim ersten Stamm auf.</summary>
    private static bool HangsOn(IBlockAccess w, BlockPos from, ushort log)
    {
        var seen = new HashSet<BlockPos> { from };
        var queue = new Queue<BlockPos>(seen);
        while (queue.TryDequeue(out var p))
        {
            if (At(w, p) == log) return true;
            foreach (var n in Around(p))
                if ((Trees.IsLeaves(At(w, n)) || At(w, n) == log) && seen.Add(n)) queue.Enqueue(n);
        }
        return false;
    }

    [Test]
    public static void EveryKindFallsCompletelyFromTheCut()
    {
        foreach (var kind in Enum.GetValues<TreeKind>())
        for (int seed = 0; seed < 12; seed++)
        {
            int trunk = Trees.TrunkHeight(kind, (ulong)seed);
            for (int h = 0; h < trunk; h += seed % 3 + 1)
            {
                var w = Meadow();
                var tree = Plant(w, Root, kind, seed);
                var firm = Attached(w, tree.Where(p => p.Y == Root.Y && Trees.IsLog(At(w, p)))); // ein einzelnes Blatt am Rand schwebte schon vorher
                var fell = Trees.Find(w, Root.Offset(0, h, 0));
                string what = $"{Trees.Name(kind)} {seed}, Schnitt bei {h} von {trunk}";
                Assert.Equal(fell.Count, fell.Distinct().Count(), what + ": nichts doppelt");
                if (h == 0) Assert.True(fell.ToHashSet().SetEquals(tree), $"{what}: der ganze Baum ({fell.Count} von {tree.Count})");
                foreach (var p in fell) w.SetBlock(p, BlockIds.Air);
                var rest = tree.Where(p => At(w, p) != BlockIds.Air).ToList();
                Assert.True(rest.All(p => p.Y < Root.Y + h), $"{what}: ab dem Schnitt steht nichts mehr");
                var held = Attached(w, tree.Where(p => p.Y == Root.Y && Trees.IsLog(At(w, p))));
                Assert.True(rest.All(p => held.Contains(p) || !firm.Contains(p)), $"{what}: nichts hängt in der Luft");
                Assert.True(Enumerable.Range(0, h).All(y => Trees.IsLog(At(w, Root.Offset(0, y, 0)))), $"{what}: der Stumpf bleibt");
            }
        }
    }

    [Test]
    public static void NeighborsKeepTheirCrown()
    {
        foreach (var kind in (TreeKind[])[TreeKind.Oak, TreeKind.Birch, TreeKind.Maple, TreeKind.Kapok, TreeKind.Pine, TreeKind.Redwood])
        for (int seed = 0; seed < 10; seed++)
        {
            var w = Meadow();
            var root2 = Root.Offset(6 + seed % 3, 0, seed % 3);
            var mine = Plant(w, Root, kind, seed);
            var other = Plant(w, root2, kind, seed + 31);
            // Welches Laub nur dem Nachbarn gehört, weiß die Form; was beide belegen, darf fallen
            var only = other.Except(mine).ToList();
            var logs = other.Where(p => Trees.IsLog(At(w, p))).Except(mine).ToList();
            var fell = Trees.Find(w, Root).ToHashSet();
            string what = $"{Trees.Name(kind)} {seed}";
            int cut = logs.Count(fell.Contains); // eine Astspitze, die am eigenen Stamm liegt, darf mitgehen
            Assert.True(cut <= 2 && !fell.Any(p => p.X == root2.X && p.Z == root2.Z && Trees.IsLog(At(w, p))), $"{what}: das Holz des Nachbarn bleibt ({cut} Stücke fielen)");
            Assert.True(Enumerable.Range(0, Trees.TrunkHeight(kind, (ulong)seed)).All(y => fell.Contains(Root.Offset(0, y, 0))), $"{what}: der eigene Stamm fällt ganz");
            int lost = only.Count(fell.Contains);
            Assert.True(lost < only.Count * 0.3, $"{what}: der Nachbar verliert kaum Laub ({lost} von {only.Count})");
            foreach (var p in fell) w.SetBlock(p, BlockIds.Air);
            var held = Attached(w, logs);
            Assert.True(mine.All(p => At(w, p) == BlockIds.Air || held.Contains(p)), $"{what}: vom eigenen Baum hängt nichts in der Luft");
        }
    }

    [Test]
    public static void ABranchFallsAlone()
    {
        var w = Meadow();
        var tree = Plant(w, Root, TreeKind.BaldCypress, 3);
        var tips = tree.Where(p => Trees.IsLog(At(w, p)) && (p.X != Root.X || p.Z != Root.Z)).ToList();
        var branch = tips.OrderBy(p => p.Y).ThenBy(p => System.Math.Abs(p.X - Root.X) + System.Math.Abs(p.Z - Root.Z)).First();
        var fell = Trees.Find(w, branch);
        Assert.True(fell.Contains(branch) && fell.Count(p => Trees.IsLog(At(w, p))) is 1 or 2, "nur der Ast");
        Assert.True(fell.All(p => p.X != Root.X || p.Z != Root.Z || Trees.IsLeaves(At(w, p))), "der Stamm steht");
        // Schon angeschlagen und in der Luft: alles fällt, egal wo man trifft
        w.SetBlock(Root.Offset(0, 1, 0), BlockIds.Air);
        var hanging = tree.Where(p => p.Y > Root.Y + 1).ToList();
        Assert.True(Trees.Find(w, Root.Offset(0, 5, 0)).ToHashSet().IsSupersetOf(hanging), "ein hängender Baum fällt ganz");
        Assert.Equal(0, Trees.Find(w, Root.Offset(0, 1, 0)).Count, "Luft fällt nicht");
        w.SetBlock(Root.Offset(9, 0, 9), BlockIds.LogPlaced);
        Assert.Equal(0, Trees.Find(w, Root.Offset(9, 0, 9)).Count, "gesetzte Stämme gehören zu keinem Baum");
    }

    [Test]
    public static void RealForestsFallCleanly()
    {
        int trees = 0, worst = 0;
        double slowest = 0;
        var kinds = new Dictionary<string, int>();
        // Ohne Klima wachsen nur Eichen; mit Jahresmittel von kalt bis heiß kommen die übrigen Arten dazu
        foreach (var (seed, mean) in ((long, double?)[])[(4711, null), (99, null), (4711, -3), (4711, 3), (99, 20), (99, 27)])
        {
            var gen = mean is { } warm ? new TerrainGenerator(seed) { MeanTemperature = (_, _) => warm } : new TerrainGenerator(seed);
            const int s = WorldConstants.ChunkSize;
            // Der nächste Wald an der Weltmitte (irgendwo liegt heute oft Meer): drei mal drei Chunks, ringsum zwei weitere für die Kronen
            var (x0, z0) = ForestTests.SomeWoods(gen, 3 * s);
            var places = (from cx in Enumerable.Range(-2, 7) from cz in Enumerable.Range(-2, 7) from cy in Enumerable.Range(0, WorldConstants.ChunkColumnHeight)
                select new ChunkPos(x0 / s + cx, cy, z0 / s + cz)).ToArray();
            var made = new Chunk[places.Length];
            Parallel.For(0, places.Length, i => made[i] = gen.Generate(places[i]));
            var w = new ChunkMap();
            foreach (var chunk in made) w.PutChunk(chunk);
            var feet = new List<BlockPos>();
            for (int x = x0; x < x0 + 3 * s; x++)
            for (int z = z0; z < z0 + 3 * s; z++)
            for (int y = 1; y < WorldConstants.WorldHeight - 1; y++)
                if (Trees.IsLog(w.GetBlock(x, y, z)) && w.GetBlock(x, y + 1, z) == w.GetBlock(x, y, z) && w.GetBlock(x, y + 2, z) == w.GetBlock(x, y, z) // Wurzeln sind höchstens zwei hoch
                    && w.GetBlock(x, y - 1, z) is var below && BlockRegistry.IsSolid(below) && !Trees.IsAnyLog(below) && !Trees.IsLeaves(below)) feet.Add(new BlockPos(x, y, z));
            var crowned = feet.Where(f => Trees.Find(w, f).Any(p => Trees.IsLeaves(At(w, p)))).ToHashSet(); // dicht an dicht teilen sich Bäume die Krone
            Assert.True(crowned.Count > feet.Count * 0.8, $"fast jeder Baum hat eine Krone ({crowned.Count} von {feet.Count})");
            var felled = new Dictionary<BlockPos, BlockPos>(); // gefallener Block → Fuß, an dem geschlagen wurde
            foreach (var foot in feet.Take(150))
            {
                ushort log = At(w, foot);
                if (!Trees.IsLog(log)) continue; // Teil eines dicken Stamms, der schon fiel
                // Am Hang steht ein dicker Stamm auf mehreren Höhen: Vom Schnitt am oberen Fuß bleibt unten ein Stück Stumpf. Nur das zählt
                // nicht als Baum; hat ein fremder Baum den Stamm gekappt, fällt es weiter auf.
                int cut = foot.Y + 1;
                while (w.GetBlock(foot.X, cut, foot.Z) == log) cut++;
                if (felled.TryGetValue(new BlockPos(foot.X, cut, foot.Z), out var by) && System.Math.Abs(by.X - foot.X) <= 1 && System.Math.Abs(by.Z - foot.Z) <= 1) continue;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var fell = Trees.Find(w, foot);
                slowest = System.Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                worst = System.Math.Max(worst, fell.Count);
                trees++;
                kinds[Trees.DefOf(log)!.Name] = kinds.GetValueOrDefault(Trees.DefOf(log)!.Name) + 1;
                Assert.True(fell.Count(p => At(w, p) == log) >= 2 && (!crowned.Contains(foot) || feet.Any(f => f != foot && System.Math.Abs(f.X - foot.X) <= 3 && System.Math.Abs(f.Z - foot.Z) <= 3) || fell.Any(p => Trees.IsLeaves(At(w, p)))), $"Baum bei {foot} mit Krone: {Trees.DefOf(log)!.Name}, {fell.Count(p => At(w, p) == log)} Stämme, {fell.Count} Blöcke, nächste Füße {string.Join(" ", feet.Where(f => f != foot).OrderBy(f => (f.X - foot.X) * (f.X - foot.X) + (f.Z - foot.Z) * (f.Z - foot.Z)).Take(3))}");
                int top = foot.Y;
                while (w.GetBlock(foot.X, top + 1, foot.Z) == log) top++;
                foreach (var p in fell)
                {
                    if (Trees.IsLog(At(w, p))) felled[p] = foot;
                    w.SetBlock(p, BlockIds.Air);
                }
                for (int y = foot.Y; y <= top; y++) Assert.Equal(BlockIds.Air, w.GetBlock(foot.X, y, foot.Z), $"Stamm bei {foot} fällt ganz");
                // Kein Laub und kein Ast hängt danach dort, wo der Baum stand, ohne an einem anderen Baum zu hängen
                var left = fell.SelectMany(Around).Where(p => At(w, p) != BlockIds.Air).Where(p => At(w, p) == log || At(w, p) == Trees.DefOf(log)!.Leaves).Distinct().ToList();
                foreach (var p in left)
                    Assert.True(HangsOn(w, p, log), $"bei {p} hängt ein Rest des Baums von {foot}");
            }
        }
        Console.WriteLine($"{trees} Bäume gefällt ({string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => $"{k.Value} {k.Key}"))}), größter {worst} Blöcke, längste Suche {slowest:0.0} ms");
        Assert.True(trees > 60 && kinds.Count >= 8, $"genug Bäume und Arten geprüft ({trees}, {kinds.Count})");
        Assert.True(slowest < 120, $"die Suche ruckelt nicht ({slowest:0.0} ms)");
    }

    [Test]
    public static void TheServerFellsQuicklyAndNothingIsLost()
    {
        using var rig = new Rig();
        var root = rig.At(3);
        var shape = Trees.Shape(TreeKind.Oak, 6, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0).ToList();
        int logs = shape.Count(b => b.Id == BlockIds.Log), leaves = shape.Count - logs;
        void Plant()
        {
            var parts = shape.Select(b => (root.Offset(b.Dx, b.Dy, b.Dz), b.Id)).ToDictionary(b => b.Item1, b => b.Id);
            for (int dx = -1; dx <= 1; dx++) parts[root.Offset(dx, -1, 0)] = Soil.Dirt(2);
            rig.Build([.. parts.Select(p => (p.Key, p.Value))]);
        }
        bool Gone() => shape.All(b => rig.Block(root.Offset(b.Dx, b.Dy, b.Dz)) == BlockIds.Air);
        int Wood() => rig.Total(BlockIds.Log);

        // Mit dem Beil, das nur noch drei Schläge hält: es zerbricht, der Baum fällt trotzdem ganz
        Plant();
        rig.Hold(ItemIds.FlintAxe, 1);
        int full = ItemRegistry.Tool(ItemIds.FlintAxe)!.Durability;
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FlintAxe, 1, (ushort)(full - 3)));
        Assert.Eventually(() => rig.Client.Inventory[0].Data == full - 3, rig.Pump, "altes Beil");
        rig.Client.RequestBreak(root);
        Assert.Eventually(() => rig.Block(root.Offset(0, 5, 0)) == BlockIds.Air, rig.Pump, "Stamm weg");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Eventually(Gone, rig.Pump, "Laub weg", timeoutMs: 5000);
        Assert.True(watch.Elapsed.TotalSeconds < GameServer.LeafSeconds + 1.5, $"und zwar schnell ({watch.Elapsed.TotalSeconds:0.0} s, {leaves} Blätter)");
        Assert.Eventually(() => rig.Client.Inventory[0].Id != ItemIds.FlintAxe, rig.Pump, "Beil zerbrochen");
        Assert.Eventually(() => Wood() == logs, rig.Pump, $"jeder Stamm gibt sein Holz ({Wood()} von {logs})");
        // Gleiche Stücke rücken am Boden zusammen; der Spieler sieht trotzdem die richtige Anzahl
        int Seen() => rig.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == BlockIds.Log).Sum(e => e.Count) + rig.Client.Inventory.CountOf(BlockIds.Log);
        rig.Settled(BlockIds.Log);
        rig.Settled(BlockIds.Log);
        Assert.Eventually(() => Seen() == logs, rig.Pump, $"der Spieler sieht alle Stämme ({Seen()} von {logs})");
        int branchy = shape.Count(b => b.Id == BlockIds.BranchyLeaves);
        Assert.True(rig.Settled(ItemIds.Stick) >= branchy, $"verzweigtes Laub gibt jeden Stock ({rig.Total(ItemIds.Stick)} von {branchy})");

        // Von Hand: der Baum bleibt stehen
        Plant();
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        int before = Wood();
        rig.Client.RequestBreak(root.Offset(0, 1, 0));
        Assert.True(rig.Settled(BlockIds.Log) <= before, "ohne Beil kein Holz");
        Assert.True(shape.All(b => rig.Block(root.Offset(b.Dx, b.Dy, b.Dz)) == b.Id), "und der Baum steht noch ganz");
    }

    [Test]
    public static void AStoppedServerFinishesTheTree()
    {
        string dir = MechanicsTests.TempDir();
        var shape = Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9).ToList();
        BlockPos root;
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var client = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => client.Poll(_ => { });
            root = MechanicsTests.Area(client, Pump).Offset(3, 0, 2);
            server.SetBlocks([(root.Offset(0, -1, 0), Soil.Dirt(2)), .. shape.Select(b => (root.Offset(b.Dx, b.Dy, b.Dz), b.Id))]);
            Assert.Eventually(() => shape.All(b => client.World.GetBlock(root.Offset(b.Dx, b.Dy, b.Dz)) == b.Id), Pump, "Birke steht");
            client.SendMove(new Vec3d(root.X - 1.5, root.Y, root.Z + 0.5), 0, 0);
            Grip.Axe(server, client, Pump);
            client.RequestBreak(root);
            Assert.Eventually(() => client.World.GetBlock(root) == BlockIds.Air, Pump, "getroffen");
        }
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var client = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => client.Poll(_ => { });
            Assert.Eventually(() => shape.All(b => client.World.HasChunk(root.Offset(b.Dx, b.Dy, b.Dz).Chunk)), Pump, "Chunks");
            Assert.True(shape.All(b => client.World.GetBlock(root.Offset(b.Dx, b.Dy, b.Dz)) == BlockIds.Air), "nach dem Neustart hängt kein Laub mehr");
        }
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }
}
