using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 8, Teil 1: sieben Baumarten und Bambus nach dem Vintage-Story-Wiki, Regen bei der Artwahl, Bretter je Holzart.</summary>
public static class WoodsTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = [];
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z), BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static HashSet<TreeKind> Kinds(double t, double rain) =>
        Enumerable.Range(0, 200).Select(i => Trees.KindFor(t, rain, i / 200.0)).ToHashSet();

    [Test]
    public static void KindsByTemperatureAndRain()
    {
        // Klima aus der Wiki-Tabelle (Temperatur °C, Regen 0–255)
        Assert.True(Trees.Def(TreeKind.Redwood) is { Min: 14, Max: 18, RainMin: 180, RainMax: 255 }, "Mammutbaum 14–18 °C, Regen 180–255");
        Assert.True(Trees.Def(TreeKind.MedCypress) is { Min: 8, Max: 22, RainMin: 30, RainMax: 90, Planks: 0, Placed: 0 }, "Mittelmeerzypresse trocken, ohne Bretter");
        Assert.True(Trees.Def(TreeKind.CrimsonKing) is { Min: 8, Max: 9, Log: BlockIds.MapleLog, Planks: BlockIds.MaplePlanks }, "Crimson King mit Ahornholz");
        Assert.True(Trees.Def(TreeKind.GreenBamboo) is { Min: 34, Max: 40 } && Trees.Def(TreeKind.BrownBamboo) is { Min: 25, Max: 35, RainMin: 170, RainMax: 235 }, "Bambus");

        // Regen entscheidet mit: tropisch nass Kapok, Purpurherz und Bambus, tropisch mittel Akazie und Ebenholz
        Assert.True(Kinds(30, 200).SetEquals([TreeKind.Kapok, TreeKind.Purpleheart, TreeKind.BrownBamboo]), "30 °C nass: Kapok, Purpurherz, brauner Bambus");
        Assert.True(Kinds(30, 120).SetEquals([TreeKind.Acacia, TreeKind.Ebony]), "30 °C mittel: Akazie, Ebenholz");
        Assert.True(Kinds(34, 200).Contains(TreeKind.GreenBamboo), "bei 34 °C auch grüner Bambus");
        Assert.True(Kinds(16, 220).SetEquals([TreeKind.Birch, TreeKind.BaldCypress, TreeKind.Redwood]), "16 °C sehr nass: Birke, Sumpfzypresse, Mammutbaum");
        Assert.True(Kinds(15, 60).SetEquals([TreeKind.Birch, TreeKind.Pine, TreeKind.MedCypress]), "15 °C trocken: Birke, Kiefer, Mittelmeerzypresse");
        Assert.True(Kinds(8.5, 120).Contains(TreeKind.CrimsonKing) && !Kinds(10, 120).Contains(TreeKind.CrimsonKing), "Crimson King nur bei 8–9 °C");
        // passt beim Regen keine Art, zählt nur die Temperatur (der Wald bleibt)
        Assert.True(Kinds(20, 10).SetEquals(Trees.All.Where(d => d.Min <= 20 && d.Max >= 20).Select(d => d.Kind)), "20 °C ganz trocken: nach Temperatur");

        // Der Erzeuger rechnet die Feuchtigkeit in Regen um: es gibt trockene und nasse Gegenden
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 30 };
        var spots = Enumerable.Range(0, 3000).Select(i => (X: i * 37 % 6000 - 3000, Z: i * 91 % 6000 - 3000)).ToList();
        var rain = spots.Select(p => gen.Rain(p.X, p.Z, WorldConstants.SeaLevel + 10)).ToList();
        Assert.True(rain.All(r => r is >= 0 and <= 255) && rain.Min() < 90 && rain.Max() > 185, $"Regen von {rain.Min():0} bis {rain.Max():0}");
        var hot = spots.Select(p => gen.TreeKindAt(p.X, p.Z, WorldConstants.SeaLevel + 10)).ToHashSet();
        Assert.True(hot.Contains(TreeKind.Kapok) && hot.Contains(TreeKind.Acacia), $"heiß: Kapok und Akazie ({string.Join(", ", hot)})");
    }

    [Test]
    public static void ShapesAndFelling()
    {
        foreach (var kind in Enum.GetValues<TreeKind>().Where(k => k >= TreeKind.BaldCypress))
        {
            int trunk = Trees.TrunkHeight(kind, 4);
            var shape = Trees.Shape(kind, trunk, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0).ToList();
            string name = Trees.Name(kind);
            Assert.True(shape.Select(b => (b.Dx, b.Dy, b.Dz)).Distinct().Count() == shape.Count, $"{name}: kein Block doppelt");
            Assert.True(shape.All(b => b.Id == Trees.LogOf(kind) || Nature.PlainLeaves(b.Id) == Trees.Def(kind).Leaves || kind == TreeKind.MedCypress && MoreWoods.IsThinCypress(b.Id)), $"{name}: nur eigener Stamm und eigenes Laub");
            // in den Rand der Welterzeugung (seit Grafik, Teil 17 bis 5 Blöcke weit und 6 über die Stammspitze)
            Assert.True(shape.All(b => System.Math.Abs(b.Dx) <= Trees.MaxReach && System.Math.Abs(b.Dz) <= Trees.MaxReach
                                       && b.Dy <= trunk - 1 + Trees.MaxAboveTop), $"{name}: passt in den Rand");
        }
        var redwood = Trees.Shape(TreeKind.Redwood, Trees.TrunkHeight(TreeKind.Redwood, 0), (_, _, _) => 0.9).ToList();
        Assert.Equal(4, redwood.Count(b => b.Dy == 0 && b.Id == BlockIds.RedwoodLog), "Mammutbaum: Stamm 2 × 2");
        Assert.True(Trees.TrunkHeight(TreeKind.Redwood, 0) >= 2 * Trees.TrunkHeight(TreeKind.Oak, 0), "Mammutbaum doppelt so hoch wie die Eiche");
        var cypress = Trees.Shape(TreeKind.BaldCypress, 10, (_, _, _) => 0.3).ToList();
        // seit den Baumgenen sind es nicht mehr immer dieselben fünf Blöcke, sondern Äste nach mehreren Seiten und in mehreren Höhen
        var boughs = cypress.Where(b => b.Id == BlockIds.BaldCypressLog && (b.Dx != 0 || b.Dz != 0)).ToList();
        Assert.True(boughs.Count >= 5 && boughs.Select(b => b.Dy).Distinct().Count() >= 2 && boughs.Select(b => (System.Math.Sign(b.Dx), System.Math.Sign(b.Dz))).Distinct().Count() >= 2,
            $"Sumpfzypresse: abstehende Äste ({string.Join(" ", boughs)})");
        var column = Trees.Shape(TreeKind.MedCypress, 7, (_, _, _) => 0.9).Where(b => Trees.IsLeaves(b.Id)).ToList();
        Assert.True(column.All(b => System.Math.Abs(b.Dx) <= 1 && System.Math.Abs(b.Dz) <= 1), "Mittelmeerzypresse: schmale Säule");
        var ebony = Trees.Shape(TreeKind.Ebony, 6, (_, _, _) => 0.9).Where(b => Trees.IsLeaves(b.Id)).ToList();
        Assert.True(ebony.Min(b => b.Dy) <= 1, "Ebenholz: Laub dicht am Stamm bis weit hinunter");

        // Fällen: der ganze Mammutbaum mit allen vier Stammsäulen, die Sumpfzypresse mit ihren Ästen
        var world = new Blocks();
        var root = new BlockPos(0, 10, 0);
        foreach (var (dx, dy, dz, id) in redwood) world.Map[root.Offset(dx, dy, dz)] = id;
        var fell = Trees.Find(world, root.Offset(1, 0, 1));
        Assert.Equal(redwood.Count(b => b.Id == BlockIds.RedwoodLog), fell.Count(p => world.GetBlock(p.X, p.Y, p.Z) == BlockIds.RedwoodLog), "alle Stämme");
        Assert.True(fell.Count < Trees.MaxBlocks && Trees.Resistance(world, fell) > Trees.Resistance(world, fell.Take(40).ToList()), "großer Baum");
        var world2 = new Blocks();
        foreach (var (dx, dy, dz, id) in cypress) world2.Map[root.Offset(dx, dy, dz)] = id;
        Assert.Equal(cypress.Count, Trees.Find(world2, root).Count, "Sumpfzypresse fällt ganz, Äste und Nadeln");

        // Was die Stämme geben: Zypresse Feuerholz, Bambus Bambusstangen (mit dem Beil), Bambuslaub höchstens einen Setzling
        var axe = ItemRegistry.Tool(ItemIds.FlintAxe);
        var rng = new Random(3);
        Assert.Equal(MoreWoods.ThinCypress, Trees.Drop(BlockIds.MedCypressLog), "Zypressenstamm gibt den dünnen Stamm");
        Assert.True(BlockDrops.Roll(BlockIds.GreenBamboo, axe, rng).Single().Id == ItemIds.BambooStakes, "Bambusrohr gibt Bambusstangen");
        Assert.True(BlockDrops.Roll(BlockIds.GreenBamboo, null, rng).Count == 0, "ohne Beil nichts");
        Assert.True(Enumerable.Range(0, 200).All(_ => BlockDrops.Roll(BlockIds.BrownBambooLeaves, null, rng).All(d => d.Id == TreeSeeds.SaplingOf(TreeKind.BrownBamboo))), "Bambuslaub gibt nur Setzlinge");
        Assert.True(Trees.Fells(BlockIds.KapokLog, axe) && Trees.Fells(BlockIds.GreenBamboo, axe) && !Trees.Fells(BlockIds.KapokLogPlaced, axe), "Fällen");
        Assert.Equal(BlockIds.KapokLogPlaced, Trees.Placed(BlockIds.KapokLog), "gesetzter Kapok");
        Assert.Equal(BlockIds.MedCypressLog, Trees.Placed(BlockIds.MedCypressLog), "Zypresse ohne gesetzten Stamm");
        Assert.True(Trees.DefOf(BlockIds.Air) is null, "Luft gehört zu keiner Art");
    }

    [Test]
    public static void PlanksPerWood()
    {
        ItemStack[] Grid(params ushort[] ids) => [.. ids.Select(i => new ItemStack(i, 1)), .. Enumerable.Repeat(ItemStack.Empty, 9 - ids.Length)];

        // Bretter sägt man am liegenden Stamm (LogWorkTests), im Raster gibt es sie nicht mehr
        Assert.True(Recipes.Match(Grid(BlockIds.KapokLog, BlockIds.KapokLog)) is null && Recipes.Match(Grid(BlockIds.Log, BlockIds.Log)) is null, "keine Bretter aus Stämmen im Raster");
        Assert.True(Boards.OfLog(BlockIds.MedCypressLog) == 0, "Mittelmeerzypresse gibt keine Bretter");
        Assert.True(Trees.All.Where(d => d.Planks != 0).All(d => Mechanics.RecipeFor(ContainerKind.Sawmill, d.Log)?.Output == Boards.OfPlanks(d.Planks)), "Sägewerk je Holzart");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Sawmill, BlockIds.RedwoodPlanks) is { Output: ItemIds.Stick } block
            && Mechanics.RecipeFor(ContainerKind.Sawmill, Boards.OfPlanks(BlockIds.RedwoodPlanks)) is { Output: ItemIds.Stick } single
            && block.OutputCount == Boards.PerBlock * single.OutputCount, "Bretter zu Stöcken, einzeln so viele wie als Block");

        // Rezepte mit Brettern nehmen jede Holzart (ohne Form und mit Form)
        ushort[] chest = [.. Enumerable.Repeat(Boards.OfPlanks(BlockIds.PurpleheartPlanks), 9)];
        chest[4] = Nails.Of(Metal.Iron); // in der Mitte
        Assert.True(Recipes.Match(Grid(chest))?.Output.Id == BlockIds.Chest, "Truhe aus Purpurherz");
        Assert.True(Recipes.Match(Grid(chest[..4]))?.Output.Id != BlockIds.Chest && Recipes.Match(Grid([.. chest.Where(i => !Nails.Is(i))])) is null, "ohne Nägel keine");
        var trough = new ItemStack[9];
        trough[0] = trough[2] = new ItemStack(Boards.OfPlanks(BlockIds.EbonyPlanks), 1);
        trough[4] = new ItemStack(Boards.OfPlanks(BlockIds.BirchPlanks), 1);
        Assert.True(Recipes.Match(trough)?.Output.Id == BlockIds.Trough, "Trog aus gemischten Brettern");
        Assert.True(Recipes.Variants(Recipes.AnyBoard).Count() == 14 && Recipes.IngredientName(Recipes.AnyBoard) == "Brett (beliebig)", "zwölf Hölzer, dazu alte und uralte Bretter");
        Assert.True(FireRules.FuelSeconds(BlockIds.KapokPlanks) == FireRules.FuelSeconds(BlockIds.Planks), "Kapokbretter brennen wie Eiche");

        // Gestapelter Bambus aus vier Bündeln Bambusstangen
        var bamboo = new ItemStack[9];
        bamboo[0] = bamboo[1] = bamboo[3] = bamboo[4] = new ItemStack(ItemIds.BambooStakes, 1);
        Assert.True(Recipes.Match(bamboo)?.Output == new ItemStack(BlockIds.StackedBamboo, 1), "gestapelter Bambus");
        Assert.True(!Trees.IsPlanks(BlockIds.StackedBamboo), "zählt nicht als Bretter");

        // Meißeln: neue Stämme und Bretter im zweiten Bereich, Kennungen lückenlos bis zum Ende
        Assert.Equal(BlockIds.StackedBamboo + 1, (int)Chiseled.SecondFirst, "zweiter Bereich nach den Brettern");
        foreach (ushort m in new[] { BlockIds.RedwoodLog, BlockIds.KapokPlanks, BlockIds.BirchPlanks, BlockIds.Stone, BlockIds.FireBrickWall })
        {
            ushort id = Chiseled.Of(m);
            Assert.True(Chiseled.Is(id) && Chiseled.MaterialOf(id) == m && BlockRegistry.Get(id).Name == BlockRegistry.Get(m).Name + " (gemeißelt)",
                $"{BlockRegistry.Get(m).Name} gemeißelt ({id})");
        }
        Assert.True(!Chiseled.Is(BlockIds.BaldCypressLog) && !Chiseled.CanChisel(BlockIds.MedCypressLog), "Lücke zwischen den Bereichen");

        // Bilder: jede neue Kachel ist gezeichnet (kein Magenta)
        for (int t = BlockRegistry.TileBaldCypressTop; t < BlockRegistry.TileCount; t++)
            Assert.True(TextureAtlas.Pixel(t, 7, 7) != (255, 0, 255, 255) || TextureAtlas.Pixel(t, 3, 12) != (255, 0, 255, 255), $"Kachel {t}");
        Assert.True(BlockRegistry.Get(BlockIds.Planks).Name == "Eichenbretter" && BlockRegistry.Get(BlockIds.EbonyPlanks).Name == "Ebenholzbretter", "Namen");
    }
}
