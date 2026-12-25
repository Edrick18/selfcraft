using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 2: Steinzeit-Anfang wie in Vintage Story.</summary>
public static class StoneAgeTests
{
    [Test]
    public static void ShapedRecipesToolsAndStoneKnapping()
    {
        ushort blade = ItemRegistry.Head(FlintHead.Blade);
        var grid = new ItemStack[9];
        grid[1] = new(blade, 1);
        grid[4] = new(ItemIds.Stick, 1);
        Assert.Equal((int)ItemIds.FlintKnife, (int)(Recipes.Match(grid)?.Output.Id ?? 0), "Klinge über dem Stock gibt ein Messer");
        grid = new ItemStack[9];
        grid[2] = new(blade, 1);
        grid[5] = new(ItemIds.Stick, 1);
        Assert.Equal((int)ItemIds.FlintKnife, (int)(Recipes.Match(grid)?.Output.Id ?? 0), "die Form darf verschoben liegen");
        grid = new ItemStack[9];
        grid[1] = new(ItemIds.Stick, 1);
        grid[4] = new(blade, 1);
        Assert.True(Recipes.Match(grid) is null, "Stock über der Klinge gibt nichts");

        // Fackel: zwei Trockengras in einem Feld über dem Stock
        grid = new ItemStack[9];
        grid[0] = new(ItemIds.DryGrass, 1);
        grid[3] = new(ItemIds.Stick, 1);
        Assert.True(Recipes.Match(grid) is null, "ein Trockengras reicht nicht für die Fackel");
        grid[0] = new(ItemIds.DryGrass, 2);
        var torch = Recipes.Match(grid, out _, out var take);
        Assert.True(torch?.Output.Id == BlockIds.TorchUnlit && take[0] == 2 && take[3] == 1, "Fackel ist unangezündet und nimmt zwei Trockengras");

        // Feuerholz: Beil über dem Stamm, das Beil bleibt
        grid = new ItemStack[9];
        grid[0] = new(ItemIds.FlintAxe, 1);
        grid[3] = new(BlockIds.Log, 1);
        var wood = Recipes.Match(grid, out int toolSlot);
        Assert.True(wood?.Output.Id == ItemIds.Firewood && toolSlot == 0, "Beil spaltet den Stamm zu Feuerholz");
        Assert.True(!Recipes.All.Any(r => r.Output.Id == ItemIds.Stick && r.Inputs.Contains(BlockIds.Log)), "Stöcke gibt es nicht aus Stämmen");
        Assert.True(!Recipes.All.Any(r => r.Inputs.Contains(ItemIds.PlantFiber)), "Pflanzenfaser braucht kein Rezept mehr");
        Assert.True(Recipes.Accepts(Recipes.PoorSoil, Soil.Dirt(1)) && !Recipes.Accepts(Recipes.PoorSoil, Soil.Dirt(3)), "Lehmziegel nur aus magerer Erde");

        // Werkzeugwerte wie in Vintage Story; Stein hält weniger als Feuerstein
        Assert.Equal(60, ItemRegistry.Get(ItemIds.FlintAxe).Durability, "Feuersteinbeil 60");
        Assert.Equal(130, ItemRegistry.Get(ItemIds.FlintKnife).Durability, "Feuersteinmesser 130");
        Assert.Equal(50, ItemRegistry.Get(ItemIds.StoneAxe).Durability, "Steinbeil 50");
        Assert.True(ItemRegistry.Get(ItemIds.FlintAxeBone).Durability > ItemRegistry.Get(ItemIds.FlintAxe).Durability, "mit Knochengriff hält es länger");

        // Stein klopfen wie Feuerstein
        Assert.Equal(WorkKind.StoneKnapping, Workpieces.KindFor(ItemIds.StoneChunk), "loser Stein wird geklopft");
        Assert.Equal(6, Workpieces.For(WorkKind.StoneKnapping).Count(), "fünf Teile und die Pfeilspitzen aus Stein");
        Assert.True(Workpieces.For(WorkKind.StoneKnapping).All(r => r.Output.Id >= ItemIds.StoneHead0 && r.Output.Id < ItemIds.StoneHead0 + 5
            || r.Output.Id == ItemIds.StoneArrowhead), "Stein gibt Steinteile");
    }

