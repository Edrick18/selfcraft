using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class FarmingTests
{
    [Test]
    public static void CropLookupByBlockMatchesTheList()
    {
        for (int id = 0; id <= ushort.MaxValue; id++)
        {
            var want = Farming.Crops.FirstOrDefault(c => c.IsStage((ushort)id));
            var have = Farming.CropOf((ushort)id);
            if (have != want) throw new Exception($"Block {id}: erwartet {want?.Name ?? "nichts"}, erhalten {have?.Name ?? "nichts"}");
        }
    }

    [Test]
    public static void CropsAndSpoilingLikeVintageStory()
    {
        // Feldfrüchte (Vintage Story 1.22): Dauer, Nährstoff, Verbrauch, Kälte und Hitze
        Assert.True(Math.Abs(Farming.Wheat.StageHours(9) - 24 * 1.78 * 9 / 3) < 1e-9, "Dinkel: 1,78 Monate auf 3 Stufenwechsel");
        Assert.True(Farming.Wheat.Main == Nutrient.Nitrogen && Farming.Wheat.Consumption == 35, "Dinkel zehrt 35 Stickstoff");
        Assert.True(Farming.Flax.Main == Nutrient.Potassium && Math.Abs(Farming.Flax.Consumption - 44.4) < 1e-9, "Flachs zehrt 44,4 Kalium");
        Assert.True(Farming.Carrot.ColdDamageBelow == -10 && Farming.Carrot.HeatDamageAbove == 32 && Farming.Wheat.ColdDamageBelow == -5,
            "Möhren vertragen Kälte bis −10 °C, Hitze bis 32 °C; Dinkel bis −5 °C");
        Assert.Equal(Farming.Carrot, Farming.PlantedBy(ItemIds.CarrotSeeds)!, "Möhrensamen säen Möhren");
        Assert.True(Farming.PlantedBy(ItemIds.Carrot) is null, "Möhren selbst sät man nicht mehr");
        Assert.True(Farming.TemperatureChance(10) == 1 && Math.Abs(Farming.TemperatureChance(5) - 0.5) < 1e-9 && Farming.TemperatureChance(0) == 0,
            "Wachstum ab 10 °C sicher, bei 5 °C halb, bei 0 °C nie");
        Assert.True(Math.Abs(Farming.MoistureFactor(1) - 1.09) < 0.01 && Math.Abs(Farming.MoistureFactor(0.5) - 0.82) < 0.01, "Feuchte-Faktor wie in Vintage Story");
        Assert.True(Farming.NutrientFactor(80) == 1.1 && Farming.NutrientFactor(60) == 1 && Farming.NutrientFactor(25) == 0.6 && Farming.NutrientFactor(3) == 0.1,
            "Nährstoff-Faktor in Stufen");
        Assert.True(Farming.MoistureFromWater(1) == 0.75 && Farming.MoistureFromWater(3) == 0.25 && Farming.MoistureFromWater(0) == 0, "Wasser hält 1 − Abstand / 4");
        Assert.True(string.Join(",", Enumerable.Range(0, Soil.Tiers).Select(Soil.Percent)) == "5,25,50,65,80", "Böden 5, 25, 50, 65, 80 %");

        // Ernte: reif viel, wild ein Viertel außer den Samen; Möhren haben Samen
        var rng = new Random(3);
        double Avg(ushort block, ushort item, double yield) => Enumerable.Range(0, 3000)
            .Average(_ => BlockDrops.Roll(block, null, rng, cropYield: yield).Where(s => s.Id == item).Sum(s => s.Count));
        double grain = Avg(Farming.Wheat.RipeStage, ItemIds.Wheat, 1), wild = Avg(Farming.Wheat.RipeStage, ItemIds.Wheat, Farming.WildYield);
        double seeds = Avg(Farming.Wheat.RipeStage, ItemIds.WheatSeeds, Farming.WildYield);
        Assert.True(grain is > 5.8 and < 6.2 && wild is > 1.35 and < 1.65 && seeds is > 1.1 and < 1.3,
            $"Dinkel reif {grain:0.00} Körner, wild {wild:0.00}, Samen auch wild {seeds:0.00}");
        double carrots = Avg(Farming.Carrot.RipeStage, ItemIds.Carrot, 1);
        Assert.True(carrots is > 10.5 and < 11.5 && Avg(Farming.Carrot.RipeStage, ItemIds.CarrotSeeds, 1) > 1.1, $"Möhren reif {carrots:0.0} und Samen");
        Assert.True(BlockDrops.Roll(BlockIds.Wheat0, null, rng).All(s => s.Id == ItemIds.WheatSeeds), "unreifer Dinkel gibt nur Samen");
        Assert.True(BlockDrops.Roll(BlockIds.DeadCrop, null, rng).Count == 0 && BlockDrops.Roll(Soil.Farmland(2), null, rng).Count == 0,
            "abgestorbene Pflanze und Acker geben nichts");

        // Haltbarkeit (frisch + Verderben) und Verderben nach Temperatur in Behältern
        Assert.True(Farming.ShelfLifeDays(ItemIds.RawMeat) == 2.5 && Farming.ShelfLifeDays(ItemIds.Carrot) == 25 && Farming.ShelfLifeDays(ItemIds.Tallow) == 5,
            "rohes Fleisch 36 + 24 Stunden, Möhren 504 + 96, Fett 72 + 48");
        Assert.True(Farming.RotCount(ItemIds.Berries, 8) == 2 && Farming.RotCount(ItemIds.RawMeat, 3) == 3, "aus 8 Beeren werden 2 Verdorbene, aus Fleisch gleich viele");
        Assert.True(Farming.PerishRate(-20) == 0 && Farming.PerishRate(0) == 0 && Math.Abs(Farming.PerishRate(5) - 0.5) < 1e-9 && Farming.PerishRate(10) == 1
            && Farming.PerishRate(45) == 1, "Verderben nach Temperatur: gefroren gar nicht, bis 10 °C langsamer, darüber voll");
        Assert.True(Farming.VesselFactor(ItemIds.Carrot) == 0.75 && Farming.VesselFactor(ItemIds.Wheat) == 0.5 && Farming.VesselFactor(ItemIds.RawMeat) == 1,
            "Vorratsgefäß: Gemüse 0,75, Getreide 0,5, Fleisch wie sonst");

        // Essen verschiedenen Alters stapelt sich und mittelt die Frische; Werkzeuge mit verschiedener Abnutzung nicht.
        var inv = new Inventory();
        inv.Add(new ItemStack(ItemIds.Berries, 2, 1000));
        inv.Add(new ItemStack(ItemIds.Berries, 2, 3000));
        Assert.True(inv[0].Count == 4 && inv[0].Data == 2000, $"Beeren gestapelt, Frische gemittelt ({inv[0]})");
        inv.Add(new ItemStack(ItemIds.FlintAxe, 1, 5));
        inv.Add(new ItemStack(ItemIds.FlintAxe, 1, 9));
        Assert.Equal(2, inv.Snapshot().Count(s => s.Id == ItemIds.FlintAxe), "Beile bleiben getrennt");
        Assert.True(ItemRegistry.Describe(new ItemStack(ItemIds.Berries, 1, 3000), 0).Contains("noch 2 Tage frisch"), "Frische im Namen");

        // Leben: jede volle Nährstoffgruppe +2,5
        var v = new Vitals(new WorldSettings());
        for (int i = 0; i < v.Nutrients.Length; i++) v.Nutrients[i] = Vitals.MaxNutrient;
        Assert.True(Math.Abs(v.MaxHealth - 27.5) < 1e-6, $"15 + 5 × 2,5 Leben ({v.MaxHealth})");
    }

    [Test]
    public static void TillSowGrowHarvest()
    {
        string dir = TempDir();
        try
        {
            using var server = Start(dir, new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 2025, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            a.SendChat("/zeit 12");
            a.SendChat("/gib flint_hoe");
            a.SendChat("/gib wheat_seeds 2");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.WheatSeeds) == 2 && a.Inventory.CountOf(ItemIds.FlintHoe) == 1, Pump, "Hacke und Samen");

            // Ein Grasblock in Reichweite mit Luft darüber, kein Wasser in der Nähe
            BlockPos? soil = null;
            for (int dz = -3; dz <= 3 && soil is null; dz++)
            for (int dx = -3; dx <= 3 && soil is null; dx++)
            for (int dy = -3; dy <= 1 && soil is null; dy++)
            {
                if (System.Math.Abs(dx) + System.Math.Abs(dz) < 2) continue;
                var p = feet.Offset(dx, dy, dz);
                ushort above = a.World.GetBlock(p.Offset(0, 1, 0));
                ushort here = a.World.GetBlock(p);
                if ((Soil.IsGrass(here) && Soil.Tier(here) > 0 || Meadow.IsFloor(here)) && (above == BlockIds.Air || above == BlockIds.TallGrass) && !Farming.IsHydrated(a.World, p)) soil = p;
            }
            Assert.True(soil is not null, "Grasboden gefunden");
            var field = soil!.Value;
            var plant = field.Offset(0, 1, 0);
            if (Meadow.IsFloor(a.World.GetBlock(field))) // Waldboden hackt man nicht (wie in Vintage Story), man gräbt ihn ab: hier steht dann Gras
            {
                server.SetBlocks((field, Soil.Grass(1)));
                Assert.Eventually(() => Soil.IsGrass(a.World.GetBlock(field)), Pump, "Gras statt Waldboden");
            }

            a.SelectSlot(SlotOf(ItemIds.FlintHoe));
            Pump();
            a.UseBlock(field);
            int tier = Soil.Tier(a.World.GetBlock(field));
            Assert.Eventually(() => a.World.GetBlock(field) == Soil.Farmland(tier), Pump, "gehackt, Fruchtbarkeit bleibt");
            double natural = Nutrients.Natural(Soil.Farmland(tier));
            Assert.True(server.SoilNutrientsAt(field) is { } fresh && fresh.N == natural && fresh.P == natural && fresh.K == natural,
                $"frischer Acker hat überall sein natürliches Niveau ({natural})");
            server.SetSoilNutrients(field, new SoilNutrients(100, 100, 100)); // gedüngt: schnell und sicher bis zur Ernte
            a.SelectSlot(SlotOf(ItemIds.WheatSeeds));
            Pump();
            a.UseBlock(field);
            Assert.Eventually(() => Farming.Wheat.IsStage(a.World.GetBlock(plant)), Pump, "gesät");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.WheatSeeds) == 1, Pump, "ein Samen verbraucht");

            // Ohne Wasser in der Nähe trocknet der Acker aus: in zwei Wochen wächst nichts.
            server.AdvanceFarmlandForTest(field, 14 * 24, temperature: 20);
            Assert.Eventually(() => a.World.GetBlock(plant) == BlockIds.Wheat0, Pump, "trockener Acker: Dinkel wächst nicht");
            Assert.True(server.SoilDetailsAt(field) is { Moisture: < 0.1 }, "Feuchte unter 10 %");

            // Wasser drei Blöcke weit (gleich hoch) hält 25 % Feuchte: genug zum Wachsen, aber langsamer.
            var water = field.Offset(3, 0, 0);
            // ringsum Erde: auf unebenem Boden liefe es sonst näher heran
            server.SetBlocks((water, BlockIds.Water), (water.Offset(0, 1, 0), BlockIds.Air), (water.Offset(0, -1, 0), BlockIds.Dirt),
                (water.Offset(-1, 0, 0), BlockIds.Dirt), (water.Offset(1, 0, 0), BlockIds.Dirt),
                (water.Offset(0, 0, -1), BlockIds.Dirt), (water.Offset(0, 0, 1), BlockIds.Dirt));
            Assert.Eventually(() => Farming.WaterDistance(a.World, field) == 3, Pump, "Wasser drei Blöcke weit");
            server.SetSoilNutrients(field, new SoilNutrients(100, 100, 100));
            server.AdvanceFarmlandForTest(field, 24, temperature: 20);
            Assert.True(server.SoilDetailsAt(field) is { Moisture: > 0.24 and < 0.26 }, $"Feuchte 25 % ({server.SoilDetailsAt(field)}, Wasser {Farming.WaterDistance(a.World, field)} weit)");
            // Bei bestem Wetter braucht Dinkel 1,78 Monate (16 Tage); mit 25 % Feuchte dauert es länger.
            server.AdvanceFarmlandForTest(field, 16 * 24, temperature: 20);
            Assert.True(a.World.GetBlock(plant) != Farming.Wheat.RipeStage, "mit 25 % Feuchte nach 16 Tagen noch nicht reif");
            server.SetBlocks((field.Offset(1, 0, 0), BlockIds.Water), (field.Offset(1, 1, 0), BlockIds.Air));
            server.AdvanceFarmlandForTest(field, 40 * 24, temperature: 20);
            Assert.Eventually(() => a.World.GetBlock(plant) == Farming.Wheat.RipeStage, Pump, "Dinkel reif");
            var after = server.SoilNutrientsAt(field)!.Value;
            Assert.True(after.P - after.N is > 20 and < 36 && Math.Abs(after.P - after.K) < 1e-6,
                $"Dinkel zehrt nur vom Stickstoff (35 über das ganze Wachsen, er erholt sich dabei zu einem Drittel) ({Nutrients.ShortText(after)})");
            Assert.True(after.P < 100, $"über dem Niveau sinkt Phosphor langsam ({Nutrients.ShortText(after)})");

            a.RequestBreak(plant);
            Assert.Eventually(() => a.World.GetBlock(plant) == BlockIds.Air, Pump, "geerntet");
            a.SendMove(new Vec3d(plant.X + 0.5, plant.Y, plant.Z + 0.5), 0, 0);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Wheat) >= 4, Pump, "Dinkelkörner aufgesammelt");
            Assert.Equal(Soil.Farmland(tier), a.World.GetBlock(field), "Acker bleibt");

            // Mittel wirken langsam: erst in den Vorrat, dann 0,25 je Schritt in den Boden; Pottasche hebt einmal das natürliche Kalium
            server.SetSoilNutrients(field, new SoilNutrients(10, 10, 10));
            a.SendChat("/gib bone_meal");
            a.SendChat("/gib potash");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BoneMeal) == 1 && a.Inventory.CountOf(ItemIds.Potash) == 1, Pump, "Mittel bekommen");
            a.SelectSlot(SlotOf(ItemIds.BoneMeal));
            Pump();
            a.UseBlock(field);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BoneMeal) == 0, Pump, "Knochenmehl verbraucht");
            a.SelectSlot(SlotOf(ItemIds.Potash));
            Pump();
            a.UseBlock(field);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Potash) == 0, Pump, "Pottasche verbraucht");
            var pending = server.SoilDetailsAt(field)!.Value.Pending;
            Assert.True(pending == new SoilNutrients(3, 30, 60), $"Vorrat: Knochenmehl N 3 P 30, Pottasche K 60 ({Nutrients.ShortText(pending)})");
            Assert.True(server.SoilNutrientsAt(field) is { P: < 11 }, "noch nicht im Boden");
            server.AdvanceFarmlandForTest(field, Farming.StepHours * 8, temperature: 20);
            var fed = server.SoilNutrientsAt(field)!.Value;
            Assert.True(fed.P is > 13.9 and < 14.1 && fed.N is > 13.9 and < 14.1 && fed.K is > 13.9 and < 14.1,
                $"nach 8 Schritten je +2 aus dem Vorrat und +2 Erholung ({Nutrients.ShortText(fed)})");

            // Das Spiel fragt nach und bekommt die Werte für die Balken samt Feuchte
            a.WatchSoil(field, 1);
            Assert.Eventually(() => a.Soil is { } info && info.Pos == field && info.Natural == (byte)natural && info.Moisture >= 74, Pump, "Werte im Spiel angekommen");
        }
        finally { TryDelete(dir); }
    }

    [Test]
    public static void ColdKillsCropsAndWildOnesGrow()
    {
        string dir = TempDir();
        try
        {
            using var server = Start(dir, new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, RandomTicksPerChunk = 3000,
            });
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var field = feet.Offset(3, -1, 2);
            server.SetBlocks((field, Soil.Farmland(2)), (field.Offset(0, 1, 0), BlockIds.Carrot0), (field.Offset(1, 0, 0), BlockIds.Water),
                (field.Offset(1, 1, 0), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(field.Offset(0, 1, 0)) == BlockIds.Carrot0, Pump, "Möhre gesetzt");

            // −8 °C: Dinkel nähme Schaden, Möhren nicht (erst unter −10 °C)
            server.AdvanceFarmlandForTest(field, 60, temperature: -8);
            Assert.True(a.World.GetBlock(field.Offset(0, 1, 0)) == BlockIds.Carrot0 && server.SoilDetailsAt(field) is { Damage: 0 }, "Möhren halten −8 °C aus");
            // −12 °C: nach mehr als 48 Stunden Schaden stirbt die Pflanze ab
            server.AdvanceFarmlandForTest(field, 42, temperature: -12);
            Assert.True(a.World.GetBlock(field.Offset(0, 1, 0)) == BlockIds.Carrot0 && server.SoilDetailsAt(field) is { Damage: > 40 }, "nach 42 Stunden noch am Leben");
            server.AdvanceFarmlandForTest(field, 10, temperature: -12);
            Assert.Eventually(() => a.World.GetBlock(field.Offset(0, 1, 0)) == BlockIds.DeadCrop, Pump, "nach über 48 Stunden abgestorben");

            // Wilde Pflanzen wachsen mit 5 % je Zufallstakt (ohne Acker). Ein einzelner Halm ist Glückssache (nach 30 s steht etwa
            // jeder zwanzigste noch auf Stufe 0), darum 100 Halme auf Gras: irgendeiner wächst fast sofort.
            var wild = Enumerable.Range(0, 100).Select(i => feet.Offset(-3 - i % 10, -1, 2 + i / 10)).ToArray();
            server.SetBlocks(wild.SelectMany(p => new[] { (p, Soil.Grass(2)), (p.Offset(0, 1, 0), BlockIds.Flax0) }).ToArray());
            a.SendChat("/zeit 12");
            ushort PlantAt(BlockPos ground) => a.World.GetBlock(ground.Offset(0, 1, 0));
            bool IsFlax(BlockPos ground) => Farming.CropOf(PlantAt(ground)) == Farming.Flax;
            // Erst müssen die Halme im Spiel angekommen sein: Die noch leere Stelle darf nicht als „gewachsen“ zählen
            Assert.Eventually(() => wild.All(IsFlax), Pump, "wilder Flachs gesetzt");
            Assert.Eventually(() => wild.Any(p => IsFlax(p) && PlantAt(p) != BlockIds.Flax0), Pump, "wilder Flachs wächst", timeoutMs: 30000);
        }
        finally { TryDelete(dir); }
    }

    [Test]
    public static void NutrientRules()
    {
        var fresh = Nutrients.Fresh(Soil.Farmland(2));
        Assert.True(fresh == new SoilNutrients(50, 50, 50), "50-%-Acker startet bei 50/50/50");
        Assert.True(Nutrients.Fresh(Soil.Farmland(0)) == new SoilNutrients(5, 5, 5) && Nutrients.Fresh(Soil.Farmland(4)) == new SoilNutrients(80, 80, 80),
            "sehr armer Boden 5, reicher 80");

        var used = Nutrients.Consume(fresh, Nutrient.Nitrogen, 35.0 / 3) with { K = 20 };
        Assert.True(Math.Abs(used.N - (50 - 35.0 / 3)) < 1e-9, "eine Stufe Dinkel zehrt 35 / 3");
        var nat = new SoilNutrients(50, 50, 50);
        var growing = Nutrients.RecoverStep(used, nat, Nutrient.Nitrogen, ripe: false);
        Assert.True(Math.Abs(growing.N - used.N - 0.25 / 3) < 1e-9 && growing.K == 20.25 && growing.P == 50,
            $"mit Pflanze: Hauptnährstoff ein Drittel so schnell, die anderen 0,25 je Schritt ({Nutrients.ShortText(growing)})");
        Assert.True(Nutrients.RecoverStep(used, nat, Nutrient.Nitrogen, ripe: true) == used, "unter reifer Pflanze erholt sich nichts");

        var pending = Nutrients.Apply(new SoilNutrients(0, 0, 0), ItemIds.BoneMeal)!.Value;
        Assert.True(pending == new SoilNutrients(3, 30, 0), "Knochenmehl N 3 P 30");
        Assert.True(Nutrients.Apply(new SoilNutrients(0, 0, 0), ItemIds.Saltpeter) == new SoilNutrients(13, 0, 44), "Salpeter N 13 K 44");
        Assert.True(Nutrients.Apply(new SoilNutrients(0, 0, 0), ItemIds.Fertilizer) == new SoilNutrients(40, 8, 8), "Dünger wie Kompost N 40 P 8 K 8");
        Assert.True(Nutrients.Apply(new SoilNutrients(150, 150, 150), ItemIds.BoneMeal) is null, "voller Vorrat nimmt nichts mehr");
        var (soil, rest) = Nutrients.ReleaseStep(new SoilNutrients(10, 60, 55), pending, nat);
        Assert.True(Math.Abs(soil.N - 10.25) < 1e-9 && Math.Abs(soil.P - 60.25) < 1e-9 && Math.Abs(soil.K - 54.95) < 1e-9 && rest == new SoilNutrients(2.75, 29.75, 0),
            $"je Schritt 0,25 aus dem Vorrat; ohne Vorrat sinkt Kalium über dem Niveau um 0,05 ({Nutrients.ShortText(soil)})");
        Assert.True(ItemRegistry.Describe(new ItemStack(ItemIds.BoneMeal, 1)).Contains("Phosphor +30"), "am Mittel steht, was es auffüllt");

        // Herkunft: Knochen zu Knochenmehl, Dünger aus allen vier, Holzasche auf der Feuerstelle zu Pottasche
        Span<ItemStack> grid = new ItemStack[Recipes.GridSize];
        grid[4] = new ItemStack(ItemIds.Bone, 1);
        Assert.True(Recipes.Match(grid) is null && new[] { ItemIds.Bone, ItemIds.FishBones }.All(b => new[] { ContainerKind.Mill, ContainerKind.StampMill }.All(m => Mechanics.RecipeFor(m, b)?.Output == ItemIds.BoneMeal)), "Knochen und Gräten mahlt nur die Mühle oder das Pochwerk");
        grid[0] = new ItemStack(ItemIds.Manure, 1);
        grid[4] = new ItemStack(ItemIds.BoneMeal, 1);
        grid[5] = new ItemStack(ItemIds.WoodAsh, 1);
        grid[8] = new ItemStack(ItemIds.Rot, 1);
        Assert.Equal(ItemIds.Fertilizer, Recipes.Match(grid)!.Output.Id, "Dünger aus Mist, Knochenmehl, Asche und Verdorbenem");
        Assert.True(FireRules.Cooked(ItemIds.WoodAsh) == 0 && Cooking.Evaluate([new ItemStack(Selfcraft.Core.Content.OreIds.Sylvite, 3), Barrels.Bucket(ItemIds.WaterLiquid, 6)]) is { Meal: null, Servings: 6, Product: { Id: ItemIds.Potash, Count: 6 } },
            "Pottasche aus Sylvin und Wasser im Topf");
        Assert.True(!Cooking.Evaluate([new ItemStack(ItemIds.WoodAsh, 6), Barrels.Bucket(ItemIds.WaterLiquid, 3)]).Cooks, "Holzasche gibt keine Pottasche");
        foreach (var (pot, why) in new[]
                 {
                     (new[] { new ItemStack(Selfcraft.Core.Content.OreIds.Sylvite, 3), Barrels.Bucket(ItemIds.WaterLiquid, 5) }, "6 l Wasser"), ([new ItemStack(Selfcraft.Core.Content.OreIds.Sylvite, 3)], "Eimer Wasser"),
                     ([new ItemStack(Selfcraft.Core.Content.OreIds.Sylvite, 4), Barrels.Bucket(ItemIds.WaterLiquid, 10)], "3 Sylvin"), ([new ItemStack(Selfcraft.Core.Content.OreIds.Sylvite, 3), Barrels.Bucket(ItemIds.WaterLiquid, 10), new ItemStack(ItemIds.Carrot, 1)], "nur"),
                 })
            Assert.True(Cooking.Evaluate(pot) is { Servings: 0 } r && r.Problem.Contains(why), $"{why}: {Cooking.Evaluate(pot).Problem}");


        // Legenest und Futtertrog aus Brettern
        Span<ItemStack> g2 = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < 6; i++) g2[i] = new ItemStack(ItemIds.Board0, 1);
        g2[1] = new ItemStack(ItemIds.DryGrass, 1);
        Assert.Equal(BlockIds.Henbox, Recipes.Match(g2)!.Output.Id, "Legenest: Bretter mit Trockengras");
        Span<ItemStack> g3 = new ItemStack[Recipes.GridSize];
        g3[3] = g3[5] = g3[7] = new ItemStack(ItemIds.Board0, 1);
        Assert.Equal(BlockIds.Trough, Recipes.Match(g3)!.Output.Id, "Futtertrog aus drei Brettern, auch eine Reihe tiefer");
    }

    [Test]
    public static void SoilNutrientsAndRemainsSurviveRestart()
    {
        string dir = TempDir();
        ServerOptions Options(double decay) => new()
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false, DecaySpeed = decay,
        };
        BlockPos field = default;
        try
        {
            using (var server = Start(dir, Options(1)))
            using (var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)))
            {
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                field = feet.Offset(3, -1, 0);
                server.SetBlocks((field, Soil.Farmland(2)), (field.Offset(0, 1, 0), BlockIds.Air));
                server.SetSoilNutrients(field, new SoilNutrients(5, 60, 30));
                server.SpawnRemainsForTest(EntityKind.Carcass, EntityKind.Deer, a.StartPosition + new Vec3d(-3, 1, 0));
                Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Carcass && e.ItemId == (ushort)EntityKind.Deer), Pump, "Rehkadaver im Spiel");
                server.Save();
            }

            // Neu gestartet, Verwesung stark beschleunigt: ein Spieltag dauert für den Kadaver nur einige Sekunden.
            using (var server = Start(dir, Options(1500)))
            using (var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)))
            {
                void Pump() => a.Poll(_ => { });
                Assert.Equal(1, server.RemainsCount(EntityKind.Carcass), "Kadaver nach dem Neustart noch da");
                Assert.Eventually(() => a.World.HasChunk(field.Chunk), Pump, "Chunk");
                var soil = server.SoilNutrientsAt(field);
                Assert.True(soil is { } s && s.N is >= 5 and < 6 && s.P is >= 59 and < 61 && s.K is >= 30 and < 31,
                    $"Nährstoffe nach dem Neustart ({(soil is { } v ? Nutrients.ShortText(v) : "keine")})");

                Assert.Eventually(() => server.RemainsCount(EntityKind.Carcass) == 0 && server.RemainsCount(EntityKind.Bones) == 1, Pump,
                    "Kadaver verwest zu Knochen", timeoutMs: 20000);
                Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Bones && e.ItemId == (ushort)EntityKind.Deer), Pump, "Knochen im Spiel");
                Assert.Eventually(() => server.RemainsCount(EntityKind.Bones) == 0, Pump, "Knochen zerfallen nach einigen Tagen", timeoutMs: 60000);
            }
        }
        finally { TryDelete(dir); }
    }

    [Test]
    public static void ChickensTroughNestRoosterAndChicks()
    {
        string dir = TempDir();
        ServerOptions Options() => new()
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false,
        };
        try
        {
            BlockPos nest, trough;
            using (var server = Start(dir, Options()))
            using (var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)))
            {
                var heard = new List<ClientEvent.SoundPlayed>();
                void Pump() => a.Poll(e => { if (e is ClientEvent.SoundPlayed { Sound: Sound.ChickRoost } s) heard.Add(s); });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

                // Ebener Hof: Stein als Boden, darüber frei; Nest und Trog darauf
                var blocks = new List<(BlockPos, ushort)>();
                for (int dx = -1; dx <= 8; dx++)
                for (int dz = -4; dz <= 4; dz++)
                {
                    blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                    // Ringsum zwei Blöcke hoch eingezäunt, damit der Hahn nicht weiter als 12 Blöcke wegläuft
                    bool rim = dx == -1 || dx == 8 || dz == -4 || dz == 4;
                    for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), rim && dy <= 1 ? BlockIds.Stone : BlockIds.Air));
                }
                nest = feet.Offset(7, 0, 3);
                trough = feet.Offset(7, 0, -3);
                blocks.Add((nest, BlockIds.Henbox));
                blocks.Add((trough, BlockIds.Trough));
                server.SetBlocks(blocks.ToArray());
                server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, 8));
                Assert.Eventually(() => server.ContainerSlotsForTest(trough)[0].Count == 8, Pump, "Trog mit 8 Dinkelkörnern");
                Assert.True(!ContainerRules.Accepts(ContainerKind.Trough, 0, ItemIds.RawMeat) && ContainerRules.SlotLimit(ContainerKind.Trough, ItemIds.Wheat) == 16 && ContainerRules.SlotLimit(ContainerKind.Trough, ItemIds.DryGrass) == 64,
                    "Trog nimmt nur Körner, bis 8");

                var center = feet.Center + new Vec3d(4, 0, 0);
                int rooster = server.SpawnChickenForTest(center + new Vec3d(0, 0, 1), Chickens.Rooster);
                server.SetChickenForTest(rooster, portions: 4);
                int hen = server.SpawnChickenForTest(center, Chickens.Hen);
                server.SetChickenForTest(hen, portions: 0);
                Assert.Eventually(() => a.Entities.TryGetValue(rooster, out var r) && r.ItemId == Chickens.Rooster, Pump, "Hahn im Spiel als Hahn");

                // Aus der Hand frisst es nicht (Vintage Story)
                a.SendChat("/gib wheat 4");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Wheat) == 4, Pump, "Körner in der Hand");
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.Wheat));
                a.UseEntity(hen);
                Pump();
                Assert.Equal(4, a.Inventory.CountOf(ItemIds.Wheat), "keine Körner aus der Hand verfüttert");

                // Hungrig geht die Henne zum Trog und frisst ein Korn; danach ist sie gefüttert und bleibt
                Assert.Eventually(() => server.ContainerSlotsForTest(trough)[0].Count == 7, Pump, "Henne frisst aus dem Trog", timeoutMs: 30000);
                Assert.True(server.ChickenInfo(hen) is { Portions: 1, Tame: true, Generation: 0 }, "eine Portion gefressen, gehalten, Generation 0");

                // Satt legt sie ins Nest; der Hahn ist nah: befruchtet
                for (int egg = 1; egg <= 3; egg++)
                {
                    server.SetChickenForTest(hen, portions: 4, layInHours: 0);
                    int want = egg;
                    Assert.Eventually(() => server.ContainerSlotsForTest(nest).Count(s => s.Id == ItemIds.FertileEgg) == want, Pump,
                        $"{want}. befruchtetes Ei im Nest", timeoutMs: 40000);
                }

                // Volles Nest: die Henne brütet; nach 5 Tagen auf dem Nest schlüpfen die Küken (Generation 1)
                server.SetChickenForTest(hen, portions: 2, layInHours: 1000);
                Assert.Eventually(() => server.NestProgress(nest) > 0, Pump, "Henne sitzt auf dem Nest und brütet", timeoutMs: 30000);
                Assert.Eventually(() => heard.Any(h => (h.Position - nest.Center).Length < 2), Pump, "sie gurrt auf dem Nest", timeoutMs: 30000);
                server.SetNestProgressForTest(nest, 4.9999);
                Assert.Eventually(() => a.Entities.Values.Count(e => e.Kind == EntityKind.Chicken && e.ItemId == Chickens.Chick) == 3, Pump, "drei Küken geschlüpft");
                Assert.True(server.ContainerSlotsForTest(nest).All(s => s.IsEmpty), "Nest leer");
                int chick = a.Entities.Values.First(e => e.Kind == EntityKind.Chicken && e.ItemId == Chickens.Chick).Id;
                Assert.True(server.ChickenInfo(chick) is { Generation: 1, Tame: true }, "Küken: Generation 1, zahm");

                // Küken wachsen zu Jungtieren und zu Hennen oder Hähnen
                server.SetChickenForTest(chick, growInHours: 0);
                Assert.Eventually(() => a.Entities[chick].ItemId is Chickens.HenPoult or Chickens.RoosterPoult, Pump, "Junghuhn");
                server.SetChickenForTest(chick, growInHours: 0);
                Assert.Eventually(() => a.Entities[chick].ItemId is Chickens.Hen or Chickens.Rooster, Pump, "erwachsen");
                Assert.Equal(4, server.TameAnimalCount, "die gefütterte Henne und drei Junge bleiben, der wilde Hahn nicht");
                server.Save();
            }

            using (var server = Start(dir, Options()))
            {
                Assert.Equal(4, server.TameAnimalCount, "Hühner nach dem Neustart noch da");
            }
        }
        finally { TryDelete(dir); }
    }

    [Test]
    public static void FoodSpoilsByTemperatureVesselAndCellar()
    {
        string dir = TempDir();
        try
        {
            // Sehr schnelles Verderben: Dinkelkörner halten im Inventar so nur gut zehn Sekunden. Kürzer darf es nicht sein:
            // Der Server rechnet nur alle zwei Sekunden, sonst liegen Inventar und Gefäß bloß einen Takt auseinander.
            var settings = new WorldSettings { FoodSpoilSpeed = 12000 };
            using var server = Start(dir, new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, Settings = settings,
            });
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Ein Keller: Steinwürfel 5 × 5 × 5 (innen 3 × 3 × 3) in der Luft, darin ein Vorratsgefäß
            var origin = feet.Offset(-2, 12, 4);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = 0; x < 5; x++)
            for (int y = 0; y < 5; y++)
            for (int z = 0; z < 5; z++)
            {
                bool wall = x is 0 or 4 || y is 0 or 4 || z is 0 or 4;
                blocks.Add((origin.Offset(x, y, z), wall ? BlockIds.Stone : BlockIds.Air));
            }
            var vessel = origin.Offset(2, 1, 2);
            blocks.Add((vessel, BlockIds.Vessel));
            server.SetBlocks(blocks.ToArray());
            Assert.Eventually(() => a.World.GetBlock(vessel) == BlockIds.Vessel, Pump, "Gefäß im Keller");
            var cellar = server.StoreClimateAt(vessel)!.Value;
            Assert.True(cellar.Room is { IsRoom: true, IsCellar: true, Cells: 27, CoolingWalls: 54, OtherWalls: 0 } && cellar.Room.SoilWeight == 1,
                $"Keller erkannt (Zellen {cellar.Room.Cells}, kühlende Wände {cellar.Room.CoolingWalls})");
            Assert.True(cellar.Temperature <= 5.0001, $"im Keller höchstens 5 °C ({cellar.Temperature:0.0} °C)");

            // Eine Wand aus Brettern kühlt nicht, ein Loch macht den Keller zum Draußen
            server.SetBlocks((origin.Offset(2, 2, 0), BlockIds.Planks));
            Assert.True(server.StoreClimateAt(vessel) is { Room: { IsCellar: true, OtherWalls: 1 } r } && r.SoilWeight < 1, "Bretterwand mindert die Kühlung");
            server.SetBlocks((origin.Offset(2, 2, 0), BlockIds.Air));
            Assert.True(server.StoreClimateAt(vessel) is { Room.IsRoom: false }, "mit Loch kein Raum");
            server.SetBlocks((origin.Offset(2, 2, 0), BlockIds.Stone));

            // Gleich frische Körner: im Keller im Gefäß, im Inventar, im Gefäß draußen
            var outside = feet.Offset(3, 6, -3);
            server.SetBlocks((outside.Offset(0, -1, 0), BlockIds.Stone), (outside, BlockIds.Vessel));
            server.PutInContainerForTest(vessel, 0, new ItemStack(ItemIds.Wheat, 4));
            server.PutInContainerForTest(outside, 0, new ItemStack(ItemIds.Wheat, 4));
            a.SendChat("/gib wheat 4");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Wheat) == 4, Pump, "Körner im Inventar");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Rot) >= 1 && a.Inventory.CountOf(ItemIds.Wheat) == 0, Pump, "im Inventar verdorben (4 Körner → 1)",
                timeoutMs: 45000);
            Assert.True(server.ContainerSlotsForTest(vessel)[0].Id == ItemIds.Wheat, "im Keller noch gut");
            Assert.True(server.ContainerSlotsForTest(outside)[0].Id == ItemIds.Wheat, "im Gefäß draußen (Getreide halb so schnell) noch gut");
        }
        finally { TryDelete(dir); }
    }

    private static GameServer Start(string dir, ServerOptions options)
    {
        var server = new GameServer(options);
        server.Start();
        return server;
    }

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void TryDelete(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }
}
