using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 8, Teil 3: Reis, Maniok, Ananas, Kürbis, Fenchel und Süßholz.</summary>
public static class CropsTests
{
    private static readonly CropDef[] Six = [Farming.Rice, Farming.Cassava, Farming.Pineapple, Farming.Pumpkin, Farming.Fennel, Farming.Licorice];

    [Test]
    public static void EveryStageOfEveryCropIsVisible()
    {
        // Die frisch gesäte Rübe hatte einmal eine leere Kachel: Man sah nicht, dass dort etwas wächst
        foreach (var crop in Farming.Crops)
        for (ushort id = crop.FirstStage; id <= crop.RipeStage; id++)
        {
            int tile = BlockRegistry.Get(id).TileSide, seen = 0;
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if (TextureAtlas.Pixel(tile, x, y).A > 0) seen++;
            Assert.True(seen >= 4, $"{crop.Name}, Stufe {id - crop.FirstStage + 1}: nur {seen} Bildpunkte");
        }
    }

    [Test]
    public static void SixCropsFollowTheWikiTable()
    {
        // Wiki „Farming“ 1.20.7: Nährstoff und Verbrauch, Stufen, Monate, Kälte und Hitze
        Assert.True(Farming.Rice is { Main: Nutrient.Potassium, Consumption: 45, Stages: 10, GrowthMonths: 2.0, ColdDamageBelow: 8, HeatDamageAbove: 46 }, "Reis: K 45, 10 Stufen, 2 Monate, 8 bis 46 °C");
        Assert.True(Farming.Cassava is { Main: Nutrient.Potassium, Consumption: 22.2, Stages: 9, GrowthMonths: 4.4, ColdDamageBelow: 4, HeatDamageAbove: 44 }, "Maniok: K 22,2, 9 Stufen, 4,4 Monate, 4 bis 44 °C");
        Assert.True(Farming.Pineapple is { Main: Nutrient.Nitrogen, Consumption: 14, Stages: 16, GrowthMonths: 5.6, ColdDamageBelow: 6, HeatDamageAbove: 48 }, "Ananas: N 14, 16 Stufen, 5,6 Monate, 6 bis 48 °C");
        Assert.True(Farming.Pumpkin is { Main: Nutrient.Phosphorus, Consumption: 30, Stages: 8, GrowthMonths: 1.7, ColdDamageBelow: -5, HeatDamageAbove: 40 }, "Kürbis: P 30, 8 Stufen, 1,7 Monate");
        Assert.True(Farming.Fennel is { Main: Nutrient.Nitrogen, Consumption: 35, Stages: 9, GrowthMonths: 2.67, ColdDamageBelow: -8, HeatDamageAbove: 35, StuntMul: 0.75 }, "Fenchel: N 35, 9 Stufen, −8 bis 35 °C");
        Assert.True(Farming.Licorice is { Main: Nutrient.Phosphorus, Consumption: 35, Stages: 9, GrowthMonths: 2.67, ColdDamageBelow: -8, HeatDamageAbove: 35 }, "Süßholz: P 35, 9 Stufen");
        Assert.Equal(Farming.Crops.Count, Farming.Crops.Select(c => c.FirstStage).Distinct().Count(), "jede mit eigenen Stufen");
        var all = Farming.Crops.SelectMany(c => Enumerable.Range(c.FirstStage, c.Stages)).ToList();
        Assert.Equal(all.Count, all.Distinct().Count(), "keine Stufe gehört zwei Früchten");
        foreach (var c in Six)
        {
            Assert.Equal(c, Farming.PlantedBy(c.Seed)!, $"{c.Name}: Samen säen");
            for (int st = 0; st < c.Stages; st++)
            {
                ushort id = (ushort)(c.FirstStage + st);
                Assert.Equal(c, Farming.CropOf(id)!, $"{c.Name}: Stufe {st + 1}");
                Assert.True(GameServer.Mowable(id), $"{c.Name}: die Sense mäht");
                int tile = BlockRegistry.Get(id).TileSide;
                bool painted = false;
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    var p = TextureAtlas.Pixel(tile, x, y);
                    Assert.True(p is not (255, 0, 255, 255), $"{c.Name}: Bild der Stufe {st + 1}");
                    painted |= p.A > 0;
                }
                Assert.True(painted, $"{c.Name}: Stufe {st + 1} ist zu sehen");
            }
        }
        // ein Wachstumsschritt: Monate über die Stufen verteilt
        Assert.True(System.Math.Abs(Farming.Pineapple.StageHours(9) - 24 * 5.6 * 9 / 15) < 1e-9, "Ananas: 50 Tage auf 15 Schritte");

