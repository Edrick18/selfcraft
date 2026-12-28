using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Wildblumen (Punkt 17): Blöcke, Ausbeute, Verwendung, Bild und wo sie wachsen.</summary>
public static class WildFlowerTests
{
    private const long Seed = 4711;

    private sealed class OnlyAir : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void TheyAreBlocksOfTheWaterPack()
    {
        Assert.Equal(15800, (int)WildFlowers.First, "erster Block des Pakets Water");
        Assert.Equal(WildFlowers.Count, WildFlowers.All.Count, "Zahl der Arten");
        Assert.True(WildFlowers.All.Select((f, i) => f.Id == WildFlowers.First + i).All(ok => ok), "lückenlos, in dieser Reihenfolge");
        Assert.True(WildFlowers.All.Select(f => f.Name).Distinct().Count() == WildFlowers.Count && WildFlowers.All.Select(f => f.Key).Distinct().Count() == WildFlowers.Count, "eigene Namen");
        var rng = new Random(1);
        foreach (var f in WildFlowers.All)
        {
            var def = BlockRegistry.Get(f.Id);
            Assert.True(def.Name == f.Name && def.Render == RenderKind.Plant && def.NeedsSupport && def.Replaceable && def.Material == BlockMaterial.Plant, $"{f.Name}: Pflanze");
            Assert.True(ItemRegistry.Exists(f.Id) && !BlockRegistry.GivesWay(f.Id), $"{f.Name}: als Gegenstand bekannt, ein Block ersetzt sie nicht");
            var drops = BlockDrops.Roll(f.Id, null, rng);
            Assert.True(f.Drops ? drops is [{ Count: 1 } only] && only.Id == f.Id : drops.Count == 0, $"{f.Name}: Ausbeute");
            Assert.Equal(f.Bees, Bees.IsFlower(f.Id), $"{f.Name}: Bienen");
            Assert.True(f.Drops == Decor.Pottable(f.Id) || !f.Drops, $"{f.Name}: in Töpfe");
            Assert.True(SelectionBoxes.Of(new OnlyAir(), new BlockPos(0, 0, 0), f.Id) is [{ } box] && box.Y1 == (byte)System.Math.Round(f.Height * 16), $"{f.Name}: Auswahlrahmen");
            Assert.True(MarkRules.Colors.Any(c => c.Name == f.MapColor), $"{f.Name}: Kartenfarbe");
            Assert.True(ItemCatalog.Source(f.Id).Contains(f.Where) && f.Look.Length > 20, $"{f.Name}: Kurztext");
        }
        Assert.True(!Bees.IsFlower(WildFlowers.Horsetail) && !Bees.IsFlower(WildFlowers.RedtopGrass) && Bees.IsFlower(WildFlowers.BlueLupine), "Schachtelhalm und Straußgras ohne Nektar");
    }

