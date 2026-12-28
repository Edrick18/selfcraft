using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 6, Teil 4: Baumarten nach Klima, Zwiebel, Rübe und Roggen, Sense, Körpertemperatur und Kleidung.</summary>
public static class LifeTests
{
    /// <summary>
    /// Jede Pflanze aus gekreuzten Flächen ist zu sehen und wächst aus dem Boden. Die frisch gesäte Rübe war einmal eine leere Kachel,
    /// ihre zweite Stufe ein Streifen Laub, der einen Viertelblock über dem Acker schwebte.
    /// </summary>
    [Test]
    public static void EveryPlantIsVisibleAndStandsOnTheGround()
    {
        foreach (var d in BlockRegistry.All.Where(d => d.Render == RenderKind.Plant))
        {
            int solid = 0, lowest = -1;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
                if (TextureAtlas.PixelHi(d.TileSide, x, y).A >= 128) { solid++; lowest = y; }
            Assert.True(solid >= 16, $"{d.Name} ({d.Key}): nur {solid} Bildpunkte zu sehen");
            Assert.True(lowest >= TextureAtlas.TileSize - 5, $"{d.Name} ({d.Key}): schwebt, unterste Zeile {lowest} von {TextureAtlas.TileSize - 1}");
        }
    }

    [Test]
    public static void TreesCropsScytheAndClothingRules()
    {
        // Baumarten nach dem Jahresmittel (seit Vintage-Treue 7 sieben Arten): heiß Akazie, warm Laubbäume, kalt Nadelbäume;
        // seit Vintage-Treue 8 auch nach dem Regen (hier mittlerer Regen 130, Neues in WoodsTests)
        var rs = Enumerable.Range(0, 100).Select(i => i / 100.0).ToArray();
        Assert.True(rs.Select(r => Trees.KindFor(30, 130, r)).ToHashSet().SetEquals([TreeKind.Acacia, TreeKind.Ebony]), "bei 30 °C Akazie und Ebenholz");
        Assert.True(rs.Select(r => Trees.KindFor(20, 130, r)).ToHashSet().SetEquals([TreeKind.Oak, TreeKind.Maple, TreeKind.Walnut]), "bei 20 °C Eiche, Ahorn, Walnuss");
        Assert.True(rs.Select(r => Trees.KindFor(-17, 130, r)).ToHashSet().SetEquals([TreeKind.Pine, TreeKind.Larch]), "bei −17 °C Kiefern und Lärchen");
        Assert.True(rs.All(r => Trees.KindFor(-10, 130, r) is TreeKind.Birch or TreeKind.Pine or TreeKind.Larch), "bei −10 °C keine Laubbäume außer Birken");
        Assert.True(rs.Select(r => Trees.KindFor(10, 130, r)).Distinct().Count() == 5, "bei 10 °C fünf Arten");
        Assert.Equal(TreeKind.Pine, Trees.KindFor(-25, 130, 0.5), "zu kalt für jede Art: Kiefer");

        // Formen: Stamm unten, Krone aus dem Laub der Art
        foreach (var kind in Enum.GetValues<TreeKind>())
        {
            int trunk = Trees.TrunkHeight(kind, 7);
            var shape = Trees.Shape(kind, trunk, (_, _, _) => 0.9).ToList();
            Assert.Equal(trunk, shape.Count(b => b.Id == Trees.LogOf(kind) && b.Dx == 0 && b.Dz == 0), $"{Trees.Name(kind)}: Stamm");
            Assert.True(shape.Where(b => !Trees.IsLog(b.Id)).All(b => Trees.IsLeaves(b.Id)), $"{Trees.Name(kind)}: sonst nur Laub");
            Assert.True(shape.Select(b => (b.Dx, b.Dy, b.Dz)).Distinct().Count() == shape.Count, $"{Trees.Name(kind)}: kein Block doppelt");
            Assert.True(shape.Max(b => b.Dy) > trunk - 1, $"{Trees.Name(kind)}: Krone über dem Stamm");
        }
        Assert.True(Trees.TrunkHeight(TreeKind.Birch, 0) > Trees.TrunkHeight(TreeKind.Oak, 0), "Birken schlanker und höher");

        // Erzeuger: ohne Klima nur Eichen (alte Welten bleiben gleich), mit kaltem Klima keine
        var plain = new TerrainGenerator(4711);
        var cold = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -10 };
        var mild = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10 };
        var spots = Enumerable.Range(0, 400).Select(i => (X: i * 37 % 1000, Z: i * 91 % 1000)).ToList();
        Assert.True(spots.All(p => plain.TreeKindAt(p.X, p.Z) == TreeKind.Oak), "ohne Klima Eichen");
        Assert.True(spots.All(p => cold.TreeKindAt(p.X, p.Z) != TreeKind.Oak), "im Kalten keine Eichen");
        var mixed = spots.GroupBy(p => mild.TreeKindAt(p.X, p.Z)).ToDictionary(g => g.Key, g => g.Count());
        // seit Vintage-Treue 8 entscheidet der Regen mit: im Trockenen Mittelmeerzypresse, Kiefer und Birke, im Nassen vor allem Birke
        Assert.True(mixed.Count >= 5 && mixed.ContainsKey(TreeKind.Oak) && mixed.ContainsKey(TreeKind.MedCypress),
            $"gemäßigt gemischt ({string.Join(", ", mixed)})");

        // Bretter sägt man am liegenden Stamm (LogWorkTests) oder im Sägewerk, nicht im Raster
        Assert.True(Recipes.Match([new ItemStack(BlockIds.BirchLog, 1), new ItemStack(BlockIds.PineLog, 1), .. Enumerable.Repeat(ItemStack.Empty, 7)]) is null, "aus zwei Stämmen wird im Raster nichts");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Sawmill, BlockIds.PineLog)?.Output == Boards.OfPlanks(BlockIds.PinePlanks), "Sägewerk sägt Kiefer zu Kiefernbrettern");
        Assert.True(FireRules.FuelSeconds(BlockIds.BirchLog) == 78 && FireRules.FuelSeconds(BlockIds.Log) == 98, "Birke brennt kürzer als Eiche");
        Assert.Equal(BlockIds.BirchLogPlaced, Trees.Placed(BlockIds.BirchLog), "gesetzte Birke gehört zu keinem Baum");

        // Feldfrüchte wie in Vintage Story
        Assert.True(Farming.Onion is { Main: Nutrient.Phosphorus, Consumption: 30, ColdDamageBelow: -1, HeatDamageAbove: 40 }, "Zwiebel: P 30, −1 bis 40 °C");
        Assert.True(Farming.Turnip is { Main: Nutrient.Nitrogen, Consumption: 24, GrowthMonths: 0.8, HeatDamageAbove: 27 }, "Rübe: N 24, 0,8 Monate, Hitze ab 27 °C");
        Assert.True(Farming.Rye is { Main: Nutrient.Nitrogen, ColdDamageBelow: -12 }, "Roggen hält −12 °C aus");
        foreach (var c in new[] { Farming.Onion, Farming.Turnip, Farming.Rye })
            Assert.Equal(c, Farming.PlantedBy(c.Seed)!, $"{c.Name}: Samen säen");
        var rng = new Random(3);
        double Avg(ushort block, ushort item) => Enumerable.Range(0, 2000).Average(_ => BlockDrops.Roll(block, null, rng).Where(s => s.Id == item).Sum(s => s.Count));
        double onions = Avg(Farming.Onion.RipeStage, ItemIds.Onion), turnips = Avg(Farming.Turnip.RipeStage, ItemIds.Turnip), rye = Avg(Farming.Rye.RipeStage, ItemIds.Rye);
        Assert.True(onions is > 11.5 and < 12.5 && turnips is > 6.7 and < 7.3 && rye is > 5.2 and < 5.8, $"Ernte: {onions:0.0} Zwiebeln, {turnips:0.0} Rüben, {rye:0.0} Roggen");
        Assert.True(Avg((ushort)(Farming.Onion.RipeStage - 1), ItemIds.Onion) is > 2.5 and < 3.5, "Zwiebeln kurz vor reif: drei");
        Assert.True(Avg((ushort)(Farming.Rye.RipeStage - 1), ItemIds.Rye) == 0, "unreifer Roggen gibt keine Körner");
        Assert.True(ItemRegistry.Get(ItemIds.Onion).Food is { Satiety: 100, Group: FoodGroup.Vegetable }
                    && ItemRegistry.Get(ItemIds.Rye).Food is { Satiety: 60, Group: FoodGroup.Grain }, "Zwiebel 100 Gemüse, Roggen 60 Getreide");
        Assert.True(Cooking.IsIngredient(ItemIds.Turnip) && Cooking.IsIngredient(ItemIds.Rye), "Rübe und Roggen in den Kochtopf");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Rye)?.Output == ItemIds.RyeFlour, "Roggen zu Roggenmehl");
        Assert.True(Farming.IsFeedFor(EntityKind.Chicken, ItemIds.Rye), "Hühner fressen Roggen");

        // Sense: je Metall, Haltbarkeit wie in Vintage Story, aus einem Barren geschmiedet; mäht Pflanzen schnell
        int[] durability = [450, 600, 1350, 3400];
        for (int i = 0; i < ToolMaterials.ClassicCount; i++)
        {
            var m = ToolMaterials.Classic[i];
            var tool = ItemRegistry.Tool(Metals.Scythe(m))!;
            Assert.True(tool.Kind == ToolKind.Scythe && tool.Durability == durability[i], $"{ItemRegistry.Get(Metals.Scythe(m)).Name}: {tool.Durability}");
            Assert.True(Forging.For(Metals.Ingot(m)).Any(r => r.Output.Id == Metals.Scythe(m) && r.Ingots == 1), $"{Metals.Name(m)}sense aus einem Barren");
        }
        var scythe = ItemRegistry.Tool(Metals.Scythe(Metal.Bronze));
        Assert.True(BlockDrops.Suits(BlockRegistry.Get(Farming.Rye.RipeStage), scythe) && !BlockDrops.Suits(BlockRegistry.Get(BlockIds.Leaves), scythe), "Sense für Pflanzen, nicht für Laub");
        Assert.True(BlockDrops.Roll(BlockIds.TallGrass, scythe, rng).Any(s => s.Id == ItemIds.DryGrass), "Sense schneidet Trockengras");
        Assert.True(GameServer.Mowable(BlockIds.TallGrass) && GameServer.Mowable(Farming.Onion.FirstStage) && !GameServer.Mowable(BlockIds.BerryBush), "was die Sense mäht");

        // Kleidung: wärmt, schützt nicht; gefühlte Temperatur und Körper wie in RimWorld
        ItemStack[] fur = [new(ItemIds.FurHat, 1), new(ItemIds.FurCoat, 1), new(ItemIds.FurLeggings, 1), new(ItemIds.FurBoots, 1)];
        Assert.True(ArmorRules.Warmth(fur) == 34 && ArmorRules.Protection(fur) == 0, "Fellkleidung wärmt um 34 °C, schützt nicht");
        Assert.True(ArmorRules.Fits(ArmorRules.ClothingFirst + (int)ArmorPiece.Chest, ItemIds.LinenShirt) && !ArmorRules.Fits((int)ArmorPiece.Chest, ItemIds.LinenShirt) && ItemRegistry.Armor(ItemIds.LinenShirt)! is { Warmth: 4, Cooling: 2 }, "Leinenhemd 4 °C gegen Kälte, 2 °C gegen Hitze");
        foreach (var id in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.LinenShirt })
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{ItemRegistry.Get(id).Name}: Rezept");
        Assert.True(Vitals.FeltTemperature(-10, 8) == -2, "Kleidung gegen Kälte hebt die Luft");
        Assert.True(Vitals.FeltTemperature(10, 40) == Vitals.ComfortMin && Vitals.FeltTemperature(35, 0, 20) == Vitals.ComfortMax && Vitals.FeltTemperature(20, 40, 40) == 20, "aber nie über den Wohlfühlbereich hinaus");
        Assert.True(Vitals.FeltTemperature(-10, 0, nearFire: true) == 5 && Vitals.FeltTemperature(14, 0, nearFire: true) == Vitals.FireComfort, "am Feuer 15 °C wärmer, höchstens angenehm");
        Assert.True(Vitals.FeltTemperature(10, 0, wetChill: 5) == 5, "nass ist kälter");

        // Unterkühlung: erst mehr als 10 °C unter dem Wohlfühlbereich, dann in Stufen bis zum Tod
        var v = new Vitals(new WorldSettings());
        var damage = new List<(float Amount, DamageCause Cause)>();
        void Stay(double felt, double hours) { for (int i = 0; i < hours * 100; i++) v.Tick(1.2, new VitalsInput(0, false, felt), damage); }
        Stay(7, 5);
        Assert.Equal(Vitals.NormalBodyTemperature, v.BodyTemperature, "kühl, aber harmlos");
        Stay(-10, 0.8);
        Assert.True(Vitals.ColdStage(v.BodyTemperature) == 0 && v.BodyTemperature < 37, $"nach einer knappen Stunde noch nichts ({v.BodyTemperature:0.00} °C)");
        Stay(-10, 9);
        Assert.True(v.Freezing && Vitals.ColdStage(v.BodyTemperature) == 3 && Vitals.TemperatureSlowdown(v.BodyTemperature) is { Walk: > 0, Work: > 0 } && damage.Count == 0, $"durchgefroren und langsam ({v.BodyTemperature:0.00} °C)");
        float chilled = v.BodyTemperature;
        Stay(10, 2);
        Assert.Equal(chilled, v.BodyTemperature, "erholen kann man sich erst im Wohlfühlbereich");
        Stay(21, 2);
        Assert.True(v.BodyTemperature > 36 && !v.Freezing, $"im Warmen wieder gesund ({v.BodyTemperature:0.0} °C)");
        Stay(-40, 9);
        Assert.True(v.IsDead && damage.Count > 0 && damage.All(d => d.Cause == DamageCause.Cold), "erfroren");

        // Hitzschlag: ebenso, mehr als 10 °C über dem Wohlfühlbereich
        (v, damage) = (new Vitals(new WorldSettings()), []);
        Stay(35, 3);
        Assert.Equal(Vitals.NormalBodyTemperature, v.BodyTemperature, "heiß, aber harmlos");
        Stay(50, 8);
        Assert.True(Vitals.HeatStage(v.BodyTemperature) >= 2 && Vitals.TemperatureSlowdown(v.BodyTemperature).Walk > 0, $"überhitzt ({v.BodyTemperature:0.0} °C)");
        Stay(90, 24);
        Assert.True(v.IsDead && damage.All(d => d.Cause == DamageCause.Heatstroke), "am Hitzschlag gestorben");
        Assert.Equal("erfroren", Vitals.CauseText(DamageCause.Cold), "Todesursache");

        // Alles in der Liste, mit Weg dorthin
        foreach (var id in new ushort[] { ItemIds.Onion, ItemIds.OnionSeeds, ItemIds.Turnip, ItemIds.TurnipSeeds, ItemIds.Rye, ItemIds.RyeSeeds,
                     BlockIds.BirchLog, BlockIds.PineLog, Metals.Scythe(Metal.Iron), ItemIds.FurCoat })
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && (ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any() || ItemCatalog.Source(id).Length > 0),
                $"{ItemRegistry.Get(id).Name}: in der Liste mit Weg dorthin");
    }

    [Test]
    public static void ScytheBirchAndBodyTemperatureOnServer()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true,
            });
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

            // Fläche frei räumen: Granit unten, Luft darüber
            var set = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                set.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
                for (int dy = 0; dy <= 12; dy++) set.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks(set.ToArray());
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(6, -1, 6)) == BlockIds.Granite, Pump, "Fläche frei");

            // Sense: Blick nach Norden (−Z), drei mal drei reifer Roggen davor; ein Schwung mäht die vorderen sechs
            a.SendMove(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), 0, 0);
            var hit = feet.Offset(0, 0, -2);
            var field = new List<(BlockPos, ushort)>();
            for (int row = 0; row < 3; row++)
            for (int side = -1; side <= 1; side++)
            {
                var p = hit.Offset(side, 0, -row);
                field.Add((p.Offset(0, -1, 0), Soil.Farmland(2)));
                field.Add((p, Farming.Rye.RipeStage));
            }
            server.SetBlocks(field.ToArray());
            ushort bronzeScythe = Metals.Scythe(Metal.Bronze);
            a.SendChat($"/gib {ItemRegistry.Get(bronzeScythe).Key} 1");
            Assert.Eventually(() => a.Inventory.CountOf(bronzeScythe) == 1 && a.World.GetBlock(hit.Offset(1, 0, -2)) == Farming.Rye.RipeStage, Pump, "Sense und Roggen");
            Hold(bronzeScythe);
            a.RequestBreak(hit);
            bool Gone(int row) => Enumerable.Range(-1, 3).All(side => a.World.GetBlock(hit.Offset(side, 0, -row)) == BlockIds.Air);
            Assert.Eventually(() => Gone(0) && Gone(1), Pump, "die vorderen zwei Reihen gemäht");
            Assert.True(Enumerable.Range(-1, 3).All(side => a.World.GetBlock(hit.Offset(side, 0, -2)) == Farming.Rye.RipeStage), "die dritte Reihe steht noch");
            Assert.Eventually(() => a.Inventory.SelectedStack.Data == 6, Pump, $"sechs Pflanzen kosten sechs Punkte ({a.Inventory.SelectedStack.Data})");
            Assert.Eventually(() => OnGround(ItemIds.Rye) + a.Inventory.CountOf(ItemIds.Rye) > 12, Pump, "Roggenkörner liegen da");

            // Birke: der ganze Baum fällt mit dem Beil und gibt Birkenstämme; gesetzt gehört er zu keinem Baum
            var trunk = feet.Offset(3, 0, 3);
            var shape = Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9).ToList();
            server.SetBlocks(shape.Select(b => (trunk.Offset(b.Dx, b.Dy, b.Dz), b.Id)).ToArray());
            Assert.Eventually(() => a.World.GetBlock(trunk.Offset(0, 5, 0)) == BlockIds.BirchLog, Pump, "Birke steht");
            Assert.Equal(shape.Count, Trees.Find(a.World, trunk).Count, "die ganze Birke wird gefunden");
            a.SendChat("/gib flint_axe 1");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FlintAxe) == 1, Pump, "Beil");
            Hold(ItemIds.FlintAxe);
            a.RequestBreak(trunk);
            Assert.Eventually(() => shape.All(b => a.World.GetBlock(trunk.Offset(b.Dx, b.Dy, b.Dz)) == BlockIds.Air), Pump, "Birke gefällt");
            Assert.Eventually(() => OnGround(BlockIds.BirchLog) + a.Inventory.CountOf(BlockIds.BirchLog) == 6, Pump, "sechs Birkenstämme");
            a.SendMove(new Vec3d(trunk.X + 1.5, trunk.Y, trunk.Z + 0.5), 0, 0); // zu den Stämmen gehen
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.BirchLog) >= 1, Pump, "Birkenstamm aufgehoben");
            Hold(BlockIds.BirchLog);
            a.RequestPlace(trunk);
            Assert.Eventually(() => a.World.GetBlock(trunk) == BlockIds.BirchLogPlaced, Pump, "gesetzter Birkenstamm");

            // Kälte: −20 °C draußen, der Körper kühlt aus; Fellkleidung und ein Feuer helfen
            server.AirTemperatureForTest = -20;
            Assert.Eventually(() => server.BodyForTest("Anna") is { Felt: -20, InRoom: false, NearHeat: false }, Pump, "gefühlt −20 °C");
            Assert.Eventually(() => a.Stats is { BodyTemperature: < 36.98f, Felt: -20 }, Pump, "der Körper kühlt aus und der Client sieht es");
            foreach (var id in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots })
            {
                a.SendChat($"/gib {ItemRegistry.Get(id).Key} 1");
                Assert.Eventually(() => a.Inventory.CountOf(id) == 1, Pump, ItemRegistry.Get(id).Name);
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Armor.Any(s => s.Id == id), Pump, $"{ItemRegistry.Get(id).Name} angezogen");
            }
            Assert.Eventually(() => server.BodyForTest("Anna") is { Felt: 14 }, Pump, "mit Fellkleidung gefühlt 14 °C");
            var fire = trunk.Offset(2, 0, -1); // neben dem Spieler (steht bei der Birke)
            server.SetBlocks((fire, BlockIds.Campfire));
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle");
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 4));
            server.LightForTest(fire);
            Assert.Eventually(() => server.BodyForTest("Anna") is { NearHeat: true, Felt: Vitals.FireComfort }, Pump, "am Feuer angenehm");
            server.SetBodyTemperatureForTest("Anna", 34);
            Assert.Eventually(() => server.BodyForTest("Anna") is { Body: > 34.1f }, Pump, "am Feuer wärmt man sich auf");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