        // Ernte wie in den Spieldaten 1.22
        var rng = new Random(13);
        double Avg(ushort block, ushort item) => Enumerable.Range(0, 3000).Average(_ => BlockDrops.Roll(block, null, rng).Where(s => s.Id == item).Sum(s => s.Count));
        foreach (var (crop, lo, hi) in new[] { (Farming.Rice, 6.2, 6.8), (Farming.Cassava, 15.6, 16.4), (Farming.Pineapple, 0.99, 1.01), (Farming.Fennel, 10.6, 11.4), (Farming.Licorice, 10.6, 11.4) })
        {
            double got = Avg(crop.RipeStage, crop.Produce);
            Assert.True(got > lo && got < hi, $"{crop.Name} reif: {got:0.00}");
            Assert.True(Avg(crop.RipeStage, crop.Seed) is > 1.1 and < 1.3, $"{crop.Name}: reif 1,2 Samen");
            Assert.True(Avg(crop.FirstStage, crop.Seed) is > 0.6 and < 0.8 && Avg(crop.FirstStage, crop.Produce) == 0, $"{crop.Name}: jung 0,7 Samen und keine Ernte");
        }
        Assert.True(Avg((ushort)(Farming.Cassava.RipeStage - 1), ItemIds.CassavaRaw) is > 4.7 and < 5.3, "Maniok Stufe 8: 5 ± 0,8");
        Assert.True(Avg((ushort)(Farming.Fennel.RipeStage - 1), ItemIds.Fennel) is > 2.8 and < 3.2, "Fenchel Stufe 8: 3 ± 1");
        Assert.True(Avg((ushort)(Farming.Rice.RipeStage - 1), ItemIds.Rice) == 0, "unreifer Reis gibt keine Körner");
        Assert.True(Avg((ushort)(Farming.Pineapple.FirstStage + 10), ItemIds.PineappleSeeds) is > 0.95 && Avg((ushort)(Farming.Pineapple.FirstStage + 9), ItemIds.PineappleSeeds) < 0.8,
            "Ananas ab Stufe 11 fast sicher eine Krone");
        Assert.True(Avg((ushort)(Farming.Pineapple.RipeStage - 1), ItemIds.Pineapple) == 0, "Ananas erst reif");
        for (int st = 0; st < Farming.Pumpkin.Stages; st++)
            Assert.True(BlockDrops.Roll((ushort)(Farming.Pumpkin.FirstStage + st), null, rng).Count == 0, $"Kürbispflanze Stufe {st + 1} gibt nichts");
        Assert.True(BlockDrops.Roll(Pumpkins.FruitRipe, null, rng) is [{ Id: ItemIds.Pumpkin, Count: 1 }], "reifer Kürbis gibt einen Kürbis");
        Assert.True(BlockDrops.Roll(BlockIds.PumpkinFruit0 + 2, null, rng).Count == 0, "unreifer Kürbis gibt nichts");

