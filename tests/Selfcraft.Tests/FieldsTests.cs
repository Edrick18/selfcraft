using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 7, Teil 1: sechs weitere Feldfrüchte und vier weitere Baumarten wie in Vintage Story.</summary>
public static class FieldsTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = [];
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z), BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void NewCropsGrowYieldAndCookLikeVintageStory()
    {
        // Werte aus dem Wiki (Farming 1.20.7 und die Seiten der Früchte)
        Assert.True(Farming.Cabbage is { Main: Nutrient.Nitrogen, Consumption: 36.67, GrowthMonths: 1.375, ColdDamageBelow: -5, HeatDamageAbove: 35 }, "Kohl: N 36,7, 1,375 Monate, −5 bis 35 °C");
        Assert.True(Farming.Parsnip is { Main: Nutrient.Phosphorus, Consumption: 17.5, GrowthMonths: 1.75, ColdDamageBelow: -10, StuntMul: 0.75 }, "Pastinake: P 17,5, 1,75 Monate, Kälte 75 %");
        Assert.True(Farming.Soybean is { Main: Nutrient.Potassium, Consumption: 32, GrowthMonths: 1.14, HeatDamageAbove: 40 }, "Sojabohne: K 32, 1,14 Monate");
        Assert.True(Farming.Peanut is { Main: Nutrient.Phosphorus, Consumption: 40, GrowthMonths: 2.2, ColdDamageBelow: 10, HeatDamageAbove: 42 }, "Erdnuss: P 40, 2,2 Monate, 10 bis 42 °C");
        Assert.True(Farming.Amaranth is { Main: Nutrient.Nitrogen, ColdDamageBelow: 6, HeatDamageAbove: 42 }, "Amaranth: N, 6 bis 42 °C");
        Assert.True(Farming.Sunflower is { Main: Nutrient.Nitrogen, Consumption: 36, GrowthMonths: 1.7 }, "Sonnenblume: N 36, 1,7 Monate");
        var fresh = new[] { Farming.Cabbage, Farming.Parsnip, Farming.Soybean, Farming.Peanut, Farming.Amaranth, Farming.Sunflower };
        Assert.Equal(22, Farming.Crops.Count, "zweiundzwanzig Feldfrüchte (achtzehn seit Vintage-Treue 8, Teil 3, dazu die Zuckerrübe aus dem Paket Pantry und Krapp, Waid, Wau aus Dyeing)");
        Assert.Equal(Farming.Crops.Count, Farming.Crops.Select(c => c.FirstStage).Distinct().Count(), "jede mit eigenen Stufen");
        foreach (var c in fresh)
        {
            Assert.Equal(c, Farming.PlantedBy(c.Seed)!, $"{c.Name}: Samen säen");
            for (int st = 0; st < c.Stages; st++)
                Assert.Equal(c, Farming.CropOf((ushort)(c.FirstStage + st))!, $"{c.Name}: Stufe {st}");
        }

        // Ernte reif (Mittel), kurz vor reif und Samen
        var rng = new Random(11);
        double Avg(ushort block, ushort item) => Enumerable.Range(0, 2000).Average(_ => BlockDrops.Roll(block, null, rng).Where(s => s.Id == item).Sum(s => s.Count));
        foreach (var (crop, lo, hi) in new[] { (Farming.Cabbage, 1.9, 2.1), (Farming.Parsnip, 11.5, 12.5), (Farming.Soybean, 5.7, 6.3), (Farming.Peanut, 9.5, 10.5),
                     (Farming.Amaranth, 2.8, 3.2), (Farming.Sunflower, 6.2, 6.8) })
        {
            double got = Avg(crop.RipeStage, crop.Produce);
            Assert.True(got > lo && got < hi, $"{crop.Name} reif: {got:0.00}");
            Assert.True(Avg(crop.RipeStage, crop.Seed) > 1, $"{crop.Name}: Samen");
        }
        Assert.True(Avg((ushort)(Farming.Cabbage.RipeStage - 1), ItemIds.Cabbage) is > 0.75 and < 0.95, "Kohl kurz vor reif: meist ein Kopf");
        Assert.True(Avg((ushort)(Farming.Parsnip.RipeStage - 1), ItemIds.Parsnip) is > 3.5 and < 4.5, "Pastinaken kurz vor reif: vier");
        Assert.True(Avg((ushort)(Farming.Amaranth.RipeStage - 1), ItemIds.Amaranth) == 0, "unreifer Amaranth gibt keine Körner");

        // Essen: Kohl 300, Pastinake 100, Erdnuss 160 Eiweiß, Sojabohne roh nicht; alle in den Kochtopf
        Assert.True(ItemRegistry.Get(ItemIds.Cabbage).Food is { Satiety: 300, Group: FoodGroup.Vegetable }, "Kohl 300 Gemüse");
        Assert.True(ItemRegistry.Get(ItemIds.Peanut).Food is { Satiety: 160, Group: FoodGroup.Protein }, "Erdnüsse 160 Eiweiß");
        Assert.True(ItemRegistry.Get(ItemIds.Soybean).Food is null, "Sojabohnen roh nicht essbar");
        foreach (var id in new[] { ItemIds.Cabbage, ItemIds.Parsnip, ItemIds.Soybean, ItemIds.Peanut, ItemIds.Amaranth, ItemIds.Sunflower })
            Assert.True(Cooking.IsIngredient(id), $"{ItemRegistry.Get(id).Name} in den Kochtopf");
        var stew = Cooking.Evaluate([new ItemStack(ItemIds.Soybean, 2), new ItemStack(ItemIds.Cabbage, 2)]);
        Assert.Equal(MealKind.VegetableStew, stew.Meal!.Value, "Sojabohnen und Kohl: Gemüseeintopf");
        var porridge = Cooking.Evaluate([new ItemStack(ItemIds.Amaranth, 3), new ItemStack(ItemIds.Sunflower, 3)]);
        Assert.Equal(MealKind.Porridge, porridge.Meal!.Value, "Amaranth und Sonnenblumenkerne: Brei");

        // Haltbarkeit: Kohl und Pastinake 21 Tage + 4, Sojabohnen und Erdnüsse gut ein Jahr, Amaranth und Kerne wie Getreide
        Assert.True(Farming.Perish(ItemIds.Cabbage) == (504, 96, 0.5) && Farming.Perish(ItemIds.Parsnip) == (504, 96, 0.5), "Kohl und Pastinake drei Wochen");
        Assert.True(Farming.Perish(ItemIds.Soybean).FreshHours == 8760 && Farming.Perish(ItemIds.Peanut).FreshHours == 8760, "Hülsenfrüchte halten 365 Tage");
        Assert.True(Farming.Perish(ItemIds.Amaranth) == Farming.Perish(ItemIds.Wheat), "Amaranth wie Dinkel");

        // Mühle und Hühner
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Amaranth)?.Output == ItemIds.AmaranthFlour, "Amaranth zu Amaranthmehl");
        Assert.True(Farming.IsFeedFor(EntityKind.Chicken, ItemIds.Amaranth) && Farming.IsFeedFor(EntityKind.Chicken, ItemIds.Sunflower), "Hühner fressen Amaranth und Kerne");

        // Sense mäht die neuen Früchte; Bilder sind gemalt (nicht die Fehlerfarbe)
        Assert.True(fresh.All(c => GameServer.Mowable(c.RipeStage)), "die Sense mäht alle");
        foreach (var c in fresh)
        {
            int tile = BlockRegistry.Get(c.RipeStage).TileSide;
            Assert.True(Enumerable.Range(0, 16).Any(i => TextureAtlas.Pixel(tile, i, 15 - i / 2).A > 0), $"{c.Name}: Bild der reifen Pflanze");
        }

        // in der Liste, mit Weg dorthin
        foreach (var c in fresh)
        foreach (var id in new[] { c.Produce, c.Seed })
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && ItemCatalog.Source(id).Length > 0, $"{ItemRegistry.Get(id).Name}: in der Liste mit Fundort");
    }

    [Test]
    public static void WildCropsFollowTheClimate()
    {
        // Wildwuchs nach dem Jahresmittel: heiß Sojabohne, Erdnuss, Amaranth; kalt keine der warmen; ohne Klima nur die alten Arten
        Dictionary<string, int> Sample(TerrainGenerator gen)
        {
            var found = new Dictionary<string, int>();
            for (int z = 0; z < 1600; z += 2)
            for (int x = 0; x < 1600; x += 2)
            {
                ushort id = gen.WildCropAt(x, z, gen.SurfaceHeight(x, z));
                if (Farming.CropOf(id) is { } c) found[c.Name] = found.GetValueOrDefault(c.Name) + 1;
            }
            return found;
        }
        var hot = Sample(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 30 });
        var mild = Sample(new TerrainGenerator(4711) { MeanTemperature = (_, _) => 12 });
        var plain = Sample(new TerrainGenerator(4711));
        string Show(Dictionary<string, int> d) => string.Join(", ", d.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.True(new[] { "Sojabohnen", "Erdnüsse", "Amaranth", "Sonnenblumen" }.All(hot.ContainsKey), $"heiß: Sojabohnen, Erdnüsse, Amaranth, Sonnenblumen ({Show(hot)})");
        Assert.True(!hot.ContainsKey("Pastinaken") && !hot.ContainsKey("Kohl"), "heiß: keine Pastinaken und kein Kohl");
        Assert.True(mild.ContainsKey("Pastinaken") && mild.ContainsKey("Kohl") && !mild.ContainsKey("Erdnüsse") && !mild.ContainsKey("Amaranth"),
            $"gemäßigt: Pastinaken und Kohl, keine Erdnüsse und kein Amaranth ({Show(mild)})");
        var fresh = new[] { Farming.Cabbage, Farming.Parsnip, Farming.Soybean, Farming.Peanut, Farming.Amaranth, Farming.Sunflower }.Select(c => c.Name);
        Assert.True(!fresh.Any(plain.ContainsKey) && plain.ContainsKey("Flachs"), $"ohne Klima nur die alten Arten ({Show(plain)})");
        Console.WriteLine($"    Wildwuchs 1600 × 1600 (jede zweite Säule): heiß {Show(hot)}; gemäßigt {Show(mild)}");
    }

    [Test]
    public static void SevenTreeKindsFellAndCountAsLogs()
    {
        // Jede Art mit eigenem Stamm, gesetztem Stamm und Laub; alle verschieden (seit Vintage-Treue 8 ohne den Crimson-King-Ahorn mit
        // Ahornholz und ohne die fehlenden gesetzten Stämme von Mittelmeerzypresse und Bambus)
        var ids = Trees.All.Where(t => t.Kind != TreeKind.CrimsonKing).SelectMany(t => new[] { t.Log, t.Placed, t.Leaves }).Where(i => i != 0).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count(), "jede Kennung nur einmal");
        Assert.Equal(Enum.GetValues<TreeKind>().Length, Trees.All.Count, "jede Art in der Tabelle");
        foreach (var t in Trees.All)
        {
            Assert.Equal(t.Kind, Trees.All[(int)t.Kind].Kind, $"{t.Name}: Reihenfolge");
            if (t.Placed == 0) continue; // Vintage-Treue 8: Mittelmeerzypresse und Bambus (in WoodsTests)
            Assert.True(Trees.IsLog(t.Log) && Trees.IsPlacedLog(t.Placed) && Trees.IsLeaves(t.Leaves) && !Trees.IsLog(t.Placed), $"{t.Name}: Rollen");
            Assert.Equal(t.Placed, Trees.Placed(t.Log), $"{t.Name}: gesetzt gehört zu keinem Baum");
            Assert.Equal(t.Log, BlockRegistry.Get(t.Placed).Drop, $"{t.Name}: gesetzt gibt den Stamm");
            Assert.True(Mechanics.RecipeFor(ContainerKind.Sawmill, t.Log) is { } saw && saw.Output == Boards.OfLog(t.Log) && saw.OutputCount == 2 * Boards.PerLog,
                $"{t.Name}: Sägewerk (doppelt so viele Bretter der Holzart wie von Hand)");
            Assert.True(FireRules.FuelSeconds(t.Log) >= 47 && Heat.FuelTemperature(t.Log) == 800, $"{t.Name}: Brennstoff");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == t.Log) && !ItemCatalog.Listed.Any(d => d.Id == t.Placed), $"{t.Name}: in der Liste, gesetzt nicht");
            Assert.True(ItemCatalog.Source(t.Log).Length > 0, $"{t.Name}: Fundort");
            foreach (int tile in new[] { BlockRegistry.Get(t.Log).TileSide, BlockRegistry.Get(t.Leaves).TileSide })
                Assert.True(TextureAtlas.Pixel(tile, 3, 3) is not (255, 0, 255, 255), $"{t.Name}: Bild {tile}");
        }
        var rng = new Random(5);
        double sticks = Enumerable.Range(0, 2000).Average(_ => BlockDrops.Roll(BlockIds.AcaciaLeaves, null, rng).Where(s => s.Id == ItemIds.Stick).Sum(s => s.Count));
        Assert.True(sticks is > 0.008 and < 0.04, $"Akazienlaub gibt selten einen Stock, sicher nur verzweigtes ({sticks:0.000})");

        // Bretter sägt man am liegenden Stamm (LogWorkTests), im Raster gibt es sie nicht
        Assert.True(Recipes.Match([new ItemStack(BlockIds.LarchLog, 1), new ItemStack(BlockIds.AcaciaLog, 1), .. Enumerable.Repeat(ItemStack.Empty, 7)]) is null, "zwei Stämme im Raster geben nichts");

        // Die Birke wächst seit den Baumgenen nicht mehr in festen Lagen, bleibt aber schmal: höher als breit, kaum Äste, viel weniger Laub
        // als die Eiche; die Kiefer wächst seit Grafik, Teil 17 in Etagen (GraphicsTests.TreesWithBranchesAndLightUnderCanopy)
        var birch = Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9).ToList();
        Assert.True(birch.Max(b => b.Dy) > birch.Max(b => b.Dx) - birch.Min(b => b.Dx) && birch.Count is > 30 and < 80
                    && birch.Count(b => Trees.IsLeaves(b.Id)) * 1.5 < Trees.Shape(TreeKind.Oak, 6, (_, _, _) => 0.9).Count(b => Trees.IsLeaves(b.Id)), $"Birke: schmal und licht ({birch.Count} Blöcke)");

        // Formen: Akazie flacher Schirm (breiter als hoch), Lärche schlanker Kegel; zwei Bäume nebeneinander fällt man einzeln
        var acacia = Trees.Shape(TreeKind.Acacia, 5, (_, _, _) => 0.9).ToList();
        var crown = acacia.Where(b => Trees.IsLeaves(b.Id)).ToList();
        Assert.True(crown.Max(b => b.Dx) - crown.Min(b => b.Dx) >= 6 && crown.Max(b => b.Dy) - crown.Min(b => b.Dy) <= 1, "Akazie: Schirm, 7 breit, 2 hoch");
        Assert.True(crown.Min(b => b.Dy) >= 4, "Akazie: der Stamm ist bis zum Schirm kahl");
        var world = new Blocks();
        var maple = new BlockPos(0, 10, 0);
        var walnut = new BlockPos(7, 10, 0);
        foreach (var (root, kind) in new[] { (maple, TreeKind.Maple), (walnut, TreeKind.Walnut) })
        foreach (var (dx, dy, dz, id) in Trees.Shape(kind, Trees.TrunkHeight(kind, 0), (_, _, _) => 0.9))
            world.Map[root.Offset(dx, dy, dz)] = id;
        var fell = Trees.Find(world, maple);
        // seit Grafik, Teil 17 mit Ästen: der ganze Stamm gehört dazu, kein Holz der Walnuss
        Assert.True(Enumerable.Range(0, Trees.TrunkHeight(TreeKind.Maple, 0)).All(y => fell.Contains(maple.Offset(0, y, 0)))
                    && fell.All(p => world.GetBlock(p.X, p.Y, p.Z) != BlockIds.WalnutLog), "Ahorn fällt allein, die Walnuss bleibt stehen");
        Assert.True(Trees.Resistance(world, fell) > 1, "größerer Baum, längeres Fällen");
    }
}