    [Test]
    public static void DropsLikeVintageStory()
    {
        var rng = new Random(7);
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        int sticks = 0, seeds = 0;
        for (int i = 0; i < 20000; i++)
            foreach (var d in BlockDrops.Roll(BlockIds.Leaves, null, rng))
            {
                if (d.Id == ItemIds.Stick) sticks += d.Count;
                if (d.Id == ItemIds.OakSeed) seeds += d.Count;
            }
        Assert.True(sticks is > 300 and < 500 && seeds is > 300 and < 500, $"Laub: je etwa 2 % Stock und Eichensamen ({sticks}, {seeds} von 20000)");
        Assert.True(Enumerable.Range(0, 200).All(_ => BlockDrops.Roll(BlockIds.BranchyLeaves, null, rng).Any(d => d.Id == ItemIds.Stick)), "verzweigtes Laub gibt immer einen Stock");
        Assert.True(BlockDrops.Roll(BlockIds.TallGrass, null, rng).Count == 0, "Gras ohne Messer gibt nichts");
        Assert.True(BlockDrops.Roll(BlockIds.TallGrass, knife, rng) is [{ Id: ItemIds.DryGrass, Count: 1 }], "Gras mit dem Messer gibt Trockengras");
        Assert.True(Enumerable.Range(0, 2000).All(_ => BlockDrops.Roll(BlockIds.Gravel, null, rng).All(d => d.Id == BlockIds.Gravel)), "Kies gibt keinen Feuerstein");
        var ripe = Enumerable.Range(0, 2000).SelectMany(_ => BlockDrops.Roll(Farming.Flax.RipeStage, null, rng)).ToList();
        double fibers = ripe.Where(d => d.Id == ItemIds.FlaxFibers).Sum(d => d.Count) / 2000.0;
        Assert.True(fibers is > 3.8 and < 4.2, $"reifer Flachs gibt etwa 4 Fasern ({fibers:0.00})");
        Assert.True(ripe.Any(d => d.Id == ItemIds.FlaxGrain) && ripe.Any(d => d.Id == ItemIds.FlaxSeeds), "dazu Körner und Samen");
    }