        // Essen (Spieldaten 1.22) und Haltbarkeit
        Assert.True(ItemRegistry.Get(ItemIds.Rice).Food is { Satiety: 75, Group: FoodGroup.Grain }, "Reis 75 Getreide");
        Assert.True(ItemRegistry.Get(ItemIds.Cassava).Food is { Satiety: 100, Group: FoodGroup.Vegetable }, "geschälter Maniok 100 Gemüse");
        Assert.True(ItemRegistry.Get(ItemIds.PineappleSlice).Food is { Satiety: 80, Group: FoodGroup.Fruit }, "Ananasscheibe 80 Obst");
        Assert.True(ItemRegistry.Get(ItemIds.PumpkinSlice).Food is { Satiety: 140, Group: FoodGroup.Vegetable }, "Kürbisstück 140 Gemüse");
        Assert.True(ItemRegistry.Get(ItemIds.Fennel).Food is { Satiety: 50, Group: FoodGroup.Vegetable }, "Fenchel 50 Gemüse");
        foreach (var id in new[] { ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Pineapple, ItemIds.Pumpkin, ItemIds.Licorice })
            Assert.True(ItemRegistry.Get(id).Food is null, $"{ItemRegistry.Get(id).Name}: nicht essbar");
        Assert.True(Farming.Perish(ItemIds.Rice) == Farming.Perish(ItemIds.Wheat), "Reis hält wie Getreide");
        Assert.True(Farming.Perish(ItemIds.Pumpkin) == (432, 144, 2) && Farming.Perish(ItemIds.PumpkinSlice) == (216, 72, 0.55), "Kürbis 18 Tage, Stück 9 Tage");
        Assert.True(Farming.Perish(ItemIds.Pineapple) == (156, 48, 2) && Farming.ShelfLifeDays(ItemIds.PineappleSlice) == 2.5, "Ananas 6,5 Tage, Scheibe 2 Tage");
        Assert.True(Farming.ShelfLifeDays(ItemIds.Fennel) == 25 && Farming.ShelfLifeDays(ItemIds.CassavaRaw) == 33, "Fenchel 21 + 4, roher Maniok 28 + 5 Tage");