    [Test]
    public static void EveryFlowerLooksDifferent()
    {
        var tiles = new HashSet<string>();
        var bodies = new HashSet<string>();
        foreach (var f in WildFlowers.All)
        {
            var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.Get(f.Id).TileSide);
            int solid = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] > 0);
            Assert.True(solid is > 60 and < 800, $"{f.Name}: Bild mit Lücken, {solid} Punkte");
            Assert.True(Enumerable.Range(0, TextureAtlas.TileSize).Any(x => rgba[((TextureAtlas.TileSize - 1) * TextureAtlas.TileSize + x) * 4 + 3] > 0), $"{f.Name}: steht auf dem Boden");
            Assert.True(tiles.Add(Convert.ToHexString(rgba)), $"{f.Name}: eigenes Bild");
            var form = Models.ItemForm(f.Id);
            Assert.True(form is { Count: > 6 and < 220 }, $"{f.Name}: eigener Körper, {form?.Count} Quader");
            Assert.True(bodies.Add(string.Join(";", form!.Select(b => $"{b.X0:0.##},{b.Y0:0.##},{b.Z0:0.##},{b.Y1:0.##},{b.Tile}"))), $"{f.Name}: Körper wie ein anderer");
            var (x0, y0, z0, x1, y1, z1) = Models.Bounds(form!);
            Assert.True(x1 - x0 <= 1.05f && y1 - y0 <= 1.05f && z1 - z0 <= 1.05f && y1 - y0 > 0.2f, $"{f.Name}: passt in den Block ({x1 - x0:0.00} × {y1 - y0:0.00} × {z1 - z0:0.00})");
        }
    }

    [Test]
    public static void HorsetailAndWoadAreUseful()
    {
        var recipes = Recipes.All.Where(r => r.Id is >= 10800 and < 11000).ToList();
        Assert.Equal(3, recipes.Count, "Rezepte des Pakets");
        Assert.True(recipes.Any(r => r.Output.Id == ItemIds.Poultice && r.Output.Count == 2), "Umschlag aus Schachtelhalm");
        Assert.True(recipes.Any(r => r.Output.Id == ItemIds.DyeOf(Dye.Blue)) && recipes.Any(r => r.Output.Id == ItemIds.DyeOf(Dye.Green)), "Blau aus Waid, Grün aus Maiglöckchen");
        Assert.True(ItemCatalog.OtherUses(WildFlowers.Horsetail).Contains("Schilf"), "Verwendung genannt");
    }

    [Test]
    public static void EveryKindHasAPlaceToGrow()
    {
        // jede Art mit eigenem Fleck wird irgendwo gewählt
        var chosen = new HashSet<ushort>();
        for (double temp = -12; temp <= 36; temp += 1)
        for (double rain = 0.05; rain <= 1; rain += 0.08)
        for (double forest = 0; forest <= 1; forest += 0.08)
            foreach (int height in (int[])[2, 20, 50])
                for (int p = 0; p < 40; p++)
                    if (TerrainGenerator.FlowerFor(temp, rain, forest, height, (p + 0.5) / 40) is { } f) chosen.Add(f.Id);
        var missing = WildFlowers.All.Where(f => f.Weight > 0 && !chosen.Contains(f.Id)).Select(f => f.Name).ToList();
        Assert.True(missing.Count == 0, "nie gewählt: " + string.Join(", ", missing));
        Assert.True(WildFlowers.All.Where(f => f.Weight <= 0).Select(f => f.Id).SequenceEqual([WildFlowers.OrangeLupine, WildFlowers.RedLupine, WildFlowers.WhiteLupine]), "nur seltene Lupinen ohne eigenes Feld");

        Assert.True(TerrainGenerator.FlowerFor(-20, 0.9, 0.9, 5, 0.5) is null, "im tiefen Frost nichts");
        WildFlower Get(ushort id) => WildFlowers.Of(id)!;
        Assert.True(!TerrainGenerator.FlowerSuits(Get(WildFlowers.Edelweiss), 5, 0.5, 0.2, 10) && TerrainGenerator.FlowerSuits(Get(WildFlowers.Edelweiss), 5, 0.5, 0.2, 40), "Edelweiß nur oben");
        Assert.True(!TerrainGenerator.FlowerSuits(Get(WildFlowers.Mugwort), 18, 0.7, 0.2, 20) && TerrainGenerator.FlowerSuits(Get(WildFlowers.Mugwort), 18, 0.7, 0.2, 2), "Beifuß am Wasser");
        Assert.True(TerrainGenerator.FlowerSuits(Get(WildFlowers.Bluebell), 8, 0.6, 0.9, 10) && !TerrainGenerator.FlowerSuits(Get(WildFlowers.Bluebell), 8, 0.6, 0.3, 10), "Hasenglöckchen im tiefen Wald");
        Assert.True(TerrainGenerator.FlowerSuits(Get(WildFlowers.Forgetmenot), 12, 0.7, 0.9, 10) && !TerrainGenerator.FlowerSuits(Get(WildFlowers.Forgetmenot), 12, 0.5, 0.9, 10), "Vergissmeinnicht auf feuchten Lichtungen");
    }

    [Test]
    public static void TheWorldGrowsThemInPatches()
    {
        var bare = new TerrainGenerator(Seed);
        Assert.True(Enumerable.Range(0, 4000).All(i => bare.WildFlowerAt(WorldConstants.WorldCenter + i % 63, WorldConstants.WorldCenter + i / 63, WorldConstants.SeaLevel + 5) == BlockIds.Air),
            "ohne Klima wie bisher");
        var gen = new TerrainGenerator(Seed) { MeanTemperature = (_, _) => 10 };
        var found = new Dictionary<ushort, int>();
        const int side = 384;
        for (int dx = 0; dx < side; dx++)
        for (int dz = 0; dz < side; dz++)
        {
            int x = WorldConstants.WorldCenter + dx, z = WorldConstants.WorldCenter + dz;
            ushort f = gen.WildFlowerAt(x, z, gen.SurfaceHeight(x, z));
            if (f != BlockIds.Air) found[f] = found.GetValueOrDefault(f) + 1;
        }
        int total = found.Values.Sum();
        Assert.True(found.Count >= 3 && total is > 100 && total < side * side / 20, $"Flecken mehrerer Arten: {found.Count} Arten, {total} Pflanzen");
        Assert.True(found.Keys.All(WildFlowers.Is) && !found.ContainsKey(WildFlowers.Mallow) && !found.ContainsKey(WildFlowers.GoldPoppy), "bei 10 °C keine Arten der Hitze");
    }
}
