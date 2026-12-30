using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Alte Bretter samt Formen und Zaun, gedrehte Maserung, geschnitzte Säulen, Harz an der Akazie, der dünne Zypressenstamm (<see cref="MoreWoods"/>).</summary>
public static class MoreWoodsTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ItemStack Made(ToolKind tool, params ushort[] cells)
    {
        var slots = new ItemStack[9];
        for (int i = 0; i < cells.Length; i++) slots[i] = cells[i] == 0 ? ItemStack.Empty : new ItemStack(cells[i], 1);
        return Recipes.Match(slots)?.Output ?? ItemStack.Empty;
    }

    [Test]
    public static void EveryOldPlankHasStairsAndSlab()
    {
        Assert.Equal(9, MoreWoods.OldPlanks.Length, "alt, uralt, vier verbrannte, drei neue");
        foreach (var (block, of) in MoreWoods.OldPlanks)
        {
            int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == block);
            Assert.True(m >= 0 && Shapes.HasStairs(block), Name(block) + " hat Formen");
            ushort stair = Shapes.Stair(m), slab = Shapes.Slab(m);
            Assert.Equal(new ItemStack(stair, ShapeItems.StairsMade), Made(ToolKind.None, block, 0, 0, block, block), Name(stair));
            Assert.Equal(new ItemStack(slab, ShapeItems.SlabsPerBlock), Made(ToolKind.None, block), Name(slab));
            Assert.Equal(new ItemStack(block, 1), Made(ToolKind.None, slab, 0, 0, slab), "zwei Halbblöcke geben den Block zurück");
            Assert.True(Name(stair).EndsWith(of, StringComparison.Ordinal), Name(stair));
            Assert.True(!Trees.IsPlanks(block) && !Recipes.Accepts(Recipes.AnyPlanks, block), Name(block) + " zählen nicht als Bretter");
            Assert.Equal(20.0, FireRules.FuelSeconds(block), Name(block) + " brennen wie Bretter");
            Assert.Equal(32, ItemRegistry.MaxStack(block), Name(block));
        }
    }

    [Test]
    public static void OldPlanksMakeFencesAndGates()
    {
        for (int age = 0; age < MoreWoods.FenceKinds; age++)
        {
            ushort old = MoreWoods.PlanksOf(age), fence = MoreWoods.Fence(age), gate = MoreWoods.Gate(age);
            ushort board = Boards.OfPlanks(old);
            Assert.Equal(new ItemStack(fence, 8), Made(ToolKind.None, board, ItemIds.Stick, board, board, ItemIds.Stick, board), Name(fence));
            Assert.Equal(new ItemStack(gate, 1), Made(ToolKind.None, ItemIds.Stick, board, ItemIds.Stick, ItemIds.Stick, board, ItemIds.Stick), Name(gate));
            Assert.True(Fences.Is(fence) && Fences.GateOf(fence) == gate && Fences.KindOf(gate) == FenceKind.Board && Gates.IsFenceGate(gate), Name(fence));
            for (int state = 0; state < Gates.FenceGateStates; state++) Assert.Equal(gate, Gates.ItemOf((ushort)(gate + state)), "jeder Zustand gehört zum selben Tor");
            Assert.True(Models.Connected(fence, 3).All(b => b.Tile == MoreWoods.LathTile(age)), Name(fence) + " zeigt die alten Latten");
        }
        Assert.True(FireRules.FuelSeconds(MoreWoods.Fence(0)) == 10 && FireRules.FuelSeconds(MoreWoods.Gate(1)) == 10, "brennt wie jeder Bretterzaun");
    }

    /// <summary>Der Schraubenschlüssel dreht die Maserung reihum: längs, quer, stehend. Abgebaut sind es gewöhnliche Bretter.</summary>
    [Test]
    public static void TheWrenchTurnsTheGrain()
    {
        var seen = new HashSet<ushort>();
        foreach (ushort plank in Trees.AllPlanks)
        {
            Assert.True(ToolRules.CanTurn(plank), Name(plank));
            ushort across = ToolRules.Turned(plank, 1), upright = ToolRules.Turned(across, 1);
            Assert.True(MoreWoods.GrainOf(across) == MoreWoods.Across && MoreWoods.GrainOf(upright) == MoreWoods.Upright, Name(plank));
            Assert.True(ToolRules.Turned(upright, 1) == plank && ToolRules.Turned(plank, -1) == upright && ToolRules.Turned(upright, -1) == across, "reihum und zurück");
            foreach (ushort id in new[] { across, upright })
            {
                Assert.True(seen.Add(id) && BlockRegistry.Get(id).Drop == plank && BlockRegistry.Get(id).TileSide == BlockRegistry.Get(plank).TileSide, Name(id));
                Assert.True(ItemCatalog.Listed.All(d => d.Id != id), Name(id) + " steht nur in der Welt");
            }
            // liegend gedreht: oben anders, an den Seiten gleich; stehend: die Seiten anders
            var (top, side) = (MoreWoods.Face(BlockRegistry.Get(across), 0).Turn, MoreWoods.Face(BlockRegistry.Get(across), 2).Turn);
            Assert.True(top == 1 && side == 0 && MoreWoods.Face(BlockRegistry.Get(upright), 0).Turn == 0 && MoreWoods.Face(BlockRegistry.Get(upright), 4).Turn == 1, Name(plank));
        }
        Assert.Equal(24, seen.Count, "zwölf Hölzer, zwei Richtungen");

        using var rig = new Rig();
        var at = rig.At(2);
        rig.Build((at, BlockIds.PineLog)); // Platz frei machen
        rig.Build((at, BlockIds.PinePlanks));
        rig.Hold(ToolItems.WrenchOf(Metal.Iron), 1);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == MoreWoods.WithGrain(BlockIds.PinePlanks, MoreWoods.Across), rig.Pump, "quer");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == MoreWoods.WithGrain(BlockIds.PinePlanks, MoreWoods.Upright), rig.Pump, "stehend");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.PinePlanks, rig.Pump, "wieder längs");
    }

    [Test]
    public static void ColumnsAndThinLogsLieDownLikeLogs()
    {
        ushort[] items = [.. Enumerable.Range(0, 6).Select(k => MoreWoods.Column(k / 2, k % 2 == 1)), MoreWoods.ThinCypress];
        var axe = ItemRegistry.Tool(ItemIds.FlintAxe);
        foreach (ushort item in items)
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == item) && ItemRegistry.MaxStack(item) == 16 && ItemCatalog.Source(item).Length > 20, Name(item));
            for (int axis = 0; axis < 3; axis++)
            {
                ushort id = MoreWoods.Placed(item, axis);
                Assert.True(MoreWoods.CanLay(id) && MoreWoods.Placed(id, 0) == item && BlockDrops.Roll(id, axe, new Random(1)).Single() == new ItemStack(item, 1), $"{Name(item)}, Achse {axis}");
                Assert.Equal(axis == 0, ItemCatalog.Listed.Any(d => d.Id == id), $"{Name(item)}, Achse {axis} im Verzeichnis");
                if (MoreWoods.IsColumn(id) && axis > 0)
                    for (int f = 0; f < 6; f++)
                        Assert.Equal((f is 2 or 3 && axis == LaidLogs.AlongX) || (f is 4 or 5 && axis == LaidLogs.AlongZ), MoreWoods.Face(BlockRegistry.Get(id), f).Tile == BlockRegistry.Get(item).TileTop, "Stirnholz an den Enden");
            }
        }
        for (int axis = 0; axis < 3; axis++)
        {
            var b = Models.Bounds(Models.Block(MoreWoods.Placed(MoreWoods.ThinCypress, axis))!);
            (float X, float Y, float Z) size = (b.X1 - b.X0, b.Y1 - b.Y0, b.Z1 - b.Z0);
            float along = axis == 0 ? size.Y : axis == LaidLogs.AlongX ? size.X : size.Z;
            Assert.True(MathF.Abs(along - 1) < 0.01f && MathF.Abs(size.X + size.Y + size.Z - along - 1) < 0.02f, $"acht Pixel dick, einen Block lang: {size}");
        }

        using var rig = new Rig();
        rig.Build((rig.At(2), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone));
        rig.Hold(MoreWoods.ThinCypress, 4);
        rig.Place(rig.At(1), 1, MoreWoods.Placed(MoreWoods.ThinCypress, LaidLogs.AlongX), "an der Seite liegt er");
    }

    [Test]
    public static void TheThinLogSplitsIntoFirewood()
    {
        Assert.Equal(MoreWoods.ThinCypress, Trees.Drop(BlockIds.MedCypressLog), "die Mittelmeerzypresse gibt ihn beim Fällen");
        Assert.Equal(new ItemStack(ItemIds.Firewood, MoreWoods.ThinFirewood), Made(ToolKind.Axe, ItemIds.FlintAxe, 0, 0, MoreWoods.ThinCypress), "mit dem Beil gespalten");
        Assert.True(FireRules.FuelSeconds(MoreWoods.ThinCypress) == 48, "brennt auch ganz");
        Assert.True(!Trees.IsLog(MoreWoods.ThinCypress) && !Recipes.Accepts(Recipes.AnyLog, MoreWoods.ThinCypress), "zu dünn für Bretter");
    }

    [Test]
    public static void SomeAcaciasCarryResin()
    {
        int resin = 0;
        for (int i = 0; i < 60000; i++)
        {
            ushort grown = WildStuffs.GrownLog(7, i % 60, 60 + i / 3600, i / 60 % 60, BlockIds.AcaciaLog);
            Assert.True(grown is BlockIds.AcaciaLog or MoreWoods.AcaciaResin, "Akazie bleibt Akazie");
            if (grown == MoreWoods.AcaciaResin) resin++;
        }
        Assert.True(resin is > 480 and < 720, $"etwa jeder hundertste ({resin})");
        foreach (ushort id in new[] { MoreWoods.AcaciaResin, MoreWoods.AcaciaResinPicked })
        {
            Assert.True(Trees.IsLog(id) && Trees.DefOf(id)?.Kind == TreeKind.Acacia && Trees.Drop(id) == BlockIds.AcaciaLog, "gehört zur Akazie und gibt gewöhnliches Akazienholz");
            Assert.True(ItemCatalog.Listed.All(d => d.Id != id) && Enumerable.Range(0, 6).Count(f => WildStuffs.ResinCover(id, f, 3, 70, 3) > 0) == 2, "steht nur in der Welt, Harz an zwei Seiten");
        }

        using var rig = new Rig();
        var log = rig.At(2, 1);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (rig.At(2), BlockIds.AcaciaLog), (log, MoreWoods.AcaciaResin));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.UseBlock(log);
        Assert.Eventually(() => rig.Block(log) == MoreWoods.AcaciaResinPicked && rig.Client.Inventory.CountOf(ItemIds.Resin) == 1, rig.Pump, "ein Harz, die Wunde bleibt");
        rig.Server.SetBlockTimerForTest(log, 0);
        Assert.Eventually(() => rig.Block(log) == MoreWoods.AcaciaResin, rig.Pump, "wieder da", timeoutMs: 5000);
    }

    /// <summary>In den Schatzkammern der verschütteten Anlagen tragen vier Säulen die Decke, unten der Fuß, oben der Kopf; die Kammer bleibt begehbar.</summary>
    [Test]
    public static void ColumnsHoldUpTheVault()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10 };
        int mid = WorldConstants.WorldCenter / TerrainGenerator.SiteCell, sites = 0, with = 0;
        var kinds = new HashSet<ushort>();
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++)
        {
            if (gen.SiteOfCell(mid + i, mid + j) is not { } site) continue;
            sites++;
            int feet = 0;
            for (int y = site.Y0; y < site.Y0 + site.SizeY; y++)
            for (int z = site.Z0; z < site.Z0 + site.SizeZ; z++)
            for (int x = site.X0; x < site.X0 + site.SizeX; x++)
            {
                ushort id = site.At(x, y, z);
                if (id == ExploreSite.Keep || !MoreWoods.IsColumn(id)) continue;
                kinds.Add(id);
                if (id != MoreWoods.Column(MoreWoods.Foot, false) && id != MoreWoods.Column(MoreWoods.Foot, true)) continue;
                feet++;
                int top = y + 1;
                while (MoreWoods.IsColumn(site.At(x, top, z))) top++;
                ushort head = site.At(x, top - 1, z);
                Assert.True(head == MoreWoods.Column(MoreWoods.Head, false) || head == MoreWoods.Column(MoreWoods.Head, true), "oben der Kopf");
                Assert.True(BlockRegistry.Get(site.At(x, top, z)).Solid && BlockRegistry.Get(site.At(x, y - 1, z)).Solid, "steht auf dem Boden und trägt die Decke");
            }
            Assert.True(feet <= 4, $"{feet} Säulen");
            if (feet >= 3) with++;
        }
        Assert.True(sites >= 6 && with >= sites * 2 / 3 && kinds.Count == 6, $"{with} von {sites} Anlagen mit Säulen, {kinds.Count} Arten");
    }

    /// <summary>In manchen Ruinen ist ein Teil der Bretter altes Akazien- oder Ebenholz.</summary>
    [Test]
    public static void SomeRuinsHaveOldAcaciaAndEbony()
    {
        var gen = new TerrainGenerator(11);
        var count = new Dictionary<ushort, int>();
        foreach (var def in StructureRegistry.All)
            for (int i = 0; i < 24; i++)
                foreach (var (_, id) in StructurePlan.Create(gen, def, 4000 + i * 300, -2500 + i * 170, i % 4).Build().Blocks)
                    if (MoreWoods.IsOldPlanks(id) || JoineryIds.IsOldPlanks(id)) count[id] = count.GetValueOrDefault(id) + 1;
        string told = string.Join(", ", count.Select(c => $"{Name(c.Key)} {c.Value}"));
        Assert.True(count.GetValueOrDefault(MoreWoods.OldAcacia) > 10 && count.GetValueOrDefault(MoreWoods.OldEbony) > 5 && count.GetValueOrDefault(MoreWoods.RottenEbony) > 2, told);
        Assert.True(count[JoineryIds.AgedPlanks] > 5 * count[MoreWoods.OldAcacia], "gewöhnliche alte Bretter überwiegen: " + told);
    }

    /// <summary>In Ruinen ab der Bronzezeit sind viele Leitern aus alten oder uralten Brettern, jede von unten bis oben gleich.</summary>
    [Test]
    public static void LaddersInRuinsHaveAged()
    {
        var gen = new TerrainGenerator(11);
        var ages = new int[3];
        foreach (var def in StructureRegistry.All)
            for (int i = 0; i < 12; i++)
            {
                var plan = StructurePlan.Create(gen, def, 4000 + i * 300, -2500 + i * 170, i % 4);
                var blocks = plan.Build().Blocks.ToDictionary(b => b.Key, b => b.Value);
                foreach (var (p, id) in blocks)
                {
                    if (!Ladders.Is(id)) continue;
                    int age = System.Math.Max(0, WoodVariants.Of(id) - WoodVariants.Aged + 1);
                    ages[age]++;
                    Assert.True(age == 0 || def.Epoch >= Epoch.Bronze, def.Key + ": davor gibt es keine Bretter");
                    if (blocks.TryGetValue(p.Offset(0, 1, 0), out ushort up) && Ladders.Is(up)) Assert.Equal(WoodVariants.Of(id), WoodVariants.Of(up), def.Key + ": eine Leiter, ein Alter");
                }
            }
        Assert.True(ages[0] > 0 && ages[1] > ages[2] && ages[2] > 0, $"frisch {ages[0]}, alt {ages[1]}, uralt {ages[2]}");
    }
}