        // Verarbeiten: Ananas und Kürbis mit dem Messer, Kerne aus dem Kürbis, Maniok im Fass einweichen und schälen
        Assert.True(Recipes.Get(136) is { Output: { Id: ItemIds.PineappleSlice, Count: 12 }, Tool: ToolKind.Knife }, "12 Ananasscheiben");
        Assert.True(Recipes.Get(137) is { Output: { Id: ItemIds.PumpkinSlice, Count: 4 }, Tool: ToolKind.Knife }, "4 Kürbisstücke");
        Assert.True(Recipes.Get(138) is { Output: { Id: ItemIds.PumpkinSeeds, Count: 1 }, Tool: ToolKind.None } r && r.Inputs is [ItemIds.Pumpkin], "Kürbiskerne aus einem Kürbis");
        Assert.True(Recipes.Get(139) is { Output: { Id: ItemIds.Cassava, Count: 1 }, Inputs: [ItemIds.CassavaSoaked], Tool: ToolKind.Knife }, "eingeweichten Maniok schälen");
        Assert.True(Barrels.For(ItemIds.WaterLiquid, ItemIds.CassavaRaw) is { ItemsPerLiter: 1, OutItem: ItemIds.CassavaSoaked, OutPerLiter: 1 }, "Maniok im Fass: 1 l je Stück");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Rice)?.Output == ItemIds.RiceFlour, "Reis zu Reismehl");
        Assert.True(Farming.IsFeedFor(EntityKind.Chicken, ItemIds.Rice), "Hühner fressen Reis");
        Assert.True(Livestock.Eats(EntityKind.Goat, ItemIds.PumpkinSlice) && !Livestock.Eats(EntityKind.Goat, ItemIds.Rice), "Ziegen fressen Kürbis, aber keinen Reis (Vintage Story)");
        Assert.Equal(MealKind.Porridge, Cooking.Evaluate([new ItemStack(ItemIds.Rice, 2), new ItemStack(ItemIds.Rice, 2), new ItemStack(ItemIds.PineappleSlice, 2)]).Meal!.Value,
            "Reis mit Ananas: Brei");
        Assert.Equal(MealKind.VegetableStew, Cooking.Evaluate([new ItemStack(ItemIds.PumpkinSlice, 1), new ItemStack(ItemIds.Fennel, 1), new ItemStack(ItemIds.Cassava, 1)]).Meal!.Value,
            "Kürbis, Fenchel und Maniok: Gemüseeintopf");

        // Kürbisranken und -früchte
        Assert.True(Pumpkins.VineStage(Pumpkins.VineYoung) == 1 && Pumpkins.VineStage(Pumpkins.VineBlooming) == 3 && Pumpkins.VineStage(Pumpkins.VineWithered) == 4, "Rankenstufen");
        Assert.True(Pumpkins.VineHours == 12 && Pumpkins.FruitHours == 12 && Pumpkins.MaxFruitTries == 3, "12 Stunden je Schritt, höchstens 3 Kürbisse je Blüte");
        for (ushort id = BlockIds.PumpkinVine0; id <= Pumpkins.FruitRipe; id++)
        {
            Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), $"{BlockRegistry.Get(id).Name}: nicht in der Liste");
            Assert.True(TextureAtlas.Pixel(BlockRegistry.Get(id).TileSide, 8, 14) is not (255, 0, 255, 255), $"{BlockRegistry.Get(id).Name}: Bild");
        }
        var fruit = Models.Block(Pumpkins.FruitRipe)!;
        Assert.True(fruit.All(b => b.Y1 <= BlockRegistry.Get(Pumpkins.FruitRipe).Box.Y1), "Kürbis nicht höher als sein Kasten");

        // in der Liste, mit Weg dorthin, und mit Bild
        foreach (var id in new[] { ItemIds.Rice, ItemIds.RiceSeeds, ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava, ItemIds.CassavaSeeds, ItemIds.Pineapple,
                     ItemIds.PineappleSlice, ItemIds.PineappleSeeds, ItemIds.Pumpkin, ItemIds.PumpkinSlice, ItemIds.PumpkinSeeds, ItemIds.Fennel, ItemIds.FennelSeeds,
                     ItemIds.Licorice, ItemIds.LicoriceSeeds })
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && ItemCatalog.Source(id).Length > 0, $"{ItemRegistry.Get(id).Name}: in der Liste mit Fundort");
            int tile = ItemRegistry.Get(id).Tile;
            Assert.True(Enumerable.Range(0, 256).Any(i => TextureAtlas.Pixel(tile, i % 16, i / 16).A > 0)
                        && Enumerable.Range(0, 256).All(i => TextureAtlas.Pixel(tile, i % 16, i / 16) is not (255, 0, 255, 255)), $"{ItemRegistry.Get(id).Name}: Bild");
        }
    }

    [Test]
    public static void WildCropsByTemperatureRainAndForest()
    {
        // Spieldaten 1.22 (blockpatches/crop.json): Reis, Maniok und Ananas heiß, Fenchel kühl, Süßholz warm; Kürbisse selten gemäßigt
        Dictionary<string, int> Sample(TerrainGenerator gen)
        {
            var found = new Dictionary<string, int>();
            for (int z = 0; z < 2400; z += 2)
            for (int x = 0; x < 2400; x += 2)
            {
                ushort id = gen.WildCropAt(x, z, gen.SurfaceHeight(x, z));
                string? name = Farming.CropOf(id)?.Name ?? (Pumpkins.IsFruit(id) ? "Kürbis am Boden" : null);
                if (name is not null) found[name] = found.GetValueOrDefault(name) + 1;
            }
            return found;
        }
        var hot = Sample(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 30 });
        var cool = Sample(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10 });
        var warm = Sample(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 20 });
        string Show(Dictionary<string, int> d) => string.Join(", ", d.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.True(new[] { "Reis", "Maniok", "Ananas", "Süßholz" }.All(hot.ContainsKey) && !hot.ContainsKey("Fenchel"), $"heiß: Reis, Maniok, Ananas, Süßholz ({Show(hot)})");
        Assert.True(cool.ContainsKey("Fenchel") && !cool.ContainsKey("Reis") && !cool.ContainsKey("Süßholz") && cool.ContainsKey("Kürbis am Boden"),
            $"kühl: Fenchel und Kürbisse ({Show(cool)})");
        Assert.True(warm.ContainsKey("Süßholz") && !warm.ContainsKey("Ananas") && !warm.ContainsKey("Maniok"), $"warm: Süßholz, keine Ananas ({Show(warm)})");
        Console.WriteLine($"    Wildwuchs 2400 × 2400 (jede zweite Säule): heiß {Show(hot)}; warm {Show(warm)}; kühl {Show(cool)}");
    }

    [Test]
    public static void PumpkinVinesBloomBearFruitAndWither()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var plants = new List<BlockPos>();
            int vinesBefore;
            using (var server = Server(dir))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

                // Ebene aus Stein, darauf sechs Kürbispflanzen in Stufe 3 auf gedüngtem Acker, Wasser jeweils dahinter
                var blocks = new List<(BlockPos, ushort)>();
                for (int dz = -8; dz <= 8; dz++)
                for (int dx = -20; dx <= 20; dx++)
                {
                    blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                    for (int dy = 0; dy <= 2; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
                }
                for (int i = 0; i < 6; i++)
                {
                    var plant = feet.Offset(-17 + i * 7, 0, 4);
                    plants.Add(plant);
                    blocks.Add((plant.Offset(0, -1, 0), Soil.Farmland(2)));
                    blocks.Add((plant.Offset(0, -1, 1), BlockIds.Water));
                    blocks.Add((plant, (ushort)(Farming.Pumpkin.FirstStage + 2)));
                }
                // SetBlocks lässt Blöcke in Chunks aus, die der Server noch nicht geladen hat: erst warten, bis alle da sind
                var chunks = blocks.Select(b => b.Item1.Chunk).Distinct().ToList();
                Assert.Eventually(() => chunks.All(a.World.HasChunk), Pump, "alle Chunks des Felds");
                server.SetBlocks([.. blocks]);
                Assert.Eventually(() => plants.All(p => a.World.GetBlock(p) == Farming.Pumpkin.FirstStage + 2), Pump, "gepflanzt");
                foreach (var p in plants)
                {
                    server.SetSoilNutrients(p.Offset(0, -1, 0), new SoilNutrients(100, 100, 100));
                    server.AdvanceFarmlandForTest(p.Offset(0, -1, 0), 40 * 24, temperature: 20);
                }

                // Ab Stufe 3 treibt jede Pflanze Ranken auf freie Seiten (nicht übers Wasser) und bleibt vor der letzten Stufe stehen
                int VinesAround(BlockPos p) => Enumerable.Range(0, 4).Count(d => Pumpkins.IsVine(a.World.GetBlock(p.Offset(Pumpkins.Sides[d].X, 0, Pumpkins.Sides[d].Z))));
                Assert.Eventually(() => plants.All(p => VinesAround(p) == 3), Pump, "drei Ranken je Pflanze");
                Assert.True(plants.All(p => a.World.GetBlock(p) == Farming.Pumpkin.RipeStage - 1), "solange Ranken grünen, wird die Pflanze nicht fertig");
                Assert.True(plants.All(p => a.World.GetBlock(p.Offset(0, 0, 1)) == BlockIds.Air), "keine Ranke über dem Wasser");
                vinesBefore = server.PumpkinVineCountForTest();
                Assert.Equal(18, vinesBefore, "18 Ranken");
                server.Save();
            }

            using (var server = Server(dir))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => plants.All(p => a.World.HasChunk(p.Chunk)), Pump, "Chunks");
                Assert.Equal(vinesBefore, server.PumpkinVineCountForTest(), "Ranken nach dem Neustart");

                // Zwei Tage: die Ranken wachsen aus, einige blühen
                server.AdvancePumpkinsForTest(24);
                Assert.Eventually(() => plants.All(p => Enumerable.Range(0, 4).Any(d =>
                    a.World.GetBlock(p.Offset(Pumpkins.Sides[d].X, 0, Pumpkins.Sides[d].Z)) is BlockIds.PumpkinVine0 + 2 or Pumpkins.VineBlooming or Pumpkins.VineWithered)),
                    Pump, "Ranken ausgewachsen");
                // Zehn Tage: Kürbisse wachsen an den Blüten und reifen, alle Ranken verwelken. Wie lange das genau dauert, hängt vom
                // Zufall ab (lange Rankenketten, späte Blüten): solange nachlegen, bis der Server nichts mehr wachsen lässt (höchstens 50 Tage)
                server.AdvancePumpkinsForTest(240);
                int extra = 0;
                for (; extra < 4 && !server.PumpkinsSettledForTest(); extra++) server.AdvancePumpkinsForTest(240);
                Assert.True(server.PumpkinsSettledForTest(), "nach spätestens 50 Tagen grünt keine Ranke mehr und alle Kürbisse sind reif");
                List<BlockPos> Around(Func<ushort, bool> what)
                {
                    var found = new List<BlockPos>();
                    foreach (var p in plants)
                        for (int dz = -6; dz <= 6; dz++)
                        for (int dx = -3; dx <= 3; dx++)
                            if (what(a.World.GetBlock(p.Offset(dx, 0, dz)))) found.Add(p.Offset(dx, 0, dz));
                    return found;
                }
                // beim Client erst prüfen, wenn alle Änderungen angekommen sind (Ranken und Kürbisse kommen nicht im selben Moment an)
                Assert.Eventually(() => Around(Pumpkins.IsVine).Count > 0 && Around(Pumpkins.IsVine).All(v => a.World.GetBlock(v) == Pumpkins.VineWithered)
                    && Around(id => id == Pumpkins.FruitRipe).Count == Around(Pumpkins.IsFruit).Count, Pump, "alle Ranken verwelkt, alle Kürbisse reif");
                var ripe = Around(id => id == Pumpkins.FruitRipe);
                Assert.True(ripe.Count >= 1 && Around(Pumpkins.IsFruit).Count == ripe.Count, $"reife Kürbisse an den Ranken ({ripe.Count})");
                Console.WriteLine($"    sechs Kürbispflanzen: {Around(Pumpkins.IsVine).Count} Ranken, {ripe.Count} Kürbisse, {extra} × 10 Tage nachgelegt");

                // Jetzt erst wird die Mutterpflanze fertig
                foreach (var p in plants) server.AdvanceFarmlandForTest(p.Offset(0, -1, 0), 20 * 24, temperature: 20);
                Assert.Eventually(() => plants.All(p => a.World.GetBlock(p) == Farming.Pumpkin.RipeStage), Pump, "ausgewachsen, wenn die Ranken verwelkt sind");

                // Ernten: ein reifer Kürbis gibt einen Kürbis
                var pumpkin = ripe[0];
                a.SendMove(new Vec3d(pumpkin.X + 0.5, pumpkin.Y, pumpkin.Z - 1.5), 0, 0);
                Pump();
                a.RequestBreak(pumpkin);
                Assert.Eventually(() => a.World.GetBlock(pumpkin) == BlockIds.Air, Pump, "Kürbis abgebaut");
                a.SendMove(new Vec3d(pumpkin.X + 0.5, pumpkin.Y, pumpkin.Z + 0.5), 0, 0);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Pumpkin) == 1, Pump, "Kürbis aufgesammelt");

                // Ohne Mutterpflanze sterben die Ranken ab
                var first = plants[0];
                server.SetBlocks((first, BlockIds.Air));
                Assert.Eventually(() => a.World.GetBlock(first) == BlockIds.Air, Pump, "Pflanze weg");
                server.AdvancePumpkinsForTest(48);
                Assert.Eventually(() => Enumerable.Range(0, 4).All(d => !Pumpkins.IsVine(a.World.GetBlock(first.Offset(Pumpkins.Sides[d].X, 0, Pumpkins.Sides[d].Z)))),
                    Pump, "Ranken ohne Mutter sterben ab");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    private static GameServer Server(string dir) => new(new ServerOptions
    {
        WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
        Admins = ["Anna"], SpawnCreatures = false,
    });
}