    [Test]
    public static void WorldHasFlintVeinsAndWildPlants()
    {
        var gen = new TerrainGenerator(4711);
        int veins = 0, loose = 0, looseOverVein = 0, sticks = 0;
        var crops = new Dictionary<string, int>();
        int c0x = WorldConstants.WorldCenter >> 5, c0z = WorldConstants.WorldCenter >> 5;
        for (int cz = c0z - 6; cz < c0z + 6; cz++)
        for (int cx = c0x - 6; cx < c0x + 6; cx++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
            if (chunk.IsUniform) continue;
            for (int y = 0; y < WorldConstants.ChunkSize; y++)
            for (int z = 0; z < WorldConstants.ChunkSize; z++)
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                ushort id = chunk.Get(x, y, z);
                if (id == BlockIds.FlintVein) veins++;
                else if (id == BlockIds.LooseFlint)
                {
                    if (gen.Structures.PlanAt(cx * 32 + x, cz * 32 + z) != null) continue; // Bauwerke (Lager, Steinschlagplatz, Altar) streuen Feuerstein auch neben den Adern aus
                    loose++;
                    if (gen.FlintVeinAt(cx * 32 + x, cz * 32 + z, 4)) looseOverVein++;
                }
                else if (id == BlockIds.LooseSticks) sticks++;
                else if (Farming.CropOf(id) is { } crop) crops[crop.Name] = crops.GetValueOrDefault(crop.Name) + 1;
            }
        }
        Assert.True(veins > 0, "Feuersteinadern im Sedimentgestein");
        Assert.True(loose > 0 && looseOverVein == loose, $"loser Feuerstein liegt nur über Adern ({looseOverVein} von {loose})");
        Assert.True(sticks > 0, "lose Stöcke im Wald");
        Assert.True(new[] { "Dinkel", "Flachs" }.All(crops.ContainsKey), $"wilder Weizen und Flachs wachsen ({string.Join(", ", crops.Select(kv => $"{kv.Key} {kv.Value}"))})");
        // Möhren sind seltener (4 % der Chunks); seit Grafik-Plan Teil 25 mehr Wald, deshalb im weiteren Umkreis gesucht
        bool carrots = false;
        for (int cz = c0z - 20; cz < c0z + 20 && !carrots; cz++)
        for (int cx = c0x - 20; cx < c0x + 20 && !carrots; cx++)
        for (int z = 0; z < 32 && !carrots; z += 2)
        for (int x = 0; x < 32 && !carrots; x += 2)
        {
            int wx = cx * 32 + x, wz = cz * 32 + z, h = gen.SurfaceHeight(wx, wz);
            carrots = h >= WorldConstants.SeaLevel && Farming.CropOf(gen.WildCropAt(wx, wz, h))?.Name == "Möhren";
        }
        Assert.True(carrots, "wilde Möhren wachsen");
        Console.WriteLine($"    Stichprobe 384 × 384: {veins} Aderblöcke, {loose} lose Feuersteine, {sticks} lose Stöcke, "
                          + string.Join(", ", crops.Select(kv => $"{kv.Key} {kv.Value}")));
    }

    [Test]
    public static void FellTreesPlantSeedsCutGrassLightTorchesAndDaub()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        var options = new ServerOptions
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
            ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true,
        };
        try
        {
            BlockPos torchSpot;
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                void Hold(ushort id)
                {
                    a.SelectSlot(SlotOf(id));
                    Pump();
                }
                int OnGround(ushort id) => a.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == id).Sum(e => e.Count);
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                a.SendChat("/zeit 12");
                double temp = server.TemperatureForTest(feet);
                Assert.True(temp > 8, $"warm genug für Bäume und Gras ({temp:0.0} °C)");

                // Fremdes Holz in der Nähe weg, damit das Laub sicher zerfällt. Vorher müssen alle Chunks des Bereichs beim Client sein:
                // sonst bleibt Laub in einem noch fehlenden Nachbarchunk stehen und wächst später an die Krone (gefunden 45 statt 39),
                // oder der Server hat den Chunk noch nicht und überspringt dort beim Setzen eine Kronenspalte (35 statt 39)
                var area = new HashSet<ChunkPos>();
                for (int dy = -2; dy <= 12; dy++)
                for (int dz = -8; dz <= 8; dz++)
                for (int dx = -8; dx <= 12; dx++)
                    area.Add(feet.Offset(dx, dy, dz).Chunk);
                Assert.Eventually(() => area.All(a.World.HasChunk), Pump, "alle Chunks rund um den Baum");
                var clear = new List<(BlockPos, ushort)>();
                for (int dy = -2; dy <= 12; dy++)
                for (int dz = -8; dz <= 8; dz++)
                for (int dx = -8; dx <= 12; dx++)
                {
                    var p = feet.Offset(dx, dy, dz);
                    ushort id = a.World.GetBlock(p);
                    bool box = dx is >= 1 and <= 3 && dz is >= -1 and <= 1 && dy >= 0 && dy <= 6;
                    if (dx is >= 1 and <= 3 && dz is >= -1 and <= 1 && dy is -1 or -2) clear.Add((p, dy == -1 ? Soil.Grass(2) : Soil.Dirt(2))); // fester Grund, auch wenn das Land hier abfällt
                    else if (Trees.IsAnyLog(id) || Trees.IsLeaves(id) || box && id != BlockIds.Air) clear.Add((p, BlockIds.Air));
                }
                if (clear.Count > 0) server.SetBlocks(clear.ToArray());

                // Ein Baum: fünf Stämme, Krone mit verzweigtem Laub
                var trunk = feet.Offset(2, 0, 0);
                var tree = new List<(BlockPos, ushort)>();
                for (int y = 0; y < 5; y++) tree.Add((trunk.Offset(0, y, 0), BlockIds.Log));
                for (int y = 3; y <= 6; y++)
                for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                    if ((ox != 0 || oz != 0 || y > 4))
                        tree.Add((trunk.Offset(ox, y, oz), ox == 0 && oz == 0 || System.Math.Abs(ox) + System.Math.Abs(oz) == 1 && y <= 4 ? BlockIds.BranchyLeaves : BlockIds.Leaves));
                server.SetBlocks(tree.ToArray());
                // jeder Block des Baums, nicht nur der oberste: die Krone kann über eine Chunkgrenze reichen
                Assert.Eventually(() => tree.All(t => a.World.GetBlock(t.Item1) == t.Item2), Pump, "Baum steht");
                var found = Trees.Find(a.World, trunk);
                Assert.Equal(tree.Count, found.Count, "der ganze Baum wird gefunden");
                double resistance = Trees.Resistance(a.World, found);
                Assert.True(resistance > 3, $"großer Baum braucht länger ({resistance:0.0} × so lange)");

                // Ohne Beil gibt ein Stamm nichts her; mit dem Beil fällt der ganze Baum, jeder Stamm kostet einen Punkt
                a.SendChat("/gib flint_axe");
                a.SendChat("/gib flint_knife");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FlintAxe) == 1 && a.Inventory.CountOf(ItemIds.FlintKnife) == 1, Pump, "Beil und Messer");
                Assert.Equal(0, BlockDrops.Roll(BlockIds.Log, null, new Random(1)).Count, "Stamm von Hand gibt nichts");
                Hold(ItemIds.FlintAxe);
                a.RequestBreak(trunk);
                Assert.Eventually(() => found.All(p => a.World.GetBlock(p) == BlockIds.Air), Pump, "Baum gefällt");
                Assert.Eventually(() => a.Inventory.SelectedStack.Data == 5, Pump, $"fünf Stämme kosten fünf Punkte ({a.Inventory.SelectedStack.Data})");
                Assert.Eventually(() => OnGround(BlockIds.Log) + a.Inventory.CountOf(BlockIds.Log) == 5, Pump, "fünf Stämme");

                // Gesetzter Stamm gehört zu keinem Baum; nimmt man ihn weg, zerfällt das Laub daneben ohne etwas herzugeben
                a.SendChat("/gib log 1");
                Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Log) >= 1, Pump, "Stamm in der Hand");
                Hold(BlockIds.Log);
                a.RequestPlace(trunk);
                Assert.Eventually(() => a.World.GetBlock(trunk) == BlockIds.LogPlaced, Pump, "gesetzter Stamm");
                server.SetBlocks((trunk.Offset(0, 1, 0), BlockIds.Leaves), (trunk.Offset(1, 1, 0), BlockIds.Leaves));
                Assert.Eventually(() => a.World.GetBlock(trunk.Offset(1, 1, 0)) == BlockIds.Leaves, Pump, "Laub am gesetzten Stamm");
                int sticksBefore = OnGround(ItemIds.Stick) + a.Inventory.CountOf(ItemIds.Stick);
                Hold(ItemIds.FlintAxe);
                a.RequestBreak(trunk);
                Assert.Eventually(() => a.World.GetBlock(trunk) == BlockIds.Air, Pump, "gesetzter Stamm einzeln abgebaut");
                Assert.Eventually(() => a.World.GetBlock(trunk.Offset(0, 1, 0)) == BlockIds.Air && a.World.GetBlock(trunk.Offset(1, 1, 0)) == BlockIds.Air,
                    Pump, "Laub ohne Holz zerfällt", timeoutMs: 8000);
                Assert.True(OnGround(ItemIds.Stick) + a.Inventory.CountOf(ItemIds.Stick) <= sticksBefore, "zerfallendes Laub gibt nichts");

                // Gras mit dem Messer schneiden: Stummel bleibt und wächst nach
                var grass = trunk.Offset(0, 0, 1);
                server.SetBlocks((grass.Offset(0, -1, 0), Soil.Grass(2)), (grass, BlockIds.TallGrass));
                Assert.Eventually(() => a.World.GetBlock(grass) == BlockIds.TallGrass, Pump, "hohes Gras");
                Hold(ItemIds.FlintKnife);
                a.RequestBreak(grass);
                Assert.Eventually(() => a.World.GetBlock(grass) == BlockIds.TallGrassCut, Pump, "Stummel");
                Assert.Eventually(() => OnGround(ItemIds.DryGrass) + a.Inventory.CountOf(ItemIds.DryGrass) >= 1, Pump, "Trockengras");
                double? left = server.BlockTimerHoursLeftForTest(grass);
                Assert.True(left is > 199 and <= 200, $"wächst in 200 Stunden nach ({left}, {a.World.GetBlock(grass)})");
                server.SetBlockTimerForTest(grass, 0);
                Assert.Eventually(() => a.World.GetBlock(grass) == BlockIds.TallGrass, Pump, "nachgewachsen", timeoutMs: 5000);

                // Eichensamen pflanzen: keimt, wird Setzling, dann Baum
                var soil = trunk.Offset(0, -1, -1);
                var seedSpot = soil.Offset(0, 1, 0);
                server.SetBlocks((soil, Soil.Grass(2)), (seedSpot, BlockIds.Air));
                int seeds = a.Inventory.CountOf(ItemIds.OakSeed); // vom Laub beim Fällen vielleicht schon einer
                a.SendChat("/gib oak_seed 2");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.OakSeed) == seeds + 2 && a.World.GetBlock(soil) == Soil.Grass(2), Pump, "Eichensamen");
                Hold(ItemIds.OakSeed);
                a.UseBlock(soil);
                Pump();
                Assert.Equal(BlockIds.Air, a.World.GetBlock(seedSpot), "ohne Umschalt wird nichts gepflanzt");
                a.UseBlock(soil, sneak: true);
                Assert.Eventually(() => a.World.GetBlock(seedSpot) == BlockIds.TreeSeedling && a.Inventory.CountOf(ItemIds.OakSeed) == seeds + 1, Pump, "gepflanzt");
                Assert.True(server.BlockTimerHoursLeftForTest(seedSpot) is >= 24 and <= 48, "keimt in 1 bis 2 Tagen");
                server.SetBlockTimerForTest(seedSpot, 0);
                Assert.Eventually(() => a.World.GetBlock(seedSpot) == BlockIds.Sapling, Pump, "gekeimt", timeoutMs: 5000);
                Assert.True(server.BlockTimerHoursLeftForTest(seedSpot) is >= 10 * 24 and <= 18 * 24, "Baum in 10 bis 18 Tagen");
                server.SetBlockTimerForTest(seedSpot, 0);
                Assert.Eventually(() => a.World.GetBlock(seedSpot) == BlockIds.Log, Pump, "zum Baum gewachsen", timeoutMs: 5000);

                // Fackeln: an einer brennenden Fackel wird der ganze Stapel angezündet
                var lit = feet.Offset(-2, 0, 0);
                server.SetBlocks((lit.Offset(0, -1, 0), BlockIds.Granite), (lit, BlockIds.Torch));
                a.SendChat("/gib torch_unlit 3");
                Assert.Eventually(() => a.Inventory.CountOf(BlockIds.TorchUnlit) == 3 && a.World.GetBlock(lit) == BlockIds.Torch, Pump, "unangezündete Fackeln");
                Hold(BlockIds.TorchUnlit);
                Assert.True(GameServer.IgniteSecondsWith(BlockIds.Torch, BlockIds.TorchUnlit) == 2, "2 Sekunden an die Flamme halten");
                a.Ignite(lit, false);
                a.Ignite(lit, true);
                Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Torch) == 3 && a.Inventory.CountOf(BlockIds.TorchUnlit) == 0, Pump, "alle drei brennen");

                // Gesetzt brennt sie 48 Stunden, dann ist sie aus und gibt nur noch eine unangezündete her
                torchSpot = feet.Offset(-2, 0, 1);
                server.SetBlocks((torchSpot.Offset(0, -1, 0), BlockIds.Granite), (torchSpot, BlockIds.Air));
                Assert.Eventually(() => a.World.GetBlock(torchSpot.Offset(0, -1, 0)) == BlockIds.Granite, Pump, "Platz für die Fackel");
                Hold(BlockIds.Torch);
                a.RequestPlace(torchSpot);
                Assert.Eventually(() => a.World.GetBlock(torchSpot) == BlockIds.Torch, Pump, "Fackel gesetzt");
                Assert.True(server.BlockTimerHoursLeftForTest(torchSpot) is > 47 and <= 48, "brennt 48 Stunden");

                // Eine gesetzte unangezündete Fackel zündet man mit dem Feuerbohrer an
                var unlit = feet.Offset(-2, 0, -1);
                server.SetBlocks((unlit.Offset(0, -1, 0), BlockIds.Granite), (unlit, BlockIds.TorchUnlit));
                a.SendChat("/gib fire_drill");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FireDrill) == 1 && a.World.GetBlock(unlit) == BlockIds.TorchUnlit, Pump, "Feuerbohrer");
                Hold(ItemIds.FireDrill);
                a.Ignite(unlit, false);
                a.Ignite(unlit, true);
                Assert.Eventually(() => a.World.GetBlock(unlit) == BlockIds.Torch, Pump, "angezündet");
                server.SetBlockTimerForTest(unlit, 0);
                Assert.Eventually(() => a.World.GetBlock(unlit) == BlockIds.TorchBurnedOut, Pump, "abgebrannt", timeoutMs: 5000);
                Assert.True(BlockDrops.Roll(BlockIds.TorchBurnedOut, null, new Random(1)) is [{ Id: BlockIds.TorchUnlit, Count: 1 }],
                    "abgebrannte Fackel gibt eine unangezündete");

                // Lehmputz: sechs auf den Flechtzaun, dann je einer
                var wall = feet.Offset(0, 0, -2);
                server.SetBlocks((wall.Offset(0, -1, 0), BlockIds.Granite), (wall, BlockIds.WattleFence));
                a.SendChat("/gib daub 8");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Daub) == 8 && a.World.GetBlock(wall) == BlockIds.WattleFence, Pump, "Lehmputz");
                Hold(ItemIds.Daub);
                a.UseBlock(wall);
                Assert.Eventually(() => a.World.GetBlock(wall) == BlockIds.DaubWattleRaw && a.Inventory.CountOf(ItemIds.Daub) == 2, Pump, "erste Schicht: 6");
                a.UseBlock(wall);
                Assert.Eventually(() => a.World.GetBlock(wall) == BlockIds.DaubWattleCracked && a.Inventory.CountOf(ItemIds.Daub) == 1, Pump, "zweite Schicht: 1");
                a.UseBlock(wall);
                Assert.Eventually(() => a.World.GetBlock(wall) == BlockIds.WattleDaub && a.Inventory.CountOf(ItemIds.Daub) == 0, Pump, "fertige Flechtwerkwand");
            }

            // Neustart: die Fackel brennt weiter mit ihrer Restzeit
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => a.World.GetBlock(torchSpot) == BlockIds.Torch, () => a.Poll(_ => { }), "Fackel nach dem Neustart");
                Assert.True(server.BlockTimerHoursLeftForTest(torchSpot) is > 40 and <= 48, "Zeitgeber überlebt den Neustart");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
