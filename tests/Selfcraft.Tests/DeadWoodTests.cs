using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Abgestorbene Bäume: Blöcke, Ausbeute, Brennstoff, Fällen, Formen und wo sie stehen.</summary>
public static class DeadWoodTests
{
    private static readonly ItemStack Axe = new(ItemIds.StoneAxe, 1);

    [Test]
    public static void EveryWoodHasItsDeadBlocks()
    {
        var all = BlockRegistry.All.Where(d => DeadWood.Is(d.Id)).ToList();
        Assert.Equal(110, all.Count, "39 Stämme, 26 Äste, 26 liegende, 13 Stümpfe, 6 trockene");
        Assert.True(all.All(d => d.Id < 48826), "im vergebenen Bereich");
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            foreach (var bark in Enum.GetValues<DeadBark>())
            {
                ushort id = DeadWood.Trunk(wood, bark);
                Assert.True(DeadWood.IsTrunk(id) && DeadWood.WoodOf(id) == wood && DeadWood.BarkOf(id) == bark && Trees.IsLog(id) && !Trees.IsPlacedLog(id), $"{BlockRegistry.Get(id).Name}: Stamm");
                Assert.True(DeadWood.FarLog(id) is > 0 and < 32768 and var far && Trees.IsLog(far), $"{BlockRegistry.Get(id).Name}: aus der Ferne ein Stamm unter 32768");
            }
            foreach (bool bare in new[] { false, true })
                Assert.True(DeadWood.Limb(wood, bare) is var limb && DeadWood.IsLimb(limb) && DeadWood.WoodOf(limb) == wood && Trees.IsLog(limb), $"Ast {wood}");
            foreach (bool z in new[] { false, true })
                Assert.True(DeadWood.Fallen(wood, z) is var log && DeadWood.IsFallen(log) && DeadWood.WoodOf(log) == wood && BlockRegistry.Get(log).Drop == DeadWood.DryLog, $"liegend {wood}");
            Assert.True(DeadWood.IsStump(DeadWood.Stump(wood)) && DeadWood.WoodOf(DeadWood.Stump(wood)) == wood, $"Stumpf {wood}");
        }
        foreach (var d in all)
            Assert.True(ItemCatalog.Listed.Any(i => i.Id == d.Id) == (d.Id == DeadWood.DryLog), $"{d.Name}: nur der trockene Stamm steht in der Liste");
        Assert.True(ItemCatalog.Source(DeadWood.DryLog).Length > 0 && ItemCatalog.Source(DeadWoodItems.DryFirewood).Length > 0, "beide mit Fundort");
        Assert.True(DeadWoodItems.DryFirewood < 30000, "Gegenstände bleiben unter 30000");
    }

    [Test]
    public static void ADryLogGivesFourSticksOfFirewoodOrOldBoards()
    {
        // Vintage Story: log-placed-aged gibt mit dem Beil vier agedfirewood, mit der Säge alte Bretter
        var split = LogWork.Of(Axe, DeadWood.DryLog);
        Assert.True(split is { Sawn: false, Product: DeadWoodItems.DryFirewood }, "das Beil spaltet trockenes Feuerholz ab");
        var sawn = LogWork.Of(new ItemStack(Boards.SawOf(Metal.Copper), 1), DeadWood.DryLog);
        Assert.True(sawn is { Sawn: true } cut && cut.Product == Boards.OfLog(DeadWood.DryLog) && cut.Product != 0, "die Säge schneidet alte Bretter");
        foreach (var (work, want) in new[] { (split!.Value, 4), (sawn!.Value, Boards.PerLog) })
        {
            int got = 0, hits = 0;
            for (int left = LaidLogs.Parts; left > 0 && hits < 30; hits++)
            {
                (left, var drops) = LogWork.Strike(work, DeadWood.DryLog, left);
                got += drops.Where(d => d.Id == work.Product).Sum(d => d.Count);
            }
            Assert.Equal(want, got, $"Ausbeute {ItemRegistry.Get(work.Product).Name}");
        }
        Assert.True(Recipes.Get(DeadWoodItems.FirstRecipe) is null, "im Raster gibt es keinen Weg: gespalten wird am Boden");
        Assert.True(CraftBook.For(DeadWoodItems.DryFirewood).Any(r => r.Count == 4 && r.Recipe.Id == DeadWoodItems.FirstRecipe && r.Recipe.Tool == ToolKind.Axe), "die Fertiger kennen das Spalten");
        for (int axis = 0; axis < 3; axis++)
        {
            ushort laid = LaidLogs.Laid(DeadWood.DryLog, axis), rest = LaidLogs.Worked(laid);
            Assert.True(DeadWood.IsDry(laid) && LaidLogs.AxisOf(laid) == axis && LaidLogs.LogOf(laid) == DeadWood.DryLog && BlockRegistry.Get(laid).Drop == DeadWood.DryLog, $"Achse {axis}");
            Assert.True(DeadWood.IsDryRest(rest) && LaidLogs.IsWorked(rest) && LaidLogs.AxisOf(rest) == axis && LaidLogs.Whole(rest) == laid && BlockRegistry.Get(rest).Drop == BlockIds.Air, $"Rest, Achse {axis}");
        }
    }

    [Test]
    public static void DryWoodBurnsLikeFirewood()
    {
        ushort dry = DeadWoodItems.DryFirewood;
        Assert.Equal(FireRules.FuelSeconds(ItemIds.Firewood), FireRules.FuelSeconds(dry), "so lange wie Feuerholz (24 s in Vintage Story)");
        Assert.Equal(Heat.FuelTemperature(ItemIds.Firewood), Heat.FuelTemperature(dry), "so heiß wie Feuerholz");
        Assert.True(FireRules.FuelSeconds(DeadWood.DryLog) == 40 && Heat.FuelTemperature(DeadWood.DryLog) == 700, "der Stamm 40 s bei 700 °C");
        Assert.True(DeadWoodItems.IsFirewood(dry) && DeadWoodItems.IsFirewood(ItemIds.Firewood) && !DeadWoodItems.IsFirewood(ItemIds.Stick), "Feuerholz jeder Art");
        Assert.Equal(ItemRegistry.MaxStack(ItemIds.Firewood), ItemRegistry.MaxStack(dry), "stapelt wie Feuerholz");
        for (int wood = 0; wood < WildWood.Count; wood++)
            foreach (ushort id in new[] { DeadWood.Trunk(wood, DeadBark.Bark), DeadWood.Limb(wood, true), DeadWood.Fallen(wood, true), DeadWood.Stump(wood), DeadWood.DryLog })
                Assert.True(Blazes.BurnSeconds(id) > 0, $"{BlockRegistry.Get(id).Name} kann brennen");
    }

    [Test]
    public static void LimbsAndStumpsGiveSticksAndFirewood()
    {
        var rng = new Random(38);
        var axe = ItemRegistry.Get(ItemIds.StoneAxe).Tool;
        double Mean(ushort block, ushort item) => Enumerable.Range(0, 4000).Average(_ => BlockDrops.Roll(block, axe, rng).Where(d => d.Id == item).Sum(d => d.Count));
        Assert.True(Mean(DeadWood.Limb(0, false), ItemIds.Stick) is > 1.3 and < 1.7, "ein Ast gibt Stöcke");
        Assert.True(Mean(DeadWood.Stump(2), DeadWoodItems.DryFirewood) is > 1.3 and < 1.7, "ein Stumpf höchstens halb so viel wie ein Stamm");
        Assert.True(BlockDrops.Roll(DeadWood.Trunk(0, DeadBark.Bare), axe, rng) is [{ Id: DeadWood.DryLog, Count: 1 }], "ein Stamm genau einen trockenen Stamm");
    }

    [Test]
    public static void ADeadTreeFallsWholeAndAlone()
    {
        var w = new ChunkMap();
        for (int x = 0; x <= 1; x++)
        for (int y = 2; y <= 4; y++)
            w.PutChunk(new Chunk(new ChunkPos(x, y, 0)));
        var root = new BlockPos(16, 100, 16);
        var tree = new List<BlockPos>();
        void Put(BlockPos p, ushort id, bool mine = true) { w.SetBlock(p, id); if (mine) tree.Add(p); }
        for (int y = 0; y < 7; y++) Put(root.Offset(0, y, 0), DeadWood.Trunk(0, y % 2 == 0 ? DeadBark.Bark : DeadBark.Mossy));
        Put(root.Offset(1, 5, 0), DeadWood.Limb(0, false));
        Put(root.Offset(1, 6, 0), DeadWood.Limb(0, false));
        for (int z = 14; z < 20; z++) for (int x = 14; x < 20; x++) Put(new BlockPos(x, 99, z), BlockIds.Dirt, false);
        // eine lebende Eiche und eine tote Birke daneben
        for (int y = 0; y < 6; y++) { Put(root.Offset(-1, y, 0), BlockIds.Log, false); Put(root.Offset(0, y, 1), DeadWood.Trunk(1, DeadBark.Bark), false); }
        Assert.True(Trees.Find(w, root).ToHashSet().SetEquals(tree), "der ganze tote Baum mit seinen Ästen, sonst nichts");
        Assert.Equal(3 + 2, Trees.Find(w, root.Offset(0, 4, 0)).Count, "ab dem Schnitt");
        Assert.True(Trees.Find(w, root.Offset(-1, 0, 0)).All(p => p.X == root.X - 1), "die Eiche nimmt ihn nicht mit");
    }

    [Test]
    public static void ShapesFollowTheirNeighbours()
    {
        ushort trunk = DeadWood.Trunk(3, DeadBark.Bark), limb = DeadWood.Limb(3, false), other = DeadWood.Trunk(4, DeadBark.Bark);
        int Mask(ushort id, params (int X, int Y, int Z, ushort Id)[] near) => DeadWood.Mask(id, (x, y, z) => near.FirstOrDefault(n => (n.X, n.Y, n.Z) == (x, y, z)).Id);
        Assert.Equal(DeadWood.Up | DeadWood.Down, Mask(trunk, (0, 1, 0, trunk), (0, -1, 0, trunk), (1, 0, 0, limb)), "der Stamm sieht nur Stamm über und unter sich");
        Assert.Equal(0, Mask(trunk, (0, 1, 0, other)), "fremdes Holz zählt nicht");
        Assert.Equal(1 | 8, Mask(limb, (1, 0, 0, trunk), (0, -1, 0, limb), (0, 0, 1, other)), "ein Ast reicht zu Stamm und Ast");
        foreach (var def in BlockRegistry.All.Where(d => DeadWood.Is(d.Id) && !DeadWood.IsDry(d.Id)))
            for (int variant = 0; variant < Models.DeadWoodVariants; variant++)
                foreach (int mask in new[] { 0, 1, 2, 4, 8, 12, 16, 32, 63 })
                {
                    var boxes = Models.DeadWoodForm(def.Id, mask, variant);
                    Assert.True(boxes.Count is > 0 and < 60, $"{def.Name}, {mask}: {boxes.Count} Quader");
                    Assert.True(boxes.All(b => b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0), $"{def.Name}, {mask}, {variant}: jeder Quader hat Ausdehnung");
                }
        double Top(int mask) => Models.DeadWoodForm(trunk, mask, 0).Max(b => b.Y1);
        Assert.True(Top(DeadWood.Up | DeadWood.Down) == 16 && Top(DeadWood.Down) < 19, "wo es weitergeht, bis zur Kante; abgebrochen mit Splittern");
        Assert.True(Models.DeadWoodForm(trunk, DeadWood.Up, 0).Count > Models.DeadWoodForm(trunk, DeadWood.Up | DeadWood.Down, 0).Count, "am Boden läuft er in Wurzeln aus");
    }

    [Test]
    public static void DeadTreesStandWhereTheyBelong()
    {
        const int C = WorldConstants.WorldCenter, range = 1500;
        const double km2 = 4.0 * range * range / 1e6;
        foreach (var (name, mean) in new[] { ("kalt", 1.0), ("gemäßigt", 11.0), ("heiß", 26.0) })
        {
            var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => mean };
            var trees = gen.DeadTreesIn(C - range, C - range, C + range, C + range).ToList();
            var forms = trees.CountBy(t => t.Form).ToDictionary();
            Console.WriteLine($"    {name}: {trees.Count / km2:0} je km², " + string.Join(", ", Enum.GetValues<DeadTreeForm>().Select(f => $"{f} {forms.GetValueOrDefault(f)}")));
            Assert.True(trees.Count / km2 is > 8 and < 400, $"{name}: {trees.Count / km2:0} abgestorbene Bäume je km²");
            Assert.True(forms.Count == 4, $"{name}: stehend, gebrochen, umgestürzt und als Stumpf");
            foreach (var t in trees.Take(400))
            {
                Assert.True(!gen.HasTree(t.X, t.Z, t.Ground) && !gen.IsCaveMouth(t.X, t.Z) && !gen.OverhangNear(t.X, t.Z, 0) && gen.Structures.PlansNear(t.X, t.Z, 0).Count == 0, $"{name}: freier Platz bei {t.X}, {t.Z}");
                Assert.Equal(gen.GroundAt(t.X, t.Z).Height, t.Ground, "steht auf dem Boden");
                Assert.True(t.Blocks.All(b => System.Math.Max(System.Math.Abs(b.Dx), System.Math.Abs(b.Dz)) <= TerrainGenerator.DeadReach), "bleibt in seiner Reichweite");
                Connected(t);
            }
        }

        static void Connected(DeadTree t)
        {
            // stehendes Holz hängt Block an Block am Fuß, sonst fiele ein Teil beim Fällen nicht mit
            var wood = t.Blocks.Where(b => DeadWood.Stands(b.Id)).Select(b => (b.Dx, b.Dy, b.Dz)).ToHashSet();
            if (wood.Count == 0) return;
            var seen = new HashSet<(int X, int Y, int Z)> { (0, 0, 0) };
            var open = new Stack<(int X, int Y, int Z)>(seen);
            while (open.TryPop(out var p))
                foreach (var (dx, dy, dz) in DeadWood.Sides)
                    if (wood.Contains((p.X + dx, p.Y + dy, p.Z + dz)) && seen.Add((p.X + dx, p.Y + dy, p.Z + dz))) open.Push((p.X + dx, p.Y + dy, p.Z + dz));
            Assert.Equal(wood.Count, seen.Count, $"alles hängt zusammen bei {t.X}, {t.Z}");
        }
    }

    [Test]
    public static void ChunksHoldTheTreesTheGeneratorNames()
    {
        const int C = WorldConstants.WorldCenter;
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 11 };
        int full = 0, shrooms = 0, trees = 0;
        foreach (var tree in gen.DeadTreesIn(C - 900, C - 900, C + 900, C + 900).Take(40))
        {
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort At(int x, int y, int z)
            {
                var p = new BlockPos(x, y, z).Chunk;
                if (!chunks.TryGetValue(p, out var c)) chunks[p] = c = gen.Generate(p);
                return c.Get(x & 31, y & 31, z & 31);
            }
            trees++;
            if (tree.Blocks.Where(b => DeadWood.Is(b.Id)).All(b => At(tree.X + b.Dx, tree.Ground + 1 + b.Dy, tree.Z + b.Dz) == b.Id)) full++;
            for (int k = 0; k < 4 * 6; k++)
                if (Facings.Dir(k & 3) is var (dx, dz) && Mushrooms.Of(At(tree.X + dx, tree.Ground + 1 + k / 4, tree.Z + dz)) is { OnTrunk: true }) { shrooms++; break; }
        }
        Console.WriteLine($"    {full} von {trees} stehen genau so in der Welt, {shrooms} tragen Baumpilze");
        Assert.True(trees >= 30 && full >= trees * 0.9, $"{full} von {trees} stehen in der Welt, wie der Erzeuger sie nennt");
    }
}
